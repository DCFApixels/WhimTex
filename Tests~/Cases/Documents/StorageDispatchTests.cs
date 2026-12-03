using System;
using System.Collections.Generic;
using System.IO;
using DCFApixels.WhimTex.Storage;
using Registration = DCFApixels.WhimTex.Storage.Storage;
using UnityEngine;
using WhimTex.Tests;

public static class StorageDispatchTests
{
    public struct Box<T> : ITransferable
    {
        public T Value;
        public TransferItem<T> Direct;
        public ExtensionData Storage { get; set; }
        public void Transfer(ReadWriter rw)
        {
            while (rw.Next()) switch (rw.FieldID)
            {
                case 0: if (Direct == null) rw.Field(ref Value, "value"); else Direct(rw, ref Value); break;
                default: rw.EndWrite(); break;
            }
        }
    }
    [StorageRecord("test.dispatch.cached")]
    public struct Cached : ITransferable
    {
        [StorageField(0, "value")] public float Value;
        [StorageField(1, "items")] public List<float> Items;
        public ExtensionData Storage { get; set; }
        public void Transfer(ReadWriter rw) => AttributedStorage.Transfer(rw, ref this);
    }
    public static string Run() => TestContext.Run("Cached dispatch keeps wire bytes and replaceable handlers", t =>
    {
        Check(t, true, (ReadWriter rw, ref bool v) => rw.Field(ref v, "value"));
        Check(t, int.MinValue, (ReadWriter rw, ref int v) => rw.Field(ref v, "value"));
        Check(t, uint.MaxValue, (ReadWriter rw, ref uint v) => rw.Field(ref v, "value"));
        Check(t, long.MinValue, (ReadWriter rw, ref long v) => rw.Field(ref v, "value"));
        Check(t, ulong.MaxValue, (ReadWriter rw, ref ulong v) => rw.Field(ref v, "value"));
        Check(t, -17.25f, (ReadWriter rw, ref float v) => rw.Field(ref v, "value"));
        Check(t, -.125, (ReadWriter rw, ref double v) => rw.Field(ref v, "value"));
        Check(t, byte.MaxValue, (ReadWriter rw, ref byte v) => rw.Field(ref v, "value"));
        Check(t, sbyte.MinValue, (ReadWriter rw, ref sbyte v) => rw.Field(ref v, "value"));
        Check(t, short.MinValue, (ReadWriter rw, ref short v) => rw.Field(ref v, "value"));
        Check(t, ushort.MaxValue, (ReadWriter rw, ref ushort v) => rw.Field(ref v, "value"));
        Check(t, '\u4e2d', (ReadWriter rw, ref char v) => rw.Field(ref v, "value"));
        Check(t, "тест / test", (ReadWriter rw, ref string v) => rw.Field(ref v, "value"));
        Check(t, new byte[] { 0, 255, 16 }, (ReadWriter rw, ref byte[] v) => rw.Field(ref v, "value"));
        Check(t, new float[] { -1, 2, .125f }, (ReadWriter rw, ref float[] v) => rw.Field(ref v, "value"));
        Check(t, new int[] { int.MinValue, 2 }, (ReadWriter rw, ref int[] v) => rw.Field(ref v, "value"));
        Check(t, new string[] { null, "", "текст" }, (ReadWriter rw, ref string[] v) => rw.Field(ref v, "value"));
        Check(t, new Vector2(1, -2), (ReadWriter rw, ref Vector2 v) => rw.Field(ref v, "value"));
        Check(t, new Vector3(1, -2, .125f), (ReadWriter rw, ref Vector3 v) => rw.Field(ref v, "value"));
        Check(t, new Vector4(1, -2, .125f, 4), (ReadWriter rw, ref Vector4 v) => rw.Field(ref v, "value"));
        Check(t, new Color(1, -2, .125f, 4), (ReadWriter rw, ref Color v) => rw.Field(ref v, "value"));
        Check(t, new Quaternion(1, -2, .125f, 4), (ReadWriter rw, ref Quaternion v) => rw.Field(ref v, "value"));
        Check(t, new Color32(1, 2, 3, 255), (ReadWriter rw, ref Color32 v) => rw.Field(ref v, "value"));
        Check(t, new Vector2Int(1, -2), (ReadWriter rw, ref Vector2Int v) => rw.Field(ref v, "value"));
        Check(t, new Vector3Int(1, -2, 3), (ReadWriter rw, ref Vector3Int v) => rw.Field(ref v, "value"));
        Check(t, new System.Numerics.Vector2(1, -2), (ReadWriter rw, ref System.Numerics.Vector2 v) => rw.Field(ref v, "value"));
        Check(t, new System.Numerics.Vector3(1, -2, 3), (ReadWriter rw, ref System.Numerics.Vector3 v) => rw.Field(ref v, "value"));
        Check(t, new System.Numerics.Vector4(1, -2, 3, 4), (ReadWriter rw, ref System.Numerics.Vector4 v) => rw.Field(ref v, "value"));
        Check(t, new System.Numerics.Quaternion(1, -2, 3, 4), (ReadWriter rw, ref System.Numerics.Quaternion v) => rw.Field(ref v, "value"));
        Check(t, Matrix4x4.Scale(new Vector3(1, 2, 3)), (ReadWriter rw, ref Matrix4x4 v) => rw.Field(ref v, "value"));
        Check(t, -123.456m, (ReadWriter rw, ref decimal v) => rw.Field(ref v, "value"));
        Check(t, new Guid("11223344-5566-7788-99aa-bbccddeeff00"), (ReadWriter rw, ref Guid v) => rw.Field(ref v, "value"));
        Check<string>(t, null, (ReadWriter rw, ref string v) => rw.Field(ref v, "value"));
        Check<byte[]>(t, null, (ReadWriter rw, ref byte[] v) => rw.Field(ref v, "value"));
        Check<List<float>>(t, new List<float> { 1, 2 }, (ReadWriter rw, ref List<float> v) => rw.Items(ref v));
        Overrides(t);
    });
    static byte[] Binary<T>(StorageSerializer s, T value, RecordSchema<T> schema) where T : ITransferable
    { using var stream = new MemoryStream(); s.WriteBinary(stream, ref value, schema); return stream.ToArray(); }
    static string Json<T>(StorageSerializer s, T value, RecordSchema<T> schema) where T : ITransferable
    { using var text = new StringWriter(); s.WriteJson(text, ref value, schema); return text.ToString(); }
    static void Same(TestContext t, byte[] a, byte[] b, string label)
        => t.Equal(Convert.ToBase64String(a), Convert.ToBase64String(b), label);
    static void Check<T>(TestContext t, T value, TransferItem<T> direct)
    {
        var schema = new RecordSchema<Box<T>>("test.dispatch.value", _ => default,
            new[] { new RecordLayout(1, 1, new FieldKey(0, "value")) });
        var s = new StorageSerializer(new StorageRegistry().Seal());
        var generic = new Box<T> { Value = value }; var explicitValue = new Box<T> { Value = value, Direct = direct };
        var bytes = Binary(s, explicitValue, schema);
        Same(t, bytes, Binary(s, generic, schema), typeof(T) + " binary generic/direct");
        var json = Json(s, generic, schema);
        t.Equal(Json(s, explicitValue, schema), json, typeof(T) + " JSON generic/direct");
        using var input = new MemoryStream(bytes, false); var restored = s.ReadBinary(input, schema);
        Same(t, bytes, Binary(s, restored, schema), typeof(T) + " binary roundtrip");
        using var text = new StringReader(json); restored = s.ReadJson(text, schema);
        Same(t, bytes, Binary(s, restored, schema), typeof(T) + " JSON roundtrip");
    }
    static void Float(ReadWriter rw, ref float value)
    { Span<float> data = stackalloc float[1] { value }; rw.Components(data); if (rw.IsReading) value = data[0]; }
    static void Overrides(TestContext t)
    {
        var schema = AttributedStorage.Schema<Cached>(); var s = new StorageSerializer(new StorageRegistry().Register(schema).Seal());
        var value = new Cached { Value = -3, Items = new List<float> { 1, 2 } };
        var before = Binary(s, value, schema); var json = Json(s, value, schema);
        int first = 0, second = 0;
        try
        {
            Registration.RegisterValueAdapter<float>(StorageLayouts.Float32, (ReadWriter rw, ref float v) => { first++; Float(rw, ref v); }, true);
            first = 0; Same(t, before, Binary(s, value, schema), "warm override wire");
            Check(t, 4f, (ReadWriter rw, ref float v) => rw.Field(ref v, "value"));
            Check(t, new List<float> { 1, 2 }, (ReadWriter rw, ref List<float> v) => rw.Items(ref v));
            t.True(first > 0, "warm generic, Items and attribute paths see registration");
            Registration.RegisterValueAdapter<float>(StorageLayouts.Float32, (ReadWriter rw, ref float v) => { second++; Float(rw, ref v); }, true);
            first = second = 0;
            t.Equal(json, Json(s, value, schema), "replacement JSON");
            using var input = new MemoryStream(before, false); s.ReadBinary(input, schema);
            t.Equal(0, first, "former cached handler not called"); t.True(second > 0, "replacement used");
        }
        finally { Registration.UnregisterValueAdapter<float>(); }
        first = second = 0; Same(t, before, Binary(s, value, schema), "unregister resumes built-in");
        t.Equal(0, first + second, "no stale handler after unregister");
    }
}
