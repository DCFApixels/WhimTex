using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using DCFApixels.WhimTex.Storage;
using WhimTex.Tests;
using static WhimTex.Tests.StorageContractTestAccess;

public static class StreamingStorageReliabilityTests
{
    public sealed class Data : ITransferable, IStorageExtensible
    {
        public ExtensionData Storage { get; set; }
        public bool Known;
        public int Number;
        public byte[] Blob;
        public float[] Floats;
        public int[] Ints;
        public Action<ReadWriter> OnTransfer;
        public void Transfer(ReadWriter rw)
        {
            OnTransfer?.Invoke(rw);
            while(rw.Next()) switch(rw.FieldID)
            {
                case 0: if(Known) rw.Field(ref Number, "number"); break;
                case 1: if(Known) rw.Field(ref Blob, "blob"); break;
                case 2: if(Known) rw.Field(ref Floats, "floats"); break;
                case 3: if(Known) rw.Field(ref Ints, "ints"); break;
                default: rw.EndWrite(); break;
            }
        }
    }
    static RecordSchema<Data> Schema(bool known, RecordFactory<Data> factory=null, string id="t") =>
        StorageContractTestAccess.Schema<Data>(id,factory??(v=>new Data{Known=known}),new[]{Layout(1,1,
            known?new[]{Key(0,"number"),Key(1,"blob"),Key(2,"floats"),Key(3,"ints")}:Array.Empty<object>())});
    static StorageSerializer Session(StorageLimits limits=null)=>new StorageSerializer(new StorageRegistry().Seal(),limits);
    static void Var(BinaryWriter w,uint value) { while(value>=128){w.Write((byte)(value|128));value>>=7;}w.Write((byte)value); }
    static void Tag(BinaryWriter w,int id,int kind)=>Var(w,((uint)id+1)<<5|(uint)kind);
    static byte[] FileBytes(Action<BinaryWriter> fields)
    {
        using var s=new MemoryStream();using var w=new BinaryWriter(s,Encoding.UTF8,true);
        w.Write(new byte[]{87,84,82,87,2,1,(byte)'t',1,1});fields(w);w.Write((byte)0);return s.ToArray();
    }
    static string Json(string fields)=>"{\"$storage\":1,\"$root\":{\"$type\":\"t\",\"recordVersion\":1,\"$minimumReaderVersion\":1,\"$fields\":{"+fields+"}}}";
    static string WriteJson(StorageSerializer session,Data value,RecordSchema<Data> schema)
    { using var w=new StringWriter();session.WriteJson(w,ref value,schema);return w.ToString(); }
    static byte[] WriteBinary(StorageSerializer session,Data value,RecordSchema<Data> schema)
    {using var w=new MemoryStream();session.WriteBinary(w,ref value,schema);return w.ToArray();}
    static Exception Failure(Action action)
    {try{action();return null;}catch(Exception error){return error;}}
    static void Reject(TestContext c,Action action,string message)
    {var e=Failure(action);c.True(e is IOException||e is ArgumentException||e is OverflowException,message+": "+e?.GetType().Name);}
    sealed class Chunks : MemoryStream
    {
        readonly int chunk;
        internal Chunks(byte[] bytes,int chunk):base(bytes,false){this.chunk=chunk;}
        public override int Read(byte[] buffer,int offset,int count)=>base.Read(buffer,offset,Math.Min(chunk,count));
    }
    public sealed class Envelope : ITransferable, IStorageExtensible
    {
        public ExtensionData Storage { get; set; }
        public Data Data;
        public Envelope Next;
        public void Transfer(ReadWriter rw)
        {
            while(rw.Next()) switch(rw.FieldID)
            {
                case 0: rw.Field(ref Data, "data",UnknownSchema); break;
                case 1: rw.Field(ref Next, "next",EnvelopeSchema); break;
                default: rw.EndWrite(); break;
            }
        }
    }
    static readonly RecordSchema<Data> UnknownSchema=Schema(false);
    static readonly RecordSchema<Envelope> EnvelopeSchema=StorageContractTestAccess.Schema<Envelope>("envelope",v=>new Envelope(),
        new[]{Layout(1,1,Key(0,"data"),Key(1,"next"))});
    sealed class FailingWriter : StringWriter
    {
        internal readonly Exception Error=new IOException("destination failed");
        internal bool Failed, WroteAfterFailure;
        public override void Write(char value)
        {
            if(Failed) WroteAfterFailure=true;
            if(GetStringBuilder().Length>=70){Failed=true;throw Error;}
            base.Write(value);
        }
    }
    public static string Run()
    {
        var c=new TestContext();var errors=new List<string>();
        void Case(string name,Action body){try{body();}catch(Exception e){errors.Add(name+": "+e);}}
        Case("Unknown UTF8",()=>
        {
            var schema=Schema(false);var session=Session();
            foreach(var payload in new[]{new byte[]{0xff},new byte[]{0xc0,0xaf},new byte[]{0xed,0xa0,0x80},new byte[]{0xf0,0x9f,0x8c}})
            foreach(int chunk in new[]{1,3,16384})
            {
                var bytes=FileBytes(w=>{Tag(w,5,9);Var(w,(uint)payload.Length);w.Write(payload);});
                Reject(c,()=>{using var s=new Chunks(bytes,chunk);session.ReadBinary(s,schema);},"invalid opaque UTF8 must fail");
            }
            var text=Encoding.UTF8.GetBytes(new string('x',16383)+"🌊конец");
            var good=FileBytes(w=>{Tag(w,5,9);Var(w,(uint)text.Length);w.Write(text);});
            foreach(int chunk in new[]{1,3,16384})
            {using var s=new Chunks(good,chunk);var value=session.ReadBinary(s,schema);c.Equal(Convert.ToBase64String(good),Convert.ToBase64String(WriteBinary(session,value,schema)),"valid fragmented unknown UTF8 retained");}
        });
        Case("Unknown decimal",()=>
        {
            var schema=Schema(false);var session=Session();
            foreach(uint flags in new[]{1u,0x001d0000u,0x40000000u})
            {var bytes=FileBytes(w=>{Tag(w,5,17);w.Write(0);w.Write(0);w.Write(0);w.Write(flags);});Reject(c,()=>{using var s=new MemoryStream(bytes);session.ReadBinary(s,schema);},"invalid opaque decimal must fail");}
        });
        Case("Known JSON replaces retained name",()=>
        {
            var session=Session();Data value;
            using(var r=new StringReader(Json("\"number\":4")))value=session.ReadJson(r,Schema(false));
            value.Known=true;value.Number=9;
            string text=WriteJson(session,value,Schema(true));
            using var input=new StringReader(text);c.Equal(9,session.ReadJson(input,Schema(true)).Number,"no duplicate retained JSON name");
        });
        Case("Allocation before byte budget",()=>
        {
            foreach(int kind in new[]{10,20,21})
            {
                Data allocated=null;var schema=Schema(true,v=>allocated=new Data{Known=true});
                var bytes=FileBytes(w=>{Tag(w,kind==10?1:kind==20?2:3,kind);Var(w,4096);});
                var e=Failure(()=>{using var s=new MemoryStream(bytes);Session(new StorageLimits(maxBytes:32)).ReadBinary(s,schema);});
                c.True(e is StorageException,"declared payload must fail byte budget before IO");
                c.True(allocated.Blob==null&&allocated.Floats==null&&allocated.Ints==null,"oversized payload not allocated");
            }
        });
        Case("Type identity write limit",()=>
        {
            var session=Session(new StorageLimits(maxStringBytes:4));var schema=Schema(false,id:"too.long");
            Reject(c,()=>WriteBinary(session,new Data(),schema),"writer must check type ID byte length");
        });
        Case("Retained payload under tighter limits",()=>
        {
            var schema=Schema(false);var large=FileBytes(w=>{Tag(w,5,10);Var(w,16);w.Write(new byte[16]);});
            Data value;using(var s=new MemoryStream(large))value=Session().ReadBinary(s,schema);
            Reject(c,()=>WriteBinary(Session(new StorageLimits(maxBlobBytes:8)),value,schema),"opaque replay must not bypass blob limit");
            using(var r=new StringReader(Json("\"extra\":[1,2,3]")))value=Session().ReadJson(r,schema);
            Reject(c,()=>WriteJson(Session(new StorageLimits(maxItems:2)),value,schema),"opaque JSON replay must not bypass item limit");
        });
        Case("Schema validation",()=>
        {
            c.True(Failure(()=>Layout(1,1,(object[])null)) is ArgumentException,"null fields have explicit diagnostic");
            c.True(Failure(()=>StorageContractTestAccess.Schema<Data>("t",v=>new Data(),new object[]{null})) is ArgumentException,"null layout rejected at construction");
            var schema=Schema(false);var registry=new StorageRegistry();
            c.True(Failure(()=>registry.Register(schema,(string[])null)) is ArgumentException,"null aliases rejected explicitly");
            registry.Register(schema).Seal();c.True(ReferenceEquals(schema,registry.Get<Data>()),"failed registration atomic");
            c.True(Failure(()=>Layout(1,1,Activator.CreateInstance(StorageContractTestAccess.ContractType("FieldKey")))) is ArgumentException,"default key rejected");
        });
        Case("Relocated retained data",()=>
        {
            var limits=new StorageLimits(maxDepth:2);var session=Session(limits);
            var bytes=FileBytes(w=>{Tag(w,5,18);w.Write(new byte[]{0,1,1});Tag(w,0,3);w.Write(17);w.Write((byte)0);});
            Data value;using(var s=new MemoryStream(bytes))value=session.ReadBinary(s,UnknownSchema);
            c.Equal(Convert.ToBase64String(bytes),Convert.ToBase64String(WriteBinary(session,value,UnknownSchema)),"unchanged opaque bytes");
            var outer=new Envelope{Data=value};
            Reject(c,()=>{using var w=new MemoryStream();session.WriteBinary(w,ref outer,EnvelopeSchema);},"moving opaque record deeper must honor depth");
            var larger=Session(new StorageLimits(maxDepth:3));using(var w=new MemoryStream())
            {larger.WriteBinary(w,ref outer,EnvelopeSchema);w.Position=0;c.Equal(1,larger.ReadBinary(w,EnvelopeSchema).Data.Storage.UnknownFieldCount,"valid moved binary retains data");}

            string nested=new string('[',12)+"1"+new string(']',12);
            using(var r=new StringReader(Json("\"extra\":"+nested)))value=session.ReadJson(r,UnknownSchema);
            outer.Data=value;
            c.True(Failure(()=>{using var w=new StringWriter();session.WriteJson(w,ref outer,EnvelopeSchema);})!=null,"moving opaque JSON deeper must honor depth");
            using(var w=new StringWriter())
            {larger.WriteJson(w,ref outer,EnvelopeSchema);using var r=new StringReader(w.ToString());c.Equal(1,larger.ReadJson(r,EnvelopeSchema).Data.Storage.UnknownFieldCount,"valid moved JSON retains data");}
        });
        Case("Deep scopes and cycles",()=>
        {
            var session=Session(new StorageLimits(maxDepth:32));var root=new Envelope();var tail=root;
            for(int i=1;i<16;i++){tail.Next=new Envelope();tail=tail.Next;}
            foreach(bool binary in new[]{true,false})
            {
                Envelope copy;
                if(binary){using var w=new MemoryStream();session.WriteBinary(w,ref root,EnvelopeSchema);w.Position=0;copy=session.ReadBinary(w,EnvelopeSchema);}
                else{using var w=new StringWriter();session.WriteJson(w,ref root,EnvelopeSchema);using var r=new StringReader(w.ToString());copy=session.ReadJson(r,EnvelopeSchema);}
                int count=0;for(;copy!=null;copy=copy.Next)count++;c.Equal(16,count,"scope growth preserves parent state");
            }
            tail.Next=root;
            Reject(c,()=>{using var w=new MemoryStream();session.WriteBinary(w,ref root,EnvelopeSchema);},"cycle bounded by depth");
            tail.Next=null;
            using var good=new MemoryStream();session.WriteBinary(good,ref root,EnvelopeSchema);good.Position=0;
            c.True(session.ReadBinary(good,EnvelopeSchema).Next!=null,"session reusable after depth failure");
        });
        Case("JSON writer limits and failure cleanup",()=>
        {
            var session=Session();var schema=Schema(true);var value=new Data{Known=true,Blob=new byte[64]};
            Reject(c,()=>WriteJson(Session(new StorageLimits(maxStringBytes:24)),value,schema),"base64 length obeys JSON string cap");
            var error=new InvalidOperationException("transfer failed");
            value.OnTransfer=rw=>{rw.Next();rw.Field(ref value.Number, "number");throw error;};
            using(var w=new StringWriter())
            {
                c.True(ReferenceEquals(error,Failure(()=>session.WriteJson(w,ref value,schema))),"original callback exception preserved");
                c.True(!w.ToString().EndsWith("}"),"failed output is not auto-completed as a valid document");
                w.Write('x'); // Caller still owns the writer.
            }
            value.OnTransfer=null;
            using(var w=new FailingWriter())
            {
                c.True(ReferenceEquals(w.Error,Failure(()=>session.WriteJson(w,ref value,schema))),"original output error preserved");
                c.True(!w.WroteAfterFailure,"dispose must not keep writing after output failure");
            }
            using var input=new StringReader(WriteJson(session,value,schema));
            c.Equal(64,session.ReadJson(input,schema).Blob.Length,"session recovers after writer exceptions");
        });
        Case("Migration failure and invalid schema",()=>
        {
            var session=Session();var schema=Schema(true);var value=new Data{Known=true,Number=12};
            var bytes=WriteBinary(session,value,schema);var error=new InvalidOperationException("migration failed");
            var broken=StorageContractTestAccess.Schema<Data>("t",v=>new Data{Known=true},new[]{Layout(1,1,Key(0,"number"),Key(1,"blob"),Key(2,"floats"),Key(3,"ints"))},
                afterRead:(ref Data data,int version)=>throw error);
            using(var r=new MemoryStream(bytes))c.True(ReferenceEquals(error,Failure(()=>session.ReadBinary(r,broken))),"migration error preserved");
            c.True(session.LastReadReport==null,"failed migration has no success report");
            using(var w=new MemoryStream())
            {c.True(Failure(()=>session.WriteBinary(w,ref value,null)) is ArgumentException,"null root schema rejected");c.Equal(0L,w.Length,"invalid schema writes no header");}
            using var good=new MemoryStream(bytes);c.Equal(12,session.ReadBinary(good,schema).Number,"session recovers after migration exception");
        });
        Case("IO failure and reuse",()=>
        {
            var session=Session();var schema=Schema(true);var value=new Data{Known=true,Number=12};
            var bytes=WriteBinary(session,value,schema);
            for(int length=0;length<bytes.Length;length++)
            {
                var cut=new byte[length];Array.Copy(bytes,cut,length);
                Reject(c,()=>{using var s=new MemoryStream(cut);session.ReadBinary(s,schema);},"truncation rejected");
                c.True(session.LastReadReport==null,"failure clears read report");
                using var good=new MemoryStream(bytes);c.Equal(12,session.ReadBinary(good,schema).Number,"session recovers");
            }
        });
        return TestContext.Result(errors.Count==0?"passed":"failed",c.Checks,"Storage reliability and ownership",errors.ToArray()).ToJson();
    }
}
