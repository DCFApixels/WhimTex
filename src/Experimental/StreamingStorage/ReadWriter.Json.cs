using System;
using System.Globalization;
using System.IO;

namespace DCFApixels.WhimTex.Storage
{
    public sealed partial class ReadWriter
    {
        /// <summary>Transfers a record as a JSON document inside a String field in either outer encoding.</summary>
        internal void JsonField<T>(ref T value, bool indent = false)
        {
            var handler = ValueCache<T>.Handler;
            if (handler != null) { AdaptedField(ref value, handler.JsonAdapter, true, indent); return; }
            ResolveValue<T>().Field(this, ref value, true, indent);
        }

        /// <summary>
        /// Explicit JSON storage for this field; does not change ordinary Field encoding.
        /// Uses the same registry, record scopes, migrations and aggregate unknown-data limits.
        /// </summary>
        public void JsonField<T>(ref T value, string name, RecordSchema<T> schema, bool indent = false)
        {
            if (schema == null) Throw.ArgumentNull(nameof(schema));
            if (PrepareNamed<T>(name, StorageFieldEncoding.Json, explicitHandler: true))
            { if (schema.Dependencies != null) preparation.Dependencies.AddRange(schema.Dependencies); return; }
            JsonField(ref value, schema, indent);
        }
        internal void JsonField<T>(ref T value, RecordSchema<T> schema, bool indent = false)
        {
            if (schema == null) Throw.ArgumentNull(nameof(schema));
            if (IsReading && typeof(T).IsValueType && Current.Kind == WireKind.Null)
                Throw.Storage("Null cannot initialize a value record.");
            if (Null(!typeof(T).IsValueType && value is null)) { if (IsReading) value = default; return; }
            Begin(WireKind.String);
            var limits = wire.Limits;
            // Bound temporary JSON construction as well as its final UTF-8 field size.
            var jsonLimits = new StorageLimits(limits.MaxDepth, limits.MaxFields, limits.MaxItems,
                limits.MaxBlobBytes, limits.MaxStringBytes, Math.Min(limits.MaxBytes, limits.MaxStringBytes), limits.MaxUnknownBytes);
            if (IsReading)
            {
                string text = null; wire.Text(ref text);
                using var input = new StringReader(text);
                using var json = new JsonStorageWire(input, jsonLimits);
                TransferJson(ref value, schema, json);
            }
            else
            {
                using var output = new StringWriter(CultureInfo.InvariantCulture);
                using (var json = new JsonStorageWire(output, jsonLimits, indent))
                    TransferJson(ref value, schema, json);
                string text = output.ToString(); wire.Text(ref text);
            }
        }

        void TransferJson<T>(ref T value, RecordSchema<T> schema, JsonStorageWire json)
        {
            int checkpoint = nativeReads?.Count ?? 0;
            try
            {
                var parent = wire;
                wire = json;
                try
                {
                    json.BeginFile();
                    if (IsReading)
                    {
                        var header = json.ReadHeader();
                        if (string.IsNullOrEmpty(header.TypeId)) Throw.Storage("Root record requires a stable type ID.");
                        var restored = ReadRecord(schema, header);
                        json.EndFile();
                        value = restored;
                    }
                    else
                    {
                        WriteRecord(ref value, schema, true, ResolveRegistered(schema.RuntimeType) == null && AllowsUnregistered(schema) ? ClrName(schema) : null);
                        json.EndFile();
                    }
                }
                // Capture envelope/trailing-data failures before restoring the outer backend too.
                catch (Exception error) when (CaptureError(error, schema)) { throw; }
                finally { wire = parent; }
            }
            catch { RollbackNativeReads(checkpoint); throw; }
        }
    }
}
