using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;

namespace DCFApixels.WhimTex
{
    public static partial class WhimTexDocumentJson
    {
        private static string EffectId(JToken token)
        {
            if (token?.Type != JTokenType.String || string.IsNullOrWhiteSpace((string)token) ||
                ((string)token).Length > 128 || ((string)token).IndexOfAny(new[] { '\r', '\n', '\t', '\0' }) >= 0)
                throw JsonError(token, "FX id/ref must be a nonempty string of at most 128 characters.");
            return (string)token;
        }

        private sealed partial class Writer
        {
            private JObject WriteEffect(ShaderFX fx)
            {
                if (AssetDatabase.Contains(fx) && fx.EmbeddedOwner == null)
                    throw new WhimTexDocumentException(ShaderFX.HlslOnlyMessage);
                var identity = UnityObjectID.FromObject(fx);
                if (effects.TryGetValue(identity, out string reference)) return new JObject { ["ref"] = reference };
                string id = EffectId(new JValue(fx.Id));
                if (effectIds.ContainsKey(id)) throw new WhimTexDocumentException("Different FX instances have the same persistent id: " + id);
                effects.Add(identity, id); effectIds.Add(id, identity);
                // FX is a layer-owned record, not a reflected ScriptableObject. Its schema
                // evolves with layerVersion; presetVersion describes the linked source only.
                return new JObject { ["id"] = id, ["name"] = fx.name, ["active"] = fx.Active,
                    ["program"] = ObjectFields(fx.Program, sourcePath: fx.SourcePath) };
            }
        }

        private sealed partial class Reader
        {
            private readonly Dictionary<string, JObject> effectDefinitions = new(StringComparer.Ordinal);

            internal void IndexEffects(JArray layers)
            {
                if (layers == null) return;
                var links = new List<JToken>();
                void Visit(JArray entries)
                {
                    foreach (JObject layer in entries)
                    {
                        if (layer["fx"] is JArray effects) foreach (var entry in effects)
                        {
                            if (entry.Type == JTokenType.Null) continue;
                            var record = entry as JObject ?? throw JsonError(entry, "Expected an FX object.");
                            if (record.TryGetValue("ref", out var link))
                            { CheckKeys(record, "ref"); EffectId(link); links.Add(link); continue; }
                            CheckKeys(record, "id", "name", "active", "program");
                            if (!record.ContainsKey("id")) record["id"] = Guid.NewGuid().ToString("N");
                            string id = EffectId(record["id"]);
                            if (!effectDefinitions.TryAdd(id, record)) throw JsonError(record["id"], "Duplicate FX id: " + id + ". Use {ref:id} for a shared FX.");
                            if (record["program"] is not JObject) throw JsonError(record, "FX requires a program object.");
                        }
                        if (layer["children"] is JArray children) Visit(children);
                    }
                }
                Visit(layers);
                foreach (var link in links) if (!effectDefinitions.ContainsKey((string)link))
                    throw JsonError(link, "Missing FX definition: " + (string)link);
            }

            private ShaderFX ReadEffect(JObject node)
            {
                string id = EffectId(node["ref"] ?? node["id"]);
                if (references.TryGetValue(id, out var existing)) return existing;
                if (!effectDefinitions.TryGetValue(id, out var definition)) throw JsonError(node, "FX definition is outside the layer fx lists.");
                // Read and validate all managed source data before allocating the owned object.
                var program = (ShaderProgram)Value(definition["program"], typeof(ShaderProgram));
                string title = definition["name"] == null ? "Shader FX" : (string)ReadScalar(definition["name"], typeof(string));
                bool active = definition["active"] == null || (bool)ReadScalar(definition["active"], typeof(bool));
                var fx = ScriptableObject.CreateInstance<ShaderFX>();
                fx.hideFlags = HideFlags.HideAndDontSave;
                Created.Add(fx); Effects.Add(fx);
                fx.RestoreStorage(id, title, active, program);
                references.Add(id, fx);
                storage?.AfterRead(fx);
                return fx;
            }
        }
    }
}
