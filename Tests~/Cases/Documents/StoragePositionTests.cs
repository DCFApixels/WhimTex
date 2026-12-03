using System;
using System.IO;
using System.Text;
using DCFApixels.WhimTex.Storage;
using WhimTex.Tests;

public static class StoragePositionTests
{
    public struct Item : ITransferable, IStorageExtensible
    {
        public ExtensionData Storage { get; set; }
        public int Number;
        public string Text;
        public byte[] Data;
        public static bool Fail;
        public static readonly Exception CallerError = new InvalidOperationException("position caller");
        public void Transfer(ReadWriter rw)
        {
            rw.Record("position.item");
            while (rw.Next()) switch (rw.FieldID)
            {
                case 0:
                    if (Fail && rw.Stage != RWStage.Prepare) ThrowCaller();
                    rw.Field(ref Number, "number"); break;
                case 1: rw.Field(ref Text, "text"); break;
                case 2: rw.Field(ref Data, "data"); break;
                default: rw.EndWrite(); break;
            }
        }
        static void ThrowCaller() { throw CallerError; }
    }
    public struct RawEnvelope : ITransferable, IStorageExtensible
    {
        public ExtensionData Storage { get; set; }
        public string Inline;
        public void Transfer(ReadWriter rw)
        {
            rw.Record("position.envelope");
            while (rw.Next()) switch (rw.FieldID)
            { case 0: rw.Field(ref Inline, "inline"); break; default: rw.EndWrite(); break; }
        }
    }
    public struct Envelope : ITransferable, IStorageExtensible
    {
        public ExtensionData Storage { get; set; }
        public Item Inline;
        public void Transfer(ReadWriter rw)
        {
            rw.Record("position.envelope");
            while (rw.Next()) switch (rw.FieldID)
            { case 0: rw.JsonField(ref Inline, "inline"); break; default: rw.EndWrite(); break; }
        }
    }
    static StorageSerializer Session() => new StorageSerializer(new StorageRegistry().RegisterTransfer<Item>().Seal());
    static byte[] Binary<T>(StorageSerializer s, T value)
    { using var output = new MemoryStream(); s.WriteBinary(output, ref value); return output.ToArray(); }
    static string Json<T>(StorageSerializer s, T value)
    { using var output = new StringWriter(); s.WriteJson(output, ref value, true); return output.ToString(); }
    static Exception Failure(TestContext t, Action action)
    {
        Exception result = null; try { action(); } catch (Exception error) { result = error; }
        t.True(result != null, "expected error");
        t.True(result.Data["StoragePath"] is string, "original exception carries a path");
        return result;
    }
    static void BinaryPosition(TestContext t, Exception error, long offset)
    {
        t.Equal(StorageFormat.Binary, (StorageFormat)error.Data["StorageFormat"], "binary diagnostic format");
        t.Equal(offset, (long)error.Data["StorageByteOffset"], "logical binary cursor, independent of prefetch");
        t.True(!error.Data.Contains("StorageLine") && !error.Data.Contains("StorageColumn"), "no stale JSON coordinates");
        t.True(((string)error.Data["StoragePosition"]).Contains(offset.ToString()), "readable binary position");
    }
    static void JsonPosition(TestContext t, Exception error, int line, int column)
    {
        t.Equal(StorageFormat.Json, (StorageFormat)error.Data["StorageFormat"], "JSON diagnostic format");
        t.Equal(line, (int)error.Data["StorageLine"], "JSON line");
        t.Equal(column, (int)error.Data["StorageColumn"], "JSON column in UTF-16 code units");
        t.True(!error.Data.Contains("StorageByteOffset"), "no stale binary coordinates");
    }
    static int Find(byte[] bytes, byte[] part)
    {
        for (int i = 0; i <= bytes.Length - part.Length; i++)
        {
            int j = 0; while (j < part.Length && bytes[i + j] == part[j]) j++;
            if (j == part.Length) return i;
        }
        throw new Exception("Test payload marker missing");
    }
    static byte[] Prefix(byte[] data, int length)
    { var result = new byte[length]; Array.Copy(data, result, length); return result; }
    static void Coordinates(string text, out int line, out int column)
    {
        line = 1; column = 0; bool cr = false;
        foreach (char c in text)
        {
            if (c == '\r') { line++; column = 0; }
            else if (c == '\n') { if (!cr) line++; column = 0; }
            else column++;
            cr = c == '\r';
        }
    }
    // Intentionally non-seekable and fragmenting. Position/Length must never be queried.
    sealed class Fragmented : Stream
    {
        readonly byte[] data; readonly int chunk; int at;
        internal Fragmented(byte[] data, int chunk) { this.data = data; this.chunk = chunk; }
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override int Read(byte[] buffer, int offset, int count)
        { int n = Math.Min(Math.Min(chunk, count), data.Length - at); Array.Copy(data, at, buffer, offset, n); at += n; return n; }
        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
    sealed class FailingWriter : StringWriter
    {
        readonly int limit;
        internal readonly IOException Error = new IOException("output failed");
        internal FailingWriter(int limit) { this.limit = limit; }
        public override void Write(char value)
        { if (GetStringBuilder().Length == limit) throw Error; base.Write(value); }
    }

    public static string Positions() => TestContext.Run("Binary and JSON failure positions", t =>
    {
        var s = Session();
        var item = new Item { Number = 0x12345678, Text = new string('x', 300), Data = new byte[20000] };
        var binary = Binary(s, item);
        int scalar = Find(binary, new byte[] { 0x78, 0x56, 0x34, 0x12 });
        int text = Find(binary, Encoding.UTF8.GetBytes(item.Text));
        foreach (int cut in new[] { 0, 1, 4, scalar + 2, text + 150, binary.Length - 100 })
        foreach (int chunk in new[] { 1, 7, 16384 })
        {
            using var input = new Fragmented(Prefix(binary, cut), chunk);
            var error = Failure(t, () => s.ReadBinary<Item>(input));
            t.True(error is EndOfStreamException, "original truncation type");
            BinaryPosition(t, error, cut);
        }
        var wrong = (byte[])binary.Clone(); wrong[0] = 0;
        using (var prefixed = new MemoryStream())
        {
            prefixed.Write(new byte[37], 0, 37); prefixed.Write(wrong, 0, wrong.Length); prefixed.Position = 37;
            var error = Failure(t, () => s.ReadBinary<Item>(prefixed));
            BinaryPosition(t, error, 1);
            t.True(error.Message.Contains("Storage position: Binary byte offset 1"), "StorageException displays position");
        }
        string json = Json(s, item);
        string bad = json.Replace("305419896", "\"bad\"");
        int tokenEnd = bad.IndexOf("\"bad\"", StringComparison.Ordinal) + 5;
        Coordinates(bad.Substring(0, tokenEnd), out int line, out int column);
        JsonPosition(t, Failure(t, () => s.ReadJson<Item>(new StringReader(bad))), line, column);
        foreach (string damaged in new[] { "{\n?", json + "\n?" })
        {
            var error = Failure(t, () => s.ReadJson<Item>(new StringReader(damaged)));
            var syntax = error.GetType();
            t.Equal("Newtonsoft.Json.JsonReaderException", syntax.FullName, "JSON syntax exception preserved");
            // Pipeline references a second Newtonsoft copy from Localization. Read only the
            // exception's public properties instead of introducing an ambiguous type reference.
            JsonPosition(t, error, (int)syntax.GetProperty("LineNumber").GetValue(error),
                (int)syntax.GetProperty("LinePosition").GetValue(error));
        }
        foreach (int limit in new[] { 0, 1, 3, 25, 80 })
        {
            using var output = new FailingWriter(limit);
            var error = Failure(t, () => s.WriteJson(output, ref item, true));
            t.True(ReferenceEquals(error, output.Error), "writer exception preserved");
            Coordinates(output.ToString(), out line, out column);
            JsonPosition(t, error, line, column);
        }
        try
        {
            Item.Fail = true;
            var error = Failure(t, () => Binary(s, item));
            t.True(ReferenceEquals(error, Item.CallerError), "same caller exception");
            t.True(error.StackTrace.Contains("ThrowCaller"), "original throw frame preserved");
            error = Failure(t, () => Json(s, item));
            t.True(!error.Data.Contains("StorageByteOffset"), "reused exception binary -> JSON");
            error = Failure(t, () => Binary(s, item));
            t.True(!error.Data.Contains("StorageLine"), "reused exception JSON -> binary");
            using var invalid = new MemoryStream(); invalid.Dispose();
            error = Failure(t, () => s.ReadBinary<Item>(invalid));
            t.True(!error.Data.Contains("StoragePosition"), "failure before attachment has no fabricated position");
        }
        finally { Item.Fail = false; }
        t.Equal(item.Number, s.ReadBinary<Item>(new MemoryStream(binary)).Number, "session usable after errors");
        t.Equal(json, Json(s, item), "JSON output unchanged after failures");
    });

    public static string Embedded() => TestContext.Run("Embedded JSON retains its own error coordinates", t =>
    {
        var raw = new StorageSerializer(new StorageRegistry().RegisterTransfer<RawEnvelope>().Seal());
        var nested = new StorageSerializer(new StorageRegistry().RegisterTransfer<Envelope>().RegisterTransfer<Item>().Seal());
        var normal = Session();
        string good = Json(normal, new Item { Number = 17 });
        foreach (string bad in new[] { "{\n?", good + "\n?", good.Replace("17", "\"bad\"") })
        {
            var expected = Failure(t, () => normal.ReadJson<Item>(new StringReader(bad)));
            foreach (bool binary in new[] { true, false })
            {
                var value = new RawEnvelope { Inline = bad };
                var error = binary
                    ? Failure(t, () => nested.ReadBinary<Envelope>(new MemoryStream(Binary(raw, value))))
                    : Failure(t, () => nested.ReadJson<Envelope>(new StringReader(Json(raw, value))));
                JsonPosition(t, error, (int)expected.Data["StorageLine"], (int)expected.Data["StorageColumn"]);
                t.True(((string)error.Data["StoragePath"]).Contains("position.envelope (v1).inline [field 0]"), "outer field retained");
            }
        }
        var restored = nested.ReadBinary<Envelope>(new MemoryStream(Binary(raw, new RawEnvelope { Inline = good })));
        t.Equal(17, restored.Inline.Number, "outer backend restored after embedded errors");
    });
}
