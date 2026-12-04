using System;
using System.Collections.Generic;
using System.Threading;

namespace DCFApixels.WhimTex.Storage
{
    /// <summary>Build a cached contract from a side-effect-free Transfer on factory-owned instances.</summary>
    internal static class TransferStorage
    {
        static class Cache<T> where T : ITransferable
        {
            internal static readonly object Gate = new object();
            internal static RecordSchema<T> Value;
            internal static bool Building;
        }
        static class DefaultFactory<T> where T : ITransferable
        {
            internal static readonly RecordFactory<T> Value = (RecordFactory<T>)typeof(TransferStorage)
                .GetMethod(nameof(NewValue), System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)
                .MakeGenericMethod(typeof(T)).CreateDelegate(typeof(RecordFactory<T>));
        }
        static T NewValue<T>(int version) where T : new() => new T();
        internal static RecordSchema<T> PrepareContract<T>(RecordFactory<T> factory, CanWriteVersion<T> canWrite, CompleteRead<T> afterRead, bool cached) where T : ITransferable
        {
            if (typeof(T).IsDefined(typeof(StorageRecordAttribute), false)) Throw.Argument("Choose either StorageRecord attributes or ITransferable: " + typeof(T));
            if (canWrite != null) Throw.Argument("Declare writable versions inside Transfer, not with canWrite.");
            if (factory == null)
            {
                if (!typeof(T).IsValueType && (typeof(T).IsAbstract || typeof(T).GetConstructor(Type.EmptyTypes) == null))
                    Throw.Storage("Supply an explicit factory for " + typeof(T));
                factory = DefaultFactory<T>.Value;
            }
            return cached ? Schema(factory) : CreateSchema(factory, afterRead);
        }
        public static RecordSchema<T> Schema<T>(RecordFactory<T> factory) where T : ITransferable
        {
            if (factory == null) Throw.ArgumentNull(nameof(factory));
            var cached = Volatile.Read(ref Cache<T>.Value);
            if (cached != null) { RequireFactory(cached, factory); return cached; }
            lock (Cache<T>.Gate)
            {
                if (Cache<T>.Value != null) { RequireFactory(Cache<T>.Value, factory); return Cache<T>.Value; }
                if (Cache<T>.Building) Throw.InvalidOperation("Recursive Transfer contract preparation: " + typeof(T));
                Cache<T>.Building = true;
                try
                {
                    cached = CreateSchema(factory);
                    Volatile.Write(ref Cache<T>.Value, cached);
                    return cached;
                }
                finally { Cache<T>.Building = false; }
            }
        }
        static void RequireFactory<T>(RecordSchema<T> schema, RecordFactory<T> factory) where T : ITransferable
        {
            if (!ReferenceEquals(schema.Factory, factory) && !schema.Factory.Equals(factory))
                Throw.InvalidOperation("A cached Transfer contract already uses a different factory. Use CreateSchema for an independent contract.");
        }
        public static RecordSchema<T> CreateSchema<T>(RecordFactory<T> factory, CompleteRead<T> afterRead = null) where T : ITransferable
        {
            if (factory == null) Throw.ArgumentNull(nameof(factory));
            var discovery = new TransferPreparation(0);
            Prepare(factory, discovery);
            if (discovery.TypeId == null) Throw.Storage("Transfer must declare Record: " + typeof(T));
            var policy = (StorageUnknownDataAttribute)Attribute.GetCustomAttribute(typeof(T), typeof(StorageUnknownDataAttribute), false);
            if (policy != null && discovery.UnknownDataDeclared && policy.Handling != discovery.UnknownData)
                Throw.Storage("Conflicting unknown-data policies in attribute and Transfer: " + discovery.TypeId);
            var unregistered = (StorageUnregisteredTypesAttribute)Attribute.GetCustomAttribute(typeof(T), typeof(StorageUnregisteredTypesAttribute), false);
            if (unregistered != null && discovery.UnregisteredTypesDeclared && unregistered.Handling != discovery.UnregisteredTypes)
                Throw.Storage("Conflicting unregistered-type policies in attribute and Transfer: " + discovery.TypeId);
            var versions = discovery.Versions;
            int declared = versions.Count;
            if (declared == 0) versions.Add(new TransferVersion(1, 1, true));
            var layouts = new RecordLayout[versions.Count];
            var dependencies = new List<RecordDependency>();
            // One layout already validates unique fields. Cross-version identity needs maps only for multiple layouts.
            var names = versions.Count > 1 ? new Dictionary<int, string>() : null;
            var ids = versions.Count > 1 ? new Dictionary<string, int>(StringComparer.Ordinal) : null;
            for (int i = 0; i < versions.Count; i++)
            {
                var part = new TransferPreparation(versions[i].Version);
                Prepare(factory, part);
                if (part.TypeId != discovery.TypeId || part.VersionKey != discovery.VersionKey || part.Versions.Count != declared ||
                    part.UnknownDataDeclared != discovery.UnknownDataDeclared || part.UnknownData != discovery.UnknownData ||
                    part.UnregisteredTypesDeclared != discovery.UnregisteredTypesDeclared || part.UnregisteredTypes != discovery.UnregisteredTypes ||
                    part.KnownTypes.Count != discovery.KnownTypes.Count)
                    Throw.Storage("Record declarations must not depend on record values or the selected version.");
                for (int v = 0; v < declared; v++)
                    if (!part.Versions[v].Equals(versions[v])) Throw.Storage("Version declarations changed during preparation.");
                if (part.Aliases.Count != discovery.Aliases.Count) Throw.Storage("Type aliases changed during preparation.");
                for (int k = 0; k < part.KnownTypes.Count; k++)
                    if (part.KnownTypes[k] != discovery.KnownTypes[k]) Throw.Storage("KnownType declarations changed during preparation.");
                for (int a = 0; a < part.Aliases.Count; a++)
                    if (part.Aliases[a] != discovery.Aliases[a]) Throw.Storage("Type aliases changed during preparation.");
                if (names != null) foreach (var key in part.Fields)
                {
                    if (names.TryGetValue(key.Id, out var name) && name != key.Name ||
                        ids.TryGetValue(key.Name, out int id) && id != key.Id)
                        Throw.Storage("Field IDs and JSON keys must retain their identity across versions: " + discovery.TypeId + "." + key.Name);
                    names[key.Id] = key.Name; ids[key.Name] = key.Id;
                }
                layouts[i] = new RecordLayout(versions[i].Version, versions[i].Minimum, part.Fields.ToArray()) { StrictVersion = versions[i].Strict };
                dependencies.AddRange(part.Dependencies);
            }
            return new RecordSchema<T>(new RecordSchema.Definition(discovery.TypeId, discovery.VersionKey, layouts), factory, null, afterRead, TransferValue<T>)
            { TransferDefined = true, DeclaredVersions = declared, Dependencies = dependencies.ToArray(), Aliases = discovery.Aliases.ToArray(),
                UnknownDataDeclared = discovery.UnknownDataDeclared, UnknownDataPolicy = policy?.Handling ?? discovery.UnknownData,
                KnownTypes = discovery.KnownTypes.ToArray(), UnregisteredTypesDeclared = discovery.UnregisteredTypesDeclared,
                UnregisteredTypesPolicy = unregistered?.Handling ?? discovery.UnregisteredTypes };
        }
        internal static void TransferValue<T>(ReadWriter rw, ref T value) where T : ITransferable => value.Transfer(rw);
        static void Prepare<T>(RecordFactory<T> factory, TransferPreparation part) where T : ITransferable
        {
            var rw = new ReadWriter(null, part);
            try
            {
                var value = factory(part.Version == 0 ? 1 : part.Version);
                if (!typeof(T).IsValueType && value is null) Throw.Storage("Preparation factory returned null.");
                value.Transfer(rw);
                if (!part.Visited || part.Version > 0 && !part.Ended) Throw.Storage("Transfer must enumerate Next and finish with EndWrite.");
            }
            catch (Exception error)
            {
                string path = (part.TypeId ?? typeof(T).FullName) + " (prepare v" + part.Version + ")" +
                    (part.FieldName == null ? "" : "." + part.FieldName + " [field " + part.FieldId + "]");
                if (error is StorageException storage) storage.StoragePath = path;
                error.Data["StoragePath"] = path;
                throw;
            }
        }

    }

    internal readonly struct TransferVersion : IEquatable<TransferVersion>
    {
        internal readonly int Version, Minimum;
        internal readonly bool Strict;
        internal TransferVersion(int version, int minimum, bool strict) { Version = version; Minimum = minimum; Strict = strict; }
        public bool Equals(TransferVersion other) => Version == other.Version && Minimum == other.Minimum && Strict == other.Strict;
    }

    internal sealed class TransferPreparation
    {
        internal readonly int Version;
        internal readonly List<TransferVersion> Versions = new List<TransferVersion>();
        internal readonly List<string> Aliases = new List<string>();
        internal readonly List<FieldKey> Fields = new List<FieldKey>();
        readonly HashSet<string> fieldNames = new HashSet<string>(StringComparer.Ordinal);
        internal readonly List<RecordDependency> Dependencies = new List<RecordDependency>();
        internal string TypeId, VersionKey, FieldName;
        internal int FieldId = -1;
        internal bool Ended, Visited, Consumed, UnknownDataDeclared, UnregisteredTypesDeclared;
        internal readonly List<Type> KnownTypes = new List<Type>();
        internal UnregisteredTypeHandling UnregisteredTypes = UnregisteredTypeHandling.Inherit;
        internal UnknownDataHandling UnknownData = UnknownDataHandling.Inherit;
        internal TransferPreparation(int version) { Version = version; }
        internal bool Next()
        {
            Visited = true;
            if (Version == 0 || Ended) return false;
            if (++FieldId >= 65536) Throw.Storage("Missing EndWrite or excessively sparse preparation field IDs.");
            FieldName = null; Consumed = false;
            return true;
        }
        internal void KnownField(string name)
        {
            FieldName = name;
            if (!Visited || FieldId < 0 || Ended || Consumed) Throw.Storage("No preparation field, or field declared twice.");
            var key = new FieldKey(FieldId, name);
            if (!fieldNames.Add(name)) Throw.Storage("Duplicate preparation field key: " + name);
            Fields.Add(key);
            Consumed = true;
        }
        internal void Field<T>(string name, StorageFieldEncoding encoding, bool explicitHandler = false)
        {
            KnownField(name);
            if (!explicitHandler)
            {
                _ = StorageValueTransfer.Get<T>(encoding);
                AttributedStorage.Collect(typeof(T), encoding, new StorageFieldAttribute(FieldId, name), Dependencies);
            }
        }
    }
}
