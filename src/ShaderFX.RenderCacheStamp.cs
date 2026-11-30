using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace DCFApixels.WhimTex
{
    public sealed partial class ShaderFX
    {
        [NonSerialized] private RenderFingerprint.ObjectStamp shaderFingerprint, ownerFingerprint;
        [NonSerialized] private SourceFingerprint draftFingerprint, appliedFingerprint, expandedFingerprint;
        [NonSerialized] private SourceFingerprint diagnosticFingerprint, includeFingerprint, keyFingerprint, guidFingerprint, pathFingerprint;

        // Immutable HLSL is hashed once per string replacement. Mutable parameter
        // objects still participate every frame, including direct edits and Undo.
        internal ulong RenderCacheStamp()
        {
            ulong hash = Mix(14695981039346656037UL, active ? 1UL : 0UL);
            hash = Mix(hash, (ulong)Mode);
            if (Mode == ShaderProgramMode.Graph)
            {
                hash = Mix(hash, ShaderGraphCompiler.CodeFingerprint(Graph));
                foreach (var node in Graph.AllNodes())
                {
                    if (node.kind == ShaderGraphNodeKind.Value) hash = ShaderGraphNodes.HashValue(hash, node);
                    if (node?.inputs != null) foreach (var input in node.inputs)
                        if (input != null)
                        {
                            for (int component = 0; component < 4; component++) hash = MixFloat(hash, input.value[component]);
                            if (input.resource != null) hash = HashParameter(hash, input.resource);
                        }
                }
                foreach (var definition in Graph.subGraphs)
                {
                    foreach (var pin in definition.inputs) for (int i = 0; i < 4; i++) hash = MixFloat(hash, pin.value[i]);
                    foreach (var pin in definition.outputs) for (int i = 0; i < 4; i++) hash = MixFloat(hash, pin.value[i]);
                }
            }
            hash = Mix(hash, shaderFingerprint.Get(PreviewCompiledShader));
            hash = Mix(hash, diagnosticFingerprint.Get(Diagnostics));
            hash = Mix(hash, LastCompileFailed ? 1UL : 0UL);
            hash = Mix(hash, ownerFingerprint.Get(embeddedOwner));
            hash = Mix(hash, includeFingerprint.Get(documentIncludeBasePath));
            hash = Mix(hash, keyFingerprint.Get(shaderKey));
            hash = Mix(hash, guidFingerprint.Get(presetId));
            hash = Mix(hash, unchecked((ulong)presetVersion));
            hash = Mix(hash, pathFingerprint.Get(catalogSourcePath));
            hash = HashParameters(hash, parameters);
            hash = HashParameters(hash, WorkingParameters);
            if (Mode == ShaderProgramMode.Code) hash = Mix(hash, draftFingerprint.Get(draftCode));
            hash = Mix(hash, appliedFingerprint.Get(runtime?.Source));
            return Mix(hash, expandedFingerprint.Get(PreviewCompiledSource));
        }

        // Only values consumed by GetMaterial affect pixels, not labels/help or
        // the unused color/vector/transform defaults of a scalar declaration.
        private ulong HashParameters(ulong hash, IReadOnlyList<ShaderParameter> source)
        {
            hash = Mix(hash, source == null ? ulong.MaxValue : (ulong)source.Count);
            if (source == null) return hash;
            foreach (var value in source) hash = HashParameter(hash, value);
            return hash;
        }
        internal static ulong HashParameter(ulong hash, ShaderParameter value)
        {
            hash = Mix(hash, value == null ? 0UL : 1UL);
            if (value == null) return hash;
            hash = Mix(hash, value.nameFingerprint.Get(value.name)); hash = Mix(hash, value.idFingerprint.Get(value.id));
            hash = Mix(hash, (ulong)value.type);
            hash = Mix(hash, value.pixelUnits ? 1UL : 0UL);
            hash = Mix(hash, HashText(value.ValueType));
            if (value.IsInteger)
            {
                for (int i = 0; i < value.Components; i++) hash = Mix(hash, unchecked((ulong)(long)value.GetNumber(i)));
                return hash;
            }
            switch (value.type)
            {
                case ShaderParameterType.Float:
                case ShaderParameterType.Toggle:
                case ShaderParameterType.Enum:
                    hash = MixFloat(hash, value.floatValue); break;
                case ShaderParameterType.Color:
                    hash = MixFloat(MixFloat(MixFloat(MixFloat(hash, value.colorValue.r), value.colorValue.g), value.colorValue.b), value.colorValue.a); break;
                case ShaderParameterType.Vector:
                case ShaderParameterType.Vector2:
                case ShaderParameterType.Vector3:
                case ShaderParameterType.Normal:
                case ShaderParameterType.Point:
                    hash = MixFloat(MixFloat(MixFloat(MixFloat(hash, value.vectorValue.x), value.vectorValue.y), value.vectorValue.z), value.vectorValue.w); break;
                case ShaderParameterType.Texture2DArray:
                case ShaderParameterType.Texture3D:
                    Texture texture = value.type == ShaderParameterType.Texture3D ? value.texture3DValue : value.textureArrayValue;
                    hash = Mix(hash, value.textureFingerprint.Get(texture));
                    if (texture != null)
                    {
                        hash = Mix(hash, texture.updateCount);
                        hash = Mix(hash, unchecked((ulong)UnityEditor.EditorUtility.GetDirtyCount(texture)));
                    }
                    break;
                case ShaderParameterType.Texture2D:
                    hash = Mix(hash, value.textureFingerprint.Get(value.textureValue));
                    hash = Mix(hash, (ulong)value.textureSource); hash = Mix(hash, value.textureLayerFingerprint.Get(value.textureLayerId)); break;
                case ShaderParameterType.Transform2D:
                    var transform = value.transformValue;
                    hash = RenderFingerprint.Double(hash, transform.position.x); hash = RenderFingerprint.Double(hash, transform.position.y);
                    hash = RenderFingerprint.Double(hash, transform.size.x); hash = RenderFingerprint.Double(hash, transform.size.y);
                    hash = RenderFingerprint.Double(hash, transform.rotation); hash = Mix(hash, (ulong)transform.storage);
                    hash = RenderFingerprint.Matrix(hash, transform.matrix);
                    break;
                case ShaderParameterType.Gradient:
                    hash = Mix(hash, value.gradientValue == null ? 0 : value.gradientValue.ContentFingerprint()); break;
                case ShaderParameterType.Curve:
                    var curve = value.curveValue;
                    hash = Mix(hash, curve == null ? ulong.MaxValue : (ulong)curve.length);
                    if (curve == null) break;
                    hash = Mix(hash, (ulong)curve.preWrapMode); hash = Mix(hash, (ulong)curve.postWrapMode);
                    // The indexer reads keys without allocating AnimationCurve.keys arrays.
                    for (int i = 0; i < curve.length; i++)
                    {
                        var key = curve[i];
                        hash = MixFloat(hash, key.time); hash = MixFloat(hash, key.value);
                        hash = MixFloat(hash, key.inTangent); hash = MixFloat(hash, key.outTangent);
                        hash = MixFloat(hash, key.inWeight); hash = MixFloat(hash, key.outWeight);
                        hash = Mix(hash, (ulong)key.weightedMode);
                    }
                    break;
                default: hash = Mix(hash, HashText(JsonUtility.ToJson(value))); break;
            }
            return hash;
        }

        private static ulong MixFloat(ulong hash, float value) => Mix(hash, unchecked((uint)BitConverter.SingleToInt32Bits(value)));

        private struct SourceFingerprint
        {
            private string source;
            private ulong hash;
            internal ulong Get(string value)
            {
                if (!ReferenceEquals(source, value))
                {
                    source = value;
                    hash = HashText(value);
                }
                return hash;
            }
        }

        private static ulong HashText(string value)
        {
            if (value == null) return 0;
            ulong hash = 14695981039346656037UL;
            foreach (char c in value) hash = Mix(hash, c);
            return Mix(hash, (ulong)value.Length);
        }
        private static ulong Mix(ulong hash, ulong value) => unchecked((hash ^ value) * 1099511628211UL);
    }

    // Content, not revisions: direct mutable-data edits and Undo must invalidate too.
    internal static class RenderFingerprint
    {
        internal static string LayerSettings(Layer layer) => NormalizeLayerSettings(layer, JsonUtility.ToJson(layer));

        internal static string BehaviourSettings(LayerBehaviour behaviour)
        {
            string json = JsonUtility.ToJson(behaviour);
            if (behaviour is not ShaderLayerBehaviour) return json;
            var data = JObject.Parse(json);
            NormalizeShaderSettings(data);
            return data.ToString(Formatting.None);
        }

        internal static string NormalizeLayerSettings(Layer layer, string json)
        {
            if (!ContainsShaderGraph(layer)) return json;
            // Exclude drafts, inactive modes and graph editor data from pixel stamps,
            // including behaviours nested in groups and SerializeReference tables.
            var settings = JObject.Parse(json);
            NormalizeShaderLayers(layer, settings);
            // JsonUtility stores SerializeReference behaviours in a root reference table.
            if (settings["references"]?["RefIds"] is JArray references)
                foreach (var entry in references)
                    if ((string)entry["type"]?["class"] == nameof(ShaderLayerBehaviour) &&
                        (string)entry["type"]?["ns"] == typeof(ShaderLayerBehaviour).Namespace && entry["data"] is JObject data)
                        NormalizeShaderSettings(data);
            return settings.ToString(Formatting.None);
        }

        internal static bool ContainsShaderGraph(Layer layer)
        {
            if (layer?.BehaviourWithoutBinding is ShaderLayerBehaviour) return true;
            if (layer?.children != null)
                foreach (var child in layer.children) if (ContainsShaderGraph(child)) return true;
            return false;
        }

        private static void NormalizeShaderLayers(Layer layer, JObject settings)
        {
            if (layer?.BehaviourWithoutBinding is ShaderLayerBehaviour && settings["behaviour"] is JObject data)
                NormalizeShaderSettings(data);
            if (layer?.children != null && settings["children"] is JArray children)
                for (int i = 0; i < layer.children.Count && i < children.Count; i++)
                    if (children[i] is JObject child) NormalizeShaderLayers(layer.children[i], child);
        }
        private static void NormalizeShaderSettings(JObject data)
        {
            var inputMode = data[nameof(ShaderLayerBehaviour.inputMode)];
            bool texture = inputMode?.Type == JTokenType.Integer ? (int)inputMode == (int)ShaderLayerInputMode.Texture :
                (string)inputMode == nameof(ShaderLayerInputMode.Texture);
            bool layer = inputMode?.Type == JTokenType.Integer ? (int)inputMode == (int)ShaderLayerInputMode.Layer :
                (string)inputMode == nameof(ShaderLayerInputMode.Layer);
            if (!texture) data.Remove(nameof(ShaderLayerBehaviour.inputTexture));
            if (!layer) data.Remove(nameof(ShaderLayerBehaviour.inputLayerId));
            data = data[nameof(ShaderLayerBehaviour.program)] as JObject ?? data;
            data.Remove(nameof(ShaderLayerBehaviour.draftCode));
            data.Remove(nameof(ShaderProgram.presetId)); data.Remove(nameof(ShaderProgram.presetVersion));
            var mode = data[nameof(ShaderLayerBehaviour.mode)];
            bool codeMode = mode?.Type == JTokenType.Integer ? (int)mode == (int)ShaderProgramMode.Code :
                (string)mode == nameof(ShaderProgramMode.Code);
            if (codeMode)
            {
                data.Remove(nameof(ShaderLayerBehaviour.draftGraph));
                data.Remove(nameof(ShaderProgram.workingGraph));
            }
            else
            {
                data.Remove(nameof(ShaderLayerBehaviour.workingCode));
                data.Remove(nameof(ShaderLayerBehaviour.draftCodeParameters));
                data.Remove(nameof(ShaderProgram.workingCodeParameters));
                if (data[nameof(ShaderLayerBehaviour.draftGraph)] is JObject graph) RemoveGraphEditorData(graph);
                if (data[nameof(ShaderProgram.workingGraph)] is JObject savedGraph) RemoveGraphEditorData(savedGraph);
            }
        }
        private static void RemoveGraphEditorData(JObject graph)
        {
            graph.Remove(nameof(ShaderGraph.notes)); graph.Remove(nameof(ShaderGraph.groups));
            if (graph[nameof(ShaderGraph.subGraphs)] is JArray definitions)
                foreach (var definition in definitions) if (definition is JObject nested) RemoveGraphEditorData(nested);
            if (graph["nodes"] is JArray nodes) foreach (var node in nodes)
                if (node is JObject data)
                {
                    data.Remove(nameof(ShaderGraphNode.position));
                    data.Remove(nameof(ShaderGraphNode.previewExpanded));
                    data.Remove(nameof(ShaderGraphNode.previewHeight));
                    data.Remove(nameof(ShaderGraphNode.previewOutput));
                }
        }

        internal static ulong Mix(ulong hash, ulong value) => unchecked((hash ^ value) * 1099511628211UL);
        internal static ulong Float(ulong hash, float value) => Mix(hash, unchecked((uint)BitConverter.SingleToInt32Bits(value)));
        internal static ulong Double(ulong hash, double value) => Mix(hash, unchecked((ulong)BitConverter.DoubleToInt64Bits(value)));
        internal static ulong Matrix(ulong hash, ProjectiveMatrix m)
        {
            hash = Double(hash, m.m00); hash = Double(hash, m.m01); hash = Double(hash, m.m02);
            hash = Double(hash, m.m10); hash = Double(hash, m.m11); hash = Double(hash, m.m12);
            hash = Double(hash, m.m20); hash = Double(hash, m.m21); return Double(hash, m.m22);
        }
        internal struct TextStamp
        {
            string text;
            ulong hash;
            internal ulong Get(string value)
            {
                if (!ReferenceEquals(text, value))
                {
                    text = value; hash = 0;
                    if (value != null)
                    {
                        hash = 14695981039346656037UL;
                        foreach (char c in value) hash = Mix(hash, c);
                        hash = Mix(hash, (ulong)value.Length);
                    }
                }
                return hash;
            }
        }
        internal struct ObjectStamp
        {
            UnityObjectID id;
            ulong hash;
            bool initialized;
            internal ulong Get(UnityEngine.Object value)
            {
                var next = UnityObjectID.FromObject(value);
                if (!initialized || !id.Equals(next))
                {
                    initialized = true; id = next; hash = 14695981039346656037UL;
                    foreach (char c in id.ToString()) hash = Mix(hash, c);
                }
                return hash;
            }
        }
    }
}
