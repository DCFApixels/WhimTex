using System;
using DCFApixels.WhimTex.Storage;
using UnityEngine;

namespace DCFApixels.WhimTex
{
    // Model contracts, deliberately outside the general-purpose streaming serializer.
    // Preserve each FieldID and wire kind; a changed interpretation needs a new layout.
    internal static class OwnerStorage
    {
        internal static void Field(ReadWriter rw, ref float value, string name = null)
        {
            if (name != null && rw.PrepareCustomField(name)) return;
            rw.Value(ref value); Finite(value);
        }
        internal static void Field(ReadWriter rw, ref double value, string name = null)
        {
            if (name != null && rw.PrepareCustomField(name)) return;
            rw.Value(ref value); if (double.IsNaN(value) || double.IsInfinity(value)) Invalid();
        }
        internal static void Field(ReadWriter rw, ref Vector2 value, string name = null)
        {
            if (name != null && rw.PrepareCustomField(name)) return;
            rw.Value(ref value); Finite(value.x); Finite(value.y); }
        internal static void Field(ReadWriter rw, ref Vector3 value, string name = null)
        {
            if (name != null && rw.PrepareCustomField(name)) return;
            rw.Value(ref value); Finite(value.x); Finite(value.y); Finite(value.z); }
        internal static void Field(ReadWriter rw, ref Vector4 value, string name = null)
        {
            if (name != null && rw.PrepareCustomField(name)) return;
            rw.Value(ref value); Finite(value.x); Finite(value.y); Finite(value.z); Finite(value.w); }
        internal static void Field(ReadWriter rw, ref Color value, string name = null)
        {
            if (name != null && rw.PrepareCustomField(name)) return;
            rw.Value(ref value); Finite(value.r); Finite(value.g); Finite(value.b); Finite(value.a); }
        internal static void Enum<T>(ReadWriter rw, ref T value, string name = null) where T : struct, Enum
        {
            if (name != null && rw.PrepareCustomField(name)) return;
            int number = Convert.ToInt32(value);
            rw.Value(ref number);
            if (!System.Enum.IsDefined(typeof(T), number))
                throw new WhimTexDocumentException("Unsupported stored " + typeof(T).Name + ": " + number);
            if (rw.IsReading) value = (T)System.Enum.ToObject(typeof(T), number);
        }
        internal static void Tangent(ReadWriter rw, ref float value, string name = null)
        {
            if (name != null && rw.PrepareCustomField(name)) return;
            rw.Value(ref value); if (float.IsNaN(value)) Invalid();
        }
        static void Finite(float value) { if (!float.IsFinite(value)) Invalid();
        }
        static void Invalid() => throw new WhimTexDocumentException("A stored numeric value must be finite (only curve tangents allow infinity).");
    }

    internal abstract class LayerBehaviourRecord : ITransferable, IStorageExtensible
    {
        public ExtensionData Extensions { get; set; }
        public abstract void Transfer(ReadWriter rw);
        internal abstract LayerBehaviour Value { get; }
    }
}
