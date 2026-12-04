using StorageApi = DCFApixels.WhimTex.Storage.Storage;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using DCFApixels.WhimTex.Storage;
using WhimTex.Tests;
using static WhimTex.Tests.StorageContractTestAccess;

public static class AutomaticSchemaContractsTests
{
    static byte[] Write<T>(StorageSerializer serializer, T value, bool json)
    {
        if (json)
        {
            using var writer = new StringWriter(); serializer.WriteJson(writer, ref value);
            return Encoding.UTF8.GetBytes(writer.ToString());
        }
        using var output = new MemoryStream(); serializer.WriteBinary(output, ref value); return output.ToArray();
    }
    static T Read<T>(StorageSerializer serializer, byte[] bytes, bool json)
    {
        if (json) { using var reader = new StringReader(Encoding.UTF8.GetString(bytes)); return serializer.ReadJson<T>(reader); }
        using var input = new MemoryStream(bytes); return serializer.ReadBinary<T>(input);
    }
    static byte[] Explicit<T>(T value, RecordSchema<T> schema, bool json)
    {
        var serializer = new StorageSerializer(new StorageRegistry().Register(schema));
        return json ? Encoding.UTF8.GetBytes(Json(serializer, value, schema)) : Binary(serializer, value, schema);
    }
    static void Same(TestContext t, byte[] expected, byte[] actual, string message)
        => t.Equal(Convert.ToBase64String(expected), Convert.ToBase64String(actual), message);
    static Exception Fails(TestContext t, Action action, params string[] fragments)
    {
        Exception caught = null;
        try { action(); } catch (Exception error) { caught = error; }
        t.True(caught != null, "Expected failure");
        string text = caught.ToString() + " " + caught.Data["StoragePath"];
        foreach (string fragment in fragments)
            t.True(text.IndexOf(fragment, StringComparison.OrdinalIgnoreCase) >= 0, "Diagnostic contains " + fragment + ": " + text);
        return caught;
    }

    // Deliberately keep an explicit schema as an independent pre-change wire oracle.
    public sealed class Oracle : ITransferable, IStorageExtensible
    {
        public ExtensionData Extensions { get; set; }
        public int Number = 17, Quality = 4;
        public void Transfer(ReadWriter rw)
        {
            while (rw.Next()) switch (rw.FieldID)
            {
                case 0: rw.Field(ref Number, "number"); break;
                case 1: if (rw.Version >= 2) rw.Field(ref Quality, "quality"); break;
                default: rw.EndWrite(); break;
            }
        }
    }
    static RecordSchema<Oracle> OracleSchema(string typeId, int version, int minimum)
        => StorageContractTestAccess.Schema<Oracle>(typeId, _ => new Oracle(), new[] {
            version == 1 ? Layout(1, minimum, Key(0, "number")) :
            Layout(version, minimum, Key(0, "number"), Key(1, "quality")) });

    public sealed class FactoryRecord : ITransferable, IStorageExtensible
    {
        public ExtensionData Extensions { get; set; }
        public int Number, Quality = 4, ReadVersion;
        FactoryRecord(int number) { Number = number; }
        public static int Creations;
        public static readonly RecordFactory<FactoryRecord> Factory = version => { Creations++; return new FactoryRecord(17); };
        public static FactoryRecord Value(int number, int quality = 4) => new FactoryRecord(number) { Quality = quality };
        public void Transfer(ReadWriter rw)
        {
            rw.Record("automatic.factory"); rw.Alias("automatic.factory.old");
            rw.DefineVersion(1, 1, Quality == 4); rw.DefineVersion(2, 2);
            while (rw.Next()) switch (rw.FieldID)
            {
                case 0: rw.Field(ref Number, "number"); break;
                case 1: if (rw.Version >= 2) rw.Field(ref Quality, "quality"); break;
                default: rw.EndWrite(); break;
            }
            if (rw.IsReading) { ReadVersion = rw.Version; if (rw.Version == 1) Quality = 4; }
        }
    }

    public sealed class Converters : ITransferable, IStorageExtensible
    {
        public ExtensionData Extensions { get; set; }
        public int[] Array = { 2, 4 };
        public List<int> List = new List<int> { 6, 8 };
        public float Quantized = 1.25f;
        public FactoryRecord Embedded = FactoryRecord.Value(23);
        public object Polymorphic = FactoryRecord.Value(29, 7);
        public static int Calls;
        static readonly TransferItem<int> Element = (ReadWriter rw, ref int value) => { Calls++; rw.Item(ref value); };
        static readonly TransferItem<float> ConvertQuarter = (ReadWriter rw, ref float value) =>
        {
            Calls++;
            if (!rw.IsReading && (value < 0 || value * 4 != Math.Floor(value * 4)))
                throw new InvalidDataException("Invalid quantized value");
            int stored = (int)(value * 4); rw.Field(ref stored, "quantized");
            if (rw.IsReading) value = stored * .25f;
        };
        public void Transfer(ReadWriter rw)
        {
            rw.Record("automatic.converters");
            while (rw.Next()) switch (rw.FieldID)
            {
                case 0: rw.Items(ref Array, "array", Element); break;
                case 1: rw.Items(ref List, "list", Element); break;
                case 2: rw.Field(ref Quantized, "quantized", ConvertQuarter); break;
                case 3: rw.JsonField(ref Embedded, "embedded", StorageApi.Schema(FactoryRecord.Factory)); break;
                case 4: rw.Field(ref Polymorphic, "polymorphic", StorageFieldEncoding.Polymorphic); break;
                default: rw.EndWrite(); break;
            }
        }
    }
    public static string TransferContracts() => TestContext.Run("Automatic Transfer contracts, factories, aliases and named converters", t =>
    {
        var schema = StorageApi.Schema(FactoryRecord.Factory);
        int prepared = FactoryRecord.Creations;
        t.True(prepared > 0, "Preparation uses custom factory instead of a default constructor");
        t.True(ReferenceEquals(schema, StorageApi.Schema(FactoryRecord.Factory)), "Custom-factory contract is cached");
        var registry = new StorageRegistry().Register(FactoryRecord.Factory);
        t.Equal(prepared, FactoryRecord.Creations, "Registration reuses preparation");
        Fails(t, () => StorageApi.Schema<FactoryRecord>(_ => FactoryRecord.Value(99)), "different factory");
        Converters.Calls = 0; registry.Register<Converters>();
        t.Equal(0, Converters.Calls, "Custom converters never execute while collecting fields");
        var serializer = new StorageSerializer(registry);
        foreach (bool json in new[] { false, true })
        {
            foreach (int quality in new[] { 4, 7, 4 })
            {
                int version = quality == 4 ? 1 : 2;
                var bytes = Write(serializer, FactoryRecord.Value(31, quality), json);
                Same(t, Explicit(new Oracle { Number = 31, Quality = quality }, OracleSchema("automatic.factory", version, version), json), bytes, "Explicit and automatic wire match");
                var copy = Read<FactoryRecord>(serializer, bytes, json);
                t.Equal(31, copy.Number, "Value"); t.Equal(quality, copy.Quality, "Quality"); t.Equal(version, copy.ReadVersion, "Minimum compatible layout");
            }
            var alias = Explicit(new Oracle { Number = 41 }, OracleSchema("automatic.factory.old", 1, 1), json);
            var aliased = Read<FactoryRecord>(serializer, alias, json);
            t.Equal(41, aliased.Number, "Transfer alias resolves in the registry");
            Same(t, Explicit(new Oracle { Number = 41 }, OracleSchema("automatic.factory", 1, 1), json), Write(serializer, aliased, json), "Alias rewrites with canonical identity");
            var source = new Converters(); var converted = Read<Converters>(serializer, Write(serializer, source, json), json);
            t.Equal(4, converted.Array[1], "Named array item converter"); t.Equal(8, converted.List[1], "Named list item converter");
            t.Equal(1.25f, converted.Quantized, "Explicit scalar converter"); t.Equal(23, converted.Embedded.Number, "Named embedded JSON");
            t.Equal(7, ((FactoryRecord)converted.Polymorphic).Quality, "Named polymorphic field");
            source.Array = null; source.List = null; source.Embedded = null; source.Polymorphic = null;
            converted = Read<Converters>(serializer, Write(serializer, source, json), json);
            t.True(converted.Array == null && converted.List == null && converted.Embedded == null && converted.Polymorphic == null, "Null fields retain null");
            source.Quantized = -.25f; Fails(t, () => Write(serializer, source, json), "quantized");
            t.Equal(17, Read<FactoryRecord>(serializer, Write(serializer, FactoryRecord.Value(17), json), json).Number, "Serializer recovers after converter failure");
        }
        var missing = new StorageSerializer(new StorageRegistry());
        Fails(t, () => Write(missing, FactoryRecord.Value(1), false), "registered");
    });

    public abstract class Inherited : IStorageExtensible
    {
        public ExtensionData Extensions { get; set; }
        [StorageField(0, "number")] int number = 17;
        public int Number { get => number; set => number = value; }
        public int Derived, ReadVersion;
        protected abstract bool NeedsVersionTwo { get; }
        [StorageCanWriteVersion] bool Choose(int version) => version == 2 || !NeedsVersionTwo;
        [StorageAfterRead] void Finish(int version) { ReadVersion = version; Derived = number * 2; }
    }
    [StorageRecord("automatic.lifecycle")]
    [StorageVersion(1, 1), StorageVersion(2, 2)]
    public sealed class InheritedOwner : Inherited
    {
        [StorageField(1, "quality", SinceVersion = 2)] public int Quality = 4;
        protected override bool NeedsVersionTwo => Quality != 4;
    }
    [StorageRecord("automatic.lifecycle.struct")]
    [StorageVersion(1, 1), StorageVersion(2, 2)]
    public struct StructOwner : IStorageExtensible
    {
        public ExtensionData Extensions { get; set; }
        [StorageField(0, "number")] public int Number;
        [StorageField(1, "quality", SinceVersion = 2)] public int Quality;
        public int Derived, ReadVersion;
        [StorageCanWriteVersion] bool Choose(int version) => version == 2 || Quality == 0;
        [StorageAfterRead] void Finish(int version) { ReadVersion = version; Derived = Number * 3; }

    }
    [StorageRecord("automatic.preserved")]
    [StorageVersion(1, 1)]
    public sealed class LifecycleOlder : IStorageExtensible
    {
        public ExtensionData Extensions { get; set; }
        [StorageField(0, "number")] public int Number;
        public int HookCalls;
        [StorageAfterRead] void Finish(int version) { HookCalls++; Number++; Extensions = null; }
    }
    public sealed class PreservedFuture : ITransferable, IStorageExtensible
    {
        public ExtensionData Extensions { get; set; }
        public int Number;
        public byte[] Extra = { 0, 7, 255 };
        public void Transfer(ReadWriter rw)
        {
            rw.Record("automatic.preserved"); rw.DefineVersion(2, 1);
            while (rw.Next()) switch (rw.FieldID)
            {
                case 0: rw.Field(ref Number, "number"); break;
                case 1: rw.Field(ref Extra, "extra"); break;
                default: rw.EndWrite(); break;
            }
        }
    }
    public sealed class TransferOlder : ITransferable, IStorageExtensible
    {
        public ExtensionData Extensions { get; set; }
        public int Number;
        public void Transfer(ReadWriter rw)
        {
            rw.Record("automatic.preserved"); rw.DefineVersion(1, 1);
            while (rw.Next()) switch (rw.FieldID)
            { case 0: rw.Field(ref Number, "number"); break; default: rw.EndWrite(); break; }
        }
    }
    [StorageRecord("automatic.after-read-check")]
    public sealed class ReadCheck : IStorageExtensible
    {
        public ExtensionData Extensions { get; set; }
        [StorageField(0, "number")] public int Number;
        [StorageAfterRead] void Validate(int version) { if (Number < 0) throw new InvalidDataException("negative owner value"); }
    }
    public static string LifecycleContracts() => TestContext.Run("Private/inherited/struct lifecycle hooks and preserved unknown fields", t =>
    {
        var serializer = new StorageSerializer(new StorageRegistry().Register<InheritedOwner>().Register<StructOwner>().Register<ReadCheck>());
        var older = new StorageSerializer(new StorageRegistry().Register<LifecycleOlder>());
        var transferOlder = new StorageSerializer(new StorageRegistry().Register<TransferOlder>());
        var future = new StorageSerializer(new StorageRegistry().Register<PreservedFuture>());
        foreach (bool json in new[] { false, true })
        {
            foreach (int quality in new[] { 4, 9 })
            {
                int version = quality == 4 ? 1 : 2;
                var bytes = Write(serializer, new InheritedOwner { Number = 21, Quality = quality }, json);
                Same(t, Explicit(new Oracle { Number = 21, Quality = quality }, OracleSchema("automatic.lifecycle", version, version), json), bytes, "Inherited private predicate selects exact wire");
                var read = Read<InheritedOwner>(serializer, bytes, json);
                t.Equal(quality, read.Quality, "Versioned defaults"); t.Equal(42, read.Derived, "Inherited private afterRead"); t.Equal(version, read.ReadVersion, "Hook receives selected version");
            }
            foreach (int quality in new[] { 0, 8 })
            {
                var read = Read<StructOwner>(serializer, Write(serializer, new StructOwner { Number = 11, Quality = quality }, json), json);
                t.Equal(33, read.Derived, "AfterRead mutates original struct through ref"); t.Equal(quality == 0 ? 1 : 2, read.ReadVersion, "Struct version predicate");
            }
            var bytesFuture = Write(future, new PreservedFuture { Number = 5 }, json);
            var old = Read<LifecycleOlder>(older, bytesFuture, json);
            t.Equal(1, old.HookCalls, "AfterRead executes once"); t.Equal(6, old.Number, "Migration modifies known field");
            t.True(old.Extensions != null && !old.Extensions.IsFullyUnderstood, "AfterRead cannot accidentally discard unknown data");
            old.Number = 19;
            var restored = Read<PreservedFuture>(future, Write(older, old, json), json);
            t.Equal(19, restored.Number, "Known edit survives new-old-new"); Same(t, new byte[] { 0, 7, 255 }, restored.Extra, "Unknown bytes survive lifecycle hook");
            var transferCopy = Read<TransferOlder>(transferOlder, bytesFuture, json);
            t.True(transferCopy.Extensions != null && !transferCopy.Extensions.IsFullyUnderstood, "Two-number DefineVersion retains forward-reader policy");
            transferCopy.Number = 27;
            restored = Read<PreservedFuture>(future, Write(transferOlder, transferCopy, json), json);
            t.Equal(27, restored.Number, "Transfer old reader retains known edit");
            Same(t, new byte[] { 0, 7, 255 }, restored.Extra, "Transfer unknown field roundtrip");
            var invalid = Write(serializer, new ReadCheck { Number = -1 }, json);
            Fails(t, () => Read<ReadCheck>(serializer, invalid, json), "negative owner value");
            t.Equal(7, Read<ReadCheck>(serializer, Write(serializer, new ReadCheck { Number = 7 }, json), json).Number, "Read session recovers after hook rejection");
        }
    });

    public abstract class ForeignBase { }
    public sealed class ForeignValue : ForeignBase
    {
        public int Number { get; }
        public int Quality { get; }
        public int MigratedVersion { get; }
        public ForeignValue(int number, int quality = 4, int migratedVersion = 0) { Number = number; Quality = quality; MigratedVersion = migratedVersion; }
    }
    public sealed class ForeignAdapter : StorageAdapter<ForeignValue>
    {
        readonly string identity;
        public int Preparations, Completions;
        public ForeignAdapter() { identity = "automatic.foreign"; }
        public override void Transfer(ReadWriter rw, ref ForeignValue value)
        {
            if (identity == null) throw new InvalidOperationException("Adapter invoked before derived constructor");
            if (rw.IsPreparing) Preparations++;
            rw.Record(identity); rw.Alias("automatic.foreign.old");
            int number = value?.Number ?? 17, quality = value?.Quality ?? 4;
            rw.DefineVersion(1, 1, quality == 4); rw.DefineVersion(2, 2);
            while (rw.Next()) switch (rw.FieldID)
            {
                case 0: rw.Field(ref number, "number"); break;
                case 1: if (rw.Version >= 2) rw.Field(ref quality, "quality"); break;
                default: rw.EndWrite(); break;
            }
            if (rw.IsReading) value = new ForeignValue(number, quality);
        }
        public override void AfterRead(ref ForeignValue value, int version)
        { Completions++; value = new ForeignValue(value.Number, value.Quality, version); }
    }
    public sealed class AdapterOwner : ITransferable, IStorageExtensible
    {
        public ExtensionData Extensions { get; set; }
        public ForeignValue Value;
        public List<ForeignValue> Values;
        public ForeignBase Polymorphic;
        public void Transfer(ReadWriter rw)
        {
            rw.Record("automatic.adapter-owner");
            while (rw.Next()) switch (rw.FieldID)
            {
                case 0: rw.Field(ref Value, "value"); break;
                case 1: rw.Field(ref Values, "values"); break;
                case 2: rw.Field(ref Polymorphic, "polymorphic", StorageFieldEncoding.Polymorphic); break;
                default: rw.EndWrite(); break;
            }
        }
    }
    public static string AdapterContracts() => TestContext.Run("Automatic adapter preparation, immutable values, versions and null fields", t =>
    {
        var adapter = new ForeignAdapter(); t.Equal(0, adapter.Preparations, "Base constructor does not call virtual Transfer");
        var registry = new StorageRegistry().Register(adapter).Register<AdapterOwner>();
        t.True(adapter.Preparations > 0, "Registration collects adapter contract after construction");
        t.Equal(0, adapter.Completions, "Preparation never calls AfterRead");
        int prepared = adapter.Preparations;
        t.True(ReferenceEquals(adapter.Schema, adapter.Schema), "Adapter contract is cached");
        t.Equal(prepared, adapter.Preparations, "Repeated Schema access is hot");
        var serializer = new StorageSerializer(registry);
        foreach (bool json in new[] { false, true })
        {
            foreach (int quality in new[] { 4, 9 })
            {
                int version = quality == 4 ? 1 : 2;
                var wrapped = adapter.Wrap(new ForeignValue(37, quality));
                var bytes = Write(serializer, wrapped, json);
                Same(t, Explicit(new Oracle { Number = 37, Quality = quality }, OracleSchema("automatic.foreign", version, version), json), bytes, "Automatic adapter exact wire");
                var read = Read<AdaptedValue<ForeignValue>>(serializer, bytes, json);
                t.Equal(37, read.Value.Number, "Immutable value"); t.Equal(quality, read.Value.Quality, "Adapter versions"); t.Equal(version, read.Value.MigratedVersion, "Adapter completion constructs migrated object");
            }
            var alias = Explicit(new Oracle { Number = 43 }, OracleSchema("automatic.foreign.old", 1, 1), json);
            t.Equal(43, Read<AdaptedValue<ForeignValue>>(serializer, alias, json).Value.Number, "Adapter Transfer alias");
            var owner = new AdapterOwner { Value = new ForeignValue(1), Values = new List<ForeignValue> { null, new ForeignValue(2, 9) }, Polymorphic = new ForeignValue(3) };
            var readOwner = Read<AdapterOwner>(serializer, Write(serializer, owner, json), json);
            t.Equal(1, readOwner.Value.Number, "Automatic adapter field"); t.True(readOwner.Values[0] == null, "Null adapted collection item");
            t.Equal(9, readOwner.Values[1].Quality, "Automatic adapter collection"); t.Equal(3, ((ForeignValue)readOwner.Polymorphic).Number, "Adapted polymorphic field");
            readOwner = Read<AdapterOwner>(serializer, Write(serializer, new AdapterOwner(), json), json);
            t.True(readOwner.Value == null && readOwner.Values == null && readOwner.Polymorphic == null, "Null adapted fields");
            Fails(t, () => Write(serializer, adapter.Wrap(null), json), "null");
        }
        t.Equal(prepared, adapter.Preparations, "IO does not repeat adapter preparation");
    });

    [StorageRecord("automatic.invalid.static")]
    public sealed class StaticHook : IStorageExtensible {
        public ExtensionData Extensions { get; set; } [StorageAfterRead] static void Finish(int version) { } }
    [StorageRecord("automatic.invalid.return")]
    public sealed class ReturnHook : IStorageExtensible {
        public ExtensionData Extensions { get; set; } [StorageAfterRead] bool Finish(int version) => true; }
    [StorageRecord("automatic.invalid.args")]
    public sealed class ArgsHook : IStorageExtensible {
        public ExtensionData Extensions { get; set; } [StorageCanWriteVersion] bool Choose(string version) => true; }
    [StorageRecord("automatic.invalid.ref")]
    public sealed class RefHook : IStorageExtensible {
        public ExtensionData Extensions { get; set; } [StorageAfterRead] void Finish(ref int version) { } }
    [StorageRecord("automatic.invalid.generic")]
    public sealed class GenericHook : IStorageExtensible {
        public ExtensionData Extensions { get; set; } [StorageAfterRead] void Finish<T>(int version) { } }
    [StorageRecord("automatic.invalid.both")]
    public sealed class BothHooks : IStorageExtensible {
        public ExtensionData Extensions { get; set; } [StorageAfterRead, StorageCanWriteVersion] bool Finish(int version) => true; }
    [StorageRecord("automatic.invalid.duplicate")]
    public sealed class DuplicateHooks : IStorageExtensible
    {
        public ExtensionData Extensions { get; set; } [StorageAfterRead] void First(int version) { } [StorageAfterRead] void Second(int version) { } }
    public abstract class HookBase : IStorageExtensible {
        public ExtensionData Extensions { get; set; } [StorageAfterRead] void Finish(int version) { } }
    [StorageRecord("automatic.invalid.inherited")]
    public sealed class DuplicateInheritedHook : HookBase { [StorageAfterRead] void FinishAgain(int version) { } }
    [StorageRecord("automatic.invalid.writers")]
    public sealed class DuplicateWriters : IStorageExtensible
    {
        public ExtensionData Extensions { get; set; } [StorageCanWriteVersion] bool First(int version) => true; [StorageCanWriteVersion] bool Second(int version) => true; }
    [StorageRecord("automatic.no-lossless-version")]
    [StorageVersion(1), StorageVersion(2)]
    public sealed class NoLosslessVersion : IStorageExtensible
    {
        public ExtensionData Extensions { get; set; } [StorageCanWriteVersion] bool Choose(int version) => false; }

    public sealed class AliasProbe : ITransferable, IStorageExtensible
    {
        public ExtensionData Extensions { get; set; }
        public int Mode;
        int value;
        public void Transfer(ReadWriter rw)
        {
            rw.Record("automatic.alias-probe");
            if (Mode == 0) { rw.Alias("old"); rw.Alias("old"); }
            if (Mode == 1) rw.Alias(rw.Version == 0 ? "old-a" : "old-b");
            if (Mode == 2) rw.Alias("automatic.alias-probe");
            if (Mode == 3) rw.Alias(" ");
            while (rw.Next()) switch (rw.FieldID)
            {
                case 0: if (Mode == 4) rw.Alias("late"); rw.Field(ref value, "value"); break;
                default: rw.EndWrite(); break;
            }
        }
    }
    public sealed class BadVersions : ITransferable, IStorageExtensible
    {
        public ExtensionData Extensions { get; set; }
        public void Transfer(ReadWriter rw)
        { rw.Record("automatic.bad-versions"); rw.DefineVersion(1, 2); while (rw.Next()) rw.EndWrite(); }
    }
    public sealed class NullConverter : ITransferable, IStorageExtensible
    {
        public ExtensionData Extensions { get; set; }
        int[] values;
        public void Transfer(ReadWriter rw)
        {
            rw.Record("automatic.null-converter");
            while (rw.Next()) switch (rw.FieldID)
            { case 0: rw.Items(ref values, "values", (TransferItem<int>)null); break; default: rw.EndWrite(); break; }
        }
    }
    public sealed class MissingDependency : ITransferable, IStorageExtensible
    {
        public ExtensionData Extensions { get; set; }
        public AdapterOwner Child;
        public void Transfer(ReadWriter rw)
        { rw.Record("automatic.missing"); while (rw.Next()) switch (rw.FieldID) { case 0: rw.Field(ref Child, "child"); break; default: rw.EndWrite(); break; } }
    }
    [StorageRecord("api.factory", Aliases = new[] { "api.factory.old" })]
    public sealed class ApiFactory
    {
        [StorageField(0, "number")] public int Number;
        public ApiFactory(int number) { Number = number; }
    }
    [StorageRecord("api.ambiguous")]
    public sealed class AmbiguousContract : ITransferable
    {
        public void Transfer(ReadWriter rw) { rw.Record("api.ambiguous"); while (rw.Next()) rw.EndWrite(); }
    }
    static void PublicApi(TestContext t)
    {
        t.True(!ContractType("AttributedStorage").IsVisible && !ContractType("TransferStorage").IsVisible, "preparation backends are internal");
        t.Equal(1, typeof(StorageSerializer).GetConstructors().Length, "one public serializer constructor");
        t.True(typeof(StorageRegistry).GetMethod("Seal") == null, "registry preparation is internal");
        t.True(typeof(IStorageExtensible).GetProperty("Extensions") != null && typeof(IStorageExtensible).GetProperty("Storage") == null, "extension data has an unambiguous name");
        t.True(typeof(ReadWriter).GetMethods().Where(m => m.Name == "JsonField").All(m => m.GetParameters()[1].ParameterType == typeof(string)), "public JSON fields require names");
        var closed = new StorageRegistry().Register(OracleSchema("api.closed", 1, 1));
        _ = new StorageSerializer(closed); _ = new StorageSerializer(closed);
        Fails(t, () => closed.Register(OracleSchema("api.blocked", 1, 1)), "sealed");
        t.Equal(1, typeof(Storage).GetMethods().Count(m => m.Name == "CreateSerializer"), "one serializer factory");
        foreach (var name in new[] { "RegisterTransfer", "RegisterAttributed", "RegisterRecord", "RegisterAdapter", "RegisterValueAdapter" })
            t.True(!typeof(Storage).GetMethods().Any(m => m.Name == name) && !typeof(StorageRegistry).GetMethods().Any(m => m.Name == name), "registration uses one name: " + name);
        t.True(typeof(ReadWriter).GetMethod("Polymorphic") == null, "polymorphism uses Field encoding");
        t.True(typeof(ExtensionData).GetMethod("DiscardJsonField") == null && typeof(ExtensionData).GetMethods().Count(m => m.Name == "DiscardField") == 2, "discard by ID or name");
        Fails(t, () => StorageApi.Schema<AmbiguousContract>(), "either");
        Fails(t, () => StorageApi.CreateSchema<FactoryRecord>(FactoryRecord.Factory, canWrite: (in FactoryRecord v, int version) => true), "Transfer");
        RecordFactory<ApiFactory> factory = _ => new ApiFactory(7);
        var schema = StorageApi.Schema(factory);
        t.True(ReferenceEquals(schema, StorageApi.Schema(factory)), "cached attribute custom factory");
        var concurrent = new RecordSchema<ApiFactory>[8];
        System.Threading.Tasks.Parallel.For(0, concurrent.Length, i => concurrent[i] = StorageApi.Schema(factory));
        t.True(concurrent.All(value => ReferenceEquals(schema, value)), "cached factory published once");
        Fails(t, () => StorageApi.Schema<ApiFactory>(_ => new ApiFactory(8)), "different factory");
        var independent = StorageApi.CreateSchema<ApiFactory>(_ => new ApiFactory(9));
        t.True(!ReferenceEquals(schema, independent), "CreateSchema remains independent");
        Fails(t, () => StorageApi.CreateSchema<ApiFactory>(), "factory");
        var serializer = new StorageSerializer(new StorageRegistry().Register(factory));
        foreach (bool json in new[] { false, true })
        {
            var bytes = Explicit(new Oracle { Number = 13 }, OracleSchema("api.factory.old", 1, 1), json);
            t.Equal(13, Read<ApiFactory>(serializer, bytes, json).Number, "attribute aliases retained by unified registration");
            t.Equal(17, Read<ApiFactory>(serializer, Write(serializer, new ApiFactory(17), json), json).Number, "unified factory roundtrip");
        }
    }
    public static string ValidationContracts() => TestContext.Run("Automatic contract validation before IO", t =>
    {
        PlainContracts(t);
        UnknownPolicies(t);
        InheritedPolicies(t);
        PublicApi(t);
        t.True(!ContractType("FieldKey").IsVisible && !ContractType("RecordLayout").IsVisible, "manual field tables are internal");
        t.Equal(0, typeof(RecordSchema<Oracle>).GetConstructors().Length, "prepared schemas have no public constructor");
        var constructors = typeof(StorageAdapter<int>).GetConstructors(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        t.True(constructors.Length == 1 && constructors[0].GetParameters().Length == 0, "only parameterless adapter construction");
        t.True(typeof(StorageAdapter<int>).GetMethod("CanWrite") == null, "adapter version selection belongs to Transfer");
        t.True(typeof(Storage).GetProperty("ActiveStreams") == null, "stream counter is internal");
        Fails(t, () => StorageApi.Schema<StaticHook>(), "lifecycle", "Finish");
        Fails(t, () => StorageApi.Schema<ReturnHook>(), "lifecycle", "Finish");
        Fails(t, () => StorageApi.Schema<ArgsHook>(), "lifecycle", "Choose");
        Fails(t, () => StorageApi.Schema<RefHook>(), "lifecycle", "Finish");
        Fails(t, () => StorageApi.Schema<GenericHook>(), "lifecycle", "Finish");
        Fails(t, () => StorageApi.Schema<BothHooks>(), "lifecycle", "Finish");
        Fails(t, () => StorageApi.Schema<DuplicateHooks>(), "Duplicate", "StorageAfterRead");
        Fails(t, () => StorageApi.Schema<DuplicateInheritedHook>(), "Duplicate", "StorageAfterRead");
        Fails(t, () => StorageApi.Schema<DuplicateWriters>(), "Duplicate", "StorageCanWriteVersion");
        // Cached failed discovery must not become a partially valid schema on retry.
        Fails(t, () => StorageApi.Schema<StaticHook>(), "lifecycle", "Finish");
        for (int mode = 0; mode < 5; mode++)
        { int selected = mode; Fails(t, () => StorageApi.CreateSchema<AliasProbe>(_ => new AliasProbe { Mode = selected }), "alias"); }
        Fails(t, () => StorageApi.Schema<BadVersions>(), "versions");
        Fails(t, () => StorageApi.Schema<NullConverter>(), "transfer");
        Fails(t, () => new StorageSerializer(new StorageRegistry().Register<MissingDependency>()), "automatic.missing.child", "FieldID 0");
        Fails(t, () => new StorageRegistry().Register(FactoryRecord.Factory).Register(OracleSchema("automatic.factory.old", 1, 1)), "Duplicate");
        var noWriter = new StorageSerializer(new StorageRegistry().Register<NoLosslessVersion>());
        foreach (bool json in new[] { false, true })
            Fails(t, () => Write(noWriter, new NoLosslessVersion(), json), "lossless");
        var good = new StorageSerializer(new StorageRegistry().Register(FactoryRecord.Factory));
        t.Equal(19, Read<FactoryRecord>(good, Write(good, FactoryRecord.Value(19), false), false).Number, "Bad declarations leave valid registrations usable");
    });

    [StorageRecord("plain.leaf")]
    public struct PlainLeaf { [StorageField(0, "number")] public float Number; }
    public class ApplicationBase { [StorageField(0, "private")] private int secret = 19; public int Secret => secret; }
    [StorageRecord("plain.owner")]
    public sealed class PlainOwner : ApplicationBase
    {
        [StorageField(1, "value")] public PlainLeaf Value;
        [StorageField(2, "array")] public PlainLeaf[] Array;
        [StorageField(3, "map")] public Dictionary<string, PlainLeaf> Map;
        [StorageField(4, "poly")] public object Polymorphic;
        [StorageField(5, "json", Encoding = StorageFieldEncoding.Json)] public PlainLeaf Embedded;
        [StorageField(6, "nullable")] public PlainLeaf? Nullable;
    }
    public struct PlainManual : ITransferable
    {
        public float Number;
        public void Transfer(ReadWriter rw)
        { rw.Record("plain.leaf"); while (rw.Next()) switch (rw.FieldID) { case 0: rw.Field(ref Number, "number"); break; default: rw.EndWrite(); break; } }
    }
    [StorageRecord("plain.leaf")]
    public struct FutureLeaf
    { [StorageField(0, "number")] public float Number; [StorageField(1, "future")] public string Future; }
    [StorageRecord("plain.leaf"), StorageUnknownData(UnknownDataHandling.Ignore)]
    public struct ExtensibleLeaf : IStorageExtensible
    { [StorageField(0, "number")] public float Number; public ExtensionData Extensions { get; set; } }
    static void PlainContracts(TestContext t)
    {
        var assembly = typeof(ReadWriter).Assembly; var ns = typeof(ReadWriter).Namespace;
        t.True(assembly.GetType(ns + ".StorageObject") == null && assembly.GetType(ns + ".AttributedStorageObject") == null, "no serializer base classes");
        t.Equal(0, typeof(ITransferable).GetProperties().Length, "manual Transfer has no extension-state requirement");
        var leaf = new PlainLeaf { Number = 3.5f };
        var serializer = new StorageSerializer(new StorageRegistry().Register<PlainLeaf>().Register<PlainOwner>());
        var manual = StorageApi.Schema<PlainManual>(); var attributed = StorageApi.Schema<PlainLeaf>();
        var future = StorageApi.Schema<FutureLeaf>();
        var preserved = StorageApi.CreateSchema<ExtensibleLeaf>(afterRead: (ref ExtensibleLeaf v, int _) => v = new ExtensibleLeaf { Number = v.Number + 1 });
        foreach (bool json in new[] { false, true })
        {
            var source = new PlainOwner { Value = leaf, Array = new[] { leaf }, Map = new Dictionary<string, PlainLeaf> { ["a"] = leaf },
                Polymorphic = leaf, Embedded = leaf, Nullable = leaf };
            var copy = Read<PlainOwner>(serializer, Write(serializer, source, json), json);
            t.Equal(19, copy.Secret, "application base private field");
            foreach (var item in new[] { copy.Value, copy.Array[0], copy.Map["a"], (PlainLeaf)copy.Polymorphic, copy.Embedded, copy.Nullable.Value })
                t.Equal(3.5f, item.Number, "plain attribute field/collection/polymorphic/JSON value");
            Same(t, Explicit(new PlainManual { Number = leaf.Number }, manual, json), Explicit(leaf, attributed, json), "manual/attribute wire parity without inheritance");
            var next = new FutureLeaf { Number = 7, Future = "retain" };
            var bytes = Explicit(next, future, json);
            var reader = new StorageSerializer(new StorageRegistry().Register(attributed));
            Fails(t, () => Read<PlainLeaf>(reader, bytes, json), "IStorageExtensible", "plain.leaf");
            reader = new StorageSerializer(new StorageRegistry().Register(preserved));
            var retained = Read<ExtensibleLeaf>(reader, bytes, json);
            t.True(retained.Extensions != null && !retained.Extensions.IsFullyUnderstood, "struct retains extensions after replacement migration");
            var result = Read<FutureLeaf>(new StorageSerializer(new StorageRegistry().Register(future)), Write(reader, retained, json), json);
            t.Equal("retain", result.Future, "new-old-new for optional extension interface"); t.Equal(8f, result.Number, "migration retained");
            t.Equal(3.5f, Read<PlainLeaf>(serializer, Write(serializer, leaf, json), json).Number, "known plain record still works after rejection");
        }
        Fails(t, () => Storage.Register<PlainLeaf>(StorageLayouts.Float32, (ReadWriter rw, ref PlainLeaf v) => rw.Scalar(ref v.Number)), "record contract");
    }

    [StorageRecord("plain.leaf"), StorageUnknownData(UnknownDataHandling.Ignore)]
    public class IgnoringLeaf { [StorageField(0, "number")] public float Number; }
    [StorageRecord("plain.leaf")]
    public sealed class UnmarkedLeaf : IgnoringLeaf { }
    [StorageRecord("plain.leaf"), StorageUnknownData(UnknownDataHandling.Error)]
    public sealed class StrictLeaf : IgnoringLeaf { }
    [StorageRecord("plain.leaf")]
    public sealed class NestedFutureLeaf : IgnoringLeaf { [StorageField(1, "future")] public string Future; }
    public class PolicyManual : ITransferable
    {
        public float Number;
        public int Mode;
        public void Transfer(ReadWriter rw)
        {
            if (Mode == 8) rw.UnknownData(UnknownDataHandling.Ignore);
            rw.Record("plain.leaf");
            if (Mode == 0 || Mode == 1 && rw.Version == 0 || Mode == 3 && !rw.IsPreparing || Mode == 4 && rw.IsPreparing)
                rw.UnknownData(UnknownDataHandling.Ignore);
            if (Mode == 6) { rw.UnknownData(UnknownDataHandling.Ignore); rw.UnknownData(UnknownDataHandling.Ignore); }
            if (Mode == 7) rw.UnknownData((UnknownDataHandling)99);
            if (Mode == 10) rw.UnknownData(rw.Version == 0 ? UnknownDataHandling.Ignore : UnknownDataHandling.Error);
            if (Mode == 11) rw.UnknownData(rw.IsPreparing ? UnknownDataHandling.Ignore : UnknownDataHandling.Error);
            while (rw.Next()) switch (rw.FieldID)
            {
                case 0: if (Mode == 2) rw.UnknownData(UnknownDataHandling.Ignore); rw.Field(ref Number, "number"); break;
                default: rw.EndWrite(); break;
            }
        }
    }
    [StorageUnknownData(UnknownDataHandling.Ignore)]
    public sealed class AttributedManualPolicy : PolicyManual { public AttributedManualPolicy() { Mode = 5; } }
    [StorageRecord("policy.owner"), StorageUnknownData(UnknownDataHandling.Ignore)]
    public class PolicyOwner<T>
    {
        [StorageField(0, "child")] public T Child;
        [StorageField(1, "json", Encoding = StorageFieldEncoding.Json)] public T Embedded;
        [StorageField(2, "items")] public T[] Items;
    }
    [StorageRecord("policy.poly")]
    public sealed class PolicyPoly
    {
        [StorageField(0, "child")] public object Child;
        [StorageField(1, "array")] public object[] Array;
        [StorageField(2, "list")] public List<object> List;
        [StorageField(3, "map")] public Dictionary<string, object> Map;
    }
    [StorageRecord("plain.leaf"), StorageVersion(2, 1)]
    public class FutureMetadata { [StorageField(0, "number")] public float Number; }
    [StorageRecord("plain.leaf"), StorageVersion(2)]
    public sealed class RequiredMetadata : FutureMetadata { }
    [StorageRecord("plain.leaf")]
    public sealed class WrongNumber { [StorageField(0, "number")] public string Number = "wrong"; }
    static void UnknownPolicies(TestContext t)
    {
        var oldRegistry = new StorageRegistry().Register<PlainLeaf>();
        var old = new StorageSerializer(oldRegistry);
        var ignore = new StorageSerializer(oldRegistry, unknownData: UnknownDataHandling.Ignore);
        var local = new StorageSerializer(new StorageRegistry().Register<IgnoringLeaf>());
        var manual = new StorageSerializer(new StorageRegistry().Register<PolicyManual>());
        var markedManual = new StorageSerializer(new StorageRegistry().Register<AttributedManualPolicy>());
        var extensible = new StorageSerializer(new StorageRegistry().Register<ExtensibleLeaf>(), unknownData: UnknownDataHandling.Ignore);
        var future = new StorageSerializer(new StorageRegistry().Register<FutureLeaf>());
        Fails(t, () => new StorageSerializer(oldRegistry, unknownData: (UnknownDataHandling)99), "unknownData");
        Fails(t, () => Storage.CreateSerializer(unknownData: (UnknownDataHandling)99), "unknownData");
        Fails(t, () => StorageApi.CreateSchema<PolicyManual>(_ => new PolicyManual { Mode = 1 }), "declarations");
        Fails(t, () => StorageApi.CreateSchema<PolicyManual>(_ => new PolicyManual { Mode = 2 }), "UnknownData");
        var shared = Storage.CreateSerializer(unknownData: UnknownDataHandling.Ignore);
        foreach (bool json in new[] { false, true })
        {
            var bytes = Write(future, new FutureLeaf { Number = 7, Future = "retain" }, json);
            Fails(t, () => Read<PlainLeaf>(old, bytes, json), "IStorageExtensible");
            var value = Read<PlainLeaf>(ignore, bytes, json);
            t.Equal(7f, value.Number, "global Ignore reads known fields");
            t.Equal(1, ignore.LastReadReport.Value.UnknownFields, "ignored fields remain in read report");
            t.True(!ignore.LastReadReport.Value.IsFullyUnderstood, "ignored is not fully understood");
            t.True(Read<FutureLeaf>(future, Write(ignore, value, json), json).Future == null, "ignored data is not replayed");
            Same(t, Write(old, value, json), Write(ignore, value, json), "policy does not alter wire encoding");
            t.Equal(7f, Read<IgnoringLeaf>(local, bytes, json).Number, "attribute overrides global Error");
            t.Equal(7f, Read<PolicyManual>(manual, bytes, json).Number, "Transfer declaration overrides global Error");
            t.Equal(7f, Read<AttributedManualPolicy>(markedManual, bytes, json).Number, "attribute also applies to manual record");
            var inherited = new StorageSerializer(new StorageRegistry().Register<UnmarkedLeaf>());
            Fails(t, () => Read<UnmarkedLeaf>(inherited, bytes, json), "IStorageExtensible");
            var retained = Read<ExtensibleLeaf>(extensible, bytes, json);
            t.Equal("retain", Read<FutureLeaf>(future, Write(extensible, retained, json), json).Future, "extension owner wins over both ignore policies");
            var sharedValue = json ? ReadJson(shared, Encoding.UTF8.GetString(bytes), StorageApi.Schema<PlainLeaf>())
                : StorageContractTestAccess.Read(shared, bytes, StorageApi.Schema<PlainLeaf>());
            t.Equal(7f, sharedValue.Number, "shared serializer policy");
            for (int mode = 3; mode <= 4; mode++)
            {
                int selected = mode;
                var badSchema = StorageApi.CreateSchema<PolicyManual>(_ => new PolicyManual { Mode = selected });
                var bad = new StorageSerializer(new StorageRegistry().Register(badSchema));
                Fails(t, () => Read<PolicyManual>(bad, bytes, json), "prepared");
                Fails(t, () => Write(bad, new PolicyManual { Mode = selected }, json), "prepared");
            }
            var limited = new StorageSerializer(oldRegistry, new StorageLimits(maxUnknownBytes: 1), unknownData: UnknownDataHandling.Ignore);
            Fails(t, () => Read<PlainLeaf>(limited, bytes, json), "limit");
            var truncated = new byte[bytes.Length - 1]; System.Array.Copy(bytes, truncated, truncated.Length);
            Fails(t, () => Read<PlainLeaf>(ignore, truncated, json));
            t.True(ignore.LastReadReport == null, "failed read has no success report");
            var wrong = Explicit(new WrongNumber(), StorageApi.Schema<WrongNumber>(), json);
            Fails(t, () => Read<PlainLeaf>(ignore, wrong, json));
            var metadata = Explicit(new FutureMetadata { Number = 9 }, StorageApi.Schema<FutureMetadata>(), json);
            t.Equal(9f, Read<PlainLeaf>(ignore, metadata, json).Number, "optional future metadata can be dropped");
            t.Equal(1, ignore.LastReadReport.Value.FutureRecords, "future metadata still reported");
            Fails(t, () => Read<PlainLeaf>(ignore, Explicit(new RequiredMetadata(), StorageApi.Schema<RequiredMetadata>(), json), json), "reader version");
            t.Equal(7f, Read<PlainLeaf>(ignore, bytes, json).Number, "policy and session survive rejected data");

            var writer = new StorageSerializer(new StorageRegistry().Register<PolicyOwner<NestedFutureLeaf>>().Register<NestedFutureLeaf>());
            var nested = Write(writer, new PolicyOwner<NestedFutureLeaf> { Child = new NestedFutureLeaf { Number = 3, Future = "child" } }, json);
            var strictChild = new StorageSerializer(new StorageRegistry().Register<PolicyOwner<StrictLeaf>>().Register<StrictLeaf>());
            Fails(t, () => Read<PolicyOwner<StrictLeaf>>(strictChild, nested, json), "IStorageExtensible", ".child");
            nested = Write(writer, new PolicyOwner<NestedFutureLeaf> { Embedded = new NestedFutureLeaf { Future = "json" } }, json);
            Fails(t, () => Read<PolicyOwner<StrictLeaf>>(strictChild, nested, json), "IStorageExtensible", ".json");
            nested = Write(writer, new PolicyOwner<NestedFutureLeaf> { Items = new[] { new NestedFutureLeaf { Future = "item" } } }, json);
            Fails(t, () => Read<PolicyOwner<StrictLeaf>>(strictChild, nested, json), "IStorageExtensible", ".items");
            var markedChild = new StorageSerializer(new StorageRegistry().Register<PolicyOwner<IgnoringLeaf>>().Register<IgnoringLeaf>());
            t.Equal(1, Read<PolicyOwner<IgnoringLeaf>>(markedChild, nested, json).Items.Length, "nested record can opt in independently");

            var polyWriter = new StorageSerializer(new StorageRegistry().Register<PolicyPoly>().Register<FutureLeaf>());
            var poly = new PolicyPoly { Child = new FutureLeaf(), Array = new object[] { new FutureLeaf() }, List = new List<object> { new FutureLeaf() }, Map = new Dictionary<string, object> { ["a"] = new FutureLeaf() } };
            var polyBytes = Write(polyWriter, poly, json);
            var polyRegistry = new StorageRegistry().Register<PolicyPoly>();
            Fails(t, () => Read<PolicyPoly>(new StorageSerializer(polyRegistry), polyBytes, json));
            var polyReader = new StorageSerializer(polyRegistry, unknownData: UnknownDataHandling.Ignore);
            var skipped = Read<PolicyPoly>(polyReader, polyBytes, json);
            t.True(skipped.Child == null && skipped.Array[0] == null && skipped.List[0] == null && skipped.Map["a"] == null, "unknown subtypes become null, collection positions stay intact");
            t.Equal(4, polyReader.LastReadReport.Value.OpaqueTypes, "ignored subtypes counted");
            var requiredWriter = new StorageSerializer(new StorageRegistry().Register<PolicyPoly>().Register<RequiredMetadata>());
            var knownOld = new StorageSerializer(new StorageRegistry().Register<PolicyPoly>().Register<PlainLeaf>(), unknownData: UnknownDataHandling.Ignore);
            Fails(t, () => Read<PolicyPoly>(knownOld, Write(requiredWriter, new PolicyPoly { Child = new RequiredMetadata() }, json), json), "reader version");
        }
    }

    [StorageUnknownData(UnknownDataHandling.Error)]
    public sealed class ConflictingManualPolicy : PolicyManual { }
    [StorageUnknownData(UnknownDataHandling.Ignore)]
    public sealed class MatchingManualPolicy : PolicyManual { }
    [StorageRecord("plain.leaf"), StorageUnknownData((UnknownDataHandling)99)]
    public sealed class InvalidPolicyLeaf : IgnoringLeaf { }
    [StorageRecord("policy.owner"), StorageUnknownData(UnknownDataHandling.Inherit)]
    public class InheritedOwner<T> : PolicyOwner<T> { }
    [StorageRecord("policy.owner"), StorageUnknownData(UnknownDataHandling.Error)]
    public class StrictOwner<T> : PolicyOwner<T> { }
    [StorageRecord("policy.tree"), StorageUnknownData(UnknownDataHandling.Ignore)]
    public class PolicyTree<T> : PolicyOwner<T> { }
    [StorageRecord("policy.tree"), StorageUnknownData(UnknownDataHandling.Error)]
    public sealed class StrictTree<T> : PolicyOwner<T> { }
    [StorageRecord("policy.sibling-second")]
    public sealed class SiblingOwner<T> : PolicyOwner<T> { }
    [StorageRecord("policy.owner")]
    public class ExtensibleOwner<T> : PolicyOwner<T>, IStorageExtensible
    { public ExtensionData Extensions { get; set; } }
    [StorageRecord("policy.owner"), StorageUnknownData(UnknownDataHandling.Error)]
    public sealed class StrictExtensibleOwner<T> : ExtensibleOwner<T> { }
    [StorageRecord("policy.owner")]
    public sealed class FutureOwner<T> : PolicyOwner<T>
    { [StorageField(3, "future")] public string Future; }
    [StorageRecord("policy.siblings")]
    public sealed class PolicySiblings<TA, TB>
    { [StorageField(0, "first")] public TA First; [StorageField(1, "second")] public TB Second; }
    public sealed class ManualOwner<T> : ITransferable
    {
        public UnknownDataHandling Handling;
        public T Child, Embedded;
        public T[] Items;
        public void Transfer(ReadWriter rw)
        {
            rw.Record("policy.owner"); rw.UnknownData(Handling);
            while (rw.Next()) switch (rw.FieldID)
            {
                case 0: rw.Field(ref Child, "child"); break;
                case 1: rw.JsonField(ref Embedded, "json"); break;
                case 2: rw.Field(ref Items, "items"); break;
                default: rw.EndWrite(); break;
            }
        }
    }
    static void InheritedPolicies(TestContext t)
    {
        var registry = new StorageRegistry().Register<UnmarkedLeaf>();
        Fails(t, () => new StorageSerializer(registry, unknownData: UnknownDataHandling.Inherit), "unknownData");
        Fails(t, () => Storage.CreateSerializer(unknownData: UnknownDataHandling.Inherit), "unknownData");
        Fails(t, () => StorageApi.Schema<InvalidPolicyLeaf>(), "handling");
        Fails(t, () => StorageApi.Schema<ConflictingManualPolicy>(), "Conflicting");
        t.True(StorageApi.Schema<MatchingManualPolicy>() != null, "equal attribute/Transfer policies accepted");
        t.True(typeof(ReadWriter).GetMethod("IgnoreUnknownData") == null, "specialized declaration replaced");
        foreach (int mode in new[] { 6, 7, 8, 10 })
            Fails(t, () => StorageApi.CreateSchema<PolicyManual>(_ => new PolicyManual { Mode = mode }));
        var writer = new StorageSerializer(new StorageRegistry().Register<PolicyOwner<NestedFutureLeaf>>().Register<NestedFutureLeaf>());
        var treeWriter = new StorageSerializer(new StorageRegistry().Register<PolicyTree<PolicyOwner<NestedFutureLeaf>>>().Register<PolicyOwner<NestedFutureLeaf>>().Register<NestedFutureLeaf>());
        var leaf = new NestedFutureLeaf { Number = 13, Future = "future-child" };
        var owner = new PolicyOwner<NestedFutureLeaf> { Child = leaf, Embedded = leaf, Items = new[] { leaf } };
        foreach (bool json in new[] { false, true })
        {
            var bytes = Write(writer, owner, json);
            var plain = new StorageSerializer(new StorageRegistry().Register<PolicyOwner<UnmarkedLeaf>>().Register<UnmarkedLeaf>());
            var copy = Read<PolicyOwner<UnmarkedLeaf>>(plain, bytes, json);
            t.True(copy.Child.Number == 13 && copy.Embedded.Number == 13 && copy.Items[0].Number == 13, "parent Ignore flows through record, JSON and items");
            t.Equal(3, plain.LastReadReport.Value.UnknownFields, "inherited ignored fields reported");
            foreach (var global in new[] { UnknownDataHandling.Error, UnknownDataHandling.Ignore })
            foreach (var local in new[] { UnknownDataHandling.Inherit, UnknownDataHandling.Error, UnknownDataHandling.Ignore })
            {
                var schema = StorageApi.CreateSchema<ManualOwner<UnmarkedLeaf>>(_ => new ManualOwner<UnmarkedLeaf> { Handling = local });
                var reader = new StorageSerializer(new StorageRegistry().Register(schema).Register<UnmarkedLeaf>(), unknownData: global);
                bool ignore = local == UnknownDataHandling.Ignore || local == UnknownDataHandling.Inherit && global == UnknownDataHandling.Ignore;
                if (!ignore) Fails(t, () => Read<ManualOwner<UnmarkedLeaf>>(reader, bytes, json), "IStorageExtensible", ".child");
                else
                {
                    var manual = Read<ManualOwner<UnmarkedLeaf>>(reader, bytes, json);
                    t.True(manual.Child.Number == 13 && manual.Embedded.Number == 13 && manual.Items[0].Number == 13, "manual inherited policy matrix");
                    t.True(Read<PolicyOwner<NestedFutureLeaf>>(writer, Write(reader, manual, json), json).Child.Future == null, "inherited discard not replayed");
                }
            }
            var inheritedRegistry = new StorageRegistry().Register<InheritedOwner<UnmarkedLeaf>>().Register<UnmarkedLeaf>();
            Fails(t, () => Read<InheritedOwner<UnmarkedLeaf>>(new StorageSerializer(inheritedRegistry), bytes, json), "IStorageExtensible");
            t.Equal(13f, Read<InheritedOwner<UnmarkedLeaf>>(new StorageSerializer(inheritedRegistry, unknownData: UnknownDataHandling.Ignore), bytes, json).Child.Number, "explicit Inherit uses serializer root policy");

            var tree = Write(treeWriter, new PolicyTree<PolicyOwner<NestedFutureLeaf>> { Child = owner, Items = new[] { owner } }, json);
            var inheritedTree = new StorageSerializer(new StorageRegistry().Register<PolicyTree<InheritedOwner<UnmarkedLeaf>>>().Register<InheritedOwner<UnmarkedLeaf>>().Register<UnmarkedLeaf>());
            t.Equal(13f, Read<PolicyTree<InheritedOwner<UnmarkedLeaf>>>(inheritedTree, tree, json).Items[0].Items[0].Number, "inheritance across several levels and nested arrays");
            var strictTree = new StorageSerializer(new StorageRegistry().Register<PolicyTree<StrictOwner<UnmarkedLeaf>>>().Register<StrictOwner<UnmarkedLeaf>>().Register<UnmarkedLeaf>(), unknownData: UnknownDataHandling.Ignore);
            Fails(t, () => Read<PolicyTree<StrictOwner<UnmarkedLeaf>>>(strictTree, tree, json), "IStorageExtensible", ".child");
            var restoreIgnore = new StorageSerializer(new StorageRegistry().Register<StrictTree<PolicyOwner<UnmarkedLeaf>>>().Register<PolicyOwner<UnmarkedLeaf>>().Register<UnmarkedLeaf>());
            t.Equal(13f, Read<StrictTree<PolicyOwner<UnmarkedLeaf>>>(restoreIgnore, tree, json).Child.Child.Number, "nested Ignore overrides parent Error");
            var manualChildSchema = StorageApi.CreateSchema<ManualOwner<UnmarkedLeaf>>(_ => new ManualOwner<UnmarkedLeaf> { Handling = UnknownDataHandling.Error });
            var manualChild = new StorageSerializer(new StorageRegistry().Register<PolicyTree<ManualOwner<UnmarkedLeaf>>>().Register(manualChildSchema).Register<UnmarkedLeaf>());
            Fails(t, () => Read<PolicyTree<ManualOwner<UnmarkedLeaf>>>(manualChild, tree, json), "IStorageExtensible");
            var siblingsWriter = new StorageSerializer(new StorageRegistry().Register<PolicySiblings<PolicyOwner<NestedFutureLeaf>, SiblingOwner<NestedFutureLeaf>>>().Register<PolicyOwner<NestedFutureLeaf>>().Register<SiblingOwner<NestedFutureLeaf>>().Register<NestedFutureLeaf>());
            var siblings = Write(siblingsWriter, new PolicySiblings<PolicyOwner<NestedFutureLeaf>, SiblingOwner<NestedFutureLeaf>> { First = owner, Second = new SiblingOwner<NestedFutureLeaf> { Child = leaf } }, json);
            var siblingsReader = new StorageSerializer(new StorageRegistry().Register<PolicySiblings<PolicyOwner<UnmarkedLeaf>, SiblingOwner<UnmarkedLeaf>>>().Register<PolicyOwner<UnmarkedLeaf>>().Register<SiblingOwner<UnmarkedLeaf>>().Register<UnmarkedLeaf>());
            Fails(t, () => Read<PolicySiblings<PolicyOwner<UnmarkedLeaf>, SiblingOwner<UnmarkedLeaf>>>(siblingsReader, siblings, json), "IStorageExtensible", ".second");
            var polyWriter = new StorageSerializer(new StorageRegistry().Register<PolicyPoly>().Register<PolicyOwner<NestedFutureLeaf>>().Register<NestedFutureLeaf>());
            var polyReader = new StorageSerializer(new StorageRegistry().Register<PolicyPoly>().Register<PolicyOwner<UnmarkedLeaf>>().Register<UnmarkedLeaf>());
            var poly = Read<PolicyPoly>(polyReader, Write(polyWriter, new PolicyPoly { Child = owner }, json), json);
            t.Equal(13f, ((PolicyOwner<UnmarkedLeaf>)poly.Child).Child.Number, "known polymorphic subtype supplies inherited policy");

            var futureWriter = new StorageSerializer(new StorageRegistry().Register<FutureOwner<NestedFutureLeaf>>().Register<NestedFutureLeaf>());
            var futureBytes = Write(futureWriter, new FutureOwner<NestedFutureLeaf> { Child = leaf, Future = "future-owner" }, json);
            var extended = new StorageSerializer(new StorageRegistry().Register<ExtensibleOwner<UnmarkedLeaf>>().Register<UnmarkedLeaf>(), unknownData: UnknownDataHandling.Ignore);
            var preserved = Read<ExtensibleOwner<UnmarkedLeaf>>(extended, futureBytes, json);
            t.True(preserved.Extensions != null && preserved.Child.Number == 13, "extension owner does not interrupt inherited Ignore");
            var back = Read<FutureOwner<NestedFutureLeaf>>(futureWriter, Write(extended, preserved, json), json);
            t.True(back.Future == "future-owner" && back.Child.Future == null, "owner preserved, child discarded independently");
            var strictExtended = new StorageSerializer(new StorageRegistry().Register<StrictExtensibleOwner<UnmarkedLeaf>>().Register<UnmarkedLeaf>(), unknownData: UnknownDataHandling.Ignore);
            Fails(t, () => Read<StrictExtensibleOwner<UnmarkedLeaf>>(strictExtended, futureBytes, json), "IStorageExtensible");
            var drift = StorageApi.CreateSchema<PolicyManual>(_ => new PolicyManual { Mode = 11 });
            Fails(t, () => Write(new StorageSerializer(new StorageRegistry().Register(drift)), new PolicyManual { Mode = 11 }, json), "prepared");
            Fails(t, () => Read<UnmarkedLeaf>(new StorageSerializer(registry), Explicit(new FutureLeaf { Future = "still strict" }, StorageApi.Schema<FutureLeaf>(), json), json), "IStorageExtensible");
        }
    }
}
