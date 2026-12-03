using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using DCFApixels.WhimTex.Storage;
using Unity.Profiling;
using UnityEngine;
using WhimTex.Tests;
using static WhimTex.Tests.StorageContractTestAccess;

// Run first after a domain reload. Later fixtures share initialization paid by earlier fixtures.
public static class StorageDispatchPerformanceTests
{
    public struct Child : ITransferable, IStorageExtensible
    {
        public float A;
        public ExtensionData Storage { get; set; }
        public void Transfer(ReadWriter rw)
        { while (rw.Next()) switch (rw.FieldID) { case 0: rw.Field(ref A, "value"); break; default: rw.EndWrite(); break; } }
    }
    public struct Parent : ITransferable, IStorageExtensible
    {
        public Child Child;
        public ExtensionData Storage { get; set; }
        public void Transfer(ReadWriter rw)
        { while (rw.Next()) switch (rw.FieldID) { case 0: rw.Field(ref Child, "value"); break; default: rw.EndWrite(); break; } }
    }
    public struct Collection : ITransferable, IStorageExtensible
    {
        public List<float> Values;
        public ExtensionData Storage { get; set; }
        public void Transfer(ReadWriter rw)
        { while (rw.Next()) switch (rw.FieldID) { case 0: rw.Items(ref Values); break; default: rw.EndWrite(); break; } }
    }
    [StorageRecord("test.dispatch.attributed")]
    public struct Attributed : ITransferable, IStorageExtensible
    {
        [StorageField(0, "number")] public float A;
        [StorageField(1, "integer")] public int B;
        public ExtensionData Storage { get; set; }
        public void Transfer(ReadWriter rw) => AttributedStorage.Transfer(rw, ref this);
    }
    static RecordSchema<T> Schema<T>(string id) =>
        StorageContractTestAccess.Schema<T>(id, _ => default, new[] { Layout(1, 1, Key(0, "value")) });
    public static string Run() => TestContext.Run("Dispatch startup and repeated binary operations", t =>
    {
        const string marker = "WhimTex.StorageDispatchPerformance";
        t.True(AppDomain.CurrentDomain.GetData(marker) == null, "requires a fresh domain for every run");
        AppDomain.CurrentDomain.SetData(marker, true);
        var report = new StringBuilder(); var oracle = new StringBuilder();
        using var meter = new Meter();
        meter.Begin(); GC.KeepAlive(new byte[777]); meter.End("calibration", report);
        t.True(meter.Events > 0, "allocation recorder calibrated"); report.Clear();
        Measure(t, meter, report, oracle, "manual", new Parent { Child = new Child { A = -17.25f } },
            () => Schema<Parent>("test.dispatch.parent"), r => r.Register(Schema<Child>("test.dispatch.child")), 20000, 0);
        Measure(t, meter, report, oracle, "collection", new Collection { Values = new List<float> { 1, -2, .25f, 16 } },
            () => Schema<Collection>("test.dispatch.collection"), r => { }, 5000, 2);
        Measure(t, meter, report, oracle, "attributed", new Attributed { A = -17.25f, B = 123 },
            () => AttributedStorage.Schema<Attributed>(), r => { }, 20000, 0);
        report.AppendLine("unity=" + Application.unityVersion + "; order=manual,collection,attributed; bytes=editor-wide; allocEvents=current-thread");
        Directory.CreateDirectory("Temp/WhimTex/StreamingStorage");
        File.WriteAllText("Temp/WhimTex/StreamingStorage/dispatch-current.txt", report.ToString());
        File.WriteAllText("Temp/WhimTex/StreamingStorage/dispatch-wire-current.txt", oracle.ToString());
    });
    static void Measure<T>(TestContext t, Meter meter, StringBuilder report, StringBuilder oracle, string name, T value,
        Func<RecordSchema<T>> makeSchema, Action<StorageRegistry> register, int iterations, int readEvents)
    {
        using var output = new MemoryStream(32768);
        meter.Begin(); var schema = makeSchema(); var registry = new StorageRegistry().Register(schema);
        register(registry); registry.Seal(); meter.End(name + ".setup", report);
        meter.Begin(); var serializer = new StorageSerializer(registry); meter.End(name + ".constructor", report);
        meter.Begin(); serializer.WriteBinary(output, ref value, schema); meter.End(name + ".first-write", report);
        byte[] expected = output.ToArray(); using var input = new MemoryStream(expected, false);
        meter.Begin(); var restored = serializer.ReadBinary(input, schema); meter.End(name + ".first-read-after-write", report);
        for (int i = 0; i < 200; i++)
        { output.Position = 0; serializer.WriteBinary(output, ref value, schema); input.Position = 0; restored = serializer.ReadBinary(input, schema); }
        for (int batch = 0; batch < 5; batch++) for (int phase = 0; phase < 2; phase++)
        {
            bool read = ((batch + phase) & 1) != 0;
            string label = name + ".warm-" + (read ? "read" : "write") + "." + batch + " count=" + iterations;
            meter.Begin();
            if (read) for (int i = 0; i < iterations; i++) { input.Position = 0; restored = serializer.ReadBinary(input, schema); }
            else for (int i = 0; i < iterations; i++) { output.Position = 0; serializer.WriteBinary(output, ref value, schema); }
            meter.End(label, report);
            t.Equal(read ? iterations * readEvents : 0, meter.Events, label + " allocations");
        }
        output.Position = 0; serializer.WriteBinary(output, ref restored, schema);
        t.Equal(Convert.ToBase64String(expected), Convert.ToBase64String(output.ToArray()), name + " exact binary roundtrip");
        using var json = new StringWriter(CultureInfo.InvariantCulture); serializer.WriteJson(json, ref value, schema);
        oracle.AppendLine(name + " binary=" + Convert.ToBase64String(expected));
        oracle.AppendLine(name + " json=" + json);
    }
    sealed class Meter : IDisposable
    {
        readonly ProfilerRecorder events = new ProfilerRecorder(ProfilerCategory.Internal, "GC.Alloc", 65536, ProfilerRecorderOptions.CollectOnlyOnCurrentThread);
        readonly ProfilerRecorder bytes = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame", 1);
        long start, initialBytes;
        internal int Events { get; private set; }
        internal void Begin()
        { if (!events.Valid || !bytes.Valid) throw new InvalidOperationException("Profiler counters unavailable"); events.Reset(); events.Start(); initialBytes = bytes.CurrentValue; start = Stopwatch.GetTimestamp(); }
        internal void End(string label, StringBuilder report)
        {
            long end = Stopwatch.GetTimestamp(), allocated = bytes.CurrentValue - initialBytes;
            events.Stop(); Events = events.Count;
            if (Events >= events.Capacity || allocated < 0) throw new InvalidOperationException("Counter overflow/frame boundary");
            report.AppendLine(label + " ms=" + ((end - start) * 1000.0 / Stopwatch.Frequency).ToString("F4", CultureInfo.InvariantCulture) + " bytes=" + allocated + " allocEvents=" + Events);
        }
        public void Dispose() { events.Dispose(); bytes.Dispose(); }
    }
}
