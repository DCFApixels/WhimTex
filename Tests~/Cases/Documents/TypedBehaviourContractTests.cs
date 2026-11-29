using System;
using System.Collections.Generic;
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
    const string BehaviourFixtures = "Packages/com.dcfapixels.whimtex/Tests~/Fixtures/StorageBehavioursV4/";
    sealed class BehaviourCodec : IDisposable
    {
        internal readonly Owned owned = new Owned();
        readonly WhimTexDocumentContainer container = new WhimTexDocumentContainer();
        readonly Type codec = typeof(WhimTexDocument).Assembly.GetType("DCFApixels.WhimTex.WhimTexDocumentSerializer", true);
        internal byte[] Write(WhimTexDocument document) => (byte[])Invoke(codec.GetMethod("Serialize", BindingFlags.Static|BindingFlags.Public), null, document, container);
        internal WhimTexDocument Read(byte[] bytes)
        {
            var result = Invoke(codec.GetMethod("Deserialize", BindingFlags.Static|BindingFlags.Public), null, bytes, container, typeof(WhimTexDocument), null, false);
            return owned.Track((WhimTexDocument)result.GetType().GetProperty("Model", Instance).GetValue(result));
        }
        internal WhimTexDocument Read(string name) => Read(File.ReadAllBytes(BehaviourFixtures+name+".bin"));
        public void Dispose() { owned.Dispose(); container.Dispose(); }
    }
    static Layer BehaviourLayer<T>(WhimTexDocument doc) where T : LayerBehaviour => doc.layers.Find(x=>x.Behaviour is T);

    public static string RunTypedBehaviours() => TestContext.Run("Typed behaviours: frozen migration, complete state, references, copy and Undo", t=>
    {
        using var codec=new BehaviourCodec();
        var manifest=Json.Parse(File.ReadAllText(BehaviourFixtures+"manifest.json"));
        using(var sha=SHA256.Create())for(int i=0;i<manifest["files"].Count;i++) {
            var file=manifest["files"][i];var bytes=File.ReadAllBytes(BehaviourFixtures+(string)file["file"]);
            t.Equal((string)file["sha256"],BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","").ToLowerInvariant(),"Authenticate frozen behaviour "+(string)file["file"]);
        }
        var doc=codec.Read("before-behaviours");
        var expected=Json.Parse(File.ReadAllText(BehaviourFixtures+"before-behaviours-model.json"));
        SameJson(t,expected,Full(doc),"Old JSON-bridge behaviours migrate without changing a field");
        var bytes2=codec.Write(doc);var loaded=codec.Read(bytes2);
        SameJson(t,expected,Full(loaded),"Typed binary retains every active and inactive setting");
        SameJson(t,expected,Full(doc),"Writing never changes the source");
        var wire=Json.Parse((string)Storage("EncodeRecordsJson",Storage("ReadRecords",bytes2)));
        t.True(!wire.ToString().Contains("whimtex.behaviour-json"),"All nine owners and nested Shapes bypass JSON bridge");
        using(var diagnostic=WhimTexDocumentJson.Read(new Json(Storage("DecodeJson",wire.ToString())).ToString(),false))
            SameJson(t,expected,Full(diagnostic.Document),"The same Transfer works through streaming JSON");
        string[] ids={"gradient","shape","group","booleangroup","morphgroup","blur","sharpen","normalmap","makeseamless"};
        foreach(var id in ids)t.True(wire.ToString().Contains("whimtex."+id+"\""),"Registered stable type "+id);
        var shape=(ShapeLayerBehaviour)BehaviourLayer<ShapeLayerBehaviour>(loaded).Behaviour;
        shape.polygonCorners=new[] {new ShapeLayerBehaviour.Corner(.12f),new ShapeLayerBehaviour.Corner(.23f),new ShapeLayerBehaviour.Corner(.03f),new ShapeLayerBehaviour.Corner(.04f),new ShapeLayerBehaviour.Corner(.05f)};
        shape.dashPattern=new List<float>(); shape.strokeGradient=null;
        var gradient=(GradientLayerBehaviour)BehaviourLayer<GradientLayerBehaviour>(loaded).Behaviour;
        gradient.circularWrapMode=GradientLayerBehaviour.WrapMode.PingPong;
        gradient.mesh.hueChroma=new float[gradient.mesh.colors.Length];
        gradient.mesh.hueChroma[3]=.25f;
        var normal=(NormalMapLayerBehaviour)BehaviourLayer<NormalMapLayerBehaviour>(loaded).Behaviour;
        normal.flipX=true;normal.strength=7.25f;normal.gamma=.7f;normal.largeDetail=.31f;
        var transition=((MorphGroupLayerBehaviour)BehaviourLayer<MorphGroupLayerBehaviour>(loaded).Behaviour).transitions[0];
        transition.marcoAnchors.Add(new MorphAnchor {from=new Vector2(.2f,.7f),to=new Vector2(.3f,.8f),radius=.15f});
        transition.nodes.Add(new MorphGuideNode {from=transition.segments[0].fromStart,to=transition.segments[0].toStart,smooth=true});
        transition.segments[0].startNode=1;
        transition.guides.Add(new MorphGuidePath {
            from=new List<MorphPathKnot> {new MorphPathKnot {position=new Vector2(.1f,.1f),outTangent=new Vector2(.1f,.05f),smooth=true},new MorphPathKnot {position=new Vector2(.9f,.6f),inTangent=new Vector2(-.2f,0)}},
            to=new List<MorphPathKnot> {new MorphPathKnot {position=new Vector2(.2f,.2f),outTangent=new Vector2(.2f,0)},new MorphPathKnot {position=new Vector2(.8f,.8f),inTangent=new Vector2(-.1f,0)}},
            radius=.3f,correction=MorphGuideCorrection.Create(MorphCorrectionMode.MatchTone),marks=new List<Vector2> {new Vector2(.3f,.6f)} });
        var authored=Full(loaded); var changed=codec.Read(codec.Write(loaded));
        SameJson(t,authored,Full(changed),"Null, empty and inactive nested settings retained");
        var copy=codec.owned.Track((WhimTexDocument)Invoke(typeof(WhimTexDocumentFile).GetMethod("CreateEditableCopy",BindingFlags.Static|BindingFlags.NonPublic),null,changed,false));
        SameJson(t,authored,Full(copy),"Editable copy retains values and target/key links");
        var copiedGradient=(GradientLayerBehaviour)BehaviourLayer<GradientLayerBehaviour>(copy).Behaviour;
        t.True(!ReferenceEquals(copiedGradient.mesh,gradient.mesh)&&!ReferenceEquals(copiedGradient.mesh.colors,gradient.mesh.colors),"Mesh arrays are independently owned");
        copiedGradient.mesh.colors[0]=Color.green;
        SameJson(t,authored,Full(changed),"Copy edits cannot affect the source");

        // Native inline serialization materializes null fields. Normalize before native Undo baseline.
        EditorJsonUtility.FromJsonOverwrite(EditorJsonUtility.ToJson(changed),changed);
        Call(changed,"NormalizeModel"); var beforeUndo=Full(changed);
        Undo.IncrementCurrentGroup();Undo.RegisterCompleteObjectUndo(changed,"Owned typed behaviour edit");
        ((GradientLayerBehaviour)BehaviourLayer<GradientLayerBehaviour>(changed).Behaviour).circularStartAngle=91;
        ((ShapeLayerBehaviour)BehaviourLayer<ShapeLayerBehaviour>(changed).Behaviour).strokeWidth=3.25f;
        ((MorphGroupLayerBehaviour)BehaviourLayer<MorphGroupLayerBehaviour>(changed).Behaviour).transitions[0].duration=2.75f;
        var blurLayer=BehaviourLayer<BlurLayerBehaviour>(changed);
        ((BlurLayerBehaviour)blurLayer.Behaviour).TargetLayerId=BehaviourLayer<ShapeLayerBehaviour>(changed).Id;
        var redoExpected=Full(changed);
        Undo.FlushUndoRecordObjects();Undo.PerformUndo();
        SameJson(t,beforeUndo,Full(changed),"Native Undo restores nested values, Morph keys and target links");
        Undo.PerformRedo();SameJson(t,redoExpected,Full(changed),"Native Redo restores the complete edit");
        SameJson(t,Full(changed),Full(codec.Read(codec.Write(changed))),"Redo -> binary save -> reopen");

        var invalid=codec.Read(bytes2);
        ((BlurLayerBehaviour)BehaviourLayer<BlurLayerBehaviour>(invalid).Behaviour).TargetLayerId="missing";
        Throws<Exception>(t,()=>codec.Write(invalid),"Writing a missing processing input is rejected");
        var bad=wire.DeepClone();var layers=bad["$root"]["$fields"]["layers"]["$items"];
        Json blur=null;for(int i=0;i<layers.Count;i++)if((string)layers[i]["$fields"]["behaviour"]["$type"]=="whimtex.blur") {blur=layers[i]["$fields"]["behaviour"]["$fields"];break;}
        t.True(blur!=null,"Find typed Blur record");blur["targetLayerId"]="missing";
        var brokenTree=new Json(Storage("DecodeJson",bad.ToString()));
        ReadRejected(t,brokenTree,"Typed sparse restore must not bypass input reference checks");
        var invalidRecord=Storage("ReadRecords",bytes2);
        var storedLayers=(Array)invalidRecord.GetType().GetField("Layers",Instance).GetValue(invalidRecord);
        foreach(var record in storedLayers) {
            var generator=record.GetType().GetField("Generator",Instance).GetValue(record);
            if(generator.GetType().GetProperty("Value",Instance).GetValue(generator) is BlurLayerBehaviour target) {
                target.TargetLayerId="missing";break;
            }
        }
        var malformed=(byte[])Storage("EncodeRecords",invalidRecord);
        Throws<Exception>(t,()=>codec.Read(malformed),"Production binary reader validates typed target references before binding");
        var finite=codec.Read(bytes2);
        ((GradientLayerBehaviour)BehaviourLayer<GradientLayerBehaviour>(finite).Behaviour).circularStartAngle=float.NaN;
        Throws<Exception>(t,()=>codec.Write(finite),"Nonfinite typed float rejected");
        var meshDoc=codec.Read(bytes2);
        ((GradientLayerBehaviour)BehaviourLayer<GradientLayerBehaviour>(meshDoc).Behaviour).mesh.positions=new Vector2[1];
        Throws<Exception>(t,()=>codec.Write(meshDoc),"Malformed mesh dimensions rejected");
        var morphDoc=codec.Read(bytes2);
        ((MorphGroupLayerBehaviour)BehaviourLayer<MorphGroupLayerBehaviour>(morphDoc).Behaviour).transitions[0].segments[0].startNode=999;
        Throws<Exception>(t,()=>codec.Write(morphDoc),"Invalid nested Morph guide reference rejected");
        var typeDoc=codec.Read(bytes2);
        ((NormalMapLayerBehaviour)BehaviourLayer<NormalMapLayerBehaviour>(typeDoc).Behaviour).sourceChannel=(NormalMapLayerBehaviour.HeightChannel)999;
        Throws<Exception>(t,()=>codec.Write(typeDoc),"Unknown typed enum rejected");

        var independent=codec.Read(BehaviourWire(false));
        var v1=(GradientLayerBehaviour)independent.layers[0].Behaviour;
        t.Equal(2.75f,v1.circularRepetitions,"Independent bytes freeze Gradient field 4");
        t.Equal(37f,v1.circularStartAngle,"Independent bytes freeze Gradient field 5");
        t.Equal(GradientLayerBehaviour.GradientType.Linear,v1.gradientType,"Omitted field uses frozen v1 default");
        t.Equal(1,v1.mesh.columns,"Omitted nested record uses frozen mesh defaults");
        t.Equal(Color.white,v1.gradient.Evaluate(0),"Omitted palette begins white");
        t.Equal(Color.black,v1.gradient.Evaluate(1),"Omitted palette ends black");
        Throws<Exception>(t,()=>codec.Read(BehaviourWire(true)),"Unsupported required behaviour version is rejected");
        var nullCorners=wire.DeepClone();
        nullCorners["$root"]["$fields"]["layers"]["$items"][1]["$fields"]["behaviour"]["$fields"]["rectangleCorners"]=Json.Parse("{\"v\":null}")["v"];
        Throws<Exception>(t,()=>Storage("DecodeJson",nullCorners.ToString()),"Explicit null corners are rejected like the previous reader");
        var badCorner=wire.DeepClone();
        badCorner["$root"]["$fields"]["layers"]["$items"][1]["$fields"]["behaviour"]["$fields"]["outerCorner"]["$fields"]["amount"]=1.5;
        Throws<Exception>(t,()=>Storage("DecodeJson",badCorner.ToString()),"Corner range validation retained");
        var badFreeform=wire.DeepClone();
        badFreeform["$root"]["$fields"]["layers"]["$items"][1]["$fields"]["behaviour"]["$fields"]["freeform"]["$fields"]["points"]=Json.Parse("{\"v\":null}")["v"];
        Throws<Exception>(t,()=>Storage("DecodeJson",badFreeform.ToString()),"Inactive Freeform validation retained");
        var large=codec.Read("render-1");var largeShape=(ShapeLayerBehaviour)large.layers[0].Behaviour;
        largeShape.dashPattern=new List<float>(new float[65537]);
        for(int i=0;i<largeShape.dashPattern.Count;i++)largeShape.dashPattern[i]=1;
        var largeExpected=Full(large);var largeBytes=codec.Write(large);
        SameJson(t,largeExpected,Full(codec.Read(largeBytes)),"Existing oversized lists remain writable through the strict bridge");
        t.True(((string)Storage("EncodeRecordsJson",Storage("ReadRecords",largeBytes))).Contains("whimtex.behaviour-json"),"Large list fallback keeps binary sequence limits unchanged");
    });

    // Deliberately independent of the schema implementation; freezes field numbers and wire kinds.
    static byte[] BehaviourWire(bool future)
    {
        using var stream=new MemoryStream();using var w=new BinaryWriter(stream,Encoding.UTF8,true);
        void Var(uint x) {while(x>=128){w.Write((byte)(x|128));x>>=7;}w.Write((byte)x);}
        void Tag(int id,uint kind)=>Var(((uint)id+1)<<5|kind);
        void Text(string value){var bytes=Encoding.UTF8.GetBytes(value);Var((uint)bytes.Length);w.Write(bytes);}
        void Header(string type,uint version,uint minimum){Text(type);Var(version);Var(minimum);}
        w.Write(new byte[]{87,84,82,87,1});Header("whimtex.document",1,1);
        Tag(0,3);w.Write(16);Tag(1,3);w.Write(12);Tag(3,9);Text("{}");
        Tag(4,19);Var(1);w.Write((byte)18);Header("",3,3);
        Tag(0,9);Text("frozen-gradient");Tag(7,18);Header("",1,1);Var(0);
        Tag(8,18);Header("whimtex.gradient",future?2u:1u,future?2u:1u);
        Tag(4,7);w.Write(2.75f);Tag(5,7);w.Write(37f);Var(0);Var(0);Var(0);w.Flush();return stream.ToArray();
    }

    public static string RunTypedBehaviourFile() => TestContext.Run("Typed behaviours: production TIFF save/reopen and pre-change pixel references",t=>
    {
        using var codec=new BehaviourCodec();
        for(int i=0;i<9;i++) {
            var doc=codec.Read("render-"+i);var expected=Full(doc);
            var bytes=codec.Write(doc);var typed=codec.Read(bytes);
            SameJson(t,expected,Full(typed),"Per-owner model "+i);
            var rendered=codec.owned.Track(typed.ComposeCanvas()).GetPixels();
            using(var stream=File.OpenRead(BehaviourFixtures+"render-"+i+".rgba"))using(var reader=new BinaryReader(stream)) {
                t.Equal((long)rendered.Length*16,stream.Length,"Pixel reference size "+i);
                for(int p=0;p<rendered.Length;p++)for(int c=0;c<4;c++)t.Near(reader.ReadSingle(),rendered[p][c],.00001,"Frozen render "+i+"/"+p+"/"+c);
            }
            string path=WhimTexDocumentFile.Save(typed,codec.owned.Folder()+"/behaviour-"+i+".tiff");
            var reopened=codec.owned.Track(WhimTexDocumentFile.Load(path));
            SameJson(t,expected,Full(reopened),"Production TIFF preserves owner "+i);
            var pixels=codec.owned.Track(reopened.ComposeCanvas()).GetPixels();
            for(int p=0;p<pixels.Length;p++)for(int c=0;c<4;c++)t.Near(rendered[p][c],pixels[p][c],.00001,"TIFF pixels "+i+"/"+p+"/"+c);
            WhimTexDocumentFile.Save(reopened,path);
            SameJson(t,expected,Full(codec.owned.Track(WhimTexDocumentFile.Load(path))),"Second save and reopen "+i);
        }
    });
}
