using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using DCFApixels.WhimTex.Storage;
using Registration = DCFApixels.WhimTex.Storage.Storage;
using UnityEngine;
using Unity.Collections;
using WhimTex.Tests;

public static class StorageLayoutTests
{
    public struct Four { public float X,Y,Z,W; }
    public struct Pair { public float X,Y; }
    public enum Choice { First, Second }
    static void ChoiceTransfer(ReadWriter rw, ref Choice v)
    { int raw=(int)v; rw.Scalar(ref raw); if(rw.IsReading)v=(Choice)raw; }
    [StructLayout(LayoutKind.Sequential, Pack=1)]
    public struct Bits { public uint A; public float B; public ulong C; }
    static void FourTransfer(ReadWriter rw,ref Four v) => rw.Components(ref v.X,ref v.Y,ref v.Z,ref v.W);
    static void PairTransfer(ReadWriter rw,ref Pair v) => rw.Components(ref v.X,ref v.Y);
    static void ColorTransfer(ReadWriter rw,ref Color v) => rw.Components(ref v.r,ref v.g,ref v.b,ref v.a);
    static void RawTransfer(ReadWriter rw,ref Bits v) => rw.Raw(ref v);
    static Four Example => new Four {X=1,Y=-2,Z=.125f,W=BitConverter.Int32BitsToSingle(unchecked((int)0x80000000))};
    [StorageRecord("test.layout-owner")]
    public sealed class Owner : AttributedStorageObject
    {
        [StorageField(0,"value")] public Four Value;
        [StorageField(1,"array")] public Four[] Array;
        [StorageField(2,"map")] public Dictionary<string,Four> Map;
        [StorageField(3,"matrix")] public Four[,] Matrix;
        [StorageField(4,"native")] public NativeArray<Four> Native;
        [StorageField(5,"json",Encoding=StorageFieldEncoding.Json)] public Four JsonValue;
        [StorageField(6,"choice")] public Choice Choice;
        [StorageField(7,"choices")] public Choice[] Choices;
    }
    public sealed class RawOwner : StorageObject
    {
        public Bits Value;
        public override void Transfer(ReadWriter rw)
        { while(rw.Next())switch(rw.FieldID){case 0:rw.Raw(ref Value);break;default:rw.EndWrite();break;} }
    }
    public sealed class Future : StorageObject
    {
        public float Number;public Four Extra; public bool Include=true;
        public override void Transfer(ReadWriter rw)
        {while(rw.Next())switch(rw.FieldID){case 0:rw.Field(ref Number, "number");break;case 1:if(Include)rw.Field(ref Extra, "extra");break;default:rw.EndWrite();break;} }
    }
    public sealed class SharedChild : StorageObject
    {
        public int Number;
        public override void Transfer(ReadWriter rw)
        {while(rw.Next())switch(rw.FieldID){case 0:rw.Field(ref Number, "number");break;default:rw.EndWrite();break;}}
    }
    public sealed class SharedParent : StorageObject
    {
        public SharedChild Child;
        public override void Transfer(ReadWriter rw)
        {while(rw.Next())switch(rw.FieldID){case 0:rw.Field(ref Child, "child");break;default:rw.EndWrite();break;}}
    }
    public sealed class SpanOwner : StorageObject
    {
        public static byte[] Destination;
        public override void Transfer(ReadWriter rw)
        {while(rw.Next())switch(rw.FieldID){case 0:rw.Raw(Destination.AsSpan());break;default:rw.EndWrite();break;}}
    }
    static RecordSchema<Future> FutureSchema(bool full) => new RecordSchema<Future>("test.layout-future",v=>new Future{Include=full},
        new[]{new RecordLayout(full?2:1,1,full?new[]{new FieldKey(0,"number"),new FieldKey(1,"extra")}:new[]{new FieldKey(0,"number")})});
    static readonly RecordSchema<RawOwner> RawSchema = new RecordSchema<RawOwner>("test.layout-raw",v=>new RawOwner(),new[]{new RecordLayout(1,1,new FieldKey(0,"raw"))});
    static byte[] Write<T>(StorageSerializer s,T v,RecordSchema<T> schema)where T:ITransferable
    {using var o=new MemoryStream();s.WriteBinary(o,ref v,schema);return o.ToArray();}
    static T Read<T>(StorageSerializer s,byte[] data,RecordSchema<T> schema)where T:ITransferable
    {using var i=new MemoryStream(data,false);return s.ReadBinary(i,schema);}
    static string Json<T>(StorageSerializer s,T v,RecordSchema<T> schema)where T:ITransferable
    {using var o=new StringWriter(System.Globalization.CultureInfo.InvariantCulture);s.WriteJson(o,ref v,schema);return o.ToString();}
    static void Equal(TestContext t,Four a,Four b,string name)
    {t.Equal(BitConverter.SingleToInt32Bits(a.X),BitConverter.SingleToInt32Bits(b.X),name+" X");t.Equal(BitConverter.SingleToInt32Bits(a.Y),BitConverter.SingleToInt32Bits(b.Y),name+" Y");t.Equal(BitConverter.SingleToInt32Bits(a.Z),BitConverter.SingleToInt32Bits(b.Z),name+" Z");t.Equal(BitConverter.SingleToInt32Bits(a.W),BitConverter.SingleToInt32Bits(b.W),name+" W");}
    static void Fails(TestContext t,Action action,string fragment)
    {try{action();}catch(Exception e){t.True(e.Message.Contains(fragment),"expected "+fragment+", got "+e);return;}t.True(false,"expected failure: "+fragment);}
    static void Same(TestContext t,byte[] a,byte[] b,string message)=>t.Equal(Convert.ToBase64String(a),Convert.ToBase64String(b),message);

    public static string Roundtrip()=>TestContext.Run("StorageLayout fields, collections, binary v2 and raw bytes",t=>
    {
        Registration.RegisterValueAdapter<Four>(StorageLayouts.Float4,FourTransfer);
        Registration.RegisterValueAdapter<Choice>(new StorageLayout(70004,StorageLayouts.Int32),ChoiceTransfer,true);
        try
        {
            var registry=new StorageRegistry().RegisterAttributed<Owner>().Seal();var schema=registry.Get<Owner>();var s=new StorageSerializer(registry);
            var value=new Owner{Value=Example,Array=new[]{Example},Map=new Dictionary<string,Four>{{"x",Example}},Matrix=new Four[,]{{Example}},Native=new NativeArray<Four>(1,Allocator.Persistent)};
            value.Native[0]=Example;value.JsonValue=Example;value.Choice=Choice.Second;value.Choices=new[]{Choice.Second};Owner b=null,j=null;
            try
            {
                byte[] bytes=Write(s,value,schema);t.Equal((byte)2,bytes[4],"encoding v2");b=Read(s,bytes,schema);
                Equal(t,value.Value,b.Value,"field");Equal(t,value.Array[0],b.Array[0],"array");Equal(t,value.Map["x"],b.Map["x"],"dictionary");Equal(t,value.Matrix[0,0],b.Matrix[0,0],"rectangular");Equal(t,value.Native[0],b.Native[0],"native");
                Equal(t,value.JsonValue,b.JsonValue,"embedded JSON value adapter");
                t.Equal(Choice.Second,b.Choice,"enum override");t.Equal(Choice.Second,b.Choices[0],"enum collection override");
                t.True(Json(s,value,schema).Contains("\"$layout\":70004"),"enum uses registered layout in attributed fields");
                using var text=new StringReader(Json(s,value,schema));j=s.ReadJson(text,schema);Equal(t,value.Value,j.Value,"json");
                Same(t,bytes,Write(s,j,schema),"JSON preserves Float4 bits");
                byte[] old=(byte[])bytes.Clone();old[4]=1;Fails(t,()=>Read(s,old,schema),"Unknown storage encoding");
            }
            finally{value.Native.Dispose();if(b?.Native.IsCreated==true)b.Native.Dispose();if(j?.Native.IsCreated==true)j.Native.Dispose();}
            var raw=new RawOwner{Value=new Bits{A=0x89abcdef,B=BitConverter.Int32BitsToSingle(0x7fc01234),C=ulong.MaxValue}};
            byte[] rawBytes=Write(s,raw,RawSchema);var rawBack=Read(s,rawBytes,RawSchema);
            t.Equal(raw.Value.A,rawBack.Value.A,"raw uint");t.Equal(BitConverter.SingleToInt32Bits(raw.Value.B),BitConverter.SingleToInt32Bits(rawBack.Value.B),"raw NaN");t.Equal(raw.Value.C,rawBack.Value.C,"raw ulong");
            using(var input=new StringReader(Json(s,raw,RawSchema))){rawBack=s.ReadJson(input,RawSchema);Same(t,rawBytes,Write(s,rawBack,RawSchema),"raw Base64");}
            for(int n=rawBytes.Length-16;n<rawBytes.Length;n++){var truncated=new byte[n];System.Array.Copy(rawBytes,truncated,n);Fails(t,()=>Read(s,truncated,RawSchema),"Truncated");}
            var spanSchema=new RecordSchema<SpanOwner>("test.layout-span",v=>new SpanOwner(),new[]{new RecordLayout(1,1,new FieldKey(0,"raw"))});
            SpanOwner.Destination=new byte[300];for(int i=0;i<300;i++)SpanOwner.Destination[i]=(byte)i;
            var spanBytes=Write(s,new SpanOwner(),spanSchema);SpanOwner.Destination=new byte[300];var cutSpan=new byte[spanBytes.Length-30];System.Array.Copy(spanBytes,cutSpan,cutSpan.Length);
            Fails(t,()=>Read(s,cutSpan,spanSchema),"Truncated");foreach(byte item in SpanOwner.Destination)t.Equal((byte)0,item,"failed raw span read stays atomic");
            Read(s,spanBytes,spanSchema);for(int i=0;i<300;i++)t.Equal((byte)i,SpanOwner.Destination[i],"raw span contents");SpanOwner.Destination=null;
        }
        finally{Registration.UnregisterValueAdapter<Four>();Registration.UnregisterValueAdapter<Choice>();}
    });

    public static string Preservation()=>TestContext.Run("Extended layout IDs, unknown payloads, migrations and copies",t=>
    {
        var layout=StorageLayout.Float32Components(70001,4);Registration.RegisterValueAdapter<Four>(layout,FourTransfer);
        try
        {
            var s=new StorageSerializer(new StorageRegistry().Seal());var newer=FutureSchema(true);var older=FutureSchema(false);
            var source=new Future{Number=17,Extra=Example};byte[] bytes=Write(s,source,newer);
            var old=Read(s,bytes,older);t.True(old.Storage!=null&&old.Storage.UnknownFieldCount==1,"unknown extended field");
            Same(t,bytes,Write(s,old,older),"new-old-new exact bytes");old.Storage=old.Storage.Clone();old.Number=42;
            var restored=Read(s,Write(s,old,older),newer);t.Equal(42f,restored.Number,"known edit");Equal(t,Example,restored.Extra,"unknown retained");
            string json=Json(s,source,newer);t.True(json.Contains("\"$layout\":70001"),"explicit JSON layout ID");
            using(var text=new StringReader(json)){old=s.ReadJson(text,older);}
            using(var text=new StringReader(Json(s,old,older))){restored=s.ReadJson(text,newer);Equal(t,Example,restored.Extra,"unknown JSON");}
            var migrated=new RecordSchema<Future>("test.layout-future",v=>new Future{Include=true},new[]{new RecordLayout(2,1,new FieldKey(0,"number"),new FieldKey(1,"extra"))},
                afterRead:(ref Future v,int version)=>v.Number+=1);
            restored=Read(s,bytes,migrated);t.Equal(18f,restored.Number,"migration callback");Equal(t,Example,restored.Extra,"migration value");
            for(int n=bytes.Length-17;n<bytes.Length;n++){var cut=new byte[n];System.Array.Copy(bytes,cut,n);Fails(t,()=>Read(s,cut,older),"Truncated");}
            Registration.UnregisterValueAdapter<Four>();old=Read(s,bytes,older);Same(t,bytes,Write(s,old,older),"no handler needed to preserve unknown layout");
            Registration.RegisterValueAdapter<Four>(layout,FourTransfer);restored=Read(s,Write(s,old,older),newer);Equal(t,Example,restored.Extra,"handler restored");
            Registration.RegisterValueAdapter<Four>(StorageLayout.Float32Components(uint.MaxValue,4),FourTransfer,true);
            Equal(t,Example,Read(s,Write(s,source,newer),newer).Extra,"full uint layout ID");
        }
        finally{Registration.UnregisterValueAdapter<Four>();}
        Registration.RegisterValueAdapter<Bits>(StorageLayout.Raw(70002,16),RawTransfer);
        try{t.True(Registration.UnregisterValueAdapter<Bits>(),"fixed raw layout passed binary and JSON probes");}
        finally{Registration.UnregisterValueAdapter<Bits>();}
    });

    public static string RegistrationChecks()=>TestContext.Run("Layout registration probes and active-stream guards",t=>
    {
        var layout=StorageLayout.Float32Components(70001,4);
        Registration.RegisterValueAdapter<Four>(layout,FourTransfer);
        try
        {
            Fails(t,()=>Registration.RegisterValueAdapter<Four>(layout,FourTransfer),"already exists");
            Fails(t,()=>Registration.RegisterValueAdapter<Pair>(StorageLayout.Float32Components(70001,2),PairTransfer),"Conflicting StorageLayout");
            Fails(t,()=>Registration.RegisterValueAdapter<Four>(layout,(ReadWriter rw,ref Four v)=>{if(!rw.IsReading)v.X+=1;FourTransfer(rw,ref v);},true),"probe failed");
            Fails(t,()=>Registration.RegisterValueAdapter<Pair>(StorageLayouts.Float4,PairTransfer),"components do not match");
            Fails(t,()=>Registration.RegisterValueAdapter<Pair>(StorageLayouts.Float2,(ReadWriter rw,ref Pair v)=>{}),"did not transfer");
            var schema=FutureSchema(true);var s=new StorageSerializer(new StorageRegistry().Seal());var value=new Future{Extra=Example};
            Equal(t,Example,Read(s,Write(s,value,schema),schema).Extra,"failed candidate was not published");
            using var entered=new ManualResetEventSlim();using var release=new ManualResetEventSlim();using var output=new BlockingStream(entered,release);
            var task=Task.Run(()=>s.WriteBinary(output,ref value,schema));
            try
            {
                t.True(entered.Wait(5000),"write entered stream");t.True(Registration.ActiveStreams>0,"active count");
                Fails(t,()=>Registration.RegisterValueAdapter<Color>(StorageLayouts.Float4,ColorTransfer,true),"while a stream");
                Fails(t,()=>Registration.UnregisterValueAdapter<Four>(),"while a stream");
            }
            finally{release.Set();t.True(task.Wait(5000),"worker completed");}
            t.Equal(0,Registration.ActiveStreams,"stream lease released");
            Registration.RegisterValueAdapter<Color>(StorageLayouts.Float4,ColorTransfer,true);
            t.True(Registration.UnregisterValueAdapter<Color>(),"override accepted after stream ended");
            Registration.RegisterValueAdapter<Four>(StorageLayouts.Float4,FourTransfer,true);
            Equal(t,Example,Read(s,Write(s,value,schema),schema).Extra,"existing serializer sees replacement");
            Fails(t,()=>Registration.RegisterValueAdapter<Four>(StorageLayouts.Float4,(ReadWriter rw,ref Four v)=>{Registration.UnregisterValueAdapter<Four>();FourTransfer(rw,ref v);},true),"while a stream");
            t.Equal(0,Registration.ActiveStreams,"probe failure releases leases");
            string suffix=Guid.NewGuid().ToString("N");
            var childSchema=new RecordSchema<SharedChild>("test.shared-child-"+suffix,v=>new SharedChild(),new[]{new RecordLayout(1,1,new FieldKey(0,"number"))});
            Registration.RegisterRecord(childSchema);var shared=Registration.CreateSerializer();
            var parentSchema=new RecordSchema<SharedParent>("test.shared-parent-"+suffix,v=>new SharedParent(),new[]{new RecordLayout(1,1,new FieldKey(0,"child"))});
            Registration.RegisterRecord(parentSchema);
            var parent=new SharedParent{Child=new SharedChild{Number=123}};
            t.Equal(123,Read(shared,Write(shared,parent,parentSchema),parentSchema).Child.Number,"shared registry extends existing session");
        }
        finally{Registration.UnregisterValueAdapter<Four>();Registration.UnregisterValueAdapter<Pair>();Registration.UnregisterValueAdapter<Color>();}
    });
    sealed class BlockingStream:MemoryStream
    {
        readonly ManualResetEventSlim entered,release;
        internal BlockingStream(ManualResetEventSlim entered,ManualResetEventSlim release){this.entered=entered;this.release=release;}
        public override void Write(byte[] b,int offset,int count){entered.Set();if(!release.Wait(5000))throw new TimeoutException("Test release");base.Write(b,offset,count);}
    }
}
