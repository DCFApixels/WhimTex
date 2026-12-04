using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace DCFApixels.WhimTex.Storage
{
    /// <summary>Next reads stored fields, then absent fields with defaults; writing visits slots until EndWrite.</summary>
    public sealed partial class ReadWriter
    {
        readonly StorageRegistry registry;
        readonly bool defaultIgnoreUnknownData;
        readonly bool defaultAllowUnregisteredTypes;
        StorageWire wire;
        RecordSchema rootSchema;
        Exception diagnosedException;
        Frame[] frames;
        int depth;
        long unknownBytes;
        int unknownFields, opaqueTypes, futureRecords;
        internal Action<StorageRecordVisit, bool> Observer;
        internal bool SuppressExtensions;
        internal StorageReadReport Report => new StorageReadReport(unknownFields, opaqueTypes, futureRecords);
        struct Frame
        {
            internal RecordLayout Layout;
            internal RecordSchema Schema;
            internal ExtensionData Extensions;
            internal int Id, Version, StoredVersion, Minimum, Count, FieldsWritten;
            internal string Name;
            internal WireKind Kind;
            internal bool Active, Consumed, EndRequested, Finished, Item;
            internal ulong Seen;
            internal HashSet<int> LargeIds;
            internal HashSet<string> JsonNames;
            internal int Index;
            internal int DefaultIndex;
            internal bool ReadDefaults;
            internal StorageRecordVisit Visit;
            internal HashSet<AdapterExtension> AdapterWrites;
            internal int DefinedVersions, DefinedAliases, DefinedKnownTypes;
            internal string TypeReference;
            internal StorageRegistry KnownScope;
            internal bool AllowUnregisteredTypes, UnregisteredTypesDeclared;
            internal RecordLayout ChosenLayout;
            internal bool HeaderPending, IncludeType, RecordDeclared, UnknownDataDeclared, IgnoreUnknownData;
        }
        internal ReadWriter(StorageRegistry registry, TransferPreparation preparation = null, bool ignoreUnknownData = false, bool allowUnregisteredTypes = false)
        {
            this.registry = registry;
            defaultIgnoreUnknownData = ignoreUnknownData;
            defaultAllowUnregisteredTypes = allowUnregisteredTypes;
            this.preparation = preparation;
            // Preparation walks declarations only; it never opens IO record scopes.
            frames = preparation == null ? new Frame[8] : Array.Empty<Frame>();
        }
        internal void Attach(StorageWire backend, RecordSchema root) { wire = backend; rootSchema = root; diagnosedException = null; depth = 0; unknownBytes = 0; unknownFields = opaqueTypes = futureRecords = 0; }
        internal void Reset() { RollbackNativeReads(0); Array.Clear(frames, 0, frames.Length); depth = 0; wire = null; rootSchema = null; diagnosedException = null; }
        public RWStage Stage { get { if (wire != null) return wire.Stage; if (preparation != null) return RWStage.Prepare; Throw.InvalidOperation("No record scope."); return default; } }
        public bool IsReading => Stage == RWStage.Read;
        public bool IsPreparing => preparation != null;
        public int FieldID => preparation != null ? preparation.FieldId : Current.Id;
        public int Version => preparation != null ? preparation.Version : Current.Version;
        /// <summary>The version stored in the current record header.</summary>
        public int StoredVersion => Current.StoredVersion;
        public bool IsFullyUnderstood => Current.Extensions == null || Current.Extensions.IsFullyUnderstood;
        ref Frame Current
        {
            get { if (depth == 0) Throw.InvalidOperation("No record scope."); return ref frames[depth - 1]; }
        }
        void Push(RecordLayout layout, int version, int minimum, ExtensionData extensions, bool item = false, RecordSchema schema = null)
        {
            if (depth >= wire.Limits.MaxDepth) Throw.Storage("Storage nesting limit exceeded.");
            if (depth == frames.Length) Array.Resize(ref frames, Math.Min(frames.Length * 2, wire.Limits.MaxDepth));
            bool ignore = depth == 0 ? defaultIgnoreUnknownData : Current.IgnoreUnknownData;
            bool allowTypes = AllowsUnregistered(schema);
            var knownScope = schema != null && schema.KnownTypes.Length != 0 && registry.Find(schema.RuntimeType) != schema ? KnownScope(schema) : null;
            if (schema != null && schema.UnknownDataPolicy != UnknownDataHandling.Inherit)
                ignore = schema.UnknownDataPolicy == UnknownDataHandling.Ignore;
            frames[depth++] = new Frame { Layout = layout, Schema = schema, Version = layout != null ? layout.Version : version, StoredVersion = version,
                Minimum = minimum, Extensions = extensions, Id = -1, Item = item, IgnoreUnknownData = ignore, AllowUnregisteredTypes = allowTypes, KnownScope = knownScope };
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
            if (preparation != null) return preparation.Next();
            ref var frame = ref Current;
            if (frame.HeaderPending) BeginDeclaredWrite();
            if (frame.Item) Throw.InvalidOperation("An item delegate transfers exactly one value.");
            if (frame.Finished) return false;
            if (IsReading) return NextRead(ref frame);
            if (frame.EndRequested) return EndRecord(ref frame);
            if ((long)frame.Id + 1 > wire.Limits.MaxFields) Throw.Storage("Missing EndWrite or excessively sparse field IDs.");
            frame.Id++; frame.Name = frame.Layout.Name(frame.Id); frame.Active = true; frame.Consumed = false;
            return true;
        }

        // Keep reading, JSON names and opaque data out of the ordinary writer's JIT path.
        [MethodImpl(MethodImplOptions.NoInlining)]
        bool NextRead(ref Frame frame)
        {
            if (frame.Active && !frame.Consumed) PreservePending();
            frame.Active = false; frame.Id = -1; frame.Name = null;
            if (frame.ReadDefaults || !wire.NextField(out int id, out string name, out var kind))
                return NextDefault(ref frame);
            frame.Id = id; frame.Name = name; frame.Kind = kind; frame.Active = true; frame.Consumed = false;
            if (++frame.Count > wire.Limits.MaxFields) Throw.Storage("Too many fields.");
            if (wire.Format == StorageFormat.Json) frame.Id = id = JsonFieldId(ref frame, name);
            if (Seen(ref frame, id)) Throw.Storage("Duplicate field ID: " + id);
            return true;
        }
        bool NextDefault(ref Frame frame)
        {
            frame.ReadDefaults = true;
            var fields = frame.Layout.DefaultFields;
            while (frame.DefaultIndex < fields.Length)
            {
                int id = fields[frame.DefaultIndex++];
                if (WasWritten(ref frame, id)) continue;
                frame.Id = id; frame.Name = frame.Layout.Name(id); frame.Active = true; frame.Consumed = false;
                return true;
            }
            frame.Finished = true; return false;
        }
        [MethodImpl(MethodImplOptions.NoInlining)]
        static int JsonFieldId(ref Frame frame, string name)
        {
            frame.Id = frame.Layout.Id(name);
            if (frame.JsonNames == null) frame.JsonNames = new HashSet<string>(StringComparer.Ordinal);
            if (!frame.JsonNames.Add(name)) Throw.Storage("Duplicate JSON key: " + name);
            return frame.Id;
        }
        bool EndRecord(ref Frame frame)
        {
            RequireAdapterWrites(ref frame);
            if (frame.Extensions != null) ReplayExtensions(ref frame);
            wire.EndRecord(); frame.Finished = true; frame.Active = false; return false;
        }
        [MethodImpl(MethodImplOptions.NoInlining)]
        void ReplayExtensions(ref Frame frame)
        {
            foreach (var field in frame.Extensions.Fields)
            {
                int id = field.Format == StorageFormat.Json ? frame.Layout.Id(field.Name) : field.Id;
                if (!WasWritten(ref frame, id))
                {
                    frame.Id = id; frame.Name = field.Name;
                    if (++frame.FieldsWritten > wire.Limits.MaxFields) Throw.Storage("Too many output fields.");
                    unknownBytes += field.Binary != null ? field.Binary.Length : System.Text.Encoding.UTF8.GetByteCount(field.Json);
                    if (unknownBytes > wire.Limits.MaxUnknownBytes) Throw.Storage("Total unknown data limit exceeded.");
                    wire.Replay(field, depth);
                }
            }
        }

        /// <summary>No-op while reading: unknown future fields do not terminate a record.</summary>
        public void EndWrite() { if (preparation != null) { preparation.Ended = true; return; } if (!IsReading) Current.EndRequested = true; }

        [MethodImpl(MethodImplOptions.NoInlining)]
        void PreservePending()
        {
            ref var frame = ref Current;
            if (frame.ReadDefaults) Throw.Storage("Transfer must apply the declared default for field " + frame.Id);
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
        void Begin(WireKind kind)
        {
            ref var frame = ref Current;
            if (!frame.Active || frame.Consumed || frame.Finished) Throw.InvalidOperation("No pending field, or field transferred twice.");
            if (IsReading)
            {
                if (frame.ReadDefaults) Throw.Storage("Missing defaultValue declaration for field " + frame.Id);
                if (!wire.Matches(frame.Kind, kind)) Throw.Storage("Wrong wire type for field " + frame.Id);
            }
            else BeginWrite(ref frame, kind);
            frame.Consumed = true;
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
        internal T ReadRecord<T>(RecordSchema<T> schema, RecordHeader header)
        {
            int checkpoint = nativeReads?.Count ?? 0;
            try
            {
                bool allowTypeReference = AllowsUnregistered(depth == 0 ? schema : null);
                Push(null, header.Version, header.MinimumReader, null, schema: schema);
                try
                {
                    CheckHeader(schema, header, allowTypeReference);
                    var layout = schema.ForRead(header.Version, header.MinimumReader);
                    Current.Layout = layout; Current.Version = layout.Version;
                    T value = schema.Factory(layout.Version);
                    if (!typeof(T).IsValueType && value is null) Throw.Storage("Record factory returned null.");
                    if (Observer != null) Current.Visit = Visit(value, schema);
                    schema.Transfer(this, ref value);
                    if (schema.TransferDefined && (!Current.RecordDeclared || Current.DefinedVersions != schema.DeclaredVersions ||
                        Current.DefinedAliases != schema.Aliases.Length || Current.UnknownDataDeclared != schema.UnknownDataDeclared ||
                        Current.UnregisteredTypesDeclared != schema.UnregisteredTypesDeclared || Current.DefinedKnownTypes != schema.KnownTypes.Length))
                        Throw.Storage("Missing prepared record/version/alias declarations.");
                    // A consumer may exit early; still consume/preserve the rest of this scope.
                    while (Next()) { }
                    schema.SetExtensions(ref value, Current.Extensions, Current.IgnoreUnknownData);
                    schema.Completed?.Invoke(ref value, layout.Version);
                    if (!typeof(T).IsValueType && value is null) Throw.Storage("Migration returned null.");
                    // A migration may replace the working object, but cannot accidentally drop its opaque fields.
                    schema.SetExtensions(ref value, Current.Extensions, Current.IgnoreUnknownData);
                    if (Observer != null) { Current.Visit.Record = value; Observer(Current.Visit, false); }

                    return value;
                }
                catch (Exception error) when (CaptureError(error)) { throw; }
                finally { Pop(); }
            }
            catch { RollbackNativeReads(checkpoint); throw; }
        }
        void CheckHeader(RecordSchema schema, RecordHeader header, bool allowTypeReference)
        {
            if (RuntimeTypeReference.IsClr(header.TypeId))
            {
                if (!allowTypeReference) Throw.Storage("AssemblyQualifiedName references are disabled.");
                if (header.TypeId != ClrName(schema)) Throw.Storage("Wrong CLR record type: " + header.TypeId);
            }
            else if (!string.IsNullOrEmpty(header.TypeId) && header.TypeId != schema.TypeId && ResolveStable(header.TypeId) != schema)
                Throw.Storage("Wrong record type: " + header.TypeId);
            if (header.VersionKey != null && header.VersionKey != schema.VersionKey)
                Throw.Storage("Wrong version key: " + header.VersionKey);
        }
        internal void WriteRecord<T>(ref T value, RecordSchema<T> schema, bool type, string typeReference = null)
        {
            Push(null, 0, 0, null, schema: schema);
            Current.TypeReference = typeReference;
            try
            {
                if (!typeof(T).IsValueType && value is null) Throw.Storage("Root or concrete record is null.");
                if (Observer != null)
                {
                    Current.Visit = Visit(value, schema);
                    Observer(Current.Visit, true); value = (T)Current.Visit.Record;
                }
                var ext = SuppressExtensions ? null : schema.GetExtensions(ref value);
                if (schema.TransferDefined)
                {
                    Current.HeaderPending = true; Current.IncludeType = type;
                    Current.Extensions = ext;
                }
                else BeginWriteRecord(schema, schema.ForWrite(in value), ext, type);
                schema.Transfer(this, ref value);
                if (Current.HeaderPending) Throw.Storage("Transfer must call Next after declaring the record.");
                FinishWriteRecord();
            }
            catch (Exception error) when (CaptureError(error)) { throw; }
            finally { Pop(); }
        }
        StorageRecordVisit Visit(object record, RecordSchema schema)
        {
            var result = new StorageRecordVisit { Record = record, Schema = schema, Slot = "" };
            int parent = depth - 2;
            while (parent >= 0 && frames[parent].Visit == null) parent--;
            if (parent >= 0)
            {
                result.Parent = frames[parent].Visit;
                result.Slot = "/f" + frames[parent].Id;
                for (int i = parent + 1; i < depth - 1; i++) if (frames[i].Item)
                { result.Slot += "/i" + frames[i].Index; result.Indexed = true; }
            }
            return result;
        }
        void BeginWriteRecord(RecordSchema schema, RecordLayout layout, ExtensionData ext, bool type)
        {
            int version = layout.Version, minimum = layout.MinimumReaderVersion;
            Current.Layout = layout; Current.Version = layout.Version; Current.StoredVersion = version;
            if (ext != null) PrepareExtensions(schema, ext, ref layout, ref version, ref minimum);
            Current.Layout = layout; Current.Version = layout.Version; Current.StoredVersion = version;
            Current.Minimum = minimum; Current.Extensions = ext;
            wire.WriteHeader(schema, version, minimum, type, Current.TypeReference);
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

        internal void Value(ref bool value) { if (Storage.TryTransfer(this, ref value)) return; Begin(WireKind.Bool); wire.Scalar(ref value); }
        internal void Value(ref int value) { if (Storage.TryTransfer(this, ref value)) return; Begin(WireKind.Int32); wire.Scalar(ref value); }
        internal void Value(ref uint value) { if (Storage.TryTransfer(this, ref value)) return; Begin(WireKind.UInt32); wire.Scalar(ref value); }
        internal void Value(ref long value) { if (Storage.TryTransfer(this, ref value)) return; Begin(WireKind.Int64); wire.Scalar(ref value); }
        internal void Value(ref ulong value) { if (Storage.TryTransfer(this, ref value)) return; Begin(WireKind.UInt64); wire.Scalar(ref value); }
        internal void Value(ref float value) { if (Storage.TryTransfer(this, ref value)) return; Begin(WireKind.Float32); wire.Scalar(ref value); }
        internal void Value(ref double value) { if (Storage.TryTransfer(this, ref value)) return; Begin(WireKind.Float64); wire.Scalar(ref value); }
        internal void Value(ref byte value) { if (Storage.TryTransfer(this, ref value)) return; uint x = value; Begin(WireKind.UInt32); wire.Scalar(ref x); value = checked((byte)x); }
        internal void Value(ref sbyte value) { if (Storage.TryTransfer(this, ref value)) return; int x = value; Begin(WireKind.Int32); wire.Scalar(ref x); value = checked((sbyte)x); }
        internal void Value(ref short value) { if (Storage.TryTransfer(this, ref value)) return; int x = value; Begin(WireKind.Int32); wire.Scalar(ref x); value = checked((short)x); }
        internal void Value(ref ushort value) { if (Storage.TryTransfer(this, ref value)) return; uint x = value; Begin(WireKind.UInt32); wire.Scalar(ref x); value = checked((ushort)x); }
        internal void Value(ref char value) { if (Storage.TryTransfer(this, ref value)) return; uint x = value; Begin(WireKind.UInt32); wire.Scalar(ref x); value = checked((char)x); }
        internal void Value(ref string value)
        { if (Storage.TryTransfer(this, ref value)) return; if (Null(value == null)) { if (IsReading) value = null; return; } Begin(WireKind.String); wire.Text(ref value); }
        internal void Value(ref byte[] value)
        { if (Storage.TryTransfer(this, ref value)) return; if (Null(value == null)) { if (IsReading) value = null; return; } Begin(WireKind.Bytes); wire.Bytes(ref value); }

        internal void Value<T>(ref T value)
        {
            if (Storage.TryTransfer(this, ref value)) return;
            var enumTransfer = EnumCache<T>.Transfer;
            if (enumTransfer != null) { enumTransfer(this, ref value); return; }
            var builtin = GenericValueDefault<T>.Transfer;
            if (builtin != null) { builtin(this, ref value); return; }
            ResolveValue<T>().Field(this, ref value, false, false);
        }
        internal void Value<T>(ref T value, RecordSchema<T> schema)
        {
            if (schema == null) Throw.ArgumentNull(nameof(schema));
            if (IsReading && typeof(T).IsValueType && Current.Kind == WireKind.Null)
                Throw.Storage("Null cannot initialize a value record.");
            if (Null(!typeof(T).IsValueType && value is null)) { if (IsReading) value = default; return; }
            Begin(WireKind.Record);
            if (IsReading) value = ReadRecord(schema, wire.ReadHeader(schema));
            else WriteRecord(ref value, schema, false);
        }
        internal void Polymorphic<T>(ref T value) where T : class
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
                var schema = ResolveRegistered(value.GetType());
                string typeReference = null;
                if (schema == null)
                {
                    RequireUnregistered(); schema = RuntimeSchema(value.GetType()); typeReference = ClrName(schema);
                }
                if (schema.Adapter != null) schema.Adapter.Write(this, value);
                else schema.WriteObject(this, value, typeReference);
                return;
            }
            var header = wire.ReadHeader();
            if (string.IsNullOrEmpty(header.TypeId)) Throw.Storage("Polymorphic record requires a type ID.");
            var found = RuntimeTypeReference.IsClr(header.TypeId)
                ? ResolveClr(header.TypeId, typeof(T)) : ResolveStable(header.TypeId);
            if (found == null || !found.AcceptsVersion(header.Version, header.MinimumReader))
            {
                if (found != null && CanDiscardUnknown()) found.ForRead(header.Version, header.MinimumReader);
                if (found != null && header.Version > found.CurrentVersion) futureRecords++;
                AddUnknown(wire.Capture(Current.Id, Current.Name, WireKind.Record, depth, header)); value = null; return;
            }
            if (!typeof(T).IsAssignableFrom(found.Adapter?.ValueType ?? found.RuntimeType)) Throw.Storage("Registered type is not assignable to " + typeof(T));
            value = (T)(found.Adapter != null ? found.Adapter.Read(this, header) : found.ReadObject(this, header));
        }

        public void Items<T>(ref T[] values, TransferItem<T> transfer)
        {
            if (transfer == null) Throw.ArgumentNull(nameof(transfer));
            if (Null(values == null)) { if (IsReading) values = null; return; }
            int checkpoint = nativeReads?.Count ?? 0;
            try
            {
                Begin(WireKind.Sequence);
                int count = wire.BeginSequence(IsReading ? 0 : values.Length);
                var result = IsReading ? new T[count] : values;
                int version = Version;
                var numeric = NumericTransfer(transfer);
                for (int i = 0; i < count; i++)
                {
                    if (numeric != null) { TransferNumericElement(i, ref result[i], numeric); continue; }
                    Push(null, version, 1, null, true);
                    try
                    {
                        Current.Index = i;
                        Current.Active = true;
                        if (IsReading) Current.Kind = wire.BeginItem(0);
                        transfer(this, ref result[i]);
                        if (!Current.Consumed) Throw.Storage("Item delegate must transfer exactly one value.");
                        if (Current.Extensions != null && !CanDiscardUnknown()) Throw.Storage("Opaque polymorphic array items require a concrete wrapper record.");
                    }
                    catch (Exception error) when (CaptureError(error)) { throw; }
                    finally { Pop(); }
                }
                wire.EndSequence();
                values = result;
            }
            catch { RollbackNativeReads(checkpoint); throw; }
        }
    }
}
