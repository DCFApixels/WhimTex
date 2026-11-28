using System;
using System.Collections.Generic;
using System.IO;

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

    public enum RWStage { Read, Write }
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
                throw new ArgumentOutOfRangeException(nameof(maxDepth));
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
            if (id < 0 || id > 0x3fffffe) throw new ArgumentOutOfRangeException(nameof(id));
            if (string.IsNullOrEmpty(name) || name[0] == '$') throw new ArgumentException("Invalid field key.");
            Id = id; Name = name;
        }
    }

    /// <summary>Freeze IDs, JSON keys, defaults and meanings for each version.</summary>
    public sealed class RecordLayout
    {
        public int Version { get; }
        public int MinimumReaderVersion { get; }
        readonly Dictionary<int, string> names = new Dictionary<int, string>();
        readonly Dictionary<string, int> ids = new Dictionary<string, int>(StringComparer.Ordinal);
        readonly string[] denseNames;
        public RecordLayout(int version, int minimumReaderVersion, params FieldKey[] fields)
        {
            if (version < 1 || minimumReaderVersion < 1 || minimumReaderVersion > version)
                throw new ArgumentOutOfRangeException(nameof(version));
            Version = version; MinimumReaderVersion = minimumReaderVersion;
            foreach (var field in fields)
            {
                if (names.ContainsKey(field.Id) || ids.ContainsKey(field.Name))
                    throw new ArgumentException("Duplicate field ID or JSON key.");
                names.Add(field.Id, field.Name); ids.Add(field.Name, field.Id);
            }
            int max = -1;
            foreach (var field in fields) max = Math.Max(max, field.Id);
            if (max < 4096)
            {
                denseNames = new string[max + 1];
                foreach (var field in fields) denseNames[field.Id] = field.Name;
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
        protected RecordSchema(Type type, string typeId, string versionKey, RecordLayout[] versions)
        {
            if (string.IsNullOrWhiteSpace(typeId) || string.IsNullOrWhiteSpace(versionKey) || versionKey[0] == '$')
                throw new ArgumentException("A durable type ID and version key are required.");
            if (versions == null || versions.Length == 0) throw new ArgumentException("No versions.");
            RuntimeType = type; TypeId = typeId; VersionKey = versionKey;
            TypeBytes = new System.Text.UTF8Encoding(false, true).GetBytes(typeId);
            layouts = (RecordLayout[])versions.Clone();
            Array.Sort(layouts, (a, b) => a.Version.CompareTo(b.Version));
            for (int i = 1; i < layouts.Length; i++)
                if (layouts[i - 1].Version == layouts[i].Version) throw new ArgumentException("Duplicate version.");
        }
        internal RecordLayout ForRead(int version, int minimum)
        {
            if (version < 1 || minimum < 1 || minimum > version || minimum > CurrentVersion)
                throw new StorageException("Unsupported reader version for " + TypeId + ": " + version + "/" + minimum);
            foreach (var layout in layouts) if (layout.Version == version) return layout;
            if (version > CurrentVersion) return layouts[layouts.Length - 1];
            throw new StorageException("No reader for " + TypeId + " version " + version);
        }
        internal abstract object ReadObject(ReadWriter rw, RecordHeader header);
        internal abstract void WriteObject(ReadWriter rw, object value);
    }

    public sealed class RecordSchema<T> : RecordSchema where T : ITransferable
    {
        internal readonly RecordFactory<T> Factory;
        internal readonly CompleteRead<T> Completed;
        readonly CanWriteVersion<T> canWrite;
        public RecordSchema(string typeId, RecordFactory<T> factory, RecordLayout[] versions,
            CanWriteVersion<T> canWrite = null, CompleteRead<T> afterRead = null, string versionKey = "recordVersion")
            : base(typeof(T), typeId, versionKey, versions)
        {
            Factory = factory ?? throw new ArgumentNullException(nameof(factory));
            this.canWrite = canWrite; Completed = afterRead;
        }
        internal RecordLayout ForWrite(in T value)
        {
            // The owner certifies losslessness, including inactive and disabled settings.
            foreach (var layout in layouts)
                if (canWrite != null ? canWrite(in value, layout.Version) : layout.Version == CurrentVersion)
                    return layout;
            throw new StorageException("No lossless writer for " + TypeId);
        }
        internal override object ReadObject(ReadWriter rw, RecordHeader header) => rw.ReadRecord(this, header);
        internal override void WriteObject(ReadWriter rw, object value) { var typed = (T)value; rw.WriteRecord(ref typed, this, true); }
    }

    /// <summary>Explicit factories only. Seal once, then share across independent serializer sessions.</summary>
    public sealed class StorageRegistry
    {
        readonly Dictionary<string, RecordSchema> ids = new Dictionary<string, RecordSchema>(StringComparer.Ordinal);
        readonly Dictionary<Type, RecordSchema> types = new Dictionary<Type, RecordSchema>();
        bool sealedRegistry;
        public StorageRegistry Register<T>(RecordSchema<T> schema, params string[] aliases) where T : ITransferable
        {
            if (sealedRegistry) throw new InvalidOperationException("Registry is sealed.");
            if (schema == null || types.ContainsKey(typeof(T)) || ids.ContainsKey(schema.TypeId))
                throw new ArgumentException("Duplicate or null registration.");
            var unique = new HashSet<string>(StringComparer.Ordinal) { schema.TypeId };
            foreach (string alias in aliases)
                if (string.IsNullOrWhiteSpace(alias) || ids.ContainsKey(alias) || !unique.Add(alias))
                    throw new ArgumentException("Duplicate type alias.");
            types.Add(typeof(T), schema); ids.Add(schema.TypeId, schema);
            foreach (string alias in aliases) ids.Add(alias, schema);
            return this;
        }
        public StorageRegistry Seal() { sealedRegistry = true; return this; }
        internal void RequireSealed() { if (!sealedRegistry) throw new InvalidOperationException("Seal the registry before use."); }
        internal RecordSchema Resolve(string id) => ids.TryGetValue(id, out var schema) ? schema : null;
        internal RecordSchema Get(Type type) => types.TryGetValue(type, out var schema) ? schema : throw new StorageException("Unregistered type: " + type);
        public RecordSchema<T> Get<T>() where T : ITransferable => (RecordSchema<T>)Get(typeof(T));
    }

    /// <summary>Owned by the loaded record, not a global object/reference cache.</summary>
    public sealed class ExtensionData
    {
        internal readonly List<UnknownField> Fields = new List<UnknownField>();
        internal int SourceVersion, MinimumReader;
        public int UnknownFieldCount => Fields.Count;
        public bool HasOpaqueTypes
        {
            get { foreach (var field in Fields) if (field.Opaque) return true; return false; }
        }
        public bool IsFullyUnderstood => Fields.Count == 0 && !HasOpaqueTypes && SourceVersion == 0;
        /// <summary>Explicit, potentially destructive operation; use only after deciding to replace unknown data.</summary>
        public void DiscardField(int fieldId) => Fields.RemoveAll(x => x.Id == fieldId);
        public void DiscardJsonField(string name) => Fields.RemoveAll(x => x.Name == name);
        /// <summary>Bytes/tokens are immutable; independent owners get their own field collection.</summary>
        public ExtensionData Clone()
        {
            var copy = new ExtensionData { SourceVersion = SourceVersion, MinimumReader = MinimumReader };
            copy.Fields.AddRange(Fields); return copy;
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
        Float2, Float3, Float4, Int2, Int3, Matrix4, Decimal, Record, Sequence, Float32Array, Int32Array
    }
}
