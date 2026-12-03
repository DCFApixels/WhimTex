using System;
using System.IO;
using DCFApixels.WhimTex.Storage;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Profiling;
using WhimTex.Tests;

public static class StorageNativeReuseTests
{
    public struct Owned : ITransferable, IStorageExtensible, IDisposable
    {
        public NativeArray<int> A, C;
        public NativeList<float> B;
        public ExtensionData Storage { get; set; }
        public void Transfer(ReadWriter rw)
        {
            rw.Record("native.reuse");
            while (rw.Next()) switch (rw.FieldID)
            { case 0: rw.Field(ref A, "a"); break; case 1: rw.Field(ref B, "b"); break; case 2: rw.Field(ref C, "c"); break; default: rw.EndWrite(); break; }
        }
        public void Dispose() { if (A.IsCreated) A.Dispose(); if (B.IsCreated) B.Dispose(); if (C.IsCreated) C.Dispose(); }
    }
    public sealed class Many : ITransferable, IStorageExtensible, IDisposable
    {
        public ExtensionData Storage { get; set; }
        public static Many Last;
        public NativeArray<int>[] Values;
        public Many() { Last = this; }
        public void Transfer(ReadWriter rw)
        {
            rw.Record("native.many");
            while (rw.Next()) switch (rw.FieldID)
            { case 0: rw.Field(ref Values, "values"); break; default: rw.EndWrite(); break; }
        }
        public void Dispose() { if (Values != null) foreach (var value in Values) if (value.IsCreated) value.Dispose(); }
    }
    public struct Custom : ITransferable, IStorageExtensible
    {
        public NativeArray<int> Array;
        public ExtensionData Storage { get; set; }
        public static int Mode;
        public static readonly TransferItem<int> Element = (ReadWriter rw, ref int value) =>
        {
            if (Mode == 1) return;
            rw.Item(ref value);
            if (Mode == 2) rw.Item(ref value);
        };
        static readonly TransferItem<NativeArray<int>> Collection = (ReadWriter rw, ref NativeArray<int> value) => rw.Items(ref value, Element);
        public void Transfer(ReadWriter rw)
        {
            rw.Record("native.custom");
            while (rw.Next()) switch (rw.FieldID)
            { case 0: rw.Field(ref Array, "array", Collection); break; default: rw.EndWrite(); break; }
        }
    }
    static byte[] Bytes<T>(StorageSerializer s, T value)
    { using var output = new MemoryStream(); s.WriteBinary(output, ref value); return output.ToArray(); }
    static Exception Error(Action action)
    { try { action(); return null; } catch (Exception error) { return error; } }
    static bool Alive(NativeArray<int> array) => Error(() => AtomicSafetyHandle.CheckReadAndThrow(NativeArrayUnsafeUtility.GetAtomicSafetyHandle(array))) == null;
    static Owned Make(bool reverse)
    {
        var value = new Owned { B = new NativeList<float>(Allocator.Persistent) };
        var array = new NativeArray<int>(new[] { 17, 31 }, Allocator.Persistent);
        if (reverse) value.C = array; else value.A = array;
        value.B.Add(.25f); return value;
    }
    public static string Reuse() => TestContext.Run("Native ownership and independent results", t =>
    {
        var registry = new StorageRegistry().RegisterTransfer<Owned>().RegisterTransfer<Many>().Seal();
        var s = new StorageSerializer(registry); var a = Make(false); var b = Make(true);
        try
        {
            byte[] bytesA = Bytes(s, a), bytesB = Bytes(s, b);
            using var inputA = new MemoryStream(bytesA); using var inputB = new MemoryStream(bytesB);
            Owned Read(bool reverse)
            { var input = reverse ? inputB : inputA; input.Position = 0; return s.ReadBinary<Owned>(input); }
            // A/B versus B/C changes tracking order while field IDs and types remain stable.
            for (int i = 0; i < 8; i++) { var value = Read((i & 1) != 0); value.Dispose(); }
            using var allocations = new ProfilerRecorder(ProfilerCategory.Internal, "GC.Alloc", 4096,
                ProfilerRecorderOptions.CollectOnlyOnCurrentThread);
            allocations.Start(); GC.KeepAlive(new byte[777]); allocations.Stop();
            t.True(allocations.Valid && allocations.Count == 1, "allocation recorder calibration");
            allocations.Reset(); allocations.Start();
            for (int i = 0; i < 100; i++) { var value = Read((i & 1) != 0); value.Dispose(); }
            allocations.Stop();
            t.True(allocations.Count <= 200, "tracking allocates at most once per container, never per element");
            var first = Read(false); var second = Read(true);
            try
            {
                t.Equal(17, first.A[0], "first result survives next successful read");
                var damaged = new byte[bytesB.Length + 1]; Array.Copy(bytesB, damaged, bytesB.Length);
                t.True(Error(() => s.ReadBinary<Owned>(new MemoryStream(damaged))) != null, "root failure rolls back current read");
                t.Equal(31, first.A[1], "previous result survives rollback");
                t.Equal(17, second.C[0], "second independent result survives rollback");
            }
            finally { first.Dispose(); second.Dispose(); }
            using var json = new StringWriter(); s.WriteJson(json, ref b);
            var jsonCopy = s.ReadJson<Owned>(new StringReader(json.ToString()));
            try { t.Equal(31, jsonCopy.C[1], "JSON shares ownership semantics"); } finally { jsonCopy.Dispose(); }

            var many = new Many { Values = new NativeArray<int>[96] };
            try
            {
                for (int i = 0; i < many.Values.Length; i++) many.Values[i] = new NativeArray<int>(new[] { i }, Allocator.Persistent);
                var data = Bytes(s, many); var damaged = new byte[data.Length + 1]; Array.Copy(data, damaged, data.Length);
                for (int repeat = 0; repeat < 3; repeat++)
                {
                    var copy = s.ReadBinary<Many>(new MemoryStream(data));
                    try { t.Equal(95, copy.Values[95][0], "many independently owned containers"); } finally { copy.Dispose(); }
                    t.True(Error(() => s.ReadBinary<Many>(new MemoryStream(damaged))) != null, "large native root rejected");
                    foreach (var value in Many.Last.Values) t.True(!Alive(value), "large read released every allocation");
                }
                var restored = Read(false); try { t.Equal(17, restored.A[0], "reuse after large rollback"); } finally { restored.Dispose(); }
            }
            finally { many.Dispose(); Many.Last = null; }
        }
        finally { a.Dispose(); b.Dispose(); }
    });
    public static string Handlers() => TestContext.Run("Native fast path respects custom handlers and overrides", t =>
    {
        var s = new StorageSerializer(new StorageRegistry().RegisterTransfer<Owned>().RegisterTransfer<Custom>().Seal());
        var value = Make(false);
        try
        {
            var expected = Bytes(s, value); int calls = 0;
            try
            {
                DCFApixels.WhimTex.Storage.Storage.RegisterValueAdapter<int>(StorageLayouts.Int32, (ReadWriter rw, ref int item) =>
                { calls++; Span<int> data = stackalloc int[1] { item }; rw.Components(data); if (rw.IsReading) item = data[0]; }, true);
                calls = 0; t.Equal(Convert.ToBase64String(expected), Convert.ToBase64String(Bytes(s, value)), "override keeps bytes");
                t.Equal(2, calls, "native writer uses live override"); calls = 0;
                var copy = s.ReadBinary<Owned>(new MemoryStream(expected));
                try { t.Equal(2, calls, "native reader uses live override"); } finally { copy.Dispose(); }
            }
            finally { DCFApixels.WhimTex.Storage.Storage.UnregisterValueAdapter<int>(); }
            t.Equal(Convert.ToBase64String(expected), Convert.ToBase64String(Bytes(s, value)), "unregister restores native numeric route");
            var custom = new Custom { Array = value.A };
            try
            {
                foreach (int mode in new[] { 1, 2 })
                {
                    Custom.Mode = mode;
                    var error = Error(() => Bytes(s, custom));
                    t.True(mode == 1 ? error is StorageException : error is InvalidOperationException,
                        "custom delegate still must transfer exactly one item: " + error);
                    t.True(((string)error.Data["StoragePath"]).Contains("[0]"), "custom item error retains index");
                }
                Custom.Mode = 0;
                var bytes = Bytes(s, custom);
                var copy = s.ReadBinary<Custom>(new MemoryStream(bytes));
                try { t.Equal(31, copy.Array[1], "custom route remains usable"); } finally { copy.Array.Dispose(); }
            }
            finally { Custom.Mode = 0; }
        }
        finally { value.Dispose(); }
    });
}
