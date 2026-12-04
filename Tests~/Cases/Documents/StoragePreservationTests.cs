using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using DCFApixels.WhimTex;
using DCFApixels.WhimTex.Storage;
using UnityEditor;
using UnityEngine;
using WhimTex.Tests;
using static WhimTex.Tests.StorageContractTestAccess;

public static partial class DocumentVersioningTests
{
    static RecordSchema PreservationSchema(Type type) => (RecordSchema)(
        type.GetProperty("Schema", BindingFlags.Static | BindingFlags.NonPublic)?.GetValue(null)
        ?? type.GetField("Schema", BindingFlags.Static | BindingFlags.NonPublic)?.GetValue(null)
        ?? throw new MissingMemberException(type.FullName, "Schema"));
    sealed class ExtensionProbe : ITransferable, IStorageExtensible
    {
        public ExtensionData Extensions { get; set; }
        internal string Text;
        internal bool Future;
        public void Transfer(ReadWriter rw)
        {
            while(rw.Next()) {
                if(rw.FieldID==400 && Future) rw.Field(ref Text, "future");
                else if(rw.FieldID>400 || !Future) rw.EndWrite();
            }
        }
        internal static readonly RecordSchema<ExtensionProbe> Old = StorageContractTestAccess.Schema<ExtensionProbe>(
            "test.extension", _=>new ExtensionProbe(), new[]{Layout(1,1)});
        internal static readonly RecordSchema<ExtensionProbe> New = StorageContractTestAccess.Schema<ExtensionProbe>(
            "test.extension", _=>new ExtensionProbe {Future=true},new[]{Layout(1,1,Key(400,"future"))});
    }
    static ExtensionData FutureField(string text)
    {
        var writer=new StorageSerializer(new StorageRegistry().Register(ExtensionProbe.New));
        var value=new ExtensionProbe {Text=text,Future=true};using var stream=new MemoryStream();
        writer.WriteBinary(stream,ref value,ExtensionProbe.New);stream.Position=0;
        var result=new StorageSerializer(new StorageRegistry().Register(ExtensionProbe.Old)).ReadBinary(stream,ExtensionProbe.Old).Extensions;
        RasterSet(result,"SourceVersion",0);RasterSet(result,"MinimumReader",0);return result;
    }
    static string FutureValue(IStorageExtensible record)
    {
        if(record.Extensions==null)return null;
        var value=new ExtensionProbe {Extensions =record.Extensions.Clone()};
        // Probe the field independently of the enclosing record's version header.
        RasterSet(value.Extensions,"SourceVersion",0);RasterSet(value.Extensions,"MinimumReader",0);
        using var stream=new MemoryStream();
        new StorageSerializer(new StorageRegistry().Register(ExtensionProbe.Old)).WriteBinary(stream,ref value,ExtensionProbe.Old);
        stream.Position=0;
        return new StorageSerializer(new StorageRegistry().Register(ExtensionProbe.New)).ReadBinary(stream,ExtensionProbe.New).Text;
    }
    sealed class FutureVisitor
    {
        internal HashSet<string> Types;
        internal readonly List<string> Found=new();
        internal int index;
        internal void Visit(object visit,bool writing)
        {
            var record=(IStorageExtensible)RasterGet(visit,"Record");
            var schema=(RecordSchema)RasterGet(visit,"Schema");
            if(writing && Types.Contains(schema.TypeId))record.Extensions=FutureField(schema.TypeId+":"+index++);
            if(!writing && record.Extensions!=null)Found.Add(FutureValue(record));
        }
        internal void Attach(StorageSerializer serializer)
        {
            var property=typeof(StorageSerializer).GetProperty("Observer",Instance);
            property.SetValue(serializer,Delegate.CreateDelegate(property.PropertyType,this,GetType().GetMethod("Visit",Instance)));
        }
    }
    static byte[] FutureWrite(object record,Type adapter,FutureVisitor visitor)
    {
        var schema=PreservationSchema(record.GetType());
        var registry=(StorageRegistry)adapter.GetField("Registry",BindingFlags.Static|BindingFlags.NonPublic).GetValue(null);
        var serializer=new StorageSerializer(registry);visitor.Attach(serializer);
        using var stream=new MemoryStream();
        Invoke(Array.Find(typeof(StorageSerializer).GetMethods(),m=>m.Name=="WriteBinary"&&m.GetParameters().Length==3).MakeGenericMethod(record.GetType()),serializer,stream,record,schema);
        return stream.ToArray();
    }
    static object FutureRead(byte[] bytes,Type adapter,Type recordType,FutureVisitor visitor)
    {
        var schema=PreservationSchema(recordType);
        var registry=(StorageRegistry)adapter.GetField("Registry",BindingFlags.Static|BindingFlags.NonPublic).GetValue(null);
        var serializer=new StorageSerializer(registry);visitor.Attach(serializer);
        using var stream=new MemoryStream(bytes,false);
        return Invoke(Array.Find(typeof(StorageSerializer).GetMethods(),m=>m.Name=="ReadBinary"&&m.GetParameters().Length==2).MakeGenericMethod(recordType),serializer,stream,schema);
    }
    static List<string> PreservedMarkers(byte[] bytes)
    {
        var visitor=new FutureVisitor();FutureRead(bytes,StorageAdapter,StorageAdapter.GetNestedType("DocumentRecord",BindingFlags.NonPublic),visitor);
        visitor.Found.Sort(StringComparer.Ordinal);return visitor.Found;
    }
    static void CheckMarkers(TestContext t,List<string> expected,WhimTexDocument doc,string message)
    {
        using var c=new WhimTexDocumentContainer();var actual=PreservedMarkers(RasterWrite(doc,c));
        t.Equal(string.Join("|",expected),string.Join("|",actual),message);
        t.Equal("AQIDBAU=",Convert.ToBase64String(c.Get("future-resource")),"Unknown resource retained");
    }
    static string LayerMarkers(byte[] bytes)
    {
        var visitor=new FutureVisitor();var record=FutureRead(bytes,StorageAdapter,StorageAdapter.GetNestedType("DocumentRecord",BindingFlags.NonPublic),visitor);
        var entries=new List<string>();
        foreach(var layer in (IEnumerable)RasterGet(record,"Layers"))
            entries.Add(RasterGet(layer,"Id")+":"+FutureValue((IStorageExtensible)layer)+":"+FutureValue((IStorageExtensible)RasterGet(layer,"Generator")));
        entries.Sort(StringComparer.Ordinal);return string.Join("|",entries);
    }
    public static string RunStoragePreservation()=>TestContext.Run("Forward storage fields, resources, copy and Undo",t=>
    {
        using var owned=new Owned();var source=DocumentFixture(owned,1);
        source.layers.Add(new Layer(new ColorFillLayerBehaviour()){layerName="Second"});Call(source,"NormalizeModel");
        using var resources=new WhimTexDocumentContainer();var bytes=RasterWrite(source,resources);
        var record=Storage("ReadRecords",bytes);
        var writer=new FutureVisitor {Types=new HashSet<string>{"whimtex.document","whimtex.layer","whimtex.color"}};
        bytes=FutureWrite(record,StorageAdapter,writer);
        t.True(writer.index>=5,"Injected nested future fields");
        resources.Set("future-resource",new byte[]{1,2,3,4,5});
        var commentAdapter=RasterType("CommentStorage");var commentType=commentAdapter.GetNestedType("CommentsRecord",BindingFlags.NonPublic);
        var comments=Activator.CreateInstance(commentType,true);RasterSet(comments,"Values",source.comments);
        var cw=new FutureVisitor {Types=new HashSet<string>{"whimtex.comments","whimtex.comment","whimtex.comment-message"}};
        resources.Set("comments",FutureWrite(comments,commentAdapter,cw));
        var expected=PreservedMarkers(bytes);
        var expectedOwners=LayerMarkers(bytes);
        var old=owned.Track(RasterRead(bytes,resources));
        CheckMarkers(t,expected,old,"New → old → new retains fields");
        old.layers.Reverse();old.layers[0].layerName="Edited in old editor";old.pixelScale=1.25f;
        CheckMarkers(t,expected,old,"Reordering owners and editing known fields");
        using(var c=new WhimTexDocumentContainer())t.Equal(expectedOwners,LayerMarkers(RasterWrite(old,c)),"Fields stay attached to the same layer IDs");
        using(var encoded=new WhimTexDocumentContainer()) {
            RasterWrite(old,encoded);var cv=new FutureVisitor();FutureRead(encoded.Get("comments"),commentAdapter,commentType,cv);
            t.Equal(cw.index,cv.Found.Count,"Ephemeral comment adapters retain unknown fields");
        }
        Undo.IncrementCurrentGroup();Undo.RegisterCompleteObjectUndo(old,"Unknown field regression");
        old.layers[0].layerName="Undo target";Undo.FlushUndoRecordObjects();Undo.PerformUndo();
        CheckMarkers(t,expected,old,"Native Undo preserves fields/resources");Undo.PerformRedo();
        CheckMarkers(t,expected,old,"Native Redo preserves fields/resources");
        var copy=owned.Track((WhimTexDocument)Invoke(typeof(WhimTexDocumentFile).GetMethod("CreateEditableCopy",BindingFlags.Static|BindingFlags.NonPublic),null,old,false));
        CheckMarkers(t,expected,copy,"Editable document copy");
        var selected=copy.layers[0];var originalId=selected.Id;
        var copies=(Dictionary<Layer,Layer>)Call(copy,"DuplicateLayersForAgent",new List<Layer>{selected},true);
        t.True(copies[selected].Id!=originalId,"Duplicate has independent identity");
        using(var c=new WhimTexDocumentContainer()) {
            var after=PreservedMarkers(RasterWrite(copy,c));t.Equal(expected.Count+2,after.Count,"Duplicate retains layer and behaviour extensions");
        }
        Undo.PerformUndo();CheckMarkers(t,expected,copy,"Undo duplication");Undo.PerformRedo();
        using(var c=new WhimTexDocumentContainer())t.Equal(expected.Count+2,PreservedMarkers(RasterWrite(copy,c)).Count,"Redo duplication");
        Throws<WhimTexDocumentException>(t,()=>WhimTexDocumentJson.Write(old),"Lossy authoring export requires opt-in");
        t.True(WhimTexDocumentJson.Write(old,new WhimTexJsonWriteOptions {AllowDataLoss=true}).Json.Length>0,"Explicit authoring export");
        // A compatible future header survives even without new fields at that level.
        using var futureResources=new WhimTexDocumentContainer();
        var future=(IStorageExtensible)Storage("ReadRecords",RasterWrite(source,futureResources));
        future.Extensions=FutureField("future-version");RasterSet(future.Extensions,"SourceVersion",4);RasterSet(future.Extensions,"MinimumReader",3);
        using(var c=new WhimTexDocumentContainer()) {
            var f=owned.Track(RasterRead((byte[])Storage("EncodeRecords",future),c));
            var probe=new FutureVisitor();var round=(IStorageExtensible)FutureRead(RasterWrite(f,c),StorageAdapter,future.GetType(),probe);
            t.Equal(4,(int)RasterGet(round.Extensions,"SourceVersion"),"Preserved future version");
        }
        string folder="Assets/WhimTexPreservationTest_"+Guid.NewGuid().ToString("N");
        AssetDatabase.CreateFolder("Assets",Path.GetFileName(folder));string path=folder+"/roundtrip.tiff";
        try {
            WhimTexDocumentFile.Save(old,path);var reopened=owned.Track(WhimTexDocumentFile.Load(path));
            CheckMarkers(t,expected,reopened,"TIFF reopen");WhimTexDocumentFile.Save(reopened,path);
            CheckMarkers(t,expected,owned.Track(WhimTexDocumentFile.Load(path)),"Second TIFF reopen");
            // Encoding normalization recaptures the model before committing the carrier.
            // Retained fields/resources must survive that second capture as well.
            reopened.outputPrecision=WhimTexOutputPrecision.Float32;
            WhimTexDocumentFile.SetOutputSrgb(reopened,true);
            WhimTexDocumentFile.Save(reopened,path);
            t.True(!WhimTexDocumentFile.GetOutputSrgb(reopened),"Float TIFF commits linear encoding");
            var linear=owned.Track(WhimTexDocumentFile.Load(path));
            CheckMarkers(t,expected,linear,"Float TIFF retains future fields/resources");
            byte[] saved=File.ReadAllBytes(path);var stamp=File.GetLastWriteTimeUtc(path);
            WhimTexDocumentFile.Save(reopened,path);
            t.Equal(stamp,File.GetLastWriteTimeUtc(path),"Float TIFF unchanged save keeps timestamp");
            t.Equal(Convert.ToBase64String(saved),Convert.ToBase64String(File.ReadAllBytes(path)),"Float TIFF unchanged save keeps bytes");
        } finally {AssetDatabase.DeleteAsset(folder);}
    });

    public static string RunStoragePreservationResources()=>TestContext.Run("Forward resources and anonymous collection guards",t=>
    {
        using var owned=new Owned();var source=RasterFixture(owned,1);
        using var resources=new WhimTexDocumentContainer();var normal=RasterWrite(source,resources);
        byte[] pixels=(byte[])resources.Get("texture:0").Clone();
        var writer=new FutureVisitor {Types=new HashSet<string>{"whimtex.curve-key"}};
        byte[] future=FutureWrite(Storage("ReadRecords",normal),StorageAdapter,writer);
        t.True(writer.index>0,"Injected unknown curve-key fields");
        var old=owned.Track(RasterRead(future,resources));
        using var saved=new WhimTexDocumentContainer();byte[] next=RasterWrite(old,saved);
        t.Equal(writer.index,PreservedMarkers(next).Count,"Anonymous key extensions survive unchanged");
        t.Equal(Convert.ToBase64String(pixels),Convert.ToBase64String(saved.Get("texture:0")),"Original pixel block is not overwritten");
        using var secondInput=RasterCopy(saved);var reopened=owned.Track(RasterRead(next,secondInput));
        using var second=new WhimTexDocumentContainer();RasterWrite(reopened,second);
        t.Equal(saved.Count,second.Count,"Unchanged roundtrip does not accumulate resource blocks");
        foreach(string name in saved.Names)t.Equal(Convert.ToBase64String(saved.Get(name)),Convert.ToBase64String(second.Get(name)),"Resource bytes "+name);
        var drawing=(DrawingLayerBehaviour)old.layers.Find(l=>l.Behaviour is DrawingLayerBehaviour).Behaviour;
        var dynamics=RasterGet(drawing,"brushDynamics");
        var pressure=RasterGet(dynamics,"pressureSize");var curve=(AnimationCurve)RasterGet(pressure,"curve");
        var keys=curve.keys;keys[0].value+=.125f;curve.keys=keys;
        using(var refused=new WhimTexDocumentContainer())
            Throws<WhimTexDocumentException>(t,()=>RasterWrite(old,refused),"Ambiguous changed key does not inherit somebody else's fields");
        // The ordinary path must remain usable after native Undo creates an empty serialized sidecar.
        Undo.RegisterCompleteObjectUndo(source,"Ordinary document Undo");source.pixelScale=7;Undo.FlushUndoRecordObjects();Undo.PerformUndo();
        using(var c=new WhimTexDocumentContainer())t.True(RasterWrite(source,c).Length>0,"Ordinary Undo has no preservation requirement");
        // Invalid retained payloads cannot bypass normal wire validation after Unity serialization.
        var state=RasterGet(reopened,"storagePreservation");var entries=(IList)RasterGet(state,"entries");
        var fields=(IList)RasterGet(entries[0],"fields");var payload=(byte[])RasterGet(fields[0],"bytes");payload[0]=0;
        using(var c=new WhimTexDocumentContainer())Throws<StorageException>(t,()=>RasterWrite(reopened,c),"Malformed retained field rejected");
    });

    public static string RunStoragePreservationGraphs()=>TestContext.Run("Forward graph/FX fields follow stable IDs",t=>
    {
        using var owned=new Owned();
        var source=owned.Track((WhimTexDocument)Invoke(typeof(TypedGraphStorageTests).GetMethod("Fixture",BindingFlags.Static|BindingFlags.NonPublic),null));
        var effect=owned.Track(ScriptableObject.CreateInstance<ShaderFX>());effect.hideFlags=HideFlags.HideAndDontSave;
        Call(effect,"RestoreStorage",Guid.NewGuid().ToString("N"),"Forward FX",false,
            new ShaderProgram {mode=ShaderProgramMode.Graph,draftGraph=ShaderGraph.CreateDefault(),workingGraph=ShaderGraph.CreateDefault()});
        source.layers[0].fx.Add(effect);Call(source,"AdoptAgentShaderFX",effect,null);Call(source,"NormalizeModel");
        using var resources=new WhimTexDocumentContainer();var record=Storage("ReadRecords",RasterWrite(source,resources));
        var writer=new FutureVisitor {Types=new HashSet<string>{"whimtex.graph-node","whimtex.shader-parameter","whimtex.fx"}};
        byte[] future=FutureWrite(record,StorageAdapter,writer);resources.Set("future-resource",new byte[]{1,2,3,4,5});
        var expected=PreservedMarkers(future);t.True(expected.Count>50,"Injected graph nodes and parameters");
        var old=owned.Track(RasterRead(future,resources));
        var shader=(ShaderLayerBehaviour)old.layers[0].Behaviour;
        shader.program.draftGraph.nodes.Reverse();shader.program.draftGraph.parameters.Reverse();
        CheckMarkers(t,expected,old,"Graph reordering preserves node/parameter fields");
        var duplicate=(Dictionary<Layer,Layer>)Call(old,"DuplicateLayersForAgent",new List<Layer>{old.layers[0]},true);
        using(var c=new WhimTexDocumentContainer())t.Equal(expected.Count*2,PreservedMarkers(RasterWrite(old,c)).Count,"Layer and independent FX copies retain nested fields");
        Undo.PerformUndo();CheckMarkers(t,expected,old,"Undo graph and FX copy");
    });
}
