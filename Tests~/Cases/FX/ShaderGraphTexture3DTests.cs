using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using DCFApixels.WhimTex;
using UnityEditor;
using UnityEngine;
using WhimTex.Tests;
using Object = UnityEngine.Object;

public static class ShaderGraphTexture3DTests
{
    const BindingFlags Members = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
    static Type TypeOf(string name) => typeof(ShaderGraph).Assembly.GetType("DCFApixels.WhimTex." + name, true);
    static object Call(Type type, object target, string name, params object[] args)
        => type.GetMethods(Members).Single(m => m.Name == name && m.GetParameters().Length == args.Length).Invoke(target, args);

    public static string Run()
    {
        string referenceEvidence = null;
        var result = JsonUtility.FromJson<TestResult>(TestContext.Run("Texture3D interpolation, edges and document reference",
            t => referenceEvidence = Check(t)));
        if (result.status == "passed") result.message += ". " + referenceEvidence;
        return result.ToJson();
    }

    static string Check(TestContext t)
    {
        t.True(SystemInfo.supports3DTextures, "3D textures supported");
        var graph = new ShaderGraph();
        ShaderGraphNode Add(ShaderGraphNodeKind kind)
        {
            var node = (ShaderGraphNode)Call(TypeOf("ShaderGraphNodes"), null, "Create", kind, Vector2.zero);
            graph.nodes.Add(node);
            return node;
        }
        var sampler = Add(ShaderGraphNodeKind.SampleTexture3D);
        var output = Add(ShaderGraphNodeKind.Output);
        var outputEdge = new ShaderGraphEdge { outputNode = sampler.id, outputPort = "Out", inputNode = output.id, inputPort = "RGBA" };
        graph.edges.Add(outputEdge);
        var textureInput = new ShaderGraphInput { port = "Texture", type = ShaderGraphValueType.Texture3D };
        sampler.inputs.Add(textureInput);
        var resource = new ShaderParameter { name = "_Volume", type = ShaderParameterType.Texture3D };
        textureInput.resource = resource;
        var uvw = new ShaderGraphInput { port = "UVW", type = ShaderGraphValueType.Float3, source = ShaderGraphInputSource.UVX };
        sampler.inputs.Add(uvw);

        var document = ScriptableObject.CreateInstance<WhimTexDocument>();
        document.hideFlags = HideFlags.HideAndDontSave;
        document.width = document.height = 2;
        Layer layer = new ShaderLayerBehaviour { mode = ShaderProgramMode.Graph, draftGraph = graph };
        Call(typeof(Layer), layer, "AssignNewId");
        document.layers.Add(layer);
        var volume = new Texture3D(2, 2, 2, TextureFormat.RGBAFloat, false) { hideFlags = HideFlags.HideAndDontSave };
        var target = new RenderTexture(2, 2, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear) { hideFlags = HideFlags.HideAndDontSave };
        var pixels = new Texture2D(2, 2, TextureFormat.RGBAFloat, false, true) { hideFlags = HideFlags.HideAndDontSave };
        var active = RenderTexture.active;
        bool srgb = GL.sRGBWrite;
        try
        {
            var voxels = new[]
            {
                new Color(1, 0, 0, .25f), new Color(0, 1, 0, .75f),
                new Color(.5f, .75f, 0, .25f), new Color(.25f, .5f, .5f, .75f),
                new Color(0, 0, 1, .75f), new Color(1, 1, 0, .25f),
                new Color(0, .25f, .5f, .75f), new Color(.75f, .25f, 1, .25f)
            };
            volume.SetPixels(voxels);
            volume.Apply(false);
            resource.texture3DValue = volume;
            t.True(target.Create(), "Render target allocation");
            var context = Activator.CreateInstance(TypeOf("LayerRenderContext"), new object[] { document, null, 2, 2, 1f, false, false, false });
            var runtimeType = TypeOf("ShaderProgramRuntime");

            IDisposable Compile()
            {
                graph.Validate();
                var runtime = (IDisposable)Call(runtimeType, null, "Create", graph, null, "Out", false);
                var diagnostics = (IEnumerable)runtimeType.GetProperty("DiagnosticMessages", Members).GetValue(runtime);
                var messages = diagnostics.Cast<object>().Where(d => d.GetType().GetField("Severity", Members).GetValue(d).ToString() is "Warning" or "Error");
                t.True(!messages.Any(), "Native shader diagnostics: " + string.Join(", ", messages));
                return runtime;
            }
            void Render(IDisposable runtime, Color expected, string label, int x = 0, int y = 0)
            {
                Call(runtimeType, runtime, "Bind", graph, context, null, true, false);
                Call(runtimeType, runtime, "PrepareCoordinates", layer, context);
                GL.sRGBWrite = false;
                Call(runtimeType, runtime, "Render", Texture2D.blackTexture, target, context);
                RenderTexture.active = target;
                pixels.ReadPixels(new Rect(0, 0, 2, 2), 0, 0);
                Color actual = pixels.GetPixel(x, y);
                for (int channel = 0; channel < 4; channel++)
                    t.Near(expected[channel], actual[channel], .002, label + " channel " + channel);
            }

            t.Equal(ShaderGraphFilter.Bilinear, sampler.filter, "Trilinear is the default");
            using (var runtime = Compile())
            {
                foreach (float depth in new[] { .25f, .375f, .5f, .625f, .75f })
                {
                    uvw.value = new Vector4(0, 0, depth, 0);
                    Render(runtime, Color.Lerp(voxels[0], voxels[4], (depth - .25f) * 2), "Z=" + depth);
                }
                Render(runtime, voxels[5], "Implicit UV uses the right texel at the same Z", x: 1);
                resource.texture3DValue = null;
                Render(runtime, Color.clear, "Empty Texture3D returns transparent black");
                resource.texture3DValue = volume;
            }

            uvw.source = ShaderGraphInputSource.Value;
            uvw.value = new Vector4(.5f, .5f, .5f, 0);
            Color average = Color.clear;
            foreach (var voxel in voxels) average += voxel * .125f;
            using (var runtime = Compile()) Render(runtime, average, "Trilinear interpolates all 8 voxels");
            sampler.filter = ShaderGraphFilter.Point;
            uvw.value = new Vector4(.25f, .25f, -.25f, 0);
            foreach (var (wrap, expected) in new[]
            {
                (ShaderGraphWrap.Clamp, voxels[0]), (ShaderGraphWrap.Repeat, voxels[4]),
                (ShaderGraphWrap.Mirror, voxels[0]), (ShaderGraphWrap.Transparent, Color.clear)
            })
            {
                sampler.wrap = wrap;
                using var runtime = Compile();
                Render(runtime, expected, wrap + " on Z");
            }
            sampler.wrap = ShaderGraphWrap.Transparent;
            sampler.filter = ShaderGraphFilter.Bilinear;
            uvw.value = new Vector4(.25f, .25f, 0, 0);
            using (var runtime = Compile()) Render(runtime, voxels[0] * .5f, "Transparent blends the edge tap independently");

            var parameter = Add(ShaderGraphNodeKind.Parameter);
            parameter.parameterId = resource.id;
            graph.parameters.Add(resource);
            graph.edges.Add(new ShaderGraphEdge { outputNode = parameter.id, outputPort = "Out", inputNode = sampler.id, inputPort = "Texture" });
            textureInput.resource = null;
            uvw.value = new Vector4(.25f, .25f, .5f, 0);
            using (var runtime = Compile()) Render(runtime, Color.Lerp(voxels[0], voxels[4], .5f), "Connected Texture3D parameter");
            const string channels = "RGBA";
            for (int lane = 0; lane < channels.Length; lane++)
            {
                outputEdge.outputPort = channels[lane].ToString();
                float expected = (voxels[0][lane] + voxels[4][lane]) * .5f;
                using var runtime = Compile();
                Render(runtime, new Color(expected, expected, expected, 1), outputEdge.outputPort + " output");
            }
            outputEdge.outputPort = "Out";

            Texture3D persisted = AssetDatabase.FindAssets("t:Texture3D")
                .Select(AssetDatabase.GUIDToAssetPath).Select(AssetDatabase.LoadAssetAtPath<Texture3D>)
                .FirstOrDefault(asset => asset != null);
            resource.texture3DValue = persisted;
            string guid;
            if (persisted != null)
                t.True(AssetDatabase.TryGetGUIDAndLocalFileIdentifier(persisted, out guid, out long _), "Existing volume has a project identity");
            else
            {
                guid = Guid.NewGuid().ToString("N");
                typeof(ShaderParameter).GetField("missingTexture3DAsset", Members).SetValue(resource,
                    $@"{{""$asset"":{{""guid"":""{guid}"",""path"":""Assets/UnresolvedVolume.asset"",""localId"":""11700000"",""type"":""UnityEngine.Texture3D""}}}}");
            }

            string Save(WhimTexDocument doc, WhimTexJsonWriteMode mode)
                => WhimTexDocumentJson.Write(doc, new WhimTexJsonWriteOptions { Mode = mode }).Json;
            void CheckReference(WhimTexDocument reopened, string format)
            {
                var reopenedGraph = ((ShaderLayerBehaviour)reopened.layers[0].Behaviour).draftGraph;
                var reopenedResource = reopenedGraph.FindParameter(resource.id);
                t.True(reopenedResource.type == ShaderParameterType.Texture3D && reopenedResource.texture3DValue == persisted, format + " volume binding");
                t.True(Save(reopened, WhimTexJsonWriteMode.Full).Contains(guid), format + " stores the asset GUID after reopening");
                var reopenedUVW = reopenedGraph.nodes.Single(node => node.id == sampler.id).FindInput("UVW");
                t.Equal(uvw.value, reopenedUVW.value, format + " saves UVW");
            }
            foreach (var mode in new[] { WhimTexJsonWriteMode.Full, WhimTexJsonWriteMode.Compact })
            {
                using var reopened = WhimTexDocumentJson.Read(Save(document, mode), prepareEffects: false);
                CheckReference(reopened.Document, mode.ToString());
            }
            var serializer = TypeOf("WhimTexDocumentSerializer");
            using var container = new WhimTexDocumentContainer();
            byte[] bytes = (byte[])Call(serializer, null, "Serialize", document, container);
            var stored = Call(serializer, null, "Deserialize", bytes, container, typeof(WhimTexDocument), null, false);
            var decoded = (WhimTexDocument)stored.GetType().GetProperty("Model", Members).GetValue(stored);
            try { CheckReference(decoded, "Native document payload"); }
            finally { Object.DestroyImmediate(decoded); }
            return persisted != null ? "Reopened with project asset " + AssetDatabase.GetAssetPath(persisted)
                : "Preserved an unresolved Texture3D reference; no existing Texture3D project asset was found.";
        }
        finally
        {
            RenderTexture.active = active;
            GL.sRGBWrite = srgb;
            target.Release();
            Object.DestroyImmediate(pixels);
            Object.DestroyImmediate(target);
            Object.DestroyImmediate(volume);
            Object.DestroyImmediate(document);
        }
    }
}
