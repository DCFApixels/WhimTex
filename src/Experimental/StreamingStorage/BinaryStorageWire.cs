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
        static readonly byte[] Magic = { 87, 84, 82, 87, 2 };
        readonly byte[] buffer = new byte[16384];
        byte[] textBuffer;
        Stream stream;
        int offset, length;
        long bytes;
        MemoryStream capture;
        internal override StorageFormat Format => StorageFormat.Binary;
        internal BinaryStorageWire(StorageLimits limits) : base(limits) { }
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal override string CapturePosition(Exception error)
        {
            error.Data["StorageByteOffset"] = bytes;
            return "Binary byte offset " + bytes.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }
        internal void Attach(Stream target, RWStage stage)
        {
            if (target == null) Throw.ArgumentNull(nameof(target));
            stream = target;
            if (stage == RWStage.Read ? !stream.CanRead : !stream.CanWrite) Throw.Argument("Stream access.");
            Stage = stage; offset = length = 0; bytes = 0; capture = null;
        }
        internal void Detach() { stream = null; capture = null; offset = length = 0; }
        byte[] TextBuffer(int size) => size <= 1024 ? textBuffer ?? (textBuffer = new byte[1024]) : new byte[size];
        void Account(int size)
        { RequireBytes(size); bytes += size; }
        void RequireBytes(long size)
        { if (size > Limits.MaxBytes - bytes) Throw.Storage("Storage byte limit exceeded."); }
        void Fill()
        {
            length = stream.Read(buffer, 0, buffer.Length); offset = 0;
            if (length == 0) Throw.EndOfStream("Truncated storage stream.");
        }
        byte ReadByte()
        {
            if (offset == length) Fill();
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
            }
            return ReadVarSlow();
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
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        uint WordAt(int p) => (uint)(buffer[p] | buffer[p + 1] << 8 | buffer[p + 2] << 16 | buffer[p + 3] << 24);
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        void WordAt(int p, uint value)
        {
            buffer[p] = (byte)value; buffer[p + 1] = (byte)(value >> 8);
            buffer[p + 2] = (byte)(value >> 16); buffer[p + 3] = (byte)(value >> 24);
        }
        ulong Read64()
        {
            if (capture == null && length - offset >= 8)
            { Account(8); int p = offset; offset += 8; return WordAt(p) | (ulong)WordAt(p + 4) << 32; }
            ulong low = Read32(); return low | (ulong)Read32() << 32;
        }
        void Write64(ulong value)
        {
            if (buffer.Length - offset < 8) Flush();
            Account(8); int p = offset; offset += 8; WordAt(p, (uint)value); WordAt(p + 4, (uint)(value >> 32));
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
                    if (offset == length) Fill();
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
            if (values.Length > 16 && BitConverter.IsLittleEndian) { Words(values); return; }
            if (values.Length <= 16)
            {
                int size = values.Length * 4;
                if (Stage == RWStage.Write)
                {
                    if (buffer.Length - offset < size) Flush();
                    Account(size);
                    for (int i = 0, p = offset; i < values.Length; i++, p += 4) WordAt(p, new Bits { F32 = values[i] }.U32);
                    offset += size; return;
                }
                if (capture == null && length - offset >= size)
                {
                    Account(size);
                    for (int i = 0, p = offset; i < values.Length; i++, p += 4) values[i] = new Bits { U32 = WordAt(p) }.F32;
                    offset += size; return;
                }
            }
            if (Stage == RWStage.Read)
                for (int i = 0; i < values.Length; i++) values[i] = new Bits { U32 = Read32() }.F32;
            else
                for (int i = 0; i < values.Length; i++) Write32(new Bits { F32 = values[i] }.U32);
        }
        internal override void Components(Span<int> values)
        {
            if (values.Length > 16 && BitConverter.IsLittleEndian) { Words(values); return; }
            if (values.Length <= 16)
            {
                int size = values.Length * 4;
                if (Stage == RWStage.Write)
                {
                    if (buffer.Length - offset < size) Flush();
                    Account(size);
                    for (int i = 0, p = offset; i < values.Length; i++, p += 4) WordAt(p, (uint)values[i]);
                    offset += size; return;
                }
                if (capture == null && length - offset >= size)
                {
                    Account(size);
                    for (int i = 0, p = offset; i < values.Length; i++, p += 4) values[i] = (int)WordAt(p);
                    offset += size; return;
                }
            }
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
            try
            {
                while (length < count)
                {
                    int n = stream.Read(buffer, length, buffer.Length - length);
                    if (n == 0) Throw.EndOfStream();
                    length += n;
                }
            }
            // The unfinished text has not reached Account yet. Include bytes actually received
            // when reporting truncation/IO failure; the failed operation cannot resume.
            catch (Exception) when (AccountIncompleteText()) { throw; }
        }
        [MethodImpl(MethodImplOptions.NoInlining)]
        bool AccountIncompleteText() { bytes += length; return false; }
        internal override void BeginFile()
        {
            // WTRW, encoding version 2; independent of record versions. No v1 reader.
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
            RequireBytes(n);
            string type = string.Empty;
            if (n > 0)
            {
                byte[] data;
                int start;
                if (capture == null && n <= length - offset)
                { data = buffer; start = offset; Account(n); offset += n; }
                else
                { data = TextBuffer(n); start = 0; TransferBytes(data.AsSpan(0, n)); }
                bool match = expected != null && expected.TypeBytes.Length == n;
                if (match) for (int i = 0; i < n; i++) if (data[start + i] != expected.TypeBytes[i]) { match = false; break; }
                type = match ? expected.TypeId : Utf8.GetString(data, start, n);
            }
            var header = new RecordHeader { TypeId = type, Version = ReadCount(int.MaxValue), MinimumReader = ReadCount(int.MaxValue) };
            if (header.Version < 1 || header.MinimumReader < 1 || header.MinimumReader > header.Version)
                Throw.Storage("Invalid record version.");
            return header;
        }
        internal override void WriteHeader(RecordSchema schema, int version, int minimum, bool type, string typeReference = null)
        {
            if (type && typeReference != null) Text(ref typeReference);
            else if (type) { Count(schema.TypeBytes.Length, Limits.MaxStringBytes); WriteVar((uint)schema.TypeBytes.Length); TransferBytes(schema.TypeBytes.AsSpan()); }
            else WriteVar(0);
            WriteVar((uint)version); WriteVar((uint)minimum);
        }
        internal override bool NextField(out int id, out string name, out WireKind kind)
        {
            uint tag = ReadVar(); name = null; id = -1; kind = 0;
            if (tag == 0) return false;
            id = checked((int)(tag >> 5) - 1); kind = (WireKind)(tag & 31);
            if (id < 0 || !ValidKind(kind)) Throw.Storage("Invalid field tag.");
            return true;
        }
        internal override void WriteField(int id, string name, WireKind kind) => WriteVar(((uint)id + 1) << 5 | (uint)kind);
        internal override void EndRecord() => WriteVar(0);
        static bool ValidKind(WireKind kind) => kind >= WireKind.Null && kind <= WireKind.Int32Array || kind == WireKind.Extended;
        internal override void Raw(Span<byte> value, bool lengthPrefix)
        {
            Count(value.Length, Limits.MaxBlobBytes);
            if (lengthPrefix)
            {
                if (Stage == RWStage.Write) WriteVar((uint)value.Length);
                else if (ReadCount(Limits.MaxBlobBytes) != value.Length) Throw.Storage("Raw block size does not match the destination.");
            }
            RequireBytes(value.Length); TransferBytes(value);
        }
        internal override void BeginExtended(uint layoutId, int byteCount)
        {
            Count(byteCount, Limits.MaxBlobBytes);
            if (Stage == RWStage.Write) { WriteVar(layoutId); WriteVar((uint)byteCount); }
            else
            {
                if (ReadVar() != layoutId) Throw.Storage("Wrong StorageLayout ID.");
                if (ReadCount(Limits.MaxBlobBytes) != byteCount) Throw.Storage("Wrong StorageLayout payload size.");
            }
            RequireBytes(byteCount);
        }
        internal override void EndExtended() { }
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
                int n = Utf8.GetByteCount(value); Count(n, Limits.MaxStringBytes); WriteVar((uint)n);
                if (n <= buffer.Length)
                {
                    if (buffer.Length - offset < n) Flush();
                    Account(n); Utf8.GetBytes(value, 0, value.Length, buffer, offset); offset += n;
                    return;
                }
                byte[] data = new byte[n];
                Utf8.GetBytes(value, 0, value.Length, data, 0); TransferBytes(data.AsSpan());
            }
            else
            {
                int n = ReadCount(Limits.MaxStringBytes);
                RequireBytes(n);
                if (n == 0) { value = string.Empty; return; }
                if (capture == null && n <= buffer.Length)
                {
                    GatherText(n); Account(n);
                    value = Utf8.GetString(buffer, offset, n); offset += n;
                    return;
                }
                byte[] data = TextBuffer(n);
                TransferBytes(data.AsSpan(0, n)); value = Utf8.GetString(data, 0, n);
            }
        }
        internal override void Bytes(ref byte[] value)
        {
            if (Stage == RWStage.Write) { Count(value.Length, Limits.MaxBlobBytes); WriteVar((uint)value.Length); TransferBytes(value.AsSpan(0, value.Length)); }
            else { int n = ReadCount(Limits.MaxBlobBytes); RequireBytes(n); value = new byte[n]; TransferBytes(value.AsSpan()); }
        }
        internal override void FloatValues(ref float[] value)
        {
            int n = BeginSequence(Stage == RWStage.Read ? 0 : value.Length);
            RequireBytes((long)n * 4);
            if (Stage == RWStage.Read) value = new float[n];
            Components(value.AsSpan());
        }
        internal override void IntValues(ref int[] value)
        {
            int n = BeginSequence(Stage == RWStage.Read ? 0 : value.Length);
            RequireBytes((long)n * 4);
            if (Stage == RWStage.Read) value = new int[n];
            Components(value.AsSpan());
        }
        internal override void BeginComponents(int count) { }
        internal override void EndComponents() { }
        internal override int BeginSequence(int count)
        {
            if (Stage == RWStage.Write) { Count(count, Limits.MaxItems); WriteVar((uint)count); return count; }
            count = ReadCount(Limits.MaxItems); RequireBytes(count); return count;
        }
        internal override WireKind BeginItem(WireKind kind)
        {
            if (Stage == RWStage.Write) { WriteByte((byte)kind); return kind; }
            kind = (WireKind)ReadByte();
            if (!ValidKind(kind)) Throw.Storage("Invalid item kind.");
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
                case WireKind.Float4: count = 16; break;
                case WireKind.Decimal:
                    Read32(); Read32(); Read32(); uint flags = Read32();
                    if ((flags & 0x7f00ffffu) != 0 || ((flags >> 16) & 255) > 28) Throw.Storage("Invalid decimal flags.");
                    return;
                case WireKind.Matrix4: count = 64; break;
                case WireKind.String: CaptureBytes(ReadCount(Limits.MaxStringBytes), Utf8.GetDecoder()); return;
                case WireKind.Bytes: count = ReadCount(Limits.MaxBlobBytes); break;
                case WireKind.Extended:
                    if (ReadVar() < 32) Throw.Storage("Invalid extended StorageLayout ID.");
                    count = ReadCount(Limits.MaxBlobBytes); break;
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
        void CaptureBytes(int count, Decoder decoder = null)
        {
            RequireBytes(count);
            Span<char> chars = decoder == null ? Span<char>.Empty : stackalloc char[514];
            if (capture != null)
            {
                long required = capture.Length + count;
                if (required > Limits.MaxUnknownBytes) Throw.Storage("Unknown data limit exceeded.");
                // Grow only as bytes arrive: a truncated stream must not force an
                // allocation proportional to its unverified declared payload length.
            }
            while (count > 0)
            {
                if (offset == length) Fill();
                int n = Math.Min(count, length - offset);
                // GetChars advances decoder state across fragmented UTF-8 symbols;
                // GetCharCount only measures and must not be used for this validation.
                if (decoder != null)
                {
                    n = Math.Min(n, 512);
                    decoder.GetChars(buffer.AsSpan(offset, n), chars, count == n);
                }
                Account(n);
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
                    byte[] data = TextBuffer(n);
                    Utf8.GetBytes(type, 0, type.Length, data, 0); saved.Write(data, 0, n);
                    WriteCapturedVar(saved, (uint)header.Value.Version); WriteCapturedVar(saved, (uint)header.Value.MinimumReader);
                }
                if (saved.Length > Limits.MaxUnknownBytes) Throw.Storage("Unknown data limit exceeded.");
                capture = saved;
                try { if (header.HasValue) SkipRecord(depth + 1); else Skip(kind, depth); }
                finally { capture = null; }
                return new UnknownField { Id = id, Name = name, Format = Format, Binary = saved.ToArray(), Opaque = header.HasValue,
                    ReadLimits = Limits, ParentDepth = depth };
            }
        }
        static void WriteCapturedVar(MemoryStream target, uint value)
        { while (value >= 128) { target.WriteByte((byte)(value | 128)); value >>= 7; } target.WriteByte((byte)value); }
        internal override void Replay(UnknownField field, int depth)
        {
            if (field.NeedsValidation(Limits, depth))
            {
                using var input = new MemoryStream(field.Binary, false);
                var check = new BinaryStorageWire(Limits); check.Attach(input, RWStage.Read);
                if (!check.NextField(out int id, out _, out var kind) || id != field.Id) Throw.Storage("Invalid retained field ID.");
                check.Skip(kind, depth); check.EndFile();
            }
            TransferBytes(field.Binary.AsSpan());
        }
    }
}
