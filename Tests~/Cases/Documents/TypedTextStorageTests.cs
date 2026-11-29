using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using UnityEngine;
using DCFApixels.WhimTex;
using WhimTex.Tests;
using Object = UnityEngine.Object;

public static partial class DocumentVersioningTests
{
    const string TextStorageFolder="Temp/WhimTex/TypedTextStorage";
    static string TextFont=>(string)RasterType("SystemFontCatalog").GetProperty("DefaultName",BindingFlags.Static|BindingFlags.NonPublic).GetValue(null);
    // Only the package's own font-availability cache is scoped; no OS fonts or
    // Unity internal API are changed. Restore before returning to Editor updates.
    sealed class MissingTextFont:IDisposable
    {
        readonly HashSet<string> names;readonly string name;readonly bool removed;
        internal MissingTextFont(string font)
        {
            RasterStatic("SystemFontCatalog","Contains",font);name=font;
            names=(HashSet<string>)RasterType("SystemFontCatalog").GetField("available",BindingFlags.Static|BindingFlags.NonPublic).GetValue(null);
            removed=names.Remove(font);
        }
        public void Dispose(){if(removed)names.Add(name);}
    }
    static WhimTexDocument TextFixture(Owned owned,int copies=4,int only=-1)
    {
        if(string.IsNullOrEmpty(TextFont))throw new InvalidOperationException("A system font is required to create the saved-appearance fixture.");
        var doc=owned.Track(ScriptableObject.CreateInstance<WhimTexDocument>());doc.hideFlags=HideFlags.HideAndDontSave;
        doc.width=160;doc.height=96;doc.outputSrgb=false;
        for(int copy=0;copy<copies;copy++)for(int i=0;i<4;i++)
        {
            if(only>=0&&i!=only)continue;
            var text=new TextLayerBehaviour {fontFamily=TextFont,text=i==1?"Frame words wrap\nLine two":"Aa 12\nТекст",
                fontSize=24+copy,fontStyle=i==0?FontStyle.Bold:FontStyle.Normal,alignment=TextAnchor.MiddleCenter,
                edgeMode=(TextEdgeMode)(i%3),layoutMode=i==1?TextLayoutMode.Frame:TextLayoutMode.Point,
                layoutOffset=new Vector2(2,-1),frameSize=new Vector2(137,77),maxFontSize=31,
                wrapping=i==1?TextWrapping.Words:TextWrapping.Characters,overflow=TextOverflowMode.Ellipsis,
                autoSize=i==1,justify=i==1,casing=i==3?TextCasing.SmallCaps:TextCasing.Normal,
                characterHorizontalScale=.94f,spacing=new TextSpacing {character=.03f,word=.07f,line=.05f,paragraph=.08f},
                color=new Color(.7f,.2f,.4f,.8f),fillMode=i<2?VectorFillMode.Solid:VectorFillMode.LinearGradient,
                gradientScope=i==2?TextGradientScope.Character:TextGradientScope.Text,
                gradientStart=new Vector2(.08f,.11f),gradientEnd=new Vector2(.91f,.87f),gradientRepetitions=1.3f};
            text.gradient.SetKeys(new[]{new GradientColorKey(new Color(1.4f,.1f,.3f),0),new GradientColorKey(new Color(.1f,.7f,1.2f),1)},
                new[]{new GradientAlphaKey(.75f,0),new GradientAlphaKey(1,1)});
            doc.layers.Add(new Layer(text){layerName="Text "+copy+"/"+i,colorRange=LayerColorRange.HDR});
        }
        Call(doc,"NormalizeModel");return doc;
    }
    static void TextPrepare(WhimTexDocument doc)
    {foreach(var layer in doc.layers)Call(layer.Behaviour,"PrepareSavedAppearance",doc.width,doc.height);}
    static void TextPixels(WhimTexDocument doc,Owned owned,string path)
    {var image=owned.Track(doc.ComposeCanvas());using var w=new BinaryWriter(File.Create(path));foreach(var p in image.GetPixels())for(int c=0;c<4;c++)w.Write(p[c]);}
    public static string TextBefore()=>TextBenchmark("before-text",true);
    public static string TextAfter()=>TextBenchmark("after-text",false);
    static string TextBenchmark(string label,bool freeze)=>TestContext.Run("Text storage measurements "+label,t=>
    {
        Directory.CreateDirectory(TextStorageFolder);string path=TextStorageFolder+"/"+label;
        if(File.Exists(path+".json"))throw new IOException("Refusing to replace measurement evidence");
        using var owned=new Owned();var doc=TextFixture(owned);var timer=Stopwatch.StartNew();TextPrepare(doc);timer.Stop();double prepareMs=timer.Elapsed.TotalMilliseconds;
        using var container=new WhimTexDocumentContainer();using var meter=new RasterMeter();
        meter.Start();var model=RasterWrite(doc,container);var firstWrite=meter.Stop();
        meter.Start();var loaded=RasterRead(model,container);var firstRead=meter.Stop();
        var expected=Full(doc);try{SameJson(t,expected,Full(loaded),"Prepared text fields and fallback blobs roundtrip");}finally{Object.DestroyImmediate(loaded);}
        double[] writes=new double[5],reads=new double[5];
        for(int batch=0;batch<5;batch++) {
            double write=0,read=0;
            for(int i=0;i<8;i++) {
                timer.Restart();RasterWrite(doc,container);timer.Stop();write+=timer.Elapsed.TotalMilliseconds;
                timer.Restart();loaded=RasterRead(model,container);timer.Stop();read+=timer.Elapsed.TotalMilliseconds;Object.DestroyImmediate(loaded);
            }
            writes[batch]=write/8;reads[batch]=read/8;
        }
        Array.Sort(writes);Array.Sort(reads);
        meter.Start();RasterWrite(doc,container);var wa=meter.Stop();
        meter.Start();loaded=RasterRead(model,container);var ra=meter.Stop();
        try{SameJson(t,expected,Full(loaded),"Repeated transfer remains unchanged");}finally{Object.DestroyImmediate(loaded);}
        Json Sample(RasterSample s){var j=Json.Parse("{}");j["ms"]=s.ms;j["allocationBytes"]=(double)s.bytes;j["allocationEvents"]=s.events;return j;}
        var report=Json.Parse("{}");report["label"]=label;report["font"]=TextFont;report["prepareAppearanceMs"]=prepareMs;
        report["bytes"]=model.Length;report["warmWriteMs"]=writes[2];report["warmReadMs"]=reads[2];
        report["firstWrite"]=Sample(firstWrite);report["firstRead"]=Sample(firstRead);report["writeAllocation"]=Sample(wa);report["readAllocation"]=Sample(ra);
        File.WriteAllText(path+".json",report.ToString());File.WriteAllBytes(path+".bin",model);File.WriteAllText(path+"-state.json",expected.ToString());
        if(freeze)for(int i=0;i<4;i++) {
            var fixture=TextFixture(owned,1,i);TextPrepare(fixture);
            string item=TextStorageFolder+"/render-"+i;using var resources=new WhimTexDocumentContainer();
            File.WriteAllBytes(item+".bin",RasterWrite(fixture,resources));File.WriteAllText(item+"-state.json",Full(fixture).ToString());
            TextPixels(fixture,owned,item+".rgba");
            using(new MissingTextFont(TextFont)) {
                t.True(!(bool)fixture.layers[0].Behaviour.GetType().GetProperty("FontAvailable",Instance).GetValue(fixture.layers[0].Behaviour),"Test font is unavailable");
                TextPixels(fixture,owned,item+"-missing.rgba");
            }
        }
    });
}
