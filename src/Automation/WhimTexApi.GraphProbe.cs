using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;
using static DCFApixels.WhimTex.AgentJson;
using Object = UnityEngine.Object;

namespace DCFApixels.WhimTex
{
    public static partial class WhimTexApi
    {
        public static string GraphProbeFile(string requestPath) => Respond(() => GraphProbe(Parse(ReadRequestFile(requestPath))));
        public static string GraphProbeJson(string json) => Respond(() => GraphProbe(Parse(json)));

        private static JObject GraphProbe(JObject request)
        {
            Keys(request, "apiVersion", "op", "assetPath", "assistantSessionId", "headlessSessionId", "layer", "fxId", "index",
                "version", "node", "port", "subGraphId", "size", "time", "channel", "outputPath");
            Require(Int(request, "apiVersion", 0, 0, int.MaxValue) == ProtocolVersion, "apiVersion must be 1.");
            string op = Text(request, "op", "inspect");
            bool render = op == "render";
            Require(render || op == "inspect", "op must be inspect or render.");
            if (!render)
                foreach (string field in new[] { "node", "port", "subGraphId", "size", "time", "channel", "outputPath" })
                    Require(request[field] == null, field + " requires op:render.");
            string version = Text(request, "version", "draft");
            Require(version is "draft" or "working", "version must be draft or working.");
            string layerId = Text(request, "layer");
            Require(!string.IsNullOrEmpty(layerId), "A stable layer ID is required.");
            int sources = (request["assetPath"] != null ? 1 : 0) + (request["assistantSessionId"] != null ? 1 : 0) +
                (request["headlessSessionId"] != null ? 1 : 0);
            Require(sources == 1, "Supply exactly one document source: assetPath, assistantSessionId or headlessSessionId.");
            if (render) RequireGraphics();

            WhimTexDocument document = null;
            bool ownsDocument = false;
            try
            {
                if (request["assetPath"] != null)
                {
                    ownsDocument = true;
                    bool loaded = WhimTexDocumentFile.TryLoad(DocumentPath(Text(request, "assetPath")), out document,
                        out string error, prepareEffects: render);
                    Require(loaded, error, "document_not_found");
                }
                else
                {
                    document = request["assistantSessionId"] != null
                        ? LiveWindow(Text(request, "assistantSessionId")).AgentDocument
                        : GetTiffLiveSession(Text(request, "headlessSessionId")).working.Document;
                    LiveReady(document);
                }
                ValidateAgentBudget(document);
                var layer = document.FindLayer(layerId);
                Require(layer != null, "Layer not found: " + layerId, "layer_not_found");
                bool effect = request["fxId"] != null || request["index"] != null;
                int index = effect ? RequiredFxIndex(layer, request) : -1;
                var result = Success();
                result["layer"] = layerId;
                result["version"] = version;
                ShaderProgram program;
                if (effect)
                {
                    var fx = layer.fx[index] as ShaderFX;
                    Require(fx != null, "The selected effect has no Shader Graph.", "graph_not_found");
                    program = fx.Program;
                    result["fxId"] = fx.Id;
                    result["index"] = index;
                }
                else
                {
                    var shader = layer.Behaviour as ShaderLayerBehaviour;
                    Require(shader != null, "The selected layer is not a Shader layer.", "graph_not_found");
                    program = shader.program;
                }
                var graph = version == "working" ? program.workingGraph : program.draftGraph;
                Require(graph != null, "The requested " + version + " graph is unavailable.", "graph_not_found");
                if (!render)
                    result["draftGraph"] = WhimTexDocumentJson.CompactShaderGraphSnapshot(graph, document);
                else
                {
                    if (!ownsDocument)
                    {
                        // Capture the chosen program before the document copy restores its FX and preset resources.
                        graph = ShaderProgramStorage.CopyWorkingGraph(graph);
                        document = WhimTexDocumentFile.CreateEditableCopy(document, requireWorkingPrograms: false);
                        ownsDocument = true;
                        layer = document.FindLayer(layerId);
                    }
                    RenderGraphProbe(request, document, layer, index, graph, result);
                }
                return result;
            }
            finally { if (ownsDocument) ReleaseTransientDocument(document); }
        }

        private static void RenderGraphProbe(JObject request, WhimTexDocument document, Layer layer, int fxIndex,
            ShaderGraph graph, JObject result)
        {
            string nodeId = Text(request, "node"), port = Text(request, "port"), subGraphId = Text(request, "subGraphId");
            string channel = Text(request, "channel", "rgba");
            Require(channel is "rgba" or "r" or "g" or "b" or "a", "channel must be rgba/r/g/b/a.");
            int size = Int(request, "size", 256, 16, 1024);
            float time = Number(request, "time", 0, 0, float.MaxValue);
            if (subGraphId != null)
            {
                var definition = graph.FindSubGraph(subGraphId);
                Require(definition != null, "Sub Graph not found: " + subGraphId, "graph_not_found");
                graph = graph.SubGraphView(definition);
            }
            var node = graph.FindNode(nodeId);
            Require(node != null, "Node not found: " + nodeId, "node_not_found");
            graph.BindFunctions();
            bool final = node.kind == ShaderGraphNodeKind.Output;
            var outputs = final ? new[] { "RGBA" } : ShaderGraphNodes.Outputs(node);
            var types = new ShaderGraphTypeCache();
            types.Prepare(graph);
            var previewPorts = new List<string>();
            foreach (string output in outputs)
            {
                var type = types.Output(node, output);
                if (final || ShaderGraphNodes.IsNumeric(type) || type == ShaderGraphValueType.Boolean) previewPorts.Add(output);
            }
            if (port == null)
            {
                if (previewPorts.Contains(node.previewOutput)) port = node.previewOutput;
                else if (previewPorts.Count > 0) port = previewPorts[0];
            }
            Require(port != null && previewPorts.Contains(port),
                "Choose a numeric output. Available: " + string.Join(", ", previewPorts), "preview_output");

            bool effect = fxIndex >= 0;
            var previous = RenderTexture.active;
            bool srgb = GL.sRGBWrite;
            RenderTexture target = null, effectInput = null;
            Texture2D image = null;
            try
            {
                using var evaluation = document.EvaluateAtTime(time);
                const string sourcePath = "Packages/com.dcfapixels.whimtex/ShaderGraph.hlsl";
                var compiled = ShaderGraphCompiler.Compile(graph, final ? null : node.id, port, effect);
                using var pending = new ShaderProgramRuntime.CompilationRequest(graph, compiled, ShaderGraphCompiler.CodeFingerprint(graph),
                    sourcePath, synchronous: true, effectContext: effect, lightingVariant: document.LightingVariant);
                Require(pending.TryComplete(out var program), "Node shader compilation did not finish.", "preview_compile_failed");
                using (program)
                {
                    float scale = (float)Mathf.Max(document.width, document.height) / size;
                    var context = new LayerRenderContext(document, null, size, size, scale, applyTransform: false, applyFx: false,
                        transformFxCoordinates: effect && !layer.IsGroup).WithShaderGraphPreviewTime(time);
                    if (effect) effectInput = document.RenderShaderFXInput(layer, fxIndex, size, size, scale, time);
                    target = ProfiledRenderTexture.GetTemporary(size, size, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
                    target.filterMode = FilterMode.Bilinear;
                    target.wrapMode = TextureWrapMode.Clamp;
                    program.RenderGraphNodePreview(graph, layer, effect, effectInput, target, context);
                    image = HdrUtility.ReadLinear(target);
                }
                if (channel != "rgba")
                {
                    int component = channel == "r" ? 0 : channel == "g" ? 1 : channel == "b" ? 2 : 3;
                    var pixels = image.GetPixels();
                    for (int i = 0; i < pixels.Length; i++)
                    {
                        float value = pixels[i][component];
                        pixels[i] = new Color(value, value, value, 1);
                    }
                    image.SetPixels(pixels);
                    image.Apply(false, false);
                }
                result["node"] = node.id;
                if (subGraphId != null) result["subGraphId"] = subGraphId;
                result["port"] = port;
                result["channel"] = channel;
                result["size"] = size;
                result["time"] = time;
                result["outputPath"] = WriteLivePng(image, Text(request, "outputPath",
                    "Temp/WhimTex/Agent/node-" + Guid.NewGuid().ToString("N") + ".png"));
            }
            finally
            {
                RenderTexture.active = previous;
                GL.sRGBWrite = srgb;
                if (target != null) ProfiledRenderTexture.ReleaseTemporary(target);
                if (effectInput != null) ProfiledRenderTexture.ReleaseTemporary(effectInput);
                if (image != null) Object.DestroyImmediate(image);
            }
        }
    }
}
