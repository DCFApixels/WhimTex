using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace DCFApixels.WhimTex.Storage
{
    /// <summary>One forward cursor. Next reads actual IDs; writing visits slots until EndWrite.</summary>
    public sealed partial class ReadWriter
    {
        readonly StorageRegistry registry;
        StorageWire wire;
        Frame[] frames = new Frame[8];
        int depth;
        long unknownBytes;
        int unknownFields, opaqueTypes, futureRecords;
        internal StorageReadReport Report => new StorageReadReport(unknownFields, opaqueTypes, futureRecords);
        struct Frame
        {
            internal RecordSchema Schema;
            internal RecordLayout Layout;
            internal ExtensionData Extensions;
            internal int Id, Version, StoredVersion, Minimum, Count, FieldsWritten;
            internal string Name;
            internal WireKind Kind;
            internal bool Active, Consumed, EndRequested, Finished, Item;
            internal ulong Seen;
            internal HashSet<int> LargeIds;
            internal HashSet<string> JsonNames;
        }
        internal ReadWriter(StorageRegistry registry) { this.registry = registry; }
        internal void Attach(StorageWire backend) { wire = backend; depth = 0; unknownBytes = 0; unknownFields = opaqueTypes = futureRecords = 0; }
        internal void Reset() { Array.Clear(frames, 0, frames.Length); depth = 0; wire = null; }
        public RWStage Stage => wire.Stage;
        public bool IsReading => Stage == RWStage.Read;
        public int FieldID => Current.Id;
        public int Version => Current.Version;
        /// <summary>May exceed Version when reading a forward-compatible optional extension.</summary>
        public int StoredVersion => Current.StoredVersion;
        public bool IsFullyUnderstood => Current.Extensions == null || Current.Extensions.IsFullyUnderstood;
        ref Frame Current
        {
            get { if (depth == 0) Throw.InvalidOperation("No record scope."); return ref frames[depth - 1]; }
        }
        void Push(RecordSchema schema, RecordLayout layout, int version, int minimum, ExtensionData extensions, bool item = false)
        {
            if (depth >= wire.Limits.MaxDepth) Throw.Storage("Storage nesting limit exceeded.");
            if (depth == frames.Length) Array.Resize(ref frames, Math.Min(frames.Length * 2, wire.Limits.MaxDepth));
            frames[depth++] = new Frame { Schema = schema, Layout = layout, Version = layout != null ? layout.Version : version, StoredVersion = version,
                Minimum = minimum, Extensions = extensions, Id = -1, Item = item };
        }
        void Pop() { frames[--depth] = default; }
        static bool Seen(ref Frame frame, int id)
        {
            if (id < 0) return false;
            if (id < 64)
            { ulong bit = 1UL << id; bool seen = (frame.Seen & bit) != 0; frame.Seen |= bit; return seen; }
            return SeenLarge(ref frame, id);
        }
        [MethodImpl(MethodImplOptions.NoInlining)]
        static bool SeenLarge(ref Frame frame, int id)
        {
            if (frame.LargeIds == null) frame.LargeIds = new HashSet<int>();
            return !frame.LargeIds.Add(id);
        }
        static bool WasWritten(ref Frame frame, int id)
            => id >= 0 && (id < 64 ? (frame.Seen & (1UL << id)) != 0 : frame.LargeIds != null && frame.LargeIds.Contains(id));

        public bool Next()
        {
            ref var frame = ref Current;
            if (frame.Item) Throw.InvalidOperation("An item delegate transfers exactly one value.");
            if (frame.Finished) return false;
            if (IsReading) return NextRead(ref frame);
            if (frame.EndRequested) return EndRecord(ref frame);
            if ((long)frame.Count++ > wire.Limits.MaxFields) Throw.Storage("Missing EndWrite or excessively sparse field IDs.");
            frame.Id++; frame.Name = frame.Layout.Name(frame.Id); frame.Active = true; frame.Consumed = false;
            return true;
        }

        // Keep reading, JSON names and opaque data out of the ordinary writer's JIT path.
        [MethodImpl(MethodImplOptions.NoInlining)]
        bool NextRead(ref Frame frame)
        {
            if (frame.Active && !frame.Consumed) PreservePending();
            if (!wire.NextField(out int id, out string name, out var kind))
            { frame.Finished = true; frame.Active = false; return false; }
            if (++frame.Count > wire.Limits.MaxFields) Throw.Storage("Too many fields.");
            if (wire.Format == StorageFormat.Json) id = JsonFieldId(ref frame, name);
            if (Seen(ref frame, id)) Throw.Storage("Duplicate field ID: " + id);
            frame.Id = id; frame.Name = name; frame.Kind = kind; frame.Active = true; frame.Consumed = false;
            return true;
        }
        [MethodImpl(MethodImplOptions.NoInlining)]
        static int JsonFieldId(ref Frame frame, string name)
        {
            if (frame.JsonNames == null) frame.JsonNames = new HashSet<string>(StringComparer.Ordinal);
            if (!frame.JsonNames.Add(name)) Throw.Storage("Duplicate JSON key: " + name);
            return frame.Layout.Id(name);
        }
        bool EndRecord(ref Frame frame)
        {
            if (frame.Extensions != null) ReplayExtensions(ref frame);
            wire.EndRecord(); frame.Finished = true; frame.Active = false; return false;
        }
        [MethodImpl(MethodImplOptions.NoInlining)]
        void ReplayExtensions(ref Frame frame)
        {
            foreach (var field in frame.Extensions.Fields)
            {
                if (field.Format != wire.Format) Throw.Storage("Unknown data cannot be converted to another encoding. Retain the original format.");
                if (!WasWritten(ref frame, field.Id))
                {
                    if (++frame.FieldsWritten > wire.Limits.MaxFields) Throw.Storage("Too many output fields.");
                    unknownBytes += field.Binary != null ? field.Binary.Length : System.Text.Encoding.UTF8.GetByteCount(field.Json);
                    if (unknownBytes > wire.Limits.MaxUnknownBytes) Throw.Storage("Total unknown data limit exceeded.");
                    wire.Replay(field);
                }
            }
        }

        /// <summary>No-op while reading: unknown future fields do not terminate a record.</summary>
        public void EndWrite() { if (!IsReading) Current.EndRequested = true; }

        [MethodImpl(MethodImplOptions.NoInlining)]
        void PreservePending()
        {
            ref var frame = ref Current;
            if (!frame.Active || frame.Consumed) return;
            AddUnknown(wire.Capture(frame.Id, frame.Name, frame.Kind, depth)); frame.Consumed = true;
        }
        void AddUnknown(UnknownField field)
        {
            unknownBytes += field.Binary != null ? field.Binary.Length : System.Text.Encoding.UTF8.GetByteCount(field.Json);
            unknownFields++; if (field.Opaque) opaqueTypes++;
            if (unknownBytes > wire.Limits.MaxUnknownBytes) Throw.Storage("Total unknown data limit exceeded.");
            ref var frame = ref Current;
            if (frame.Extensions == null) frame.Extensions = new ExtensionData { SourceVersion = frame.StoredVersion, MinimumReader = frame.Minimum };
            frame.Extensions.Fields.Add(field);
        }
        bool Begin(WireKind kind)
        {
            ref var frame = ref Current;
            if (!frame.Active || frame.Consumed || frame.Finished) Throw.InvalidOperation("No pending field, or field transferred twice.");
            if (IsReading)
            {
                if (!wire.Matches(frame.Kind, kind)) Throw.Storage("Wrong wire type for field " + frame.Id);
            }
            else BeginWrite(ref frame, kind);
            frame.Consumed = true; return true;
        }
        void BeginWrite(ref Frame frame, WireKind kind)
        {
            if (!frame.Item)
            {
                if (frame.Name == null) Throw.Storage("Field " + frame.Id + " has no frozen key in version " + frame.Version);
                if (Seen(ref frame, frame.Id)) Throw.Storage("Duplicate field.");
                if (++frame.FieldsWritten > wire.Limits.MaxFields) Throw.Storage("Too many output fields.");
                wire.WriteField(frame.Id, frame.Name, kind);
            }
            else wire.BeginItem(kind);
        }
        bool Null(bool writingNull)
        {
            if (IsReading ? Current.Kind == WireKind.Null : writingNull)
            { Begin(WireKind.Null); if (IsReading) wire.ReadNull(); return true; }
            return false;
        }
        internal T ReadRecord<T>(RecordSchema<T> schema, RecordHeader header) where T : ITransferable
        {
            var layout = ReadLayout(schema, header);
            T value = schema.Factory(layout.Version);
            if (!typeof(T).IsValueType && value is null) Throw.Storage("Record factory returned null.");
            BeginReadRecord(schema, layout, header);
            try
            {
                value.Transfer(this);
                // A consumer may exit early; still consume/preserve the rest of this scope.
                FinishReadRecord();
                value.Storage = Current.Extensions;
                schema.Completed?.Invoke(ref value, layout.Version);
                if (!typeof(T).IsValueType && value is null) Throw.Storage("Migration returned null.");
                // A migration may replace the working object, but cannot accidentally drop its opaque fields.
                value.Storage = Current.Extensions;
                return value;
            }
            finally { Pop(); }
        }
        RecordLayout ReadLayout(RecordSchema schema, RecordHeader header)
        {
            CheckHeader(schema, header);
            return schema.ForRead(header.Version, header.MinimumReader);
        }
        void BeginReadRecord(RecordSchema schema, RecordLayout layout, RecordHeader header)
        {
            var extensions = header.Version > schema.CurrentVersion ? FutureRecord(header) : null;
            Push(schema, layout, header.Version, header.MinimumReader, extensions);
        }
        [MethodImpl(MethodImplOptions.NoInlining)]
        ExtensionData FutureRecord(RecordHeader header)
        {
            futureRecords++;
            return new ExtensionData { SourceVersion = header.Version, MinimumReader = header.MinimumReader };
        }
        void FinishReadRecord() { while (Next()) { } }
        void CheckHeader(RecordSchema schema, RecordHeader header)
        {
            if (!string.IsNullOrEmpty(header.TypeId) && header.TypeId != schema.TypeId && registry.Resolve(header.TypeId) != schema)
                Throw.Storage("Wrong record type: " + header.TypeId);
            if (header.VersionKey != null && header.VersionKey != schema.VersionKey)
                Throw.Storage("Wrong version key: " + header.VersionKey);
        }
        internal void WriteRecord<T>(ref T value, RecordSchema<T> schema, bool type) where T : ITransferable
        {
            if (!typeof(T).IsValueType && value is null) Throw.Storage("Root or concrete record is null.");
            var ext = value.Storage;
            var layout = schema.ForWrite(in value);
            BeginWriteRecord(schema, layout, ext, type);
            try
            {
                value.Transfer(this);
                FinishWriteRecord();
            }
            finally { Pop(); }
        }
        void BeginWriteRecord(RecordSchema schema, RecordLayout layout, ExtensionData ext, bool type)
        {
            int version = layout.Version, minimum = layout.MinimumReaderVersion;
            if (ext != null) PrepareExtensions(schema, ext, ref layout, ref version, ref minimum);
            wire.WriteHeader(schema, version, minimum, type);
            Push(schema, layout, version, minimum, ext);
        }
        [MethodImpl(MethodImplOptions.NoInlining)]
        void PrepareExtensions(RecordSchema schema, ExtensionData ext, ref RecordLayout layout, ref int version, ref int minimum)
        {
            if (ext.SourceVersion > 0)
            {
                if (layout.Version > ext.SourceVersion) Throw.Storage("An edit requires a new version, but unknown fields belong to the saved version.");
                layout = schema.ForRead(ext.SourceVersion, ext.MinimumReader);
                version = ext.SourceVersion; minimum = ext.MinimumReader;
            }
            foreach (var field in ext.Fields)
                if (field.Format != wire.Format) Throw.Storage("Cannot convert preserved unknown data between encodings.");
        }
        void FinishWriteRecord()
        {
            if (Current.Finished) return;
            if (!Current.EndRequested) Throw.Storage("Transfer did not call EndWrite.");
            Next();
        }

        public void Field(ref bool value) { Begin(WireKind.Bool); wire.Scalar(ref value); }
        public void Field(ref int value) { Begin(WireKind.Int32); wire.Scalar(ref value); }
        public void Field(ref uint value) { Begin(WireKind.UInt32); wire.Scalar(ref value); }
        public void Field(ref long value) { Begin(WireKind.Int64); wire.Scalar(ref value); }
        public void Field(ref ulong value) { Begin(WireKind.UInt64); wire.Scalar(ref value); }
        public void Field(ref float value) { Begin(WireKind.Float32); wire.Scalar(ref value); }
        public void Field(ref double value) { Begin(WireKind.Float64); wire.Scalar(ref value); }
        public void Field(ref byte value) { uint x = value; Field(ref x); value = checked((byte)x); }
        public void Field(ref sbyte value) { int x = value; Field(ref x); value = checked((sbyte)x); }
        public void Field(ref short value) { int x = value; Field(ref x); value = checked((short)x); }
        public void Field(ref ushort value) { uint x = value; Field(ref x); value = checked((ushort)x); }
        public void Field(ref char value) { uint x = value; Field(ref x); value = checked((char)x); }
        public void Field(ref string value)
        { if (Null(value == null)) { if (IsReading) value = null; return; } Begin(WireKind.String); wire.Text(ref value); }
        public void Field(ref byte[] value)
        { if (Null(value == null)) { if (IsReading) value = null; return; } Begin(WireKind.Bytes); wire.Bytes(ref value); }
        public void Field(ref float value, float defaultValue)
        { if (IsReading || BitConverter.SingleToInt32Bits(value) != BitConverter.SingleToInt32Bits(defaultValue)) Field(ref value); }
        public void Field(ref int value, int defaultValue) { if (IsReading || value != defaultValue) Field(ref value); }
        public void Field(ref bool value, bool defaultValue) { if (IsReading || value != defaultValue) Field(ref value); }

        public void Field<T>(ref T value) where T : ITransferable => Field(ref value, registry.Get<T>());
        public void Field<T>(ref T value, RecordSchema<T> schema) where T : ITransferable
        {
            if (IsReading && typeof(T).IsValueType && Current.Kind == WireKind.Null)
                Throw.Storage("Null cannot initialize a value record.");
            if (Null(!typeof(T).IsValueType && value is null)) { if (IsReading) value = default; return; }
            Begin(WireKind.Record);
            if (IsReading) value = ReadRecord(schema, wire.ReadHeader(schema));
            else WriteRecord(ref value, schema, false);
        }
        public void Polymorphic<T>(ref T value) where T : class, ITransferable
        {
            // An unknown subtype is retained in the parent, even though no assignable CLR object exists.
            if (!IsReading && value == null && Current.Extensions != null)
            {
                var unknown = Current.Extensions.Find(Current.Id, Current.Name);
                if (unknown != null && unknown.Opaque) return;
            }
            if (Null(value == null)) { if (IsReading) value = null; return; }
            Begin(WireKind.Record);
            if (!IsReading)
            {
                var schema = registry.Get(value.GetType()); schema.WriteObject(this, value); return;
            }
            var header = wire.ReadHeader();
            if (string.IsNullOrEmpty(header.TypeId)) Throw.Storage("Polymorphic record requires a type ID.");
            var found = registry.Resolve(header.TypeId);
            if (found == null || header.MinimumReader > found.CurrentVersion)
            {
                AddUnknown(wire.Capture(Current.Id, Current.Name, WireKind.Record, depth, header)); value = null; return;
            }
            if (!typeof(T).IsAssignableFrom(found.RuntimeType)) Throw.Storage("Registered type is not assignable to " + typeof(T));
            value = (T)found.ReadObject(this, header);
        }

        public void Items<T>(ref T[] values, TransferItem<T> transfer)
        {
            if (transfer == null) Throw.ArgumentNull(nameof(transfer));
            if (Null(values == null)) { if (IsReading) values = null; return; }
            Begin(WireKind.Sequence);
            int count = wire.BeginSequence(IsReading ? 0 : values.Length);
            if (IsReading) values = new T[count];
            int version = Version;
            for (int i = 0; i < count; i++)
            {
                Push(null, null, version, 1, null, true);
                try
                {
                    Current.Active = true;
                    if (IsReading) Current.Kind = wire.BeginItem(0);
                    transfer(this, ref values[i]);
                    if (!Current.Consumed) Throw.Storage("Item delegate must transfer exactly one value.");
                    if (Current.Extensions != null) Throw.Storage("Opaque polymorphic array items require a concrete wrapper record.");
                }
                finally { Pop(); }
            }
            wire.EndSequence();
        }
    }
}
