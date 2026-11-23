using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace DCFApixels.WhimTex
{
    public static partial class WhimTexDocumentJson
    {
        // The result is a regular draftGraph object, with defaults reconstructed by the same Reader.
        internal static JObject CompactShaderGraphSnapshot(ShaderGraph graph, WhimTexDocument document)
        {
            var full = ShaderGraphSnapshot(graph, document);
            var compact = (JObject)full.DeepClone();
            var writer = new Writer(new WhimTexJsonWriteOptions { Mode = WhimTexJsonWriteMode.Full }, null);
            var nodeDefaults = new Dictionary<ShaderGraphNodeKind, JObject>();

            void Omit(JObject obj, Type type, JObject baseline = null, params string[] keep)
            {
                foreach (var property in obj.Properties().ToArray())
                    if (!keep.Contains(property.Name) &&
                        (baseline != null ? JToken.DeepEquals(baseline[property.Name], property.Value) :
                            IsDefault(type, property.Name, property.Value)))
                        property.Remove();
            }
            void Parameter(JObject parameter) => Omit(parameter, typeof(ShaderParameter), null, "id", "type", "name");

            void CompactScope(JObject scope)
            {
                foreach (JObject node in (JArray)scope["nodes"])
                {
                    var kind = Enum.Parse<ShaderGraphNodeKind>((string)node["kind"]);
                    if (!nodeDefaults.TryGetValue(kind, out var baseline))
                    {
                        var template = new ShaderGraphNode { kind = kind };
                        ShaderGraphNodes.ApplyKindDefaults(template);
                        nodeDefaults.Add(kind, baseline = writer.ObjectFields(template));
                    }
                    // Keep path-independent layout, identity and authored plugs, including inactive values.
                    Omit(node, typeof(ShaderGraphNode), baseline, "kind", "id", "position");
                    if (node["literal"] is JObject literal) Parameter(literal);
                }
                foreach (string key in new[] { "notes", "groups" })
                    if (scope[key] is JArray empty && empty.Count == 0) scope.Remove(key);
            }

            CompactScope(compact);
            foreach (JObject parameter in (JArray)compact["parameters"]) Parameter(parameter);
            foreach (JObject scope in (JArray)compact["subGraphs"]) CompactScope(scope);
            foreach (string key in new[] { "parameters", "parameterLayout", "functions", "sources", "subGraphs" })
                if (compact[key] is JArray empty && empty.Count == 0) compact.Remove(key);

            // Guard against defaults that depend on kind/other fields, or change in the reader.
            // Compare canonical reads, since the normal reader also normalizes parameter layout.
            var expected = ShaderGraphSnapshot(ReadShaderGraph(full), document);
            try
            {
                if (JToken.DeepEquals(expected, ShaderGraphSnapshot(ReadShaderGraph(compact), document))) return compact;
            }
            catch (Exception error) when (error is WhimTexDocumentException or FormatException) { }
            return full;
        }
    }
}
