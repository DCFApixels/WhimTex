using System;

namespace DCFApixels.WhimTex.Storage
{
    /// <summary>Immutable value representation. IDs are persistent, not registration-order indices.</summary>
    public sealed class StorageLayout
    {
        public uint Id { get; }
        public int ComponentCount { get; }
        public int ByteCount { get; }
        internal WireKind Kind => Id < 32 ? (WireKind)Id : WireKind.Extended;
        internal readonly WireKind Representation, Component;

        internal StorageLayout(uint id, WireKind representation, WireKind component, int count, int bytes)
        { Id = id; Representation = representation; Component = component; ComponentCount = count; ByteCount = bytes; }

        /// <summary>Give a fixed-size representation an application-owned persistent ID (32 or greater).</summary>
        public StorageLayout(uint id, StorageLayout representation)
        {
            if (representation == null) Throw.ArgumentNull(nameof(representation));
            if (id < 32 || representation.ByteCount < 0) Throw.Argument("Custom layouts require an ID >= 32 and a fixed-size representation.");
            Id = id; Representation = representation.Representation; Component = representation.Component;
            ComponentCount = representation.ComponentCount; ByteCount = representation.ByteCount;
        }
        public static StorageLayout Float32Components(uint id, int count) => Components(id, WireKind.Float32, count);
        public static StorageLayout Int32Components(uint id, int count) => Components(id, WireKind.Int32, count);
        static StorageLayout Components(uint id, WireKind component, int count)
        {
            if (id < 32) Throw.ArgumentOutOfRange(nameof(id));
            if (count < 1 || count > 1000000) Throw.ArgumentOutOfRange(nameof(count));
            return new StorageLayout(id, WireKind.Sequence, component, count, checked(count * 4));
        }
        public static StorageLayout Raw(uint id, int byteCount)
        {
            if (id < 32) Throw.ArgumentOutOfRange(nameof(id));
            if (byteCount < 0 || byteCount > 1000000) Throw.ArgumentOutOfRange(nameof(byteCount));
            return new StorageLayout(id, WireKind.Bytes, WireKind.Bytes, byteCount, byteCount);
        }
        internal bool SameDescription(StorageLayout other) => other != null && Id == other.Id &&
            Representation == other.Representation && Component == other.Component &&
            ComponentCount == other.ComponentCount && ByteCount == other.ByteCount;
    }

    public static class StorageLayouts
    {
        public static readonly StorageLayout Bool = Scalar(WireKind.Bool, 1);
        public static readonly StorageLayout Int32 = Scalar(WireKind.Int32, 4);
        public static readonly StorageLayout UInt32 = Scalar(WireKind.UInt32, 4);
        public static readonly StorageLayout Int64 = Scalar(WireKind.Int64, 8);
        public static readonly StorageLayout UInt64 = Scalar(WireKind.UInt64, 8);
        public static readonly StorageLayout Float32 = Scalar(WireKind.Float32, 4);
        public static readonly StorageLayout Float64 = Scalar(WireKind.Float64, 8);
        public static readonly StorageLayout String = Scalar(WireKind.String, -1);
        public static readonly StorageLayout Bytes = Scalar(WireKind.Bytes, -1);
        public static readonly StorageLayout Float2 = Vector(WireKind.Float2, WireKind.Float32, 2);
        public static readonly StorageLayout Float3 = Vector(WireKind.Float3, WireKind.Float32, 3);
        public static readonly StorageLayout Float4 = Vector(WireKind.Float4, WireKind.Float32, 4);
        public static readonly StorageLayout Int2 = Vector(WireKind.Int2, WireKind.Int32, 2);
        public static readonly StorageLayout Int3 = Vector(WireKind.Int3, WireKind.Int32, 3);
        public static readonly StorageLayout Matrix4 = Vector(WireKind.Matrix4, WireKind.Float32, 16);
        public static readonly StorageLayout Decimal = Vector(WireKind.Decimal, WireKind.Int32, 4);
        static StorageLayout Scalar(WireKind kind, int bytes) => new StorageLayout((uint)kind, kind, kind, 1, bytes);
        static StorageLayout Vector(WireKind kind, WireKind component, int count) => new StorageLayout((uint)kind, kind, component, count, count * 4);
        internal static StorageLayout BuiltIn(uint id)
        {
            switch ((WireKind)id)
            {
                case WireKind.Bool: return Bool;
                case WireKind.Int32: return Int32; case WireKind.UInt32: return UInt32;
                case WireKind.Int64: return Int64; case WireKind.UInt64: return UInt64;
                case WireKind.Float32: return Float32; case WireKind.Float64: return Float64;
                case WireKind.String: return String; case WireKind.Bytes: return Bytes;
                case WireKind.Float2: return Float2; case WireKind.Float3: return Float3; case WireKind.Float4: return Float4;
                case WireKind.Int2: return Int2; case WireKind.Int3: return Int3;
                case WireKind.Matrix4: return Matrix4; case WireKind.Decimal: return Decimal;
                default: return null;
            }
        }
    }
}
