using StorageApi = DCFApixels.WhimTex.Storage.Storage;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DCFApixels.WhimTex.Storage;
using WhimTex.Tests;
using static WhimTex.Tests.StorageContractTestAccess;

public static class StorageTransferDefinitionTests
{
    public sealed class Blur : ITransferable, IStorageExtensible
    {
        public ExtensionData Extensions { get; set; }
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
        public ExtensionData Extensions { get; set; }
        [StorageField(0, "radius")] public float Radius = 5;
        [StorageField(1, "quality", SinceVersion = 2)] public int Quality = 4;
    }
    public sealed class Old : ITransferable, IStorageExtensible
    {
        public ExtensionData Extensions { get; set; }
        public float Radius;
        public void Transfer(ReadWriter rw)
        { while (rw.Next()) switch (rw.FieldID) { case 0: rw.Field(ref Radius, "radius"); break; default: rw.EndWrite(); break; } }
    }
    public sealed class Future : ITransferable, IStorageExtensible
    {
        public ExtensionData Extensions { get; set; }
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
        public ExtensionData Extensions { get; set; }
        public List<Blur> Effects = new List<Blur>();
        public void Transfer(ReadWriter rw)
        {
            rw.Record("test.transfer.layer", "layerVersion");
            bool old = Effects != null && Effects.Count == 1 && Effects[0] != null && Effects[0].Quality == 4 && Effects[0].Extensions == null;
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
        public ExtensionData Extensions { get; set; }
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
        public ExtensionData Extensions { get; set; }
        int first, second;
        public void Transfer(ReadWriter rw)
        { rw.Record("test.invalid"); while (rw.Next()) switch(rw.FieldID) { case 0: rw.Field(ref first,"same"); break; case 1: rw.Field(ref second,"same"); break; default:rw.EndWrite();break; } }
    }
    public sealed class NoVersion : ITransferable, IStorageExtensible
    {
        public ExtensionData Extensions { get; set; }
        int value;
        public void Transfer(ReadWriter rw)
        { rw.Record("test.no-writer"); rw.DefineVersion(1,false); while(rw.Next()) switch(rw.FieldID) { case 0:rw.Field(ref value,"value");break;default:rw.EndWrite();break;} }
    }
    public sealed class BadField : ITransferable, IStorageExtensible
    {
        public ExtensionData Extensions { get; set; }
        IntPtr value;
        public void Transfer(ReadWriter rw)
        { rw.Record("test.bad-field");while(rw.Next())switch(rw.FieldID){case 0:rw.Field(ref value,"pointer");break;default:rw.EndWrite();break;} }
    }
    public sealed class Recursive : ITransferable, IStorageExtensible
    {
        public ExtensionData Extensions { get; set; }
        public Recursive Child;
        public void Transfer(ReadWriter rw)
        {rw.Record("test.recursive-definition");while(rw.Next())switch(rw.FieldID){case 0:rw.Field(ref Child,"child");break;default:rw.EndWrite();break;}}
    }
    static StorageSerializer Serializer(params RecordSchema[] unused) => new StorageSerializer(new StorageRegistry());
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
        public ExtensionData Extensions { get; set; }
        public string Key = "value";
        public int Value = 7;
        public bool ItemInstead, DefaultInstead;
        public void Transfer(ReadWriter rw)
        {
            while (rw.Next()) switch (rw.FieldID)
            {
                case 0:
                    if (ItemInstead) rw.Item(ref Value);
                    else if (DefaultInstead) rw.Field(ref Value, Key, defaultValue: 7);
                    else rw.Field(ref Value, Key);
                    break;
                default: rw.EndWrite(); break;
            }
        }
    }
    public sealed class ExplicitOwner : ITransferable, IStorageExtensible
    {
        public ExtensionData Extensions { get; set; }
        public Blur Child = new Blur();
        public void Transfer(ReadWriter rw)
        {
            rw.Record("test.named-explicit");
            while (rw.Next()) switch (rw.FieldID)
            {
                case 0: rw.Field(ref Child, "child", StorageApi.Schema<Blur>()); break;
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
        var s=new StorageSerializer(new StorageRegistry());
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
            var explicitSchema=StorageApi.Schema<ExplicitOwner>();
            var explicitSerializer=new StorageSerializer(new StorageRegistry().Register(explicitSchema));
            t.Equal(5f,Read(explicitSerializer,Write(explicitSerializer,new ExplicitOwner(),explicitSchema,json),explicitSchema,json).Child.Radius,"explicit child schema needs no registration");
        }
    }
    public sealed class VersionProbe : ITransferable, IStorageExtensible
    {
        public ExtensionData Extensions { get; set; }
        public int Number = 7;
        public int[] Versions = Array.Empty<int>();
        public void Transfer(ReadWriter rw)
        {
            rw.Record("rules.version");
            foreach (int version in Versions) rw.DefineVersion(version, canWrite: version == Versions[Versions.Length - 1]);
            while (rw.Next()) switch (rw.FieldID)
            { case 0: rw.Field(ref Number, "number"); break; default: rw.EndWrite(); break; }
        }
    }
    [StorageRecord("rules.version")]
    public class AttributeVersionProbe : IStorageExtensible
    {
        public ExtensionData Extensions { get; set; }
        [StorageField(0, "number")] public int Number = 7;
    }
    [StorageRecord("rules.version"), StorageVersion(1), StorageVersion(3)]
    public sealed class AttributeVersionGap : AttributeVersionProbe { }
    public sealed class VersionAdapter : StorageAdapter<AttributeVersionProbe>
    {
        readonly int[] versions;
        public VersionAdapter(params int[] versions) { this.versions = versions; }
        public override AttributeVersionProbe Create(int version) => new AttributeVersionProbe();
        public override void Transfer(ReadWriter rw, ref AttributeVersionProbe value)
        {
            rw.Record("rules.version");
            foreach (int version in versions) rw.DefineVersion(version);
            int number = value?.Number ?? 7;
            while (rw.Next()) switch (rw.FieldID)
            { case 0: rw.Field(ref number, "number"); break; default: rw.EndWrite(); break; }
            if (rw.IsReading) value.Number = number;
        }
    }
    [StorageRecord("rules.envelope")]
    public sealed class VersionEnvelope : IStorageExtensible
    {
        public ExtensionData Extensions { get; set; }
        [StorageField(0, "child")] public object Child;
        [StorageField(1, "tail")] public int Tail = 19;
    }
    static void VersionRules(TestContext t)
    {
        var definitions = typeof(ReadWriter).GetMethods().Where(m => m.Name == "DefineVersion").ToArray();
        t.True(definitions.Length == 1 && definitions[0].GetParameters()[1].ParameterType == typeof(bool), "one version API, no numeric minimum overload");
        t.True(typeof(StorageVersionAttribute).GetConstructors().Length == 1 && typeof(StorageVersionAttribute).GetProperty("MinimumReaderVersion") == null, "attribute exposes one version only");
        var implicitVersion = StorageApi.Schema<VersionProbe>();
        var explicitVersion = StorageApi.CreateSchema<VersionProbe>(_ => new VersionProbe { Versions = new[] { 1 } });
        var gap = StorageApi.CreateSchema<VersionProbe>(_ => new VersionProbe { Versions = new[] { 1, 3 } });
        var v2 = StorageApi.CreateSchema<VersionProbe>(_ => new VersionProbe { Versions = new[] { 2 } });
        var attributes = StorageApi.Schema<AttributeVersionProbe>();
        var attributeGap = StorageApi.Schema<AttributeVersionGap>();
        var adapter = new VersionAdapter();
        var adapterGap = new VersionAdapter(1, 3);
        var s = new StorageSerializer(new StorageRegistry());
        var ignore = new StorageSerializer(new StorageRegistry(), unknownData: UnknownDataHandling.Ignore);
        // An independent historical writer can still produce 2/1 headers; readers must not treat them as v1.
        var historical = StorageContractTestAccess.Schema<Old>("rules.version", _ => new Old(), new[] { Layout(2, 1, Key(0, "radius")) });
        foreach (bool json in new[] { false, true })
        {
            var one = Write(s, new VersionProbe(), implicitVersion, json);
            Same(t, one, Write(s, new VersionProbe { Versions = new[] { 1 } }, explicitVersion, json), "implicit and explicit v1 wire identity");
            Same(t, one, Write(s, new AttributeVersionProbe(), attributes, json), "Transfer and attribute wire identity");
            Same(t, one, Write(s, adapter.Wrap(new AttributeVersionProbe()), adapter.Schema, json), "adapter wire identity");
            t.Equal(7, Read(s, one, gap, json).Number, "explicit old manual reader retained");
            t.Equal(7, Read(s, one, attributeGap, json).Number, "explicit old attribute reader retained");
            t.Equal(7, Read(s, one, adapterGap.Schema, json).Value.Number, "explicit old adapter reader retained");
            var two = Write(s, new VersionProbe { Versions = new[] { 2 } }, v2, json);
            var three = Write(s, new VersionProbe { Versions = new[] { 1, 3 } }, gap, json);
            var oldHeader = Write(s, new Old(), historical, json);
            foreach (var reader in new[] { s, ignore }) foreach (var bytes in new[] { two, three, oldHeader })
            {
                Fails(t, () => Read(reader, bytes, implicitVersion, json), "reader version");
                Fails(t, () => Read(reader, bytes, explicitVersion, json), "reader version");
                Fails(t, () => Read(reader, bytes, attributes, json), "reader version");
                Fails(t, () => Read(reader, bytes, adapter.Schema, json), "reader version");
                t.True(reader.LastReadReport == null, "unsupported version is not a successful read");
            }
            Fails(t, () => Read(s, two, gap, json), "reader version");
            Fails(t, () => Read(s, two, attributeGap, json), "reader version");
            Fails(t, () => Read(s, two, adapterGap.Schema, json), "reader version");
            t.Equal(7, Read(s, one, implicitVersion, json).Number, "session usable after version rejection");

            var envelope = StorageApi.Schema<VersionEnvelope>();
            var current = new StorageSerializer(new StorageRegistry().Register(envelope).Register(v2));
            var older = new StorageSerializer(new StorageRegistry().Register(envelope).Register(implicitVersion));
            var data = Write(current, new VersionEnvelope { Child = new VersionProbe { Number = 42, Versions = new[] { 2 } } }, envelope, json);
            var opaque = Read(older, data, envelope, json);
            t.True(opaque.Child == null && opaque.Extensions.HasOpaqueTypes, "unsupported polymorphic version retained without interpretation");
            t.Equal(1, older.LastReadReport.Value.FutureRecords, "opaque future record reported");
            var replayed = Read(current, Write(older, opaque, envelope, json), envelope, json);
            // Unknown fields may move after known fields; compare the restored canonical encoding.
            Same(t, data, Write(current, replayed, envelope, json), "unsupported version and every value pass through unchanged");
            opaque.Extensions = opaque.Extensions.Clone(); opaque.Tail = 25;
            var back = Read(current, Write(older, opaque, envelope, json), envelope, json);
            t.Equal(42, ((VersionProbe)back.Child).Number, "new-old-new restores unsupported subtype");
            t.Equal(25, back.Tail, "parent edit survives opaque preservation");
        }
    }
    public sealed class DefaultProbe : ITransferable, IStorageExtensible
    {
        public ExtensionData Extensions { get; set; }
        public float Radius = 3, FloatDefault = 4;
        public int Count = 3, Plain = 11, Sparse = 3, TargetVersion = 1, MigrationSaw;
        public bool Enabled;
        public string Broken;
        public void Transfer(ReadWriter rw)
        {
            rw.Record("test.defaults"); rw.DefineVersion(1, TargetVersion == 1); rw.DefineVersion(2);
            while (rw.Next())
            {
                if (rw.IsReading && Broken == "early") return;
                switch (rw.FieldID)
                {
                    case 0:
                        if (rw.IsReading && Broken == "skip") break;
                        if (rw.IsReading && Broken == "plain") rw.Field(ref Radius, "radius");
                        else rw.Field(ref Radius, "radius", defaultValue: FloatDefault);
                        if (rw.IsReading && Broken == "twice") rw.Field(ref Radius, "radius", defaultValue: FloatDefault);
                        break;
                    case 1: rw.Field(ref Count, "count", defaultValue: rw.Version == 1 ? 4 : 8); break;
                    case 2: rw.Field(ref Enabled, "enabled", defaultValue: true); break;
                    case 3: rw.Field(ref Plain, "plain"); break;
                    case 65: rw.Field(ref Sparse, "sparse", defaultValue: 17); break;
                    default: if (rw.FieldID > 65) rw.EndWrite(); break;
                }
            }
            if (rw.IsReading) MigrationSaw = Count;
        }
    }
    // Independent pre-change writer: ordinary fields plus explicit omission, no default-reading metadata.
    public sealed class DefaultOracle : ITransferable
    {
        public float Radius = 4;
        public int Count = 4, Plain = 11, Sparse = 17;
        public bool Enabled = true, All, Empty;
        public void Transfer(ReadWriter rw)
        {
            while (rw.Next()) switch (rw.FieldID)
            {
                case 0: if (!Empty && (All || BitConverter.SingleToInt32Bits(Radius) != BitConverter.SingleToInt32Bits(4))) rw.Field(ref Radius,"radius"); break;
                case 1: if (!Empty && (All || Count != 4)) rw.Field(ref Count,"count"); break;
                case 2: if (!Empty && (All || !Enabled)) rw.Field(ref Enabled,"enabled"); break;
                case 3: if (!Empty) rw.Field(ref Plain,"plain"); break;
                case 65: if (!Empty && (All || Sparse != 17)) rw.Field(ref Sparse,"sparse"); break;
                default: if (rw.FieldID > 65) rw.EndWrite(); break;
            }
        }
    }
    [StorageRecord("test.default-envelope")]
    public sealed class DefaultEnvelope
    {
        [StorageField(0,"child")] public DefaultProbe Child;
        [StorageField(1,"items")] public DefaultProbe[] Items;
        [StorageField(2,"json", Encoding = StorageFieldEncoding.Json)] public DefaultProbe Embedded;
        [StorageField(3,"tail")] public int Tail = 23;
    }
    public sealed class DefaultAdapter : StorageAdapter<int>
    {
        public override int Create(int version) => 3;
        public override void Transfer(ReadWriter rw, ref int value)
        {
            rw.Record("test.default-adapter");
            while(rw.Next()) switch(rw.FieldID) {case 0:rw.Field(ref value,"value",defaultValue:4);break;default:rw.EndWrite();break;}
        }
        public override void AfterRead(ref int value, int version) { if (value != 4) throw new Exception("Adapter callback missed default"); }
    }
    static void Defaults(TestContext t)
    {
        var schema = StorageApi.CreateSchema<DefaultProbe>(_ => new DefaultProbe(), afterRead: (ref DefaultProbe value, int version) =>
            t.Equal(value.Count, value.MigrationSaw, "defaults available before inline migration and completion"));
        var oracle = StorageContractTestAccess.Schema<DefaultOracle>(schema.TypeId, _ => new DefaultOracle(),
            new[]{Layout(1,Key(0,"radius"),Key(1,"count"),Key(2,"enabled"),Key(3,"plain"),Key(65,"sparse"))});
        var s = new StorageSerializer(new StorageRegistry().Register(StorageApi.Schema<DefaultProbe>()));
        var adapter = new DefaultAdapter();
        foreach (bool json in new[]{false,true})
        {
            foreach (bool present in new[]{false,true})
            {
                var value = new DefaultProbe { Radius=present?9:4, Count=present?9:4, Enabled=!present, Sparse=present?9:17 };
                var bytes = Write(s,value,schema,json);
                Same(t,bytes,Write(s,new DefaultOracle {Radius=value.Radius,Count=value.Count,Enabled=value.Enabled,Sparse=value.Sparse},oracle,json),"unchanged omission bytes");
                var copy = Read(s,bytes,schema,json);
                t.Equal(value.Radius,copy.Radius,"float default/present");t.Equal(value.Count,copy.Count,"int default/present");
                t.Equal(value.Enabled,copy.Enabled,"bool default/present");t.Equal(value.Sparse,copy.Sparse,"sparse default/present");
            }
            var explicitDefaults = Read(s,Write(s,new DefaultOracle {All=true},oracle,json),schema,json);
            t.Equal(4,explicitDefaults.Count,"explicit stored default accepted");
            var emptyBytes = Write(s,new DefaultOracle {Empty=true},oracle,json);
            var empty = Read(s,emptyBytes,schema,json);
            t.Equal(4f,empty.Radius,"default overrides initializer 3");t.Equal(11,empty.Plain,"ordinary absent field keeps initializer");
            var v2 = Read(s,Write(s,new DefaultProbe {TargetVersion=2,Count=8},schema,json),schema,json);
            t.Equal(8,v2.Count,"default follows stored version");
            foreach (string broken in new[]{"skip","plain","twice","early"})
            {
                var bad = StorageApi.CreateSchema<DefaultProbe>(_ => new DefaultProbe {Broken=broken});
                Fails(t,()=>Read(s,emptyBytes,bad,json),broken=="twice"?"twice":"default");
            }
            foreach(int bits in new[]{unchecked((int)0x80000000),0x7fc00017})
            {
                float f=BitConverter.Int32BitsToSingle(bits);
                var floats=StorageApi.CreateSchema<DefaultProbe>(_=>new DefaultProbe{FloatDefault=f});
                t.Equal(bits,BitConverter.SingleToInt32Bits(Read(s,emptyBytes,floats,json).Radius),"default preserves float bits");
                var data=Write(s,new DefaultProbe{Radius=f,FloatDefault=f},floats,json);
                t.Equal(bits,BitConverter.SingleToInt32Bits(Read(s,data,floats,json).Radius),"exact float default omitted and restored");
            }
            var envelope=StorageApi.Schema<DefaultEnvelope>();
            var child=new DefaultProbe{Radius=4,Count=4,Enabled=true,Sparse=17};
            var nested=Read(s,Write(s,new DefaultEnvelope{Child=child,Items=new[]{child,child},Embedded=child},envelope,json),envelope,json);
            t.Equal(4f,nested.Child.Radius,"nested defaults");t.Equal(4,nested.Items[1].Count,"collection defaults");
            t.Equal(17,nested.Embedded.Sparse,"embedded JSON defaults");t.Equal(23,nested.Tail,"parent cursor intact");
            t.Equal(4,Read(s,Write(s,adapter.Wrap(4),adapter.Schema,json),adapter.Schema,json).Value,"external adapter default");
            // Same-version future data survives the new read-default pass.
            empty.Extensions=ReadJson(s,DefaultJson("\"extra\":42"),schema).Extensions;
            if (json) t.True(Json(s,empty,schema).Contains("\"extra\":42"),"unknown field retained");
        }
        foreach(string token in new[]{"null","\"bad\"","[]"})
            Fails(t,()=>ReadJson(s,DefaultJson("\"radius\":"+token),schema),"radius");
        var ordered=ReadJson(s,DefaultJson("\"sparse\":29,\"count\":13"),schema);
        t.Equal(29,ordered.Sparse,"JSON order independent");t.Equal(13,ordered.Count,"present wins");t.True(ordered.Enabled,"remaining default");
    }
    static string DefaultJson(string fields) => "{\"$storage\":1,\"$root\":{\"$type\":\"test.defaults\",\"recordVersion\":1,\"$minimumReaderVersion\":1,\"$fields\":{"+fields+"}}}";

    public static string Run() => TestContext.Run("Transfer-defined contracts, versions and preservation", t =>
    {
        NamedApi(t);
        Defaults(t);
        VersionRules(t);
        var schema = StorageApi.Schema<Blur>();
        t.True(ReferenceEquals(schema,StorageApi.Schema<Blur>()),"cached schema");
        var attributes = StorageApi.CreateSchema<AttributeBlur>(canWrite:(in AttributeBlur v,int version)=>version==2||v.Quality==4);
        var oldSchema = StorageContractTestAccess.Schema<Old>(schema.TypeId,_=>new Old(),new[]{Layout(1,Key(0,"radius"))},versionKey:"behaviourVersion");
        var future = StorageApi.Schema<Future>();
        var layer = StorageApi.Schema<Layer>();
        var envelope = StorageApi.Schema<Envelope>();
        var registry = new StorageRegistry().Register(schema).Register(layer).Register(envelope);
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
            var onlyEnvelope=new StorageSerializer(new StorageRegistry().Register(envelope).Register(schema));
            t.True(onlyEnvelope!=null,"registered dependencies");
            var noVersion=StorageApi.Schema<NoVersion>();
            Fails(t,()=>Write(s,new NoVersion(),noVersion,json),"No lossless writer");
            // A preserved v1 extension must not be silently moved into a semantically different v2.
            var extended=Read(s,newer,schema,json);extended.Quality=8;
            Fails(t,()=>Write(s,extended,schema,json),"unknown fields");
        }
        Fails(t,()=>StorageApi.Schema<Duplicate>(),"Duplicate");
        Fails(t,()=>new StorageSerializer(new StorageRegistry().Register(layer)),"effects");
        Fails(t,()=>StorageApi.Schema<BadField>(),"pointer");
        Fails(t,()=>StorageApi.CreateSchema<Blur>(_=>null),"null");
        var recursive=StorageApi.Schema<Recursive>();
        var recursiveSerializer=new StorageSerializer(new StorageRegistry().Register(recursive));
        t.True(Read(recursiveSerializer,Write(recursiveSerializer,new Recursive{Child=new Recursive()},recursive,false),recursive,false).Child!=null,"recursive dependency without instantiating nested values during preparation");
        var cached=new RecordSchema<Blur>[8];
        System.Threading.Tasks.Parallel.For(0,cached.Length,i=>cached[i]=StorageApi.Schema<Blur>());
        foreach(var entry in cached)t.True(ReferenceEquals(entry,schema),"published contract reused concurrently");
        var futureLayout=StorageContractTestAccess.Schema<Old>(schema.TypeId,_=>new Old(),new[]{Layout(3,1,Key(0,"radius"))},versionKey:"behaviourVersion");
        foreach(bool json in new[]{false,true})Fails(t,()=>Read(s,Write(s,new Old(),futureLayout,json),schema,json),"version");
    });
}
