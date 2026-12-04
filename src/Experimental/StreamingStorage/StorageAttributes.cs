using System;

namespace DCFApixels.WhimTex.Storage
{
    /// <summary>Durable identity, independent of the CLR name. Registration remains explicit.</summary>
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct, Inherited = false)]
    public sealed class StorageRecordAttribute : Attribute
    {
        public string TypeId { get; }
        public string VersionKey { get; set; } = "recordVersion";
        public string[] Aliases { get; set; } = Array.Empty<string>();
        public StorageRecordAttribute(string typeId) { TypeId = typeId; }
    }

    /// <summary>Declare each supported layout. Without this attribute the sole layout is 1/1.</summary>
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct, AllowMultiple = true, Inherited = false)]
    public sealed class StorageVersionAttribute : Attribute
    {
        public int Version { get; }
        public int MinimumReaderVersion { get; }
        internal bool StrictVersion;
        public StorageVersionAttribute(int version) : this(version, version) { StrictVersion = true; }
        public StorageVersionAttribute(int version, int minimumReaderVersion)
        { Version = version; MinimumReaderVersion = minimumReaderVersion; }
    }

    public enum StorageFieldEncoding { Default, Polymorphic, Json }

    /// <summary>Override the inherited unknown-data policy for this record and its descendants.</summary>
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct, Inherited = false)]
    public sealed class StorageUnknownDataAttribute : Attribute
    {
        public UnknownDataHandling Handling { get; }
        public StorageUnknownDataAttribute(UnknownDataHandling handling)
        {
            if ((uint)handling > (uint)UnknownDataHandling.Inherit) Throw.ArgumentOutOfRange(nameof(handling));
            Handling = handling;
        }
    }

    /// <summary>Override runtime type-name fallback for this record and its descendants.</summary>
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct, Inherited = false)]
    public sealed class StorageUnregisteredTypesAttribute : Attribute
    {
        public UnregisteredTypeHandling Handling { get; }
        public StorageUnregisteredTypesAttribute(UnregisteredTypeHandling handling)
        {
            if ((uint)handling > (uint)UnregisteredTypeHandling.Inherit) Throw.ArgumentOutOfRange(nameof(handling));
            Handling = handling;
        }
    }

    /// <summary>Instance bool Method(int version): certify a lossless representation of the owner.</summary>
    [AttributeUsage(AttributeTargets.Method, Inherited = false)]
    public sealed class StorageCanWriteVersionAttribute : Attribute { }

    /// <summary>Instance void Method(int version): migrate/validate after all fields have been read.</summary>
    [AttributeUsage(AttributeTargets.Method, Inherited = false)]
    public sealed class StorageAfterReadAttribute : Attribute { }

    /// <summary>Opt-in fields only. Freeze both ID and JSON key; CLR names/order are not stored.</summary>
    [AttributeUsage(AttributeTargets.Field, Inherited = false)]
    public sealed class StorageFieldAttribute : Attribute
    {
        public int Id { get; }
        public string Name { get; }
        public int SinceVersion { get; set; } = 1;
        public int UntilVersion { get; set; } = int.MaxValue;
        public StorageFieldEncoding Encoding { get; set; }
        public StorageFieldAttribute(int id, string name) { Id = id; Name = name; }
    }

}
