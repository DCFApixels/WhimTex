using System;

namespace DCFApixels.WhimTex.Storage
{
    public sealed partial class ReadWriter
    {
        internal TransferPreparation preparation;
        public StorageFormat Format { get { if (wire == null) Throw.InvalidOperation("No active storage format during preparation."); return wire.Format; } }
        public void Record(string typeId, string versionKey = "recordVersion")
        {
            if (preparation != null)
            {
                if (preparation.Visited || preparation.TypeId != null) Throw.Storage("Record must be declared once before Next.");
                if (string.IsNullOrWhiteSpace(typeId) || string.IsNullOrWhiteSpace(versionKey) || versionKey[0] == '$') Throw.Argument("Invalid record identity.");
                preparation.TypeId = typeId; preparation.VersionKey = versionKey; return;
            }
            ref var frame = ref Current;
            if (frame.RecordDeclared || frame.Id >= 0 || frame.Schema?.TypeId != typeId || frame.Schema.VersionKey != versionKey)
                Throw.Storage("Record declaration differs from the prepared contract.");
            frame.RecordDeclared = true;
        }
        public void DefineVersion(int version, bool canWrite = true)
        {
            if (preparation != null)
            {
                var versions = preparation.Versions;
                if (preparation.TypeId == null || preparation.Visited || version < 1 || versions.Count > 0 && version <= versions[versions.Count - 1])
                    Throw.Storage("Declare unique increasing versions after Record and before Next.");
                versions.Add(version); return;
            }
            ref var frame = ref Current;
            if (!frame.RecordDeclared || frame.Id >= 0 || frame.DefinedVersions >= frame.Schema.layouts.Length ||
                frame.Schema.layouts[frame.DefinedVersions].Version != version)
                Throw.Storage("Version declaration differs from the prepared contract.");
            frame.DefinedVersions++;
            if (frame.HeaderPending && canWrite && frame.ChosenVersion == 0) frame.ChosenVersion = version;
        }
        void BeginDeclaredWrite()
        {
            ref var frame = ref Current;
            var schema = frame.Schema;
            if (!frame.RecordDeclared || frame.DefinedVersions != schema.DeclaredVersions)
                Throw.Storage("Missing prepared record/version declarations.");
            int version = schema.DeclaredVersions == 0 ? 1 : frame.ChosenVersion;
            if (version == 0) Throw.Storage("No lossless writer for " + schema.TypeId);
            var layout = schema.ForRead(version, version);
            frame.HeaderPending = false;
            BeginWriteRecord(schema, layout, frame.Extensions, frame.IncludeType);
        }
        /// <summary>Names define the contract during preparation and validate it during IO.</summary>
        public void Field<T>(ref T value, string name, StorageFieldEncoding encoding = StorageFieldEncoding.Default)
        {
            if (preparation != null) { preparation.Field<T>(name, encoding); return; }
            if (Current.Layout?.Name(Current.Id) != name) Throw.Storage("Field key differs from the prepared contract: " + name);
            StorageValueTransfer.Get<T>(encoding)(this, ref value);
        }
        internal void NullableField<T>(ref T? value) where T : struct
        {
            if (Null(!value.HasValue)) { if (IsReading) value = null; return; }
            T item = value.GetValueOrDefault();
            StorageValueTransfer.Get<T>()(this, ref item);
            if (IsReading) value = item;
        }
    }
}
