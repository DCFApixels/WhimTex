using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using DCFApixels.WhimTex;
using UnityEngine;
using WhimTex.Tests;
using Object = UnityEngine.Object;

public static class ShaderGraphTextureArrayTests
{
    const BindingFlags Members = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
    static Type TypeOf(string name) => typeof(ShaderGraph).Assembly.GetType("DCFApixels.WhimTex." + name, true);
    static object Call(Type type, object target, string name, params object[] args) =>
        type.GetMethods(Members).Single(m => m.Name == name && m.GetParameters().Length == args.Length).Invoke(target, args);

    public static string Run() => TestContext.Run("Texture2DArray selection, filtering and reference roundtrip", t =>
    {
        t.True(SystemInfo.supports2DArrayTextures, "Texture arrays supported");
        var graph = new ShaderGraph();
        ShaderGraphNode Add(ShaderGraphNodeKind kind)
        {
            var node = (ShaderGraphNode)Call(TypeOf("ShaderGraphNodes"), null, "Create", kind, Vector2.zero);
            graph.nodes.Add(node);
            return node;
        }
        void Link(ShaderGraphNode from, ShaderGraphNode to, string port) =>
            graph.edges.Add(new ShaderGraphEdge { outputNode = from.id, outputPort = "Out", inputNode = to.id, inputPort = port });
        var sampler = Add(ShaderGraphNodeKind.SampleTexture2DArray);
        var output = Add(ShaderGraphNodeKind.Output);
        var resource = new ShaderParameter { type = ShaderParameterType.Texture2DArray, name = "_Slices" };
        sampler.inputs.Add(new ShaderGraphInput { port = "Texture", type = ShaderGraphValueType.Texture2DArray, resource = resource });
        sampler.inputs.Add(new ShaderGraphInput { port = "UV", type = ShaderGraphValueType.Float2, value = new Vector4(.5f, .5f, 0, 0) });
        var index = sampler.FindInput("Index");
        Link(sampler, output, "RGBA");
        var document = ScriptableObject.CreateInstance<WhimTexDocument>();
        document.hideFlags = HideFlags.HideAndDontSave;
        document.width = document.height = 4;
        Layer layer = new ShaderLayerBehaviour { mode = ShaderProgramMode.Graph, draftGraph = graph };
        Call(typeof(Layer), layer, "AssignNewId");
        document.layers.Add(layer);
        var array = new Texture2DArray(2, 2, 2, TextureFormat.RGBA32, false, true) { hideFlags = HideFlags.HideAndDontSave };
        var target = new RenderTexture(4, 4, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear) { hideFlags = HideFlags.HideAndDontSave };
        var readback = new Texture2D(4, 4, TextureFormat.RGBAFloat, false, true) { hideFlags = HideFlags.HideAndDontSave };
        var previous = RenderTexture.active;
        bool srgb = GL.sRGBWrite;
        try
        {
            var blue = new Color(0, 0, 1, 0);
            array.SetPixels(new[] { Color.red, Color.green, Color.red, Color.green }, 0);
            array.SetPixels(new[] { blue, blue, blue, blue }, 1);
            array.Apply();
            t.True(target.Create(), "Render target allocation");
            var context = Activator.CreateInstance(TypeOf("LayerRenderContext"), new object[] { document, null, 4, 4, 1f, false, false, false });
            var runtimeType = TypeOf("ShaderProgramRuntime");
            void Render(IDisposable runtime, Color expected, string label)
            {
                Call(runtimeType, runtime, "Bind", graph, context, null, true, false);
                Call(runtimeType, runtime, "PrepareCoordinates", layer, context);
                GL.sRGBWrite = false;
                Call(runtimeType, runtime, "Render", Texture2D.blackTexture, target, context);
                RenderTexture.active = target;
                readback.ReadPixels(new Rect(0, 0, 4, 4), 0, 0);
                Color actual = readback.GetPixel(2, 2);
                for (int channel = 0; channel < 4; channel++) t.Near(expected[channel], actual[channel], .002, label + " channel " + channel);
            }
            IDisposable Compile()
            {
                graph.Validate();
                var runtime = (IDisposable)Call(runtimeType, null, "Create", graph, null, "Out", false);
                var diagnostics = (IEnumerable)runtimeType.GetProperty("DiagnosticMessages", Members).GetValue(runtime);
                t.True(!diagnostics.Cast<object>().Any(d => d.GetType().GetField("Severity", Members).GetValue(d).ToString() is "Warning" or "Error"),
                    "Native shader has no warnings or errors");
                return runtime;
            }
            resource.textureArrayValue = array;
            using (var runtime = Compile())
            {
                index.value = new Vector4(-1, 0, 0, 0);
                Render(runtime, new Color(.5f, .5f, 0, 1), "Low index clamps and bilinear stays in first slice");
                index.value = new Vector4(.5f, 0, 0, 0);
                Render(runtime, blue, "Half index selects the next slice");
                index.value = new Vector4(99, 0, 0, 0);
                Render(runtime, blue, "High index clamps to final slice");
                resource.textureArrayValue = null;
                Render(runtime, Color.clear, "Clearing assignment produces transparent black without recompiling");
            }

            var parameter = Add(ShaderGraphNodeKind.Parameter);
            parameter.parameterId = resource.id;
            graph.parameters.Add(resource);
            Link(parameter, sampler, "Texture");
            sampler.FindInput("Texture").resource = null;
            resource.textureArrayValue = array;
            using (var runtime = Compile()) Render(runtime, blue, "Connected array parameter");

            resource.textureArrayValue = null;
            string guid = Guid.NewGuid().ToString("N");
            string identity = $@"{{""$asset"":{{""guid"":""{guid}"",""path"":""Assets/UnresolvedTextureArray.asset"",
                ""localId"":""2800000"",""type"":""UnityEngine.Texture2DArray""}}}}";
            typeof(ShaderParameter).GetField("missingTextureArrayAsset", Members).SetValue(resource, identity);
            string Save(WhimTexDocument doc) => WhimTexDocumentJson.Write(doc, new WhimTexJsonWriteOptions { Mode = WhimTexJsonWriteMode.Full }).Json;
            using var reopened = WhimTexDocumentJson.Read(Save(document), prepareEffects: false);
            var parsed = ((ShaderLayerBehaviour)reopened.Document.layers[0].Behaviour).draftGraph;
            t.True(parsed.FindParameter(resource.id).textureArrayValue == null, "Missing asset remains null in memory");
            t.True(Save(reopened.Document).Contains(guid), "Missing array asset identity survives JSON reopening");

            var serializer = TypeOf("WhimTexDocumentSerializer");
            using var container = new WhimTexDocumentContainer();
            byte[] bytes = (byte[])Call(serializer, null, "Serialize", document, container);
            var stored = Call(serializer, null, "Deserialize", bytes, container, typeof(WhimTexDocument), null, false);
            var storedDocument = (WhimTexDocument)stored.GetType().GetProperty("Model", Members).GetValue(stored);
            try { t.True(Save(storedDocument).Contains(guid), "Missing array asset identity survives typed document reopening"); }
            finally { Object.DestroyImmediate(storedDocument); }
        }
        finally
        {
            GL.sRGBWrite = srgb;
            RenderTexture.active = previous;
            Object.DestroyImmediate(readback);
            target.Release();
            Object.DestroyImmediate(target);
            Object.DestroyImmediate(array);
            Object.DestroyImmediate(document);
        }
    });
}
