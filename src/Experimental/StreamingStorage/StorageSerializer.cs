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
        int busy;
        /// <summary>Only set by a successful read; includes unknown data at every nesting level.</summary>
        public StorageReadReport? LastReadReport { get; private set; }
        public StorageSerializer(StorageRegistry registry, StorageLimits limits = null)
        {
            if (registry == null) Throw.ArgumentNull(nameof(registry));
            registry.RequireSealed(); this.limits = limits ?? new StorageLimits();
            binary = new BinaryStorageWire(this.limits); rw = new ReadWriter(registry);
        }
        void Enter(RecordSchema schema)
        {
            if (schema == null) Throw.ArgumentNull(nameof(schema));
            if (Interlocked.Exchange(ref busy, 1) != 0) Throw.InvalidOperation("Serializer is already in use.");
        }
        void Exit() { rw.Reset(); binary.Detach(); Volatile.Write(ref busy, 0); }
        public T ReadBinary<T>(Stream input, RecordSchema<T> schema) where T : ITransferable
        {
            Enter(schema);
            try
            {
                LastReadReport = null;
                binary.Attach(input, RWStage.Read); rw.Attach(binary); binary.BeginFile();
                var header = binary.ReadHeader(schema); RequireRootType(header);
                var value = rw.ReadRecord(schema, header); binary.EndFile(); LastReadReport = rw.Report; return value;
            }
            finally { Exit(); }
        }
        public void WriteBinary<T>(Stream output, ref T value, RecordSchema<T> schema) where T : ITransferable
        {
            Enter(schema);
            try
            {
                binary.Attach(output, RWStage.Write); rw.Attach(binary); binary.BeginFile();
                rw.WriteRecord(ref value, schema, true); binary.EndFile();
            }
            finally { Exit(); }
        }
        public T ReadJson<T>(TextReader input, RecordSchema<T> schema) where T : ITransferable
        {
            Enter(schema);
            try
            {
                LastReadReport = null;
                using (var json = new JsonStorageWire(input, limits))
                {
                    rw.Attach(json); json.BeginFile(); var header = json.ReadHeader(); RequireRootType(header);
                    var value = rw.ReadRecord(schema, header);
                    json.EndFile(); LastReadReport = rw.Report; return value;
                }
            }
            finally { Exit(); }
        }
        public void WriteJson<T>(TextWriter output, ref T value, RecordSchema<T> schema, bool indent = false) where T : ITransferable
        {
            Enter(schema);
            try
            {
                using (var json = new JsonStorageWire(output, limits, indent))
                { rw.Attach(json); json.BeginFile(); rw.WriteRecord(ref value, schema, true); json.EndFile(); }
            }
            finally { Exit(); }
        }
        static void RequireRootType(RecordHeader header)
        { if (string.IsNullOrEmpty(header.TypeId)) Throw.Storage("Root record requires a stable type ID."); }
    }
}
