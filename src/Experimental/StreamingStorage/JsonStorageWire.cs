using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Newtonsoft.Json;

namespace DCFApixels.WhimTex.Storage
{
    internal sealed class JsonStorageWire : StorageWire, IDisposable
    {
        // Read and write are exclusive. Reuse this slot for the output's position counter;
        // successful JSON operations need no additional tracking object or object storage.
        readonly object inputOrOutput;
        JsonTextReader reader => (JsonTextReader)inputOrOutput;
        readonly JsonTextWriter writer;
        int writeDepth;
        int MaxTokenDepth => (int)Math.Min(int.MaxValue, (long)Limits.MaxDepth * 4 + 8);
        internal override StorageFormat Format => StorageFormat.Json;
        internal JsonStorageWire(TextReader input, StorageLimits limits) : base(limits)
        {
            if (input == null) Throw.ArgumentNull(nameof(input));
            Stage = RWStage.Read;
            inputOrOutput = new JsonTextReader(new LimitedReader(input, limits.MaxBytes))
            { CloseInput = false, DateParseHandling = DateParseHandling.None, MaxDepth = MaxTokenDepth };
        }
        internal JsonStorageWire(TextWriter output, StorageLimits limits, bool indent) : base(limits)
        {
            if (output == null) Throw.ArgumentNull(nameof(output));
            Stage = RWStage.Write;
            var limited = new LimitedWriter(output, limits.MaxBytes);
            inputOrOutput = limited;
            writer = new JsonTextWriter(limited)
            { CloseOutput = false, AutoCompleteOnClose = false,
                Formatting = indent ? Formatting.Indented : Formatting.None, Culture = CultureInfo.InvariantCulture };
        }
        internal override string CapturePosition(Exception error)
        {
            int line, column;
            if (Stage == RWStage.Read)
            {
                line = reader.LineNumber; column = reader.LinePosition;
            }
            else
            {
                var output = (LimitedWriter)inputOrOutput;
                line = output.Line; column = output.Column;
            }
            error.Data["StorageLine"] = line;
            error.Data["StorageColumn"] = column;
            return "JSON line " + line.ToString(CultureInfo.InvariantCulture) +
                ", column " + column.ToString(CultureInfo.InvariantCulture);
        }
        void Advance()
        {
            if (!reader.Read()) return;
            if (reader.TokenType == JsonToken.Comment || reader.TokenType == JsonToken.Undefined || reader.TokenType == JsonToken.StartConstructor)
                Throw.Storage("Unsupported JSON token.");
            if (reader.Value is string text && System.Text.Encoding.UTF8.GetByteCount(text) > Limits.MaxStringBytes)
                Throw.Storage("JSON string limit exceeded.");
        }
        void Expect(JsonToken token)
        { if (reader.TokenType != token) Throw.Storage("Expected JSON " + token + ", got " + reader.TokenType); }
        void Property(string name)
        { Expect(JsonToken.PropertyName); if ((string)reader.Value != name) Throw.Storage("Expected " + name); Advance(); }
        int Integer()
        { Expect(JsonToken.Integer); int value = checked(Convert.ToInt32(reader.Value, CultureInfo.InvariantCulture)); Advance(); return value; }
        internal override void BeginFile()
        {
            if (Stage == RWStage.Write)
            { writeDepth++; writer.WriteStartObject(); WriteProperty("$storage"); writer.WriteValue(1); WriteProperty("$root"); }
            else
            {
                Advance(); Expect(JsonToken.StartObject); Advance(); Property("$storage");
                if (Integer() != 1) Throw.Storage("Unknown JSON storage encoding.");
                Property("$root");
            }
        }
        internal override void EndFile()
        {
            if (Stage == RWStage.Write) { writeDepth--; writer.WriteEndObject(); writer.Flush(); }
            else { Expect(JsonToken.EndObject); Advance(); if (reader.TokenType != JsonToken.None) Throw.Storage("Trailing JSON data."); }
        }
        internal override RecordHeader ReadHeader(RecordSchema expected = null)
        {
            Expect(JsonToken.StartObject); Advance();
            var result = new RecordHeader(); bool type = false, version = false, minimum = false;
            while (true)
            {
                Expect(JsonToken.PropertyName); string key = (string)reader.Value; Advance();
                if (key == "$fields")
                {
                    if (!version || !minimum) Throw.Storage("Record metadata must precede $fields.");
                    if (result.Version < 1 || result.MinimumReader < 1 || result.MinimumReader > result.Version)
                        Throw.Storage("Invalid record version.");
                    Expect(JsonToken.StartObject); Advance(); return result;
                }
                if (key == "$type" && !type)
                { Expect(JsonToken.String); result.TypeId = (string)reader.Value; type = true; Advance(); }
                else if (key == "$minimumReaderVersion" && !minimum) { result.MinimumReader = Integer(); minimum = true; }
                else if (key.Length > 0 && key[0] != '$' && !version) { result.VersionKey = key; result.Version = Integer(); version = true; }
                else Throw.Storage("Duplicate or unsupported record metadata: " + key);
            }
        }
        internal override void WriteHeader(RecordSchema schema, int version, int minimum, bool type, string typeReference = null)
        {
            writeDepth += 2;
            writer.WriteStartObject();
            if (type) { WriteProperty("$type"); Count(typeReference == null ? schema.TypeBytes.Length : System.Text.Encoding.UTF8.GetByteCount(typeReference), Limits.MaxStringBytes); writer.WriteValue(typeReference ?? schema.TypeId); }
            WriteProperty(schema.VersionKey); writer.WriteValue(version);
            WriteProperty("$minimumReaderVersion"); writer.WriteValue(minimum);
            WriteProperty("$fields"); writer.WriteStartObject();
        }
        void WriteProperty(string name)
        { Count(System.Text.Encoding.UTF8.GetByteCount(name), Limits.MaxStringBytes); writer.WritePropertyName(name); }
        WireKind CurrentKind()
        {
            switch (reader.TokenType)
            {
                case JsonToken.Null: return WireKind.Null;
                case JsonToken.Boolean: return WireKind.Bool;
                case JsonToken.Integer: return WireKind.Int64;
                case JsonToken.Float: return WireKind.Float64;
                case JsonToken.String: return WireKind.String;
                case JsonToken.StartArray: return WireKind.Float4;
                case JsonToken.StartObject: return WireKind.Record;
                default: return Throw.Storage<WireKind>("Invalid JSON field value.");
            }
        }
        internal override bool NextField(out int id, out string name, out WireKind kind)
        {
            id = -1; name = null; kind = 0;
            if (reader.TokenType == JsonToken.EndObject)
            { Advance(); Expect(JsonToken.EndObject); Advance(); return false; }
            Expect(JsonToken.PropertyName); name = (string)reader.Value; Advance(); kind = CurrentKind(); return true;
        }
        internal override void WriteField(int id, string name, WireKind kind)
        {
            if (name == null) Throw.Storage("No JSON key for field " + id);
            WriteProperty(name);
            if (kind == WireKind.Null) writer.WriteNull();
        }
        internal override void EndRecord() { writeDepth -= 2; writer.WriteEndObject(); writer.WriteEndObject(); }
        internal override bool Matches(WireKind actual, WireKind expected)
        {
            if (expected == WireKind.Extended) return actual == WireKind.Record;
            if (actual == expected) return true;
            if (expected >= WireKind.Int32 && expected <= WireKind.Float64)
                return actual == WireKind.Int64 || actual == WireKind.Float64 || actual == WireKind.String && expected >= WireKind.Float32;
            if (expected == WireKind.Bytes) return actual == WireKind.String;
            if (expected >= WireKind.Float2 && expected <= WireKind.Decimal) return actual == WireKind.Float4;
            return (expected == WireKind.Sequence || expected == WireKind.Float32Array || expected == WireKind.Int32Array) && actual == WireKind.Record;
        }
        internal override void ReadNull() { Expect(JsonToken.Null); Advance(); }
        internal override void Scalar(ref bool value)
        { if (Stage == RWStage.Write) writer.WriteValue(value); else { Expect(JsonToken.Boolean); value = (bool)reader.Value; Advance(); } }
        internal override void Scalar(ref int value)
        { if (Stage == RWStage.Write) writer.WriteValue(value); else { value = Integer(); } }
        internal override void Scalar(ref uint value)
        { if (Stage == RWStage.Write) writer.WriteValue(value); else { Expect(JsonToken.Integer); value = uint.Parse(reader.Value.ToString(), CultureInfo.InvariantCulture); Advance(); } }
        internal override void Scalar(ref long value)
        { if (Stage == RWStage.Write) writer.WriteValue(value); else { Expect(JsonToken.Integer); value = long.Parse(reader.Value.ToString(), CultureInfo.InvariantCulture); Advance(); } }
        internal override void Scalar(ref ulong value)
        { if (Stage == RWStage.Write) writer.WriteValue(value); else { Expect(JsonToken.Integer); value = ulong.Parse(reader.Value.ToString(), CultureInfo.InvariantCulture); Advance(); } }
        double Number()
        {
            if (reader.TokenType != JsonToken.Float && reader.TokenType != JsonToken.Integer)
                Throw.Storage("Expected a number.");
            double value = Convert.ToDouble(reader.Value, CultureInfo.InvariantCulture); Advance(); return value;
        }
        internal override void Scalar(ref float value)
        {
            if (Stage == RWStage.Write)
            {
                if (float.IsNaN(value) || float.IsInfinity(value) || value == 0 && BitConverter.SingleToInt32Bits(value) < 0)
                    writer.WriteValue("f32:" + unchecked((uint)BitConverter.SingleToInt32Bits(value)).ToString("X8"));
                else writer.WriteValue(value);
            }
            else if (reader.TokenType == JsonToken.String)
            {
                string text = (string)reader.Value;
                if (!text.StartsWith("f32:", StringComparison.Ordinal) || text.Length != 12) Throw.Storage("Invalid float bits.");
                value = BitConverter.Int32BitsToSingle(unchecked((int)uint.Parse(text.Substring(4), NumberStyles.HexNumber))); Advance();
            }
            else
            {
                double number = Number(); value = (float)number;
                if (float.IsInfinity(value) || float.IsNaN(value)) Throw.Storage("Float overflow; use bit notation.");
            }
        }
        internal override void Scalar(ref double value)
        {
            if (Stage == RWStage.Write)
            {
                if (double.IsNaN(value) || double.IsInfinity(value) || value == 0 && BitConverter.DoubleToInt64Bits(value) < 0)
                    writer.WriteValue("f64:" + unchecked((ulong)BitConverter.DoubleToInt64Bits(value)).ToString("X16"));
                else writer.WriteValue(value);
            }
            else if (reader.TokenType == JsonToken.String)
            {
                string text = (string)reader.Value;
                if (!text.StartsWith("f64:", StringComparison.Ordinal) || text.Length != 20) Throw.Storage("Invalid double bits.");
                value = BitConverter.Int64BitsToDouble(unchecked((long)ulong.Parse(text.Substring(4), NumberStyles.HexNumber))); Advance();
            }
            else { value = Number(); if (double.IsInfinity(value) || double.IsNaN(value)) Throw.Storage("Double overflow."); }
        }
        internal override void Text(ref string value)
        {
            if (Stage == RWStage.Write) { Count(System.Text.Encoding.UTF8.GetByteCount(value), Limits.MaxStringBytes); writer.WriteValue(value); }
            else { Expect(JsonToken.String); value = (string)reader.Value; Advance(); }
        }
        internal override void Bytes(ref byte[] value)
        {
            if (Stage == RWStage.Write)
            {
                Count(value.Length, Limits.MaxBlobBytes);
                if (((long)value.Length + 2) / 3 * 4 > Limits.MaxStringBytes) Throw.Storage("Base64 string limit.");
                writer.WriteValue(value);
            }
            else
            {
                Expect(JsonToken.String); string text = (string)reader.Value;
                if ((long)text.Length > ((long)Limits.MaxBlobBytes + 2) / 3 * 4) Throw.Storage("Blob limit.");
                value = Convert.FromBase64String(text); Count(value.Length, Limits.MaxBlobBytes); Advance();
            }
        }
        internal override void Raw(Span<byte> value, bool lengthPrefix)
        {
            Count(value.Length, Limits.MaxBlobBytes);
            if (Stage == RWStage.Write)
            {
                if (((long)value.Length + 2) / 3 * 4 > Limits.MaxStringBytes) Throw.Storage("Base64 string limit.");
                writer.WriteValue(Convert.ToBase64String(value));
            }
            else
            {
                Expect(JsonToken.String);
                if (!Convert.TryFromBase64String((string)reader.Value, value, out int written) || written != value.Length)
                    Throw.Storage("Raw block size does not match the destination.");
                Advance();
            }
        }
        internal override void BeginExtended(uint layoutId, int byteCount)
        {
            if (Stage == RWStage.Write)
            {
                writeDepth++; writer.WriteStartObject(); WriteProperty("$layout"); writer.WriteValue(layoutId); WriteProperty("$value");
            }
            else
            {
                Expect(JsonToken.StartObject); Advance(); Property("$layout");
                uint found = 0; Scalar(ref found); if (found != layoutId) Throw.Storage("Wrong StorageLayout ID.");
                Property("$value");
            }
        }
        internal override void EndExtended()
        {
            if (Stage == RWStage.Write) { writeDepth--; writer.WriteEndObject(); }
            else { Expect(JsonToken.EndObject); Advance(); }
        }
        internal override void FloatValues(ref float[] value)
        {
            int count = BeginSequence(Stage == RWStage.Read ? 0 : value.Length);
            if (Stage == RWStage.Read) value = new float[count];
            for (int i = 0; i < count; i++) Scalar(ref value[i]);
            EndSequence();
        }
        internal override void IntValues(ref int[] value)
        {
            int count = BeginSequence(Stage == RWStage.Read ? 0 : value.Length);
            if (Stage == RWStage.Read) value = new int[count];
            for (int i = 0; i < count; i++) Scalar(ref value[i]);
            EndSequence();
        }
        internal override void BeginComponents(int count)
        { if (Stage == RWStage.Write) { writeDepth++; writer.WriteStartArray(); } else { Expect(JsonToken.StartArray); Advance(); } }
        internal override void EndComponents()
        { if (Stage == RWStage.Write) { writeDepth--; writer.WriteEndArray(); } else { Expect(JsonToken.EndArray); Advance(); } }
        internal override int BeginSequence(int count)
        {
            if (Stage == RWStage.Write)
            {
                Count(count, Limits.MaxItems); writeDepth += 2; writer.WriteStartObject(); WriteProperty("$count"); writer.WriteValue(count);
                WriteProperty("$items"); writer.WriteStartArray(); return count;
            }
            Expect(JsonToken.StartObject); Advance(); Property("$count"); count = Integer(); Count(count, Limits.MaxItems);
            if ((long)count * 2 > Limits.MaxBytes) Throw.Storage("Array exceeds JSON character budget.");
            Property("$items"); Expect(JsonToken.StartArray); Advance(); return count;
        }
        internal override WireKind BeginItem(WireKind kind)
        { if (Stage == RWStage.Read) return CurrentKind(); if (kind == WireKind.Null) writer.WriteNull(); return kind; }
        internal override void EndSequence()
        {
            if (Stage == RWStage.Write) { writeDepth -= 2; writer.WriteEndArray(); writer.WriteEndObject(); }
            else { Expect(JsonToken.EndArray); Advance(); Expect(JsonToken.EndObject); Advance(); }
        }
        void CaptureToken(JsonWriter target)
        {
            if (reader.TokenType == JsonToken.StartObject)
            {
                target.WriteStartObject(); Advance(); var names = new HashSet<string>(StringComparer.Ordinal);
                while (reader.TokenType != JsonToken.EndObject)
                {
                    Expect(JsonToken.PropertyName); string key = (string)reader.Value;
                    if (names.Count >= Limits.MaxFields || !names.Add(key)) Throw.Storage("Duplicate JSON key or field limit.");
                    target.WritePropertyName(key); Advance(); CaptureToken(target);
                }
                target.WriteEndObject(); Advance(); return;
            }
            if (reader.TokenType == JsonToken.StartArray)
            {
                target.WriteStartArray(); Advance(); int count = 0;
                while (reader.TokenType != JsonToken.EndArray)
                {
                    if (++count > Limits.MaxItems) Throw.Storage("JSON array limit.");
                    CaptureToken(target);
                }
                target.WriteEndArray(); Advance(); return;
            }
            CurrentKind(); // Reject end tokens, constructors, undefined and premature EOF.
            target.WriteToken(reader, false); Advance();
        }
        internal override UnknownField Capture(int id, string name, WireKind kind, int depth, RecordHeader? header = null)
        {
            int parentDepth = reader.Depth - (header.HasValue ? 2 : 0);
            string json;
            using (var text = new StringWriter(CultureInfo.InvariantCulture))
            using (var target = new JsonTextWriter(new LimitedWriter(text, Limits.MaxUnknownBytes)) { CloseOutput = false })
            {
                if (header.HasValue)
                {
                    var h = header.Value;
                    target.WriteStartObject(); target.WritePropertyName("$type"); target.WriteValue(h.TypeId);
                    target.WritePropertyName(h.VersionKey); target.WriteValue(h.Version);
                    target.WritePropertyName("$minimumReaderVersion"); target.WriteValue(h.MinimumReader);
                    target.WritePropertyName("$fields"); target.WriteStartObject();
                    var names = new HashSet<string>(StringComparer.Ordinal);
                    while (reader.TokenType == JsonToken.PropertyName)
                    {
                        string key = (string)reader.Value; Advance();
                        if (names.Count >= Limits.MaxFields || !names.Add(key)) Throw.Storage("Duplicate field or field limit.");
                        target.WritePropertyName(key); CaptureToken(target);
                    }
                    Expect(JsonToken.EndObject); Advance(); Expect(JsonToken.EndObject); Advance();
                    target.WriteEndObject(); target.WriteEndObject();
                }
                else CaptureToken(target);
                target.Flush(); json = text.ToString();
            }
            Count(System.Text.Encoding.UTF8.GetByteCount(json), Limits.MaxUnknownBytes);
            return new UnknownField { Id = id, Name = name, Json = json, Format = Format, Opaque = header.HasValue,
                ReadLimits = Limits, ParentDepth = parentDepth };
        }
        internal override void Replay(UnknownField field, int depth)
        {
            if (field.NeedsValidation(Limits, writeDepth))
            {
                using var check = new JsonStorageWire(new StringReader(field.Json), Limits);
                check.reader.MaxDepth = MaxTokenDepth - writeDepth;
                using var discard = new JsonTextWriter(TextWriter.Null);
                check.Advance(); check.CaptureToken(discard);
                if (check.reader.TokenType != JsonToken.None) Throw.Storage("Trailing retained JSON data.");
            }
            WriteProperty(field.Name); writer.WriteRawValue(field.Json);
        }
        public void Dispose() { if (Stage == RWStage.Read) reader.Close(); else writer.Close(); }

        sealed class LimitedReader : TextReader
        {
            readonly TextReader inner; readonly long limit; long total;
            internal LimitedReader(TextReader inner, long limit) { this.inner = inner; this.limit = limit; }
            public override int Read(char[] buffer, int index, int count)
            { int n = inner.Read(buffer, index, count); total += n; if (total > limit) Throw.Storage("JSON character limit."); return n; }
        }
        sealed class LimitedWriter : TextWriter
        {
            readonly TextWriter inner; long remaining;
            int line = 1, column;
            internal int Line => line;
            internal int Column => Math.Max(0, column);
            internal LimitedWriter(TextWriter inner, long limit) { this.inner = inner; remaining = limit; }
            public override System.Text.Encoding Encoding => inner.Encoding;
            public override void Write(char value)
            {
                if (remaining <= 0) Throw.Storage("JSON character limit.");
                inner.Write(value); remaining--;
                // -1 denotes CR, so CRLF counts once without an extra state field.
                if (value == '\r') { line++; column = -1; }
                else if (value == '\n') { if (column != -1) line++; column = 0; }
                else column = Math.Max(0, column) + 1;
            }
            public override void Flush() => inner.Flush();
        }
    }
}
