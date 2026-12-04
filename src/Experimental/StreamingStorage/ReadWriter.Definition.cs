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
            if (string.IsNullOrWhiteSpace(typeId) || RuntimeTypeReference.IsClr(typeId) || string.IsNullOrWhiteSpace(versionKey) || versionKey[0] == '$') Throw.Argument("Invalid record identity.");
            preparation.TypeId = typeId; preparation.VersionKey = versionKey;
        }
        public void DefineVersion(int version, bool canWrite = true)
            => DefineVersionCore(version, version, true, canWrite);
        /// <summary>Explicit forward-reader policy, matching the two-number RecordLayout contract.</summary>
        public void DefineVersion(int version, int minimumReaderVersion, bool canWrite = true)
            => DefineVersionCore(version, minimumReaderVersion, false, canWrite);
        void DefineVersionCore(int version, int minimum, bool strict, bool canWrite)
        {
            if (preparation != null) { PrepareVersion(version, minimum, strict); return; }
            ref var frame = ref Current;
            if (!frame.RecordDeclared || frame.Id >= 0 || frame.DefinedVersions >= frame.Schema.layouts.Length ||
                !MatchesVersion(frame.Schema.layouts[frame.DefinedVersions], version, minimum, strict))
                Throw.Storage("Version declaration differs from the prepared contract.");
            if (frame.HeaderPending && canWrite && frame.ChosenLayout == null) frame.ChosenLayout = frame.Schema.layouts[frame.DefinedVersions];
            frame.DefinedVersions++;
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static bool MatchesVersion(RecordLayout layout, int version, int minimum, bool strict)
            => layout.Version == version && layout.MinimumReaderVersion == minimum && layout.StrictVersion == strict;
        [MethodImpl(MethodImplOptions.NoInlining)]
        void PrepareVersion(int version, int minimum, bool strict)
        {
            var versions = preparation.Versions;
            if (preparation.TypeId == null || preparation.Visited || version < 1 || minimum < 1 || minimum > version || versions.Count > 0 && version <= versions[versions.Count - 1].Version)
                Throw.Storage("Declare unique increasing versions after Record and before Next.");
            versions.Add(new TransferVersion(version, minimum, strict));
        }
        /// <summary>Register a former durable type ID. Alias declarations precede Next.</summary>
        public void Alias(string typeId)
        {
            if (preparation != null)
            {
                if (preparation.TypeId == null || preparation.Visited || string.IsNullOrWhiteSpace(typeId) ||
                    RuntimeTypeReference.IsClr(typeId) || typeId == preparation.TypeId || preparation.Aliases.Contains(typeId))
                    Throw.Storage("Invalid, duplicate or late type alias.");
                preparation.Aliases.Add(typeId); return;
            }
            ref var frame = ref Current;
            if (!frame.RecordDeclared || frame.Id >= 0 || frame.DefinedAliases >= frame.Schema.Aliases.Length ||
                frame.Schema.Aliases[frame.DefinedAliases] != typeId)
                Throw.Storage("Type alias differs from the prepared contract.");
            frame.DefinedAliases++;
        }
        /// <summary>Declare once after Record and before Next. Descendants inherit unless they override it.</summary>
        public void UnknownData(UnknownDataHandling handling)
        {
            if ((uint)handling > (uint)UnknownDataHandling.Inherit) Throw.ArgumentOutOfRange(nameof(handling));
            if (preparation != null)
            {
                if (preparation.TypeId == null || preparation.Visited || preparation.UnknownDataDeclared)
                    Throw.Storage("Declare UnknownData once after Record and before Next.");
                preparation.UnknownData = handling; preparation.UnknownDataDeclared = true; return;
            }
            ref var frame = ref Current;
            if (!frame.RecordDeclared || frame.Active || frame.Finished || frame.UnknownDataDeclared ||
                !frame.Schema.UnknownDataDeclared || frame.Schema.UnknownDataPolicy != handling)
                Throw.Storage("UnknownData differs from the prepared contract.");
            frame.UnknownDataDeclared = true;
        }
        void BeginDeclaredWrite()
        {
            ref var frame = ref Current;
            var schema = frame.Schema;
            if (!frame.RecordDeclared || frame.DefinedVersions != schema.DeclaredVersions || frame.DefinedAliases != schema.Aliases.Length || frame.UnknownDataDeclared != schema.UnknownDataDeclared || frame.UnregisteredTypesDeclared != schema.UnregisteredTypesDeclared || frame.DefinedKnownTypes != schema.KnownTypes.Length)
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
        // Owner-side conversions declare their key without running IO or allocating model data in Prepare.
        internal bool PrepareCustomField(string name) => PrepareKnownName(name);
        /// <summary>An explicit converter owns its wire representation and validation.</summary>
        public void Field<T>(ref T value, string name, TransferItem<T> transfer)
        {
            if (transfer == null) Throw.ArgumentNull(nameof(transfer));
            if (!PrepareKnownName(name)) transfer(this, ref value);
        }
        public void Items<T>(ref T[] values, string name, TransferItem<T> transfer)
        {
            if (transfer == null) Throw.ArgumentNull(nameof(transfer));
            if (!PrepareKnownName(name)) Items(ref values, transfer);
        }
        public void Items<T>(ref System.Collections.Generic.List<T> values, string name, TransferItem<T> transfer)
        {
            if (transfer == null) Throw.ArgumentNull(nameof(transfer));
            if (!PrepareKnownName(name)) Items(ref values, transfer);
        }
        public void JsonField<T>(ref T value, string name, bool indent = false)
        { if (!PrepareNamed<T>(name, StorageFieldEncoding.Json)) JsonField(ref value, indent); }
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
