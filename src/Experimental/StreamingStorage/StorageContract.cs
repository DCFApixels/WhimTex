using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;

namespace DCFApixels.WhimTex.Storage
{
    /// <summary>Storage is null for fully understood records. Keep it when editing/copying a record.</summary>
    public interface ITransferable
    {
        ExtensionData Storage { get; set; }
        void Transfer(ReadWriter rw);
    }

    public abstract class StorageObject : ITransferable
    {
        public ExtensionData Storage { get; set; }
        public abstract void Transfer(ReadWriter rw);
    }

    public enum RWStage { Read, Write, Prepare }
    public enum StorageFormat { Binary, Json }
    public readonly struct StorageReadReport
    {
        public int UnknownFields { get; }
        public int OpaqueTypes { get; }
        public int FutureRecords { get; }
        public bool IsFullyUnderstood => UnknownFields == 0 && OpaqueTypes == 0 && FutureRecords == 0;
        internal StorageReadReport(int fields, int types, int future) { UnknownFields = fields; OpaqueTypes = types; FutureRecords = future; }
    }
    public delegate T RecordFactory<T>(int version) where T : ITransferable;
    public delegate bool CanWriteVersion<T>(in T value, int version) where T : ITransferable;
    public delegate void CompleteRead<T>(ref T value, int version) where T : ITransferable;
    public delegate void TransferItem<T>(ReadWriter rw, ref T value);

    public sealed class StorageException : IOException
    {
        public StorageException(string message) : base(message) { }
        internal string StoragePath;
        internal string StoragePosition;
        public override string Message => base.Message +
            (StoragePosition == null ? "" : "\nStorage position: " + StoragePosition) +
            (StoragePath == null ? "" : "\nStorage path: " + StoragePath);
    }

    public sealed class StorageLimits
    {
        public int MaxDepth { get; }
        public int MaxFields { get; }
        public int MaxItems { get; }
        public int MaxBlobBytes { get; }
        public int MaxStringBytes { get; }
        public long MaxBytes { get; }
        public int MaxUnknownBytes { get; }
        public StorageLimits(int maxDepth = 64, int maxFields = 65536, int maxItems = 1000000,
            int maxBlobBytes = 268435456, int maxStringBytes = 16777216,
            long maxBytes = 1073741824, int maxUnknownBytes = 67108864)
        {
            if (maxDepth < 1 || maxFields < 1 || maxItems < 1 || maxBlobBytes < 1 ||
                maxStringBytes < 1 || maxBytes < 1 || maxUnknownBytes < 1)
                Throw.ArgumentOutOfRange(nameof(maxDepth));
            MaxDepth = maxDepth; MaxFields = maxFields; MaxItems = maxItems;
            MaxBlobBytes = maxBlobBytes; MaxStringBytes = maxStringBytes;
            MaxBytes = maxBytes; MaxUnknownBytes = maxUnknownBytes;
        }
    }

    public readonly struct FieldKey
    {
        public int Id { get; }
        public string Name { get; }
        public FieldKey(int id, string name)
        {
            if (id < 0 || id > 0x3fffffe) Throw.ArgumentOutOfRange(nameof(id));
            if (string.IsNullOrEmpty(name) || name[0] == '$') Throw.Argument("Invalid field key.");
            Id = id; Name = name;
        }
    }

    /// <summary>Freeze IDs, JSON keys, defaults and meanings for each version.</summary>
    public sealed class RecordLayout
    {
        public int Version { get; }
        public int MinimumReaderVersion { get; }
        readonly Dictionary<int, string> names;
        readonly Dictionary<string, int> ids;
        readonly string[] denseNames;
        internal bool StrictVersion;
        public RecordLayout(int version, params FieldKey[] fields) : this(version, version, fields) { StrictVersion = true; }
        public RecordLayout(int version, int minimumReaderVersion, params FieldKey[] fields)
        {
            if (fields == null) Throw.ArgumentNull(nameof(fields));
            if (version < 1 || minimumReaderVersion < 1 || minimumReaderVersion > version)
                Throw.ArgumentOutOfRange(nameof(version));
            Version = version; MinimumReaderVersion = minimumReaderVersion;
            int max = -1;
            foreach (var field in fields) max = Math.Max(max, field.Id);
            ids = new Dictionary<string, int>(fields.Length, StringComparer.Ordinal);
            if (max < 4096) denseNames = max < 0 ? Array.Empty<string>() : new string[max + 1];
            else names = new Dictionary<int, string>(fields.Length);
            foreach (var field in fields)
            {
                if (field.Name == null) Throw.Argument("Uninitialized field key.");
                if (Name(field.Id) != null || ids.ContainsKey(field.Name))
                    Throw.Argument("Duplicate field ID or JSON key.");
                if (denseNames != null) denseNames[field.Id] = field.Name;
                else names.Add(field.Id, field.Name);
                ids.Add(field.Name, field.Id);
            }
        }
        internal string Name(int id) => denseNames != null
            ? (uint)id < denseNames.Length ? denseNames[id] : null
            : names.TryGetValue(id, out var name) ? name : null;
        internal int Id(string name) => ids.TryGetValue(name, out int id) ? id : -1;
    }

    public abstract class RecordSchema
    {
        public string TypeId { get; }
        public string VersionKey { get; }
        public Type RuntimeType { get; }
        public int CurrentVersion => layouts[layouts.Length - 1].Version;
        internal readonly byte[] TypeBytes;
        internal readonly RecordLayout[] layouts;
        // Only generated contracts can declare dependencies without executing user Transfer code.
        internal RecordDependency[] Dependencies;
        internal StorageAdapter Adapter;
        internal bool TransferDefined;
        internal int DeclaredVersions;
        internal string[] Aliases = Array.Empty<string>();
        protected RecordSchema(Type type, string typeId, string versionKey, RecordLayout[] versions)
            : this(type, new Definition(typeId, versionKey, versions)) { }
        internal RecordSchema(Type type, Definition definition)
        {
            RuntimeType = type; TypeId = definition.TypeId; VersionKey = definition.VersionKey;
            TypeBytes = definition.TypeBytes; layouts = definition.Layouts;
        }
        // Prepared once before compiling attributed transfers; callbacks belong to each schema.
        internal readonly struct Definition
        {
            internal readonly string TypeId, VersionKey;
            internal readonly byte[] TypeBytes;
            internal readonly RecordLayout[] Layouts;
            internal Definition(string typeId, string versionKey, RecordLayout[] versions)
            {
                if (string.IsNullOrWhiteSpace(typeId) || string.IsNullOrWhiteSpace(versionKey) || versionKey[0] == '$')
                    Throw.Argument("A durable type ID and version key are required.");
                if (versions == null || versions.Length == 0) Throw.Argument("No versions.");
                foreach (var layout in versions) if (layout == null) Throw.Argument("Null record layout.");
                TypeId = typeId; VersionKey = versionKey;
                TypeBytes = new System.Text.UTF8Encoding(false, true).GetBytes(typeId);
                Layouts = (RecordLayout[])versions.Clone();
                if (Layouts.Length > 1) SortLayouts(Layouts);
            }
        }
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void SortLayouts(RecordLayout[] layouts)
        {
            Array.Sort(layouts, (a, b) => a.Version.CompareTo(b.Version));
            for (int i = 1; i < layouts.Length; i++)
                if (layouts[i - 1].Version == layouts[i].Version) Throw.Argument("Duplicate version.");
        }
        internal RecordLayout ForRead(int version, int minimum)
        {
            if (version < 1 || minimum < 1 || minimum > version || !AcceptsVersion(version, minimum))
                Throw.Storage("Unsupported reader version for " + TypeId + ": " + version + "/" + minimum);
            foreach (var layout in layouts) if (layout.Version == version) return layout;
            if (version > CurrentVersion) return layouts[layouts.Length - 1];
            return Throw.Storage<RecordLayout>("No reader for " + TypeId + " version " + version);
        }
        internal bool AcceptsVersion(int version, int minimum) => minimum <= CurrentVersion &&
            (!layouts[layouts.Length - 1].StrictVersion || version <= CurrentVersion);
        internal abstract object ReadObject(ReadWriter rw, RecordHeader header);
        internal abstract void WriteObject(ReadWriter rw, object value);
    }

    public sealed class RecordSchema<T> : RecordSchema, IStorageValue<T> where T : ITransferable
    {
        internal readonly RecordFactory<T> Factory;
        internal readonly CompleteRead<T> Completed;
        readonly CanWriteVersion<T> canWrite;
        public RecordSchema(string typeId, RecordFactory<T> factory, RecordLayout[] versions,
            CanWriteVersion<T> canWrite = null, CompleteRead<T> afterRead = null, string versionKey = "recordVersion")
            : this(new Definition(typeId, versionKey, versions), factory, canWrite, afterRead) { }
        internal RecordSchema(Definition definition, RecordFactory<T> factory,
            CanWriteVersion<T> canWrite, CompleteRead<T> afterRead)
            : base(typeof(T), definition)
        {
            if (factory == null) Throw.ArgumentNull(nameof(factory));
            Factory = factory;
            this.canWrite = canWrite; Completed = afterRead;
        }
        internal RecordLayout ForWrite(in T value)
        {
            if (canWrite == null) return layouts[layouts.Length - 1];
            // The owner certifies losslessness, including inactive and disabled settings.
            foreach (var layout in layouts)
                if (canWrite(in value, layout.Version))
                    return layout;
            return Throw.Storage<RecordLayout>("No lossless writer for " + TypeId);
        }
        internal override object ReadObject(ReadWriter rw, RecordHeader header) => rw.ReadRecord(this, header);
        internal override void WriteObject(ReadWriter rw, object value) { var typed = (T)value; rw.WriteRecord(ref typed, this, true); }
        void IStorageValue<T>.Field(ReadWriter rw, ref T value, bool json, bool indent)
        { if (json) rw.JsonField(ref value, this, indent); else rw.Value(ref value, this); }
    }

    /// <summary>Explicit factories only. Seal once, then share across independent serializer sessions.</summary>
    public sealed class StorageRegistry
    {
        readonly Dictionary<string, RecordSchema> ids = new Dictionary<string, RecordSchema>(StringComparer.Ordinal);
        readonly Dictionary<Type, RecordSchema> types = new Dictionary<Type, RecordSchema>();
        readonly Dictionary<Type, StorageAdapter> adapters = new Dictionary<Type, StorageAdapter>();
        bool sealedRegistry;
        internal bool IsSealed => sealedRegistry;
        object[] handlers = Array.Empty<object>();
        internal readonly bool IsShared;
        public StorageRegistry() { }
        internal StorageRegistry(bool shared) { IsShared = shared; }
        public StorageRegistry Register<T>(RecordSchema<T> schema, params string[] aliases) where T : ITransferable
        {
            if (IsShared) { Storage.RegisterRecord(schema, aliases); return this; }
            return RegisterSchema(schema, aliases);
        }
        internal void RegisterShared<T>(RecordSchema<T> schema, string[] aliases) where T : ITransferable
        { RegisterSchema(schema, aliases); sealedRegistry = false; }
        public StorageRegistry RegisterAdapter<T>(StorageAdapter<T> adapter, params string[] aliases)
        {
            if (IsShared) { Storage.RegisterAdapter(adapter, aliases); return this; }
            return RegisterAdapterCore(adapter, aliases);
        }
        internal void RegisterSharedAdapter<T>(StorageAdapter<T> adapter, string[] aliases)
        { RegisterAdapterCore(adapter, aliases); sealedRegistry = false; }
        StorageRegistry RegisterAdapterCore<T>(StorageAdapter<T> adapter, string[] aliases)
        {
            if (adapter == null) Throw.ArgumentNull(nameof(adapter));
            if (sealedRegistry && !IsShared) Throw.InvalidOperation("Registry is sealed.");
            var type = typeof(T);
            if (type.IsAbstract || type.IsInterface || type.ContainsGenericParameters || type.IsPointer || type.IsByRef ||
                typeof(ITransferable).IsAssignableFrom(type) || StorageValueTransfer.IsBuiltIn(type) ||
                StorageValueTransfer.IsCollection(type) || adapters.ContainsKey(type) || types.ContainsKey(type))
                Throw.Argument("An adapter requires a distinct concrete external type: " + type);
            RegisterSchema(adapter.Schema, aliases);
            adapters.Add(type, adapter);
            Bind(type, adapter);
            return this;
        }
        StorageRegistry RegisterSchema(RecordSchema schema, string[] aliases)
        {
            if (sealedRegistry && !IsShared) Throw.InvalidOperation("Registry is sealed.");
            if (schema == null || types.ContainsKey(schema.RuntimeType) || ids.ContainsKey(schema.TypeId))
                Throw.Argument("Duplicate or null registration.");
            if (aliases == null) Throw.ArgumentNull(nameof(aliases));
            if (schema.Aliases.Length != 0)
            {
                if (aliases.Length == 0) aliases = schema.Aliases;
                else
                {
                    var combined = new string[schema.Aliases.Length + aliases.Length];
                    Array.Copy(schema.Aliases, combined, schema.Aliases.Length);
                    Array.Copy(aliases, 0, combined, schema.Aliases.Length, aliases.Length); aliases = combined;
                }
            }
            if (aliases.Length > 0) ValidateAliases(schema.TypeId, aliases);
            types.Add(schema.RuntimeType, schema); ids.Add(schema.TypeId, schema);
            Bind(schema.RuntimeType, schema);
            foreach (string alias in aliases) ids.Add(alias, schema);
            return this;
        }
        [MethodImpl(MethodImplOptions.NoInlining)]
        void ValidateAliases(string typeId, string[] aliases)
        {
            var unique = new HashSet<string>(StringComparer.Ordinal) { typeId };
            foreach (string alias in aliases)
                if (string.IsNullOrWhiteSpace(alias) || ids.ContainsKey(alias) || !unique.Add(alias))
                    Throw.Argument("Duplicate type alias.");
        }
        public StorageRegistry Seal()
        {
            if (sealedRegistry) return this;
            foreach (var entry in types)
            {
                var schema = entry.Value;
                if (schema.Dependencies != null)
                    foreach (var dependency in schema.Dependencies)
                        if (!types.ContainsKey(dependency.Type) && !adapters.ContainsKey(dependency.Type) && !Storage.HasValue(dependency.Type))
                            Throw.Storage("Unregistered concrete record " + dependency.Type + " at " + schema.TypeId +
                                "." + dependency.Name + " (FieldID " + dependency.Id + "). Register nested records before Seal().");
            }
            sealedRegistry = true;
            return this;
        }
        internal void RequireSealed() { if (!sealedRegistry) Throw.InvalidOperation("Seal the registry before use."); }
        internal RecordSchema Resolve(string id) => ids.TryGetValue(id, out var schema) ? schema : null;
        internal RecordSchema Get(Type type) => types.TryGetValue(type, out var schema) ? schema : Throw.Storage<RecordSchema>("Unregistered type: " + type);
        void Bind(Type type, object handler)
        {
            int slot = StorageTypeSlots.Get(type);
            if (slot >= handlers.Length) Array.Resize(ref handlers, Math.Max(slot + 1, Math.Max(8, handlers.Length * 2)));
            handlers[slot] = handler;
        }
        internal IStorageValue<T> Value<T>()
        {
            int slot = StorageTypeSlot<T>.Id;
            if ((uint)slot < (uint)handlers.Length && handlers[slot] is IStorageValue<T> found) return found;
            return Throw.Storage<IStorageValue<T>>("Unregistered type: " + typeof(T));
        }
        internal RecordSchema ValueSchema(Type type) => adapters.TryGetValue(type, out var adapter) ? adapter.RecordSchema : Get(type);
        public RecordSchema<T> Get<T>() where T : ITransferable => (RecordSchema<T>)Value<T>();
    }

    internal readonly struct RecordDependency
    {
        internal readonly Type Type;
        internal readonly int Id;
        internal readonly string Name;
        internal RecordDependency(Type type, int id, string name) { Type = type; Id = id; Name = name; }
    }

    /// <summary>Owned by the loaded record, not a global object/reference cache.</summary>
    public sealed class ExtensionData
    {
        internal readonly List<UnknownField> Fields = new List<UnknownField>();
        internal List<AdapterExtension> Adapters;
        internal int SourceVersion, MinimumReader;
        public int UnknownFieldCount
        {
            get { int count = Fields.Count; if (Adapters != null) foreach (var entry in Adapters) count += entry.Data.UnknownFieldCount; return count; }
        }
        public bool HasOpaqueTypes
        {
            get {
                foreach (var field in Fields) if (field.Opaque) return true;
                if (Adapters != null) foreach (var entry in Adapters) if (entry.Data.HasOpaqueTypes) return true;
                return false;
            }
        }
        public bool IsFullyUnderstood => Fields.Count == 0 && SourceVersion == 0 && (Adapters == null || Adapters.Count == 0);
        /// <summary>Explicit, potentially destructive operation; use only after deciding to replace unknown data.</summary>
        public void DiscardField(int fieldId)
        { Fields.RemoveAll(x => x.Id == fieldId); Adapters?.RemoveAll(x => x.FieldId == fieldId); }
        public void DiscardJsonField(string name)
        { Fields.RemoveAll(x => x.Name == name); Adapters?.RemoveAll(x => x.FieldName == name); }
        /// <summary>Bytes/tokens are immutable; independent owners get their own field collection.</summary>
        public ExtensionData Clone()
        {
            var copy = new ExtensionData { SourceVersion = SourceVersion, MinimumReader = MinimumReader };
            copy.Fields.AddRange(Fields);
            if (Adapters != null) { copy.Adapters = new List<AdapterExtension>(); foreach (var entry in Adapters) copy.Adapters.Add(entry.Clone()); }
            return copy;
        }
        internal UnknownField Find(int id, string name)
        {
            foreach (var field in Fields)
                if (id >= 0 && field.Id == id || name != null && field.Name == name) return field;
            return null;
        }
    }

    internal sealed class UnknownField
    {
        internal int Id;
        internal string Name;
        internal StorageFormat Format;
        internal byte[] Binary;
        internal string Json;
        internal bool Opaque;
        internal StorageLimits ReadLimits;
        internal int ParentDepth;
        // Immutable payloads are already validated. Recheck only when the output
        // contract is stricter or the payload moves deeper into a record.
        internal bool NeedsValidation(StorageLimits limits, int depth) => ReadLimits == null || depth > ParentDepth ||
            limits.MaxDepth < ReadLimits.MaxDepth || limits.MaxFields < ReadLimits.MaxFields ||
            limits.MaxItems < ReadLimits.MaxItems || limits.MaxBlobBytes < ReadLimits.MaxBlobBytes ||
            limits.MaxStringBytes < ReadLimits.MaxStringBytes;
    }

    internal struct RecordHeader
    {
        internal string TypeId;
        internal string VersionKey;
        internal int Version, MinimumReader;
    }

    internal enum WireKind : byte
    {
        Null = 1, Bool, Int32, UInt32, Int64, UInt64, Float32, Float64, String, Bytes,
        Float2, Float3, Float4, Int2, Int3, Matrix4, Decimal, Record, Sequence, Float32Array, Int32Array,
        Extended = 31
    }
}
