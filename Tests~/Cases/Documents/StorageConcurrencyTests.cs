using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using DCFApixels.WhimTex.Storage;
using Registration = DCFApixels.WhimTex.Storage.Storage;
using WhimTex.Tests;
using static WhimTex.Tests.StorageContractTestAccess;

public static class StorageConcurrencyTests
{
    public struct Four { public float X,Y,Z,W; }
    public struct Value : ITransferable, IStorageExtensible
    {
        public Four A;
        public ExtensionData Storage { get; set; }
        public void Transfer(ReadWriter rw)
        { while(rw.Next())switch(rw.FieldID){case 0:rw.Field(ref A, "value");break;default:rw.EndWrite();break;} }
    }
    static void Transfer(ReadWriter rw,ref Four v)=>rw.Components(ref v.X,ref v.Y,ref v.Z,ref v.W);
    static readonly RecordSchema<Value> Schema = StorageContractTestAccess.Schema<Value>("test.storage-gate",v=>default,
        new[]{Layout(1,1,Key(0,"value"))});
    static StorageSerializer Serializer()=>new StorageSerializer(new StorageRegistry().Seal());
    static Value Example => new Value{A=new Four{X=1,Y=-2,Z=.125f,W=4}};
    static void Roundtrip(bool json)
    {
        var serializer=Serializer();var value=Example;Value result;
        if(json)
        {using var output=new StringWriter();serializer.WriteJson(output,ref value,Schema);using var input=new StringReader(output.ToString());result=serializer.ReadJson(input,Schema);}
        else
        {using var stream=new MemoryStream();serializer.WriteBinary(stream,ref value,Schema);stream.Position=0;result=serializer.ReadBinary(stream,Schema);}
        if(result.A.X!=1||result.A.Y!=-2||result.A.Z!=.125f||result.A.W!=4)throw new InvalidOperationException("Mixed or damaged handler result");
    }
    static void ExpectFailure(TestContext t,Action action,string fragment)
    {try{action();}catch(Exception e){t.True(e.Message.Contains(fragment),"Expected "+fragment+", got "+e);return;}t.True(false,"Expected failure: "+fragment);}

    public static string Run()=>TestContext.Run("Atomic storage admission and registration exclusion",t=>
    {
        Registration.RegisterValueAdapter<Four>(StorageLayouts.Float4,Transfer);
        try
        {
            WaitingOperations(t,false);
            WaitingOperations(t,true);
            // An ordinary serializer created by a user callback cannot borrow the internal probe exemption.
            int rejected=0;
            Registration.RegisterValueAdapter<Four>(StorageLayouts.Float4,(ReadWriter rw,ref Four v)=>
            {
                try{Roundtrip(false);}
                catch(InvalidOperationException e) when(e.Message.Contains("registration")){Interlocked.Increment(ref rejected);}
                Transfer(rw,ref v);
            },true);
            t.True(rejected>0,"reentrant public IO rejected rather than deadlocking");
            Registration.RegisterValueAdapter<Four>(StorageLayouts.Float4,Transfer,true);
            t.Equal(0,StorageContractTestAccess.ActiveStreams,"probe exceptions leave no active operation");
            ParallelOperations(t);
            var s=Serializer();var value=Example;
            using(var broken=new BrokenOutput())ExpectFailure(t,()=>s.WriteBinary(broken,ref value,Schema),"test output failure");
            t.Equal(0,StorageContractTestAccess.ActiveStreams,"failed write releases admission");
            using(var input=new MemoryStream(new byte[]{87,84,82}))ExpectFailure(t,()=>s.ReadBinary(input,Schema),"Truncated");
            t.Equal(0,StorageContractTestAccess.ActiveStreams,"failed read releases admission");
            Roundtrip(false);Roundtrip(true);
        }
        finally{Registration.UnregisterValueAdapter<Four>();}
        t.Equal(0,StorageContractTestAccess.ActiveStreams,"all operation leases released");
    });
    static void WaitingOperations(TestContext t,bool fail)
    {
        using var entered=new ManualResetEventSlim();using var release=new ManualResetEventSlim();
        using var binaryStarted=new ManualResetEventSlim();using var binaryDone=new ManualResetEventSlim();
        using var jsonStarted=new ManualResetEventSlim();using var jsonDone=new ManualResetEventSlim();
        int blocked=0;Exception registrationError=null;Task binary=null,json=null;
        var registration=Task.Run(()=>
        {
            try{Registration.RegisterValueAdapter<Four>(StorageLayouts.Float4,(ReadWriter rw,ref Four v)=>
            {
                if(Interlocked.Exchange(ref blocked,1)==0){entered.Set();if(!release.Wait(5000))throw new TimeoutException("probe release");}
                if(fail)throw new InvalidOperationException("controlled probe failure");
                Transfer(rw,ref v);
            },true);}
            catch(Exception e){registrationError=e;}
        });
        try
        {
            t.True(entered.Wait(5000),"candidate owns exclusive registration");
            t.Equal(0,StorageContractTestAccess.ActiveStreams,"private probes do not expose a negative active count");
            binary=Task.Run(()=>{binaryStarted.Set();Roundtrip(false);binaryDone.Set();});
            json=Task.Run(()=>{jsonStarted.Set();Roundtrip(true);jsonDone.Set();});
            t.True(binaryStarted.Wait(5000)&&jsonStarted.Wait(5000),"ordinary operations started");
            t.True(!binaryDone.Wait(30)&&!jsonDone.Wait(30),"ordinary IO waits for candidate validation");
        }
        finally
        {
            release.Set();t.True(registration.Wait(5000),"registration released");
            if(binary!=null)t.True(binary.Wait(5000),"waiting binary resumed");
            if(json!=null)t.True(json.Wait(5000),"waiting JSON resumed");
        }
        t.True(fail?registrationError!=null&&registrationError.Message.Contains("controlled probe failure"):registrationError==null,
            "registration outcome: "+registrationError);
        t.Equal(0,StorageContractTestAccess.ActiveStreams,"waiting operations released admission");
    }
    static void ParallelOperations(TestContext t)
    {
        using var start=new ManualResetEventSlim();var jobs=new Task[5];int accepted=0,refused=0;
        for(int worker=0;worker<4;worker++)
        {
            int number=worker;
            jobs[worker]=Task.Run(()=>{start.Wait();for(int i=0;i<250;i++)Roundtrip((number&1)!=0);});
        }
        jobs[4]=Task.Run(()=>
        {
            start.Wait();
            for(int i=0;i<32;i++)
            {
                try{Registration.RegisterValueAdapter<Four>(StorageLayouts.Float4,Transfer,true);accepted++;}
                catch(InvalidOperationException e) when(e.Message.Contains("while a stream")){refused++;}
                Thread.Yield();
            }
        });
        start.Set();t.True(Task.WaitAll(jobs,15000),"parallel IO and registrations completed");
        t.Equal(32,accepted+refused,"every racing registration resolved");
        t.Equal(0,StorageContractTestAccess.ActiveStreams,"parallel operation counter balanced");
    }
    sealed class BrokenOutput:MemoryStream
    {public override void Write(byte[] b,int offset,int count)=>throw new IOException("test output failure");}
}
