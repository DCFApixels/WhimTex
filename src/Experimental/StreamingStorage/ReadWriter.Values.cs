using System;
using UnityEngine;

namespace DCFApixels.WhimTex.Storage
{
    public sealed partial class ReadWriter
    {
        // Shared physical layouts are explicit: Color/Quaternion/Vector4 are four float32 values.
        // No normalization, clamping, channel padding or color-space conversion is performed.
        internal void Value(ref Vector2 value)
        { if (Storage.TryTransfer(this, ref value)) return;
            Begin(WireKind.Float2);
            Span<float> values = stackalloc float[2] { value.x, value.y };
            wire.Components(values);
            if (IsReading) { value.x = values[0]; value.y = values[1]; }
        }
        internal void Value(ref Vector3 value)
        { if (Storage.TryTransfer(this, ref value)) return;
            Begin(WireKind.Float3);
            Span<float> values = stackalloc float[3] { value.x, value.y, value.z };
            wire.Components(values);
            if (IsReading) { value.x = values[0]; value.y = values[1]; value.z = values[2]; }
        }
        internal void Value(ref Vector4 value)
        { if (Storage.TryTransfer(this, ref value)) return;
            Begin(WireKind.Float4);
            Span<float> values = stackalloc float[4] { value.x, value.y, value.z, value.w };
            wire.Components(values);
            if (IsReading) { value.x = values[0]; value.y = values[1]; value.z = values[2]; value.w = values[3]; }
        }
        internal void Value(ref Color value)
        { if (Storage.TryTransfer(this, ref value)) return;
            Begin(WireKind.Float4);
            Span<float> values = stackalloc float[4] { value.r, value.g, value.b, value.a };
            wire.Components(values);
            if (IsReading) { value.r = values[0]; value.g = values[1]; value.b = values[2]; value.a = values[3]; }
        }
        internal void Value(ref Quaternion value)
        { if (Storage.TryTransfer(this, ref value)) return;
            Begin(WireKind.Float4);
            Span<float> values = stackalloc float[4] { value.x, value.y, value.z, value.w };
            wire.Components(values);
            if (IsReading) { value.x = values[0]; value.y = values[1]; value.z = values[2]; value.w = values[3]; }
        }
        internal void Value(ref System.Numerics.Vector2 value)
        { if (Storage.TryTransfer(this, ref value)) return;
            Begin(WireKind.Float2);
            Span<float> values = stackalloc float[2] { value.X, value.Y };
            wire.Components(values);
            if (IsReading) { value.X = values[0]; value.Y = values[1]; }
        }
        internal void Value(ref System.Numerics.Vector3 value)
        { if (Storage.TryTransfer(this, ref value)) return;
            Begin(WireKind.Float3);
            Span<float> values = stackalloc float[3] { value.X, value.Y, value.Z };
            wire.Components(values);
            if (IsReading) { value.X = values[0]; value.Y = values[1]; value.Z = values[2]; }
        }
        internal void Value(ref System.Numerics.Vector4 value)
        { if (Storage.TryTransfer(this, ref value)) return;
            Begin(WireKind.Float4);
            Span<float> values = stackalloc float[4] { value.X, value.Y, value.Z, value.W };
            wire.Components(values);
            if (IsReading) { value.X = values[0]; value.Y = values[1]; value.Z = values[2]; value.W = values[3]; }
        }
        internal void Value(ref System.Numerics.Quaternion value)
        { if (Storage.TryTransfer(this, ref value)) return;
            Begin(WireKind.Float4);
            Span<float> values = stackalloc float[4] { value.X, value.Y, value.Z, value.W };
            wire.Components(values);
            if (IsReading) { value.X = values[0]; value.Y = values[1]; value.Z = values[2]; value.W = values[3]; }
        }
        internal void Value(ref Vector2Int value)
        { if (Storage.TryTransfer(this, ref value)) return;
            Begin(WireKind.Int2);
            Span<int> values = stackalloc int[2] { value.x, value.y };
            wire.Components(values);
            if (IsReading) { value = new Vector2Int(values[0], values[1]); }
        }
        internal void Value(ref Vector3Int value)
        { if (Storage.TryTransfer(this, ref value)) return;
            Begin(WireKind.Int3);
            Span<int> values = stackalloc int[3] { value.x, value.y, value.z };
            wire.Components(values);
            if (IsReading) { value = new Vector3Int(values[0], values[1], values[2]); }
        }
        internal void Value(ref Color32 value)
        { if (Storage.TryTransfer(this, ref value)) return;
            uint packed = (uint)(value.r | value.g << 8 | value.b << 16 | value.a << 24);
            Begin(WireKind.UInt32); wire.Scalar(ref packed);
            if (IsReading) value = new Color32((byte)packed, (byte)(packed >> 8), (byte)(packed >> 16), (byte)(packed >> 24));
        }
        internal void Value(ref Matrix4x4 value)
        { if (Storage.TryTransfer(this, ref value)) return;
            Begin(WireKind.Matrix4);
            // File order is row-major, independent of Unity's in-memory matrix layout.
            Span<float> values = stackalloc float[16]
            {
                value.m00, value.m01, value.m02, value.m03,
                value.m10, value.m11, value.m12, value.m13,
                value.m20, value.m21, value.m22, value.m23,
                value.m30, value.m31, value.m32, value.m33
            };
            wire.Components(values);
            if (IsReading)
            {
                value.m00 = values[0]; value.m01 = values[1]; value.m02 = values[2]; value.m03 = values[3];
                value.m10 = values[4]; value.m11 = values[5]; value.m12 = values[6]; value.m13 = values[7];
                value.m20 = values[8]; value.m21 = values[9]; value.m22 = values[10]; value.m23 = values[11];
                value.m30 = values[12]; value.m31 = values[13]; value.m32 = values[14]; value.m33 = values[15];
            }
        }
        internal void Value(ref decimal value)
        { if (Storage.TryTransfer(this, ref value)) return;
            Begin(WireKind.Decimal); wire.BeginComponents(4);
            // Decimal is uncommon in image data. Its bits API allocates; binary float/vector paths do not.
            int[] bits = IsReading ? new int[4] : decimal.GetBits(value);
            for (int i = 0; i < 4; i++) wire.Scalar(ref bits[i]);
            wire.EndComponents(); if (IsReading) value = new decimal(bits);
        }
        internal void Value(ref Guid value)
        { if (Storage.TryTransfer(this, ref value)) return;
            // Canonical byte order is Guid.ToByteArray, never a platform memory dump.
            byte[] bytes = IsReading ? null : value.ToByteArray(); Value(ref bytes);
            if (IsReading) { if (bytes == null || bytes.Length != 16) Throw.Storage("Invalid GUID."); value = new Guid(bytes); }
        }
        static readonly TransferItem<string> StringItem = (ReadWriter rw, ref string value) => rw.Value(ref value);
        internal void Value(ref float[] values)
        { if (Storage.TryTransfer(this, ref values)) return; if (Null(values == null)) { if (IsReading) values = null; return; } Begin(WireKind.Float32Array); wire.FloatValues(ref values); }
        internal void Value(ref int[] values)
        { if (Storage.TryTransfer(this, ref values)) return; if (Null(values == null)) { if (IsReading) values = null; return; } Begin(WireKind.Int32Array); wire.IntValues(ref values); }
        internal void Value(ref string[] values) => Items(ref values, StringItem);
    }
}
