using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using DCFApixels.WhimTex.Storage;
using UnityEngine;

namespace DCFApixels.WhimTex
{
    public sealed partial class WhimTexDocument
    {
        // Native Undo and domain reload must retain the same data as a file roundtrip.
        [SerializeField, HideInInspector] internal StoragePreservation storagePreservation;
    }

    // Only allocated for forward-compatible files. It is not part of authoring JSON.
    [Serializable]
    internal sealed class StoragePreservation
    {
        [Serializable] internal sealed class Field
        {
            public int id;
            public byte[] bytes;
        }
        [Serializable] internal sealed class Entry
        {
            public string address, type;
            public int version, minimum;
            public List<Field> fields = new();
            internal ExtensionData Restore()
            {
                var result = new ExtensionData { SourceVersion = version, MinimumReader = minimum };
                foreach (var field in fields)
                    result.Fields.Add(new UnknownField { Id = field.id, Binary = field.bytes,
                        Format = StorageFormat.Binary }); // Revalidate bytes after native Undo/reload.
                return result;
            }
        }
        [Serializable] internal sealed class Guard { public string address, digest; }
        [SerializeField] internal List<Entry> entries = new();
        [SerializeField] internal List<Guard> guards = new();
        [SerializeField] internal byte[] resources;
        internal bool Any => entries.Count != 0;
        internal bool HasRoot(string root) => entries.Exists(e => e.address.StartsWith(root + "/", StringComparison.Ordinal));

        internal static T Read<T>(byte[] bytes, StorageSerializer serializer, RecordSchema<T> schema,
            string root, ref StoragePreservation retained) where T : ITransferable
        {
            using var stream = new MemoryStream(bytes, false);
            T result = serializer.ReadBinary(stream, schema);
            var report = serializer.LastReadReport.Value;
            if (report.OpaqueTypes != 0)
                throw new WhimTexDocumentException("Unknown concrete storage types require a compatible editor.");
            if (report.IsFullyUnderstood) return result;
            var pending = new List<StorageRecordVisit>();
            serializer.Observer = (visit, writing) => {
                if (((IStorageExtensible)visit.Record).Extensions is ExtensionData data && !data.IsFullyUnderstood) pending.Add(visit);
            };
            try { stream.Position = 0; result = serializer.ReadBinary(stream, schema); }
            finally { serializer.Observer = null; }
            retained ??= new StoragePreservation();
            var guarded = new HashSet<string>(StringComparer.Ordinal);
            foreach (var visit in pending)
            {
                var data = ((IStorageExtensible)visit.Record).Extensions;
                var entry = new Entry { address = Address(root, visit), type = visit.Schema.TypeId,
                    version = data.SourceVersion, minimum = data.MinimumReader };
                foreach (var field in data.Fields)
                {
                    if (field.Format != StorageFormat.Binary || field.Opaque)
                        throw new WhimTexDocumentException("Cannot preserve this storage extension.");
                    entry.fields.Add(new Field { id = field.Id, bytes = field.Binary });
                }
                retained.entries.Add(entry);
                for (var ancestor = visit; ancestor != null; ancestor = ancestor.Parent)
                    if (ancestor.Indexed && Identity(ancestor.Record) == null)
                    {
                        string address = Address(root, ancestor);
                        if (guarded.Add(address)) retained.guards.Add(new Guard { address = address,
                            digest = ShaderGraphSources.Digest(serializer.KnownBytes(ancestor.Record, ancestor.Schema)) });
                    }
            }
            return result;
        }

        internal Action<StorageRecordVisit, bool> Writer(string root, StorageSerializer hasher)
        {
            var byAddress = new Dictionary<string, Entry>(StringComparer.Ordinal);
            foreach (var entry in entries) if (entry.address.StartsWith(root + "/", StringComparison.Ordinal))
                if (!byAddress.TryAdd(entry.address, entry)) throw new WhimTexDocumentException("Duplicate preserved record address.");
            var byGuard = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var guard in guards) if (guard.address.StartsWith(root + "/", StringComparison.Ordinal))
                byGuard[guard.address] = guard.digest;
            return (visit, writing) => {
                string address = Address(root, visit);
                if (byGuard.TryGetValue(address, out string expected) &&
                    ShaderGraphSources.Digest(hasher.KnownBytes(visit.Record, visit.Schema)) != expected)
                    throw new WhimTexDocumentException("Cannot change an unaddressed collection containing unknown fields. " +
                        "Use an editor that understands these fields: " + address);
                if (byAddress.TryGetValue(address, out var entry))
                {
                    if (visit.Schema.TypeId != entry.type) throw new WhimTexDocumentException("Preserved storage type changed.");
                    ((IStorageExtensible)visit.Record).Extensions = entry.Restore();
                }
            };
        }

        static string Address(string root, StorageRecordVisit visit)
        {
            string id = Identity(visit.Record), type = visit.Schema.TypeId;
            // Layer IDs survive reparenting. Other IDs are local to their owning record.
            if (type == "whimtex.layer" && id != null) return root + "/layer:" + Uri.EscapeDataString(id);
            string parent = visit.Parent == null ? root : Address(root, visit.Parent);
            string slot = visit.Slot;
            if (id != null && visit.Indexed)
            {
                int index = slot.IndexOf("/i", StringComparison.Ordinal);
                if (index >= 0) slot = slot.Substring(0, index);
                slot += "/id:" + Uri.EscapeDataString(id);
            }
            return parent + slot + "/" + type;
        }

        // Inspect our record adapters only; never Unity implementation details.
        const BindingFlags Fields = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        static string Identity(object record)
        {
            if (record == null) return null;
            var type = record.GetType();
            var direct = type.GetField("Id", Fields);
            if (direct?.FieldType == typeof(string)) return Nonempty((string)direct.GetValue(record));
            var wrapped = type.GetField("Data", Fields) ?? type.GetField("Value", Fields);
            if (wrapped == null) return null;
            object value = wrapped.GetValue(record);
            if (value == null) return null;
            var id = value.GetType().GetField("id", Fields) ?? value.GetType().GetField("Id", Fields);
            return id?.FieldType == typeof(string) ? Nonempty((string)id.GetValue(value)) : null;
        }
        static string Nonempty(string value) => string.IsNullOrEmpty(value) ? null : value;

        internal void CaptureResources(WhimTexDocumentContainer source)
        {
            using var copy = source.CopyStored();
            copy.Remove(WhimTexDocumentContainer.DocumentBlock);
            copy.Remove(WhimTexDocument.CommentsBlockName);
            resources = copy.Serialize();
        }
        internal void ImportResources(WhimTexDocumentContainer target)
        {
            if (!Any) return;
            if (resources == null) throw new WhimTexDocumentException("Missing preserved storage resources.");
            using var stream = new MemoryStream(resources, false);
            using var source = WhimTexDocumentContainer.Open(stream, 0, stream.Length);
            target.ImportResources(source);
        }

        internal static StoragePreservation CopyLayers(StoragePreservation source, StoragePreservation target,
            Dictionary<string, string> layers, List<KeyValuePair<ShaderFX, ShaderFX>> effects, Dictionary<Layer, Layer> copies)
        {
            if (source?.Any != true) return target;
            var additions = new List<Entry>();
            var copiedGuards = new List<Guard>();
            var parameterIds = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);
            foreach (var pair in copies)
                if (pair.Key.Behaviour is ShaderLayerBehaviour from && pair.Value.Behaviour is ShaderLayerBehaviour to)
                    parameterIds[pair.Key.Id] = ParameterIds(from.program, to.program);
            foreach (var pair in effects) parameterIds[pair.Key.Id] = ParameterIds(pair.Key.Program, pair.Value.Program);
            string Remap(string address)
            {
                foreach (var layer in layers)
                {
                    string prefix = "model/layer:" + Uri.EscapeDataString(layer.Key);
                    if (address != prefix && !address.StartsWith(prefix + "/", StringComparison.Ordinal)) continue;
                    string result = "model/layer:" + Uri.EscapeDataString(layer.Value) + address.Substring(prefix.Length);
                    string owner = layer.Key;
                    foreach (var effect in effects)
                    {
                        string oldId = "/id:" + Uri.EscapeDataString(effect.Key.Id) + "/";
                        if (!result.Contains(oldId)) continue;
                        owner = effect.Key.Id;
                        result = result.Replace(oldId, "/id:" + Uri.EscapeDataString(effect.Value.Id) + "/");
                    }
                    if (parameterIds.TryGetValue(owner, out var parameters))
                        foreach (var parameter in parameters)
                            result = result.Replace("/id:" + Uri.EscapeDataString(parameter.Key) + "/",
                                "/id:" + Uri.EscapeDataString(parameter.Value) + "/");
                    return result;
                }
                return null;
            }
            foreach (var entry in source.entries)
            {
                string address = Remap(entry.address);
                if (address == null) continue;
                additions.Add(new Entry { address = address, type = entry.type, version = entry.version,
                    minimum = entry.minimum, fields = new List<Field>(entry.fields) });
            }
            if (additions.Count == 0) return target;
            foreach (var guard in source.guards)
            {
                string address = Remap(guard.address);
                if (address != null) copiedGuards.Add(new Guard { address = address, digest = guard.digest });
            }
            // Construct before mutating the target: conflicts must leave the copy transaction untouched.
            var result = new StoragePreservation();
            if (target != null) { result.entries.AddRange(target.entries); result.guards.AddRange(target.guards); }
            result.entries.AddRange(additions); result.guards.AddRange(copiedGuards);
            if (ReferenceEquals(source, target) || target?.Any != true) result.resources = source.resources;
            else
            {
                using var combined = new WhimTexDocumentContainer();
                target.ImportResources(combined); source.ImportResources(combined);
                result.resources = combined.Serialize();
            }
            return result;
        }

        static Dictionary<string, string> ParameterIds(ShaderProgram source, ShaderProgram copy)
        {
            var result = new Dictionary<string, string>(StringComparer.Ordinal);
            void Map(List<ShaderParameter> from, List<ShaderParameter> to)
            {
                if (from == null) return;
                if (to == null || from.Count != to.Count) throw new WhimTexDocumentException("Cannot identify copied shader parameters.");
                for (int i = 0; i < from.Count; i++) if (from[i] != null && !string.IsNullOrEmpty(from[i].id))
                    result[from[i].id] = to[i].id;
            }
            Map(source?.draftCodeParameters, copy?.draftCodeParameters);
            Map(source?.workingCodeParameters, copy?.workingCodeParameters);
            Map(source?.draftGraph?.parameters, copy?.draftGraph?.parameters);
            Map(source?.workingGraph?.parameters, copy?.workingGraph?.parameters);
            return result;
        }

        internal void RequireEffectClipboardSafe(IReadOnlyList<ShaderFX> effects)
        {
            if (effects == null) return;
            foreach (var effect in effects) if (effect != null)
            {
                string id = "/id:" + Uri.EscapeDataString(effect.Id) + "/whimtex.fx";
                if (entries.Exists(entry => entry.address.Contains(id)))
                    throw new WhimTexDocumentException("Copy the containing layer to retain this FX's unknown fields and resources.");
            }
        }
    }
}
