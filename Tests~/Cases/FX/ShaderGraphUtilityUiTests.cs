using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using DCFApixels.WhimTex;
using UnityEditor;
using UnityEditor.Experimental.GraphView;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

public static class ShaderGraphUtilityUiTests
{
    const BindingFlags F = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
    static Type T(string name) => typeof(ShaderGraph).Assembly.GetType("DCFApixels.WhimTex." + name, true);
    static object Get(object o, string name) => o.GetType().GetField(name, F).GetValue(o);
    static void Set(object o, string name, object value) => o.GetType().GetField(name, F).SetValue(o, value);
    static object Call(object o, string name, params object[] args) => o.GetType().GetMethods(F).Single(m => m.Name == name && m.GetParameters().Length == args.Length).Invoke(o, args);
    public static async Task<object> Run()
    {
        System.IO.Directory.CreateDirectory("Temp/WhimTex/UtilityNodes");
        ShaderGraphWindow window = null; WhimTexDocument document = null;
        int checks = 0;
        void Check(bool pass, string label) { checks++; if (!pass) throw new Exception(label); }
        try
        {
            document = ScriptableObject.CreateInstance<WhimTexDocument>(); document.hideFlags = HideFlags.HideAndDontSave;
            document.width = document.height = 16;
            var shader = new ShaderLayerBehaviour(); document.layers.Add(shader); Call(document, "NormalizeModel");
            var graph = shader.draftGraph;
            var kinds = new[] { ShaderGraphNodeKind.Switch, ShaderGraphNodeKind.Append, ShaderGraphNodeKind.NormalUnpack, ShaderGraphNodeKind.Shape };
            var testNodes = kinds.Select((kind, i) => (ShaderGraphNode)T("ShaderGraphNodes").GetMethod("Create", F).Invoke(null, new object[] { kind, new Vector2(50 + i * 270, 80) })).ToArray();
            foreach (var n in testNodes) { n.previewExpanded = false; graph.nodes.Add(n); }
            testNodes[3].option = 7;
            var uv = (ShaderGraphNode)T("ShaderGraphNodes").GetMethod("Create", F).Invoke(null, new object[] { ShaderGraphNodeKind.UV, new Vector2(30, 430) });
            uv.previewExpanded = false; graph.nodes.Add(uv);
            graph.edges.Add(new ShaderGraphEdge { outputNode = uv.id, inputNode = testNodes[1].id, inputPort = "A" });
            graph.edges.Add(new ShaderGraphEdge { outputNode = uv.id, inputNode = testNodes[0].id, inputPort = "A" });
            window = ScriptableObject.CreateInstance<ShaderGraphWindow>();
            window.titleContent = new GUIContent("Utility Nodes Check");
            Set(window, "document", document); Set(window, "layerId", document.layers[0].Id);
            window.ShowUtility(); window.position = new Rect(40, 80, 1480, 760); window.CreateGUI();
            await Task.Delay(400);
            var canvas = (GraphView)Get(window, "canvas");
            canvas.UpdateViewTransform(new Vector3(250, 10, 0), Vector3.one);
            Node View(ShaderGraphNode n) => canvas.nodes.First(v => v.viewDataKey == n.id);
            var switchView = View(testNodes[0]);
            Check(switchView.Query<Port>().ToList().Any(p => p.portName == "A(2)"), "Switch case label and inferred width");
            Check(View(testNodes[1]).Query<Port>().ToList().Any(p => p.direction == Direction.Output && p.portName == "Out(3)"), "Append Float2 plus Float becomes Float3");
            var floor = switchView.Query<Toggle>().ToList().Single(t => t.label == "Floor Predicate");
            floor.value = false; await Task.Delay(120);
            Check(!graph.FindNode(testNodes[0].id).floorPredicate, "Floor toggle updates model");
            var condition = View(testNodes[0]).Q(className: "whimtex-shader-switch-case").Q<DropdownField>();
            condition.value = ">";
            await Task.Delay(120);
            Check(graph.FindNode(testNodes[0].id).switchCases[0].comparison == ShaderGraphComparison.Greater, "Condition updates case");
            var threshold = View(testNodes[0]).Q(className: "whimtex-shader-switch-case").Q<FloatField>();
            threshold.value = .25f; await Task.Delay(120);
            Check(graph.FindNode(testNodes[0].id).switchCases[0].threshold == .25f, "Threshold updates case");
            Call(window, "Edit", "Add test case", (Action<ShaderGraph>)(g => g.FindNode(testNodes[0].id).switchCases.Add(new ShaderGraphSwitchCase { port = "Third", threshold = 2 })), true, true, false);
            await Task.Delay(120);
            Check(View(testNodes[0]).Query<Port>().ToList().Any(p => p.portName.StartsWith("C(")), "Added case has readable label");
            var switchNode = graph.FindNode(testNodes[0].id);
            T("ShaderGraphNodes").GetMethod("RemoveSwitchCase", F).Invoke(null, new object[] { graph, switchNode, 1 });
            Check(graph.edges.Any(e => e.inputNode == switchNode.id && e.inputPort == "A"), "Removal keeps other case connection");
            Check(switchNode.switchCases[1].port == "Third", "Removal keeps stable port identity");
            window.CreateGUI(); await Task.Delay(180); canvas = (GraphView)Get(window, "canvas");
            canvas.UpdateViewTransform(new Vector3(250, 10, 0), Vector3.one);
            await Task.Delay(120);
            using (var layoutCancel = new CancellationTokenSource(6000))
                await WhimTex.Tests.UnityA.UnityACapture.Capture(window, "Temp/WhimTex/UtilityNodes/layout-before.png", layoutCancel.Token);
            foreach (var row in View(testNodes[0]).Query(className: "whimtex-shader-switch-case").ToList())
            {
                var e = row.Q<DropdownField>(); var f = row.Q<FloatField>();
                Check(float.IsFinite(row.worldBound.width) && row.worldBound.width > 0, "Finite case row");
                Check(e.worldBound.xMax <= f.worldBound.xMin + 1, "Condition does not overlap value");
                Check(f.worldBound.xMax <= row.worldBound.xMax + 1 && f.worldBound.width >= 30, $"Threshold remains visible: row={row.worldBound}, enum={e.worldBound}, value={f.worldBound}");
                float labelWidth = e.labelElement.MeasureTextSize(e.label, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x;
                Check(e.labelElement.worldBound.width >= labelWidth - .5f, "Case label remains fully visible");
            }
            var mode = View(testNodes[2]).Query<DropdownField>().ToList().First(f => f.choices.Contains("Tangent"));
            mode.value = "Object"; await Task.Delay(120);
            Check(graph.FindNode(testNodes[2].id).option == 1, "Unpack mode updates");
            Check(View(testNodes[3]).Query<Port>().ToList().Any(p => p.portName.StartsWith("Roundness(")), "Rounded polygon port");
            var shape = View(testNodes[3]).Query<DropdownField>().ToList().Single(f => f.label == "Shape");
            Check(shape.choices.SequenceEqual(new[] { "Ellipse", "Rectangle", "Rounded Rectangle", "Polygon",
                "Rounded Polygon", "Star", "Rounded Star", "Capsule", "Line Segment" }), "Adjacent rounded modes");
            shape.value = "Rounded Star"; await Task.Delay(120);
            Check(graph.FindNode(testNodes[3].id).option == 8, "Rounded Star maps to its stable option");
            Check(View(testNodes[3]).Query<Port>().ToList().Any(p => p.portName.StartsWith("InnerRadius(")), "Rounded Star inner radius port");
            Check(View(testNodes[3]).Query<Port>().ToList().Any(p => p.portName.StartsWith("Roundness(")), "Rounded Star roundness port");
            Undo.PerformUndo(); await Task.Delay(160);
            Check(((ShaderLayerBehaviour)document.layers[0].Behaviour).draftGraph.FindNode(testNodes[3].id).option == 7, "Rounded Star mode Undo");
            Undo.PerformRedo(); await Task.Delay(160);
            Check(((ShaderLayerBehaviour)document.layers[0].Behaviour).draftGraph.FindNode(testNodes[3].id).option == 8, "Rounded Star mode Redo");
            using var cancel = new CancellationTokenSource(6000);
            await WhimTex.Tests.UnityA.UnityACapture.Capture(window, "Temp/WhimTex/UtilityNodes/layout.png", cancel.Token);
            return new { status = "passed", checks, failures = Array.Empty<string>(),
                message = "Utility controls, Shape menu order, Rounded Star ports and mode Undo/Redo." };
        }
        finally
        {
            if (window != null) window.Close();
            if (document != null) { Undo.ClearUndo(document); UnityEngine.Object.DestroyImmediate(document); }
        }
    }
    public static async Task<object> RunConnectionBranch()
    {
        ShaderGraphWindow window = null;
        WhimTexDocument document = null;
        int checks = 0;
        void Check(bool condition, string message)
        {
            checks++;
            if (!condition) throw new InvalidOperationException(message);
        }
        try
        {
            document = ScriptableObject.CreateInstance<WhimTexDocument>();
            document.hideFlags = HideFlags.HideAndDontSave;
            document.width = document.height = 16;
            document.layers.Add(new ShaderLayerBehaviour());
            Call(document, "NormalizeModel");
            window = ScriptableObject.CreateInstance<ShaderGraphWindow>();
            window.titleContent = new GUIContent("Connection Branch Check");
            Set(window, "document", document); Set(window, "layerId", document.layers[0].Id);
            window.ShowUtility(); window.CreateGUI();
            var sub = new ShaderGraphSubGraph();
            var pin = new ShaderGraphInterfacePort { name = "Mask" };
            var branch = (ShaderGraphNode)T("ShaderGraphNodes").GetMethod("Create", F).Invoke(null,
                new object[] { ShaderGraphNodeKind.BranchOnInputConnection, new Vector2(100, 100) });
            branch.previewExpanded = false;
            sub.inputs.Add(pin); sub.outputs.Add(new ShaderGraphInterfacePort());
            sub.nodes.Add(branch); sub.nodes.Add(new ShaderGraphNode { kind = ShaderGraphNodeKind.SubGraphOutput });
            Call(window, "Edit", "Add test Sub Graph", (Action<ShaderGraph>)(g => g.subGraphs.Add(sub)), true, true, false);
            bool HasBranchEntry() => ((System.Collections.Generic.List<SearchTreeEntry>)typeof(ShaderGraphWindow)
                .GetMethod("CreateNodeSearchTree", BindingFlags.NonPublic | BindingFlags.Static)
                .Invoke(null, new[] { typeof(ShaderGraphWindow).GetProperty("Graph", F).GetValue(window), (object)false, true, null }))
                .Any(e => e.userData is ShaderGraphNodeKind kind && kind == ShaderGraphNodeKind.BranchOnInputConnection);
            Check(!HasBranchEntry(), "Branch is absent from root Create Node");
            Call(window, "OpenSubGraph", sub.id); await Task.Delay(180);
            var canvas = (GraphView)Get(window, "canvas");
            Check(HasBranchEntry(), "Branch is available inside a Sub Graph with SVM Nodes Only on");
            var view = canvas.nodes.First(n => n.viewDataKey == branch.id);
            var selector = view.Query<DropdownField>().ToList().Single(f => f.label == "Input");
            Check(selector.formatListItemCallback(pin.id) == "Mask", "Selector displays the interface label");
            selector.value = pin.id; await Task.Delay(120);
            Check(((ShaderLayerBehaviour)document.layers[0].Behaviour).draftGraph.FindSubGraph(sub.id).nodes
                .Find(n => n.id == branch.id).parameterId == pin.id, "Selector stores the stable interface ID");

            return new { status = "passed", checks, failures = Array.Empty<string>(),
                message = "Branch On Input Connection scope, SVM catalog and stable input picker." };
        }
        catch (Exception error)
        {
            return new { status = "failed", checks, failures = new[] { error.ToString() }, message = "Connection branch UI" };
        }
        finally
        {
            if (window != null) window.Close();
            if (document != null) { Undo.ClearUndo(document); UnityEngine.Object.DestroyImmediate(document); }
        }
    }

    public static async Task<object> RunDropdown()
    {
        ShaderGraphWindow window = null;
        WhimTexDocument document = null, reopenedFile = null;
        Texture2D readback = null, composite = null;
        string savedPath = null;
        var previousWindow = EditorWindow.focusedWindow;
        int checks = 0;
        void Check(bool condition, string message)
        {
            checks++;
            if (!condition) throw new InvalidOperationException(message);
        }
        try
        {
            document = ScriptableObject.CreateInstance<WhimTexDocument>();
            document.hideFlags = HideFlags.HideAndDontSave;
            document.width = document.height = 32;
            var shader = new ShaderLayerBehaviour { mode = ShaderProgramMode.Graph };
            document.layers.Add(shader); Call(document, "NormalizeModel");
            var graph = shader.draftGraph;
            var definition = new ShaderGraphSubGraph { name = "Tint" };
            var output = new ShaderGraphInterfacePort { name = "Tint" };
            var dropdown = new ShaderGraphNode { kind = ShaderGraphNodeKind.Dropdown, dropdownName = "Tint Mode", dropdownDefault = "low",
                dropdownOptions = new() { new() { id = "low", name = "Low" }, new() { id = "high", name = "High" } } };
            dropdown.inputs.Add(new ShaderGraphInput { port = "low", value = Vector4.one * .125f });
            dropdown.inputs.Add(new ShaderGraphInput { port = "high", value = Vector4.one * .625f });
            var terminal = new ShaderGraphNode { kind = ShaderGraphNodeKind.SubGraphOutput };
            definition.outputs.Add(output); definition.nodes.Add(dropdown); definition.nodes.Add(terminal);
            definition.edges.Add(new ShaderGraphEdge { outputNode = dropdown.id, inputNode = terminal.id, inputPort = output.id });
            graph.subGraphs.Add(definition);
            var first = new ShaderGraphNode { kind = ShaderGraphNodeKind.SubGraph, subGraphId = definition.id, position = new Vector2(90, 100) };
            var other = new ShaderGraphNode { kind = ShaderGraphNodeKind.SubGraph, subGraphId = definition.id, position = new Vector2(400, 100), previewExpanded = false };
            graph.nodes.Add(first); graph.nodes.Add(other); graph.edges.Clear();
            graph.edges.Add(new ShaderGraphEdge { outputNode = first.id, outputPort = output.id,
                inputNode = graph.nodes.Single(node => node.kind == ShaderGraphNodeKind.Output).id, inputPort = "RGBA" });

            window = ScriptableObject.CreateInstance<ShaderGraphWindow>();
            window.titleContent = new GUIContent("Sub Graph Dropdown Check");
            Set(window, "document", document); Set(window, "layerId", document.layers[0].Id);
            window.ShowUtility(); window.position = new Rect(40, 80, 1120, 700); window.CreateGUI();
            await Task.Delay(250);
            const string imageClass = "whimtex-shader-graph-node-preview-image";
            string fieldName = "subgraph-dropdown-" + dropdown.id;
            Node View(string id) => ((GraphView)Get(window, "canvas")).nodes.FirstOrDefault(node => node.viewDataKey == id);
            DropdownField Selector(string id) => View(id)?.Q<DropdownField>(fieldName);
            bool HasCatalogEntry() => ((System.Collections.Generic.List<SearchTreeEntry>)typeof(ShaderGraphWindow)
                .GetMethod("CreateNodeSearchTree", BindingFlags.NonPublic | BindingFlags.Static)
                .Invoke(null, new[] { typeof(ShaderGraphWindow).GetProperty("Graph", F).GetValue(window), (object)false, true, null }))
                .Any(entry => entry.userData is ShaderGraphNodeKind kind && kind == ShaderGraphNodeKind.Dropdown);
            Check(!HasCatalogEntry(), "Dropdown is absent from root Create Node");
            ((GraphView)Get(window, "canvas")).UpdateViewTransform(new Vector3(240, 25, 0), Vector3.one);
            var picker = Selector(first.id);
            Check(picker.label == "Tint Mode" && picker.choices.SequenceEqual(new[] { "", "low", "high" }), "Instance exposes named modes and inherited default");
            Check(picker.formatListItemCallback("high") == "High" && picker.formatListItemCallback("") == "Default (Low)", "Mode display names");
            readback = new Texture2D(1, 1, TextureFormat.RGBAFloat, false, true);
            async Task CheckPixel(float expected)
            {
                double deadline = EditorApplication.timeSinceStartup + 10;
                while (EditorApplication.timeSinceStartup < deadline)
                {
                    if (View(first.id)?.Q<Image>(className: imageClass)?.image is RenderTexture texture)
                    {
                        var previous = RenderTexture.active;
                        float result;
                        try
                        {
                            RenderTexture.active = texture;
                            readback.ReadPixels(new Rect(texture.width / 2, texture.height / 2, 1, 1), 0, 0);
                            result = readback.GetPixel(0, 0).r;
                        }
                        finally { RenderTexture.active = previous; }
                        if (Mathf.Abs(result - expected) < .001f) { Check(true, "Preview value"); return; }
                    }
                    await Task.Delay(40);
                }
                Check(false, "Instance preview did not reach " + expected);
            }
            await CheckPixel(.125f);
            Undo.IncrementCurrentGroup();
            Selector(first.id).value = "high"; await CheckPixel(.625f);
            Check(Selector(other.id).value == "", "Other instance retains the inherited mode");
            Undo.FlushUndoRecordObjects(); Undo.PerformUndo(); await CheckPixel(.125f);
            Check(Selector(first.id).value == "", "Undo restores the inherited selector");
            Undo.PerformRedo(); await CheckPixel(.625f);
            Check(Selector(first.id).value == "high", "Redo restores the explicit selector");

            void CheckSaved(WhimTexDocument saved, string format)
            {
                var savedGraph = ((ShaderLayerBehaviour)saved.layers[0].Behaviour).draftGraph;
                var choice = savedGraph.FindNode(first.id).dropdownSelections.Single();
                Check(choice.nodeId == dropdown.id && choice.optionId == "high", format + " retains the explicit choice and stable IDs");
                Check(!(savedGraph.FindNode(other.id).dropdownSelections?.Count > 0), format + " retains inheritance on the other instance");
                var stored = savedGraph.FindSubGraph(definition.id).nodes.Single(node => node.id == dropdown.id);
                Check(stored.dropdownName == "Tint Mode" && stored.dropdownDefault == "low" &&
                    stored.dropdownOptions.Select(option => option.name).SequenceEqual(new[] { "Low", "High" }), format + " retains dropdown definition");
            }
            foreach (var mode in new[] { WhimTexJsonWriteMode.Full, WhimTexJsonWriteMode.Compact })
            {
                using var reopened = WhimTexDocumentJson.Read(WhimTexDocumentJson.Write(document, new WhimTexJsonWriteOptions { Mode = mode }).Json, prepareEffects: false);
                CheckSaved(reopened.Document, mode.ToString());
            }
            savedPath = Path.GetFullPath("Temp/WhimTex/subgraph-dropdown-" + Guid.NewGuid().ToString("N") + ".tiff");
            using (var container = new WhimTexDocumentContainer())
            {
                var serialize = T("WhimTexDocumentSerializer").GetMethod("Serialize", F);
                container.Set(WhimTexDocumentContainer.DocumentBlock, (byte[])serialize.Invoke(null, new object[] { document, container }));
                composite = document.ComposeCanvas();
                using var stream = new FileStream(savedPath, FileMode.CreateNew, FileAccess.ReadWrite);
                T("WhimTexTiffCarrier").GetMethod("WriteTo", F).Invoke(null,
                    new object[] { stream, container, composite, document.outputSrgb, document.outputPrecision });
            }
            reopenedFile = WhimTexDocumentFile.Load(savedPath);
            CheckSaved(reopenedFile, "TIFF");

            Call(window, "OpenSubGraph", definition.id); await Task.Delay(180);
            Check(HasCatalogEntry(), "Dropdown is available inside a Sub Graph with SVM Nodes Only on");
            Check(View(dropdown.id).Q<DropdownField>("subgraph-dropdown-default").value == "low", "Definition exposes the default option");
            Check(View(dropdown.id).Query<Port>().ToList().Any(port => port.direction == Direction.Input &&
                port.Q<Label>("type")?.text == "High" && port.Q<Label>("port-metadata")?.text == "1"), "Option names are input port labels");
            return new { status = "passed", checks, failures = Array.Empty<string>(),
                message = "Per-instance dropdown, rendered mode switching, Undo/Redo and JSON/TIFF roundtrips." };
        }
        catch (Exception error)
        {
            return new { status = "failed", checks, failures = new[] { error.ToString() }, message = "Sub Graph Dropdown UI" };
        }
        finally
        {
            if (window != null) window.Close();
            if (previousWindow != null) previousWindow.Focus();
            if (readback != null) UnityEngine.Object.DestroyImmediate(readback);
            if (composite != null) UnityEngine.Object.DestroyImmediate(composite);
            if (reopenedFile != null) UnityEngine.Object.DestroyImmediate(reopenedFile);
            if (document != null) { Undo.ClearUndo(document); UnityEngine.Object.DestroyImmediate(document); }
            if (savedPath != null) File.Delete(savedPath);
        }
    }

    public static async Task<object> RunPreview()
    {
        ShaderGraphWindow window = null;
        WhimTexDocument document = null;
        Texture2D readback = null;
        var previousWindow = EditorWindow.focusedWindow;
        int checks = 0;
        void Check(bool condition, string message)
        {
            checks++;
            if (!condition) throw new InvalidOperationException(message);
        }
        async Task Until(Func<bool> condition, string message)
        {
            double deadline = EditorApplication.timeSinceStartup + 10;
            while (!condition() && EditorApplication.timeSinceStartup < deadline) await Task.Delay(40);
            Check(condition(), message);
        }
        Color Read(RenderTexture texture)
        {
            var active = RenderTexture.active;
            try
            {
                RenderTexture.active = texture;
                readback.ReadPixels(new Rect(texture.width / 2, texture.height / 2, 1, 1), 0, 0);
                return readback.GetPixel(0, 0);
            }
            finally { RenderTexture.active = active; }
        }
        try
        {
            document = ScriptableObject.CreateInstance<WhimTexDocument>();
            document.hideFlags = HideFlags.HideAndDontSave;
            document.width = document.height = 32;
            var shader = new ShaderLayerBehaviour();
            document.layers.Add(shader); Call(document, "NormalizeModel");
            var graph = shader.draftGraph;
            var preview = (ShaderGraphNode)T("ShaderGraphNodes").GetMethod("Create", F).Invoke(null,
                new object[] { ShaderGraphNodeKind.Preview, new Vector2(100, 90) });
            var input = preview.FindInput("In");
            input.type = ShaderGraphValueType.Float4;
            input.value = new Vector4(.125f, .375f, .625f, .875f);
            graph.nodes.Add(preview);
            var terminal = graph.nodes.Single(node => node.kind == ShaderGraphNodeKind.Output);
            graph.edges.Clear();
            graph.edges.Add(new ShaderGraphEdge { outputNode = preview.id, outputPort = "Out", inputNode = terminal.id, inputPort = "RGBA" });

            window = ScriptableObject.CreateInstance<ShaderGraphWindow>();
            window.titleContent = new GUIContent("Preview Node Check");
            Set(window, "document", document); Set(window, "layerId", document.layers[0].Id);
            window.ShowUtility(); window.position = new Rect(40, 80, 1120, 700); window.CreateGUI();
            await Task.Delay(250);
            var canvas = (GraphView)Get(window, "canvas");
            canvas.UpdateViewTransform(new Vector3(240, 25, 0), Vector3.one);
            var view = canvas.nodes.Single(n => n.viewDataKey == preview.id);
            var image = view.Q<Image>(className: "whimtex-shader-graph-node-preview-image");
            var picker = view.Q<DropdownField>("node-preview-output");
            Check(picker.choices.SequenceEqual(new[] { "RGBA", "R", "G", "B", "A" }), "Preview channel choices");
            Check(view.Query<Port>().ToList().Count == 2, "Channels stay in the display controls");
            await Until(() => image.image is RenderTexture, "RGBA preview renders");
            readback = new Texture2D(1, 1, TextureFormat.RGBAFloat, false, true);
            var sourceTexture = (RenderTexture)image.image;
            Color rgba = Read(sourceTexture);
            Check((new Vector4(rgba.r, rgba.g, rgba.b, rgba.a) - input.value).sqrMagnitude < .001f, "Default Preview displays passthrough RGBA");
            var previewView = view.Q(className: "whimtex-shader-graph-preview");
            var source = Get(previewView, "source");
            uint Revision() => (uint)source.GetType().GetProperty("ImageRevision", F).GetValue(source);
            uint sourceRevision = Revision();

            picker.value = "A";
            await Until(() => image.image is RenderTexture texture && !ReferenceEquals(texture, sourceTexture), "Alpha uses the channel image");
            var alpha = Read((RenderTexture)image.image);
            Check((new Vector4(alpha.r, alpha.g, alpha.b, alpha.a) - new Vector4(.875f, .875f, .875f, 1)).sqrMagnitude < .001f,
                "Alpha displayed as opaque grayscale");
            Check(Revision() == sourceRevision, "Switching the display channel keeps the rendered shader source");
            picker.value = "RGBA";
            await Until(() => ReferenceEquals(image.image, sourceTexture), "RGBA reuses the original render");
            picker.value = "G";
            var height = view.Q<ToolbarToggle>("node-preview-height");
            Check(height.enabledInHierarchy, "Test Editor supports height previews");
            height.value = true;
            await Until(() => Get(previewView, "heightRenderer") is object renderer &&
                renderer.GetType().GetProperty("Output", F).GetValue(renderer) is RenderTexture output && ReferenceEquals(image.image, output),
                "Height mode shows the shared height renderer output");
            Check(Revision() == sourceRevision, "Height mode reuses the rendered shader source");
            var serialized = WhimTexDocumentJson.Write(document);
            using var reopened = WhimTexDocumentJson.Read(serialized.Json, prepareEffects: false);
            var node = ((ShaderLayerBehaviour)reopened.Document.layers[0].Behaviour).draftGraph.FindNode(preview.id);
            Check(node.previewOutput == "G" && node.previewHeight, "Channel and Height mode survive document reopening");
            return new { status = "passed", checks, failures = Array.Empty<string>(),
                message = "Preview channel menu, alpha readback, shader source reuse, Height mode and document roundtrip." };
        }
        catch (Exception error)
        {
            return new { status = "failed", checks, failures = new[] { error.ToString() }, message = "Preview node UI" };
        }
        finally
        {
            if (window != null) window.Close();
            if (previousWindow != null) previousWindow.Focus();
            if (readback != null) UnityEngine.Object.DestroyImmediate(readback);
            if (document != null) { Undo.ClearUndo(document); UnityEngine.Object.DestroyImmediate(document); }
        }
    }

}
