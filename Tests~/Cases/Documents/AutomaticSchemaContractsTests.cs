using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using DCFApixels.WhimTex.Storage;
using WhimTex.Tests;
using static WhimTex.Tests.StorageContractTestAccess;

public static class AutomaticSchemaContractsTests
{
    static byte[] Write<T>(StorageSerializer serializer, T value, bool json) where T : ITransferable
    {
        if (json)
        {
            using var writer = new StringWriter(); serializer.WriteJson(writer, ref value);
            return Encoding.UTF8.GetBytes(writer.ToString());
        }
        using var output = new MemoryStream(); serializer.WriteBinary(output, ref value); return output.ToArray();
    }
    static T Read<T>(StorageSerializer serializer, byte[] bytes, bool json) where T : ITransferable
    {
        if (json) { using var reader = new StringReader(Encoding.UTF8.GetString(bytes)); return serializer.ReadJson<T>(reader); }
        using var input = new MemoryStream(bytes); return serializer.ReadBinary<T>(input);
    }
    static byte[] Explicit<T>(T value, RecordSchema<T> schema, bool json) where T : ITransferable
    {
        var serializer = new StorageSerializer(new StorageRegistry().Register(schema).Seal());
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
    public sealed class Oracle : StorageObject
    {
        public int Number = 17, Quality = 4;
        public override void Transfer(ReadWriter rw)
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

    public sealed class FactoryRecord : StorageObject
    {
        public int Number, Quality = 4, ReadVersion;
        FactoryRecord(int number) { Number = number; }
        public static int Creations;
        public static readonly RecordFactory<FactoryRecord> Factory = version => { Creations++; return new FactoryRecord(17); };
        public static FactoryRecord Value(int number, int quality = 4) => new FactoryRecord(number) { Quality = quality };
        public override void Transfer(ReadWriter rw)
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

    public sealed class Converters : StorageObject
    {
        public int[] Array = { 2, 4 };
        public List<int> List = new List<int> { 6, 8 };
        public float Quantized = 1.25f;
        public FactoryRecord Embedded = FactoryRecord.Value(23);
        public StorageObject Polymorphic = FactoryRecord.Value(29, 7);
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
        public override void Transfer(ReadWriter rw)
        {
            rw.Record("automatic.converters");
            while (rw.Next()) switch (rw.FieldID)
            {
                case 0: rw.Items(ref Array, "array", Element); break;
                case 1: rw.Items(ref List, "list", Element); break;
                case 2: rw.Field(ref Quantized, "quantized", ConvertQuarter); break;
                case 3: rw.JsonField(ref Embedded, "embedded"); break;
                case 4: rw.Polymorphic(ref Polymorphic, "polymorphic"); break;
                default: rw.EndWrite(); break;
            }
        }
    }
    public static string TransferContracts() => TestContext.Run("Automatic Transfer contracts, factories, aliases and named converters", t =>
    {
        var schema = TransferStorage.Schema(FactoryRecord.Factory);
        int prepared = FactoryRecord.Creations;
        t.True(prepared > 0, "Preparation uses custom factory instead of a default constructor");
        t.True(ReferenceEquals(schema, TransferStorage.Schema(FactoryRecord.Factory)), "Custom-factory contract is cached");
        var registry = new StorageRegistry().RegisterTransfer(FactoryRecord.Factory);
        t.Equal(prepared, FactoryRecord.Creations, "Registration reuses preparation");
        Fails(t, () => TransferStorage.Schema<FactoryRecord>(_ => FactoryRecord.Value(99)), "different factory");
        Converters.Calls = 0; registry.RegisterTransfer<Converters>();
        t.Equal(0, Converters.Calls, "Custom converters never execute while collecting fields");
        var serializer = new StorageSerializer(registry.Seal());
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
        var missing = new StorageSerializer(new StorageRegistry().Seal());
        Fails(t, () => Write(missing, FactoryRecord.Value(1), false), "registered");
    });

    public abstract class Inherited : AttributedStorageObject
    {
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
    public struct StructOwner : ITransferable
    {
        public ExtensionData Storage { get; set; }
        [StorageField(0, "number")] public int Number;
        [StorageField(1, "quality", SinceVersion = 2)] public int Quality;
        public int Derived, ReadVersion;
        [StorageCanWriteVersion] bool Choose(int version) => version == 2 || Quality == 0;
        [StorageAfterRead] void Finish(int version) { ReadVersion = version; Derived = Number * 3; }
        public void Transfer(ReadWriter rw) => AttributedStorage.Transfer(rw, ref this);
    }
    [StorageRecord("automatic.preserved")]
    [StorageVersion(1, 1)]
    public sealed class LifecycleOlder : AttributedStorageObject
    {
        [StorageField(0, "number")] public int Number;
        public int HookCalls;
        [StorageAfterRead] void Finish(int version) { HookCalls++; Number++; Storage = null; }
    }
    public sealed class PreservedFuture : StorageObject
    {
        public int Number;
        public byte[] Extra = { 0, 7, 255 };
        public override void Transfer(ReadWriter rw)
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
    public sealed class TransferOlder : StorageObject
    {
        public int Number;
        public override void Transfer(ReadWriter rw)
        {
            rw.Record("automatic.preserved"); rw.DefineVersion(1, 1);
            while (rw.Next()) switch (rw.FieldID)
            { case 0: rw.Field(ref Number, "number"); break; default: rw.EndWrite(); break; }
        }
    }
    [StorageRecord("automatic.after-read-check")]
    public sealed class ReadCheck : AttributedStorageObject
    {
        [StorageField(0, "number")] public int Number;
        [StorageAfterRead] void Validate(int version) { if (Number < 0) throw new InvalidDataException("negative owner value"); }
    }
    public static string LifecycleContracts() => TestContext.Run("Private/inherited/struct lifecycle hooks and preserved unknown fields", t =>
    {
        var serializer = new StorageSerializer(new StorageRegistry().RegisterAttributed<InheritedOwner>().RegisterAttributed<StructOwner>().RegisterAttributed<ReadCheck>().Seal());
        var older = new StorageSerializer(new StorageRegistry().RegisterAttributed<LifecycleOlder>().Seal());
        var transferOlder = new StorageSerializer(new StorageRegistry().RegisterTransfer<TransferOlder>().Seal());
        var future = new StorageSerializer(new StorageRegistry().RegisterTransfer<PreservedFuture>().Seal());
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
            t.True(old.Storage != null && !old.Storage.IsFullyUnderstood, "AfterRead cannot accidentally discard unknown data");
            old.Number = 19;
            var restored = Read<PreservedFuture>(future, Write(older, old, json), json);
            t.Equal(19, restored.Number, "Known edit survives new-old-new"); Same(t, new byte[] { 0, 7, 255 }, restored.Extra, "Unknown bytes survive lifecycle hook");
            var transferCopy = Read<TransferOlder>(transferOlder, bytesFuture, json);
            t.True(transferCopy.Storage != null && !transferCopy.Storage.IsFullyUnderstood, "Two-number DefineVersion retains forward-reader policy");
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
    public sealed class AdapterOwner : StorageObject
    {
        public ForeignValue Value;
        public List<ForeignValue> Values;
        public ForeignBase Polymorphic;
        public override void Transfer(ReadWriter rw)
        {
            rw.Record("automatic.adapter-owner");
            while (rw.Next()) switch (rw.FieldID)
            {
                case 0: rw.Field(ref Value, "value"); break;
                case 1: rw.Field(ref Values, "values"); break;
                case 2: rw.Polymorphic(ref Polymorphic, "polymorphic"); break;
                default: rw.EndWrite(); break;
            }
        }
    }
    public static string AdapterContracts() => TestContext.Run("Automatic adapter preparation, immutable values, versions and null fields", t =>
    {
        var adapter = new ForeignAdapter(); t.Equal(0, adapter.Preparations, "Base constructor does not call virtual Transfer");
        var registry = new StorageRegistry().RegisterAdapter(adapter).RegisterTransfer<AdapterOwner>();
        t.True(adapter.Preparations > 0, "Registration collects adapter contract after construction");
        t.Equal(0, adapter.Completions, "Preparation never calls AfterRead");
        int prepared = adapter.Preparations;
        t.True(ReferenceEquals(adapter.Schema, adapter.Schema), "Adapter contract is cached");
        t.Equal(prepared, adapter.Preparations, "Repeated Schema access is hot");
        var serializer = new StorageSerializer(registry.Seal());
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
    public sealed class StaticHook : AttributedStorageObject { [StorageAfterRead] static void Finish(int version) { } }
    [StorageRecord("automatic.invalid.return")]
    public sealed class ReturnHook : AttributedStorageObject { [StorageAfterRead] bool Finish(int version) => true; }
    [StorageRecord("automatic.invalid.args")]
    public sealed class ArgsHook : AttributedStorageObject { [StorageCanWriteVersion] bool Choose(string version) => true; }
    [StorageRecord("automatic.invalid.ref")]
    public sealed class RefHook : AttributedStorageObject { [StorageAfterRead] void Finish(ref int version) { } }
    [StorageRecord("automatic.invalid.generic")]
    public sealed class GenericHook : AttributedStorageObject { [StorageAfterRead] void Finish<T>(int version) { } }
    [StorageRecord("automatic.invalid.both")]
    public sealed class BothHooks : AttributedStorageObject { [StorageAfterRead, StorageCanWriteVersion] bool Finish(int version) => true; }
    [StorageRecord("automatic.invalid.duplicate")]
    public sealed class DuplicateHooks : AttributedStorageObject
    { [StorageAfterRead] void First(int version) { } [StorageAfterRead] void Second(int version) { } }
    public abstract class HookBase : AttributedStorageObject { [StorageAfterRead] void Finish(int version) { } }
    [StorageRecord("automatic.invalid.inherited")]
    public sealed class DuplicateInheritedHook : HookBase { [StorageAfterRead] void FinishAgain(int version) { } }
    [StorageRecord("automatic.invalid.writers")]
    public sealed class DuplicateWriters : AttributedStorageObject
    { [StorageCanWriteVersion] bool First(int version) => true; [StorageCanWriteVersion] bool Second(int version) => true; }
    [StorageRecord("automatic.no-lossless-version")]
    [StorageVersion(1), StorageVersion(2)]
    public sealed class NoLosslessVersion : AttributedStorageObject
    { [StorageCanWriteVersion] bool Choose(int version) => false; }

    public sealed class AliasProbe : StorageObject
    {
        public int Mode;
        int value;
        public override void Transfer(ReadWriter rw)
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
    public sealed class BadVersions : StorageObject
    {
        public override void Transfer(ReadWriter rw)
        { rw.Record("automatic.bad-versions"); rw.DefineVersion(1, 2); while (rw.Next()) rw.EndWrite(); }
    }
    public sealed class NullConverter : StorageObject
    {
        int[] values;
        public override void Transfer(ReadWriter rw)
        {
            rw.Record("automatic.null-converter");
            while (rw.Next()) switch (rw.FieldID)
            { case 0: rw.Items(ref values, "values", (TransferItem<int>)null); break; default: rw.EndWrite(); break; }
        }
    }
    public sealed class MissingDependency : StorageObject
    {
        public AdapterOwner Child;
        public override void Transfer(ReadWriter rw)
        { rw.Record("automatic.missing"); while (rw.Next()) switch (rw.FieldID) { case 0: rw.Field(ref Child, "child"); break; default: rw.EndWrite(); break; } }
    }
    public static string ValidationContracts() => TestContext.Run("Automatic contract validation before IO", t =>
    {
        t.True(!ContractType("FieldKey").IsVisible && !ContractType("RecordLayout").IsVisible, "manual field tables are internal");
        t.Equal(0, typeof(RecordSchema<Oracle>).GetConstructors().Length, "prepared schemas have no public constructor");
        var constructors = typeof(StorageAdapter<int>).GetConstructors(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        t.True(constructors.Length == 1 && constructors[0].GetParameters().Length == 0, "only parameterless adapter construction");
        t.True(typeof(StorageAdapter<int>).GetMethod("CanWrite") == null, "adapter version selection belongs to Transfer");
        t.True(typeof(Storage).GetProperty("ActiveStreams") == null, "stream counter is internal");
        Fails(t, () => AttributedStorage.Schema<StaticHook>(), "lifecycle", "Finish");
        Fails(t, () => AttributedStorage.Schema<ReturnHook>(), "lifecycle", "Finish");
        Fails(t, () => AttributedStorage.Schema<ArgsHook>(), "lifecycle", "Choose");
        Fails(t, () => AttributedStorage.Schema<RefHook>(), "lifecycle", "Finish");
        Fails(t, () => AttributedStorage.Schema<GenericHook>(), "lifecycle", "Finish");
        Fails(t, () => AttributedStorage.Schema<BothHooks>(), "lifecycle", "Finish");
        Fails(t, () => AttributedStorage.Schema<DuplicateHooks>(), "Duplicate", "StorageAfterRead");
        Fails(t, () => AttributedStorage.Schema<DuplicateInheritedHook>(), "Duplicate", "StorageAfterRead");
        Fails(t, () => AttributedStorage.Schema<DuplicateWriters>(), "Duplicate", "StorageCanWriteVersion");
        // Cached failed discovery must not become a partially valid schema on retry.
        Fails(t, () => AttributedStorage.Schema<StaticHook>(), "lifecycle", "Finish");
        for (int mode = 0; mode < 5; mode++)
        { int selected = mode; Fails(t, () => TransferStorage.CreateSchema<AliasProbe>(_ => new AliasProbe { Mode = selected }), "alias"); }
        Fails(t, () => TransferStorage.Schema<BadVersions>(), "versions");
        Fails(t, () => TransferStorage.Schema<NullConverter>(), "transfer");
        Fails(t, () => new StorageRegistry().RegisterTransfer<MissingDependency>().Seal(), "automatic.missing.child", "FieldID 0");
        Fails(t, () => new StorageRegistry().RegisterTransfer(FactoryRecord.Factory).Register(OracleSchema("automatic.factory.old", 1, 1)), "Duplicate");
        var noWriter = new StorageSerializer(new StorageRegistry().RegisterAttributed<NoLosslessVersion>().Seal());
        foreach (bool json in new[] { false, true })
            Fails(t, () => Write(noWriter, new NoLosslessVersion(), json), "lossless");
        var good = new StorageSerializer(new StorageRegistry().RegisterTransfer(FactoryRecord.Factory).Seal());
        t.Equal(19, Read<FactoryRecord>(good, Write(good, FactoryRecord.Value(19), false), false).Number, "Bad declarations leave valid registrations usable");
    });
}
