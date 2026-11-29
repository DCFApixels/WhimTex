using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using Unity.Profiling;
using UnityEditor;
using UnityEngine;
using DCFApixels.WhimTex;
using WhimTex.Tests;
using Object = UnityEngine.Object;

public static partial class DocumentVersioningTests
{
    const string RasterFolder="Temp/WhimTex/TypedRasterStorage";
    static Type RasterType(string name)=>typeof(WhimTexDocument).Assembly.GetType("DCFApixels.WhimTex."+name,true);
    static object RasterStatic(string type,string method,params object[] args)=>Invoke(RasterType(type).GetMethod(method,BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static),null,args);
    static void RasterSet(object target,string field,object value)=>target.GetType().GetField(field,Instance).SetValue(target,value);
    static object RasterGet(object target,string field)=>target.GetType().GetField(field,Instance).GetValue(target);
    static byte[] RasterWrite(WhimTexDocument doc,WhimTexDocumentContainer container)=>(byte[])RasterStatic("WhimTexDocumentSerializer","Serialize",doc,container);
    static WhimTexDocument RasterRead(byte[] bytes,WhimTexDocumentContainer container,string path=null,bool defer=false)
    {
        var result=RasterStatic("WhimTexDocumentSerializer","Deserialize",bytes,container,typeof(WhimTexDocument),path,defer);
        return (WhimTexDocument)result.GetType().GetProperty("Model",Instance).GetValue(result);
    }
    static WhimTexDocumentContainer RasterCopy(WhimTexDocumentContainer value)=>(WhimTexDocumentContainer)Call(value,"CopyStored");
    static Texture2D RasterTexture(Owned owned,int width,int height,TextureFormat format,bool linear,bool mips=false)
    {
        var t=owned.Track(new Texture2D(width,height,format,mips,linear) {hideFlags=HideFlags.HideAndDontSave,
            filterMode=FilterMode.Trilinear,wrapModeU=TextureWrapMode.Mirror,wrapModeV=TextureWrapMode.Clamp,
            wrapModeW=TextureWrapMode.Repeat,anisoLevel=3,mipMapBias=.25f});
        var values=new Color[width*height];
        for(int y=0;y<height;y++)for(int x=0;x<width;x++)values[y*width+x]=new Color((x%17)/16f,(y%13)/12f,
            format==TextureFormat.RGBAHalf ? -0.25f+(x%11)*.4f : (x+y)%7/6f,(x+y)%5/4f);
        t.SetPixels(values);t.Apply(mips,false);return t;
    }
    static object RasterDynamics(Texture2D tip)
    {
        var dynamics=Activator.CreateInstance(RasterType("BrushDynamics"),true);
        RasterSet(dynamics,"opacity",.73f);RasterSet(dynamics,"flow",.41f);RasterSet(dynamics,"scatter",.3f);
        RasterSet(dynamics,"angleOffset",32f);RasterSet(dynamics,"seed",907);RasterSet(dynamics,"tip",tip);
        var pressure=RasterGet(dynamics,"pressureSize");RasterSet(pressure,"enabled",true);
        RasterSet(pressure,"curve",new AnimationCurve(new Keyframe(0,.2f),new Keyframe(1,.9f)));
        ((IList)RasterGet(dynamics,"hlslParameters")).Add(new ShaderParameter {name="_Amount",floatValue=.42f});
        return dynamics;
    }
    static WhimTexDocument RasterFixture(Owned owned,int copies=4)
    {
        var doc=owned.Track(ScriptableObject.CreateInstance<WhimTexDocument>());doc.hideFlags=HideFlags.HideAndDontSave;
        doc.width=48;doc.height=32;doc.outputSrgb=false;
        for(int c=0;c<copies;c++) {
            var sdr=RasterTexture(owned,32,24,TextureFormat.RGBA32,false,true);
            var drawing=new DrawingLayerBehaviour {brushSize=17.5f,brushHardness=.63f,brushSpacing=.23f,fillTolerance=71,
                mirrorAcrossVerticalAxis=true,mirrorAngle=12,patternCenter=new Vector2(.3f,.7f),repeatCount=11,
                repeatSecondaryCount=3,radialStartAngle=29};
            RasterSet(drawing,"pixels",sdr);RasterSet(drawing,"brushDynamics",RasterDynamics(sdr));
            var layer=new Layer(drawing) {layerName="SDR "+c};doc.layers.Add(layer);
            var hdr=new DrawingLayerBehaviour();RasterSet(hdr,"pixels",RasterTexture(owned,48,32,TextureFormat.RGBAHalf,true));
            RasterSet(hdr,"tiledSourceEnabled",true);RasterSet(hdr,"tiledSourceWidth",48);RasterSet(hdr,"tiledSourceHeight",32);
            var tileType=RasterType("TiledDrawingTile");var tiles=(IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(tileType));
            for(int i=0;i<2;i++) {var tile=Activator.CreateInstance(tileType,true);RasterSet(tile,"key",new Vector2Int(i==0?-1:0,0));
                RasterSet(tile,"texture",RasterTexture(owned,256,256,TextureFormat.RGBAHalf,true));tiles.Add(tile);}
            RasterSet(hdr,"tiledPixels",tiles);RasterSet(hdr,"brushDynamics",RasterDynamics(null));
            var hdrLayer=new Layer(hdr) {layerName="HDR tiles "+c,colorRange=LayerColorRange.HDR};doc.layers.Add(hdrLayer);
            var file=new FileLayerBehaviour {sourceTexture=sdr};RasterSet(file,"sourceAssigned",true);
            doc.layers.Add(new Layer(file) {layerName="Shared texture "+c});
            doc.layers.Add(new Layer(new FileLayerBehaviour()) {layerName="Empty File "+c});
        }
        Call(doc,"NormalizeModel");return doc;
    }
    // Reflect only the package's persisted-field contract; texture identities become
    // content+sampling snapshots, independent of the descriptor wire representation.
    static Json RasterSnapshot(WhimTexDocument doc)
    {
        RasterStatic("WhimTexDocumentJson","PrepareDrawing",doc.layers);
        using var container=new WhimTexDocumentContainer();
        var context=(IDisposable)Activator.CreateInstance(RasterType("WhimTexDocumentJson+StorageContext"),
            BindingFlags.Instance|BindingFlags.NonPublic,null,new object[]{container,null,false},null);
        using(context) {
            var options=new WhimTexJsonWriteOptions {Mode=WhimTexJsonWriteMode.Full,AllowDataLoss=true};
            RasterSet(options,"Storage",context);
            var result=Json.Parse(WhimTexDocumentJson.Write(doc,options).Json);
            var seen=new Dictionary<string,Json>();
            Json Walk(Json node) {
                if(node==null)return null;
                if(node.Type=="Object" && node["$texture"]!=null) {
                    string text=(string)node["$texture"];if(seen.TryGetValue(text,out var prior))return prior.DeepClone();
                    using var source=RasterCopy(container);
                    var texture=(Texture2D)RasterStatic("WhimTexDocumentSerializer","DecodeTexture",Convert.FromBase64String(text),source,null,null);
                    try {var snap=RasterTextureSnapshot(texture);seen.Add(text,snap);return snap.DeepClone();}
                    finally {if(texture!=null&&!AssetDatabase.Contains(texture))Object.DestroyImmediate(texture);}
                }
                if(node.Type=="Object") {var names=new List<string>(node.PropertyNames());foreach(string name in names)node[name]=Walk(node[name]);}
                else if(node.Type=="Array")for(int i=0;i<node.Count;i++)node[i]=Walk(node[i]);
                return node;
            }
            return Walk(result);
        }
    }
    static Json RasterTextureSnapshot(Texture2D value)
    {
        if(value==null)return Json.Scalar(null);
        using var hash=SHA256.Create();var node=Json.Parse("{}");
        node["width"]=value.width;node["height"]=value.height;node["format"]=value.format.ToString();node["mips"]=value.mipmapCount;
        node["linear"]=!value.isDataSRGB;node["filter"]=value.filterMode.ToString();node["u"]=value.wrapModeU.ToString();
        node["v"]=value.wrapModeV.ToString();node["w"]=value.wrapModeW.ToString();node["aniso"]=value.anisoLevel;
        node["bias"]=value.mipMapBias;node["sha256"]=BitConverter.ToString(hash.ComputeHash(value.GetRawTextureData<byte>().ToArray())).Replace("-","");return node;
    }
    struct RasterSample {internal double ms;internal long bytes;internal int events;}
    sealed class RasterMeter:IDisposable
    {
        ProfilerRecorder events=new ProfilerRecorder(ProfilerCategory.Internal,"GC.Alloc",2097152,ProfilerRecorderOptions.CollectOnlyOnCurrentThread);
        ProfilerRecorder bytes=ProfilerRecorder.StartNew(ProfilerCategory.Memory,"GC Allocated In Frame",1);
        Stopwatch watch=new Stopwatch();long before;
        internal void Start(){if(!events.Valid||!bytes.Valid)throw new IOException("Allocation recorders unavailable");events.Reset();events.Start();before=bytes.CurrentValue;watch.Restart();}
        internal RasterSample Stop(){watch.Stop();long value=bytes.CurrentValue-before;events.Stop();if(value<0||events.Count>=events.Capacity)throw new IOException("Recorder overflow");return new RasterSample{ms=watch.Elapsed.TotalMilliseconds,bytes=value,events=events.Count};}
        public void Dispose(){events.Dispose();bytes.Dispose();}
    }
    public static string RasterBefore()=>RasterBenchmark("before-raster");
    public static string RasterAfter()=>RasterBenchmark("after-raster");
    static string RasterBenchmark(string label)=>TestContext.Run("Drawing/File storage measurements "+label,t=> {
        Directory.CreateDirectory(RasterFolder);string path=RasterFolder+"/"+label;
        if(File.Exists(path+".json"))throw new IOException("Refusing to replace measurement evidence");
        using var owned=new Owned();var doc=RasterFixture(owned);using var container=new WhimTexDocumentContainer();using var meter=new RasterMeter();
        meter.Start();var model=RasterWrite(doc,container);var firstWrite=meter.Stop();
        using var input=RasterCopy(container);meter.Start();var loaded=RasterRead(model,input);var firstRead=meter.Stop();
        var expected=RasterSnapshot(doc);try {SameJson(t,expected,RasterSnapshot(loaded),"Full model, texture bytes and sampling roundtrip");}finally{Object.DestroyImmediate(loaded);}
        var writes=new double[5];var reads=new double[5];var watch=new Stopwatch();
        for(int batch=0;batch<5;batch++) {
            double a=0,b=0;
            for(int i=0;i<8;i++) {
                using(var output=new WhimTexDocumentContainer()){watch.Restart();RasterWrite(doc,output);watch.Stop();a+=watch.Elapsed.TotalMilliseconds;}
                using(var source=RasterCopy(container)){watch.Restart();loaded=RasterRead(model,source);watch.Stop();b+=watch.Elapsed.TotalMilliseconds;Object.DestroyImmediate(loaded);}
            }
            writes[batch]=a/8;reads[batch]=b/8;
        }
        Array.Sort(writes);Array.Sort(reads);RasterSample write,read;
        using(var output=new WhimTexDocumentContainer()){meter.Start();RasterWrite(doc,output);write=meter.Stop();}
        using(var source=RasterCopy(container)){meter.Start();loaded=RasterRead(model,source);read=meter.Stop();}
        try {SameJson(t,expected,RasterSnapshot(loaded),"Warm state is unchanged");}finally{Object.DestroyImmediate(loaded);}
        Json Sample(RasterSample value){var j=Json.Parse("{}");j["ms"]=value.ms;j["allocationBytes"]=(double)value.bytes;j["allocationEvents"]=value.events;return j;}
        var report=Json.Parse("{}");report["label"]=label;report["bytes"]=model.Length;report["warmWriteMs"]=writes[2];report["warmReadMs"]=reads[2];
        report["firstWrite"]=Sample(firstWrite);report["firstRead"]=Sample(firstRead);report["writeAllocation"]=Sample(write);report["readAllocation"]=Sample(read);
        File.WriteAllBytes(path+".bin",model);File.WriteAllBytes(path+".container",container.Serialize());
        File.WriteAllText(path+"-state.json",expected.ToString());File.WriteAllText(path+".json",report.ToString());
        var image=owned.Track(doc.ComposeCanvas());using(var w=new BinaryWriter(File.Create(path+".rgba")))foreach(var pixel in image.GetPixels())for(int c=0;c<4;c++)w.Write(pixel[c]);
    });
}
