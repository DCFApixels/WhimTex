using System;
using System.Linq;
using System.Reflection;
using DCFApixels.WhimTex;
using UnityEditor;
using UnityEngine;
using WhimTex.Tests;

public static class ShaderGraphFeedbackTests
{
    const BindingFlags Flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
    static Type Find(string name) => typeof(ShaderGraph).Assembly.GetType("DCFApixels.WhimTex." + name, true);
    static object Call(object target, string name, params object[] args) => (target as Type ?? target.GetType())
        .GetMethods(Flags).Single(m => m.Name == name && m.GetParameters().Length == args.Length)
        .Invoke(target is Type ? null : target, args);
    static object Property(object target, string name) => target.GetType().GetProperty(name, Flags).GetValue(target);

    public static string Run() => TestContext.Run("Feedback Buffer native steps, frame-rate invariance, playback and baking", test =>
    {
        const int size = 8;
        var document = ScriptableObject.CreateInstance<WhimTexDocument>();
        document.hideFlags = HideFlags.HideAndDontSave;
        document.width = document.height = size;
        var shader = new ShaderLayerBehaviour { mode = ShaderProgramMode.Graph, colorRange = LayerColorRange.HDR };
        document.layers.Add(shader);
        Call(document, "NormalizeModel");
        var graph = shader.draftGraph;
        var previous = RenderTexture.active;
        var readback = new Texture2D(size, size, TextureFormat.RGBAFloat, false, true);
        Texture2D baked = null;
        try
        {
            ShaderGraphNode Node(ShaderGraphNodeKind kind)
            {
                var node = (ShaderGraphNode)Call(Find("ShaderGraphNodes"), "Create", kind, Vector2.zero);
                graph.nodes.Add(node);
                return node;
            }
            void Edge(ShaderGraphNode from, string port, ShaderGraphNode to, string input) => graph.edges.Add(new ShaderGraphEdge
                { outputNode = from.id, outputPort = port, inputNode = to.id, inputPort = input });

            var output = graph.nodes.Single(n => n.kind == ShaderGraphNodeKind.Output);
            graph.edges.Clear();
            var feedback = Node(ShaderGraphNodeKind.FeedbackBuffer);
            feedback.bufferSize = new Vector2Int(size, size);
            var decay = Node(ShaderGraphNodeKind.Multiply);
            var time = Node(ShaderGraphNodeKind.Time);
            var uv = Node(ShaderGraphNodeKind.UV);
            var split = Node(ShaderGraphNodeKind.Split);
            var newPaint = Node(ShaderGraphNodeKind.Combine);
            var add = Node(ShaderGraphNodeKind.Add);
            feedback.FindInput("Initial").value = new Vector4(.25f, .5f, .125f, 1f);
            decay.FindInput("B").value = Vector4.one * .97f;
            newPaint.FindInput("W").value = Vector4.one * .03f;
            Edge(feedback, "Previous", decay, "A");
            Edge(time, "Out", newPaint, "X");
            Edge(uv, "Out", split, "In");
            Edge(split, "X", newPaint, "Y");
            Edge(decay, "Out", add, "A");
            Edge(newPaint, "Out", add, "B");
            Edge(add, "Out", feedback, "Next");
            Edge(feedback, "Out", output, "RGBA");
            bool compiled = (bool)Call(shader, "CompileGraph", document);
            test.True(compiled, "The temporal connection compiles as a Shader layer: " + Property(Property(shader, "CompilationStatus"), "Diagnostics"));
            var runtime = Property(shader, "FeedbackRuntime");

            void Draw(double seconds, bool live = true, Action<RenderTexture> capture = null)
            {
                using var evaluation = live ? (IDisposable)Call(document, "EvaluateAtTime", seconds) : null;
                var context = Activator.CreateInstance(Find("LayerRenderContext"), new object[] { document, null, size, size, 1f, false, false, false });
                var rendered = (RenderTexture)Call(shader, "Render", context);
                try { capture?.Invoke(rendered); }
                finally { if (rendered != null) Call(Find("ProfiledRenderTexture"), "ReleaseTemporary", rendered); }
            }
            RenderTexture Current(double time) => (RenderTexture)Call(runtime, "GetFeedbackImage", feedback.id, time);
            Color[] Read(RenderTexture image)
            {
                test.True(image != null, "The requested simulation step is complete");
                RenderTexture.active = image;
                readback.ReadPixels(new Rect(0, 0, size, size), 0, 0);
                RenderTexture.active = previous;
                return readback.GetPixels();
            }
            void Compare(Color[] expected, Color[] actual, string description, double tolerance = 0)
            {
                for (int i = 0; i < expected.Length; ++i)
                    for (int channel = 0; channel < 4; ++channel)
                        test.Near(expected[i][channel], actual[i][channel], tolerance, description);
            }

            Draw(0);
            test.Near(.25f, Read(Current(0))[0].r, 1e-6, "Initial pass at time zero");
            Call(document, "AdvanceFeedbackStep");
            test.Near(1d / 30, document.PreviewTime, 1e-12, "Manual step advances 1/30 second");
            Draw(document.PreviewTime);
            test.Near(.25f * .97f + 1f / 30, Read(Current(document.PreviewTime))[0].r, 1e-6, "One recurrence with step Time");
            document.SetPlayback(true);
            test.True(document.IsPlaying, "Play starts document playback");
            document.SetPlayback(false);
            test.True(!document.IsPlaying, "Pause stops document playback");

            Color[] reference = null;
            foreach (int fps in new[] { 15, 30, 60 })
            {
                Call(document, "ResetPlayback");
                for (int frame = 0; frame <= fps; frame++) Draw((double)frame / fps);
                var actual = Read(Current(1));
                if (reference == null) reference = actual;
                else Compare(reference, actual, $"All RGBA pixels agree at {fps} FPS");
            }
            float expectedRed = .25f;
            for (int step = 1; step <= 30; step++) expectedRed = .97f * expectedRed + step / 30f;
            test.Near(expectedRed, reference[0].r, .0001, "All thirty updates used their own Time");
            test.True(reference[0].g < reference[size - 1].g, "Previous preserves spatial data for each texel");
            int draws = (int)Property(runtime, "BufferDrawCount");
            Draw(1, capture: rendered => Compare(reference, Read(rendered), "The RGBAHalf layer result samples the committed image", .016));
            test.Equal(draws, (int)Property(runtime, "BufferDrawCount"), "Redraw at the same time doesn't advance feedback");
            Draw(0, live: false);
            Compare(reference, Read(Current(1)), "Time-zero document render preserves live history");
            Draw(.5);
            Draw(1); Draw(1); Draw(1);
            Compare(reference, Read(Current(1)), "Backward seek and replay reach the same image");

            using (var reopened = WhimTexDocumentJson.Read(WhimTexDocumentJson.Write(document).Json, prepareEffects: false))
            {
                var savedGraph = ((ShaderLayerBehaviour)reopened.Document.layers[0].Behaviour).draftGraph;
                test.Equal(ShaderGraphNodeKind.FeedbackBuffer, savedGraph.FindNode(feedback.id).kind, "Feedback Buffer roundtrips through authoring JSON");
                test.True(savedGraph.edges.Any(e => e.outputNode == feedback.id && e.outputPort == "Previous"), "Temporal edge survives reopening");
            }

            Call(document, "BakeFeedbackLayer", shader.Owner, Current(1));
            test.Equal(2, document.layers.Count, "Baking adds a sibling and retains the live shader");
            var drawing = (DrawingLayerBehaviour)document.layers[0].Behaviour;
            baked = (Texture2D)Property(drawing, "StoredTexture");
            test.Near(reference[0].r, baked.GetPixel(0, 0).r, .005, "Baked HDR pixels match the chosen simulation state");
            Undo.PerformUndo();
            test.Equal(1, document.layers.Count, "Native Undo removes the baked layer");
            Undo.PerformRedo();
            test.Equal(2, document.layers.Count, "Native Redo restores the baked layer");
            baked = (Texture2D)Property(document.layers[0].Behaviour, "StoredTexture");
        }
        finally
        {
            RenderTexture.active = previous;
            Undo.ClearUndo(document);
            if (baked != null) Undo.ClearUndo(baked);
            UnityEngine.Object.DestroyImmediate(document);
            if (baked != null) UnityEngine.Object.DestroyImmediate(baked);
            UnityEngine.Object.DestroyImmediate(readback);
        }
    });
}
