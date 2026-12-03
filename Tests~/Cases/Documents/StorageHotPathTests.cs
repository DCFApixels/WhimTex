using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using DCFApixels.WhimTex.Storage;
using UnityEngine;
using Unity.Profiling;
using WhimTex.Tests;
using static WhimTex.Tests.StorageContractTestAccess;

// Warm throughput only. Cold initialization is deliberately a separate deferred task.
public static class StorageHotPathTests
{
    public struct Numbers : ITransferable
    {
        public float A; public int B; public ulong C; public Color D; public Vector3Int E; public Matrix4x4 F;
        public ExtensionData Storage { get; set; }
        public void Transfer(ReadWriter rw)
        {
            while (rw.Next()) switch (rw.FieldID)
            {
                case 0: rw.Field(ref A, "field0"); break;
                case 1: rw.Field(ref B, "field1"); break;
                case 2: rw.Field(ref C, "field2"); break;
                case 3: rw.Field(ref D, "field3"); break;
                case 4: rw.Field(ref E, "field4"); break;
                case 5: rw.Field(ref F, "field5"); break;
                default: rw.EndWrite(); break;
            }
        }
    }
    public struct Packed : ITransferable
    {
        public float[] Values;
        public ExtensionData Storage { get; set; }
        public void Transfer(ReadWriter rw)
        { while (rw.Next()) switch (rw.FieldID) { case 0: rw.Field(ref Values, "field0"); break; default: rw.EndWrite(); break; } }
    }
    static RecordSchema<T> Schema<T>(int count) where T : ITransferable
    {
        var keys = new object[count]; for (int i=0;i<count;i++) keys[i]=Key(i,"field"+i);
        return StorageContractTestAccess.Schema<T>("test.hot-path", version=>default, new[]{Layout(1,1,keys)});
    }
    public static string Run() => TestContext.Run("Warm binary throughput and allocation events", t =>
    {
        var report=new StringBuilder();
        using var allocations = new ProfilerRecorder(ProfilerCategory.Internal,"GC.Alloc",8192,
            ProfilerRecorderOptions.CollectOnlyOnCurrentThread);
        t.True(allocations.Valid,"GC allocation recorder available");
        allocations.Start(); GC.KeepAlive(new byte[777]); allocations.Stop();
        t.True(allocations.Count>0,"allocation recorder observes a deliberate allocation");
        Measure(t,report,allocations,"numbers",new Numbers{A=-123.625f,B=int.MinValue,C=ulong.MaxValue,
            D=new Color(-1,2,3,.25f),E=new Vector3Int(2,-3,4),F=Matrix4x4.identity},Schema<Numbers>(6),50000,false);
        var packed=new Packed{Values=new float[4096]};
        for(int i=0;i<packed.Values.Length;i++)packed.Values[i]=i*.125f-17;
        Measure(t,report,allocations,"packed16KiB",packed,Schema<Packed>(1),1000,true);
        report.AppendLine("unity="+Application.unityVersion+"; warm loops; caller-owned memory streams; no file IO in timings");
        Directory.CreateDirectory("Temp/WhimTex/StreamingStorage");
        File.WriteAllText("Temp/WhimTex/StreamingStorage/hot-path-current.txt",report.ToString());
    });
    static void Measure<T>(TestContext t,StringBuilder report,ProfilerRecorder allocations,string label,T value,
        RecordSchema<T> schema,int iterations,bool readAllocates) where T:ITransferable
    {
        var serializer=new StorageSerializer(new StorageRegistry().Register(schema).Seal());
        using var output=new MemoryStream(32768); serializer.WriteBinary(output,ref value,schema);
        var expected=output.ToArray(); using var input=new MemoryStream(expected,false);
        T restored=default;
        for(int i=0;i<1000;i++)
        {output.Position=0;serializer.WriteBinary(output,ref value,schema);input.Position=0;restored=serializer.ReadBinary(input,schema);}
        for(int batch=0;batch<7;batch++)
        {
            // Alternate ordering, keeping the same order for all implementation variants.
            for(int phase=0;phase<2;phase++)
            {
                bool reading=((batch+phase)&1)!=0;
                allocations.Reset();allocations.Start();long start=Stopwatch.GetTimestamp();
                if(reading) for(int i=0;i<iterations;i++){input.Position=0;restored=serializer.ReadBinary(input,schema);}
                else for(int i=0;i<iterations;i++){output.Position=0;serializer.WriteBinary(output,ref value,schema);}
                long elapsed=Stopwatch.GetTimestamp()-start;allocations.Stop();int events=allocations.Count;
                t.True(events<allocations.Capacity,"allocation event buffer did not overflow");
                if(!reading||!readAllocates)t.Equal(0,events,"reused operation allocations");
                else t.Equal(iterations,events,"one result array allocation per read");
                report.AppendLine(label+" batch="+batch+" "+(reading?"read":"write")+" count="+iterations+
                    " ms="+(elapsed*1000.0/Stopwatch.Frequency).ToString("F4",System.Globalization.CultureInfo.InvariantCulture)+" allocEvents="+events);
            }
        }
        output.Position=0;serializer.WriteBinary(output,ref restored,schema);
        t.Equal(Convert.ToBase64String(expected),Convert.ToBase64String(output.ToArray()),"roundtrip exact bytes");
        report.AppendLine(label+" payloadBytes="+expected.Length);
    }
}
