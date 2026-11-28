using System;
using UnityEngine;

namespace DCFApixels.WhimTex.Storage
{
    public sealed partial class ReadWriter
    {
        // Shared physical layouts are explicit: Color/Quaternion/Vector4 are four float32 values.
        // No normalization, clamping, channel padding or color-space conversion is performed.
        public void Field(ref Vector2 value)
        { Begin(WireKind.Float2); wire.BeginComponents(2); wire.Scalar(ref value.x); wire.Scalar(ref value.y); wire.EndComponents(); }
        public void Field(ref Vector3 value)
        { Begin(WireKind.Float3); wire.BeginComponents(3); wire.Scalar(ref value.x); wire.Scalar(ref value.y); wire.Scalar(ref value.z); wire.EndComponents(); }
        public void Field(ref Vector4 value)
        { Begin(WireKind.Float4); wire.BeginComponents(4); wire.Scalar(ref value.x); wire.Scalar(ref value.y); wire.Scalar(ref value.z); wire.Scalar(ref value.w); wire.EndComponents(); }
        public void Field(ref Color value)
        { Begin(WireKind.Float4); wire.BeginComponents(4); wire.Scalar(ref value.r); wire.Scalar(ref value.g); wire.Scalar(ref value.b); wire.Scalar(ref value.a); wire.EndComponents(); }
        public void Field(ref Quaternion value)
        { Begin(WireKind.Float4); wire.BeginComponents(4); wire.Scalar(ref value.x); wire.Scalar(ref value.y); wire.Scalar(ref value.z); wire.Scalar(ref value.w); wire.EndComponents(); }
        public void Field(ref System.Numerics.Vector2 value)
        { Begin(WireKind.Float2); wire.BeginComponents(2); wire.Scalar(ref value.X); wire.Scalar(ref value.Y); wire.EndComponents(); }
        public void Field(ref System.Numerics.Vector3 value)
        { Begin(WireKind.Float3); wire.BeginComponents(3); wire.Scalar(ref value.X); wire.Scalar(ref value.Y); wire.Scalar(ref value.Z); wire.EndComponents(); }
        public void Field(ref System.Numerics.Vector4 value)
        { Begin(WireKind.Float4); wire.BeginComponents(4); wire.Scalar(ref value.X); wire.Scalar(ref value.Y); wire.Scalar(ref value.Z); wire.Scalar(ref value.W); wire.EndComponents(); }
        public void Field(ref System.Numerics.Quaternion value)
        { Begin(WireKind.Float4); wire.BeginComponents(4); wire.Scalar(ref value.X); wire.Scalar(ref value.Y); wire.Scalar(ref value.Z); wire.Scalar(ref value.W); wire.EndComponents(); }
        public void Field(ref Vector2Int value)
        {
            Begin(WireKind.Int2); wire.BeginComponents(2); int x = value.x, y = value.y;
            wire.Scalar(ref x); wire.Scalar(ref y); wire.EndComponents(); if (IsReading) value = new Vector2Int(x, y);
        }
        public void Field(ref Vector3Int value)
        {
            Begin(WireKind.Int3); wire.BeginComponents(3); int x = value.x, y = value.y, z = value.z;
            wire.Scalar(ref x); wire.Scalar(ref y); wire.Scalar(ref z); wire.EndComponents(); if (IsReading) value = new Vector3Int(x, y, z);
        }
        public void Field(ref Color32 value)
        {
            uint packed = (uint)(value.r | value.g << 8 | value.b << 16 | value.a << 24);
            Field(ref packed);
            if (IsReading) value = new Color32((byte)packed, (byte)(packed >> 8), (byte)(packed >> 16), (byte)(packed >> 24));
        }
        public void Field(ref Matrix4x4 value)
        {
            Begin(WireKind.Matrix4); wire.BeginComponents(16);
            for (int row = 0; row < 4; row++) for (int column = 0; column < 4; column++)
            { float component = value[row, column]; wire.Scalar(ref component); if (IsReading) value[row, column] = component; }
            wire.EndComponents();
        }
        public void Field(ref decimal value)
        {
            Begin(WireKind.Decimal); wire.BeginComponents(4);
            // Decimal is uncommon in image data. Its bits API allocates; binary float/vector paths do not.
            int[] bits = IsReading ? new int[4] : decimal.GetBits(value);
            for (int i = 0; i < 4; i++) wire.Scalar(ref bits[i]);
            wire.EndComponents(); if (IsReading) value = new decimal(bits);
        }
        public void Field(ref Guid value)
        {
            // Canonical byte order is Guid.ToByteArray, never a platform memory dump.
            byte[] bytes = IsReading ? null : value.ToByteArray(); Field(ref bytes);
            if (IsReading) { if (bytes == null || bytes.Length != 16) throw new StorageException("Invalid GUID."); value = new Guid(bytes); }
        }
        static readonly TransferItem<string> StringItem = (ReadWriter rw, ref string value) => rw.Field(ref value);
        public void Field(ref float[] values)
        { if (Null(values == null)) { if (IsReading) values = null; return; } Begin(WireKind.Float32Array); wire.FloatValues(ref values); }
        public void Field(ref int[] values)
        { if (Null(values == null)) { if (IsReading) values = null; return; } Begin(WireKind.Int32Array); wire.IntValues(ref values); }
        public void Field(ref string[] values) => Items(ref values, StringItem);
    }
}
