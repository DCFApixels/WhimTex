using StorageApi = DCFApixels.WhimTex.Storage.Storage;
using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using DCFApixels.WhimTex.Storage;
using WhimTex.Tests;
using static WhimTex.Tests.StorageContractTestAccess;
using Unity.Profiling;

public static class AttributedStoragePerformanceTests
{
    [StorageRecord("measure.attributes")]
    public sealed class Auto : IStorageExtensible
    {
        public ExtensionData Storage { get; set; }
        [StorageField(0,"a")] public float A=1.25f;
        [StorageField(1,"b")] public int B=42;
        [StorageField(2,"c")] public ulong C=1234567;
    }
    public sealed class Manual : ITransferable, IStorageExtensible
    {
        public ExtensionData Storage { get; set; }
        public float A=1.25f;public int B=42;public ulong C=1234567;
        public void Transfer(ReadWriter rw){while(rw.Next())switch(rw.FieldID){case 0:rw.Field(ref A, "a");break;case 1:rw.Field(ref B, "b");break;case 2:rw.Field(ref C, "c");break;default:rw.EndWrite();break;}}
    }
    static (double ms,long bytes,int allocations) Measure(Meter meter,Action action,int count)
    {
        meter.Start();long start=Stopwatch.GetTimestamp();
        for(int i=0;i<count;i++)action();
        long finish=Stopwatch.GetTimestamp();long bytes=meter.Stop();
        return ((finish-start)*1000d/Stopwatch.Frequency,bytes,meter.Events);
    }
    // GC.Alloc events are thread-local. The frame byte counter can include other threads;
    // its bytes are diagnostic only. This Editor's individual GC.Alloc samples report Value=0.
    sealed class Meter : IDisposable
    {
        ProfilerRecorder events,bytes;
        long initial;
        internal int Events;
        internal Meter()
        {
            events=new ProfilerRecorder(ProfilerCategory.Internal,"GC.Alloc",65536,ProfilerRecorderOptions.CollectOnlyOnCurrentThread);
            bytes=ProfilerRecorder.StartNew(ProfilerCategory.Memory,"GC Allocated In Frame",1);
            if(!events.Valid||!bytes.Valid)throw new IOException("Allocation recorders unavailable.");
        }
        internal void Start(){events.Reset();events.Start();initial=bytes.CurrentValue;}
        internal long Stop(){long delta=bytes.CurrentValue-initial;events.Stop();Events=events.Count;
            if(events.Count>=events.Capacity||delta<0)throw new IOException("Allocation samples overflowed or crossed a frame boundary.");return delta;}
        public void Dispose(){events.Dispose();bytes.Dispose();}
    }
    public static string Run()
    {
        // This script defines fresh record types; no pre-call to Schema<Auto> or its transfer.
        using var meter=new Meter();
        var calibration=Measure(meter,()=>{var a=new byte[4096];var b=new byte[8192];GC.KeepAlive(a);GC.KeepAlive(b);},1);
        bool calibrated=calibration.bytes>=12352 && meter.Events==2;
        RecordSchema<Auto> schema=null;
        var preparation=Measure(meter,()=>schema=StorageApi.Schema<Auto>(),1);
        var registry=new StorageRegistry().Register(schema).Seal();var serializer=new StorageSerializer(registry);
        var value=new Auto();using var stream=new MemoryStream(4096);
        var first=Measure(meter,()=>serializer.WriteBinary(stream,ref value,schema),1);var bytes=stream.ToArray();
        var manualSchema=StorageContractTestAccess.Schema<Manual>("measure.attributes",_=>new Manual(),new[]{Layout(1,1,Key(0,"a"),Key(1,"b"),Key(2,"c"))});
        var manual=new Manual();using var other=new MemoryStream(4096);
        Action write=()=>{stream.Position=0;stream.SetLength(0);serializer.WriteBinary(stream,ref value,schema);};
        Action baseline=()=>{other.Position=0;other.SetLength(0);serializer.WriteBinary(other,ref manual,manualSchema);};
        Action read=()=>{stream.Position=0;serializer.ReadBinary(stream,schema);};
        Action baselineRead=()=>{other.Position=0;serializer.ReadBinary(other,manualSchema);};
        for(int i=0;i<32;i++){write();baseline();read();baselineRead();}
        const int count=10000;
        var autoWrite=Measure(meter,write,count);var manualWrite=Measure(meter,baseline,count);
        var autoRead=Measure(meter,read,count);var manualRead=Measure(meter,baselineRead,count);
        string Format((double ms,long bytes,int allocations) item,int divisor=1)=>string.Format(CultureInfo.InvariantCulture,
            "{0:F4} ms, {1:F1} frame B/op, {2:F1} thread allocations/op",item.ms/divisor,(double)item.bytes/divisor,(double)item.allocations/divisor);
        string message="Fresh-type preparation: "+Format(preparation)+"; first write after preparation: "+Format(first)+
            "; warm auto/manual write: "+Format(autoWrite,count)+" / "+Format(manualWrite,count)+
            "; warm auto/manual read: "+Format(autoRead,count)+" / "+Format(manualRead,count)+
            ". Frame byte totals may include background allocations. Module already loaded; not an Editor/domain cold-start measurement.";
        return TestContext.Run(message,t=>{t.True(calibrated,"allocation meter calibration");t.True(bytes.SequenceEqual(other.ToArray()),"identical bytes");
            t.Equal(0,autoWrite.allocations,"no warm auto write allocations");
            t.Equal(0,manualWrite.allocations,"no warm manual write allocations");
            t.Equal(count,autoRead.allocations,"one returned class allocation per auto read");
            t.Equal(count,manualRead.allocations,"one returned class allocation per manual read");});
    }
}
