using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;

namespace DCFApixels.WhimTex.Storage
{
    internal sealed class BinaryStorageWire : StorageWire
    {
        static readonly UTF8Encoding Utf8 = new UTF8Encoding(false, true);
        static readonly byte[] Magic = { 87, 84, 82, 87, 1 };
        readonly byte[] buffer = new byte[16384];
        readonly byte[] textBuffer = new byte[1024];
        Stream stream;
        int offset, length;
        long bytes;
        MemoryStream capture;
        internal override StorageFormat Format => StorageFormat.Binary;
        internal BinaryStorageWire(StorageLimits limits) : base(limits) { }
        internal void Attach(Stream target, RWStage stage)
        {
            if (target == null) Throw.ArgumentNull(nameof(target));
            stream = target;
            if (stage == RWStage.Read ? !stream.CanRead : !stream.CanWrite) Throw.Argument("Stream access.");
            Stage = stage; offset = length = 0; bytes = 0; capture = null;
        }
        internal void Detach() { stream = null; capture = null; offset = length = 0; }
        void Account(int size)
        { bytes += size; if (bytes > Limits.MaxBytes) Throw.Storage("Storage byte limit exceeded."); }
        byte ReadByte()
        {
            if (offset == length)
            {
                length = stream.Read(buffer, 0, buffer.Length); offset = 0;
                if (length == 0) Throw.EndOfStream("Truncated storage stream.");
            }
            Account(1);
            byte value = buffer[offset++];
            if (capture != null)
            {
                if (capture.Length >= Limits.MaxUnknownBytes) Throw.Storage("Unknown data limit exceeded.");
                capture.WriteByte(value);
            }
            return value;
        }
        void WriteByte(byte value)
        {
            Account(1);
            if (offset == buffer.Length) Flush();
            buffer[offset++] = value;
        }
        void Flush() { if (offset > 0) stream.Write(buffer, 0, offset); offset = 0; }
        uint ReadVar()
        {
            // The common tags/counts fit in one or two buffered bytes. Unknown-value
            // capture takes the byte-wise path so its headers are retained verbatim.
            if (capture == null && offset < length)
            {
                byte first = buffer[offset];
                if (first < 128) { offset++; Account(1); return first; }
                if (length - offset >= 2 && buffer[offset + 1] < 128)
                {
                    byte last = buffer[offset + 1]; offset += 2; Account(2);
                    if (last == 0) Throw.Storage("Noncanonical varint.");
                    return (uint)(first & 127) | (uint)last << 7;
                }
                if (length - offset >= 5) return ReadVarBuffered();
            }
            return ReadVarSlow();
        }
        [MethodImpl(MethodImplOptions.NoInlining)]
        uint ReadVarBuffered()
        {
            int start = offset;
            uint result = 0;
            for (int shift = 0; shift <= 28; shift += 7)
            {
                byte b = buffer[offset++];
                if (shift == 28 && b > 15)
                { Account(offset - start); Throw.Storage("Overflowing varint."); }
                result |= (uint)(b & 127) << shift;
                if ((b & 128) == 0)
                {
                    Account(offset - start);
                    if (shift != 0 && b == 0) Throw.Storage("Noncanonical varint.");
                    return result;
                }
            }
            return Throw.Storage<uint>("Invalid varint.");
        }
        [MethodImpl(MethodImplOptions.NoInlining)]
        uint ReadVarSlow()
        {
            uint result = 0;
            for (int shift = 0; shift <= 28; shift += 7)
            {
                byte b = ReadByte();
                if (shift == 28 && b > 15) Throw.Storage("Overflowing varint.");
                result |= (uint)(b & 127) << shift;
                if ((b & 128) == 0)
                {
                    if (shift != 0 && b == 0) Throw.Storage("Noncanonical varint.");
                    return result;
                }
            }
            return Throw.Storage<uint>("Invalid varint.");
        }
        void WriteVar(uint value)
        {
            if (value < 128 && offset < buffer.Length)
            { Account(1); buffer[offset++] = (byte)value; return; }
            if (value < 16384 && buffer.Length - offset >= 2)
            {
                Account(2); buffer[offset++] = (byte)(value | 128); buffer[offset++] = (byte)(value >> 7);
                return;
            }
            WriteVarSlow(value);
        }
        [MethodImpl(MethodImplOptions.NoInlining)]
        void WriteVarSlow(uint value)
        {
            if (buffer.Length - offset >= 5)
            {
                int start = offset;
                while (value >= 128) { buffer[offset++] = (byte)(value | 128); value >>= 7; }
                buffer[offset++] = (byte)value; Account(offset - start);
                return;
            }
            while (value >= 128) { WriteByte((byte)(value | 128)); value >>= 7; }
            WriteByte((byte)value);
        }
        int ReadCount(int maximum)
        { uint value = ReadVar(); if (value > maximum) Throw.Storage("Storage length exceeds limit."); return (int)value; }
        uint Read32()
        {
            // One buffer check for the common path; capture only runs for unknown fields.
            if (capture == null && length - offset >= 4)
            {
                int p = offset; offset += 4; Account(4);
                return (uint)(buffer[p] | buffer[p + 1] << 8 | buffer[p + 2] << 16 | buffer[p + 3] << 24);
            }
            return (uint)(ReadByte() | ReadByte() << 8 | ReadByte() << 16 | ReadByte() << 24);
        }
        void Write32(uint value)
        {
            if (buffer.Length - offset < 4) Flush();
            Account(4); int p = offset; offset += 4;
            buffer[p] = (byte)value; buffer[p + 1] = (byte)(value >> 8);
            buffer[p + 2] = (byte)(value >> 16); buffer[p + 3] = (byte)(value >> 24);
        }
        ulong Read64() { ulong low = Read32(); return low | (ulong)Read32() << 32; }
        void Write64(ulong value) { Write32((uint)value); Write32((uint)(value >> 32)); }
        void Raw(byte[] data, int count, bool read)
        {
            int start = 0;
            while (start < count)
            {
                if (read)
                {
                    if (offset == length)
                    {
                        length = stream.Read(buffer, 0, buffer.Length); offset = 0;
                        if (length == 0) Throw.EndOfStream();
                    }
                    int n = Math.Min(count - start, length - offset);
                    Buffer.BlockCopy(buffer, offset, data, start, n);
                    if (capture != null)
                    {
                        if (capture.Length + n > Limits.MaxUnknownBytes) Throw.Storage("Unknown data limit exceeded.");
                        capture.Write(buffer, offset, n);
                    }
                    offset += n; start += n; Account(n);
                }
                else
                {
                    if (offset == buffer.Length) Flush();
                    int n = Math.Min(count - start, buffer.Length - offset);
                    Buffer.BlockCopy(data, start, buffer, offset, n); offset += n; start += n; Account(n);
                }
            }
        }
        // Numeric payloads have an explicit little-endian layout. Chunk before casting so
        // a large element count cannot overflow the byte span's length. No struct layouts
        // or aligned addresses are assumed; matrices supply their own row-major values.
        [MethodImpl(MethodImplOptions.NoInlining)]
        void Words<T>(Span<T> values) where T : struct
        {
            while (!values.IsEmpty)
            {
                int count = Math.Min(values.Length, buffer.Length / 4);
                TransferBytes(MemoryMarshal.AsBytes(values.Slice(0, count)));
                values = values.Slice(count);
            }
        }
        void TransferBytes(Span<byte> data)
        {
            bool read = Stage == RWStage.Read;
            while (!data.IsEmpty)
            {
                if (read)
                {
                    if (offset == length)
                    {
                        length = stream.Read(buffer, 0, buffer.Length); offset = 0;
                        if (length == 0) Throw.EndOfStream("Truncated storage stream.");
                    }
                    int n = Math.Min(data.Length, length - offset);
                    Account(n);
                    if (capture != null)
                    {
                        if (capture.Length + n > Limits.MaxUnknownBytes) Throw.Storage("Unknown data limit exceeded.");
                        capture.Write(buffer, offset, n);
                    }
                    buffer.AsSpan(offset, n).CopyTo(data); offset += n; data = data.Slice(n);
                }
                else
                {
                    if (offset == buffer.Length) Flush();
                    int n = Math.Min(data.Length, buffer.Length - offset);
                    Account(n);
                    data.Slice(0, n).CopyTo(buffer.AsSpan(offset, n)); offset += n; data = data.Slice(n);
                }
            }
        }
        internal override void Components(Span<float> values)
        {
            // Vectors and matrices do not need the generic block/cast machinery on
            // their first use. Explicit words also preserve NaN payloads and byte order.
            if (values.Length > 16 && BitConverter.IsLittleEndian) { Words(values); return; }
            if (Stage == RWStage.Read)
                for (int i = 0; i < values.Length; i++) values[i] = new Bits { U32 = Read32() }.F32;
            else
                for (int i = 0; i < values.Length; i++) Write32(new Bits { F32 = values[i] }.U32);
        }
        internal override void Components(Span<int> values)
        {
            if (values.Length > 16 && BitConverter.IsLittleEndian) { Words(values); return; }
            if (Stage == RWStage.Read)
                for (int i = 0; i < values.Length; i++) values[i] = (int)Read32();
            else
                for (int i = 0; i < values.Length; i++) Write32((uint)values[i]);
        }
        void GatherText(int count)
        {
            if (length - offset >= count) return;
            int remaining = length - offset;
            Buffer.BlockCopy(buffer, offset, buffer, 0, remaining); offset = 0; length = remaining;
            while (length < count)
            {
                int n = stream.Read(buffer, length, buffer.Length - length);
                if (n == 0) Throw.EndOfStream();
                length += n;
            }
        }
        internal override void BeginFile()
        {
            // WTRW, encoding version 1; independent of record versions.
            foreach (byte b in Magic)
                if (Stage == RWStage.Write) WriteByte(b);
                else if (ReadByte() != b) Throw.Storage("Unknown storage encoding.");
        }
        internal override void EndFile()
        {
            if (Stage == RWStage.Write) Flush();
            else if (offset != length || stream.ReadByte() != -1) Throw.Storage("Trailing storage data.");
        }
        internal override RecordHeader ReadHeader(RecordSchema expected = null)
        {
            // The ordinary root already has a schema. Match its frozen UTF-8 bytes without
            // allocating the same managed type string on every read. Aliases still decode.
            int n = ReadCount(Limits.MaxStringBytes);
            string type = string.Empty;
            if (n > 0)
            {
                byte[] data = n <= textBuffer.Length ? textBuffer : new byte[n];
                Raw(data, n, true);
                bool match = expected != null && expected.TypeBytes.Length == n;
                if (match) for (int i = 0; i < n; i++) if (data[i] != expected.TypeBytes[i]) { match = false; break; }
                type = match ? expected.TypeId : Utf8.GetString(data, 0, n);
            }
            var header = new RecordHeader { TypeId = type, Version = ReadCount(int.MaxValue), MinimumReader = ReadCount(int.MaxValue) };
            if (header.Version < 1 || header.MinimumReader < 1 || header.MinimumReader > header.Version)
                Throw.Storage("Invalid record version.");
            return header;
        }
        internal override void WriteHeader(RecordSchema schema, int version, int minimum, bool type)
        {
            if (type) { WriteVar((uint)schema.TypeBytes.Length); Raw(schema.TypeBytes, schema.TypeBytes.Length, false); }
            else WriteVar(0);
            WriteVar((uint)version); WriteVar((uint)minimum);
        }
        internal override bool NextField(out int id, out string name, out WireKind kind)
        {
            uint tag = ReadVar(); name = null; id = -1; kind = 0;
            if (tag == 0) return false;
            id = checked((int)(tag >> 5) - 1); kind = (WireKind)(tag & 31);
            if (id < 0 || kind < WireKind.Null || kind > WireKind.Int32Array) Throw.Storage("Invalid field tag.");
            return true;
        }
        internal override void WriteField(int id, string name, WireKind kind) => WriteVar(((uint)id + 1) << 5 | (uint)kind);
        internal override void EndRecord() => WriteVar(0);
        internal override void Scalar(ref bool value)
        {
            if (Stage == RWStage.Write) WriteByte(value ? (byte)1 : (byte)0);
            else { byte b = ReadByte(); if (b > 1) Throw.Storage("Invalid Boolean."); value = b == 1; }
        }
        internal override void Scalar(ref int value) { if (Stage == RWStage.Write) Write32((uint)value); else value = (int)Read32(); }
        internal override void Scalar(ref uint value) { if (Stage == RWStage.Write) Write32(value); else value = Read32(); }
        internal override void Scalar(ref long value) { if (Stage == RWStage.Write) Write64((ulong)value); else value = (long)Read64(); }
        internal override void Scalar(ref ulong value) { if (Stage == RWStage.Write) Write64(value); else value = Read64(); }
        [StructLayout(LayoutKind.Explicit)] struct Bits
        {
            [FieldOffset(0)] internal uint U32;
            [FieldOffset(0)] internal float F32;
            [FieldOffset(0)] internal ulong U64;
            [FieldOffset(0)] internal double F64;
        }
        internal override void Scalar(ref float value)
        { if (Stage == RWStage.Write) Write32(new Bits { F32 = value }.U32); else value = new Bits { U32 = Read32() }.F32; }
        internal override void Scalar(ref double value)
        { if (Stage == RWStage.Write) Write64(new Bits { F64 = value }.U64); else value = new Bits { U64 = Read64() }.F64; }
        internal override void Text(ref string value)
        {
            if (Stage == RWStage.Write)
            {
                // At most 42 UTF-16 code units need at most 126 UTF-8 bytes. The
                // canonical length prefix is therefore exactly one byte: encode once,
                // validate actual lengths, then commit the prefix and payload together.
                if (value.Length <= 42 && buffer.Length - offset >= value.Length * 3 + 1)
                {
                    int count = Utf8.GetBytes(value, 0, value.Length, buffer, offset + 1);
                    Count(count, Limits.MaxStringBytes); Account(count + 1);
                    buffer[offset] = (byte)count; offset += count + 1;
                    return;
                }
                int n = Utf8.GetByteCount(value); Count(n, Limits.MaxStringBytes); WriteVar((uint)n);
                if (n <= buffer.Length)
                {
                    if (buffer.Length - offset < n) Flush();
                    Account(n); Utf8.GetBytes(value, 0, value.Length, buffer, offset); offset += n;
                    return;
                }
                byte[] data = n <= textBuffer.Length ? textBuffer : new byte[n];
                Utf8.GetBytes(value, 0, value.Length, data, 0); Raw(data, n, false);
            }
            else
            {
                int n = ReadCount(Limits.MaxStringBytes);
                if (n == 0) { value = string.Empty; return; }
                if (capture == null && n <= buffer.Length)
                {
                    GatherText(n); Account(n);
                    value = Utf8.GetString(buffer, offset, n); offset += n;
                    return;
                }
                byte[] data = n <= textBuffer.Length ? textBuffer : new byte[n];
                Raw(data, n, true); value = Utf8.GetString(data, 0, n);
            }
        }
        internal override void Bytes(ref byte[] value)
        {
            if (Stage == RWStage.Write) { Count(value.Length, Limits.MaxBlobBytes); WriteVar((uint)value.Length); Raw(value, value.Length, false); }
            else { int n = ReadCount(Limits.MaxBlobBytes); value = new byte[n]; Raw(value, n, true); }
        }
        internal override void FloatValues(ref float[] value)
        {
            if (Stage == RWStage.Write)
            {
                Count(value.Length, Limits.MaxItems); WriteVar((uint)value.Length);
            }
            else
            {
                int n = ReadCount(Limits.MaxItems); value = new float[n];
            }
            Components(value.AsSpan());
        }
        internal override void IntValues(ref int[] value)
        {
            if (Stage == RWStage.Write)
            {
                Count(value.Length, Limits.MaxItems); WriteVar((uint)value.Length);
            }
            else
            {
                int n = ReadCount(Limits.MaxItems); value = new int[n];
            }
            Components(value.AsSpan());
        }
        internal override void BeginComponents(int count) { }
        internal override void EndComponents() { }
        internal override int BeginSequence(int count)
        {
            if (Stage == RWStage.Write) { Count(count, Limits.MaxItems); WriteVar((uint)count); return count; }
            return ReadCount(Limits.MaxItems);
        }
        internal override WireKind BeginItem(WireKind kind)
        {
            if (Stage == RWStage.Write) { WriteByte((byte)kind); return kind; }
            kind = (WireKind)ReadByte();
            if (kind < WireKind.Null || kind > WireKind.Int32Array) Throw.Storage("Invalid item kind.");
            return kind;
        }
        internal override void EndSequence() { }
        void Skip(WireKind kind, int depth)
        {
            if (depth > Limits.MaxDepth) Throw.Storage("Storage nesting limit exceeded.");
            int count;
            switch (kind)
            {
                case WireKind.Null: return;
                case WireKind.Bool: bool b = false; Scalar(ref b); return;
                case WireKind.Int32: case WireKind.UInt32: case WireKind.Float32: count = 4; break;
                case WireKind.Int64: case WireKind.UInt64: case WireKind.Float64: case WireKind.Float2: case WireKind.Int2: count = 8; break;
                case WireKind.Float3: case WireKind.Int3: count = 12; break;
                case WireKind.Float4: case WireKind.Decimal: count = 16; break;
                case WireKind.Matrix4: count = 64; break;
                case WireKind.String: count = ReadCount(Limits.MaxStringBytes); break;
                case WireKind.Bytes: count = ReadCount(Limits.MaxBlobBytes); break;
                case WireKind.Float32Array: case WireKind.Int32Array: count = checked(ReadCount(Limits.MaxItems) * 4); break;
                case WireKind.Record: ReadHeader(); SkipRecord(depth + 1); return;
                case WireKind.Sequence:
                    count = ReadCount(Limits.MaxItems);
                    for (int i = 0; i < count; i++) Skip(BeginItem(0), depth + 1);
                    return;
                default: Throw.Storage("Unknown wire kind."); return;
            }
            CaptureBytes(count);
        }
        void CaptureBytes(int count)
        {
            if (capture != null)
            {
                long required = capture.Length + count;
                if (required > Limits.MaxUnknownBytes) Throw.Storage("Unknown data limit exceeded.");
                // Grow only as bytes arrive: a truncated stream must not force an
                // allocation proportional to its unverified declared payload length.
            }
            while (count > 0)
            {
                if (offset == length)
                {
                    length = stream.Read(buffer, 0, buffer.Length); offset = 0;
                    if (length == 0) Throw.EndOfStream("Truncated storage stream.");
                }
                int n = Math.Min(count, length - offset); Account(n);
                if (capture != null) capture.Write(buffer, offset, n);
                offset += n; count -= n;
            }
        }
        void SkipRecord(int depth)
        {
            if (depth > Limits.MaxDepth) Throw.Storage("Storage nesting limit exceeded.");
            int count = 0;
            var seen = new HashSet<int>();
            while (NextField(out int id, out _, out var kind))
            {
                if (++count > Limits.MaxFields || !seen.Add(id)) Throw.Storage("Duplicate field or field limit.");
                Skip(kind, depth);
            }
        }
        internal override UnknownField Capture(int id, string name, WireKind kind, int depth, RecordHeader? header = null)
        {
            using (var saved = new MemoryStream())
            {
                // Reconstruct only the already-consumed canonical prefix. It has already
                // been charged to the input byte budget; payload headers/data are captured
                // by the normal validated reader. No second wire or IO buffers are needed.
                WriteCapturedVar(saved, ((uint)id + 1) << 5 | (uint)kind);
                if (header.HasValue)
                {
                    string type = header.Value.TypeId; int n = Utf8.GetByteCount(type);
                    Count(n, Limits.MaxStringBytes); WriteCapturedVar(saved, (uint)n);
                    byte[] data = n <= textBuffer.Length ? textBuffer : new byte[n];
                    Utf8.GetBytes(type, 0, type.Length, data, 0); saved.Write(data, 0, n);
                    WriteCapturedVar(saved, (uint)header.Value.Version); WriteCapturedVar(saved, (uint)header.Value.MinimumReader);
                }
                if (saved.Length > Limits.MaxUnknownBytes) Throw.Storage("Unknown data limit exceeded.");
                capture = saved;
                try { if (header.HasValue) SkipRecord(depth + 1); else Skip(kind, depth); }
                finally { capture = null; }
                return new UnknownField { Id = id, Name = name, Format = Format, Binary = saved.ToArray(), Opaque = header.HasValue };
            }
        }
        static void WriteCapturedVar(MemoryStream target, uint value)
        { while (value >= 128) { target.WriteByte((byte)(value | 128)); value >>= 7; } target.WriteByte((byte)value); }
        internal override void Replay(UnknownField field) => Raw(field.Binary, field.Binary.Length, false);
    }
}
