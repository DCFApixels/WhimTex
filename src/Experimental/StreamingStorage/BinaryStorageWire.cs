using System;
using System.Collections.Generic;
using System.IO;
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
            stream = target ?? throw new ArgumentNullException(nameof(target));
            if (stage == RWStage.Read ? !stream.CanRead : !stream.CanWrite) throw new ArgumentException("Stream access.");
            Stage = stage; offset = length = 0; bytes = 0; capture = null;
        }
        internal void Detach() { stream = null; capture = null; offset = length = 0; }
        void Account(int size)
        { bytes += size; if (bytes > Limits.MaxBytes) throw new StorageException("Storage byte limit exceeded."); }
        byte ReadByte()
        {
            if (offset == length)
            {
                length = stream.Read(buffer, 0, buffer.Length); offset = 0;
                if (length == 0) throw new EndOfStreamException("Truncated storage stream.");
            }
            Account(1);
            byte value = buffer[offset++];
            if (capture != null)
            {
                if (capture.Length >= Limits.MaxUnknownBytes) throw new StorageException("Unknown data limit exceeded.");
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
            uint result = 0;
            for (int shift = 0; shift <= 28; shift += 7)
            {
                byte b = ReadByte();
                if (shift == 28 && b > 15) throw new StorageException("Overflowing varint.");
                result |= (uint)(b & 127) << shift;
                if ((b & 128) == 0)
                {
                    if (shift != 0 && b == 0) throw new StorageException("Noncanonical varint.");
                    return result;
                }
            }
            throw new StorageException("Invalid varint.");
        }
        void WriteVar(uint value)
        { while (value >= 128) { WriteByte((byte)(value | 128)); value >>= 7; } WriteByte((byte)value); }
        int ReadCount(int maximum)
        { uint value = ReadVar(); if (value > maximum) throw new StorageException("Storage length exceeds limit."); return (int)value; }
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
                        if (length == 0) throw new EndOfStreamException();
                    }
                    int n = Math.Min(count - start, length - offset);
                    Buffer.BlockCopy(buffer, offset, data, start, n);
                    if (capture != null)
                    {
                        if (capture.Length + n > Limits.MaxUnknownBytes) throw new StorageException("Unknown data limit exceeded.");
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
        internal override void BeginFile()
        {
            // WTRW, encoding version 1; independent of record versions.
            foreach (byte b in Magic)
                if (Stage == RWStage.Write) WriteByte(b);
                else if (ReadByte() != b) throw new StorageException("Unknown storage encoding.");
        }
        internal override void EndFile()
        {
            if (Stage == RWStage.Write) Flush();
            else if (offset != length || stream.ReadByte() != -1) throw new StorageException("Trailing storage data.");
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
                throw new StorageException("Invalid record version.");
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
            if (id < 0 || kind < WireKind.Null || kind > WireKind.Int32Array) throw new StorageException("Invalid field tag.");
            return true;
        }
        internal override void WriteField(int id, string name, WireKind kind) => WriteVar(((uint)id + 1) << 5 | (uint)kind);
        internal override void EndRecord() => WriteVar(0);
        internal override void Scalar(ref bool value)
        {
            if (Stage == RWStage.Write) WriteByte(value ? (byte)1 : (byte)0);
            else { byte b = ReadByte(); if (b > 1) throw new StorageException("Invalid Boolean."); value = b == 1; }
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
                int n = Utf8.GetByteCount(value); Count(n, Limits.MaxStringBytes); WriteVar((uint)n);
                byte[] data = n <= textBuffer.Length ? textBuffer : new byte[n];
                Utf8.GetBytes(value, 0, value.Length, data, 0); Raw(data, n, false);
            }
            else
            {
                int n = ReadCount(Limits.MaxStringBytes);
                if (n == 0) { value = string.Empty; return; }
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
                for (int i = 0; i < value.Length; i++) Write32(new Bits { F32 = value[i] }.U32);
            }
            else
            {
                int n = ReadCount(Limits.MaxItems); value = new float[n];
                for (int i = 0; i < n; i++) value[i] = new Bits { U32 = Read32() }.F32;
            }
        }
        internal override void IntValues(ref int[] value)
        {
            if (Stage == RWStage.Write)
            {
                Count(value.Length, Limits.MaxItems); WriteVar((uint)value.Length);
                for (int i = 0; i < value.Length; i++) Write32((uint)value[i]);
            }
            else
            {
                int n = ReadCount(Limits.MaxItems); value = new int[n];
                for (int i = 0; i < n; i++) value[i] = (int)Read32();
            }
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
            if (kind < WireKind.Null || kind > WireKind.Int32Array) throw new StorageException("Invalid item kind.");
            return kind;
        }
        internal override void EndSequence() { }
        void Skip(WireKind kind, int depth)
        {
            if (depth > Limits.MaxDepth) throw new StorageException("Storage nesting limit exceeded.");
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
                default: throw new StorageException("Unknown wire kind.");
            }
            for (int i = 0; i < count; i++) ReadByte();
        }
        void SkipRecord(int depth)
        {
            if (depth > Limits.MaxDepth) throw new StorageException("Storage nesting limit exceeded.");
            int count = 0;
            var seen = new HashSet<int>();
            while (NextField(out int id, out _, out var kind))
            {
                if (++count > Limits.MaxFields || !seen.Add(id)) throw new StorageException("Duplicate field or field limit.");
                Skip(kind, depth);
            }
        }
        internal override UnknownField Capture(int id, string name, WireKind kind, int depth, RecordHeader? header = null)
        {
            using (var saved = new MemoryStream())
            {
                // Store the complete value, including the field tag. No seek in the input.
                var prefix = new BinaryStorageWire(Limits); prefix.Attach(saved, RWStage.Write);
                prefix.WriteField(id, null, kind);
                if (header.HasValue)
                {
                    string type = header.Value.TypeId; prefix.Text(ref type);
                    prefix.WriteVar((uint)header.Value.Version); prefix.WriteVar((uint)header.Value.MinimumReader);
                }
                prefix.Flush(); capture = saved;
                try { if (header.HasValue) SkipRecord(depth + 1); else Skip(kind, depth); }
                finally { capture = null; }
                return new UnknownField { Id = id, Name = name, Format = Format, Binary = saved.ToArray(), Opaque = header.HasValue };
            }
        }
        internal override void Replay(UnknownField field) => Raw(field.Binary, field.Binary.Length, false);
    }
}
