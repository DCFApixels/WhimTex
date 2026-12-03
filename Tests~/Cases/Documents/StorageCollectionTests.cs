using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DCFApixels.WhimTex.Storage;
using Unity.Collections;
using UnityEngine;
using WhimTex.Tests;
using static WhimTex.Tests.StorageContractTestAccess;

public static class StorageCollectionTests
{
    public sealed class Box<T> : ITransferable, IStorageExtensible
    {
        public ExtensionData Storage { get; set; }
        public T Value;
        public int Tail = 7;
        public TransferItem<T> Handler;
        public void Transfer(ReadWriter rw)
        {
            while (rw.Next()) switch (rw.FieldID)
            {
                case 0: if (Handler == null) rw.Items(ref Value); else Handler(rw, ref Value); break;
                case 1: rw.Field(ref Tail, "tail"); break;
                default: rw.EndWrite(); break;
            }
        }
    }
    public sealed class Fixture<T>
    {
        public Box<T> Last;
        public readonly RecordSchema<Box<T>> Schema;
        public readonly StorageSerializer Serializer;
        public Fixture(Func<T> initial = null, TransferItem<T> handler = null, StorageLimits limits = null,
            CompleteRead<Box<T>> after = null)
        {
            Schema = StorageContractTestAccess.Schema<Box<T>>("collections.box", _ => Last = new Box<T>
                { Value = initial == null ? default : initial(), Handler = handler },
                new[] { Layout(1, 1, Key(0, "value"), Key(1, "tail")) }, afterRead: after);
            Serializer = new StorageSerializer(new StorageRegistry().Register(Schema).RegisterAttributed<Leaf>().Seal(), limits);
        }
        public string Json(T value, TransferItem<T> handler = null) => ToJson(Serializer, new Box<T> { Value=value, Handler=handler }, Schema);
        public byte[] Binary(T value, TransferItem<T> handler = null) => ToBinary(Serializer, new Box<T> { Value=value, Handler=handler }, Schema);
        public T Read(string text) => Serializer.ReadJson(new StringReader(text), Schema).Value;
        public T Read(byte[] bytes) => Serializer.ReadBinary(new MemoryStream(bytes), Schema).Value;
        public T Round(T value, bool binary) => binary ? Read(Binary(value)) : Read(Json(value));
    }
    static byte[] ToBinary<T>(StorageSerializer s, T value, RecordSchema<T> schema)
    { using var stream=new MemoryStream(); s.WriteBinary(stream, ref value, schema); return stream.ToArray(); }
    static string ToJson<T>(StorageSerializer s, T value, RecordSchema<T> schema)
    { using var text=new StringWriter(); s.WriteJson(text, ref value, schema); return text.ToString(); }
    static Exception Fails(TestContext t, Action action, string label, string fragment = null)
    {
        Exception failure=null;
        try { action(); } catch(Exception e) { failure=e; }
        t.True(failure!=null, label+" must fail");
        if(fragment!=null) t.True(failure.ToString().Contains(fragment), label+": "+failure);
        return failure;
    }
    static void EqualItems<T>(TestContext t, IEnumerable<T> expected, IEnumerable<T> actual, string label)
        => t.True(expected.SequenceEqual(actual), label);

    [StorageRecord("collections.leaf")]
    public sealed class Leaf : IStorageExtensible {
        public ExtensionData Storage { get; set; } [StorageField(0,"number")] public int Number; }
    [StorageRecord("collections.attributes")]
    public sealed class Attributes : IStorageExtensible
    {
        public ExtensionData Storage { get; set; }
        [StorageField(0,"map")] public Dictionary<string,List<Leaf[,]>> Map;
        [StorageField(1,"set")] public HashSet<string> Set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        [StorageField(2,"queue")] public Queue<Vector3> Queue;
        [StorageField(3,"stack")] public Stack<int> Stack;
        [StorageField(4,"array")] public NativeArray<int> Array;
        [StorageField(5,"list")] public NativeList<float> List;
    }

    public static string Managed() => TestContext.Run("Automatic collections, comparers and order", t =>
    {
        var map = new Fixture<Dictionary<string,int>>(() => new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase));
        var set = new Fixture<HashSet<string>>(() => new HashSet<string>(StringComparer.OrdinalIgnoreCase));
        var queue = new Fixture<Queue<int>>(); var stack = new Fixture<Stack<int>>();
        var nested = new Fixture<Dictionary<int,Queue<List<Leaf>>>>();
        foreach(bool binary in new[]{true,false})
        {
            var d=map.Round(new Dictionary<string,int>{{"Key",3}},binary);
            t.Equal(3,d["KEY"],"factory comparer retained"); t.True(ReferenceEquals(d.Comparer,StringComparer.OrdinalIgnoreCase),"comparer identity");
            var h=set.Round(new HashSet<string>{"Alpha",null},binary);
            t.True(h.Contains("ALPHA") && h.Contains(null),"set comparer/null element");
            EqualItems(t,new[]{4,2,9},queue.Round(new Queue<int>(new[]{4,2,9}),binary),"queue dequeue order");
            var original=new Stack<int>(new[]{4,2,9}); var restored=stack.Round(original,binary);
            EqualItems(t,original,restored,"stack pop order"); t.Equal(9,restored.Pop(),"next pop"); t.Equal(9,original.Peek(),"write does not mutate stack");
            t.True(map.Round(null,binary)==null && map.Round(new Dictionary<string,int>(),binary).Count==0,"map null/empty");
            t.True(set.Round(null,binary)==null && set.Round(new HashSet<string>(),binary).Count==0,"set null/empty");
            t.True(queue.Round(null,binary)==null && queue.Round(new Queue<int>(),binary).Count==0,"queue null/empty");
            t.True(stack.Round(null,binary)==null && stack.Round(new Stack<int>(),binary).Count==0,"stack null/empty");
            var data=new Dictionary<int,Queue<List<Leaf>>>{{12,new Queue<List<Leaf>>(new[]{new List<Leaf>{new Leaf{Number=91},null},null})}};
            var n=nested.Round(data,binary); t.Equal(91,n[12].Peek()[0].Number,"nested record handler");
            t.True(n[12].Dequeue()[1]==null && n[12].Dequeue()==null,"nested nulls");
            var vectors=new Fixture<List<Vector4>>(); EqualItems(t,new[]{Vector4.one},vectors.Round(new List<Vector4>{Vector4.one},binary),"automatic List");
            var arrays=new Fixture<int[][]>(); var a=arrays.Round(new[]{new[]{1,2},null,Array.Empty<int>()},binary);
            t.True(a[0][1]==2 && a[1]==null && a[2].Length==0,"automatic jagged arrays");
        }
        var explicitComparer=new Fixture<Dictionary<string,int>>(() => new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase),
            (ReadWriter rw,ref Dictionary<string,int> d)=>rw.Items(ref d,StringComparer.Ordinal));
        var distinct=new Dictionary<string,int>{{"a",1},{"A",2}};
        t.Equal(2,explicitComparer.Read(map.Binary(distinct)).Count,"explicit comparer overrides initialized comparer");
        t.Equal(2,new Fixture<Dictionary<string,int>>().Read(map.Binary(distinct)).Count,"default comparer when uninitialized");
        var setComparer=new Fixture<HashSet<string>>(() => new HashSet<string>(StringComparer.OrdinalIgnoreCase),
            (ReadWriter rw,ref HashSet<string> h)=>rw.Items(ref h,StringComparer.Ordinal));
        t.Equal(2,setComparer.Read(set.Binary(new HashSet<string>{"a","A"})).Count,"explicit set comparer");
        t.True(!map.Json(distinct).Contains("Comparer"),"no comparer metadata");
        Fails(t,()=>map.Read(map.Binary(distinct)),"binary duplicate keys","Duplicate dictionary key");
        Fails(t,()=>map.Read(map.Json(distinct)),"JSON duplicate keys","Duplicate dictionary key");
        var duplicates=new HashSet<string>(StringComparer.Ordinal){"a","A"};
        Fails(t,()=>set.Read(set.Binary(duplicates)),"binary set collision","Duplicate set element");
        Fails(t,()=>set.Read(set.Json(duplicates)),"JSON set collision","Duplicate set element");
        var many=new Queue<int>(Enumerable.Range(0,65537)); var large=queue.Read(queue.Binary(many));
        t.Equal(65537,large.Count,"large sequence count"); t.Equal(65536,large.Last(),"large sequence tail");
        var limited=new Fixture<Queue<int>>(limits:new StorageLimits(maxItems:2));
        Fails(t,()=>limited.Binary(many),"write item budget"); Fails(t,()=>limited.Read(queue.Binary(many)),"read item budget");
        t.Equal(1,map.Read(map.Binary(new Dictionary<string,int>{{"ok",1}}))["OK"],"reuse after failures");
        var initialized=new Dictionary<string,int>{{"keep",17}};
        var atomic=new Fixture<Dictionary<string,int>>(()=>initialized);
        Fails(t,()=>atomic.Read(map.Json(new Dictionary<string,int>{{"a",1},{"b",2}}).Replace("\"b\",2","\"b\",\"bad\"")),"failed map leaves target intact");
        t.True(ReferenceEquals(initialized,atomic.Last.Value) && initialized["keep"]==17,"no partial target commit");
        var future=new Fixture<Queue<Leaf>>(); var text=future.Json(new Queue<Leaf>(new[]{new Leaf{Number=6}}));
        text=text.Replace("\"number\":6","\"number\":6,\"future\":{\"data\":9}");
        var retained=future.Read(text);
        t.True(future.Json(retained).Contains("\"future\""),"unknown fields survive inside collection records");
        Fails(t,()=>future.Binary(retained),"opaque fields retain encoding protection","Cannot convert preserved unknown data between encodings");
    });

    // Reference construction uses only pre-existing array Items/Field APIs.
    static readonly TransferItem<int> Int = (ReadWriter rw,ref int x)=>rw.Item(ref x);
    static readonly TransferItem<string[]> Pair = (ReadWriter rw,ref string[] p)=>rw.Items(ref p,(ReadWriter r,ref string x)=>r.Item(ref x));
    public static string Wire() => TestContext.Run("New collections retain existing binary and JSON value shapes",t=>
    {
        var map=new Fixture<Dictionary<string,string>>(); var pairs=new Fixture<string[][]>();
        var d=new Dictionary<string,string>{{"A","x"},{"B",null}};
        TransferItem<string[][]> pairWriter=(ReadWriter rw,ref string[][] p)=>rw.Items(ref p,Pair);
        var reference=new[]{new[]{"A","x"},new[]{"B",null}};
        EqualItems(t,pairs.Binary(reference,pairWriter),map.Binary(d),"map wire equals pair sequence");
        t.Equal(pairs.Json(reference,pairWriter),map.Json(d),"map JSON equals pair sequence");
        var ints=new Fixture<int[]>(); var numbers=new[]{2,5,7};
        TransferItem<int[]> oldArray=(ReadWriter rw,ref int[] a)=>rw.Items(ref a,Int);
        var bytes=ints.Binary(numbers,oldArray); var json=ints.Json(numbers,oldArray);
        var set=new Fixture<HashSet<int>>(); var queue=new Fixture<Queue<int>>(); var stack=new Fixture<Stack<int>>();
        EqualItems(t,bytes,set.Binary(new HashSet<int>(numbers)),"set wire");
        EqualItems(t,bytes,queue.Binary(new Queue<int>(numbers)),"queue wire");
        EqualItems(t,bytes,stack.Binary(new Stack<int>(numbers.Reverse())),"stack wire");
        t.Equal(json,queue.Json(new Queue<int>(numbers)),"queue JSON");
        var native=new Fixture<NativeArray<int>>(); var list=new Fixture<NativeList<int>>();
        using(var a=new NativeArray<int>(numbers,Allocator.Temp))
        using(var l=new NativeList<int>(Allocator.Temp))
        {
            foreach(int x in numbers) l.Add(x);
            EqualItems(t,bytes,native.Binary(a),"native array typed wire"); EqualItems(t,bytes,list.Binary(l),"native list typed wire");
            t.Equal(json,native.Json(a),"native JSON");
        }
        var broken=pairs.Binary(new[]{new[]{"only key"}},pairWriter);
        Fails(t,()=>map.Read(broken),"wrong binary pair length","exactly a key and a value");
        Fails(t,()=>map.Read(pairs.Json(new[]{new[]{(string)null,"value"}},pairWriter)),"null key","Null dictionary key");
        var error=Fails(t,()=>map.Read(pairs.Json(new[]{new[]{"a","1"},new[]{"a","2"}},pairWriter)),"duplicate path");
        t.True(error.Message.Contains("value") && error.Message.Contains("[1]"),"path includes collection and index");
    });

    // Two existing sequence items: a packed shape and a typed flat array.
    public sealed class RectWire : ITransferable, IStorageExtensible
    {
        public ExtensionData Storage { get; set; }
        public int[] Shape; public int[] Flat;
        public void Transfer(ReadWriter rw)
        {
            while(rw.Next()) switch(rw.FieldID)
            {
                case 0:
                    var entries=new[]{Shape,Flat}; int index=0;
                    rw.Items(ref entries,(ReadWriter r,ref int[] a)=>{if(index++==0)r.Item(ref a);else r.Items(ref a,Int);}); break;
                case 1: int tail=7; rw.Field(ref tail, "tail"); break;
                default: rw.EndWrite(); break;
            }
        }
    }
    static RecordSchema<RectWire> RectSchema()=>StorageContractTestAccess.Schema<RectWire>("collections.box",_=>new RectWire(),
        new[]{Layout(1,1,Key(0,"value"),Key(1,"tail"))});
    public static string Rectangular() => TestContext.Run("Rectangular arrays preserve shape and row-major coordinates",t=>
    {
        var two=new Fixture<int[,]>(); var three=new Fixture<string[,,]>(); var four=new Fixture<int[,,,]>();
        var data=new int[,]{{1,2,3},{4,5,6}};
        var rs=RectSchema(); var session=new StorageSerializer(new StorageRegistry().Register(rs).Seal());
        EqualItems(t,ToBinary(session,new RectWire{Shape=new[]{2,3},Flat=new[]{1,2,3,4,5,6}},rs),two.Binary(data),"rectangular bytes match existing wire");
        foreach(bool binary in new[]{true,false})
        {
            var copy=two.Round(data,binary); t.Equal(2,copy.GetLength(0),"rows"); t.Equal(3,copy.GetLength(1),"columns");
            EqualItems(t,data.Cast<int>(),copy.Cast<int>(),"row-major values");
            var cube=new string[2,3,4]; cube[1,2,3]="end"; cube[0,1,2]="middle";
            var c=three.Round(cube,binary); t.Equal("end",c[1,2,3],"3D end");t.Equal("middle",c[0,1,2],"3D interior"); t.True(c[0,0,0]==null,"3D null value");
            var hyper=new int[2,2,3,2]; hyper[1,0,2,1]=42; t.Equal(42,four.Round(hyper,binary)[1,0,2,1],"4D accessors");
            t.Equal(3,two.Round(new int[0,3],binary).GetLength(1),"leading zero shape");
            var empty=three.Round(new string[2,0,4],binary);t.True(empty.Length==0 && empty.GetLength(0)==2 && empty.GetLength(2)==4,"interior zero shape");
            t.True(two.Round(null,binary)==null,"null rectangular");
        }
        foreach(var malformed in new[]{new RectWire{Shape=new[]{2},Flat=new[]{1,2}},new RectWire{Shape=new[]{-1,2},Flat=Array.Empty<int>()},
            new RectWire{Shape=new[]{2,3},Flat=new[]{1,2}},new RectWire{Shape=new[]{1000000,1000000},Flat=Array.Empty<int>()}})
        {
            Fails(t,()=>two.Read(ToBinary(session,malformed,rs)),"invalid binary dimensions");
            Fails(t,()=>two.Read(ToJson(session,malformed,rs)),"invalid JSON dimensions");
        }
        var shifted=(int[,])Array.CreateInstance(typeof(int),new[]{2,2},new[]{1,-1});
        Fails(t,()=>two.Binary(shifted),"nonzero lower bounds rejected","lower bounds");
        var limited=new Fixture<int[,]>(limits:new StorageLimits(maxItems:5));
        Fails(t,()=>limited.Read(two.Binary(data)),"product exceeds allocation budget");
        t.Equal(6,two.Read(two.Binary(data))[1,2],"reuse after invalid shape");
    });

    static void Disposed(TestContext t,NativeArray<int> a,string label)
        => Fails(t,()=>{int ignored=a[0];},label);
    static void Disposed(TestContext t,NativeList<int> a,string label)
        => Fails(t,()=>{int ignored=a[0];},label);
    public static string Native() => TestContext.Run("Native ownership, late failures and attribute selection",t=>
    {
        var array=new Fixture<NativeArray<int>>(); var list=new Fixture<NativeList<int>>();
        using(var source=new NativeArray<int>(new[]{3,9,4},Allocator.Temp))
        using(var sourceList=new NativeList<int>(Allocator.Temp))
        {
            sourceList.Add(7);sourceList.Add(11);
            foreach(bool binary in new[]{true,false})
            {
                using(var a=array.Round(source,binary)) EqualItems(t,new[]{3,9,4},a.ToArray(),"native array restored");
                using(var a=list.Round(sourceList,binary)) EqualItems(t,new[]{7,11},a.AsArray().ToArray(),"native list restored");
                t.True(!array.Round(default,binary).IsCreated && !list.Round(default,binary).IsCreated,"uncreated native null");
                using(var zero=new NativeArray<int>(0,Allocator.Temp))
                using(var a=array.Round(zero,binary)) t.True(a.IsCreated && a.Length==0,"allocated empty array");
                using(var zero=new NativeList<int>(Allocator.Temp))
                using(var a=list.Round(zero,binary)) t.True(a.IsCreated && a.Length==0,"allocated empty list");
            }
            var explicitAllocator=new Fixture<NativeArray<int>>(handler:(ReadWriter rw,ref NativeArray<int> a)=>rw.Items(ref a,Allocator.Temp));
            using(var a=explicitAllocator.Read(array.Binary(source))) t.Equal(9,a[1],"explicit allocator");
            var invalidAllocator=new Fixture<NativeArray<int>>(handler:(ReadWriter rw,ref NativeArray<int> a)=>rw.Items(ref a,Allocator.None));
            Fails(t,()=>invalidAllocator.Read(array.Binary(source)),"invalid allocator rejected");
            var occupied=new Fixture<NativeArray<int>>(()=>source);
            Fails(t,()=>occupied.Read(array.Binary(source)),"occupied target rejected","must be uncreated");
            Fails(t,()=>occupied.Read(array.Binary(default)),"null cannot silently dispose target","must be uncreated");
            t.Equal(9,source[1],"existing caller allocation intact");
            var text=array.Json(source);
            Fails(t,()=>array.Read(text.Replace("\"tail\":7","\"tail\":\"bad\"")),"late JSON field failure");
            Disposed(t,array.Last.Value,"native array rolled back after late field");
            Fails(t,()=>array.Read(text+" false"),"JSON trailing content"); Disposed(t,array.Last.Value,"native array rolled back after root");
            var bytes=list.Binary(sourceList);
            Fails(t,()=>list.Read(bytes.Concat(new byte[]{123}).ToArray()),"binary trailing content");
            Disposed(t,list.Last.Value,"native list rolled back after root");
            Fails(t,()=>list.Read(bytes.Take(bytes.Length-1).ToArray()),"truncated end marker");
            Disposed(t,list.Last.Value,"native list rolled back after truncation");
            var migration=new Fixture<NativeArray<int>>(after:(ref Box<NativeArray<int>> x,int v)=>throw new InvalidOperationException("test migration"));
            Fails(t,()=>migration.Read(array.Binary(source)),"failed migration");Disposed(t,migration.Last.Value,"native rollback after migration");
            using(var a=array.Read(array.Binary(source))) t.Equal(3,a[0],"reuse after native failure");
            NativeArray<int> captured=default;
            var duplicate=new Fixture<Dictionary<string,NativeArray<int>>>(handler:
                (ReadWriter rw,ref Dictionary<string,NativeArray<int>> d)=>rw.Items(ref d,
                    (ReadWriter r,ref string key)=>r.Item(ref key),
                    (ReadWriter r,ref NativeArray<int> a)=>{r.Items(ref a);if(r.IsReading)captured=a;},StringComparer.OrdinalIgnoreCase));
            Fails(t,()=>duplicate.Read(duplicate.Binary(new Dictionary<string,NativeArray<int>>{{"A",source},{"a",source}})),"native map duplicate rollback");
            Disposed(t,captured,"native allocation rolled back on duplicate insertion");
            var group=new Fixture<Dictionary<int,NativeArray<int>>>();
            var restored=group.Read(group.Binary(new Dictionary<int,NativeArray<int>>{{2,source}}));
            try { t.Equal(4,restored[2][2],"nested native handler"); } finally { foreach(var a in restored.Values)a.Dispose(); }
        }
        var registry=new StorageRegistry().RegisterAttributed<Attributes>().RegisterAttributed<Leaf>().Seal();
        var s=new StorageSerializer(registry);var schema=registry.Get<Attributes>();
        var sourceAttributes=new Attributes{Map=new Dictionary<string,List<Leaf[,]>>{{"x",new List<Leaf[,]>{new Leaf[,]{{new Leaf{Number=29}}}}}},
            Set=new HashSet<string>{"Word"},Queue=new Queue<Vector3>(new[]{Vector3.up}),Stack=new Stack<int>(new[]{1,2}),
            Array=new NativeArray<int>(new[]{8,9},Allocator.Persistent),List=new NativeList<float>(Allocator.Persistent)};
        sourceAttributes.List.Add(.75f);
        try
        {
            foreach(bool binary in new[]{true,false})
            {
                var value=binary?s.ReadBinary(new MemoryStream(ToBinary(s,sourceAttributes,schema)),schema):s.ReadJson(new StringReader(ToJson(s,sourceAttributes,schema)),schema);
                try
                {
                    t.Equal(29,value.Map["x"][0][0,0].Number,"nested attributed dependencies");t.True(value.Set.Contains("WORD"),"attribute comparer");
                    t.Equal(Vector3.up,value.Queue.Dequeue(),"attribute queue");t.Equal(2,value.Stack.Pop(),"attribute stack");
                    t.Equal(9,value.Array[1],"attribute native array");t.Equal(.75f,value.List[0],"attribute native list");
                }
                finally{value.Array.Dispose();value.List.Dispose();}
            }
        }
        finally{sourceAttributes.Array.Dispose();sourceAttributes.List.Dispose();}
        Fails(t,()=>new StorageRegistry().RegisterAttributed<Attributes>().Seal(),"deep missing dependency","map");
        var embeddedRegistry=new StorageRegistry().RegisterAttributed<Embedded>().RegisterAttributed<NativeRecord>().Seal();
        var embeddedSession=new StorageSerializer(embeddedRegistry);var embeddedSchema=embeddedRegistry.Get<Embedded>();
        NativeRecord.Last=null;
        var embedded=new Embedded{Data=new NativeRecord{Data=new NativeArray<int>(new[]{21},Allocator.Persistent)}};
        try
        {
            var json=ToJson(embeddedSession,embedded,embeddedSchema).Replace("\"tail\":7","\"tail\":\"bad\"");
            Fails(t,()=>embeddedSession.ReadJson(new StringReader(json),embeddedSchema),"embedded JSON late failure");
            Disposed(t,NativeRecord.Last.Data,"embedded JSON allocation belongs to outer read transaction");
        }
        finally{embedded.Data.Data.Dispose();}
    });
    [StorageRecord("collections.native")]
    public sealed class NativeRecord : IStorageExtensible
    {
        public ExtensionData Storage { get; set; }
        public static NativeRecord Last;
        public NativeRecord(){Last=this;}
        [StorageField(0,"data")]public NativeArray<int> Data;
    }
    [StorageRecord("collections.embedded")]
    public sealed class Embedded : IStorageExtensible
    {
        public ExtensionData Storage { get; set; }
        [StorageField(0,"data",Encoding=StorageFieldEncoding.Json)] public NativeRecord Data;
        [StorageField(1,"tail")] public int Tail=7;
    }
}
