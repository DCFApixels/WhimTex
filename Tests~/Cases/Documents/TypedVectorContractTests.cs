using System;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using DCFApixels.WhimTex;
using UnityEditor;
using UnityEngine;
using WhimTex.Tests;

public static partial class DocumentVersioningTests
{
    const string VectorOwnerFixtures = "Packages/com.dcfapixels.whimtex/Tests~/Fixtures/StorageVectorOwnersV4/";
    sealed class VectorOwnerCodec : IDisposable
    {
        internal readonly Owned owned = new Owned();
        readonly WhimTexDocumentContainer container = new WhimTexDocumentContainer();
        readonly Type codec = typeof(WhimTexDocument).Assembly.GetType("DCFApixels.WhimTex.WhimTexDocumentSerializer", true);
        internal byte[] Write(WhimTexDocument document) => (byte[])Invoke(codec.GetMethod("Serialize", BindingFlags.Static|BindingFlags.Public), null, document, container);
        internal WhimTexDocument Read(byte[] bytes)
        {
            var result=Invoke(codec.GetMethod("Deserialize", BindingFlags.Static|BindingFlags.Public), null, bytes, container, typeof(WhimTexDocument), null, false);
            return owned.Track((WhimTexDocument)result.GetType().GetProperty("Model", Instance).GetValue(result));
        }
        internal WhimTexDocument Read(string name) => Read(File.ReadAllBytes(VectorOwnerFixtures+name+".bin"));
        public void Dispose() { owned.Dispose(); container.Dispose(); }
    }
    static T VectorOwner<T>(WhimTexDocument doc) where T : LayerBehaviour => (T)doc.layers.Find(x=>x.Behaviour is T).Behaviour;
    static Json VectorOwnerWireFields(Json wire, string type)
    {
        var layers=wire["$root"]["$fields"]["layers"]["$items"];
        for(int i=0;i<layers.Count;i++) {
            var owner=layers[i]["$fields"]["behaviour"];
            if((string)owner["$type"]==type)return owner["$fields"];
        }
        throw new InvalidOperationException("Missing typed owner "+type);
    }
    public static string RunTypedVectorOwners() => TestContext.Run("Typed Vector/SDF/Outline/Pending: migration, masks, references, copy, Undo and rejection",t=>
    {
        using var codec=new VectorOwnerCodec();
        var manifest=Json.Parse(File.ReadAllText(VectorOwnerFixtures+"manifest.json"));
        using(var sha=SHA256.Create())for(int i=0;i<manifest["files"].Count;i++) {
            var file=manifest["files"][i];var bytes=File.ReadAllBytes(VectorOwnerFixtures+(string)file["file"]);
            t.Equal((string)file["sha256"],BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","").ToLowerInvariant(),"Authenticate old record "+(string)file["file"]);
        }
        var doc=codec.Read("before-vectorowners");
        var expected=Json.Parse(File.ReadAllText(VectorOwnerFixtures+"before-vectorowners-model.json"));
        SameJson(t,expected,Full(doc),"Frozen JSON bridge opens unchanged");
        var bytes2=codec.Write(doc);var loaded=codec.Read(bytes2);
        SameJson(t,expected,Full(loaded),"Typed records retain all stored values and IDs");
        SameJson(t,expected,Full(doc),"Capture does not mutate the original");
        var wire=Json.Parse((string)Storage("EncodeRecordsJson",Storage("ReadRecords",bytes2)));
        t.True(!wire.ToString().Contains("whimtex.behaviour-json"),"All fixture behaviours use typed records");
        foreach(var type in new[]{"vector","sdf","outline","pending"})
            t.True(VectorOwnerWireFields(wire,"whimtex."+type)!=null,"Stable behaviour ID "+type);
        using(var diagnostic=WhimTexDocumentJson.Read(new Json(Storage("DecodeJson",wire.ToString())).ToString(),false))
            SameJson(t,expected,Full(diagnostic.Document),"Shared Transfer binary/JSON parity");
        string aliases=wire.ToString();
        foreach(var type in new[]{"vector","sdf","outline","pending"})
            aliases=aliases.Replace("\"$type\": \"whimtex."+type+"\"","\"$type\": \""+type+"\"");
        t.True(aliases!=wire.ToString(),"Alias fixture changes stored type names");
        using(var diagnostic=WhimTexDocumentJson.Read(new Json(Storage("DecodeJson",aliases)).ToString(),false))
            SameJson(t,expected,Full(diagnostic.Document),"Short owner type aliases remain readable");
        var vector=VectorOwner<VectorLayerBehaviour>(loaded);var original=VectorOwner<VectorLayerBehaviour>(doc);
        t.Equal(original.brushDraft.coverage.Length,vector.brushDraft.coverage.Length,"Brush mask length retained");
        for(int i=0;i<vector.brushDraft.coverage.Length;i++)t.Equal(original.brushDraft.coverage[i],vector.brushDraft.coverage[i],"Brush coverage byte "+i);
        t.Equal(vector.shapes[0].id,vector.brushDraft.shapeId,"Brush draft retains shape identity");
        t.True(!ReferenceEquals(vector.brushDraft.coverage,original.brushDraft.coverage),"Brush data independently owned");

        var copy=codec.owned.Track((WhimTexDocument)Invoke(typeof(WhimTexDocumentFile).GetMethod("CreateEditableCopy",BindingFlags.Static|BindingFlags.NonPublic),null,loaded,false));
        SameJson(t,expected,Full(copy),"Editable copy preserves geometry and target links");
        var copied=VectorOwner<VectorLayerBehaviour>(copy);
        copied.shapes[0].contours[0].points[0].position+=new Vector2(.001f,.002f);copied.brushDraft.coverage[0]=255;
        SameJson(t,expected,Full(loaded),"Copy edits do not change source geometry or mask");
        var changed=codec.Read(bytes2);
        EditorJsonUtility.FromJsonOverwrite(EditorJsonUtility.ToJson(changed),changed);Call(changed,"NormalizeModel");
        var nativeBefore=Full(changed);
        Undo.IncrementCurrentGroup();Undo.RegisterCompleteObjectUndo(changed,"Owned typed vector edit");
        var editable=VectorOwner<VectorLayerBehaviour>(changed);
        editable.shapes[0].contours[0].points[0].outTangent=new Vector2(.03f,.01f);
        editable.brushDraft.coverage[2]=77;editable.brushDraft.expansion=2.5f;
        VectorOwner<SDFLayerBehaviour>(changed).threshold=201;
        VectorOwner<SDFLayerBehaviour>(changed).TargetLayerId=changed.layers[0].Id;
        VectorOwner<OutlineLayerBehaviour>(changed).outlineWidth=5.25f;
        var pending=VectorOwner<PendingLayerBehaviour>(changed);
        pending.GetType().GetField("jobId",Instance).SetValue(pending,"undo-owned-job");
        // Geometry edits commit through NormalizeModel; changing a tangent can expand
        // the local frame while preserving the figure's document-space position.
        Call(changed,"NormalizeModel");
        var nativeAfter=Full(changed);
        Undo.FlushUndoRecordObjects();Undo.PerformUndo();
        SameJson(t,nativeBefore,Full(changed),"Native Undo restores masks, handles, processing and Pending");
        Undo.PerformRedo();SameJson(t,nativeAfter,Full(changed),"Native Redo restores every edited value");
        SameJson(t,nativeAfter,Full(codec.Read(codec.Write(changed))),"Redo -> save -> reopen");

        var nullable=codec.Read(bytes2);VectorOwner<VectorLayerBehaviour>(nullable).brushDraft=null;
        VectorOwner<SDFLayerBehaviour>(nullable).profile=new AnimationCurve(new Keyframe(0,.2f,0,float.PositiveInfinity),new Keyframe(1,.8f,float.PositiveInfinity,0));
        VectorOwner<PendingLayerBehaviour>(nullable).GetType().GetField("jobId",Instance).SetValue(VectorOwner<PendingLayerBehaviour>(nullable),null);
        SameJson(t,Full(nullable),Full(codec.Read(codec.Write(nullable))),"Null draft/job and step-curve tangents retained");

        var large=codec.Read(bytes2);var draft=VectorOwner<VectorLayerBehaviour>(large).brushDraft;
        draft.width=draft.height=VectorBrushDraft.MaxDimension;draft.coverage=new byte[VectorBrushDraft.MaxPixels];
        for(int i=0;i<draft.coverage.Length;i++)draft.coverage[i]=(byte)(i*13+i/1024);
        var largeLoaded=VectorOwner<VectorLayerBehaviour>(codec.Read(codec.Write(large))).brushDraft;
        t.Equal(draft.coverage.Length,largeLoaded.coverage.Length,"Maximum mask uses a blob, not a limited sequence");
        bool sameMask=true;for(int i=0;i<draft.coverage.Length;i++)sameMask &= draft.coverage[i]==largeLoaded.coverage[i];
        t.True(sameMask,"All 1048576 maximum-sized mask bytes survive binary roundtrip");

        var invalid=codec.Read(bytes2);var invalidVector=VectorOwner<VectorLayerBehaviour>(invalid);
        invalidVector.shapes[0].contours[0].points[1].id=invalidVector.shapes[0].contours[0].points[0].id;
        Throws<Exception>(t,()=>codec.Write(invalid),"Duplicate geometry IDs rejected");
        invalid=codec.Read(bytes2);VectorOwner<VectorLayerBehaviour>(invalid).brushDraft.coverage=new byte[1];
        Throws<Exception>(t,()=>codec.Write(invalid),"Mask dimensions validated");
        invalid=codec.Read(bytes2);VectorOwner<VectorLayerBehaviour>(invalid).referenceSize=new Vector2(float.NaN,256);
        Throws<Exception>(t,()=>codec.Write(invalid),"Nonfinite coordinate scale rejected");
        invalid=codec.Read(bytes2);VectorOwner<OutlineLayerBehaviour>(invalid).outlinePosition=(OutlineLayerBehaviour.OutlinePosition)999;
        Throws<Exception>(t,()=>codec.Write(invalid),"Unknown processing enum rejected");

        var bad=wire.DeepClone();VectorOwnerWireFields(bad,"whimtex.sdf")["threshold"]=256;
        Throws<Exception>(t,()=>Storage("DecodeJson",bad.ToString()),"Byte range cannot wrap silently");
        bad=wire.DeepClone();VectorOwnerWireFields(bad,"whimtex.vector")["brushDraft"]["$fields"]["width"]=1025;
        Throws<Exception>(t,()=>Storage("DecodeJson",bad.ToString()),"Oversized brush mask rejected");
        bad=wire.DeepClone();VectorOwnerWireFields(bad,"whimtex.vector")["shapes"]=Json.Parse("{\"v\":null}")["v"];
        Throws<Exception>(t,()=>Storage("DecodeJson",bad.ToString()),"Null geometry list rejected");
        for(int variant=0;variant<5;variant++) {
            var records=Storage("ReadRecords",bytes2);var layers=(Array)records.GetType().GetField("Layers",Instance).GetValue(records);
            foreach(var layer in layers) {
                var generator=layer.GetType().GetField("Generator",Instance).GetValue(layer);
                if(generator.GetType().GetProperty("Value",Instance).GetValue(generator) is SDFLayerBehaviour value) {
                    if(variant==0)value.TargetLayerId="missing";
                    if(variant==1)value.TargetLayerId=(string)layer.GetType().GetField("Id",Instance).GetValue(layer);
                    if(variant==2)value.miterLimit=65;
                    if(variant==3)value.contourMergeDistance=2.1f;
                    if(variant==4)value.encoding=SDFLayerBehaviour.OutputEncoding.MultiChannelData;
                    break;
                }
            }
            var corrupt=(byte[])Storage("EncodeRecords",records);
            Throws<Exception>(t,()=>codec.Read(corrupt),"Production reader rejects bad target/algorithm variant "+variant);
        }
        var independent=codec.Read(VectorOwnerWire(false));var sdf=VectorOwner<SDFLayerBehaviour>(independent);
        t.Equal((byte)173,sdf.threshold,"Independent wire freezes UInt32 byte field 5");
        t.Equal(4.5f,sdf.maxDistanceNormalization,"Independent wire freezes field 8");
        t.Equal(DistanceMetric.EuclideanAntialiased,sdf.metric,"Missing metric uses frozen default");
        t.Near(.5,sdf.profile.Evaluate(.5f),.000001,"Missing curve uses fixed linear profile");
        Throws<Exception>(t,()=>codec.Read(VectorOwnerWire(true)),"Unsupported required version rejected");
    });
    static byte[] VectorOwnerWire(bool future)
    {
        using var stream=new MemoryStream();using var w=new BinaryWriter(stream,Encoding.UTF8,true);
        void Var(uint x){while(x>=128){w.Write((byte)(x|128));x>>=7;}w.Write((byte)x);}
        void Tag(int id,uint kind)=>Var(((uint)id+1)<<5|kind);
        void Text(string text){var bytes=Encoding.UTF8.GetBytes(text);Var((uint)bytes.Length);w.Write(bytes);}
        void Header(string type,uint version,uint minimum){Text(type);Var(version);Var(minimum);}
        w.Write(new byte[]{87,84,82,87,1});Header("whimtex.document",1,1);
        Tag(0,3);w.Write(16);Tag(1,3);w.Write(12);Tag(3,9);Text("{}");
        Tag(4,19);Var(1);w.Write((byte)18);Header("",3,3);
        Tag(0,9);Text("frozen-sdf");Tag(7,18);Header("",1,1);Var(0);
        Tag(8,18);Header("whimtex.sdf",future?2u:1u,future?2u:1u);
        Tag(5,4);w.Write(173u);Tag(8,7);w.Write(4.5f);Var(0);Var(0);Var(0);w.Flush();return stream.ToArray();
    }
    public static string RunTypedVectorOwnerFiles() => TestContext.Run("Typed Vector/SDF/Outline/Pending: frozen pixels and TIFF save/reopen",t=>
    {
        using var codec=new VectorOwnerCodec();
        for(int i=0;i<4;i++) {
            var doc=codec.Read("render-"+i);var expected=Full(doc);var typed=codec.Read(codec.Write(doc));
            SameJson(t,expected,Full(typed),"Per-owner typed state "+i);
            var pixels=codec.owned.Track(typed.ComposeCanvas()).GetPixels();
            using(var stream=File.OpenRead(VectorOwnerFixtures+"render-"+i+".rgba"))using(var reader=new BinaryReader(stream)) {
                t.Equal((long)pixels.Length*16,stream.Length,"Reference dimensions "+i);
                bool visible=false;
                for(int p=0;p<pixels.Length;p++) {
                    visible|=pixels[p].a>.001f;
                    for(int c=0;c<4;c++)t.Near(reader.ReadSingle(),pixels[p][c],.00001,"Pre-migration render "+i+"/"+p+"/"+c);
                }
                t.Equal(i!=3,visible,"Pending contributes no pixels; the other owners render "+i);
            }
            string path=WhimTexDocumentFile.Save(typed,codec.owned.Folder()+"/vector-owner-"+i+".tiff");
            var loaded=codec.owned.Track(WhimTexDocumentFile.Load(path));
            SameJson(t,expected,Full(loaded),"Production TIFF retains owner "+i);
            var actual=codec.owned.Track(loaded.ComposeCanvas()).GetPixels();
            for(int p=0;p<pixels.Length;p++)for(int c=0;c<4;c++)t.Near(pixels[p][c],actual[p][c],.00001,"TIFF pixels "+i+"/"+p+"/"+c);
            WhimTexDocumentFile.Save(loaded,path);
            SameJson(t,expected,Full(codec.owned.Track(WhimTexDocumentFile.Load(path))),"Second save/reopen "+i);
        }
    });
}
