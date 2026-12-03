using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using DCFApixels.WhimTex.Storage;
using Unity.Collections;
using Unity.Profiling;
using UnityEngine;
using WhimTex.Tests;

// Run first after a domain reload, with identical inputs before/after the production edit.
public static class StorageNativePerformanceTests
{
    public struct Box<T> : ITransferable, IStorageExtensible
    {
        public T Value;
        public ExtensionData Storage { get; set; }
        public void Transfer(ReadWriter rw)
        {
            rw.Record("bench.box");
            while (rw.Next()) switch (rw.FieldID)
            { case 0: rw.Field(ref Value, "value"); break; default: rw.EndWrite(); break; }
        }
    }
    public struct Both : ITransferable, IStorageExtensible, IDisposable
    {
        public NativeArray<int> Array;
        public NativeList<float> List;
        public ExtensionData Storage { get; set; }
        public void Transfer(ReadWriter rw)
        {
            rw.Record("bench.native");
            while (rw.Next()) switch (rw.FieldID)
            { case 0: rw.Field(ref Array, "array"); break; case 1: rw.Field(ref List, "list"); break; default: rw.EndWrite(); break; }
        }
        public void Dispose() { if (Array.IsCreated) Array.Dispose(); if (List.IsCreated) List.Dispose(); }
    }
    public struct Point { public int X, Y; }
    sealed class PointAdapter : StorageAdapter<Point>
    {
        public override void Transfer(ReadWriter rw, ref Point value)
        {
            rw.Record("bench.point");
            while (rw.Next()) switch (rw.FieldID)
            { case 0: rw.Field(ref value.X, "x"); break; case 1: rw.Field(ref value.Y, "y"); break; default: rw.EndWrite(); break; }
        }
    }
    sealed class Meter : IDisposable
    {
        ProfilerRecorder events = new ProfilerRecorder(ProfilerCategory.Internal, "GC.Alloc", 65536,
            ProfilerRecorderOptions.CollectOnlyOnCurrentThread);
        ProfilerRecorder bytes = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame", 1);
        internal void Calibrate(TestContext t)
        {
            events.Start(); long before = bytes.CurrentValue;
            GC.KeepAlive(new byte[777]); GC.KeepAlive(new byte[1533]);
            long delta = bytes.CurrentValue - before; events.Stop();
            t.True(events.Valid && bytes.Valid && events.Count == 2 && delta >= 2310, "public allocation counters calibrated");
        }
        internal void Measure(TestContext t, StringBuilder report, string label, Action action, int count, bool allocations)
        {
            if (allocations) { events.Reset(); events.Start(); }
            long initial = allocations ? bytes.CurrentValue : 0;
            long start = Stopwatch.GetTimestamp();
            for (int i = 0; i < count; i++) action();
            long elapsed = Stopwatch.GetTimestamp() - start;
            long allocated = allocations ? bytes.CurrentValue - initial : -1;
            if (allocations) events.Stop();
            if (allocations) t.True(events.Count < events.Capacity && allocated >= 0, "no profiler overflow/frame reset");
            report.AppendLine(label + " count=" + count + " ms=" +
                (elapsed * 1000.0 / Stopwatch.Frequency).ToString("F6", CultureInfo.InvariantCulture) +
                " bytes=" + allocated + " events=" + (allocations ? events.Count : -1));
        }
        public void Dispose() { events.Dispose(); bytes.Dispose(); }
    }
    public static string Run() => TestContext.Run("Native IO and boxing baseline", t =>
    {
        var report = new StringBuilder(); using var meter = new Meter(); meter.Calibrate(t);
        report.AppendLine("Unity=" + Application.unityVersion + "; cold measurements include GC.Alloc; warm timings exclude it; bytes are editor-wide");
        var source = new Both { Array = new NativeArray<int>(16, Allocator.Persistent), List = new NativeList<float>(16, Allocator.Persistent) };
        for (int i = 0; i < 16; i++) { source.Array[i] = i * 17; source.List.Add(i * .25f); }
        StorageRegistry registry = null; StorageSerializer serializer = null; Both restored = default;
        using var stream = new MemoryStream(32768);
        try
        {
            meter.Measure(t, report, "cold.prepare", () => registry = new StorageRegistry().RegisterTransfer<Both>().Seal(), 1, true);
            meter.Measure(t, report, "cold.session", () => serializer = new StorageSerializer(registry), 1, true);
            meter.Measure(t, report, "cold.write", () => serializer.WriteBinary(stream, ref source), 1, true);
            stream.Position = 0;
            meter.Measure(t, report, "cold.read", () => restored = serializer.ReadBinary<Both>(stream), 1, true);
            t.Equal(255, restored.Array[15], "cold native data"); restored.Dispose(); restored = default;
            for (int count = 0; count <= 4096; count = count == 0 ? 16 : count * 256)
            {
                using var array = new NativeArray<int>(count, Allocator.Persistent);
                using var list = new NativeList<float>(Math.Max(1, count), Allocator.Persistent);
                var writable = array;
                for (int i = 0; i < count; i++) { writable[i] = i * 17 - 3; list.Add(i * .25f - 2); }
                Benchmark(t, meter, report, "array" + count, new Box<NativeArray<int>> { Value = array },
                    new StorageRegistry().RegisterTransfer<Box<NativeArray<int>>>().Seal(), v => v.Value.Dispose());
                Benchmark(t, meter, report, "list" + count, new Box<NativeList<float>> { Value = list },
                    new StorageRegistry().RegisterTransfer<Box<NativeList<float>>>().Seal(), v => v.Value.Dispose());
            }
            Benchmark(t, meter, report, "adapter", new Box<Point> { Value = new Point { X = 5, Y = 9 } },
                new StorageRegistry().RegisterAdapter(new PointAdapter()).RegisterTransfer<Box<Point>>().Seal(), null);
            var dictionary = new Dictionary<int, int>(); for (int i = 0; i < 64; i++) dictionary.Add(i, i * 17);
            Benchmark(t, meter, report, "dictionary64", new Box<Dictionary<int, int>> { Value = dictionary },
                new StorageRegistry().RegisterTransfer<Box<Dictionary<int, int>>>().Seal(), null);
        }
        finally { source.Dispose(); if (restored.Array.IsCreated || restored.List.IsCreated) restored.Dispose(); }
        Directory.CreateDirectory("Temp/WhimTex/NativeStorage");
        File.WriteAllText("Temp/WhimTex/NativeStorage/current.txt", report.ToString());
    });
    static void Benchmark<T>(TestContext t, Meter meter, StringBuilder report, string label, T value,
        StorageRegistry registry, Action<T> dispose)
    {
        var serializer = new StorageSerializer(registry);
        using var output = new MemoryStream(65536); serializer.WriteBinary(output, ref value);
        var expected = output.ToArray(); using var input = new MemoryStream(expected, false);
        Action write = () => { output.Position = 0; serializer.WriteBinary(output, ref value); };
        Action read = () => { input.Position = 0; var v = serializer.ReadBinary<T>(input); dispose?.Invoke(v); };
        for (int i = 0; i < 50; i++) { write(); read(); }
        const int count = 200;
        for (int batch = 0; batch < 7; batch++)
        {
            if ((batch & 1) == 0)
            { meter.Measure(t, report, label + ".write." + batch, write, count, false); meter.Measure(t, report, label + ".read." + batch, read, count, false); }
            else
            { meter.Measure(t, report, label + ".read." + batch, read, count, false); meter.Measure(t, report, label + ".write." + batch, write, count, false); }
        }
        meter.Measure(t, report, label + ".write.alloc", write, 100, true);
        meter.Measure(t, report, label + ".read.alloc", read, 100, true);
        write(); t.Equal(Convert.ToBase64String(expected), Convert.ToBase64String(output.ToArray()), "unchanged bytes after reuse");
        input.Position = 0; var restored = serializer.ReadBinary<T>(input);
        try { output.Position = 0; serializer.WriteBinary(output, ref restored); t.Equal(Convert.ToBase64String(expected), Convert.ToBase64String(output.ToArray()), "native/adapted bitwise roundtrip"); }
        finally { dispose?.Invoke(restored); }
    }
}
