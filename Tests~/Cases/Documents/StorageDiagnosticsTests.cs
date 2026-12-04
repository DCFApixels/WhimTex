using StorageApi = DCFApixels.WhimTex.Storage.Storage;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DCFApixels.WhimTex.Storage;
using WhimTex.Tests;
using static WhimTex.Tests.StorageContractTestAccess;

public static class StorageDiagnosticsTests
{
    [StorageRecord("path.leaf")]
    public sealed class Leaf : IStorageExtensible {
        public ExtensionData Extensions { get; set; } [StorageField(0, "number")] public int Number = 42; }
    [StorageRecord("path.direct")]
    public sealed class Direct : IStorageExtensible {
        public ExtensionData Extensions { get; set; } [StorageField(2, "child")] public Leaf Child; }
    [StorageRecord("path.list")]
    public sealed class Lists : IStorageExtensible {
        public ExtensionData Extensions { get; set; } [StorageField(3, "children")] public List<Leaf[]> Children; }
    [StorageRecord("path.json")]
    public sealed class Json : IStorageExtensible {
        public ExtensionData Extensions { get; set; } [StorageField(4, "inline", Encoding = StorageFieldEncoding.Json)] public Leaf Inline; }
    [StorageRecord("path.versions")][StorageVersion(1, 1)][StorageVersion(2, 2)]
    public sealed class Versions : IStorageExtensible {
        public ExtensionData Extensions { get; set; } [StorageField(0, "old", UntilVersion = 1)] public Leaf Old; }
    public abstract class Abstract : IStorageExtensible {
        public ExtensionData Extensions { get; set; } }
    [StorageRecord("path.poly")]
    public sealed class Poly : IStorageExtensible
    {
        public ExtensionData Extensions { get; set; }
        [StorageField(0, "abstract")] public Abstract Abstract;
        [StorageField(1, "concrete", Encoding = StorageFieldEncoding.Polymorphic)] public Leaf Concrete;
    }
    [StorageRecord("path.cycle-a")]
    public sealed class CycleA : IStorageExtensible {
        public ExtensionData Extensions { get; set; } [StorageField(0, "next")] public CycleB Next; }
    [StorageRecord("path.cycle-b")]
    public sealed class CycleB : IStorageExtensible {
        public ExtensionData Extensions { get; set; } [StorageField(0, "next")] public CycleA Next; }

    static Exception Failure(TestContext t, Action body, params string[] parts)
    {
        Exception failure = null;
        try { body(); } catch (Exception error) { failure = error; }
        t.True(failure != null, "expected failure");
        foreach (var part in parts) t.True(failure.Message.Contains(part), "error contains " + part + ": " + failure);
        return failure;
    }
    static void Missing<T>(TestContext t, string key, int id)
    {
        var schema = StorageApi.Schema<T>();
        var registry = new StorageRegistry().Register(schema);
        Failure(t, () => new StorageSerializer(registry), "Unregistered concrete record", schema.TypeId + "." + key, "FieldID " + id);
        // Failed construction must neither freeze nor poison the reusable cached schema.
        registry.Register<Leaf>();
        _ = new StorageSerializer(registry); _ = new StorageSerializer(registry);
        t.True(ReferenceEquals(schema, registry.Get<T>()), "retry and reuse preserve the cached schema");
    }
    public static string Contracts() => TestContext.Run("Early generated-contract dependencies", t =>
    {
        Missing<Direct>(t, "child", 2); Missing<Lists>(t, "children", 3);
        Missing<Json>(t, "inline", 4); Missing<Versions>(t, "old", 0);
        var cycle = new StorageRegistry().Register<CycleA>().Register<CycleB>();
        _ = new StorageSerializer(cycle);
        t.True(cycle.Get<CycleA>() != null, "recursive contracts do not recurse during sealing");
        var poly = new StorageRegistry().Register<Poly>();
        _ = new StorageSerializer(poly);
        t.True(poly.Get<Poly>() != null, "no known polymorphic subtype is legal");
        int factories = 0;
        var explicitSchema = StorageApi.CreateSchema<Direct>(_ => { factories++; return new Direct(); });
        _ = new StorageSerializer(new StorageRegistry().Register(explicitSchema).Register<Leaf>());
        t.Equal(0, factories, "validation does not execute factories");
        var oldRegistry = new StorageRegistry().Register<Direct>();
        Failure(t, () => new StorageSerializer(oldRegistry), "path.direct.child");
        t.True(poly.Get<Poly>() != null, "failure in another registry does not affect sealed registry");
    });

    [StorageRecord("path.root")]
    public sealed class Root : IStorageExtensible
    {
        public ExtensionData Extensions { get; set; }
        [StorageField(0, "layers")] public List<Branch> Layers;
        [StorageField(1, "inline", Encoding = StorageFieldEncoding.Json)] public Branch Inline;
        [StorageField(2, "polymorphic")] public object Polymorphic;
        [StorageField(3, "numbers")] public List<int> Numbers;
    }
    [StorageRecord("path.branch")]
    public sealed class Branch : IStorageExtensible
    {
        public ExtensionData Extensions { get; set; }
        [StorageField(0, "children")] public Manual[][] Children;
    }
    public sealed class Manual : ITransferable, IStorageExtensible
    {
        public ExtensionData Extensions { get; set; }
        public int Number = 42;
        public static int Mode;
        public static readonly InvalidOperationException CallerError = new InvalidOperationException("caller failure");
        public void Transfer(ReadWriter rw)
        {
            while (rw.Next()) switch (rw.FieldID)
            {
                case 0:
                    if (Mode == 1 && !rw.IsReading) { float wrong = Number; rw.Field(ref wrong, "number"); }
                    else if (Mode == 2) throw CallerError;
                    else if (Mode == 3 && rw.IsReading) { byte small = 0; rw.Field(ref small, "number"); }
                    else if (Mode == 3) { uint big = 300; rw.Field(ref big, "number"); }
                    else rw.Field(ref Number, "number");
                    break;
                default: rw.EndWrite(); break;
            }
        }
    }
    static RecordSchema<Manual> ManualSchema(RecordFactory<Manual> factory = null) =>
        StorageContractTestAccess.Schema<Manual>("path.manual", factory ?? (_ => new Manual()),
            new[] { Layout(1, 1, Key(0, "number")) });
    static StorageRegistry Registry(RecordFactory<Manual> factory = null) => new StorageRegistry()
        .Register<Root>().Register<Branch>().Register(ManualSchema(factory));
    static Branch NewBranch() => new Branch { Children = new[] { Array.Empty<Manual>(), new[] { new Manual() } } };
    static Root NewRoot() => new Root { Layers = new List<Branch> { null, NewBranch() } };
    static byte[] Binary(StorageSerializer session, Root root, RecordSchema<Root> schema)
    { using var output = new MemoryStream(); session.WriteBinary(output, ref root, schema); return output.ToArray(); }
    static string JsonText(StorageSerializer session, Root root, RecordSchema<Root> schema)
    { using var output = new StringWriter(); session.WriteJson(output, ref root, schema); return output.ToString(); }
    static void Location(TestContext t, Exception error, params string[] segments)
    {
        string path = error.Data["StoragePath"] as string;
        t.True(path != null, "all exception types expose StoragePath");
        int offset = 0;
        foreach (string segment in segments)
        {
            int found = path.IndexOf(segment, offset, StringComparison.Ordinal);
            t.True(found >= offset, "ordered path segment " + segment + " in " + path);
            offset = found + segment.Length;
        }
        if (error is StorageException)
            t.True(error.Message.EndsWith("Storage path: " + path), "storage error displays same full path");
    }
    public static string Paths() => TestContext.Run("Record, collection, JSON and caller failure paths", t =>
    {
        var registry = Registry(); var schema = registry.Get<Root>(); var session = new StorageSerializer(registry);
        var source = NewRoot(); var good = Binary(session, source, schema); var json = JsonText(session, source, schema);
        try
        {
            Manual.Mode = 1; var wrong = Binary(session, source, schema); Manual.Mode = 0;
            var error = Failure(t, () => session.ReadBinary(new MemoryStream(wrong), schema), "Wrong wire type");
            Location(t, error, "path.root (v1).layers [field 0][1]", "path.branch (v1).children [field 0][1][0]", "path.manual (v1).number [field 0]");
            t.True(!session.LastReadReport.HasValue, "failed read has no successful report");
            var restored = session.ReadBinary(new MemoryStream(good), schema);
            t.Equal(42, restored.Layers[1].Children[1][0].Number, "reuse after failure");
            error = Failure(t, () => session.ReadJson(new StringReader(json.Replace("\"number\":42", "\"number\":\"bad\"")), schema), "Wrong wire type");
            Location(t, error, "layers [field 0][1]", "children [field 0][1][0]", "path.manual (v1).number [field 0]");
            error = Failure(t, () => session.ReadJson(new StringReader(json.Replace("\"number\":42", "\"number\":42,\"number\":43")), schema), "Duplicate JSON key");
            Location(t, error, "path.manual (v1).number [field 0]");

            // End inside the known four-byte scalar; keep the original EndOfStreamException.
            int at = -1;
            for (int i = 0; i + 3 < good.Length; i++)
                if (good[i] == 42 && good[i + 1] == 0 && good[i + 2] == 0 && good[i + 3] == 0) { at = i; break; }
            t.True(at > 0, "scalar located in frozen-layout payload");
            error = Failure(t, () => session.ReadBinary(new MemoryStream(good.Take(at + 2).ToArray()), schema));
            t.True(error is EndOfStreamException, "truncation exception type unchanged");
            Location(t, error, "layers [field 0][1]", "children [field 0][1][0]", ".number [field 0]");

            Manual.Mode = 2;
            error = Failure(t, () => Binary(session, source, schema), "caller failure");
            t.True(ReferenceEquals(error, Manual.CallerError), "caller exception object and stack preserved");
            Location(t, error, "layers [field 0][1]", "children [field 0][1][0]", ".number [field 0]");
            error = Failure(t, () => Binary(session, new Root { Polymorphic = new Manual() }, schema), "caller failure");
            t.True(ReferenceEquals(error, Manual.CallerError), "same caller exception reused in a later operation");
            Location(t, error, "path.root (v1).polymorphic [field 2]", "path.manual (v1).number [field 0]");
            t.True(!((string)error.Data["StoragePath"]).Contains("layers"), "reused exception receives current path");
            Manual.Mode = 3; var overflow = Binary(session, source, schema);
            error = Failure(t, () => session.ReadBinary(new MemoryStream(overflow), schema));
            t.True(error is OverflowException, "checked conversion exception type unchanged");
            Location(t, error, "path.manual (v1).number [field 0]");
            Manual.Mode = 0;

            var inline = new Root { Inline = NewBranch() };
            var embedded = JsonText(session, inline, schema);
            error = Failure(t, () => session.ReadJson(new StringReader(embedded.Replace("\\\"number\\\":42", "\\\"number\\\":\\\"bad\\\"")), schema));
            Location(t, error, "path.root (v1).inline [field 1]", "path.branch (v1).children", "path.manual (v1).number");
            t.Equal(42, session.ReadBinary(new MemoryStream(Binary(session, inline, schema)), schema).Inline.Children[1][0].Number, "reuse restores binary backend after embedded JSON failure");

            var numbers = new Root { Numbers = new List<int> { 8, 9 } };
            var numericJson = JsonText(session, numbers, schema);
            error = Failure(t, () => session.ReadJson(new StringReader(numericJson.Replace("[8,9]", "[8,\"bad\"]")), schema));
            Location(t, error, "path.root (v1).numbers [field 3][1]");
            var withPoly = new Root { Polymorphic = new Manual() };
            var polyJson = JsonText(session, withPoly, schema);
            error = Failure(t, () => session.ReadJson(new StringReader(polyJson.Replace("\"number\":42", "\"number\":\"bad\"")), schema));
            Location(t, error, ".polymorphic [field 2]", "path.manual (v1).number");

            var brokenFactory = new StorageSerializer(Registry(_ => null));
            error = Failure(t, () => brokenFactory.ReadBinary(new MemoryStream(good), schema), "factory returned null");
            Location(t, error, "layers [field 0][1]", "children [field 0][1][0]", "path.manual (v1)");
            error = Failure(t, () => session.ReadBinary(new MemoryStream(new byte[] { 0 }), schema));
            Location(t, error, "path.root");
            t.True(!((string)error.Data["StoragePath"]).Contains("manual"), "root failure has no stale previous path");
            t.True(good.SequenceEqual(Binary(session, source, schema)), "failures do not change successful wire output");
        }
        finally { Manual.Mode = 0; }
    });
}
