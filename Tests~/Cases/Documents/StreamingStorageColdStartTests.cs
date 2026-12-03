using System;
using System.IO;
using System.Text;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using DCFApixels.WhimTex.Storage;
using UnityEngine;
using Unity.Collections;
using Unity.Profiling;
using WhimTex.Tests;
using static WhimTex.Tests.StorageContractTestAccess;

// Diagnostic only. Run one scenario immediately after a normal domain reload.
// No serializer warmup precedes the first write. Meter calibration touches no storage code.
public static class StreamingStorageColdStartTests
{
    static Meter active;
    static readonly long[] marks = new long[9];
    static readonly int[] jitMarks = new int[9];
    static void Mark(int index)
    { if (active != null) { marks[index] = Stopwatch.GetTimestamp(); jitMarks[index] = active.JitCount; } }

    public struct Empty : ITransferable, IStorageExtensible
    {
        public ExtensionData Storage { get; set; }
        public void Transfer(ReadWriter rw) { while (rw.Next()) rw.EndWrite(); }
    }
    public struct Scalar : ITransferable, IStorageExtensible
    {
        public ExtensionData Storage { get; set; }
        public float Number;
        public void Transfer(ReadWriter rw)
        { while (rw.Next()) switch (rw.FieldID) { case 0: rw.Field(ref Number, "field0"); break; default: rw.EndWrite(); break; } }
    }
    public struct Numbers : ITransferable, IStorageExtensible
    {
        public ExtensionData Storage { get; set; }
        public float Number; public int Signed; public ulong Wide;
        public Color Color; public Vector3Int Integer; public Matrix4x4 Matrix;
        public void Transfer(ReadWriter rw)
        {
            Mark(0);
            while (rw.Next()) switch (rw.FieldID)
            {
                case 0: Mark(1); rw.Field(ref Number, "field0"); Mark(2); break;
                case 1: rw.Field(ref Signed, "field1"); Mark(3); break;
                case 2: rw.Field(ref Wide, "field2"); Mark(4); break;
                case 3: rw.Field(ref Color, "field3"); Mark(5); break;
                case 4: rw.Field(ref Integer, "field4"); Mark(6); break;
                case 5: rw.Field(ref Matrix, "field5"); Mark(7); break;
                default: rw.EndWrite(); break;
            }
            Mark(8);
        }
    }
    public static string RunEmpty() => Run("empty", default(Empty), 0);
    public static string RunScalar() => Run("scalar", new Scalar { Number = -123.625f }, 1);
    public static string RunNumbers() => Run("numbers", new Numbers
    {
        Number = -123.625f, Signed = int.MinValue, Wide = ulong.MaxValue,
        Color = new Color(-1, 2, 3, .25f), Integer = new Vector3Int(2, -3, 4), Matrix = Matrix4x4.identity
    }, 6);

    [MethodImpl(MethodImplOptions.NoInlining)]
    static RecordSchema<T> Schema<T>(int fields)
    {
        var keys = new object[fields];
        for (int i = 0; i < fields; i++) keys[i] = Key(i, "field" + i);
        return StorageContractTestAccess.Schema<T>("test.numbers", version => default, new[] { Layout(1, 1, keys) });
    }
    static string Run<T>(string name, T value, int fields)
        => TestContext.Run("Cold storage phases and allocator ownership", c =>
    {
        using var meter = new Meter();
        var report = new StringBuilder();
        var output = new MemoryStream(32768);
        var watch = new Stopwatch(); watch.Start(); watch.Stop(); watch.Reset();
        active = meter; Mark(0); active = null;
        // Compile/initialize only the instrumentation before measuring storage.
        meter.Begin(); meter.End("calibrate", report);
        report.Clear(); meter.Begin(); meter.End("empty-measurement", report);
        meter.Begin(); var schema = Schema<T>(fields);
        var registry = new StorageRegistry().Register(schema).Seal();
        meter.End("schema-and-registry", report);
        meter.Begin(); var serializer = new StorageSerializer(registry);
        meter.End("first-constructor", report);
        try
        {
            active = fields == 6 ? meter : null;
            meter.Begin(); serializer.WriteBinary(output, ref value, schema);
            meter.End("first-write", report);
            if (fields == 6)
            {
                string[] labels = {"next-first","float-field","int-field-and-next","ulong-field-and-next", "color-field-and-next", "int3-field-and-next", "matrix-field-and-next", "end-and-next"};
                for (int i = 1; i < marks.Length; i++)
                    report.AppendLine(labels[i-1]+" ms="+Ms(marks[i]-marks[i-1])+" jitMs="+meter.JitMs(jitMarks[i-1],jitMarks[i])+" jitEvents="+(jitMarks[i]-jitMarks[i-1]));
            }
        }
        finally { active = null; }
        byte[] expected = output.ToArray();
        output.Position = 0;
        meter.Begin(); serializer.WriteBinary(output, ref value, schema); meter.End("second-write", report);
        using var input = new MemoryStream(expected, false);
        meter.Begin(); var reader = new StorageSerializer(registry); meter.End("second-constructor", report);
        meter.Begin(); var restored = reader.ReadBinary(input, schema); meter.End("first-read-after-write", report);
        input.Position = 0;
        meter.Begin(); restored = reader.ReadBinary(input, schema); meter.End("second-read", report);
        output.Position = 0; serializer.WriteBinary(output, ref restored, schema);
        c.Equal(Convert.ToBase64String(expected), Convert.ToBase64String(output.ToArray()), "read/write exact result");
        meter.Begin();
        for (int i = 0; i < 1000; i++) GC.KeepAlive(new StorageSerializer(registry));
        meter.End("1000-new-sessions", report);
        for(int batch=0;batch<5;batch++)
        {
            string suffix=batch==0?"":"-"+batch;
            string writeLabel="20000-reused-writes"+suffix, readLabel="20000-reused-reads"+suffix;
            meter.Begin();
            for (int i = 0; i < 20000; i++) { output.Position = 0; serializer.WriteBinary(output, ref value, schema); }
            meter.End(writeLabel, report);
            c.Equal(0, meter.Events, "reused numeric writes allocate zero");
            meter.Begin();
            for (int i = 0; i < 20000; i++) { input.Position = 0; restored = reader.ReadBinary(input, schema); }
            meter.End(readLabel, report);
            c.Equal(0, meter.Events, "reused numeric reads allocate zero");
        }
        meter.Begin();
        for (int i = 0; i < 200; i++) GC.KeepAlive(new StorageRegistry().Register(Schema<T>(fields)).Seal());
        meter.End("200-schema-registries", report);
        output.Dispose();
        report.AppendLine("payloadBytes="+expected.Length+" unity="+Application.unityVersion);
        report.AppendLine("A registered Mono.JIT marker can return no samples without an active CPU capture. Zero jitEvents is unavailable attribution, not proof of zero compilation. No Profiler setting is changed.");
        Directory.CreateDirectory("Temp/WhimTex/StreamingStorage");
        File.WriteAllText("Temp/WhimTex/StreamingStorage/cold-phases-"+name+".txt",report.ToString());
    });

    public static string RunReadFirst() => TestContext.Run("Cold binary read with no prior write", c =>
    {
        var value = new Numbers { Number=-123.625f, Signed=int.MinValue, Wide=ulong.MaxValue,
            Color=new Color(-1,2,3,.25f),Integer=new Vector3Int(2,-3,4),Matrix=Matrix4x4.identity };
        byte[] expected = GoldenNumbers(value);
        using var input = new MemoryStream(expected,false);
        using var meter = new Meter();var report=new StringBuilder();
        meter.Begin();meter.End("calibrate",report);report.Clear();
        meter.Begin();var schema=Schema<Numbers>(6);var registry=new StorageRegistry().Register(schema).Seal();
        meter.End("schema-and-registry",report);
        meter.Begin();var serializer=new StorageSerializer(registry);meter.End("first-constructor",report);
        meter.Begin();var restored=serializer.ReadBinary(input,schema);meter.End("first-read-no-write",report);
        c.Equal(Convert.ToBase64String(expected),Convert.ToBase64String(GoldenNumbers(restored)),"independent binary read oracle");
        meter.Begin();
        for(int i=0;i<20000;i++){input.Position=0;restored=serializer.ReadBinary(input,schema);}
        meter.End("20000-reused-reads",report);
        c.Equal(0,meter.Events,"known record reads allocate zero");
        report.AppendLine("No module write or read precedes first-read-no-write. Zero Mono.JIT samples are unavailable attribution, not zero compilation.");
        Directory.CreateDirectory("Temp/WhimTex/StreamingStorage");
        File.WriteAllText("Temp/WhimTex/StreamingStorage/cold-phases-read.txt",report.ToString());
    });
    static byte[] GoldenNumbers(Numbers value)
    {
        using var stream=new MemoryStream();using var w=new BinaryWriter(stream,Encoding.UTF8,true);
        w.Write(new byte[]{87,84,82,87,2,12});w.Write(Encoding.UTF8.GetBytes("test.numbers"));w.Write(new byte[]{1,1});
        w.Write((byte)39);w.Write(value.Number);w.Write((byte)67);w.Write(value.Signed);w.Write((byte)102);w.Write(value.Wide);
        w.Write(new byte[]{141,1});for(int i=0;i<4;i++)w.Write(value.Color[i]);
        w.Write(new byte[]{175,1});for(int i=0;i<3;i++)w.Write(value.Integer[i]);
        w.Write(new byte[]{208,1});for(int r=0;r<4;r++)for(int col=0;col<4;col++)w.Write(value.Matrix[r,col]);
        w.Write((byte)0);return stream.ToArray();
    }

    public static string RunBuffers() => TestContext.Run("Managed/native buffer allocation costs", c =>
    {
        using var meter = new Meter(); var report = new StringBuilder();
        meter.Begin(); meter.End("calibrate", report); report.Clear();
        meter.Begin(); var a = new byte[16384]; var b = new byte[1024];
        meter.End("first-managed-buffers",report);
        c.Equal(2,meter.Events,"managed buffer allocation count"); GC.KeepAlive(a); GC.KeepAlive(b);
        NativeArray<byte> na=default, nb=default;
        try
        {
            meter.Begin(); na=new NativeArray<byte>(16384,Allocator.Persistent); nb=new NativeArray<byte>(1024,Allocator.Persistent);
            meter.End("first-native-buffers-clear",report);
            c.True(na.IsCreated && nb.IsCreated && na[0]==0 && nb[0]==0,"native buffers created and cleared");
            meter.Begin(); na.Dispose(); nb.Dispose(); meter.End("first-native-dispose",report);
        }
        finally { if(na.IsCreated)na.Dispose(); if(nb.IsCreated)nb.Dispose(); }
        meter.Begin();
        for(int i=0;i<1000;i++){GC.KeepAlive(new byte[16384]); GC.KeepAlive(new byte[1024]);}
        meter.End("1000-managed-buffer-pairs",report);
        meter.Begin();
        for(int i=0;i<1000;i++)
        {
            using var x=new NativeArray<byte>(16384,Allocator.Persistent);
            using var y=new NativeArray<byte>(1024,Allocator.Persistent);
        }
        meter.End("1000-native-clear-pairs-with-dispose",report);
        meter.Begin();
        for(int i=0;i<1000;i++)
        {
            using var x=new NativeArray<byte>(16384,Allocator.Persistent,NativeArrayOptions.UninitializedMemory);
            using var y=new NativeArray<byte>(1024,Allocator.Persistent,NativeArrayOptions.UninitializedMemory);
        }
        meter.End("1000-native-uninitialized-pairs-with-dispose",report);
        report.AppendLine("nativePayloadBytesPerPair=17408 leakDetection="+NativeLeakDetection.Mode+" unity="+Application.unityVersion);
        report.AppendLine("First native calls follow domain reload, but Editor startup may already use NativeArray<byte>. Native allocation is not serializer IO; no Stream adapter or destination copies are included. Zero jitEvents does not establish zero JIT.");
        Directory.CreateDirectory("Temp/WhimTex/StreamingStorage");
        File.WriteAllText("Temp/WhimTex/StreamingStorage/cold-phases-buffers.txt",report.ToString());
    });

    static double Ms(long ticks) => ticks * (1000.0/Stopwatch.Frequency);
    sealed class Meter : IDisposable
    {
        ProfilerRecorder jit, allocations, bytes;
        long start, initialBytes;
        public int Events { get; private set; }
        public int JitCount => jit.Count;
        public Meter()
        {
            jit=new ProfilerRecorder(new ProfilerCategory("Loading"),"Mono.JIT",8192,ProfilerRecorderOptions.CollectOnlyOnCurrentThread);
            allocations=new ProfilerRecorder(ProfilerCategory.Internal,"GC.Alloc",65536,ProfilerRecorderOptions.CollectOnlyOnCurrentThread);
            bytes=ProfilerRecorder.StartNew(ProfilerCategory.Memory,"GC Allocated In Frame",1);
            if(!jit.Valid||!allocations.Valid||!bytes.Valid)throw new IOException("Required recorder unavailable.");
        }
        public void Begin()
        {
            allocations.Reset();jit.Reset();allocations.Start();jit.Start();
            initialBytes=bytes.CurrentValue;start=Stopwatch.GetTimestamp();
        }
        public void End(string label,StringBuilder report)
        {
            long end=Stopwatch.GetTimestamp(), delta=bytes.CurrentValue-initialBytes;
            jit.Stop();allocations.Stop();Events=allocations.Count;
            if(jit.Count>=jit.Capacity||allocations.Count>=allocations.Capacity||delta<0)throw new IOException("Recorder overflow or frame boundary.");
            report.AppendLine(label+" ms="+Ms(end-start)+" jitMs="+JitMs(0,jit.Count)+" jitEvents="+jit.Count+" bytes="+delta+" allocEvents="+Events);
        }
        public double JitMs(int first,int end)
        { long ns=0;for(int i=first;i<end;i++)ns+=jit.GetSample(i).Value;return ns/1000000.0; }
        public void Dispose(){jit.Dispose();allocations.Dispose();bytes.Dispose();}
    }
}
