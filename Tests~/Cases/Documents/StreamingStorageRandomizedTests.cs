using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using DCFApixels.WhimTex.Storage;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using UnityEngine;
using WhimTex.Tests;
using static WhimTex.Tests.StorageContractTestAccess;

// Fixed seeds and bounded inputs: every failure prints the seed and operation for replay.
// Malformed mutations may remain valid. Acceptance is checked, not treated as an error.
public static class StreamingStorageRandomizedTests
{
    const uint Seed = 0x51a7e123;
    sealed class Rng
    {
        uint state;
        internal Rng(uint seed) { state = seed; }
        internal uint Next() { uint x = state; x ^= x << 13; x ^= x >> 17; x ^= x << 5; return state = x; }
        internal int Pick(int count) => (int)(Next() % (uint)count);
        internal float Number() => (Pick(20001) - 10000) * .125f;
    }
    static void Case(uint seed, string operation, Action body)
    {
        try { body(); }
        catch (Exception e) { throw new InvalidOperationException("seed=0x" + seed.ToString("x8") + " " + operation, e); }
    }
    static StorageLimits Limits() => new StorageLimits(maxDepth: 24, maxFields: 64, maxItems: 256,
        maxBlobBytes: 65536, maxStringBytes: 65536, maxBytes: 262144, maxUnknownBytes: 131072);
    static byte[] Write<T>(StorageSerializer s, T value, bool json)
    {
        if (json) { using var w = new StringWriter(); s.WriteJson(w, ref value); return Encoding.UTF8.GetBytes(w.ToString()); }
        using var output = new MemoryStream(); s.WriteBinary(output, ref value); return output.ToArray();
    }
    static T Read<T>(StorageSerializer s, byte[] bytes, bool json, int chunk = 16384)
    {
        if (json) { using var r = new StringReader(Encoding.UTF8.GetString(bytes)); return s.ReadJson<T>(r); }
        using var input = new FragmentStream(bytes, chunk); return s.ReadBinary<T>(input);
    }
    static Exception Error(Action action) { try { action(); return null; } catch (Exception e) { return e; } }
    static void Idle(TestContext t) => t.Equal(0, StorageContractTestAccess.ActiveStreams, "All stream admissions released");
    static void Bytes(TestContext t, byte[] a, byte[] b, string label)
        => t.Equal(a == null ? null : Convert.ToBase64String(a), b == null ? null : Convert.ToBase64String(b), label);

    [StorageRecord("random.packet")]
    public sealed class Packet : IStorageExtensible
    {
        public ExtensionData Storage { get; set; }
        [StorageField(0, "text")] public string Text;
        [StorageField(1, "tint")] public Vector4 Tint;
        [StorageField(2, "samples")] public float[] Samples;
        [StorageField(3, "optional")] public int? Optional;
    }
    public sealed class Versioned : ITransferable, IStorageExtensible
    {
        public ExtensionData Storage { get; set; }
        public float X, Y;
        public int ReadVersion;
        public void Transfer(ReadWriter rw)
        {
            rw.Record("random.versioned");
            rw.DefineVersion(1, canWrite: Y == 0); rw.DefineVersion(2);
            Vector2 pair = new Vector2(X, Y);
            while (rw.Next()) switch (rw.FieldID)
            {
                case 0: if (rw.Version == 1) rw.Field(ref X, "legacyScalar"); break;
                case 1: if (rw.Version == 2) rw.Field(ref pair, "pair"); break;
                default: rw.EndWrite(); break;
            }
            if (rw.IsReading) { ReadVersion = rw.Version; if (rw.Version == 2) { X = pair.x; Y = pair.y; } }
        }
    }
    public sealed class Tree : ITransferable, IStorageExtensible
    {
        public ExtensionData Storage { get; set; }
        public int Id;
        public Tree[] Children;
        public Packet Extra;
        public Dictionary<string, Versioned> Map;
        public byte[] Blob;
        public Versioned Embedded;
        public void Transfer(ReadWriter rw)
        {
            rw.Record("random.tree");
            while (rw.Next()) switch (rw.FieldID)
            {
                case 0: rw.Field(ref Id, "id"); break;
                case 1: rw.Field(ref Children, "children"); break;
                case 2: rw.Field(ref Extra, "extra"); break;
                case 3: rw.Field(ref Map, "map"); break;
                case 4: rw.Field(ref Blob, "blob"); break;
                case 5: rw.JsonField(ref Embedded, "embedded"); break;
                default: rw.EndWrite(); break;
            }
        }
    }
    // An older owner knows only two fields, including the same recursive child contract.
    public sealed class OldTree : ITransferable, IStorageExtensible
    {
        public ExtensionData Storage { get; set; }
        public int Id;
        public OldTree[] Children;
        public void Transfer(ReadWriter rw)
        {
            rw.Record("random.tree");
            while (rw.Next()) switch (rw.FieldID)
            {
                case 0: rw.Field(ref Id, "id"); break;
                case 1: rw.Field(ref Children, "children"); break;
                default: rw.EndWrite(); break;
            }
        }
    }
    static StorageSerializer Session() => new StorageSerializer(new StorageRegistry().RegisterTransfer<Tree>()
        .RegisterTransfer<Versioned>().RegisterAttributed<Packet>().Seal(), Limits());
    static Versioned MakeVersion(Rng r) => new Versioned { X = r.Number(), Y = r.Pick(2) == 0 ? 0 : r.Number() };
    static Tree Make(Rng r, int depth)
    {
        var n = new Tree { Id = (int)r.Next(), Embedded = r.Pick(3) == 0 ? null : MakeVersion(r) };
        if (r.Pick(4) != 0)
        {
            n.Blob = new byte[r.Pick(48)]; for (int i = 0; i < n.Blob.Length; i++) n.Blob[i] = (byte)r.Next();
            n.Extra = new Packet { Text = new[] { null, "", "雪\0🌊\"\\\n", "plain" }[r.Pick(4)],
                Tint = new Vector4(r.Number(), r.Number(), r.Number(), r.Number()),
                Samples = new float[r.Pick(9)], Optional = r.Pick(2) == 0 ? null : (int?)r.Pick(900) };
            for (int i = 0; i < n.Extra.Samples.Length; i++) n.Extra.Samples[i] = r.Number();
        }
        if (r.Pick(3) != 0)
        {
            n.Map = new Dictionary<string, Versioned>();
            int count = r.Pick(4); for (int i = 0; i < count; i++) n.Map.Add("key雪" + i, r.Pick(4) == 0 ? null : MakeVersion(r));
        }
        if (r.Pick(4) != 0)
        {
            n.Children = new Tree[depth == 0 ? 0 : r.Pick(3)];
            for (int i = 0; i < n.Children.Length; i++) n.Children[i] = r.Pick(4) == 0 ? null : Make(r, depth - 1);
        }
        return n;
    }
    static bool Both(TestContext t, object a, object b)
    { t.Equal(a == null, b == null, "Null preserved"); return a != null; }
    static void Same(TestContext t, Versioned a, Versioned b)
    {
        if (!Both(t, a, b)) return;
        t.Equal(a.X, b.X, "Migrated X"); t.Equal(a.Y, b.Y, "Migrated Y");
        t.Equal(a.Y == 0 ? 1 : 2, b.ReadVersion, "Oldest lossless version");
    }
    static void Same(TestContext t, Tree a, Tree b)
    {
        if (!Both(t, a, b)) return;
        t.Equal(a.Id, b.Id, "Known value"); Bytes(t, a.Blob, b.Blob, "Blob"); Same(t, a.Embedded, b.Embedded);
        if (Both(t, a.Extra, b.Extra))
        {
            t.Equal(a.Extra.Text, b.Extra.Text, "Unicode"); t.Equal(a.Extra.Tint, b.Extra.Tint, "Components");
            t.Equal(a.Extra.Optional, b.Extra.Optional, "Nullable");
            t.Equal(a.Extra.Samples.Length, b.Extra.Samples.Length, "Sample count");
            for (int i = 0; i < a.Extra.Samples.Length; i++) t.Equal(a.Extra.Samples[i], b.Extra.Samples[i], "Sample");
        }
        if (Both(t, a.Map, b.Map))
        { t.Equal(a.Map.Count, b.Map.Count, "Map count"); foreach (var p in a.Map) { t.True(b.Map.ContainsKey(p.Key), "Key retained"); Same(t, p.Value, b.Map[p.Key]); } }
        if (Both(t, a.Children, b.Children))
        { t.Equal(a.Children.Length, b.Children.Length, "Child count"); for (int i = 0; i < a.Children.Length; i++) Same(t, a.Children[i], b.Children[i]); }
    }
    public static string Roundtrips() => TestContext.Run("Seeded trees, migrations and new-old-new preservation", t =>
    {
        var s = Session(); var old = new StorageSerializer(new StorageRegistry().RegisterTransfer<OldTree>().Seal(), Limits());
        for (uint i = 0; i < 64; i++) foreach (bool json in new[] { false, true }) Case(Seed + i, "roundtrip json=" + json, () =>
        {
            var source = Make(new Rng(Seed + i), 3); byte[] data = Write(s, source, json);
            Same(t, source, Read<Tree>(s, data, json, 1 + (int)(i % 17)));
            var older = Read<OldTree>(old, data, json, 3);
            t.True(old.LastReadReport.Value.UnknownFields >= 4, "Unknown payload observed");
            older.Id ^= 0x123456; source.Id ^= 0x123456;
            if (older.Children != null) { Array.Reverse(older.Children); Array.Reverse(source.Children); }
            Same(t, source, Read<Tree>(s, Write(old, older, json), json, 5));
            Bytes(t, data, Write(s, Read<Tree>(s, data, json), json), "Canonical unedited roundtrip"); Idle(t);
        });
    });

    static bool Malformed(Exception e) => e is StorageException || e is EndOfStreamException ||
        e is FormatException || e is OverflowException || e is DecoderFallbackException ||
        // The Editor can load a second embedded JSON assembly. Do not bind its ambiguous CLR type.
        e.GetType().FullName == "Newtonsoft.Json.JsonReaderException" ||
        e.GetType().FullName == "Newtonsoft.Json.JsonSerializationException";
    public static string Mutations() => TestContext.Run("Seeded binary and JSON mutations with bounded reads and reuse", t =>
    {
        var s = Session(); var r = new Rng(Seed); var source = Make(r, 2);
        source.Blob = new byte[37]; source.Extra = new Packet { Text = "mutation", Samples = new[] { .25f, -2f } };
        int rejected = 0, accepted = 0;
        foreach (bool json in new[] { false, true })
        {
            byte[] good = Write(s, source, json);
            for (int i = 0; i < 512; i++) Case(Seed, "mutation json=" + json + " index=" + i, () =>
            {
                int at = r.Pick(good.Length), mode = i % 4; byte[] bad;
                if (mode == 0) { bad = new byte[at]; Array.Copy(good, bad, at); }
                else if (mode == 1) { bad = (byte[])good.Clone(); bad[at] ^= (byte)(1 << r.Pick(8)); }
                else if (mode == 2) { bad = new byte[good.Length - 1]; Array.Copy(good, 0, bad, 0, at); Array.Copy(good, at + 1, bad, at, good.Length - at - 1); }
                else { bad = new byte[good.Length + 1]; Array.Copy(good, 0, bad, 0, at); bad[at] = (byte)r.Next(); Array.Copy(good, at, bad, at + 1, good.Length - at); }
                Tree value = null;
                var error = Error(() => value = Read<Tree>(s, bad, json, 1 + r.Pick(23)));
                if (error != null)
                { rejected++; t.True(Malformed(error), "Expected input diagnostic at byte " + at + ": " + error); t.True(!s.LastReadReport.HasValue, "Failed read has no success report"); }
                else
                {
                    accepted++; t.True(s.LastReadReport.HasValue, "Successful mutation has report");
                    byte[] canonical = Write(s, value, json);
                    Bytes(t, canonical, Write(s, Read<Tree>(s, canonical, json), json), "Accepted mutation stabilizes");
                }
                Idle(t); Same(t, source, Read<Tree>(s, good, json));
            });
        }
        t.True(rejected > 100 && accepted > 0, "Both rejection and valid mutation branches exercised");
    });

    // Nonseekable stream with short reads and an exact byte failure boundary, including partial writes.
    sealed class FragmentStream : Stream
    {
        readonly MemoryStream inner;
        readonly int chunk, failAt;
        int moved;
        internal readonly IOException Failure = new IOException("Injected stream failure");
        internal bool Closed, Failed, UsedAfterFailure;
        internal FragmentStream(byte[] data, int chunk = 17, int failAt = int.MaxValue)
        { inner = data == null ? new MemoryStream() : new MemoryStream(data); this.chunk = chunk; this.failAt = failAt; }
        void Check() { if (Failed) UsedAfterFailure = true; if (moved >= failAt) { Failed = true; throw Failure; } }
        public override int Read(byte[] buffer, int offset, int count)
        { Check(); int n = inner.Read(buffer, offset, Math.Min(Math.Min(chunk, count), failAt - moved)); moved += n; return n; }
        public override void Write(byte[] buffer, int offset, int count)
        {
            Check(); int n = Math.Min(count, failAt - moved); inner.Write(buffer, offset, n); moved += n;
            if (n != count) { Failed = true; throw Failure; }
        }
        internal byte[] Bytes() => inner.ToArray();
        public override void Flush() { Check(); }
        protected override void Dispose(bool disposing) { Closed = true; if (disposing) inner.Dispose(); base.Dispose(disposing); }
        public override bool CanRead => true; public override bool CanWrite => true; public override bool CanSeek => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override long Seek(long n, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long n) => throw new NotSupportedException();
    }
    sealed class FaultText : StringWriter
    {
        readonly int failAt;
        internal readonly IOException Failure = new IOException("Injected text failure");
        internal bool Failed, UsedAfterFailure, Closed;
        internal FaultText(int failAt) { this.failAt = failAt; }
        public override void Write(char c)
        {
            if (Failed) UsedAfterFailure = true;
            if (GetStringBuilder().Length >= failAt) { Failed = true; throw Failure; }
            base.Write(c);
        }
        public override void Write(string value) { if (value != null) foreach (char c in value) Write(c); }
        public override void Write(char[] buffer, int index, int count) { for (int i = 0; i < count; i++) Write(buffer[index + i]); }
        protected override void Dispose(bool disposing) { Closed = true; base.Dispose(disposing); }
    }
    sealed class FaultReader : StringReader
    {
        int moved; readonly int failAt;
        internal readonly IOException Failure = new IOException("Injected text read failure");
        internal bool Failed, UsedAfterFailure, Closed;
        internal FaultReader(string text, int failAt) : base(text) { this.failAt = failAt; }
        public override int Read(char[] buffer, int index, int count)
        {
            if (Failed) UsedAfterFailure = true;
            if (moved >= failAt) { Failed = true; throw Failure; }
            int n = base.Read(buffer, index, Math.Min(Math.Min(count, 19), failAt - moved)); moved += n; return n;
        }
        protected override void Dispose(bool disposing) { Closed = true; base.Dispose(disposing); }
    }
    static void Original(TestContext t, Exception expected, Exception actual)
    { t.True(ReferenceEquals(expected, actual), "Original IO exception retained: " + actual); Idle(t); }
    public static string Faults() => TestContext.Run("IO failures across buffers, caller ownership and session recovery", t =>
    {
        var s = Session(); var source = Make(new Rng(Seed), 1);
        source.Blob = new byte[33000]; source.Extra = new Packet { Text = new string('雪', 6000), Samples = new[] { 1f } };
        var bytes = Write(s, source, false); var json = Encoding.UTF8.GetString(Write(s, source, true)); var r = new Rng(Seed);
        for (int i = 0; i < 40; i++) Case(Seed, "IO boundary index=" + i, () =>
        {
            int position = i < 6 ? new[] { 0, 1, 16383, 16384, 16385, bytes.Length - 1 }[i] : r.Pick(bytes.Length);
            using (var input = new FragmentStream(bytes, 1 + r.Pick(1001), position))
            {
                Original(t, input.Failure, Error(() => s.ReadBinary<Tree>(input)));
                t.True(!input.Closed && !input.UsedAfterFailure && !s.LastReadReport.HasValue, "Read stops and leaves input open");
            }
            using (var output = new FragmentStream(null, failAt: position))
            {
                Original(t, output.Failure, Error(() => s.WriteBinary(output, ref source)));
                t.True(!output.Closed && !output.UsedAfterFailure, "Write stops and leaves output open");
            }
            int textPosition = i < 2 ? i : r.Pick(json.Length);
            using (var output = new FaultText(textPosition))
            {
                Original(t, output.Failure, Error(() => s.WriteJson(output, ref source)));
                t.True(!output.Closed && !output.UsedAfterFailure, "JSON failure does not autocomplete or close caller output");
            }
            using (var input = new FaultReader(json, textPosition))
            {
                Original(t, input.Failure, Error(() => s.ReadJson<Tree>(input)));
                t.True(!input.Closed && !input.UsedAfterFailure && !s.LastReadReport.HasValue, "JSON read abort and ownership");
            }
            Bytes(t, bytes, Write(s, Read<Tree>(s, bytes, false, 37), false), "Binary reuse after faults");
            t.Equal(json, Encoding.UTF8.GetString(Write(s, s.ReadJson<Tree>(new StringReader(json)), true)), "JSON reuse after faults");
        });
    });

    public sealed class NativeRecord : ITransferable, IStorageExtensible
    {
        public ExtensionData Storage { get; set; }
        public NativeArray<int> Array;
        public NativeList<int> List;
        public NativeRecord Child;
        internal static readonly List<AtomicSafetyHandle> Handles = new List<AtomicSafetyHandle>();
        internal static readonly List<NativeArray<int>> Arrays = new List<NativeArray<int>>();
        internal static readonly List<NativeList<int>> Lists = new List<NativeList<int>>();
        internal static readonly List<AtomicSafetyHandle> ListHandles = new List<AtomicSafetyHandle>();
        internal static int ThrowAfter, Visited;
        internal static readonly IOException Failure = new IOException("Injected owner callback");
        public void Transfer(ReadWriter rw)
        {
            rw.Record("random.native");
            while (rw.Next()) switch (rw.FieldID)
            {
                case 0:
                    rw.Field(ref Array, "array");
                    if (rw.IsReading && Array.IsCreated) { Arrays.Add(Array); Handles.Add(NativeArrayUnsafeUtility.GetAtomicSafetyHandle(Array)); }
                    break;
                case 1:
                    rw.Field(ref List, "list");
                    if (rw.IsReading && List.IsCreated) { Lists.Add(List); var h = NativeArrayUnsafeUtility.GetAtomicSafetyHandle(List.AsArray()); Handles.Add(h); ListHandles.Add(h); }
                    break;
                case 2: rw.Field(ref Child, "child"); break;
                default: rw.EndWrite(); break;
            }
            if (rw.IsReading && ++Visited == ThrowAfter) throw Failure;
        }
        internal void Dispose() { if (Array.IsCreated) Array.Dispose(); if (List.IsCreated) List.Dispose(); Child?.Dispose(); }
        internal static void Reset() { Handles.Clear(); Arrays.Clear(); Lists.Clear(); ListHandles.Clear(); Visited = 0; ThrowAfter = 0; }
    }
    static NativeRecord Native(Rng r, int depth)
    {
        var n = new NativeRecord { Array = new NativeArray<int>(1 + r.Pick(13), Allocator.Persistent), List = new NativeList<int>(Allocator.Persistent) };
        for (int i = 0; i < n.Array.Length; i++) n.Array[i] = r.Pick(900);
        for (int i = r.Pick(9) + 1; i > 0; i--) n.List.Add(r.Pick(700));
        if (depth > 0) n.Child = Native(r, depth - 1); return n;
    }
    static bool Alive(AtomicSafetyHandle handle) => Error(() => AtomicSafetyHandle.CheckReadAndThrow(handle)) == null;
    public static string NativeRollback() => TestContext.Run("Nested native rollback after owner and root failures", t =>
    {
        // Public safety handles inspect disposal without dereferencing freed native memory.
        var probe = new NativeArray<int>(1, Allocator.Persistent);
        var handle = NativeArrayUnsafeUtility.GetAtomicSafetyHandle(probe);
        try { t.True(Alive(handle), "Live safety-handle positive control"); } finally { probe.Dispose(); }
        t.True(!Alive(handle), "Safety checks required for disposal assertions");
        var s = new StorageSerializer(new StorageRegistry().RegisterTransfer<NativeRecord>().Seal(), Limits());
        for (uint seed = Seed; seed < Seed + 12; seed++) foreach (bool json in new[] { false, true }) Case(seed, "native json=" + json, () =>
        {
            var source = Native(new Rng(seed), 2);
            try
            {
                byte[] good = Write(s, source, json);
                for (int failure = 1; failure <= 4; failure++)
                {
                    NativeRecord.Reset(); NativeRecord.ThrowAfter = failure <= 3 ? failure : 0;
                    byte[] data = good;
                    if (failure == 4) { data = new byte[good.Length + 1]; System.Array.Copy(good, data, good.Length); data[good.Length] = (byte)'!'; }
                    Exception error;
                    try
                    {
                        error = Error(() => Read<NativeRecord>(s, data, json));
                        t.True(error != null, "Injected read must fail");
                        if (failure <= 3) Original(t, NativeRecord.Failure, error); else t.True(Malformed(error), "Trailing data rejected");
                        t.Equal(6, NativeRecord.Handles.Count, "All six native allocations reached before fault");
                        foreach (var h in NativeRecord.Handles) t.True(!Alive(h), "Every native allocation rolled back");
                        t.True(!s.LastReadReport.HasValue, "No successful native report"); Idle(t);
                    }
                    finally
                    {
                        // If a regression leaks, release only still-live owned test allocations.
                        foreach (var a in NativeRecord.Arrays) if (Alive(NativeArrayUnsafeUtility.GetAtomicSafetyHandle(a))) a.Dispose();
                        for (int n = 0; n < NativeRecord.Lists.Count; n++) if (Alive(NativeRecord.ListHandles[n])) NativeRecord.Lists[n].Dispose();
                        NativeRecord.Reset();
                    }
                    var copy = Read<NativeRecord>(s, good, json);
                    try { t.Equal(source.Child.Array[0], copy.Child.Array[0], "Reuse after native rollback"); }
                    finally { copy.Dispose(); NativeRecord.Reset(); }
                }
                t.True(source.Array.IsCreated && source.Child.List.IsCreated, "Caller-owned source intact");
            }
            finally { source.Dispose(); NativeRecord.Reset(); }
        });
    });
}
