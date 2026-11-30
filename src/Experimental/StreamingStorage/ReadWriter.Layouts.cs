using System;
using System.Buffers;
using System.Runtime.InteropServices;

namespace DCFApixels.WhimTex.Storage
{
    public sealed partial class ReadWriter
    {
        StorageLayout valueLayout;
        bool valueTransferred;

        internal void TransferValue<T>(ref T value, StorageValueHandler<T> handler)
        {
            if (valueLayout != null) Throw.InvalidOperation("A value adapter must transfer components, not nested fields.");
            if (IsReading && typeof(T).IsValueType && Current.Kind == WireKind.Null) Throw.Storage("Null cannot initialize a value type.");
            if (Null(!typeof(T).IsValueType && value is null)) { if (IsReading) value = default; return; }
            Begin(handler.Layout.Kind);
            if (handler.Layout.Kind == WireKind.Extended) wire.BeginExtended(handler.Layout.Id, handler.Layout.ByteCount);
            valueLayout = handler.Layout; valueTransferred = false;
            try
            {
                handler.Transfer(this, ref value);
                if (!valueTransferred) Throw.Storage("Value adapter did not transfer its layout.");
                if (!typeof(T).IsValueType && value is null) Throw.Storage("Value adapter returned null for non-null data.");
            }
            finally { valueLayout = null; valueTransferred = false; }
            if (handler.Layout.Kind == WireKind.Extended) wire.EndExtended();
        }
        void RequireValue(WireKind component, int count)
        {
            if (valueLayout == null || valueTransferred) Throw.InvalidOperation("Transfer one complete value inside a value adapter.");
            if (valueLayout.Component != component || valueLayout.ComponentCount != count)
                Throw.Storage("Adapter components do not match StorageLayout " + valueLayout.Id);
            valueTransferred = true;
        }
        public void Components(Span<float> values)
        {
            RequireValue(WireKind.Float32, values.Length);
            if (valueLayout.Representation == WireKind.Float32) wire.Scalar(ref values[0]);
            else wire.Components(values);
        }
        public void Components(Span<int> values)
        {
            RequireValue(WireKind.Int32, values.Length);
            if (valueLayout.Representation == WireKind.Int32) wire.Scalar(ref values[0]);
            else wire.Components(values);
        }
        public void Components(ref float x, ref float y)
        { Span<float> v = stackalloc float[2] { x, y }; Components(v); if (IsReading) { x = v[0]; y = v[1]; } }
        public void Components(ref float x, ref float y, ref float z)
        { Span<float> v = stackalloc float[3] { x, y, z }; Components(v); if (IsReading) { x = v[0]; y = v[1]; z = v[2]; } }
        public void Components(ref float x, ref float y, ref float z, ref float w)
        { Span<float> v = stackalloc float[4] { x, y, z, w }; Components(v); if (IsReading) { x = v[0]; y = v[1]; z = v[2]; w = v[3]; } }
        public void Scalar(ref bool value) { RequireValue(WireKind.Bool, 1); wire.Scalar(ref value); }
        public void Scalar(ref int value) { RequireValue(WireKind.Int32, 1); wire.Scalar(ref value); }
        public void Scalar(ref uint value) { RequireValue(WireKind.UInt32, 1); wire.Scalar(ref value); }
        public void Scalar(ref long value) { RequireValue(WireKind.Int64, 1); wire.Scalar(ref value); }
        public void Scalar(ref ulong value) { RequireValue(WireKind.UInt64, 1); wire.Scalar(ref value); }
        public void Scalar(ref float value) { RequireValue(WireKind.Float32, 1); wire.Scalar(ref value); }
        public void Scalar(ref double value) { RequireValue(WireKind.Float64, 1); wire.Scalar(ref value); }
        public void Text(ref string value) { RequireValue(WireKind.String, 1); if (!IsReading && value == null) Throw.Storage("Use a null field for null text."); wire.Text(ref value); }
        public void Blob(ref byte[] value)
        {
            RequireValue(WireKind.Bytes, 1);
            if (!IsReading && value == null) Throw.Storage("Use a null field for a null blob.");
            wire.Bytes(ref value);
        }

        /// <summary>Exact in-memory bytes. The caller owns the struct layout and platform portability contract.</summary>
        public void Raw<T>(ref T value) where T : unmanaged
        {
            T temporary = value;
            var bytes = MemoryMarshal.AsBytes(MemoryMarshal.CreateSpan(ref temporary, 1));
            TransferRaw(bytes);
            if (IsReading) value = temporary;
        }
        /// <summary>Transfer an exact-sized block. Failed reads leave the caller's destination unchanged.</summary>
        public void Raw(Span<byte> bytes)
        {
            if (!IsReading) { TransferRaw(bytes); return; }
            if (bytes.Length > wire.Limits.MaxBlobBytes || bytes.Length > wire.Limits.MaxBytes) Throw.Storage("Raw block exceeds limit.");
            byte[] rented = null;
            Span<byte> temporary = bytes.Length <= 256 ? stackalloc byte[bytes.Length] :
                (rented = ArrayPool<byte>.Shared.Rent(bytes.Length)).AsSpan(0, bytes.Length);
            try { TransferRaw(temporary); temporary.CopyTo(bytes); }
            finally { if (rented != null) ArrayPool<byte>.Shared.Return(rented); }
        }
        void TransferRaw(Span<byte> bytes)
        {
            if (valueLayout == null) { Begin(WireKind.Bytes); wire.Raw(bytes, true); return; }
            if (valueLayout.Kind == WireKind.Bytes) RequireValue(WireKind.Bytes, 1);
            else RequireValue(WireKind.Bytes, bytes.Length);
            wire.Raw(bytes, valueLayout.Kind != WireKind.Extended);
        }
    }
}
