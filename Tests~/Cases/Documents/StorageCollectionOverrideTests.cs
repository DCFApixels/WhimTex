using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using DCFApixels.WhimTex.Storage;
using Unity.Collections;
using WhimTex.Tests;
using Registration = DCFApixels.WhimTex.Storage.Storage;

public static class StorageCollectionOverrideTests
{
    [StorageRecord("test.collection-override")]
    public sealed class Owner<T> : AttributedStorageObject
    { [StorageField(0,"value")] public T Value; }
    public sealed class Explicit<T> : StorageObject
    {
        public T Value;
        public override void Transfer(ReadWriter rw)
        { while(rw.Next()) switch(rw.FieldID) { case 0: rw.Items(ref Value); break; default:rw.EndWrite();break; } }
    }
    static byte[] Write<T>(StorageSerializer s,T value,RecordSchema<T> schema) where T:ITransferable
    { using var stream=new MemoryStream();s.WriteBinary(stream,ref value,schema);return stream.ToArray(); }
    static string Json<T>(StorageSerializer s,T value,RecordSchema<T> schema) where T:ITransferable
    { using var text=new StringWriter(CultureInfo.InvariantCulture);s.WriteJson(text,ref value,schema);return text.ToString(); }
    static void Same(TestContext t,byte[] expected,byte[] actual,string label)
    { t.Equal(Convert.ToBase64String(expected),Convert.ToBase64String(actual),label); }

    public static string Run()=>TestContext.Run("Cached collection handlers retain live overrides and explicit encoding semantics",t=>
    {
        Check(t,x=>new[]{(long)x},v=>(int)v[0]);
        Check(t,x=>new List<int>{x},v=>v[0]);
        Check(t,x=>new HashSet<int>{x},v=>{foreach(int x in v)return x;throw new Exception("empty set");});
        Check(t,x=>new Queue<int>(new[]{x}),v=>v.Peek());
        Check(t,x=>new Stack<int>(new[]{x}),v=>v.Peek());
        Check(t,x=>new Dictionary<int,int>{{0,x}},v=>v[0]);
        Check(t,x=>new int[,]{{x}},v=>v[0,0]);
        var arrays=new List<NativeArray<int>>();var lists=new List<NativeList<int>>();
        try
        {
            Check(t,x=>{var v=new NativeArray<int>(1,Allocator.Persistent);arrays.Add(v);v[0]=x;return v;},v=>v[0]);
            Check(t,x=>{var v=new NativeList<int>(1,Allocator.Persistent);lists.Add(v);v.Add(x);return v;},v=>v[0]);
        }
        finally
        {
            foreach(var v in arrays)if(v.IsCreated)v.Dispose();
            foreach(var v in lists)if(v.IsCreated)v.Dispose();
        }
        Encodings(t);
    });

    static void Check<T>(TestContext t,Func<int,T> create,Func<T,int> read)
    {
        string label=typeof(T).ToString();
        var schema=AttributedStorage.Schema<Owner<T>>();
        var explicitSchema=new RecordSchema<Explicit<T>>(schema.TypeId,_=>new Explicit<T>(),
            new[]{new RecordLayout(1,1,new FieldKey(0,"value"))});
        var s=new StorageSerializer(new StorageRegistry().Register(schema).Seal());
        var original=new Owner<T>{Value=create(19)};var items=new Explicit<T>{Value=original.Value};
        byte[] binary=Write(s,original,schema);string json=Json(s,original,schema);
        Same(t,binary,Write(s,items,explicitSchema),label+" ordinary Field/Items binary");
        t.Equal(json,Json(s,items,explicitSchema),label+" ordinary Field/Items JSON");
        int calls=0,replacementCalls=0;
        TransferItem<T> transfer=(ReadWriter rw,ref T value)=>
        {
            calls++;
            int scalar=rw.IsReading?0:read(value);rw.Scalar(ref scalar);
            if(rw.IsReading)value=create(scalar);
        };
        try
        {
            Registration.RegisterValueAdapter(StorageLayouts.Int32,transfer);
            calls=0;
            byte[] overridden=Write(s,original,schema);
            t.Equal(1,calls,label+" cached attribute write invokes override once");
            var restored=s.ReadBinary(new MemoryStream(overridden),schema);
            t.Equal(19,read(restored.Value),label+" binary override value");
            t.Equal(2,calls,label+" cached attribute read invokes override once");
            calls=0;
            string overriddenJson=Json(s,original,schema);
            restored=s.ReadJson(new StringReader(overriddenJson),schema);
            t.Equal(19,read(restored.Value),label+" JSON override value");
            t.Equal(2,calls,label+" JSON write/read override count");
            calls=0;
            Same(t,binary,Write(s,items,explicitSchema),label+" explicit Items bypasses override");
            t.Equal(json,Json(s,items,explicitSchema),label+" explicit Items JSON bypasses override");
            var binaryItems=s.ReadBinary(new MemoryStream(binary),explicitSchema).Value;
            try { t.Equal(19,read(binaryItems),label+" explicit binary read"); }
            finally { if(binaryItems is IDisposable disposable)disposable.Dispose(); }
            var jsonItems=s.ReadJson(new StringReader(json),explicitSchema).Value;
            try { t.Equal(19,read(jsonItems),label+" explicit JSON read"); }
            finally { if(jsonItems is IDisposable disposable)disposable.Dispose(); }
            t.Equal(0,calls,label+" explicit reads also bypass override");
            Registration.RegisterValueAdapter<T>(StorageLayouts.Int32,(ReadWriter rw,ref T value)=>{replacementCalls++;transfer(rw,ref value);},true);
            calls=0;replacementCalls=0;
            Same(t,overridden,Write(s,original,schema),label+" replacement keeps representation");
            t.Equal(1,replacementCalls,label+" cached handler sees replacement");
            t.Equal(1,calls,label+" replacement does not double-transfer");
        }
        finally { Registration.UnregisterValueAdapter<T>(); }
        Same(t,binary,Write(s,original,schema),label+" unregister restores default binary");
        t.Equal(json,Json(s,original,schema),label+" unregister restores default JSON");
    }

    [StorageRecord("test.collection-leaf")]
    public sealed class Leaf:AttributedStorageObject { [StorageField(0,"number")]public int Number; }
    [StorageRecord("test.collection-encodings")]
    public sealed class Encoded:AttributedStorageObject
    {
        [StorageField(0,"json",Encoding=StorageFieldEncoding.Json)]public List<Leaf> Json;
        [StorageField(1,"polymorphic",Encoding=StorageFieldEncoding.Polymorphic)]public List<Leaf> Polymorphic;
    }
    static void Encodings(TestContext t)
    {
        var schema=AttributedStorage.Schema<Encoded>();
        var s=new StorageSerializer(new StorageRegistry().Register(schema).RegisterAttributed<Leaf>().Seal());
        var value=new Encoded{Json=new List<Leaf>{new Leaf{Number=23}},Polymorphic=new List<Leaf>{new Leaf{Number=41}}};
        byte[] binary=Write(s,value,schema);string json=Json(s,value,schema);int calls=0;
        try
        {
            Registration.RegisterValueAdapter<List<Leaf>>(StorageLayouts.Int32,(ReadWriter rw,ref List<Leaf> v)=>
            {calls++;int n=rw.IsReading?0:v[0].Number;rw.Scalar(ref n);if(rw.IsReading)v=new List<Leaf>{new Leaf{Number=n}};});
            calls=0;
            Same(t,binary,Write(s,value,schema),"special element encoding bypasses collection override in binary");
            t.Equal(json,Json(s,value,schema),"special element encoding bypasses collection override in JSON");
            var a=s.ReadBinary(new MemoryStream(binary),schema);var b=s.ReadJson(new StringReader(json),schema);
            t.Equal(23,a.Json[0].Number,"embedded elements binary");t.Equal(41,a.Polymorphic[0].Number,"polymorphic elements binary");
            t.Equal(23,b.Json[0].Number,"embedded elements JSON");t.Equal(41,b.Polymorphic[0].Number,"polymorphic elements JSON");
            t.Equal(0,calls,"non-default element encodings never invoke collection override");
        }
        finally {Registration.UnregisterValueAdapter<List<Leaf>>();}
    }
}
