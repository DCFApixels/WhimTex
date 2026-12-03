using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using DCFApixels.WhimTex.Storage;
using UnityEngine;
using WhimTex.Tests;

public static class StorageCollectionFastPathTests
{
    public struct Items<T> : ITransferable
    {
        public T[] Values;
        public TransferItem<T> Explicit;
        public ExtensionData Storage { get; set; }
        public void Transfer(ReadWriter rw)
        {
            while (rw.Next()) switch (rw.FieldID)
            {
                case 0: if (Explicit == null) rw.Items(ref Values); else rw.Items(ref Values, Explicit); break;
                default: rw.EndWrite(); break;
            }
        }
    }
    public struct Blocks : ITransferable
    {
        public byte[] Padding;
        public Vector4 Vector;
        public Vector3Int Integer;
        public Matrix4x4 Matrix;
        public long Signed;
        public double Double;
        public ExtensionData Storage { get; set; }
        public void Transfer(ReadWriter rw)
        {
            while (rw.Next()) switch (rw.FieldID)
            {
                case 0: rw.Field(ref Padding, "f0"); break;
                case 1: rw.Field(ref Vector, "f1"); break;
                case 2: rw.Field(ref Integer, "f2"); break;
                case 3: rw.Field(ref Matrix, "f3"); break;
                case 4: rw.Field(ref Signed, "f4"); break;
                case 5: rw.Field(ref Double, "f5"); break;
                default: rw.EndWrite(); break;
            }
        }
    }
    [StructLayout(LayoutKind.Explicit)] struct Bits
    { [FieldOffset(0)] public uint U; [FieldOffset(0)] public float F; }
    static RecordSchema<T> Schema<T>(int fields = 1) where T : ITransferable
    {
        var keys = new FieldKey[fields]; for (int i = 0; i < fields; i++) keys[i] = new FieldKey(i, "f" + i);
        return new RecordSchema<T>("test.fast", _ => default, new[] { new RecordLayout(1, 1, keys) });
    }
    static byte[] Write<T>(StorageSerializer s, T value, RecordSchema<T> schema) where T : ITransferable
    { using var output = new MemoryStream(); s.WriteBinary(output, ref value, schema); return output.ToArray(); }
    static T Read<T>(StorageSerializer s, byte[] bytes, RecordSchema<T> schema) where T : ITransferable
    { using var input = new MemoryStream(bytes); return s.ReadBinary(input, schema); }
    static void Same(TestContext t, byte[] expected, byte[] actual, string label) =>
        t.Equal(Convert.ToBase64String(expected), Convert.ToBase64String(actual), label);
    public static string Run() => TestContext.Run("Numeric sequences and contiguous component blocks keep validation and wire bytes", t =>
    {
        Numeric(t, new[] { true, false }, (ReadWriter rw, ref bool v) => rw.Item(ref v));
        Numeric(t, new[] { int.MinValue, 0, int.MaxValue }, (ReadWriter rw, ref int v) => rw.Item(ref v));
        Numeric(t, new[] { 0u, uint.MaxValue }, (ReadWriter rw, ref uint v) => rw.Item(ref v));
        Numeric(t, new[] { long.MinValue, long.MaxValue }, (ReadWriter rw, ref long v) => rw.Item(ref v));
        Numeric(t, new[] { 0ul, ulong.MaxValue }, (ReadWriter rw, ref ulong v) => rw.Item(ref v));
        Numeric(t, new[] { new Bits { U = 0x7fc12345 }.F, new Bits { U = 0x80000000 }.F, float.PositiveInfinity }, (ReadWriter rw, ref float v) => rw.Item(ref v));
        Numeric(t, new[] { double.NegativeInfinity, -0.0, double.Epsilon }, (ReadWriter rw, ref double v) => rw.Item(ref v));
        InvalidItems(t);
        OverrideItems(t);
        ComponentBlocks(t);
    });
    static void Numeric<T>(TestContext t, T[] values, TransferItem<T> explicitTransfer)
    {
        var schema = Schema<Items<T>>(); var s = new StorageSerializer(new StorageRegistry().Seal());
        var automatic = new Items<T> { Values = values };
        var explicitValue = new Items<T> { Values = values, Explicit = explicitTransfer };
        var expected = Write(s, explicitValue, schema);
        Same(t, expected, Write(s, automatic, schema), typeof(T) + " default/custom wire equality");
        Same(t, expected, Write(s, Read(s, expected, schema), schema), typeof(T) + " exact bits roundtrip");
        using var json = new StringWriter(); s.WriteJson(json, ref automatic, schema);
        using var other = new StringWriter(); s.WriteJson(other, ref explicitValue, schema);
        t.Equal(other.ToString(), json.ToString(), typeof(T) + " JSON unchanged");
        foreach (int count in new[] { 0, 1, 65537 })
        {
            automatic.Values = new T[count];
            t.Equal(count, Read(s, Write(s, automatic, schema), schema).Values.Length, typeof(T) + " count");
        }
        automatic.Values = null;
        t.True(Read(s, Write(s, automatic, schema), schema).Values == null, typeof(T) + " null");
    }
    static Exception Reject(TestContext t, Action operation, string label)
    {
        Exception found = null;
        try { operation(); } catch (Exception e) { found = e; }
        t.True(found != null, label + " rejected"); return found;
    }
    static void InvalidItems(TestContext t)
    {
        var schema = Schema<Items<bool>>(); var registry = new StorageRegistry().Seal(); var s = new StorageSerializer(registry);
        var value = new Items<bool> { Values = new[] { true, false } }; var good = Write(s, value, schema);
        // Last three bytes are the second Bool tag, its payload and the record terminator.
        var malformed = (byte[])good.Clone(); malformed[malformed.Length - 2] = 2;
        var error = Reject(t, () => Read(s, malformed, schema), "invalid boolean");
        t.True(error.Message.Contains("Invalid Boolean") && error.Message.Contains("[1]"), "scalar diagnostic includes element index");
        malformed = (byte[])good.Clone(); malformed[malformed.Length - 3] = 3; // Int32, not Bool
        error = Reject(t, () => Read(s, malformed, schema), "wrong item kind");
        t.True(error.Message.Contains("Wrong wire type") && error.Message.Contains("[1]"), "wrong-kind diagnostic includes index");
        for (int n = 1; n <= 4; n++)
        { var truncated = new byte[good.Length - n]; Array.Copy(good, truncated, truncated.Length); Reject(t, () => Read(s, truncated, schema), "truncated item"); }
        Reject(t, () => Write(new StorageSerializer(registry, new StorageLimits(maxDepth: 1)), value, schema), "numeric item depth");
        Reject(t, () => Write(new StorageSerializer(registry, new StorageLimits(maxBytes: good.Length - 1)), value, schema), "numeric byte budget");
        value.Explicit = (ReadWriter rw, ref bool v) => { };
        Reject(t, () => Write(s, value, schema), "empty custom delegate");
        value.Explicit = (ReadWriter rw, ref bool v) => { rw.Item(ref v); rw.Item(ref v); };
        Reject(t, () => Write(s, value, schema), "double custom delegate");
        value.Explicit = null;
        Same(t, good, Write(s, Read(s, good, schema), schema), "reuse after errors");
    }
    static void ComponentBlocks(TestContext t)
    {
        var schema = Schema<Blocks>(6); var registry = new StorageRegistry().Seal(); var s = new StorageSerializer(registry);
        var value = new Blocks { Vector = new Vector4(new Bits { U = 0x7fc12345 }.F, new Bits { U = 0x80000000 }.F, -17.25f, float.PositiveInfinity),
            Integer = new Vector3Int(int.MinValue, -1, int.MaxValue), Signed = long.MinValue, Double = double.Epsilon };
        for (int i = 0; i < 16; i++) value.Matrix[i / 4, i % 4] = i * .125f - 1;
        // Slide every block across the 16KiB buffer edge, then force fragmented input reads.
        for (int padding = 16200; padding <= 16400; padding++)
        {
            value.Padding = new byte[padding]; var expected = Oracle(value);
            Same(t, expected, Write(s, value, schema), "explicit little-endian oracle " + padding);
            Same(t, expected, Write(s, Read(s, expected, schema), schema), "contiguous roundtrip " + padding);
        }
        value.Padding = new byte[19]; var bytes = Oracle(value);
        foreach (int chunk in new[] { 1, 2, 3, 7, 16, 63 })
        { using var input = new Chunks(bytes, chunk); Same(t, bytes, Write(s, s.ReadBinary(input, schema), schema), "fragmented read " + chunk); }
        for (int cut = 1; cut < 112; cut++)
        { var input = new byte[bytes.Length - cut]; Array.Copy(bytes, input, input.Length); Reject(t, () => Read(s, input, schema), "truncated block"); }
        Reject(t, () => Read(new StorageSerializer(registry, new StorageLimits(maxBytes: bytes.Length - 1)), bytes, schema), "component byte budget");
    }
    static void OverrideItems(TestContext t)
    {
        var schema = Schema<Items<float>>(); var s = new StorageSerializer(new StorageRegistry().Seal());
        var value = new Items<float> { Values = new[] { 1f, -2f, 3f } }; var original = Write(s, value, schema);
        int calls = 0;
        try
        {
            DCFApixels.WhimTex.Storage.Storage.RegisterValueAdapter<float>(StorageLayouts.Float32, (ReadWriter rw, ref float v) =>
            { calls++; Span<float> data = stackalloc float[1] { v }; rw.Components(data); if (rw.IsReading) v = data[0]; }, true);
            calls = 0; Same(t, original, Write(s, value, schema), "override preserves sequence bytes");
            t.Equal(3, calls, "cached numeric write calls override for every element");
            calls = 0; Read(s, original, schema);
            t.Equal(3, calls, "cached numeric read calls override for every element");
        }
        finally { DCFApixels.WhimTex.Storage.Storage.UnregisterValueAdapter<float>(); }
        calls = 0; Same(t, original, Write(s, value, schema), "unregister restores numeric path");
        t.Equal(0, calls, "unregistered handler is not retained");
    }
    static byte[] Oracle(Blocks v)
    {
        using var stream = new MemoryStream(); using var w = new BinaryWriter(stream);
        w.Write(new byte[] { 87, 84, 82, 87, 2 }); w.Write("test.fast"); w.Write((byte)1); w.Write((byte)1);
        Var(w, 32 | 10); Var(w, (uint)v.Padding.Length); w.Write(v.Padding);
        Var(w, 64 | 13); w.Write(v.Vector.x); w.Write(v.Vector.y); w.Write(v.Vector.z); w.Write(v.Vector.w);
        Var(w, 96 | 15); w.Write(v.Integer.x); w.Write(v.Integer.y); w.Write(v.Integer.z);
        Var(w, 128 | 16); for (int i = 0; i < 16; i++) w.Write(v.Matrix[i / 4, i % 4]);
        Var(w, 160 | 5); w.Write(v.Signed); Var(w, 192 | 8); w.Write(v.Double); w.Write((byte)0); return stream.ToArray();
    }
    static void Var(BinaryWriter w, uint value)
    { while (value >= 128) { w.Write((byte)(value | 128)); value >>= 7; } w.Write((byte)value); }
    sealed class Chunks : MemoryStream
    {
        readonly int chunk;
        internal Chunks(byte[] data, int chunk) : base(data, false) { this.chunk = chunk; }
        public override int Read(byte[] buffer, int offset, int count) => base.Read(buffer, offset, Math.Min(count, chunk));
    }
}
