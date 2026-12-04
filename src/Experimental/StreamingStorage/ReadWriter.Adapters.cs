using System;
using System.Collections.Generic;

namespace DCFApixels.WhimTex.Storage
{
    public sealed partial class ReadWriter
    {
        /// <summary>Explicit adapter selection; registration enables the ordinary Field and Items APIs.</summary>
        internal void Value<T>(ref T value, StorageAdapter<T> adapter)
        {
            if (adapter == null) Throw.ArgumentNull(nameof(adapter));
            AdaptedField(ref value, adapter, false, false);
        }

        internal void AdaptedField<T>(ref T value, StorageAdapter<T> adapter, bool json, bool indent)
        {
            if (IsReading && typeof(T).IsValueType && Current.Kind == WireKind.Null)
                Throw.Storage("Null cannot initialize an adapted value record.");
            if (Null(!typeof(T).IsValueType && value is null)) { if (IsReading) value = default; return; }
            if (json)
            {
                var record = adapter.Wrap(IsReading ? default : value);
                if (!IsReading) record.Extensions = AdapterData(adapter, ref record);
                JsonField(ref record, adapter.Schema, indent);
                if (IsReading) { RetainAdapter(adapter, ref record); value = record.Value; }
                return;
            }
            Begin(WireKind.Record);
            if (IsReading) value = ReadAdapted(adapter, wire.ReadHeader(adapter.Schema));
            else WriteAdapted(ref value, adapter, false);
        }

        internal T ReadAdapted<T>(StorageAdapter<T> adapter, RecordHeader header)
        {
            var record = ReadRecord(adapter.Schema, header);
            RetainAdapter(adapter, ref record);
            return record.Value;
        }
        internal void WriteAdapted<T>(ref T value, StorageAdapter<T> adapter, bool type)
        {
            var record = adapter.Wrap(value);
            record.Extensions = AdapterData(adapter, ref record);
            WriteRecord(ref record, adapter.Schema, type);
        }

        int RecordOwner()
        {
            int owner = depth - 1;
            while (owner >= 0 && frames[owner].Item) owner--;
            if (owner < 0) Throw.InvalidOperation("A value requires an owning record.");
            return owner;
        }
        bool CanDiscardUnknown()
        {
            ref var owner = ref frames[RecordOwner()];
            return !owner.Schema.Extensible && owner.IgnoreUnknownData;
        }
        string AdapterSlot(int owner)
        {
            string slot = "f" + frames[owner].Id;
            for (int i = owner + 1; i < depth; i++) slot += "/i" + frames[i].Index;
            return slot;
        }
        byte[] AdapterKnownBytes<T>(StorageAdapter<T> adapter, ref AdaptedValue<T> record)
            => new StorageSerializer(registry, wire.Limits).KnownBytes(record, adapter.Schema);

        void RetainAdapter<T>(StorageAdapter<T> adapter, ref AdaptedValue<T> record)
        {
            if (record.Extensions == null || record.Extensions.IsFullyUnderstood) return;
            int owner = RecordOwner();
            ref var frame = ref frames[owner];
            if (frame.Extensions == null) frame.Extensions = new ExtensionData();
            if (frame.Extensions.Adapters == null) frame.Extensions.Adapters = new List<AdapterExtension>();
            frame.Extensions.Adapters.Add(new AdapterExtension {
                Slot = AdapterSlot(owner), FieldId = frame.Id, FieldName = frame.Name ?? frame.Layout.Name(frame.Id),
                TypeId = adapter.Schema.TypeId, Data = record.Extensions,
                KnownValue = owner != depth - 1 ? AdapterKnownBytes(adapter, ref record) : null
            });
        }
        ExtensionData AdapterData<T>(StorageAdapter<T> adapter, ref AdaptedValue<T> record)
        {
            if (SuppressExtensions) return null;
            int owner = RecordOwner();
            ref var frame = ref frames[owner];
            var retained = frame.Extensions?.Adapters;
            if (retained == null) return null;
            string slot = AdapterSlot(owner);
            foreach (var entry in retained)
            {
                if (entry.Slot != slot) continue;
                if (entry.TypeId != adapter.Schema.TypeId)
                    Throw.Storage("Cannot replace the type of an adapted field with retained unknown data.");
                if (entry.KnownValue != null && !entry.KnownValue.AsSpan().SequenceEqual(AdapterKnownBytes(adapter, ref record)))
                    Throw.Storage("An adapted collection item with unknown data changed or moved. Preserve its wrapper or explicitly discard the field's extensions.");
                if (frame.AdapterWrites == null) frame.AdapterWrites = new HashSet<AdapterExtension>();
                frame.AdapterWrites.Add(entry);
                return entry.Data;
            }
            return null;
        }
        static void RequireAdapterWrites(ref Frame frame)
        {
            var retained = frame.Extensions?.Adapters;
            if (retained != null && retained.Count != (frame.AdapterWrites?.Count ?? 0))
                Throw.Storage("An adapted field with unknown data was omitted or removed. Explicitly discard its extensions before replacing it.");
        }
    }

    internal sealed class AdapterExtension
    {
        internal string Slot, FieldName, TypeId;
        internal int FieldId;
        internal ExtensionData Data;
        internal byte[] KnownValue;
        internal AdapterExtension Clone() => new AdapterExtension {
            Slot = Slot, FieldName = FieldName, TypeId = TypeId, FieldId = FieldId,
            Data = Data.Clone(), KnownValue = KnownValue
        };
    }
}
