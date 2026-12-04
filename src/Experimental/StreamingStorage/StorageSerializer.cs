using System;
using System.IO;
using System.Threading;

namespace DCFApixels.WhimTex.Storage
{
    /// <summary>Reusable buffers; one operation at a time per instance. Caller owns streams and file transactions.</summary>
    public sealed class StorageSerializer
    {
        readonly BinaryStorageWire binary;
        readonly ReadWriter rw;
        readonly StorageLimits limits;
        readonly StorageRegistry registry;
        readonly bool registrationProbe;
        int busy;
        internal Action<StorageRecordVisit, bool> Observer { get => rw.Observer; set => rw.Observer = value; }
        internal byte[] KnownBytes(object value, RecordSchema schema)
        {
            using var output = new MemoryStream();
            Enter(schema);
            try
            {
                rw.SuppressExtensions = true;
                binary.Attach(output, RWStage.Write); rw.Attach(binary, schema); binary.BeginFile();
                schema.WriteObject(rw, value); binary.EndFile(); return output.ToArray();
            }
            catch (Exception error) when (rw.CaptureError(error, schema)) { throw; }
            finally { rw.SuppressExtensions = false; Exit(); }
        }
        /// <summary>Only set by a successful read; includes unknown data at every nesting level.</summary>
        public StorageReadReport? LastReadReport { get; private set; }
        public StorageSerializer(StorageRegistry registry, StorageLimits limits = null, UnknownDataHandling unknownData = UnknownDataHandling.Error, UnregisteredTypeHandling unregisteredTypes = UnregisteredTypeHandling.Error)
            : this(registry, limits, false, unknownData, unregisteredTypes) { }
        internal StorageSerializer(StorageRegistry registry, StorageLimits limits, bool registrationProbe, UnknownDataHandling unknownData = UnknownDataHandling.Error, UnregisteredTypeHandling unregisteredTypes = UnregisteredTypeHandling.Error)
        {
            if (registry == null) Throw.ArgumentNull(nameof(registry));
            if (unknownData != UnknownDataHandling.Error && unknownData != UnknownDataHandling.Ignore) Throw.ArgumentOutOfRange(nameof(unknownData));
            if (unregisteredTypes != UnregisteredTypeHandling.Error && unregisteredTypes != UnregisteredTypeHandling.AssemblyQualifiedName) Throw.ArgumentOutOfRange(nameof(unregisteredTypes));
            this.registry = registry.Seal(); this.limits = limits ?? new StorageLimits();
            this.registrationProbe = registrationProbe;
            binary = new BinaryStorageWire(this.limits); rw = new ReadWriter(registry, ignoreUnknownData: unknownData == UnknownDataHandling.Ignore, allowUnregisteredTypes: unregisteredTypes == UnregisteredTypeHandling.AssemblyQualifiedName);
        }
        void Enter(RecordSchema schema)
        {
            if (schema == null) Throw.ArgumentNull(nameof(schema));
            if (Interlocked.Exchange(ref busy, 1) != 0) Throw.InvalidOperation("Serializer is already in use.");
            try { if (registrationProbe) Storage.RequireRegistrationProbe(); else Storage.Enter(registry); }
            catch { Volatile.Write(ref busy, 0); throw; }
        }
        void Exit() { try { rw.Reset(); binary.Detach(); } finally { if (!registrationProbe) Storage.Exit(); Volatile.Write(ref busy, 0); } }
        public T ReadBinary<T>(Stream input) => ReadBinary(input, rw.RootSchema<T>(out _));
        public void WriteBinary<T>(Stream output, ref T value)
        { var schema = rw.RootSchema<T>(out bool runtimeType); WriteBinary(output, ref value, schema, runtimeType); }
        public T ReadJson<T>(TextReader input) => ReadJson(input, rw.RootSchema<T>(out _));
        public void WriteJson<T>(TextWriter output, ref T value, bool indent = false)
        { var schema = rw.RootSchema<T>(out bool runtimeType); WriteJson(output, ref value, schema, indent, runtimeType); }
        public T ReadBinary<T>(Stream input, RecordSchema<T> schema)
        {
            Enter(schema);
            try
            {
                LastReadReport = null;
                binary.Attach(input, RWStage.Read); rw.Attach(binary, schema); binary.BeginFile();
                var header = binary.ReadHeader(schema); RequireRootType(header);
                var value = rw.ReadRecord(schema, header); binary.EndFile(); rw.CompleteNativeReads(); LastReadReport = rw.Report; return value;
            }
            catch (Exception error) when (rw.CaptureError(error, schema)) { throw; }
            finally { Exit(); }
        }
        public void WriteBinary<T>(Stream output, ref T value, RecordSchema<T> schema) => WriteBinary(output, ref value, schema, false);
        void WriteBinary<T>(Stream output, ref T value, RecordSchema<T> schema, bool runtimeType)
        {
            Enter(schema);
            try
            {
                binary.Attach(output, RWStage.Write); rw.Attach(binary, schema); binary.BeginFile();
                rw.WriteRecord(ref value, schema, true, runtimeType ? rw.ClrName(schema) : null); binary.EndFile();
            }
            catch (Exception error) when (rw.CaptureError(error, schema)) { throw; }
            finally { Exit(); }
        }
        public T ReadJson<T>(TextReader input, RecordSchema<T> schema)
        {
            Enter(schema);
            try
            {
                LastReadReport = null;
                T value;
                using (var json = new JsonStorageWire(input, limits))
                {
                    rw.Attach(json, schema); json.BeginFile(); var header = json.ReadHeader(); RequireRootType(header);
                    value = rw.ReadRecord(schema, header);
                    json.EndFile();
                }
                rw.CompleteNativeReads(); LastReadReport = rw.Report; return value;
            }
            catch (Exception error) when (rw.CaptureError(error, schema)) { throw; }
            finally { Exit(); }
        }
        public void WriteJson<T>(TextWriter output, ref T value, RecordSchema<T> schema, bool indent = false) => WriteJson(output, ref value, schema, indent, false);
        void WriteJson<T>(TextWriter output, ref T value, RecordSchema<T> schema, bool indent, bool runtimeType)
        {
            Enter(schema);
            try
            {
                using (var json = new JsonStorageWire(output, limits, indent))
                { rw.Attach(json, schema); json.BeginFile(); rw.WriteRecord(ref value, schema, true, runtimeType ? rw.ClrName(schema) : null); json.EndFile(); }
            }
            catch (Exception error) when (rw.CaptureError(error, schema)) { throw; }
            finally { Exit(); }
        }
        static void RequireRootType(RecordHeader header)
        { if (string.IsNullOrEmpty(header.TypeId)) Throw.Storage("Root record requires a stable type ID."); }
    }
}
