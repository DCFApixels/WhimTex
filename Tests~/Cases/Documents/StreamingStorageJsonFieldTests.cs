using System;
using System.IO;
using System.Linq;
using System.Text;
using DCFApixels.WhimTex.Storage;
using UnityEngine;
using WhimTex.Tests;
using static WhimTex.Tests.StorageContractTestAccess;

public static class StreamingStorageJsonFieldTests
{
    static RecordSchema<T> Schema<T>(string id,RecordFactory<T> factory,params object[] fields)
        => StorageContractTestAccess.Schema<T>(id,factory,new[]{Layout(1,1,fields)});
    public abstract class Effect:ITransferable, IStorageExtensible {
        public ExtensionData Extensions { get; set; }
        public abstract void Transfer(ReadWriter rw); }
    public sealed class Blur:Effect {
        public int Radius=7;
        public override void Transfer(ReadWriter rw) { while(rw.Next())switch(rw.FieldID){case 0:rw.Field(ref Radius, "radius");break;default:rw.EndWrite();break;} }
    }
    static readonly RecordSchema<Blur> BlurSchema=Schema("mixed.blur",_=>new Blur(),Key(0,"radius"));
    public struct Point:ITransferable, IStorageExtensible {
        public ExtensionData Extensions {get;set;}
        public long Number;
        public void Transfer(ReadWriter rw) { while(rw.Next())switch(rw.FieldID){case 0:rw.Field(ref Number, "number");break;default:rw.EndWrite();break;} }
    }
    static readonly RecordSchema<Point> PointSchema=Schema<Point>("mixed.point",_=>default,Key(0,"number"));
    public sealed class Payload:ITransferable, IStorageExtensible {
        public ExtensionData Extensions { get; set; }
        public string Text="雪 / Привет \"text\"\n";
        public float Number=BitConverter.Int32BitsToSingle(unchecked((int)0x80000000));
        public Color Color=new Color(2,-1,.25f,.3f);
        public Effect Effect=new Blur();
        public Point Point=new Point {Number=long.MaxValue};
        public void Transfer(ReadWriter rw) { while(rw.Next())switch(rw.FieldID){
            case 0:rw.Field(ref Text, "text");break;case 1:rw.Field(ref Number, "number");break;case 2:rw.Field(ref Color, "color");break;
            case 3:rw.Field(ref Effect, "effect", StorageFieldEncoding.Polymorphic);break;case 4:rw.Field(ref Point, "point");break;default:rw.EndWrite();break;} }
    }
    static readonly RecordSchema<Payload> PayloadSchema=Schema("mixed.payload",_=>new Payload(),Key(0,"text"),Key(1,"number"),Key(2,"color"),Key(3,"effect"),Key(4,"point"));
    public sealed class Envelope:ITransferable, IStorageExtensible {
        public ExtensionData Extensions { get; set; }
        public int Before=17,After=42;public Payload Body=new Payload();public bool Indent;
        public void Transfer(ReadWriter rw) { while(rw.Next())switch(rw.FieldID){
            case 0:rw.Field(ref Before, "before");break;case 1:rw.JsonField(ref Body,"body",PayloadSchema,Indent);break;
            case 2:rw.Field(ref After, "after");break;default:rw.EndWrite();break;} }
    }
    static readonly RecordSchema<Envelope> EnvelopeSchema=Schema("mixed.envelope",_=>new Envelope(),Key(0,"before"),Key(1,"body"),Key(2,"after"));
    public sealed class Raw:ITransferable, IStorageExtensible {
        public ExtensionData Extensions { get; set; }
        public int Before=17,After=42;public string Body;
        public void Transfer(ReadWriter rw) { while(rw.Next())switch(rw.FieldID){
            case 0:rw.Field(ref Before, "before");break;case 1:rw.Field(ref Body, "body");break;case 2:rw.Field(ref After, "after");break;default:rw.EndWrite();break;} }
    }
    static readonly RecordSchema<Raw> RawSchema=Schema("mixed.envelope",_=>new Raw(),Key(0,"before"),Key(1,"body"),Key(2,"after"));
    public sealed class OldEnvelope:ITransferable, IStorageExtensible {
        public ExtensionData Extensions { get; set; }
        public int Before,After;
        public void Transfer(ReadWriter rw) { while(rw.Next())switch(rw.FieldID){
            case 0:rw.Field(ref Before, "before");break;case 1:break;case 2:rw.Field(ref After, "after");break;default:rw.EndWrite();break;} }
    }
    static readonly RecordSchema<OldEnvelope> OldEnvelopeSchema=Schema("mixed.envelope",_=>new OldEnvelope(),Key(0,"before"),Key(2,"after"));
    public sealed class Many:ITransferable, IStorageExtensible {
        public ExtensionData Extensions { get; set; }
        public Payload[] Bodies;public Point Point=new Point{Number=123};public int Tail=91;
        public void Transfer(ReadWriter rw){while(rw.Next())switch(rw.FieldID){
            case 0:rw.Items(ref Bodies,Item);break;case 1:rw.JsonField(ref Point,"point");break;case 2:rw.Field(ref Tail, "tail");break;default:rw.EndWrite();break;}}
        static void Item(ReadWriter rw,ref Payload value)=>rw.Item(ref value, StorageFieldEncoding.Json);
    }
    static readonly RecordSchema<Many> ManySchema=Schema("mixed.many",_=>new Many(),Key(0,"bodies"),Key(1,"point"),Key(2,"tail"));
    public sealed class Recursive:ITransferable, IStorageExtensible {
        public ExtensionData Extensions { get; set; }
        public Recursive Child;
        public void Transfer(ReadWriter rw){while(rw.Next())switch(rw.FieldID){case 0:rw.JsonField(ref Child,"child",RecursiveSchema);break;default:rw.EndWrite();break;}}
    }
    static readonly RecordSchema<Recursive> RecursiveSchema=Schema("mixed.recursive",_=>new Recursive(),Key(0,"child"));
    static StorageRegistry Registry()=>new StorageRegistry().Register(EnvelopeSchema).Register(PayloadSchema).Register(PointSchema).Register(BlurSchema).Register(ManySchema).Register(RecursiveSchema);
    static T Read<T>(StorageSerializer s,byte[] bytes,RecordSchema<T> schema)where T:ITransferable {
        using var input=new ChunkStream(bytes);return s.ReadBinary(input,schema);
    }
    static void Fails(TestContext t,Action action,string message) {
        bool failed=false;try{action();}catch(Exception e)when(e is IOException||e is ArgumentException||e.GetType().Name.Contains("Json")){failed=true;}t.True(failed,message);
    }
    static void Same(TestContext t,Payload a,Payload b){
        t.Equal(a.Text,b.Text,"Unicode/escaped text");t.Equal(BitConverter.SingleToInt32Bits(a.Number),BitConverter.SingleToInt32Bits(b.Number),"Exact floating point bits");
        t.Equal(a.Color,b.Color,"HDR color");t.Equal(a.Point.Number,b.Point.Number,"Concrete record");
        t.Equal(((Blur)a.Effect).Radius,((Blur)b.Effect).Radius,"Polymorphic record");
    }
    public static string Roundtrip()=>TestContext.Run("JSON fields inside binary and JSON storage",t=>{
        var serializer=new StorageSerializer(Registry());
        foreach(bool indent in new[]{false,true}) {
            var source=new Envelope {Indent=indent};var bytes=Binary(serializer,source,EnvelopeSchema);
            var result=Read(serializer,bytes,EnvelopeSchema);Same(t,source.Body,result.Body);
            t.Equal(source.Before,result.Before,"Binary prefix intact");t.Equal(source.After,result.After,"Binary suffix intact");
            t.True(serializer.LastReadReport.Value.IsFullyUnderstood,"Nested report understood");
            var raw=Read(serializer,bytes,RawSchema);var standalone=Json(serializer,source.Body,PayloadSchema,indent);
            t.Equal(standalone,raw.Body,"Embedded JSON is exactly the normal serializer output");
            t.True(bytes.SequenceEqual(Binary(serializer,new Raw {Body=standalone},RawSchema)),"Existing binary String layout, no new wire tag");
            Same(t,source.Body,ReadJson(serializer,raw.Body,PayloadSchema));
            Same(t,source.Body,ReadJson(serializer,Json(serializer,source,EnvelopeSchema),EnvelopeSchema).Body);
            t.True(Encoding.UTF8.GetString(bytes).Contains("\"$storage\":")||indent,"JSON physically present in binary stream");
        }
        foreach(var bodies in new Payload[][]{null,Array.Empty<Payload>(),new[]{new Payload(),null,new Payload{Text="last"}}}) {
            var source=new Many {Bodies=bodies};var restored=Read(serializer,Binary(serializer,source,ManySchema),ManySchema);
            t.Equal(bodies?.Length,restored.Bodies?.Length,"Null/empty sequences");t.Equal(123L,restored.Point.Number,"JSON value record via registered schema");t.Equal(91,restored.Tail,"Sequence suffix");
            if(bodies?.Length>0){Same(t,bodies[0],restored.Bodies[0]);t.True(restored.Bodies[1]==null,"Null JSON array item");Same(t,bodies[2],restored.Bodies[2]);}
        }
        t.True(Read(serializer,Binary(serializer,new Envelope{Body=null},EnvelopeSchema),EnvelopeSchema).Body==null,"Explicit null record");
        var original=new Envelope();var a=Read(serializer,Binary(serializer,original,EnvelopeSchema),EnvelopeSchema);var b=Read(serializer,Binary(serializer,original,EnvelopeSchema),EnvelopeSchema);
        ((Blur)a.Body.Effect).Radius=99;t.Equal(7,((Blur)b.Body.Effect).Radius,"Independent restored instances");
        var tiny=new StorageSerializer(Registry(),new StorageLimits(maxDepth:1));
        t.True(Read(tiny,Binary(tiny,new Envelope{Body=null},EnvelopeSchema),EnvelopeSchema).Body==null,"Null needs no nested scope");
    });
    public sealed class Versioned:ITransferable, IStorageExtensible {
        public ExtensionData Extensions { get; set; }
        public int Value;public string Extra;public int ReadVersion;
        public void Transfer(ReadWriter rw){ReadVersion=rw.Version;while(rw.Next())switch(rw.FieldID){case 0:rw.Field(ref Value, "value");break;case 1:if(rw.Version>=2)rw.Field(ref Extra, "extra");else rw.EndWrite();break;default:rw.EndWrite();break;}}
    }
    static readonly RecordSchema<Versioned> OldVersion=Schema("mixed.versioned",_=>new Versioned(),Key(0,"value"));
    static readonly RecordSchema<Versioned> NewVersion=StorageContractTestAccess.Schema<Versioned>("mixed.versioned",_=>new Versioned(),
        new[]{Layout(1,1,Key(0,"value")),Layout(2,1,Key(0,"value"),Key(1,"extra"))},
        canWrite:(in Versioned v,int version)=>version>=2||v.Extra==null,afterRead:(ref Versioned v,int version)=>{if(version==1)v.Extra="migrated";});
    public sealed class VersionEnvelope:ITransferable, IStorageExtensible {
        public ExtensionData Extensions { get; set; }
        public Versioned Body;public RecordSchema<Versioned> NestedSchema;public int Tail=67;
        public void Transfer(ReadWriter rw){while(rw.Next())switch(rw.FieldID){case 0:rw.JsonField(ref Body,"body",NestedSchema);break;case 1:rw.Field(ref Tail, "tail");break;default:rw.EndWrite();break;}}
    }
    static RecordSchema<VersionEnvelope> VersionRoot(RecordSchema<Versioned> nested)=>Schema("mixed.version-root",_=>new VersionEnvelope{NestedSchema=nested},Key(0,"body"),Key(1,"tail"));
    public static string Compatibility()=>TestContext.Run("Embedded JSON migrations and forward preservation",t=>{
        var serializer=new StorageSerializer(Registry());var source=new Envelope();var bytes=Binary(serializer,source,EnvelopeSchema);
        var old=Read(serializer,bytes,OldEnvelopeSchema);t.Equal(1,serializer.LastReadReport.Value.UnknownFields,"Unknown JSON field preserved as ordinary string");
        Same(t,source.Body,Read(serializer,Binary(serializer,old,OldEnvelopeSchema),EnvelopeSchema).Body);
        var oldSchema=VersionRoot(OldVersion);var newSchema=VersionRoot(NewVersion);
        var fresh=new VersionEnvelope{NestedSchema=NewVersion,Body=new Versioned{Value=13,Extra="future"}};
        var older=Read(serializer,Binary(serializer,fresh,newSchema),oldSchema);
        t.Equal(1,serializer.LastReadReport.Value.UnknownFields,"Inner unknown included in outer report");
        t.Equal(1,serializer.LastReadReport.Value.FutureRecords,"Inner future version included in outer report");
        t.Equal(1,older.Body.ReadVersion,"Older transfer interprets its supported layout");older.Body.Value=27;
        var recovered=Read(serializer,Binary(serializer,older,oldSchema),newSchema);
        t.Equal("future",recovered.Body.Extra,"New-old-new retains unknown JSON member");t.Equal(27,recovered.Body.Value,"Known edit preserved");t.Equal(67,recovered.Tail,"Outer suffix preserved");
        var historic=new VersionEnvelope{NestedSchema=OldVersion,Body=new Versioned{Value=9}};
        var upgraded=Read(serializer,Binary(serializer,historic,oldSchema),newSchema);
        t.Equal("migrated",upgraded.Body.Extra,"Completion migration executes inside capsule");
        var text=Json(serializer,source.Body,PayloadSchema);string extra=text.Insert(text.IndexOf("\"$fields\":{",StringComparison.Ordinal)+11,"\"unknown\":\""+new string('x',80)+"\",");
        var one=Read(serializer,Binary(serializer,new Raw{Body=extra},RawSchema),EnvelopeSchema);
        t.True(!serializer.LastReadReport.Value.IsFullyUnderstood,"Nested unknown JSON is visible to callers");
        var two=new Many{Bodies=new[]{one.Body,one.Body}};
        var low=new StorageSerializer(Registry(),new StorageLimits(maxUnknownBytes:120));
        Fails(t,()=>Binary(low,two,ManySchema),"Unknown-data budget aggregates across capsules on write");
        Fails(t,()=>Read(low,Binary(serializer,two,ManySchema),ManySchema),"Unknown-data budget aggregates across capsules on read");
    });
    public static string Limits()=>TestContext.Run("Embedded JSON validation, limits and recovery",t=>{
        var s=new StorageSerializer(Registry());string good=Json(s,new Payload(),PayloadSchema);
        foreach(string text in new[]{"", "{}",good.Substring(0,good.Length-1),good+" {}",good.Replace("mixed.payload","mixed.wrong"),good.Replace("\"number\":","\"number\":1,\"number\":"),good.Replace("\"$type\":\"mixed.payload\",","")}) {
            Fails(t,()=>Read(s,Binary(s,new Raw{Body=text},RawSchema),EnvelopeSchema),"Reject malformed nested JSON");
            t.True(s.LastReadReport==null,"No success report after failed read");
            Same(t,new Payload(),Read(s,Binary(s,new Envelope(),EnvelopeSchema),EnvelopeSchema).Body);
        }
        var deep=new Recursive{Child=new Recursive{Child=new Recursive()}};
        var limited=new StorageSerializer(Registry(),new StorageLimits(maxDepth:2));
        Fails(t,()=>Binary(limited,deep,RecursiveSchema),"Capsules share writer depth budget");
        Fails(t,()=>Read(limited,Binary(s,deep,RecursiveSchema),RecursiveSchema),"Capsules share reader depth budget");
        t.True(Read(limited,Binary(limited,new Recursive(),RecursiveSchema),RecursiveSchema).Child==null,
            "The same serializer recovers after nested write/read failures");
        Fails(t,()=>ReadJson(s,"{\"$storage\":1,\"$root\":{\"$type\":\"mixed.many\",\"recordVersion\":1,\"$minimumReaderVersion\":1,\"$fields\":{\"point\":null}}}",ManySchema),
            "Null cannot initialize a JSON value record");
        Same(t,new Payload(),Read(s,Binary(s,new Envelope(),EnvelopeSchema),EnvelopeSchema).Body);
        var shortText=new StorageSerializer(Registry(),new StorageLimits(maxStringBytes:128));
        Fails(t,()=>Binary(shortText,new Envelope(),EnvelopeSchema),"Whole JSON string has a size limit");
        Fails(t,()=>Read(shortText,Binary(s,new Envelope(),EnvelopeSchema),EnvelopeSchema),"Oversized JSON string rejected on read");
        var bytes=Binary(s,new Envelope(),EnvelopeSchema);
        Fails(t,()=>Read(s,bytes.Concat(new byte[]{0}).ToArray(),EnvelopeSchema),"Outer trailing bytes still reject");
        Fails(t,()=>Read(s,bytes.Take(bytes.Length-1).ToArray(),EnvelopeSchema),"Outer truncation still rejects");
        using var stream=new MemoryStream();var value=new Envelope();s.WriteBinary(stream,ref value,EnvelopeSchema);
        t.True(stream.CanWrite,"Caller stream remains open after write");stream.Position=0;s.ReadBinary(stream,EnvelopeSchema);t.True(stream.CanRead,"Caller stream remains open after read");
    });
    sealed class ChunkStream:Stream {
        readonly MemoryStream inner;internal ChunkStream(byte[] b){inner=new MemoryStream(b,false);}
        public override bool CanRead=>true;public override bool CanSeek=>false;public override bool CanWrite=>false;
        public override long Length=>throw new NotSupportedException();public override long Position{get=>throw new NotSupportedException();set=>throw new NotSupportedException();}
        public override int Read(byte[] b,int o,int c)=>inner.Read(b,o,Math.Min(c,3));public override int ReadByte()=>inner.ReadByte();
        public override void Flush(){}public override long Seek(long o,SeekOrigin s)=>throw new NotSupportedException();public override void SetLength(long n)=>throw new NotSupportedException();public override void Write(byte[] b,int o,int c)=>throw new NotSupportedException();
        protected override void Dispose(bool disposing){if(disposing)inner.Dispose();base.Dispose(disposing);}
    }
}
