using System;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace DCFApixels.WhimTex.Storage
{
    public sealed partial class ReadWriter
    {
        // Keep the existing typed value paths direct; names add no delegate dispatch.
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Field(ref bool value, string name)
        { if (!PrepareKnownName(name)) Value(ref value); }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Field(ref int value, string name)
        { if (!PrepareKnownName(name)) Value(ref value); }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Field(ref uint value, string name)
        { if (!PrepareKnownName(name)) Value(ref value); }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Field(ref long value, string name)
        { if (!PrepareKnownName(name)) Value(ref value); }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Field(ref ulong value, string name)
        { if (!PrepareKnownName(name)) Value(ref value); }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Field(ref float value, string name)
        { if (!PrepareKnownName(name)) Value(ref value); }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Field(ref double value, string name)
        { if (!PrepareKnownName(name)) Value(ref value); }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Field(ref byte value, string name)
        { if (!PrepareKnownName(name)) Value(ref value); }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Field(ref sbyte value, string name)
        { if (!PrepareKnownName(name)) Value(ref value); }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Field(ref short value, string name)
        { if (!PrepareKnownName(name)) Value(ref value); }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Field(ref ushort value, string name)
        { if (!PrepareKnownName(name)) Value(ref value); }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Field(ref char value, string name)
        { if (!PrepareKnownName(name)) Value(ref value); }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Field(ref string value, string name)
        { if (!PrepareKnownName(name)) Value(ref value); }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Field(ref byte[] value, string name)
        { if (!PrepareKnownName(name)) Value(ref value); }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Field(ref Vector2 value, string name)
        { if (!PrepareKnownName(name)) Value(ref value); }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Field(ref Vector3 value, string name)
        { if (!PrepareKnownName(name)) Value(ref value); }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Field(ref Vector4 value, string name)
        { if (!PrepareKnownName(name)) Value(ref value); }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Field(ref Color value, string name)
        { if (!PrepareKnownName(name)) Value(ref value); }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Field(ref Quaternion value, string name)
        { if (!PrepareKnownName(name)) Value(ref value); }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Field(ref System.Numerics.Vector2 value, string name)
        { if (!PrepareKnownName(name)) Value(ref value); }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Field(ref System.Numerics.Vector3 value, string name)
        { if (!PrepareKnownName(name)) Value(ref value); }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Field(ref System.Numerics.Vector4 value, string name)
        { if (!PrepareKnownName(name)) Value(ref value); }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Field(ref System.Numerics.Quaternion value, string name)
        { if (!PrepareKnownName(name)) Value(ref value); }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Field(ref Vector2Int value, string name)
        { if (!PrepareKnownName(name)) Value(ref value); }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Field(ref Vector3Int value, string name)
        { if (!PrepareKnownName(name)) Value(ref value); }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Field(ref Color32 value, string name)
        { if (!PrepareKnownName(name)) Value(ref value); }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Field(ref Matrix4x4 value, string name)
        { if (!PrepareKnownName(name)) Value(ref value); }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Field(ref decimal value, string name)
        { if (!PrepareKnownName(name)) Value(ref value); }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Field(ref Guid value, string name)
        { if (!PrepareKnownName(name)) Value(ref value); }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Field(ref float[] values, string name)
        { if (!PrepareKnownName(name)) Value(ref values); }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Field(ref int[] values, string name)
        { if (!PrepareKnownName(name)) Value(ref values); }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Field(ref string[] values, string name)
        { if (!PrepareKnownName(name)) Value(ref values); }
        public void Field(ref float value, string name, float defaultValue)
        {
            if (PrepareDefault(name)) return;
            if (Current.ReadDefaults) value = defaultValue;
            else if (IsReading || BitConverter.SingleToInt32Bits(value) != BitConverter.SingleToInt32Bits(defaultValue)) Value(ref value);
        }
        public void Field(ref int value, string name, int defaultValue)
        {
            if (PrepareDefault(name)) return;
            if (Current.ReadDefaults) value = defaultValue;
            else if (IsReading || value != defaultValue) Value(ref value);
        }
        public void Field(ref bool value, string name, bool defaultValue)
        {
            if (PrepareDefault(name)) return;
            if (Current.ReadDefaults) value = defaultValue;
            else if (IsReading || value != defaultValue) Value(ref value);
        }
        bool PrepareDefault(string name)
        {
            if (PrepareKnownName(name))
            {
                if (preparation.DefaultFields == null) preparation.DefaultFields = new System.Collections.Generic.List<int>();
                preparation.DefaultFields.Add(preparation.FieldId); return true;
            }
            if (Current.ReadDefaults)
            {
                if (Current.Consumed) Throw.InvalidOperation("Field transferred twice.");
                Current.Consumed = true;
            }
            return false;
        }
        public void Field<T>(ref T value, string name, RecordSchema<T> schema)
        {
            if (schema == null) Throw.ArgumentNull(nameof(schema));
            if (PrepareNamed<T>(name, explicitHandler: true))
            { if (schema.Dependencies != null) preparation.Dependencies.AddRange(schema.Dependencies); return; }
            Value(ref value, schema);
        }
        public void Field<T>(ref T value, string name, StorageAdapter<T> adapter)
        {
            if (adapter == null) Throw.ArgumentNull(nameof(adapter));
            if (!PrepareNamed<T>(name, explicitHandler: true)) Value(ref value, adapter);
        }

        /// <summary>Transfer a collection element from an explicit Items callback; never a record field.</summary>
        public void Item<T>(ref T value, StorageFieldEncoding encoding = StorageFieldEncoding.Default)
        { RequireItem(); StorageValueTransfer.Get<T>(encoding)(this, ref value); }
        public void Item<T>(ref T value, RecordSchema<T> schema)
        { RequireItem(); Value(ref value, schema); }
        public void Item<T>(ref T value, StorageAdapter<T> adapter)
        { RequireItem(); Value(ref value, adapter); }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        void RequireItem()
        { if (!Current.Item) Throw.InvalidOperation("Item is only valid inside a collection element callback. Use named Field for records."); }
    }
}
