using System;
using System.Collections.Generic;
using System.IO;
using DCFApixels.WhimTex.Storage;
using WhimTex.Tests;
using static WhimTex.Tests.StorageContractTestAccess;

public static class StorageTransferDefinitionTests
{
    public sealed class Blur : ITransferable, IStorageExtensible
    {
        public ExtensionData Storage { get; set; }
        public float Radius = 5;
        public int Quality = 4;
        public void Transfer(ReadWriter rw)
        {
            rw.Record("test.transfer.blur", "behaviourVersion");
            rw.DefineVersion(1, Quality == 4); rw.DefineVersion(2);
            while (rw.Next()) switch (rw.FieldID)
            {
                case 0: rw.Field(ref Radius, "radius"); break;
                case 1: if (rw.Version >= 2) rw.Field(ref Quality, "quality"); break;
                default: rw.EndWrite(); break;
            }
            if (rw.IsReading && rw.Version == 1) Quality = 4;
        }
    }
    [StorageRecord("test.transfer.blur", VersionKey = "behaviourVersion")]
    [StorageVersion(1), StorageVersion(2)]
    public sealed class AttributeBlur : IStorageExtensible
    {
        public ExtensionData Storage { get; set; }
        [StorageField(0, "radius")] public float Radius = 5;
        [StorageField(1, "quality", SinceVersion = 2)] public int Quality = 4;
    }
    public sealed class Old : ITransferable, IStorageExtensible
    {
        public ExtensionData Storage { get; set; }
        public float Radius;
        public void Transfer(ReadWriter rw)
        { while (rw.Next()) switch (rw.FieldID) { case 0: rw.Field(ref Radius, "radius"); break; default: rw.EndWrite(); break; } }
    }
    public sealed class Future : ITransferable, IStorageExtensible
    {
        public ExtensionData Storage { get; set; }
        public float Radius;
        public byte[] Extra = { 1, 2, 255 };
        public void Transfer(ReadWriter rw)
        {
            rw.Record("test.transfer.blur", "behaviourVersion");
            while (rw.Next()) switch (rw.FieldID)
            { case 0: rw.Field(ref Radius, "radius"); break; case 7: rw.Field(ref Extra, "extra"); break; default: if (rw.FieldID > 7) rw.EndWrite(); break; }
        }
    }
    public sealed class Layer : ITransferable, IStorageExtensible
    {
        public ExtensionData Storage { get; set; }
        public List<Blur> Effects = new List<Blur>();
        public void Transfer(ReadWriter rw)
        {
            rw.Record("test.transfer.layer", "layerVersion");
            bool old = Effects != null && Effects.Count == 1 && Effects[0] != null && Effects[0].Quality == 4 && Effects[0].Storage == null;
            rw.DefineVersion(1, old); rw.DefineVersion(2);
            float radius = old ? Effects[0].Radius : 5;
            while (rw.Next()) switch (rw.FieldID)
            {
                case 0: if (rw.Version == 1) rw.Field(ref radius, "radius"); break;
                case 1: if (rw.Version >= 2) rw.Field(ref Effects, "effects"); break;
                default: rw.EndWrite(); break;
            }
            if (rw.IsReading && rw.Version == 1) Effects = new List<Blur> { new Blur { Radius = radius } };
        }
    }
    public sealed class Envelope : ITransferable, IStorageExtensible
    {
        public ExtensionData Storage { get; set; }
        public object Child;
        public Blur Embedded;
        public void Transfer(ReadWriter rw)
        {
            rw.Record("test.transfer.envelope");
            while (rw.Next()) switch (rw.FieldID)
            {
                case 0: rw.Field(ref Child, "child"); break;
                case 1: rw.Field(ref Embedded, "embedded", StorageFieldEncoding.Json); break;
                default: rw.EndWrite(); break;
            }
        }
    }
    public sealed class Duplicate : ITransferable, IStorageExtensible
    {
        public ExtensionData Storage { get; set; }
        int first, second;
        public void Transfer(ReadWriter rw)
        { rw.Record("test.invalid"); while (rw.Next()) switch(rw.FieldID) { case 0: rw.Field(ref first,"same"); break; case 1: rw.Field(ref second,"same"); break; default:rw.EndWrite();break; } }
    }
    public sealed class NoVersion : ITransferable, IStorageExtensible
    {
        public ExtensionData Storage { get; set; }
        int value;
        public void Transfer(ReadWriter rw)
        { rw.Record("test.no-writer"); rw.DefineVersion(1,false); while(rw.Next()) switch(rw.FieldID) { case 0:rw.Field(ref value,"value");break;default:rw.EndWrite();break;} }
    }
    public sealed class BadField : ITransferable, IStorageExtensible
    {
        public ExtensionData Storage { get; set; }
        IntPtr value;
        public void Transfer(ReadWriter rw)
        { rw.Record("test.bad-field");while(rw.Next())switch(rw.FieldID){case 0:rw.Field(ref value,"pointer");break;default:rw.EndWrite();break;} }
    }
    public sealed class Recursive : ITransferable, IStorageExtensible
    {
        public ExtensionData Storage { get; set; }
        public Recursive Child;
        public void Transfer(ReadWriter rw)
        {rw.Record("test.recursive-definition");while(rw.Next())switch(rw.FieldID){case 0:rw.Field(ref Child,"child");break;default:rw.EndWrite();break;}}
    }
    static StorageSerializer Serializer(params RecordSchema[] unused) => new StorageSerializer(new StorageRegistry().Seal());
    static byte[] Write<T>(StorageSerializer s, T value, RecordSchema<T> schema, bool json)
        => json ? System.Text.Encoding.UTF8.GetBytes(Json(s, value, schema)) : Binary(s, value, schema);
    static T Read<T>(StorageSerializer s, byte[] bytes, RecordSchema<T> schema, bool json)
    { if(json) return s.ReadJson(new StringReader(System.Text.Encoding.UTF8.GetString(bytes)),schema); return s.ReadBinary(new MemoryStream(bytes),schema); }
    static void Same(TestContext t,byte[] a,byte[] b,string message) => t.True(Convert.ToBase64String(a)==Convert.ToBase64String(b),message);
    static void Fails(TestContext t,Action action,string fragment)
    {
        Exception caught=null;
        try { action(); } catch(Exception error) { caught=error; }
        t.True(caught!=null,"Expected error: "+fragment);
        t.True(caught.ToString().Contains(fragment)||Convert.ToString(caught.Data["StoragePath"]).Contains(fragment),"Diagnostic: "+fragment+" / "+caught.Message);
    }

    public sealed class NamedProbe : ITransferable, IStorageExtensible
    {
        public ExtensionData Storage { get; set; }
        public string Key = "value";
        public int Value = 7;
        public bool ItemInstead, DefaultInstead;
        public void Transfer(ReadWriter rw)
        {
            while (rw.Next()) switch (rw.FieldID)
            {
                case 0:
                    if (ItemInstead) rw.Item(ref Value);
                    else if (DefaultInstead) rw.Field(ref Value, Key, 7);
                    else rw.Field(ref Value, Key);
                    break;
                default: rw.EndWrite(); break;
            }
        }
    }
    public sealed class ExplicitOwner : ITransferable, IStorageExtensible
    {
        public ExtensionData Storage { get; set; }
        public Blur Child = new Blur();
        public void Transfer(ReadWriter rw)
        {
            rw.Record("test.named-explicit");
            while (rw.Next()) switch (rw.FieldID)
            {
                case 0: rw.Field(ref Child, "child", TransferStorage.Schema<Blur>()); break;
                default: rw.EndWrite(); break;
            }
        }
    }
    static void NamedApi(TestContext t)
    {
        foreach (var method in typeof(ReadWriter).GetMethods(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance))
        {
            if (method.Name != "Field") continue;
            var args=method.GetParameters();
            t.True(args.Length>=2 && args[1].ParameterType==typeof(string) && args[1].Name=="name" && !args[1].IsOptional,"every public Field requires a name: "+method);
        }
        var schema=StorageContractTestAccess.Schema<NamedProbe>("test.named-probe",_=>new NamedProbe(),new[]{Layout(1,Key(0,"value"))});
        var s=new StorageSerializer(new StorageRegistry().Seal());
        foreach(bool json in new[]{false,true})
        {
            var source=new NamedProbe();var bytes=Write(s,source,schema,json);
            t.Equal(7,Read(s,bytes,schema,json).Value,"named field roundtrip");
            source.Key="wrong";Fails(t,()=>Write(s,source,schema,json),"Field key");
            source.DefaultInstead=true;Fails(t,()=>Write(s,source,schema,json),"Field key");
            source.Key=null;Fails(t,()=>Write(s,source,schema,json),"Field key");
            source.ItemInstead=true;Fails(t,()=>Write(s,source,schema,json),"collection element");
            var wrongRead=StorageContractTestAccess.Schema<NamedProbe>(schema.TypeId,_=>new NamedProbe{Key="wrong"},new[]{Layout(1,Key(0,"value"))});
            Fails(t,()=>Read(s,bytes,wrongRead,json),"Field key");
            t.Equal(7,Read(s,bytes,schema,json).Value,"session recovers after field validation failures");
            var explicitSchema=TransferStorage.Schema<ExplicitOwner>();
            var explicitSerializer=new StorageSerializer(new StorageRegistry().Register(explicitSchema).Seal());
            t.Equal(5f,Read(explicitSerializer,Write(explicitSerializer,new ExplicitOwner(),explicitSchema,json),explicitSchema,json).Child.Radius,"explicit child schema needs no registration");
        }
    }
    public static string Run() => TestContext.Run("Transfer-defined contracts, versions and preservation", t =>
    {
        NamedApi(t);
        var schema = TransferStorage.Schema<Blur>();
        t.True(ReferenceEquals(schema,TransferStorage.Schema<Blur>()),"cached schema");
        var attributes = AttributedStorage.CreateSchema<AttributeBlur>(canWrite:(in AttributeBlur v,int version)=>version==2||v.Quality==4);
        var oldSchema = StorageContractTestAccess.Schema<Old>(schema.TypeId,_=>new Old(),new[]{Layout(1,Key(0,"radius"))},versionKey:"behaviourVersion");
        var future = TransferStorage.Schema<Future>();
        var layer = TransferStorage.Schema<Layer>();
        var envelope = TransferStorage.Schema<Envelope>();
        var registry = new StorageRegistry().Register(schema).Register(layer).Register(envelope).Seal();
        var s = new StorageSerializer(registry);
        foreach(bool json in new[]{false,true})
        {
            foreach(int quality in new[]{4,7,4})
            {
                var value = new Blur { Radius=12,Quality=quality };
                var bytes = Write(s,value,schema,json);
                Same(t,bytes,Write(s,new AttributeBlur { Radius=12,Quality=quality },attributes,json),"manual/attribute wire equality");
                var copy = Read(s,bytes,schema,json);
                t.Equal(12f,copy.Radius,"radius"); t.Equal(quality,copy.Quality,"quality/version selection");
                if(quality==4) t.Equal(12f,Read(s,bytes,oldSchema,json).Radius,"old version accepts v1");
                else Fails(t,()=>Read(s,bytes,oldSchema,json),"version");
            }
            byte[] newer=Write(s,new Future { Radius=17 },future,json);
            var older=Read(s,newer,oldSchema,json); older.Radius=18;
            var back=Read(s,Write(s,older,oldSchema,json),future,json);
            t.Equal(18f,back.Radius,"known field edit"); Same(t,new byte[]{1,2,255},back.Extra,"same-version unknown bytes survive");
            var migrated=Read(s,Write(s,new Layer { Effects=new List<Blur>{new Blur {Radius=9}} },layer,json),layer,json);
            t.Equal(1,migrated.Effects.Count,"flat v1 migrates to list"); t.Equal(9f,migrated.Effects[0].Radius,"migration value");
            migrated.Effects.Add(new Blur {Radius=11,Quality=8});
            var chain=Read(s,Write(s,migrated,layer,json),layer,json);
            t.Equal(2,chain.Effects.Count,"structural v2");t.Equal(8,chain.Effects[1].Quality,"nested independent version");
            var box=Read(s,Write(s,new Envelope {Child=new Blur {Quality=6},Embedded=new Blur {Radius=19}},envelope,json),envelope,json);
            t.Equal(6,((Blur)box.Child).Quality,"polymorphic record"); t.Equal(19f,box.Embedded.Radius,"embedded JSON");
            var empty=Read(s,Write(s,new Envelope(),envelope,json),envelope,json);
            t.True(empty.Child==null&&empty.Embedded==null,"null fields");
            var onlyEnvelope=new StorageSerializer(new StorageRegistry().Register(envelope).Register(schema).Seal());
            t.True(onlyEnvelope!=null,"registered dependencies");
            var noVersion=TransferStorage.Schema<NoVersion>();
            Fails(t,()=>Write(s,new NoVersion(),noVersion,json),"No lossless writer");
            // A preserved v1 extension must not be silently moved into a semantically different v2.
            var extended=Read(s,newer,schema,json);extended.Quality=8;
            Fails(t,()=>Write(s,extended,schema,json),"unknown fields");
        }
        Fails(t,()=>TransferStorage.Schema<Duplicate>(),"Duplicate");
        Fails(t,()=>new StorageRegistry().Register(layer).Seal(),"effects");
        Fails(t,()=>TransferStorage.Schema<BadField>(),"pointer");
        Fails(t,()=>TransferStorage.CreateSchema<Blur>(_=>null),"null");
        var recursive=TransferStorage.Schema<Recursive>();
        var recursiveSerializer=new StorageSerializer(new StorageRegistry().Register(recursive).Seal());
        t.True(Read(recursiveSerializer,Write(recursiveSerializer,new Recursive{Child=new Recursive()},recursive,false),recursive,false).Child!=null,"recursive dependency without instantiating nested values during preparation");
        var cached=new RecordSchema<Blur>[8];
        System.Threading.Tasks.Parallel.For(0,cached.Length,i=>cached[i]=TransferStorage.Schema<Blur>());
        foreach(var entry in cached)t.True(ReferenceEquals(entry,schema),"published contract reused concurrently");
        var futureLayout=StorageContractTestAccess.Schema<Old>(schema.TypeId,_=>new Old(),new[]{Layout(3,1,Key(0,"radius"))},versionKey:"behaviourVersion");
        foreach(bool json in new[]{false,true})Fails(t,()=>Read(s,Write(s,new Old(),futureLayout,json),schema,json),"version");
    });
}
