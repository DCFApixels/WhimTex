using StorageApi = DCFApixels.WhimTex.Storage.Storage;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DCFApixels.WhimTex.Storage;
using Unity.Collections;
using UnityEngine;
using WhimTex.Tests;
using static WhimTex.Tests.StorageContractTestAccess;

public static class StorageAdapterTests
{
    // No interface, attributes or storage state on these foreign/immutable values.
    public readonly struct Point : IEquatable<Point>
    {
        public readonly int X, Y;
        public Point(int x, int y = 0) { X = x; Y = y; }
        public bool Equals(Point other) => X == other.X && Y == other.Y;
        public override bool Equals(object other) => other is Point p && Equals(p);
        public override int GetHashCode() => X * 397 ^ Y;
    }
    sealed class PointAdapter : StorageAdapter<Point>
    {
        readonly bool full;
        public PointAdapter(bool full = true) { this.full = full; }
        public override void Transfer(ReadWriter rw, ref Point value)
        {
            rw.Record("adapter.point"); rw.DefineVersion(full ? 2 : 1, 1);
            int x = value.X, y = value.Y;
            while (rw.Next()) switch (rw.FieldID) {
                case 0: rw.Field(ref x, "x"); break;
                case 1: if (full) rw.Field(ref y, "y"); break;
                default: rw.EndWrite(); break;
            }
            if (rw.IsReading) value = new Point(x, y);
        }
    }
    sealed class BoundsAdapter : StorageAdapter<Bounds>
    {
        public override void Transfer(ReadWriter rw,ref Bounds value)
        {
            rw.Record("adapter.bounds"); rw.DefineVersion(1, 1);
            var center=value.center; var size=value.size;
            while(rw.Next()) switch(rw.FieldID) {
                case 0: rw.Field(ref center, "center"); break; case 1: rw.Field(ref size, "size"); break; default: rw.EndWrite(); break;
            }
            if(rw.IsReading)value=new Bounds(center,size);
        }
    }
    public abstract class ForeignBase { }
    public sealed class ForeignText : ForeignBase
    {
        public string Text { get; }
        public ForeignText(string text) { Text = text; }
    }
    sealed class TextAdapter : StorageAdapter<ForeignText>
    {
        public override void Transfer(ReadWriter rw,ref ForeignText value)
        {
            rw.Record("adapter.text"); rw.DefineVersion(1, 1);
            string text=value?.Text;
            while(rw.Next()) switch(rw.FieldID) {case 0: rw.Field(ref text, "text"); break;default:rw.EndWrite();break;}
            if(rw.IsReading)value=new ForeignText(text);
        }
    }
    [StorageRecord("adapter.owner")]
    public sealed class Owner : IStorageExtensible
    {
        public ExtensionData Extensions { get; set; }
        [StorageField(0,"point")] public Point Point;
        [StorageField(1,"list")] public List<Point> List;
        [StorageField(2,"map")] public Dictionary<Point,Point> Map;
        [StorageField(3,"set")] public HashSet<Point> Set;
        [StorageField(4,"queue")] public Queue<Point> Queue;
        [StorageField(5,"stack")] public Stack<Point> Stack;
        [StorageField(6,"grid")] public Point[,] Grid;
        [StorageField(7,"native")] public NativeArray<Point> Native;
        [StorageField(8,"nativeList")] public NativeList<Point> NativeList;
        [StorageField(9,"nested")] public List<Point[]> Nested;
        [StorageField(10,"inline",Encoding=StorageFieldEncoding.Json)] public Point Inline;
        [StorageField(11,"text")] public ForeignText Text;
        [StorageField(12,"poly")] public ForeignBase Poly;
        [StorageField(13,"bounds")] public Bounds Bounds;
    }
    static StorageRegistry Registry(bool full=true,bool text=true)
    {
        var registry = new StorageRegistry().Register(new PointAdapter(full)).Register(new BoundsAdapter()).Register<Owner>();
        if(text)registry.Register(new TextAdapter());
        return registry;
    }
    static Exception Fails(TestContext t,Action body,string part)
    {Exception found=null;try{body();}catch(Exception e){found=e;}t.True(found!=null,"reject "+part);t.True(found.Message.Contains(part),found.ToString());return found;}
    static void Dispose(Owner value)
    {if(value==null)return;if(value.Native.IsCreated)value.Native.Dispose();if(value.NativeList.IsCreated)value.NativeList.Dispose();}
    static void Check(TestContext t,Owner value)
    {
        t.Equal(new Point(3,7),value.Point,"field");t.Equal(new Point(5,9),value.List[1],"list");
        t.Equal(new Point(5,9),value.Map[new Point(3,7)],"dictionary key and value");
        t.True(value.Set.Contains(new Point(3,7)),"set");t.Equal(new Point(3,7),value.Queue.Peek(),"queue");
        t.Equal(new Point(5,9),value.Stack.Peek(),"stack");t.Equal(new Point(5,9),value.Grid[1,0],"rectangular");
        t.Equal(new Point(3,7),value.Native[0],"native array");t.Equal(new Point(5,9),value.NativeList[0],"native list");
        t.Equal(new Point(5,9),value.Nested[0][1],"nested arrays");t.Equal(new Point(3,7),value.Inline,"embedded JSON");
        t.Equal("immutable",value.Text.Text,"immutable class");t.Equal("derived",((ForeignText)value.Poly).Text,"polymorphism");
        t.Equal(new Vector3(1,2,3),value.Bounds.center,"Unity Bounds");
    }
    public static string Roundtrip()=>TestContext.Run("External adapters, automatic fields and collection handlers",t=>{
        var registry=Registry();var s=new StorageSerializer(registry);var schema=registry.Get<Owner>();
        t.True(Fails(t, () => registry.Get<Point>(), "adapter.Wrap") is StorageException, "adapted schema diagnostic");
        var plain = new Point(3, 7);
        using (var invalid = new MemoryStream())
        {
            t.True(Fails(t, () => s.WriteBinary(invalid, ref plain), "adapter.Wrap") is StorageException, "adapted binary root diagnostic");
            t.Equal(0L, invalid.Length, "invalid root writes no bytes");
            t.True(Fails(t, () => s.ReadBinary<Point>(invalid), "adapter.Wrap") is StorageException, "adapted binary read diagnostic");
        }
        using (var invalid = new StringWriter())
        {
            t.True(Fails(t, () => s.WriteJson(invalid, ref plain), "adapter.Wrap") is StorageException, "adapted JSON root diagnostic");
            t.Equal("", invalid.ToString(), "invalid root writes no JSON");
        }
        using (var invalid = new StringReader(""))
            t.True(Fails(t, () => s.ReadJson<Point>(invalid), "adapter.Wrap") is StorageException, "adapted JSON read diagnostic");
        var a=new Point(3,7);var b=new Point(5,9);
        var value=new Owner {Point=a,List=new List<Point>{a,b},Map=new Dictionary<Point,Point>{{a,b}},Set=new HashSet<Point>{a,b},
            Queue=new Queue<Point>(new[]{a,b}),Stack=new Stack<Point>(new[]{a,b}),Grid=new[,]{{a},{b}},
            Native=new NativeArray<Point>(new[]{a},Allocator.Persistent),NativeList=new NativeList<Point>(Allocator.Persistent),
            Nested=new List<Point[]>{new[]{a,b}},Inline=a,Text=new ForeignText("immutable"),Poly=new ForeignText("derived"),
            Bounds=new Bounds(new Vector3(1,2,3),new Vector3(4,5,6))};
        value.NativeList.Add(b);Owner binary=null,json=null;
        try {
            binary=Read(s,Binary(s,value,schema),schema);Check(t,binary);t.True(binary.Extensions==null,"no sidecar for known fields");
            json=ReadJson(s,Json(s,value,schema),schema);Check(t,json);
            var empty=new Owner();var restored=Read(s,Binary(s,empty,schema),schema);
            try {t.True(restored.List==null&&restored.Text==null&&restored.Poly==null,"nulls");t.True(!restored.Native.IsCreated,"uncreated native");}
            finally{Dispose(restored);}
            var manual=new ManualOwner {Point=a,Items=new[]{a,b}};
            var manualRead=Read(s,Binary(s,manual,ManualOwner.Schema),ManualOwner.Schema);
            t.Equal(b,manualRead.Items[1],"manual auto Items");t.Equal(a,manualRead.Point,"manual auto Field");
        } finally {Dispose(value);Dispose(binary);Dispose(json);}
    });
    public sealed class ManualOwner:ITransferable, IStorageExtensible
    {
        public ExtensionData Extensions { get; set; }
        public Point Point;public Point[] Items;
        public static readonly RecordSchema<ManualOwner> Schema=StorageContractTestAccess.Schema<ManualOwner>("adapter.manual",_=>new ManualOwner(),new[]{Layout(1,1,Key(0,"point"),Key(1,"items"))});
        public void Transfer(ReadWriter rw){while(rw.Next())switch(rw.FieldID){case 0:rw.Field(ref Point, "point");break;case 1:rw.Items(ref Items);break;default:rw.EndWrite();break;}}
    }
    public sealed class ReferencePoint:ITransferable, IStorageExtensible
    {
        public ExtensionData Extensions { get; set; }
        public int X,Y;
        public static readonly RecordSchema<ReferencePoint> Schema=StorageContractTestAccess.Schema<ReferencePoint>("adapter.point",_=>new ReferencePoint(),new[]{Layout(2,1,Key(0,"x"),Key(1,"y"))});
        public void Transfer(ReadWriter rw){while(rw.Next())switch(rw.FieldID){case 0:rw.Field(ref X, "x");break;case 1:rw.Field(ref Y, "y");break;default:rw.EndWrite();break;}}
    }
    [StorageRecord("adapter.wrappers")]
    public sealed class Wrappers:IStorageExtensible
    {
        public ExtensionData Extensions { get; set; } [StorageField(0,"items")] public List<AdaptedValue<Point>> Items; }
    public static string Preservation()=>TestContext.Run("Adapter wire parity and new-old-new unknown fields",t=>{
        var full=Registry();var old=Registry(false);var n=new StorageSerializer(full);var o=new StorageSerializer(old);var schema=full.Get<Owner>();
        foreach(bool json in new[]{false,true}){
            var value=new Owner {Point=new Point(3,71),List=new List<Point>{new Point(4,81),new Point(5,91)},Inline=new Point(6,101)};
            Owner downgrade=json?ReadJson(o,Json(n,value,schema),schema):Read(o,Binary(n,value,schema),schema);
            t.True(!o.LastReadReport.Value.IsFullyUnderstood,"unknown report");t.True(!downgrade.Extensions.IsFullyUnderstood,"parent retains adapter states");
            t.Equal(0,downgrade.Point.Y,"old adapter has no field y");
            downgrade.Point=new Point(99); // Editing a stable direct field retains its extension.
            downgrade.Extensions=downgrade.Extensions.Clone();
            Owner restored=json?ReadJson(n,Json(o,downgrade,schema),schema):Read(n,Binary(o,downgrade,schema),schema);
            t.Equal(new Point(99,71),restored.Point,"edited known field and retained future field");
            t.Equal(81,restored.List[0].Y,"list item retained");t.Equal(101,restored.Inline.Y,"embedded JSON retained");
            downgrade.List.Reverse();
            Fails(t,()=>{if(json)Json(o,downgrade,schema);else Binary(o,downgrade,schema);},"changed or moved");
            downgrade.Extensions.DiscardField(1); // Explicit data loss, scoped to this collection.
            if(json)Json(o,downgrade,schema);else Binary(o,downgrade,schema);
            t.True(true,"explicit discard permits replacement");
            downgrade.Inline=default; // direct fields retain even when replaced with default
            if(!json)Fails(t,()=>Json(o,downgrade,schema),"between encodings");
        }
        var adapter=new PointAdapter();var oldAdapter=new PointAdapter(false);
        var root=adapter.Wrap(new Point(8,13));
        var bytes=Binary(n,root,adapter.Schema);
        var referenceSerializer=new StorageSerializer(new StorageRegistry().Register(ReferencePoint.Schema));
        t.True(bytes.SequenceEqual(Binary(referenceSerializer,new ReferencePoint{X=8,Y=13},ReferencePoint.Schema)),"same binary as manual record");
        t.Equal(Json(n,root,adapter.Schema),Json(referenceSerializer,new ReferencePoint{X=8,Y=13},ReferencePoint.Schema),"same JSON as manual record");
        var oldRoot=Read(o,bytes,oldAdapter.Schema);oldRoot.Value=new Point(17);
        t.Equal(new Point(17,13),Read(n,Binary(o,oldRoot,oldAdapter.Schema),adapter.Schema).Value,"root extension survives edits");
        var kept=Read(o,Binary(n,new Owner {List=new List<Point>{new Point(1,2)}},schema),schema);kept.List=null;
        Fails(t,()=>Binary(o,kept,schema),"omitted or removed");
        var newer=new StorageRegistry().Register(adapter).Register<Wrappers>();
        var older=new StorageRegistry().Register(oldAdapter).Register<Wrappers>();
        var ns=new StorageSerializer(newer);var os=new StorageSerializer(older);var ws=newer.Get<Wrappers>();
        var wrapped=new Wrappers {Items=new List<AdaptedValue<Point>>{adapter.Wrap(new Point(1,21)),adapter.Wrap(new Point(2,31))}};
        var mutable=Read(os,Binary(ns,wrapped,ws),ws);mutable.Items.Reverse();
        var item=mutable.Items[0];item.Value=new Point(18);mutable.Items[0]=item;
        var reordered=Read(ns,Binary(os,mutable,ws),ws);
        t.Equal(new Point(18,31),reordered.Items[0].Value,"wrapped item carries unknown fields through reorder and edit");
        t.Equal(new Point(1,21),reordered.Items[1].Value,"second wrapped item keeps own unknown fields");
    });
    sealed class MigratingAdapter:StorageAdapter<Point>
    {
        public override void Transfer(ReadWriter rw,ref Point value)
        {
            rw.Record("adapter.migration"); rw.DefineVersion(1, 1, value.X % 2 == 0); rw.DefineVersion(2, 2);
            int x=0;
            while(rw.Next())switch(rw.FieldID){case 0:if(!rw.IsReading)x=rw.Version==1?value.X/2:value.X;rw.Field(ref x,"amount");break;default:rw.EndWrite();break;}
            if(rw.IsReading)value=new Point(x);
        }
        public override void AfterRead(ref Point value,int version){if(version==1)value=new Point(value.X*2);}
    }
    [StorageRecord("adapter.poly")]
    public sealed class PolyOwner:IStorageExtensible{
        public ExtensionData Extensions { get; set; }[StorageField(0,"value")]public ForeignBase Value;}
    public static string Contracts()=>TestContext.Run("Adapter registration, migration, opaque types and diagnostics",t=>{
        var pending=new StorageRegistry().Register<Owner>();
        Fails(t,()=>new StorageSerializer(pending),"adapter.owner.point");pending.Register(new PointAdapter()).Register(new BoundsAdapter()).Register(new TextAdapter());
        _ = new StorageSerializer(pending);
        Fails(t,()=>pending.Register(new PointAdapter()),"sealed");
        var duplicate=new StorageRegistry().Register(new PointAdapter());Fails(t,()=>duplicate.Register(new PointAdapter()),"distinct concrete");
        var migration=new MigratingAdapter();var s=new StorageSerializer(new StorageRegistry().Register(migration,"old.point"));
        foreach(int number in new[]{12,13}){
            var root=migration.Wrap(new Point(number));var json=Json(s,root,migration.Schema);
            t.True(json.Contains("\"recordVersion\":"+(number%2==0?"1":"2")),"minimum lossless version");
            t.Equal(number,Read(s,Binary(s,root,migration.Schema),migration.Schema).Value.X,"migration");
            t.Equal(number,ReadJson(s,json.Replace("adapter.migration","old.point"),migration.Schema).Value.X,"alias and JSON migration");
        }
        var text=new TextAdapter();var known=new StorageRegistry().Register(text).Register<PolyOwner>();
        var unknown=new StorageRegistry().Register<PolyOwner>();var k=new StorageSerializer(known);var u=new StorageSerializer(unknown);var schema=known.Get<PolyOwner>();
        var bytes=Binary(k,new PolyOwner{Value=new ForeignText("future")},schema);var opaque=Read(u,bytes,schema);
        t.True(opaque.Value==null&&opaque.Extensions.HasOpaqueTypes,"unknown adapted subtype");
        t.Equal("future",((ForeignText)Read(k,Binary(u,opaque,schema),schema).Value).Text,"opaque adapted subtype roundtrip");
        var serializer=new StorageSerializer(Registry());var rootOwner=new Owner {Point=new Point(2,3)};
        string malformed=Json(serializer,rootOwner,StorageApi.Schema<Owner>()).Replace("\"x\":2","\"x\":\"bad\"");
        var error=Fails(t,()=>ReadJson(serializer,malformed,StorageApi.Schema<Owner>()),"field 0");
        t.True(error.ToString().Contains("adapter.owner")&&error.ToString().Contains("adapter.point"),"complete adapter error path");
        var valid=Binary(serializer,rootOwner,StorageApi.Schema<Owner>());
        Fails(t,()=>Read(serializer,valid.Take(valid.Length-1).ToArray(),StorageApi.Schema<Owner>()),"");
        t.Equal(2,Read(serializer,valid,StorageApi.Schema<Owner>()).Point.X,"reuse after failure");
    });
}
