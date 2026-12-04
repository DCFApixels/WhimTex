using System;
using System.IO;
using System.Reflection;
using System.Runtime.ExceptionServices;
using DCFApixels.WhimTex.Storage;

namespace WhimTex.Tests
{
    // Independent wire oracles and invalid-schema tests need internals, not a second public schema API.
    public static class StorageContractTestAccess
    {
        public static Type ContractType(string name) => typeof(ReadWriter).Assembly.GetType(typeof(ReadWriter).Namespace + "." + name, true);
        public static int ActiveStreams => (int)typeof(Storage).GetProperty("ActiveStreams", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
        static object Create(Type type, params object[] arguments)
        {
            try { return Activator.CreateInstance(type, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, arguments, null); }
            catch (TargetInvocationException error) { ExceptionDispatchInfo.Capture(error.InnerException).Throw(); throw; }
        }
        static Array Typed(string type, object[] values)
        {
            if (values == null) return null;
            var array = Array.CreateInstance(ContractType(type), values.Length);
            values.CopyTo(array, 0);
            return array;
        }
        public static object Key(int id, string name) => Create(ContractType("FieldKey"), id, name);
        public static object Layout(int version, params object[] fields) => Create(ContractType("RecordLayout"), version, Typed("FieldKey", fields));
        public static object Layout(int version, int minimum, params object[] fields) => Create(ContractType("RecordLayout"), version, minimum, Typed("FieldKey", fields));
        public static RecordSchema<T> Schema<T>(string typeId, RecordFactory<T> factory, object[] versions,
            CanWriteVersion<T> canWrite = null, CompleteRead<T> afterRead = null, string versionKey = "recordVersion")
        {
            var transfer = typeof(ITransferable).IsAssignableFrom(typeof(T))
                ? (TransferItem<T>)ContractType("TransferStorage").GetMethod("TransferValue", BindingFlags.Static | BindingFlags.NonPublic).MakeGenericMethod(typeof(T)).CreateDelegate(typeof(TransferItem<T>))
                : (TransferItem<T>)ContractType("AttributedStorage").GetMethod("Transfer", BindingFlags.Static | BindingFlags.NonPublic).MakeGenericMethod(typeof(T)).CreateDelegate(typeof(TransferItem<T>));
            return (RecordSchema<T>)Create(typeof(RecordSchema<T>),
                Create(ContractType("RecordSchema+Definition"), typeId, versionKey, Typed("RecordLayout", versions)), factory, canWrite, afterRead, transfer);
        }
        public static byte[] Binary<T>(StorageSerializer s, T value, RecordSchema<T> schema)
        { using var stream = new MemoryStream(); s.WriteBinary(stream, ref value, schema); return stream.ToArray(); }
        public static T Read<T>(StorageSerializer s, byte[] bytes, RecordSchema<T> schema)
        { using var stream = new MemoryStream(bytes); return s.ReadBinary(stream, schema); }
        public static string Json<T>(StorageSerializer s, T value, RecordSchema<T> schema, bool indent = false)
        { using var writer = new StringWriter(System.Globalization.CultureInfo.InvariantCulture); s.WriteJson(writer, ref value, schema, indent); return writer.ToString(); }
        public static T ReadJson<T>(StorageSerializer s, string text, RecordSchema<T> schema)
        { using var reader = new StringReader(text); return s.ReadJson(reader, schema); }
    }
}
