using System;
using System.Runtime.CompilerServices;

namespace DCFApixels.WhimTex.Storage
{
    public sealed partial class ReadWriter
    {
        internal TransferPreparation preparation;
        public StorageFormat Format { get { if (wire == null) Throw.InvalidOperation("No active storage format during preparation."); return wire.Format; } }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Record(string typeId, string versionKey = "recordVersion")
        {
            if (preparation != null) { PrepareRecord(typeId, versionKey); return; }
            ref var frame = ref Current;
            if (frame.RecordDeclared || frame.Id >= 0 || frame.Schema?.TypeId != typeId || frame.Schema.VersionKey != versionKey)
                Throw.Storage("Record declaration differs from the prepared contract.");
            frame.RecordDeclared = true;
        }
        [MethodImpl(MethodImplOptions.NoInlining)]
        void PrepareRecord(string typeId, string versionKey)
        {
            if (preparation.Visited || preparation.TypeId != null) Throw.Storage("Record must be declared once before Next.");
            if (string.IsNullOrWhiteSpace(typeId) || string.IsNullOrWhiteSpace(versionKey) || versionKey[0] == '$') Throw.Argument("Invalid record identity.");
            preparation.TypeId = typeId; preparation.VersionKey = versionKey;
        }
        public void DefineVersion(int version, bool canWrite = true)
        {
            if (preparation != null) { PrepareVersion(version); return; }
            ref var frame = ref Current;
            if (!frame.RecordDeclared || frame.Id >= 0 || frame.DefinedVersions >= frame.Schema.layouts.Length ||
                frame.Schema.layouts[frame.DefinedVersions].Version != version)
                Throw.Storage("Version declaration differs from the prepared contract.");
            if (frame.HeaderPending && canWrite && frame.ChosenLayout == null) frame.ChosenLayout = frame.Schema.layouts[frame.DefinedVersions];
            frame.DefinedVersions++;
        }
        [MethodImpl(MethodImplOptions.NoInlining)]
        void PrepareVersion(int version)
        {
            var versions = preparation.Versions;
            if (preparation.TypeId == null || preparation.Visited || version < 1 || versions.Count > 0 && version <= versions[versions.Count - 1])
                Throw.Storage("Declare unique increasing versions after Record and before Next.");
            versions.Add(version);
        }
        void BeginDeclaredWrite()
        {
            ref var frame = ref Current;
            var schema = frame.Schema;
            if (!frame.RecordDeclared || frame.DefinedVersions != schema.DeclaredVersions)
                Throw.Storage("Missing prepared record/version declarations.");
            var layout = schema.DeclaredVersions == 0 ? schema.layouts[0] : frame.ChosenLayout;
            if (layout == null) Throw.Storage("No lossless writer for " + schema.TypeId);
            frame.HeaderPending = false;
            BeginWriteRecord(schema, layout, frame.Extensions, frame.IncludeType);
        }
        /// <summary>Names define the contract during preparation and validate it during IO.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Field<T>(ref T value, string name, StorageFieldEncoding encoding = StorageFieldEncoding.Default)
        {
            if (PrepareNamed<T>(name, encoding)) return;
            StorageValueTransfer.Get<T>(encoding)(this, ref value);
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        bool PrepareKnownName(string name)
        {
            // Typed built-ins already know their handler and have no record dependencies.
            if (preparation != null) { preparation.KnownField(name); return true; }
            ValidateFieldName(name); return false;
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        bool PrepareNamed<T>(string name, StorageFieldEncoding encoding = StorageFieldEncoding.Default, bool explicitHandler = false)
        {
            if (preparation != null) { CollectNamed<T>(name, encoding, explicitHandler); return true; }
            ValidateFieldName(name);
            return false;
        }
        [MethodImpl(MethodImplOptions.NoInlining)]
        void CollectNamed<T>(string name, StorageFieldEncoding encoding, bool explicitHandler)
            => preparation.Field<T>(name, encoding, explicitHandler);
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        void ValidateFieldName(string name)
        {
            ref var frame = ref Current;
            // Next already resolves output/JSON names. Binary input resolves its ID only here.
            if (name == null || frame.Item || frame.Id < 0 || !frame.Active ||
                (frame.Name ?? frame.Layout?.Name(frame.Id)) != name) BadFieldName(name);
        }
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void BadFieldName(string name) => Throw.Storage("Field key differs from the prepared contract: " + name);
        internal void NullableField<T>(ref T? value) where T : struct
        {
            if (Null(!value.HasValue)) { if (IsReading) value = null; return; }
            T item = value.GetValueOrDefault();
            StorageValueTransfer.Get<T>()(this, ref item);
            if (IsReading) value = item;
        }
    }
}
