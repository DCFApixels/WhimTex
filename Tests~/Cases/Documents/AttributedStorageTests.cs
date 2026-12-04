using StorageApi = DCFApixels.WhimTex.Storage.Storage;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using DCFApixels.WhimTex.Storage;
using UnityEngine;
using WhimTex.Tests;
using static WhimTex.Tests.StorageContractTestAccess;

public static class AttributedStorageTests
{
    public enum Flags : ulong { High = 1UL << 63 }
    public abstract class Base : IStorageExtensible
    {
        public ExtensionData Extensions { get; set; }
        [StorageField(0,"private")] private int secret = 19;
        public int Secret => secret;
    }
    [StorageRecord("auto.point")]
    public struct Point : IStorageExtensible
    {
        public ExtensionData Extensions { get; set; }
        [StorageField(0,"position")] public Vector3 Position;

    }
    public abstract class Effect : IStorageExtensible {
        public ExtensionData Extensions { get; set; } }
    [StorageRecord("auto.blur")]
    public sealed class Blur : Effect { [StorageField(0,"radius")] public float Radius=7; }
    [StorageRecord("auto.payload", Aliases=new[]{"auto.old-payload"})]
    public sealed class Payload : Base
    {
        // Declaration order deliberately differs from the storage order.
        [StorageField(9,"point")] public Point Point = new Point {Position=new Vector3(3,-2,1)};
        [StorageField(2,"text")] public string Text="雪 Привет \"test\"";
        [StorageField(1,"number")] public float Number=BitConverter.Int32BitsToSingle(unchecked((int)0x80000000));
        [StorageField(3,"flags")] public Flags Flags=Flags.High;
        [StorageField(4,"color")] public Color Color=new Color(2,-1,.3f,.7f);
        [StorageField(5,"packed")] public float[] Packed={1,-2,3};
        [StorageField(6,"list")] public List<Vector2> List=new List<Vector2>{new Vector2(3,4),new Vector2(5,6)};
        [StorageField(7,"nested")] public long[][] Nested={null,Array.Empty<long>(),new[]{long.MinValue,long.MaxValue}};
        [StorageField(8,"effect")] public Effect Effect=new Blur();
        [StorageField(10,"json",Encoding=StorageFieldEncoding.Json)] public Point Json=new Point{Position=new Vector3(8,9,10)};
        [StorageField(12,"points")] public Point[] Points={new Point{Position=Vector3.up}};
        [StorageField(13,"nullList")] public List<int> NullList;
        public int NotStored=42;
    }
    public sealed class Manual : ITransferable, IStorageExtensible
    {
        public ExtensionData Extensions { get; set; }
        public int Secret=19; public float Number=BitConverter.Int32BitsToSingle(unchecked((int)0x80000000));
        public string Text="雪 Привет \"test\""; public ulong Flags=1UL<<63; public Color Color=new Color(2,-1,.3f,.7f);
        public float[] Packed={1,-2,3}; public Vector2[] List={new Vector2(3,4),new Vector2(5,6)};
        public long[][] Nested={null,Array.Empty<long>(),new[]{long.MinValue,long.MaxValue}};
        public Effect Effect=new Blur();public Point Point=new Point{Position=new Vector3(3,-2,1)},Json=new Point{Position=new Vector3(8,9,10)};
        public Point[] Points={new Point{Position=Vector3.up}};public int[] NullList;
        public void Transfer(ReadWriter rw) { while(rw.Next())switch(rw.FieldID){
            case 0:rw.Field(ref Secret, "private");break;case 1:rw.Field(ref Number, "number");break;case 2:rw.Field(ref Text, "text");break;
            case 3:rw.Field(ref Flags, "flags");break;case 4:rw.Field(ref Color, "color");break;case 5:rw.Field(ref Packed, "packed");break;
            case 6:rw.Items(ref List,(ReadWriter r,ref Vector2 x)=>r.Item(ref x));break;
            case 7:rw.Items(ref Nested,(ReadWriter r,ref long[] x)=>r.Items(ref x,(ReadWriter s,ref long n)=>s.Item(ref n)));break;
            case 8:rw.Field(ref Effect, "effect", StorageFieldEncoding.Polymorphic);break;case 9:rw.Field(ref Point, "point");break;case 10:rw.JsonField(ref Json, "json");break;
            case 11:break;case 12:rw.Items(ref Points,(ReadWriter r,ref Point x)=>r.Item(ref x));break;
            case 13:rw.Items(ref NullList,(ReadWriter r,ref int x)=>r.Item(ref x));break;default:rw.EndWrite();break;}}
    }
    static readonly string[] Keys={"private","number","text","flags","color","packed","list","nested","effect","point","json",null,"points","nullList"};
    static RecordSchema<Manual> ManualSchema()=>StorageContractTestAccess.Schema<Manual>("auto.payload",_=>new Manual(),new[]{Layout(1,1,
        Keys.Select((x,i)=>new{x,i}).Where(x=>x.x!=null).Select(x=>Key(x.i,x.x)).ToArray())});
    static StorageRegistry Registry()=>new StorageRegistry().Register<Point>().Register<Blur>().Register<Payload>();
    static void Fails(TestContext t,Action body,string label)
    {try{body();}catch(Exception e) when(e is ArgumentException || e is StorageException || e is InvalidOperationException || e is TypeInitializationException){t.True(true,label);return;}t.True(false,label);}

    public static string Roundtrip()=>TestContext.Run("Attribute contracts match manual binary and JSON",t=>{
        var registry=Registry();var s=new StorageSerializer(registry);var schema=registry.Get<Payload>();var source=new Payload{NotStored=99};
        var bytes=Binary(s,source,schema);var json=Json(s,source,schema);
        t.True(bytes.SequenceEqual(Binary(s,new Manual(),ManualSchema())),"wire equals handwritten transfer");
        t.Equal(Json(s,new Manual(),ManualSchema()),json,"JSON equals handwritten transfer");
        foreach(var restored in new[]{Read(s,bytes,schema),s.ReadJson(new StringReader(json),schema),s.ReadJson(new StringReader(json.Replace("auto.payload","auto.old-payload")),schema)}){
            t.Equal(19,restored.Secret,"private inherited field");t.Equal(int.MinValue,BitConverter.SingleToInt32Bits(restored.Number),"signed zero");
            t.Equal(source.Text,restored.Text,"unicode");t.Equal(Flags.High,restored.Flags,"ulong enum");t.Equal(source.Color,restored.Color,"HDR color");
            t.True(source.Packed.SequenceEqual(restored.Packed),"packed array");t.True(source.List.SequenceEqual(restored.List),"typed list");
            t.True(restored.Nested[0]==null && restored.Nested[1].Length==0 && restored.Nested[2][0]==long.MinValue,"jagged arrays");
            t.Equal(7f,((Blur)restored.Effect).Radius,"polymorphic field");t.Equal(source.Point.Position,restored.Point.Position,"struct byref");
            t.Equal(source.Json.Position,restored.Json.Position,"JSON struct in binary");t.Equal(Vector3.up,restored.Points[0].Position,"record array");
            t.True(restored.NullList==null,"null list");t.Equal(42,restored.NotStored,"unmarked field untouched");
            t.True(!ReferenceEquals(source.Effect,restored.Effect),"independent instance");
        }
        source.Effect=null;source.List=new List<Vector2>();source.Packed=null;source.Points=null;
        var empty=Read(s,Binary(s,source,schema),schema);t.True(empty.Effect==null && empty.List.Count==0 && empty.Packed==null && empty.Points==null,"null/empty remain distinct");
        Parallel.For(0,8,_=>{var session=new StorageSerializer(registry);if(!Binary(session,new Payload(),schema).SequenceEqual(bytes))throw new Exception("parallel mismatch");});
        t.True(true,"cached model shared by independent sessions");
    });

    [StorageRecord("auto.evolving")]
    public sealed class Old : IStorageExtensible {
        public ExtensionData Extensions { get; set; } [StorageField(0,"value")] public int Value; }
    [StorageRecord("auto.evolving")][StorageVersion(1)]
    public sealed class New : IStorageExtensible
    {
        public ExtensionData Extensions { get; set; }
        [StorageField(0,"value")] public int Renamed;
        [StorageField(2,"extra")] public string Extra="default";
        public int MigrationSeen;
    }
    [StorageRecord("auto.evolving")][StorageVersion(1),StorageVersion(2)]
    public sealed class Migrating : IStorageExtensible
    {
        public ExtensionData Extensions { get; set; }
        [StorageField(0,"value")] public int Number;
        [StorageField(2,"extra",SinceVersion=2)] public string Extra="default";
    }
    [StorageRecord("auto.future")]
    public sealed class Future : Effect { [StorageField(0,"token")] public string Token="keep"; }
    [StorageRecord("auto.no-ctor")]
    public sealed class NoCtor : IStorageExtensible {
        public ExtensionData Extensions { get; set; } [StorageField(0,"n")] public int Number; public NoCtor(int n){Number=n;} }
    public static string Compatibility()=>TestContext.Run("Attributed versions, migrations and opaque preservation",t=>{
        var schema=StorageApi.CreateSchema<New>(afterRead:(ref New x,int version)=>x.MigrationSeen=version);
        var oldRegistry=new StorageRegistry().Register<Old>();var old=new StorageSerializer(oldRegistry);
        var current=new StorageSerializer(new StorageRegistry().Register(schema));
        var source=new New{Renamed=7,Extra="future data"};var oldSchema=oldRegistry.Get<Old>();
        foreach(bool binary in new[]{true,false}){
            var downgraded=binary?Read(old,Binary(current,source,schema),oldSchema):old.ReadJson(new StringReader(Json(current,source,schema)),oldSchema);
            t.Equal(7,downgraded.Value,"old known field");t.Equal(1,downgraded.Extensions.UnknownFieldCount,"unknown future field");
            downgraded.Value=8;
            var restored=binary?Read(current,Binary(old,downgraded,oldSchema),schema):current.ReadJson(new StringReader(Json(old,downgraded,oldSchema)),schema);
            t.Equal(8,restored.Renamed,"known edit survives");t.Equal("future data",restored.Extra,"unknown field survives");t.Equal(1,restored.MigrationSeen,"compatible addition retains version");
        }
        var migration=StorageApi.CreateSchema<Migrating>(canWrite:(in Migrating x,int version)=>version==2 || x.Extra=="default",
            afterRead:(ref Migrating x,int version)=>{if(version==1)x.Number+=10;});
        var migrating=new StorageSerializer(new StorageRegistry().Register(migration));
        var v1=new Migrating{Number=4};var compact=Binary(migrating,v1,migration);t.True(Json(migrating,v1,migration).Contains("\"recordVersion\":1"),"minimal certified version");
        var migrated=Read(migrating,compact,migration);t.Equal(14,migrated.Number,"after-read migration");t.Equal("default",migrated.Extra,"absent field default");
        var factorySchema=StorageApi.CreateSchema<NoCtor>(version=>new NoCtor(18));var factorySession=new StorageSerializer(new StorageRegistry().Register(factorySchema));
        t.Equal(21,Read(factorySession,Binary(factorySession,new NoCtor(21),factorySchema),factorySchema).Number,"explicit factory");
        var newerRegistry=Registry().Register<Future>();var olderRegistry=Registry();var newer=new StorageSerializer(newerRegistry);var older=new StorageSerializer(olderRegistry);
        var payload=new Payload{Effect=new Future()};var opaque=Read(older,Binary(newer,payload,newerRegistry.Get<Payload>()),olderRegistry.Get<Payload>());
        t.True(opaque.Effect==null && opaque.Extensions.HasOpaqueTypes,"unknown subtype retained in parent");
        var recovered=Read(newer,Binary(older,opaque,olderRegistry.Get<Payload>()),newerRegistry.Get<Payload>());
        t.Equal("keep",((Future)recovered.Effect).Token,"unknown subtype roundtrip");
    });

    [StorageRecord("bad.duplicate")] public sealed class Duplicate : Base { [StorageField(0,"other")] public int Value; }
    [StorageRecord("bad.name")] public sealed class DuplicateName : IStorageExtensible {
        public ExtensionData Extensions { get; set; } [StorageField(0,"x")] public int A;[StorageField(1,"x")] public int B; }
    [StorageRecord("bad.static")] public sealed class StaticField : IStorageExtensible {
        public ExtensionData Extensions { get; set; } [StorageField(0,"x")] public static int A; }
    [StorageRecord("bad.readonly")] public sealed class ReadonlyField : IStorageExtensible {
        public ExtensionData Extensions { get; set; } [StorageField(0,"x")] public readonly int A; }
    [StorageRecord("bad.dictionary")] public sealed class DictionaryField : IStorageExtensible {
        public ExtensionData Extensions { get; set; } [StorageField(0,"x")] public SortedDictionary<int,int> A; }
    [StorageRecord("bad.interval")] public sealed class Interval : IStorageExtensible {
        public ExtensionData Extensions { get; set; } [StorageField(0,"x",SinceVersion=3,UntilVersion=2)] public int A; }
    [StorageRecord("bad.absent")] public sealed class Absent : IStorageExtensible {
        public ExtensionData Extensions { get; set; } [StorageField(0,"x",SinceVersion=2)] public int A; }
    [StorageRecord("bad.versions")][StorageVersion(1)][StorageVersion(1)] public sealed class Versions : IStorageExtensible {
        public ExtensionData Extensions { get; set; } }
    public sealed class Missing : IStorageExtensible {
        public ExtensionData Extensions { get; set; } }
    [StorageRecord("bad.json")] public sealed class JsonAbstract : IStorageExtensible {
        public ExtensionData Extensions { get; set; } [StorageField(0,"x",Encoding=StorageFieldEncoding.Json)] public Effect A; }
    [StorageRecord("bad.poly")] public sealed class PolyStruct : IStorageExtensible {
        public ExtensionData Extensions { get; set; } [StorageField(0,"x",Encoding=StorageFieldEncoding.Polymorphic)] public Point A; }
    [StorageRecord("auto.concrete")] public class Concrete : IStorageExtensible {
        public ExtensionData Extensions { get; set; } [StorageField(0,"a")] public int A; }
    [StorageRecord("auto.derived")] public sealed class Derived : Concrete { [StorageField(1,"b")] public int B; }
    [StorageRecord("auto.holder")] public sealed class Holder : IStorageExtensible {
        public ExtensionData Extensions { get; set; } [StorageField(0,"a")] public Concrete A; }
    [StorageRecord("auto.loop")] public sealed class Loop : IStorageExtensible {
        public ExtensionData Extensions { get; set; } [StorageField(0,"child")] public Loop Child; }
    // Invalid schema metadata must win over an invalid transfer, before delegate compilation.
    [StorageRecord(" ")] public sealed class InvalidIdentity : IStorageExtensible {
        public ExtensionData Extensions { get; set; } [StorageField(0,"x",Encoding=StorageFieldEncoding.Json)] public Effect A; }
    [StorageRecord("bad.key",VersionKey="$bad")] public sealed class InvalidVersionKey : IStorageExtensible {
        public ExtensionData Extensions { get; set; } [StorageField(0,"x",Encoding=StorageFieldEncoding.Json)] public Effect A; }
    [StorageRecord("bad.early-versions")][StorageVersion(1)][StorageVersion(1)]
    public sealed class InvalidVersions : IStorageExtensible {
        public ExtensionData Extensions { get; set; } [StorageField(0,"x",Encoding=StorageFieldEncoding.Json)] public Effect A; }
    [StorageRecord("auto.схема",VersionKey="layout")][StorageVersion(3)][StorageVersion(1)][StorageVersion(2)]
    public sealed class SchemaOptions : IStorageExtensible
    {
        public ExtensionData Extensions { get; set; }
        [StorageField(0,"number")] public int Number=9;
        public int Marker;
    }
    static void SchemaFailure(TestContext t, Action action, string message)
    {
        Exception first=null,second=null;
        try{action();}catch(Exception error){first=error;}
        try{action();}catch(Exception error){second=error;}
        t.True(first is ArgumentException && first.Message==message,"schema validation precedes transfer compilation");
        t.True(ReferenceEquals(first,second),"original schema failure retained");
    }
    static void SchemaPreparation(TestContext t)
    {
        SchemaFailure(t,()=>StorageApi.Schema<InvalidIdentity>(),"A durable type ID and version key are required.");
        SchemaFailure(t,()=>StorageApi.Schema<InvalidVersionKey>(),"A durable type ID and version key are required.");
        SchemaFailure(t,()=>StorageApi.Schema<InvalidVersions>(),"Duplicate version.");
        var layouts=new[]{Layout(3,3,Key(0,"number")),Layout(1,1,Key(0,"number")),Layout(2,2,Key(0,"number"))};
        int factories=0;
        var first=StorageApi.CreateSchema<SchemaOptions>(_=>{factories++;return new SchemaOptions{Marker=100};},
            (in SchemaOptions x,int v)=>true,(ref SchemaOptions x,int v)=>x.Marker+=v);
        var second=StorageApi.CreateSchema<SchemaOptions>(_=>{factories++;return new SchemaOptions{Marker=200};},
            (in SchemaOptions x,int v)=>v>=2,(ref SchemaOptions x,int v)=>x.Marker+=10*v);
        var normal=StorageApi.Schema<SchemaOptions>();
        var manual=StorageContractTestAccess.Schema<SchemaOptions>("auto.схема",_=>new SchemaOptions(),layouts,versionKey:"layout");
        t.Equal(3,(int)layouts[0].GetType().GetProperty("Version").GetValue(layouts[0]),"schema leaves caller array order intact");
        layouts[0]=layouts[1]=layouts[2]=null;
        t.Equal(0,factories,"preparation never invokes factories");
        t.Equal(3,normal.CurrentVersion,"unordered versions sorted");
        t.True(ReferenceEquals(normal,StorageApi.Schema<SchemaOptions>()),"default schema cached");
        int index=0;
        foreach(var schema in new[]{first,second,normal,manual})
        {
            var session=new StorageSerializer(new StorageRegistry().Register(schema));
            var bytes=Binary(session,new SchemaOptions(),schema);var json=Json(session,new SchemaOptions(),schema);
            int version=index==0?1:index==1?2:3;
            t.True(json.Contains("\"layout\":"+version),"independent minimum-version callback");
            foreach(var restored in new[]{Read(session,bytes,schema),session.ReadJson(new StringReader(json),schema)})
            {
                t.Equal(9,restored.Number,"shared definition transfers values");
                t.Equal(index==0?101:index==1?220:0,restored.Marker,"independent factory and migration callbacks");
            }
            index++;
        }
        t.Equal(4,factories,"only explicit schema reads invoke factories");
        Fails(t,()=>StorageContractTestAccess.Schema<SchemaOptions>("\ud800",_=>new SchemaOptions(),new[]{Layout(1,1)}),"strict type ID UTF8 validation");
        Fails(t,()=>StorageContractTestAccess.Schema<SchemaOptions>("bad",_=>new SchemaOptions(),Array.Empty<object>()),"empty versions rejected");
        Fails(t,()=>StorageContractTestAccess.Schema<SchemaOptions>("bad",_=>new SchemaOptions(),new object[]{null}),"null layout rejected");
        Fails(t,()=>StorageContractTestAccess.Schema<SchemaOptions>("bad",null,new[]{Layout(1,1)}),"null factory rejected");
    }
    public static string Validation()=>TestContext.Run("Attribute validation and normal safety limits",t=>{
        SchemaPreparation(t);
        Fails(t,()=>StorageApi.Schema<Duplicate>(),"duplicate inherited ID");Fails(t,()=>StorageApi.Schema<DuplicateName>(),"duplicate JSON key");
        Fails(t,()=>StorageApi.Schema<StaticField>(),"static rejected");Fails(t,()=>StorageApi.Schema<ReadonlyField>(),"readonly rejected");
        Fails(t,()=>new StorageSerializer(new StorageRegistry().Register<DictionaryField>()),"external type without adapter rejected");Fails(t,()=>StorageApi.Schema<Interval>(),"interval rejected");
        Fails(t,()=>StorageApi.Schema<Absent>(),"unreachable field rejected");Fails(t,()=>StorageApi.Schema<Versions>(),"duplicate versions");
        Fails(t,()=>StorageApi.Schema<Missing>(),"record identity required");Fails(t,()=>StorageApi.Schema<JsonAbstract>(),"abstract JSON rejected");
        Fails(t,()=>StorageApi.Schema<PolyStruct>(),"struct polymorphism rejected");Fails(t,()=>StorageApi.Schema<NoCtor>(),"factory required");
        var recoveredFactory=StorageApi.CreateSchema<NoCtor>(_=>new NoCtor(8));
        var recoveredSession=new StorageSerializer(new StorageRegistry().Register(recoveredFactory));
        t.Equal(6,Read(recoveredSession,Binary(recoveredSession,new NoCtor(6),recoveredFactory),recoveredFactory).Number,"custom factory works after default factory failure");
        var registry=Registry().Register<Holder>().Register<Concrete>().Register<Loop>();var s=new StorageSerializer(registry);
        Fails(t,()=>Binary(s,new Holder{A=new Derived()},registry.Get<Holder>()),"no silent subtype slicing");
        var schema=registry.Get<Payload>();var json=Json(s,new Payload(),schema);
        Fails(t,()=>s.ReadJson(new StringReader(json.Replace("\"private\":19","\"private\":19,\"private\":20")),schema),"duplicate wire field rejected");
        t.True(!s.LastReadReport.HasValue,"failure clears report");
        var shallow=new StorageSerializer(registry,new StorageLimits(maxDepth:3));var loop=new Loop();loop.Child=loop;
        Fails(t,()=>Binary(shallow,loop,registry.Get<Loop>()),"cycle bounded");
        var limited=new StorageSerializer(registry,new StorageLimits(maxItems:1));
        Fails(t,()=>Binary(limited,new Payload(),schema),"collection limit on write");
        Fails(t,()=>Read(limited,Binary(s,new Payload(),schema),schema),"collection limit on read");
        t.Equal(19,Read(s,Binary(s,new Payload(),schema),schema).Secret,"session reusable after failure");
        var many=new Payload{List=Enumerable.Range(0,65537).Select(i=>new Vector2(i,-i)).ToList()};var restored=Read(s,Binary(s,many,schema),schema);
        t.Equal(65537,restored.List.Count,"large list without JSON fallback");t.Equal(new Vector2(65536,-65536),restored.List[65536],"large list tail");
    });
}
