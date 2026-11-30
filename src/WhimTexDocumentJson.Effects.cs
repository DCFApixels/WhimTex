using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;

namespace DCFApixels.WhimTex
{
    public static partial class WhimTexDocumentJson
    {
        private static readonly char[] EffectIdSeparators = { '\r', '\n', '\t', '\0' };
        private static bool IsEffectId(string value) => !string.IsNullOrWhiteSpace(value) &&
            value.Length <= 128 && value.IndexOfAny(EffectIdSeparators) < 0;

        private static string EffectId(JToken token)
        {
            if (token?.Type != JTokenType.String || !IsEffectId((string)token))
                throw JsonError(token, "FX id/ref must be a nonempty string of at most 128 characters.");
            return (string)token;
        }

        private static List<string> EffectFormerIds(JObject record)
        {
            var result = new List<string>();
            if (!record.TryGetValue("formerIds", out var token)) return result;
            if (token is not JArray array || array.Count == 0 || array.Count > 128)
                throw JsonError(token, "formerIds must contain 1..128 former FX IDs.");
            foreach (var item in array)
            {
                string id = EffectId(item);
                result.Add(id);
            }
            ValidateEffectFormerIds((string)record["id"], result);
            return result;
        }

        private static void ValidateEffectFormerIds(string id, IReadOnlyList<string> former)
        {
            if (former == null || former.Count > 128)
                throw new WhimTexDocumentException("FX identity aliases must be an array of at most 128 IDs.");
            if (former.Count == 0) return;
            var used = new HashSet<string>(StringComparer.Ordinal);
            foreach (string alias in former)
                if (!IsEffectId(alias) || alias == id || !used.Add(alias))
                    throw new WhimTexDocumentException("Invalid or duplicate FX identity alias.");
        }

        private sealed partial class Writer
        {
            private string RegisterEffect(ShaderFX fx)
            {
                if (AssetDatabase.Contains(fx) && fx.EmbeddedOwner == null)
                    throw new WhimTexDocumentException(ShaderFX.HlslOnlyMessage);
                var identity = UnityObjectID.FromObject(fx);
                if (effects.ContainsKey(identity)) throw new WhimTexDocumentException("Each FX must belong to one layer entry. Normalize the document before saving.");
                string id = EffectId(new JValue(fx.Id));
                if (effectIds.ContainsKey(id)) throw new WhimTexDocumentException("Different FX instances have the same persistent id: " + id);
                effects.Add(identity, id); effectIds.Add(id, identity);
                return id;
            }

            private JObject WriteEffect(ShaderFX fx)
            {
                string id=RegisterEffect(fx);
                // FX is a layer-owned record, not a reflected ScriptableObject. Its schema
                // evolves with layerVersion; presetVersion describes the linked source only.
                var record = new JObject { ["id"] = id, ["name"] = fx.name, ["active"] = fx.Active,
                    ["program"] = ObjectFields(fx.Program, sourcePath: fx.SourcePath) };
                if (fx.FormerIds?.Count > 0) record["formerIds"] = new JArray(fx.FormerIds);
                EffectFormerIds(record);
                return record;
            }
        }

        private sealed partial class Reader
        {
            private readonly Dictionary<string, JObject> effectDefinitions = new(StringComparer.Ordinal);

            internal void IndexEffects(JArray layers)
            {
                if (layers == null) return;
                void Visit(JArray entries)
                {
                    foreach (JObject layer in entries)
                    {
                        if (layer["fx"] is JArray effects) foreach (var entry in effects)
                        {
                            if (entry.Type == JTokenType.Null) continue;
                            var record = entry as JObject ?? throw JsonError(entry, "Expected an FX object.");
                            CheckKeys(record, "id", "name", "active", "program", "formerIds");
                            if (!record.ContainsKey("id")) record["id"] = Guid.NewGuid().ToString("N");
                            string id = EffectId(record["id"]);
                            if (!effectDefinitions.TryAdd(id, record)) throw JsonError(record["id"], "Duplicate FX id: " + id);
                            EffectFormerIds(record);
                            if (record["program"] is not JObject) throw JsonError(record, "FX requires a program object.");
                        }
                        if (layer["children"] is JArray children) Visit(children);
                    }
                }
                Visit(layers);
            }

            private ShaderFX ReadEffect(JObject node)
            {
                string id = EffectId(node["id"]);
                if (!effectDefinitions.TryGetValue(id, out var definition)) throw JsonError(node, "FX definition is outside the layer fx lists.");
                // Read and validate all managed source data before allocating the owned object.
                var program = (ShaderProgram)Value(definition["program"], typeof(ShaderProgram));
                string title = definition["name"] == null ? "Shader FX" : (string)ReadScalar(definition["name"], typeof(string));
                bool active = definition["active"] == null || (bool)ReadScalar(definition["active"], typeof(bool));
                return CreateEffect(id, title, active, program, EffectFormerIds(definition));
            }

            private ShaderFX CreateEffect(string id, string title, bool active, ShaderProgram program, IEnumerable<string> formerIds)
            {
                var fx = ScriptableObject.CreateInstance<ShaderFX>();
                fx.hideFlags = HideFlags.HideAndDontSave;
                Created.Add(fx); Effects.Add(fx);
                fx.RestoreStorage(id, title, active, program);
                fx.RestoreFormerIds(formerIds);
                storage?.AfterRead(fx);
                return fx;
            }
        }
    }
}
