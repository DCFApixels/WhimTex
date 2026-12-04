using System;
using System.IO;
using System.Text;
using DCFApixels.WhimTex.Storage;
using UnityEngine;
using WhimTex.Tests;
using static WhimTex.Tests.StorageContractTestAccess;

public static class StreamingStorageBlockTests
{
    public struct Payload : ITransferable, IStorageExtensible
    {
        public ExtensionData Extensions { get; set; }
        public byte[] Prefix;
        public float[] Floats;
        public int[] Ints;
        public string Text;
        public Vector4 Vector;
        public Matrix4x4 Matrix;
        public void Transfer(ReadWriter rw)
        {
            while (rw.Next()) switch (rw.FieldID)
            {
                case 0: rw.Field(ref Prefix, "prefix"); break;
                case 1: rw.Field(ref Floats, "floats"); break;
                case 2: rw.Field(ref Ints, "ints"); break;
                case 3: rw.Field(ref Text, "text"); break;
                case 4: rw.Field(ref Vector, "vector"); break;
                case 5: rw.Field(ref Matrix, "matrix"); break;
                default: rw.EndWrite(); break;
            }
        }
    }
    public struct Unknown : ITransferable, IStorageExtensible
    {
        public ExtensionData Extensions { get; set; }
        public void Transfer(ReadWriter rw) { while (rw.Next()) rw.EndWrite(); }
    }
    public struct Vectors : ITransferable, IStorageExtensible
    {
        public ExtensionData Extensions { get; set; }
        public Vector2 A; public Vector3 B; public Color C; public Quaternion D;
        public System.Numerics.Vector2 E; public System.Numerics.Vector3 F;
        public System.Numerics.Vector4 G; public System.Numerics.Quaternion H;
        public Vector2Int I; public Vector3Int J;
        public void Transfer(ReadWriter rw)
        {
            while (rw.Next()) switch (rw.FieldID)
            {
                case 0: rw.Field(ref A, "v0"); break; case 1: rw.Field(ref B, "v1"); break;
                case 2: rw.Field(ref C, "v2"); break; case 3: rw.Field(ref D, "v3"); break;
                case 4: rw.Field(ref E, "v4"); break; case 5: rw.Field(ref F, "v5"); break;
                case 6: rw.Field(ref G, "v6"); break; case 7: rw.Field(ref H, "v7"); break;
                case 8: rw.Field(ref I, "v8"); break; case 9: rw.Field(ref J, "v9"); break;
                default: rw.EndWrite(); break;
            }
        }
    }
    static readonly RecordSchema<Payload> Schema = StorageContractTestAccess.Schema<Payload>("test.blocks", v => default,
        new[] { Layout(1, 1, Key(0, "prefix"), Key(1, "floats"),
            Key(2, "ints"), Key(3, "text"), Key(4, "vector"), Key(5, "matrix")) });
    static readonly RecordSchema<Unknown> UnknownSchema = StorageContractTestAccess.Schema<Unknown>("test.blocks", v => default,
        new[] { Layout(1, 1) });
    static readonly UTF8Encoding Utf8 = new UTF8Encoding(false, true);
    static StorageSerializer Session(StorageLimits limits = null) => new StorageSerializer(new StorageRegistry(), limits);
    static byte[] Write(StorageSerializer session, Payload value)
    {
        using var stream = new MemoryStream();
        session.WriteBinary(stream, ref value, Schema); return stream.ToArray();
    }
    static Payload Read(StorageSerializer session, byte[] bytes, bool chunks)
    {
        using Stream stream = chunks ? (Stream)new SmallReads(bytes) : new MemoryStream(bytes, false);
        return session.ReadBinary(stream, Schema);
    }
    // Independent encoding specification: BinaryWriter writes scalar little-endian bits.
    // No production wire helpers or Unity struct memory layouts are used by this oracle.
    static void Var(BinaryWriter writer, uint n)
    { while (n >= 128) { writer.Write((byte)(n | 128)); n >>= 7; } writer.Write((byte)n); }
    static void Tag(BinaryWriter writer, int id, int kind) => Var(writer, ((uint)id + 1) << 5 | (uint)kind);
    static byte[] Golden(Payload p)
    {
        using var stream = new MemoryStream(); using var writer = new BinaryWriter(stream, Utf8, true);
        writer.Write(new byte[] {87,84,82,87,2}); var type = Utf8.GetBytes("test.blocks");
        Var(writer, (uint)type.Length); writer.Write(type); Var(writer, 1); Var(writer, 1);
        Tag(writer, 0, p.Prefix == null ? 1 : 10);
        if (p.Prefix != null) { Var(writer, (uint)p.Prefix.Length); writer.Write(p.Prefix); }
        Tag(writer, 1, p.Floats == null ? 1 : 20);
        if (p.Floats != null) { Var(writer, (uint)p.Floats.Length); foreach (float f in p.Floats) writer.Write(BitConverter.SingleToInt32Bits(f)); }
        Tag(writer, 2, p.Ints == null ? 1 : 21);
        if (p.Ints != null) { Var(writer, (uint)p.Ints.Length); foreach (int i in p.Ints) writer.Write(i); }
        Tag(writer, 3, p.Text == null ? 1 : 9);
        if (p.Text != null) { var text = Utf8.GetBytes(p.Text); Var(writer, (uint)text.Length); writer.Write(text); }
        Tag(writer, 4, 13); for (int i = 0; i < 4; i++) writer.Write(BitConverter.SingleToInt32Bits(p.Vector[i]));
        Tag(writer, 5, 16);
        for (int row = 0; row < 4; row++) for (int col = 0; col < 4; col++) writer.Write(BitConverter.SingleToInt32Bits(p.Matrix[row, col]));
        Var(writer, 0); return stream.ToArray();
    }
    static void Same(TestContext c, byte[] expected, byte[] actual, string label)
        => c.Equal(Convert.ToBase64String(expected), Convert.ToBase64String(actual), label);
    static void Fails(TestContext c, Action action, string label)
    {
        bool failed = false;
        try { action(); } catch (Exception e) when (e is IOException || e is ArgumentException || e is OverflowException) { failed = true; }
        c.True(failed, label);
    }
    static void StorageFailure(TestContext c,Action action,string expected,string label)
    {
        StorageException error=null;try{action();}catch(StorageException e){error=e;}
        c.True(error!=null,label+" throws StorageException");
        string suffix=error.Data["StoragePath"] is string location ? "\nStorage path: "+location : "";
        if(error.Data["StoragePosition"] is string position) suffix="\nStorage position: "+position+suffix;
        c.Equal(expected+suffix,error.Message,label);
    }
    static Payload Make(int prefix, int count, string text)
    {
        var p = new Payload { Prefix = new byte[prefix], Floats = new float[count], Ints = new int[count], Text = text,
            Vector = new Vector4(-0.0f, float.NegativeInfinity, BitConverter.Int32BitsToSingle(unchecked((int)0xffc12345)), float.Epsilon) };
        uint[] bits = { 0, 0x80000000, 0x7f800000, 0xff800000, 0x7fc01234, 0xffc12345, 1, 0x7f7fffff };
        for (int i = 0; i < count; i++) { p.Floats[i] = BitConverter.Int32BitsToSingle((int)bits[i % bits.Length]); p.Ints[i] = unchecked(int.MinValue + i * 1234567); }
        for (int row = 0; row < 4; row++) for (int col = 0; col < 4; col++) p.Matrix[row,col] = row * 10 + col + 0.25f;
        return p;
    }
    static void CheckVectors(TestContext c, StorageSerializer session)
    {
        var fields = new object[10]; for (int i = 0; i < fields.Length; i++) fields[i] = Key(i,"v"+i);
        var schema = StorageContractTestAccess.Schema<Vectors>("test.vectors",v=>default,new[]{Layout(1,1,fields)});
        var value = new Vectors { A=new Vector2(-1,2),B=new Vector3(-1,2,3),C=new Color(-1,2,3,4),D=new Quaternion(-1,2,3,4),
            E=new System.Numerics.Vector2(-1,2),F=new System.Numerics.Vector3(-1,2,3),G=new System.Numerics.Vector4(-1,2,3,4),
            H=new System.Numerics.Quaternion(-1,2,3,4),I=new Vector2Int(-1,2),J=new Vector3Int(-1,2,3) };
        using var golden = new MemoryStream(); using var writer = new BinaryWriter(golden,Utf8,true);
        writer.Write(new byte[]{87,84,82,87,2});byte[] type=Utf8.GetBytes("test.vectors");Var(writer,(uint)type.Length);writer.Write(type);Var(writer,1);Var(writer,1);
        int[] counts={2,3,4,4,2,3,4,4,2,3};
        for(int field=0;field<counts.Length;field++)
        {
            Tag(writer,field,field<8?counts[field]+9:counts[field]+12);
            for(int component=0;component<counts[field];component++)
            {int v=component==0?-1:component+1;if(field<8)writer.Write((float)v);else writer.Write(v);}
        }
        Var(writer,0);byte[] expected=golden.ToArray();
        using var output=new MemoryStream();session.WriteBinary(output,ref value,schema);
        Same(c,expected,output.ToArray(),"all vector/Color/Quaternion layouts");
        using var input=new SmallReads(expected);var restored=session.ReadBinary(input,schema);
        output.SetLength(0);session.WriteBinary(output,ref restored,schema);Same(c,expected,output.ToArray(),"all vector layouts fragmented read");
        using var text=new StringWriter(System.Globalization.CultureInfo.InvariantCulture);session.WriteJson(text,ref value,schema);
        using var reader=new StringReader(text.ToString());restored=session.ReadJson(reader,schema);
        output.SetLength(0);session.WriteBinary(output,ref restored,schema);Same(c,expected,output.ToArray(),"all vector JSON parity");
    }
    static byte[] Envelope(Action<BinaryWriter> fields, int version = 1, int minimum = 1)
    {
        using var stream = new MemoryStream(); using var writer = new BinaryWriter(stream,Utf8,true);
        writer.Write(new byte[]{87,84,82,87,2}); var type=Utf8.GetBytes("test.blocks");
        Var(writer,(uint)type.Length);writer.Write(type);Var(writer,(uint)version);Var(writer,(uint)minimum);
        fields(writer);Var(writer,0);return stream.ToArray();
    }
    static Unknown ReadUnknown(StorageSerializer session,byte[] bytes,int chunk = 0)
    {
        using Stream input=chunk==0?(Stream)new MemoryStream(bytes,false):new SmallReads(bytes,chunk);
        return session.ReadBinary(input,UnknownSchema);
    }
    static byte[] SaveUnknown(StorageSerializer session,Unknown value,RecordSchema<Unknown> schema = null)
    {using var output=new MemoryStream();session.WriteBinary(output,ref value,schema??UnknownSchema);return output.ToArray();}
    public static string RunFastPaths() => TestContext.Run("Canonical varints, opaque blocks and single-pass short UTF8",c=>
    {
        var session=Session();
        // Tags exercise every varint width, including uint values above int.MaxValue.
        foreach(int id in new[]{0,2,3,62,63,64,510,511,65534,65535,8388606,8388607,134217726})
        {
            var bytes=Envelope(w=>{Tag(w,id,1);Tag(w,1,10);Var(w,8);w.Write(new byte[8]);});
            foreach(int chunk in new[]{0,1,2,3,4,5})
                Same(c,bytes,SaveUnknown(session,ReadUnknown(session,bytes,chunk)),"tag width "+id+" chunk "+chunk);
            StorageFailure(c,()=>ReadUnknown(Session(new StorageLimits(maxBytes:bytes.Length-1)),bytes),
                "Storage byte limit exceeded.","tag accounting "+id);
        }
        // Versions also exercise the writer's 1–5 byte paths through the public API.
        foreach(int version in new[]{1,127,128,16383,16384,2097151,2097152,268435455,268435456,int.MaxValue})
        {
            var schema=StorageContractTestAccess.Schema<Unknown>("test.blocks",v=>default,new[]{Layout(version,version)});
            var expected=Envelope(w=>{},version,version);
            Same(c,expected,SaveUnknown(session,default,schema),"version writer "+version);
            StorageFailure(c,()=>SaveUnknown(Session(new StorageLimits(maxBytes:expected.Length-1)),default,schema),
                "Storage byte limit exceeded.","version writer accounting "+version);
        }
        byte[][] invalid={new byte[]{128,0},new byte[]{129,0},new byte[]{128,128,0},new byte[]{128,128,128,0},
            new byte[]{128,128,128,128,0},new byte[]{255,255,255,255,16},new byte[]{128,128,128,128,128},
            new byte[]{255,255,255,255,255}};
        foreach(var tag in invalid) foreach(int chunk in new[]{0,1,2,3,5})
        {
            var bytes=Envelope(w=>{w.Write(tag);w.Write(new byte[8]);});
            string error=tag[tag.Length-1]==0?"Noncanonical varint.":"Overflowing varint.";
            StorageFailure(c,()=>ReadUnknown(session,bytes,chunk),error,"invalid varint "+Convert.ToBase64String(tag)+" chunk "+chunk);
        }
        foreach(int prefix in new[]{16354,16355,16356,16357,16358,16359,16360,16361,16362,16363})
        {
            var bytes=Envelope(w=>{Tag(w,0,10);Var(w,(uint)prefix);w.Write(new byte[prefix]);Tag(w,8388607,1);});
            Same(c,bytes,SaveUnknown(session,ReadUnknown(session,bytes)),"large tag straddles IO boundary "+prefix);
        }
        // The short path boundary counts UTF-16 code units, not UTF-8 bytes.
        string[] texts={"",new string('a',41),new string('a',42),new string('a',43),new string('\u0800',42),
            new string('\u0800',43),string.Concat(System.Linq.Enumerable.Repeat("🌊",21)),"a\0b", "а語🌊"};
        foreach(string text in texts) foreach(int prefix in new[]{0,16350,16360,16383})
        {
            var p=Make(prefix,0,text);var expected=Golden(p);
            Same(c,expected,Write(session,p),"short UTF8 exact bytes "+text.Length+"/"+prefix);
            Same(c,expected,Golden(Read(session,expected,true)),"short UTF8 chunked read");
            int n=Utf8.GetByteCount(text);
            var limited=Session(new StorageLimits(maxStringBytes:Math.Max(11,n),maxBytes:expected.Length));
            Same(c,expected,Write(limited,p),"short UTF8 exact limits");
            Fails(c,()=>Write(Session(new StorageLimits(maxBytes:expected.Length-1)),p),"short UTF8 byte limit");
            if(n>11)Fails(c,()=>Write(Session(new StorageLimits(maxStringBytes:n-1)),p),"short UTF8 string limit");
        }
        foreach(string text in new[]{"\ud800","\udc00",new string('a',40)+"\ud800",new string('a',41)+"\ud800",new string('a',42)+"\ud800"})
        foreach(int prefix in new[]{0,16360})
            Fails(c,()=>Write(session,Make(prefix,0,text)),"strict surrogate on both string paths");
        foreach(int size in new[]{0,1,127,128,16383,16384,16385,131072})
        {
            var bytes=Envelope(w=>{Tag(w,0,10);Var(w,(uint)size);w.Write(new byte[size]);});
            int retained=bytes.Length-20; // 19-byte root header plus its End marker.
            var exact=Session(new StorageLimits(maxUnknownBytes:retained,maxBytes:bytes.Length));
            Same(c,bytes,SaveUnknown(exact,ReadUnknown(exact,bytes,3)),"unknown byte and capture limits "+size);
            Fails(c,()=>ReadUnknown(Session(new StorageLimits(maxUnknownBytes:retained-1)),bytes),"capture overflow "+size);
            Fails(c,()=>ReadUnknown(Session(new StorageLimits(maxBytes:bytes.Length-1)),bytes),"unknown byte budget "+size);
        }
        // A raw copy must not bypass nested syntax/value validation.
        Action<BinaryWriter>[] invalidBodies={
            w=>{Tag(w,0,2);w.Write((byte)2);},
            w=>{Tag(w,0,18);Var(w,0);Var(w,1);Var(w,1);Tag(w,0,1);Tag(w,0,1);Var(w,0);},
            w=>{Tag(w,0,18);Var(w,0);Var(w,0);Var(w,1);Var(w,0);},
            w=>{Tag(w,0,19);Var(w,1);w.Write((byte)31);},
            w=>{Tag(w,0,20);Var(w,2);w.Write(1);},
            w=>{Tag(w,0,10);Var(w,1000000);w.Write((byte)1);}};
        foreach(var body in invalidBodies)foreach(int chunk in new[]{0,1,3})
            Fails(c,()=>ReadUnknown(session,Envelope(body),chunk),"invalid opaque payload");
        var nested=Envelope(w=>{Tag(w,0,18);Var(w,0);Var(w,1);Var(w,1);Tag(w,0,1);Var(w,0);});
        Fails(c,()=>ReadUnknown(Session(new StorageLimits(maxDepth:1)),nested),"opaque nesting limit");
        var many=Envelope(w=>{for(int i=0;i<3;i++){Tag(w,i,10);Var(w,8);w.Write(new byte[8]);}});
        Fails(c,()=>ReadUnknown(Session(new StorageLimits(maxFields:2)),many),"opaque field count");
        Fails(c,()=>ReadUnknown(Session(new StorageLimits(maxUnknownBytes:16)),many),"cumulative opaque limit");
        var good=Golden(Make(0,3,"recovered"));Same(c,good,Write(session,Read(session,good,true)),"recovery after rejected fast paths");
    });
    public static string Run() => TestContext.Run("Binary block boundaries and unchanged wire format", c =>
    {
        var session = Session();
        CheckVectors(c,session);
        foreach (int prefix in new[] {0,1,16351,16352,16353,16383,16384})
        foreach (int count in new[] {0,1,3,15,16,17,4095,4096,4097,32768})
        {
            var p = Make(prefix, count, "text 🌊\0конец"); var expected = Golden(p); var bytes = Write(session, p);
            Same(c, expected, bytes, "array/component encoding " + prefix + "/" + count);
            Same(c, expected, Golden(Read(session, expected, false)), "buffered decode");
            Same(c, expected, Golden(Read(session, expected, true)), "1-3 byte non-seekable decode");
        }
        foreach (int n in new[] {0,1,1023,1024,1025,16383,16384,16385})
        foreach (int prefix in new[] {0,16350,16383})
        {
            var p = Make(prefix, 3, (n >= 4 ? new string('a', n - 4) + "🌊" : new string('b', n)));
            var expected = Golden(p); Same(c, expected, Write(session,p), "UTF8 encoding boundary " + n);
            Same(c, expected, Golden(Read(session,expected,true)), "UTF8 fragmented decode " + n);
            Same(c, expected, Golden(Read(session,expected,false)), "UTF8 buffered decode " + n);
        }
        var empty = default(Payload); Same(c, Golden(empty), Write(session,empty), "null payloads");
        Same(c, Golden(empty), Golden(Read(session,Golden(empty),true)), "null decode");
        var sample = Make(16353,4097,new string('я',3600)); var valid = Golden(sample);
        // Older readers must preserve packed payloads without interpreting them.
        using (var input = new SmallReads(valid))
        using (var output = new MemoryStream())
        {
            var unknown = session.ReadBinary(input,UnknownSchema); session.WriteBinary(output,ref unknown,UnknownSchema);
            Same(c,valid,output.ToArray(),"unknown packed fields roundtrip");
        }
        foreach (int max in new[] {19,16384,valid.Length-1})
        {
            var limited = Session(new StorageLimits(maxBytes:max));
            Fails(c,()=>Read(limited,valid,false),"read byte limit " + max);
            Fails(c,()=>Write(limited,sample),"write byte limit " + max);
        }
        var exact = Session(new StorageLimits(maxBytes:valid.Length,maxItems:4097,maxStringBytes:7200));
        Same(c,valid,Write(exact,sample),"exact write limits");
        Same(c,valid,Golden(Read(exact,valid,true)),"exact read limits");
        foreach (var limits in new[] {new StorageLimits(maxItems:4096),new StorageLimits(maxStringBytes:7199)})
        {
            var limited = Session(limits);
            Fails(c,()=>Write(limited,sample),"write length limit"); Fails(c,()=>Read(limited,valid,true),"read length limit");
        }
        foreach (int end in new[] {0,19,16383,16384,16385,32767,32768,valid.Length-1})
        {
            var truncated = new byte[end]; Array.Copy(valid,truncated,end);
            Fails(c,()=>Read(session,truncated,false),"buffered truncation " + end);
            Fails(c,()=>Read(session,truncated,true),"fragmented truncation " + end);
        }
        var tiny = Golden(Make(0,0,"🌊"));
        for (int end = 0; end < tiny.Length; end++)
        {
            var truncated = new byte[end]; Array.Copy(tiny,truncated,end);
            Fails(c,()=>Read(session,truncated,true),"every component/text byte truncation " + end);
        }
        foreach (int length in new[] {16,1100,16384,16385})
        {
            var p = Make(0,0,new string('x',length)); var damaged = Golden(p);
            int start = Array.IndexOf(damaged,(byte)'x'); damaged[start] = 0xff;
            Fails(c,()=>Read(session,damaged,false),"strict UTF8 buffered " + length);
            Fails(c,()=>Read(session,damaged,true),"strict UTF8 fragmented " + length);
            p.Text = new string('x',length) + '\ud800';
            Fails(c,()=>Write(session,p),"invalid surrogate " + length);
        }
        var trailing = new byte[valid.Length+1]; Array.Copy(valid,trailing,valid.Length);
        Fails(c,()=>Read(session,trailing,false),"trailing bytes");
        Same(c,valid,Golden(Read(session,valid,true)),"session recovery after failures");
    });
    sealed class SmallReads : Stream
    {
        readonly byte[] data; readonly int chunk; int position, call;
        public SmallReads(byte[] data,int chunk=0) { this.data=data;this.chunk=chunk; }
        public override bool CanRead=>true; public override bool CanWrite=>false; public override bool CanSeek=>false;
        public override long Length=>throw new NotSupportedException();
        public override long Position {get=>throw new NotSupportedException();set=>throw new NotSupportedException();}
        public override int Read(byte[] target,int offset,int count)
        { int n=Math.Min(Math.Min(count,chunk>0?chunk:1+call++%3),data.Length-position); Array.Copy(data,position,target,offset,n);position+=n;return n; }
        public override int ReadByte()=>position==data.Length?-1:data[position++];
        public override void Flush() { }
        public override long Seek(long offset,SeekOrigin origin)=>throw new NotSupportedException();
        public override void SetLength(long value)=>throw new NotSupportedException();
        public override void Write(byte[] buffer,int offset,int count)=>throw new NotSupportedException();
    }
}
