using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using DCFApixels.WhimTex;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using WhimTex.Tests;
using Object = UnityEngine.Object;

// Same asynchronous native/SVM harness as ShaderGraphMathModesTests, with one small
// graph per case. Reflection below is restricted to WhimTex types, never Unity internals.
public static class ShaderGraphUtilityNodesTests
{
    const BindingFlags F = BindingFlags.Public | BindingFlags.NonPublic;
    const int Size = 32;
    static Type Find(string name) => typeof(ShaderGraph).Assembly.GetType("DCFApixels.WhimTex." + name, true);
    static object Call(Type type, object target, string name, params object[] args) =>
        type.GetMethods(F | (target == null ? BindingFlags.Static : BindingFlags.Instance))
            .Single(m => m.Name == name && m.GetParameters().Length == args.Length).Invoke(target, args);
    static object Get(object target, string name) =>
        target.GetType().GetField(name, F | BindingFlags.Instance)?.GetValue(target) ??
        target.GetType().GetProperty(name, F | BindingFlags.Instance)?.GetValue(target);
    static object Static(string type, string name, params object[] args) => Call(Find(type), null, name, args);
    static Color Gray(float value) => new Color(value, value, value, 1);
    static Color XYZ(Vector3 value) => new Color(value.x, value.y, value.z, 1);
    static string[] Ports(ShaderGraphNode node) => ((IEnumerable)Static("ShaderGraphNodes", "Inputs", node))
        .Cast<object>().Select(p => (string)Get(p, "name")).ToArray();

    sealed class GpuCase
    {
        internal readonly ShaderGraph graph = new ShaderGraph();
        internal string label, port = "Out";
        internal ShaderGraphNode root;
        internal Color expected;
        internal bool fullTexture, hybrid, canvas;
        internal ShaderParameter image;
        internal Func<int, int, Color> expectedPixel;
        internal float tolerance = .0005f;
        internal ShaderGraphNode Node(ShaderGraphNodeKind kind)
        {
            var node = (ShaderGraphNode)Static("ShaderGraphNodes", "Create", kind, Vector2.zero);
            graph.nodes.Add(node);
            return node;
        }
        internal void Connect(ShaderGraphNode source, ShaderGraphNode target, string input, string output = "Out") =>
            graph.edges.Add(new ShaderGraphEdge { outputNode = source.id, outputPort = output, inputNode = target.id, inputPort = input });
        internal ShaderGraphNode Parameter(float value, bool enumeration = false)
        {
            var p = new ShaderParameter { name = "Input" + graph.parameters.Count,
                type = enumeration ? ShaderParameterType.Enum : ShaderParameterType.Float, floatValue = value };
            if (enumeration) p.controls.Add(new ShaderParameterControl { type = ShaderParameterType.Enum,
                optionNames = new[] { "Low label", "Middle label", "High label" }, optionValues = new double[] { 0, 1, 2 } });
            graph.parameters.Add(p);
            var n = Node(ShaderGraphNodeKind.Parameter); n.parameterId = p.id;
            return n;
        }
        internal ShaderGraphNode Select(ShaderGraphNode condition)
        {
            var n = Node(ShaderGraphNodeKind.Select);
            Set(n, "True", Vector4.one); Set(n, "False", Vector4.zero);
            Connect(condition, n, "Condition"); return n;
        }
        internal void Finish(ShaderGraphNode node, Color value, string output = "Out")
        {
            root = node; expected = value; port = output;
            Connect(node, Node(ShaderGraphNodeKind.Output), "RGBA", output);
        }
    }

    static void Set(ShaderGraphNode node, string port, Vector4 value, ShaderGraphValueType? type = null)
    {
        if (!Ports(node).Contains(port)) throw new InvalidOperationException("Missing port " + node.kind + "." + port);
        var input = node.FindInput(port);
        if (input == null) { input = new ShaderGraphInput { port = port }; node.inputs.Add(input); }
        input.value = value;
        if (type.HasValue) input.type = type.Value;
    }
    static void Scalar(ShaderGraphNode node, string port, float value) => Set(node, port, Vector4.one * value);
    static ShaderGraphSwitchCase Choice(string id, ShaderGraphComparison comparison, float threshold) =>
        new ShaderGraphSwitchCase { port = id, comparison = comparison, threshold = threshold };
    static void SetCases(ShaderGraphNode node, params ShaderGraphSwitchCase[] choices)
    {
        node.switchCases = new List<ShaderGraphSwitchCase>(choices);
        // Factory A/B defaults are not valid stored inputs after replacing the layout.
        var visible = Ports(node);
        node.inputs.RemoveAll(input => !visible.Contains(input.port));
    }

    static List<GpuCase> Cases(TestContext t, NormalMapEncoding encoding)
    {
        var result = new List<GpuCase>();
        GpuCase Add(string label) { var c = new GpuCase { label = label }; result.Add(c); return c; }
        // Distinct discarded lanes catch accidental replication, interleaving and tail use.
        foreach (var widths in new[] { (1, 1), (1, 2), (1, 4), (2, 3), (4, 4) })
        {
            var c = Add("Append/" + widths); var n = c.Node(ShaderGraphNodeKind.Append);
            Set(n, "A", new Vector4(.1f, .2f, .3f, 9), (ShaderGraphValueType)(widths.Item1 - 1));
            Set(n, "B", new Vector4(.4f, .5f, .6f, 8), (ShaderGraphValueType)(widths.Item2 - 1));
            var expected = widths switch {
                (1, 1) => new Color(.1f, .4f, 0, 1), (1, 2) => new Color(.1f, .4f, .5f, 1),
                (1, 4) => new Color(.1f, .4f, .5f, .6f), (2, 3) => new Color(.1f, .2f, .4f, .5f),
                _ => new Color(.1f, .2f, .3f, .4f) };
            c.Finish(n, expected);
            var cache = Activator.CreateInstance(Find("ShaderGraphTypeCache"), true);
            Call(cache.GetType(), cache, "Prepare", c.graph);
            int width = Math.Min(3, widths.Item1) + Math.Min(4 - Math.Min(3, widths.Item1), widths.Item2);
            t.Equal((ShaderGraphValueType)(width - 1), (ShaderGraphValueType)Call(cache.GetType(), cache, "Output", n, "Out"), c.label + " inferred width");
        }

        // Every operator is exercised below, at and above its threshold, using bound
        // Enum numbers. Display labels deliberately differ from stable Switch port IDs.
        var comparisonExpected = new[] {
            new Color(1, 0, 0, 1), new Color(1, 1, 0, 1), new Color(0, 0, 1, 1),
            new Color(0, 1, 1, 1), new Color(0, 1, 0, 1), new Color(1, 0, 1, 1) };
        for (int op = 0; op < 6; op++)
        {
            var c = Add("Switch/Enum/" + (ShaderGraphComparison)op);
            var packed = c.Node(ShaderGraphNodeKind.Combine); packed.valueType = ShaderGraphValueType.Float3;
            for (int predicate = 0; predicate <= 2; predicate++)
            {
                var n = c.Node(ShaderGraphNodeKind.Switch); n.floorPredicate = false;
                SetCases(n, Choice("stable_choice", (ShaderGraphComparison)op, 1));
                Scalar(n, "stable_choice", 1); Scalar(n, "Fallback", 0);
                c.Connect(c.Parameter(predicate, true), n, "Predicate"); c.Connect(n, packed, "XYZ"[predicate].ToString());
                t.True(Ports(n).SequenceEqual(new[] { "Predicate", "Fallback", "stable_choice" }), c.label + " explicit ports");
            }
            c.Finish(packed, comparisonExpected[op]);
        }
        foreach (var data in new[] { (.75f, true, .2f), (1.75f, true, .6f), (-.25f, true, -.4f), (.75f, false, -.4f) })
        {
            var c = Add("Switch/default/Floor=" + data.Item2 + "/" + data.Item1);
            var n = c.Node(ShaderGraphNodeKind.Switch);
            t.True(n.floorPredicate, "Switch floors by default"); n.floorPredicate = data.Item2;
            Scalar(n, "Predicate", data.Item1); Scalar(n, "A", .2f); Scalar(n, "B", .6f); Scalar(n, "Fallback", -.4f);
            c.Finish(n, Gray(data.Item3));
        }
        {
            var c = Add("Switch/first matching case wins/dynamic widths"); var n = c.Node(ShaderGraphNodeKind.Switch);
            SetCases(n, Choice("first", ShaderGraphComparison.GreaterOrEqual, 0), Choice("second", ShaderGraphComparison.Equal, 1));
            c.Connect(c.Parameter(1, true), n, "Predicate");
            Set(n, "first", new Vector4(.2f, .3f, 0, 0), ShaderGraphValueType.Float2);
            Set(n, "second", new Vector4(8, 7, 6, 0), ShaderGraphValueType.Float3);
            Set(n, "Fallback", new Vector4(4, 3, 2, .7f), ShaderGraphValueType.Float4);
            c.Finish(n, new Color(.2f, .3f, 0, 0));
        }
        {
            var c = Add("Switch/explicit empty list returns fallback"); var n = c.Node(ShaderGraphNodeKind.Switch);
            SetCases(n); Scalar(n, "Predicate", 0);
            Set(n, "Fallback", new Vector4(.2f, -.3f, 1.2f, .4f), ShaderGraphValueType.Float4);
            c.Finish(n, new Color(.2f, -.3f, 1.2f, .4f));
        }

        foreach (var data in new[] { (.2f, 0f, 3f, 0f), (.2f, 1f, 3f, 1f), (.8f, .4f, 2f, .8f) })
        {
            var c = Add("FadeTransition/" + data); var n = c.Node(ShaderGraphNodeKind.FadeTransition);
            Scalar(n, "NoiseValue", data.Item1); Scalar(n, "FadeValue", data.Item2); Scalar(n, "FadeContrast", data.Item3);
            c.Finish(n, Gray(data.Item4));
        }
        foreach (int mode in new[] { 0, 1, 2 })
        {
            var c = Add("ReplaceColor/" + new[] { "inside hard range", "fuzzy midpoint", "outside hard range" }[mode]);
            var n = c.Node(ShaderGraphNodeKind.ReplaceColor); n.option = 0;
            var color = new Color(mode == 0 ? .2f : .5f, .3f, .4f, .37f);
            var to = new Color(1.4f, -.2f, .7f, .01f);
            Set(n, "Color", color); Set(n, "From", new Vector4(.2f, .3f, .4f, .9f)); Set(n, "To", to);
            Scalar(n, "Range", .1f); Scalar(n, "Fuzziness", mode == 1 ? .4f : 0);
            var expected = mode == 0 ? to : mode == 1 ? Color.LerpUnclamped(to, color, .5f) : color;
            expected.a = color.a; c.Finish(n, expected);
        }
        foreach (float amount in new[] { 0f, 2f })
        {
            var c = Add("Contrast/" + amount + (amount == 2 ? "/Custom Function shared artist helper" : ""));
            var n = c.Node(ShaderGraphNodeKind.Contrast); var input = new Color(-.2f, .5f, 1.6f, .31f);
            Set(n, "Color", input); Scalar(n, "Contrast", amount);
            if (amount == 2)
            {
                var fn = new ShaderGraphFunction { body = "Result = In;", draft = "Result = In;",
                    ports = new List<ShaderGraphFunctionPort> {
                        new ShaderGraphFunctionPort { name = "In", type = ShaderGraphValueType.Color },
                        new ShaderGraphFunctionPort { name = "Result", type = ShaderGraphValueType.Color, direction = ShaderGraphFunctionDirection.Output } } };
                c.graph.functions.Add(fn); var custom = c.Node(ShaderGraphNodeKind.CustomFunction);
                Static("ShaderGraphNodes", "SetFunction", custom, fn); Set(custom, "In", input);
                // Native Contrast requests its helper in the Custom Function producer.
                // The function body uses only its public ports, not internal Graph helpers.
                var neutralContrast = c.Node(ShaderGraphNodeKind.Contrast);
                Set(neutralContrast, "Color", input); Scalar(neutralContrast, "Contrast", 1);
                c.Connect(neutralContrast, custom, "In");
                // Arbitrary HLSL requires an explicit native image boundary for SVM.
                var buffer = c.Node(ShaderGraphNodeKind.Buffer);
                buffer.bufferResolution = ShaderGraphBufferResolution.Custom; buffer.bufferSize = new Vector2Int(Size, Size);
                c.Connect(custom, buffer, "In", "Result"); c.Connect(buffer, n, "Color"); c.hybrid = true;
            }
            float midpoint = (float)Math.Pow(.5, 2.2);
            c.Finish(n, new Color(midpoint + (input.r - midpoint) * amount, midpoint + (input.g - midpoint) * amount,
                midpoint + (input.b - midpoint) * amount, input.a));
        }
        foreach (bool outside in new[] { false, true })
        {
            var c = Add("NormalReconstructZ/" + (outside ? "outside unit disk" : "inside unit disk"));
            var n = c.Node(ShaderGraphNodeKind.NormalReconstructZ);
            Set(n, "In", outside ? new Vector4(3, 4, 0, 0) : new Vector4(.3f, .4f, 0, 0));
            c.Finish(n, outside ? new Color(.6f, .8f, 0, 1) : new Color(.3f, .4f, (float)Math.Sqrt(.75), 1));
        }
        foreach (int mode in new[] { 0, 1 })
        {
            var c = Add("NormalUnpack/" + (mode == 0 ? "Tangent/" + encoding : "Object/raw RGB"));
            var n = c.Node(ShaderGraphNodeKind.NormalUnpack); n.option = mode;
            // Nontrivial alpha and blue distinguish raw XYZ, RG and RG-or-AG packing.
            var packed = new Vector4(.5f, .75f, .125f, .75f); Set(n, "In", packed);
            Color expected;
            if (mode == 1 || encoding == NormalMapEncoding.XYZ) expected = new Color(0, .5f, -.75f, 1);
            else expected = new Color(-.25f, .5f, (float)Math.Sqrt(.6875), 1);
            c.tolerance = .002f; // UnityCG.UnpackNormal returns half precision on some backends.
            c.Finish(n, expected);
        }
        {
            var c = Add("RadialShear/asymmetric strength and offset"); var n = c.Node(ShaderGraphNodeKind.RadialShear);
            t.Equal(new Vector4(10, 10, 10, 10), n.FindInput("Strength").value, "RadialShear default strength");
            Set(n, "UV", new Vector4(.7f, .2f, 0, 0), ShaderGraphValueType.Float2);
            Set(n, "Center", new Vector4(.4f, .6f, 0, 0)); Set(n, "Strength", new Vector4(2, -3, 0, 0));
            Set(n, "Offset", new Vector4(.1f, -.2f, 0, 0)); c.Finish(n, new Color(.6f, .225f, 0, 1));
        }
        var logicInputs = new[] { new Vector4(-2, 0, 0, 0), new Vector4(0, -2, 7, 7),
            new Vector4(-1, -2, -3, 0), Vector4.zero };
        var logicExpected = new[] { new Color(1, 1, 0, 1), new Color(0, 1, 0, 1), new Color(1, 1, 0, 1), new Color(0, 0, 0, 1) };
        for (int width = 1; width <= 4; width++)
        {
            var c = Add("All+Any/width=" + width); var packed = c.Node(ShaderGraphNodeKind.Combine); packed.valueType = ShaderGraphValueType.Float2;
            for (int i = 0; i < 2; i++)
            {
                var n = c.Node(i == 0 ? ShaderGraphNodeKind.All : ShaderGraphNodeKind.Any);
                Set(n, "In", logicInputs[width - 1], (ShaderGraphValueType)(width - 1));
                c.Connect(c.Select(n), packed, i == 0 ? "X" : "Y");
            }
            c.Finish(packed, logicExpected[width - 1]);
        }
        foreach (var data in new[] { (0f, 0f, 1f, 0f), (1f, 0f, 0f, 1f), (-1f, 0f, 0f, 1f), (-2f, 4f, 0f, 0f) })
        {
            var c = Add("IsNaN+IsInfinite/bound Divide/" + data.Item1 + "/" + data.Item2);
            var divide = c.Node(ShaderGraphNodeKind.Divide);
            c.Connect(c.Parameter(data.Item1), divide, "A"); c.Connect(c.Parameter(data.Item2), divide, "B");
            var packed = c.Node(ShaderGraphNodeKind.Combine); packed.valueType = ShaderGraphValueType.Float2;
            for (int i = 0; i < 2; i++)
            {
                var n = c.Node(i == 0 ? ShaderGraphNodeKind.IsNaN : ShaderGraphNodeKind.IsInfinite);
                c.Connect(divide, n, "In"); c.Connect(c.Select(n), packed, i == 0 ? "X" : "Y");
            }
            c.Finish(packed, new Color(data.Item3, data.Item4, 0, 1));
        }
        foreach (float roundness in new[] { 0f, .3f, 1f })
        {
            var c = Add("RoundedPolygon/roundness=" + roundness); var n = c.Node(ShaderGraphNodeKind.Shape); n.option = 7;
            Scalar(n, "Sides", 5); Scalar(n, "Roundness", roundness); Scalar(n, "Rotation", 13);
            Set(n, "Size", new Vector4(.7f, .6f, 0, 0)); Scalar(n, "Feather", 0);
            c.fullTexture = true; c.Finish(n, default, "Out");
        }
        foreach (var data in new[] {
            (5f, .5f, 0f, .7f, .7f), (5f, .5f, .3f, .7f, .7f),
            (5f, .5f, 1f, .7f, .7f), (2.3f, 1.5f, .6f, .7f, .5f),
            (64f, .001f, .3f, .6f, .7f), (5f, Mathf.Cos(Mathf.PI / 5), .6f, .7f, .7f),
            (5f, .5f, 1.7f, .7f, .6f), (5f, .5f, -.1f, .7f, .7f) })
        foreach (string output in new[] { "Out", "Distance" })
        {
            var c = Add("RoundedStar/" + data + "/" + output);
            var n = c.Node(ShaderGraphNodeKind.Shape); n.option = 8;
            Scalar(n, "Sides", data.Item1); Scalar(n, "InnerRadius", data.Item2);
            Scalar(n, "Roundness", data.Item3); Scalar(n, "Rotation", 13);
            Set(n, "Size", new Vector4(data.Item4, data.Item5, 0, 0));
            c.fullTexture = true; c.Finish(n, default, output);
        }
        t.Equal(57, result.Count, "Bounded GPU case count");
        return result;
    }

    static void ModelChecks(TestContext t, List<GpuCase> cases)
    {
        var expectedKinds = new[] { ShaderGraphNodeKind.Append, ShaderGraphNodeKind.Switch, ShaderGraphNodeKind.FadeTransition,
            ShaderGraphNodeKind.ReplaceColor, ShaderGraphNodeKind.Contrast, ShaderGraphNodeKind.NormalReconstructZ,
            ShaderGraphNodeKind.NormalUnpack, ShaderGraphNodeKind.RadialShear, ShaderGraphNodeKind.All, ShaderGraphNodeKind.Any,
            ShaderGraphNodeKind.IsNaN, ShaderGraphNodeKind.IsInfinite };
        for (int i = 0; i < expectedKinds.Length; i++) t.Equal(196 + i, (int)expectedKinds[i], "Serialized kind " + expectedKinds[i]);
        var modes = (string[])Static("ShaderGraphNodes", "ModeNames", ShaderGraphNodeKind.Shape);
        t.Equal("Rounded Polygon", modes[7], "Rounded Polygon mode 7");
        t.Equal("Rounded Star", modes[8], "Rounded Star mode 8");
        var order = (int[])Find("ShaderGraphNodes").GetField("ShapeModeOrder", F | BindingFlags.Static).GetValue(null);
        t.True(order.Select(i => modes[i]).SequenceEqual(new[] { "Ellipse", "Rectangle", "Rounded Rectangle",
            "Polygon", "Rounded Polygon", "Star", "Rounded Star", "Capsule", "Line Segment" }), "Shape menu groups rounded variants");
        var roundedStar = new GpuCase().Node(ShaderGraphNodeKind.Shape); roundedStar.option = 8;
        t.True(Ports(roundedStar).SequenceEqual(new[] { "UV", "Center", "Size", "Sides", "InnerRadius", "Roundness", "Rotation", "Feather" }), "Rounded Star ports");
        t.True(((string[])Static("ShaderGraphNodes", "ModeNames", ShaderGraphNodeKind.NormalUnpack)).SequenceEqual(new[] { "Tangent", "Object" }), "Normal Unpack modes");
        foreach (var kind in new[] { ShaderGraphNodeKind.All, ShaderGraphNodeKind.Any, ShaderGraphNodeKind.IsNaN, ShaderGraphNodeKind.IsInfinite })
        {
            object[] args = { kind, ShaderGraphValueType.Float, "Out" };
            t.True((bool)Static("ShaderGraphNodes", "TryUtilityOutputType", args), kind + " known output");
            t.Equal(ShaderGraphValueType.Boolean, (ShaderGraphValueType)args[1], kind + " Boolean output");
        }

        var fixture = new GpuCase(); var n = fixture.Node(ShaderGraphNodeKind.Switch);
        var nativeDefault = JsonUtility.FromJson<ShaderGraphNode>(JsonUtility.ToJson(n));
        t.True(nativeDefault.switchCases != null && nativeDefault.switchCases.Count == 2, "Native JSON materializes two default Switch cases");
        t.True(nativeDefault.switchCases.Select(p => p.port).SequenceEqual(new[] { "A", "B" }), "Native default IDs");
        t.True(nativeDefault.floorPredicate && nativeDefault.switchCases[0].threshold == 0 && nativeDefault.switchCases[1].threshold == 1 &&
            nativeDefault.switchCases.All(p => p.comparison == ShaderGraphComparison.Equal), "Native default conditions");
        SetCases(n);
        var nativeEmpty = JsonUtility.FromJson<ShaderGraphNode>(JsonUtility.ToJson(n));
        t.True(nativeEmpty.switchCases != null && nativeEmpty.switchCases.Count == 0, "Native JSON preserves explicitly empty cases");
        SetCases(n,
            Choice("case_stable_z", ShaderGraphComparison.GreaterOrEqual, -.25f),
            Choice("case_stable_a", ShaderGraphComparison.NotEqual, 1.75f));
        n.floorPredicate = false;
        Scalar(n, "case_stable_z", .2f); Scalar(n, "case_stable_a", .7f);
        fixture.Connect(fixture.Parameter(1, true), n, "Predicate");
        fixture.Connect(fixture.Parameter(.4f), n, "case_stable_a");
        fixture.Finish(n, default);
        var unrelated = fixture.Node(ShaderGraphNodeKind.Contrast);
        var snapshot = (ShaderGraph)Static("ShaderProgramStorage", "CopyWorkingGraph", fixture.graph);
        var copy = snapshot.FindNode(n.id);
        t.True(!ReferenceEquals(copy.switchCases, n.switchCases) && !ReferenceEquals(copy.switchCases[0], n.switchCases[0]), "Working snapshot deep-copies case objects and list");
        n.switchCases[0].threshold = 9; n.switchCases[0].comparison = ShaderGraphComparison.Less; n.switchCases.Reverse(); n.floorPredicate = true;
        t.True(copy.switchCases[0].port == "case_stable_z" && copy.switchCases[0].threshold == -.25f &&
            copy.switchCases[0].comparison == ShaderGraphComparison.GreaterOrEqual && !copy.floorPredicate, "Mutating live case data/order/Floor cannot change snapshot");
        n.switchCases.Reverse(); n.switchCases[0].threshold = -.25f; n.switchCases[0].comparison = ShaderGraphComparison.GreaterOrEqual; n.floorPredicate = false;

        var state = Activator.CreateInstance(Find("ShaderGraphPreviewState"), true);
        ulong Stamp(string id) => (ulong)Call(state.GetType(), state, "Fingerprint", id);
        void Invalidation(string label, Action change, Action restore)
        {
            Call(state.GetType(), state, "Prepare", fixture.graph);
            ulong before = Stamp(n.id), downstream = Stamp(fixture.graph.nodes.Single(p => p.kind == ShaderGraphNodeKind.Output).id), isolated = Stamp(unrelated.id);
            change(); Call(state.GetType(), state, "Prepare", fixture.graph);
            t.True(before != Stamp(n.id), label + " changes branch fingerprint");
            t.True(downstream != Stamp(fixture.graph.nodes.Single(p => p.kind == ShaderGraphNodeKind.Output).id), label + " invalidates downstream");
            t.Equal(isolated, Stamp(unrelated.id), label + " preserves unrelated branch");
            restore(); Call(state.GetType(), state, "Prepare", fixture.graph);
            t.Equal(before, Stamp(n.id), label + " restores branch fingerprint");
        }
        Invalidation("Threshold", () => n.switchCases[0].threshold = .5f, () => n.switchCases[0].threshold = -.25f);
        Invalidation("Comparison", () => n.switchCases[0].comparison = ShaderGraphComparison.Less, () => n.switchCases[0].comparison = ShaderGraphComparison.GreaterOrEqual);
        Invalidation("Floor", () => n.floorPredicate = true, () => n.floorPredicate = false);
        Invalidation("Case order", () => n.switchCases.Reverse(), () => n.switchCases.Reverse());
        var extra = Choice("extra_stable", ShaderGraphComparison.Equal, 3);
        Invalidation("Case count", () => n.switchCases.Add(extra), () => n.switchCases.Remove(extra));
        var renamed = n.FindInput("case_stable_z");
        Invalidation("Case ID", () => { n.switchCases[0].port = "renamed_stable"; renamed.port = "renamed_stable"; },
            () => { n.switchCases[0].port = "case_stable_z"; renamed.port = "case_stable_z"; });
        var defaults = fixture.Node(ShaderGraphNodeKind.Switch);
        var empty = fixture.Node(ShaderGraphNodeKind.Switch); SetCases(empty);
        // JSON validates omitted/null cases; explicit empty is intentionally different.
        var implicitDefaults = fixture.Node(ShaderGraphNodeKind.Switch); implicitDefaults.switchCases = null;
        var document = ScriptableObject.CreateInstance<WhimTexDocument>();
        document.hideFlags = HideFlags.HideAndDontSave;
        try
        {
            AddLayer(document, fixture.graph);
            foreach (var c in cases) AddLayer(document, c.graph);
            using var loaded = WhimTexDocumentJson.Read(WhimTexDocumentJson.Write(document).Json, false);
            t.Equal(document.layers.Count, loaded.Document.layers.Count, "Current JSON layer count");
            var saved = ((ShaderLayerBehaviour)loaded.Document.layers[0].Behaviour).draftGraph;
            var savedNode = saved.FindNode(n.id);
            t.True(!savedNode.floorPredicate && savedNode.switchCases.Select(p => p.port).SequenceEqual(new[] { "case_stable_z", "case_stable_a" }), "JSON stable IDs and order");
            for (int i = 0; i < n.switchCases.Count; i++)
            {
                t.Equal(n.switchCases[i].comparison, savedNode.switchCases[i].comparison, "JSON comparison " + i);
                t.Equal(n.switchCases[i].threshold, savedNode.switchCases[i].threshold, "JSON threshold " + i);
            }
            t.Equal(2, saved.FindNode(defaults.id).switchCases.Count, "JSON default cases");
            t.Equal(2, saved.FindNode(implicitDefaults.id).switchCases.Count, "JSON null/default cases");
            t.Equal(0, saved.FindNode(empty.id).switchCases.Count, "JSON explicit empty cases");
            CheckEdges(t, fixture.graph, saved);
            for (int i = 0; i < cases.Count; i++)
            {
                var original = cases[i].graph;
                var roundtrip = ((ShaderLayerBehaviour)loaded.Document.layers[i + 1].Behaviour).draftGraph;
                foreach (var node in original.nodes)
                {
                    var restored = roundtrip.FindNode(node.id);
                    t.True(restored != null && restored.kind == node.kind && restored.option == node.option, "JSON node kind/mode: " + cases[i].label);
                    if (node.kind == ShaderGraphNodeKind.Halftone)
                        t.True(restored.halftoneFixedShape == node.halftoneFixedShape && restored.halftoneInverted == node.halftoneInverted,
                            "JSON Halftone settings: " + cases[i].label);
                    if (node.kind == ShaderGraphNodeKind.GatherTexture2D)
                        t.True(restored.channel == node.channel && restored.wrap == node.wrap &&
                            restored.FindInput("Offset").value == node.FindInput("Offset").value, "JSON Gather settings: " + cases[i].label);
                }
                CheckEdges(t, original, roundtrip);
                foreach (var sub in original.subGraphs)
                {
                    var restored = roundtrip.FindSubGraph(sub.id);
                    foreach (var branch in sub.nodes.Where(node => node.kind == ShaderGraphNodeKind.BranchOnInputConnection))
                        t.Equal(branch.parameterId, restored.nodes.Find(node => node.id == branch.id).parameterId, "JSON preserves the selected interface ID");
                }
            }
            t.True(saved.parameters[0].controls[0].optionNames.SequenceEqual(new[] { "Low label", "Middle label", "High label" }), "JSON connected Enum labels");
            t.True(Ports(savedNode).SequenceEqual(new[] { "Predicate", "Fallback", "case_stable_z", "case_stable_a" }), "Enum labels do not generate Switch cases");
        }
        finally { Object.DestroyImmediate(document); }
    }

    static void CheckEdges(TestContext t, ShaderGraph original, ShaderGraph saved)
    {
        string Key(ShaderGraphEdge e) => e.outputNode + "/" + e.outputPort + ">" + e.inputNode + "/" + e.inputPort;
        t.True(original.edges.Select(Key).SequenceEqual(saved.edges.Select(Key)), "JSON preserves edge port identities and order");
    }
    static Layer AddLayer(WhimTexDocument document, ShaderGraph graph)
    {
        Layer layer = new ShaderLayerBehaviour { mode = ShaderProgramMode.Graph, draftGraph = graph };
        Call(typeof(Layer), layer, "AssignNewId"); document.layers.Add(layer); return layer;
    }
    static void CleanDiagnostics(TestContext t, IEnumerable diagnostics, string label)
    {
        t.True(diagnostics != null, label + " exposes compiler diagnostics");
        var messages = new List<string>();
        foreach (var diagnostic in diagnostics)
        {
            string severity = Get(diagnostic, "Severity").ToString();
            if (severity == "Warning" || severity == "Error") messages.Add(diagnostic.ToString());
        }
        t.True(messages.Count == 0, label + ": " + string.Join("\n", messages));
    }

    static IEnumerable<GpuCase> ChannelAndFlipbookCases(TestContext t, Texture2D atlas)
    {
        var input = new Vector4(-.25f, 1.5f, .25f, .4f);
        foreach (var test in new[]
        {
            (ShaderGraphNodeKind.ChannelMask, 15, 5, ShaderGraphValueType.Float4, new Color(-.25f, 0, .25f, 0)),
            (ShaderGraphNodeKind.ChannelMask, 15, 2, ShaderGraphValueType.Float, Gray(0)),
            (ShaderGraphNodeKind.Flip, 0, 10, ShaderGraphValueType.Float4, new Color(-.25f, -1.5f, .25f, -.4f)),
            (ShaderGraphNodeKind.Flip, 0, 1, ShaderGraphValueType.Float2, new Color(.25f, 1.5f, 0, 1)),
            (ShaderGraphNodeKind.InvertColors, 7, 7, ShaderGraphValueType.Float4, new Color(1.25f, -.5f, .75f, .4f)),
            (ShaderGraphNodeKind.InvertColors, 7, 8, ShaderGraphValueType.Float4, new Color(-.25f, 1.5f, .25f, .6f))
        })
        {
            var (kind, defaultMask, mask, type, expected) = test;
            var c = new GpuCase { label = $"{kind}/{type}/{mask}" };
            var node = c.Node(kind);
            t.Equal(defaultMask, node.option, c.label + " default mask");
            node.option = mask;
            Set(node, "In", input, type);
            c.Finish(node, expected);
            yield return c;
        }

        // A separate color and alpha at each physical texel. The centers of the
        // four atlas cells land exactly on these texels when local UV is (0.5, 0.5).
        var colors = new[]
        {
            new Color(.125f, .25f, .375f, .5f), new Color(.875f, .75f, .625f, .25f),
            new Color(.5f, .875f, .125f, 1), new Color(1, .125f, .75f, .75f),
        };
        atlas.SetPixels(colors);
        atlas.Apply();
        foreach (var test in new[]
        {
            (0, 0f, "Out", colors[0]),
            (0, .25f, "Out", Color.LerpUnclamped(colors[0], colors[1], .25f)),
            (0, 3.75f, "Out", Color.LerpUnclamped(colors[3], colors[0], .75f)),
            (0, -.25f, "Out", Color.LerpUnclamped(colors[3], colors[0], .75f)),
            (1, .25f, "Out", Color.LerpUnclamped(colors[2], colors[3], .25f)),
            (1, .25f, "R", Gray(.625f)),
            (1, .25f, "G", Gray(.6875f)),
            (1, .25f, "B", Gray(.28125f)),
            (1, .25f, "A", Gray(.9375f)),
        })
        {
            var (rowOrder, frame, port, expected) = test;
            var c = new GpuCase { label = $"Sample Flipbook Blending/{rowOrder}/{frame}/{port}",
                image = new ShaderParameter { type = ShaderParameterType.Texture2D } };
            var node = c.Node(ShaderGraphNodeKind.SampleFlipbookBlending);
            node.option = rowOrder;
            node.wrap = ShaderGraphWrap.Clamp;
            node.filter = ShaderGraphFilter.Point;
            node.inputs.Add(new ShaderGraphInput { port = "Texture", type = ShaderGraphValueType.Texture, resource = c.image });
            Scalar(node, "Columns", 2); Scalar(node, "Rows", 2); Scalar(node, "Frame", frame);
            Set(node, "UV", new Vector4(.5f, .5f, 0, 0), ShaderGraphValueType.Float2);
            node.FindInput("UV").source = ShaderGraphInputSource.Value;
            c.Finish(node, expected, port);
            yield return c;
        }
    }

    static IEnumerable<GpuCase> GatherCases()
    {
        var center = new Vector2(.5f, .5f);
        var zero = Vector2.zero;
        var clamp = ShaderGraphWrap.Clamp;
        var red = ShaderGraphChannel.Red;
        foreach (var (label, port, channel, wrap, uv, offset, expected) in new[]
        {
            ("center/default channel", "Out", ShaderGraphChannel.Luminance, clamp, center, zero, new Color(.5f, 1, .875f, .125f)),
            ("center/Green", "Out", ShaderGraphChannel.Green, clamp, center, zero, new Color(.875f, .125f, .75f, .25f)),
            ("center/Blue", "Out", ShaderGraphChannel.Blue, clamp, center, zero, new Color(.125f, .75f, .625f, .375f)),
            ("center/Alpha", "Out", ShaderGraphChannel.Alpha, clamp, center, zero, new Color(1, .75f, .25f, .5f)),
            ("scalar/top left", "TopLeft", red, clamp, center, zero, Gray(.5f)),
            ("scalar/top right", "TopRight", red, clamp, center, zero, Gray(1)),
            ("scalar/bottom right", "BottomRight", red, clamp, center, zero, Gray(.875f)),
            ("scalar/bottom left", "BottomLeft", red, clamp, center, zero, Gray(.125f)),
            ("lower corner/Clamp", "Out", red, clamp, zero, zero, new Color(.125f, .125f, .125f, .125f)),
            ("lower corner/Repeat", "Out", red, ShaderGraphWrap.Repeat, zero, zero, new Color(.875f, .125f, .5f, 1)),
            ("lower corner/Transparent", "Out", red, ShaderGraphWrap.Transparent, zero, zero, new Color(0, .125f, 0, 0)),
            ("upper corner/Transparent", "Out", red, ShaderGraphWrap.Transparent, Vector2.one, zero, new Color(0, 0, 0, 1)),
            ("signed fractional offset/Mirror", "Out", red, ShaderGraphWrap.Mirror, center, new Vector2(-2.75f, 1.75f), new Color(1, .5f, .5f, 1)),
            ("positive fractional offset/Repeat", "Out", red, ShaderGraphWrap.Repeat, center, new Vector2(1.9f, 0), new Color(1, .5f, .125f, .875f)),
        })
        {
            var c = new GpuCase { label = "Gather Texture 2D/" + label, image = new ShaderParameter { type = ShaderParameterType.Texture2D } };
            var node = c.Node(ShaderGraphNodeKind.GatherTexture2D);
            node.inputs.Add(new ShaderGraphInput { port = "Texture", type = ShaderGraphValueType.Texture, resource = c.image });
            Set(node, "UV", new Vector4(uv.x, uv.y, 0, 0), ShaderGraphValueType.Float2);
            Set(node, "Offset", new Vector4(offset.x, offset.y, 0, 0), ShaderGraphValueType.Float2);
            node.channel = channel; node.wrap = wrap;
            c.Finish(node, expected, port);
            yield return c;
        }
    }

    static IEnumerable<GpuCase> HalftoneCases(TestContext t)
    {
        foreach (var (label, shape, ink, softness, invert, expected) in new[]
        {
            ("round", 0, .3f, 0f, false, 0f),
            ("square", 1, .3f, 0f, false, 1f),
            ("line", 2, .3f, 0f, false, 0f),
            ("line softness", 2, .25f, .5f, false, .15625f),
            ("square reverse", 1, .3f, 0f, true, 0f),
            ("empty", 0, 0f, 1f, true, 0f),
            ("solid", 0, 1f, 1f, true, 1f),
        })
        {
            var c = new GpuCase { label = "Halftone/" + label, canvas = true };
            var node = c.Node(ShaderGraphNodeKind.Halftone);
            node.option = shape;
            node.halftoneInverted = invert;
            Scalar(node, "Ink", ink);
            Scalar(node, "Softness", softness);
            Set(node, "UV", new Vector4(2f / Size, 2f / Size, 0, 0), ShaderGraphValueType.Float2);
            c.Finish(node, Gray(expected), "Mask");
            yield return c;
        }

        foreach (var (port, expected) in new[]
        {
            ("CellUV", new Color(.375f, .625f, 0, 1)),
            ("CellCenterUV", new Color(-.125f, .375f, 0, 1)),
        })
        {
            var c = new GpuCase { label = "Halftone/rotated " + port, canvas = true };
            var node = c.Node(ShaderGraphNodeKind.Halftone);
            Scalar(node, "Angle", 90);
            Set(node, "UV", new Vector4(-3f / Size, 13f / Size, 0, 0), ShaderGraphValueType.Float2);
            c.Finish(node, expected, port);
            var cache = Activator.CreateInstance(Find("ShaderGraphTypeCache"), true);
            Call(cache.GetType(), cache, "Prepare", c.graph);
            t.Equal(ShaderGraphValueType.Float2, (ShaderGraphValueType)Call(cache.GetType(), cache, "Output", node, port),
                c.label + " output type");
            yield return c;
        }

        foreach (bool fixedShape in new[] { false, true })
        {
            float CoverageAt(int x) => .75f - .5f * (fixedShape ? x / 8 * 8 + 4 : x + .5f) / Size;
            var c = new GpuCase { label = "Halftone/coverage fixed=" + fixedShape, canvas = true };
            var node = c.Node(ShaderGraphNodeKind.Halftone);
            var split = c.Node(ShaderGraphNodeKind.Split);
            c.Connect(c.Node(ShaderGraphNodeKind.UV), split, "In");
            c.Connect(split, node, "Ink", "X");
            var range = c.Node(ShaderGraphNodeKind.Combine);
            range.valueType = ShaderGraphValueType.Float2;
            Scalar(range, "X", .75f);
            Scalar(range, "Y", .25f);
            c.Connect(range, node, "CoverageRange");
            node.halftoneFixedShape = fixedShape;
            c.Finish(node, default, "Coverage");
            c.expectedPixel = (x, _) => Gray(CoverageAt(x));
            yield return c;

            var mask = new GpuCase { label = "Halftone/spatial mask fixed=" + fixedShape, canvas = true };
            node = mask.Node(ShaderGraphNodeKind.Halftone);
            node.option = 2;
            node.halftoneFixedShape = fixedShape;
            Scalar(node, "Softness", .125f);
            Set(node, "CoverageRange", new Vector4(.75f, .25f, 0, 0));
            split = mask.Node(ShaderGraphNodeKind.Split);
            mask.Connect(mask.Node(ShaderGraphNodeKind.UV), split, "In");
            mask.Connect(split, node, "Ink", "X");
            mask.Finish(node, default, "Mask");
            mask.expectedPixel = (x, y) =>
            {
                float threshold = 2 * Mathf.Abs((y % 8 + .5f) / 8 - .5f);
                // The line threshold changes by 0.25 per pixel within each 2x2 quad.
                const float edge = .25f + .125f;
                float weight = (threshold - CoverageAt(x) + edge) / (2 * edge);
                return Gray(1 - Mathf.SmoothStep(0, 1, weight));
            };
            yield return mask;
        }
    }

    static IEnumerable<GpuCase> FlowMapCases(TestContext t)
    {
        foreach (var (phase, port, expected) in new[]
        {
            (.25f, "UVA", new Color(.4625f, .475f, 0, 1)),
            (.25f, "UVB", new Color(.3375f, .725f, 0, 1)),
            (.25f, "Blend", Gray(.5f)),
            (-.125f, "UVA", new Color(.30625f, .7875f, 0, 1)),
            (-.125f, "UVB", new Color(.43125f, .5375f, 0, 1)),
            (-.125f, "Blend", Gray(.84375f)),
        })
        {
            var c = new GpuCase { label = $"Flow Map/{phase}/{port}", canvas = true };
            var node = c.Node(ShaderGraphNodeKind.FlowMap);
            Set(node, "UV", new Vector4(.4f, .6f, 0, 0), ShaderGraphValueType.Float2);
            Set(node, "Flow", new Vector4(.5f, -1, 0, 0));
            Scalar(node, "Phase", phase);
            c.Finish(node, expected, port);
            var cache = Activator.CreateInstance(Find("ShaderGraphTypeCache"), true);
            Call(cache.GetType(), cache, "Prepare", c.graph);
            t.Equal(port == "Blend" ? ShaderGraphValueType.Float : ShaderGraphValueType.Float2,
                (ShaderGraphValueType)Call(cache.GetType(), cache, "Output", node, port), c.label + " output type");
            yield return c;
        }

        // The squared UV field exposes the use of both displaced samples away from the seams.
        // At each seam the remaining sample is the original field, so both nearby images
        // can be compared to that same independently known image.
        const float step = .0001f;
        foreach (float phase in new[] { .25f, .5f - step, .5f, .5f + step, 1 - step, 1f, 1 + step })
        {
            var c = new GpuCase { label = "Flow Map/composite/" + phase.ToString("R"), canvas = true, tolerance = .00012f };
            var flow = c.Node(ShaderGraphNodeKind.FlowMap);
            Set(flow, "Flow", new Vector4(.75f, -.5f, 0, 0));
            c.Connect(c.Parameter(phase), flow, "Phase");
            var lerp = c.Node(ShaderGraphNodeKind.Lerp);
            foreach (string port in new[] { "A", "B" })
            {
                var square = c.Node(ShaderGraphNodeKind.Multiply);
                c.Connect(flow, square, "A", "UV" + port);
                c.Connect(flow, square, "B", "UV" + port);
                c.Connect(square, lerp, port);
            }
            c.Connect(flow, lerp, "T", "Blend");
            c.Finish(lerp, default);
            c.expectedPixel = (x, y) =>
            {
                float u = (x + .5f) / Size, v = (y + .5f) / Size;
                const float dx = .09375f, dy = .0625f;
                return phase == .25f ? new Color(u * u + dx * dx, v * v + dy * dy, 0, 1)
                    : new Color(u * u, v * v, 0, 1);
            };
            yield return c;
        }
    }

    static IEnumerable<GpuCase> SampleFlowMapCases()
    {
        var direct = new GpuCase { label = "Sample Flow Map/inline texture",
            image = new ShaderParameter { type = ShaderParameterType.Texture2D } };
        var inlineSample = direct.Node(ShaderGraphNodeKind.SampleFlowMap);
        inlineSample.inputs.Add(new ShaderGraphInput { port = "Texture", type = ShaderGraphValueType.Texture, resource = direct.image });
        Set(inlineSample, "UV", new Vector4(.25f, .25f, 0, 0), ShaderGraphValueType.Float2);
        Set(inlineSample, "Flow", new Vector4(.75f, -.5f, 0, 0));
        direct.Finish(inlineSample, new Color(.125f, .25f, .375f, .5f));
        yield return direct;

        var cases = from ShaderGraphWrap wrap in Enum.GetValues(typeof(ShaderGraphWrap))
                    from ShaderGraphFilter filter in Enum.GetValues(typeof(ShaderGraphFilter))
                    select (wrap, filter, channel: "Out");
        foreach (var (wrap, filter, channel) in cases.Concat(new[] { "R", "G", "B", "A" }
            .Select(port => (ShaderGraphWrap.Repeat, ShaderGraphFilter.Bilinear, port))))
        {
            var c = new GpuCase { label = $"Sample Flow Map/manual/{wrap}/{filter}/{channel}",
                image = new ShaderParameter { name = "Source", type = ShaderParameterType.Texture2D } };
            c.graph.parameters.Add(c.image);
            var texture = c.Node(ShaderGraphNodeKind.Parameter);
            texture.parameterId = c.image.id;
            var phase = c.Parameter(-.17f);
            var uv = c.Node(ShaderGraphNodeKind.TransformUV);
            Set(uv, "Scale", new Vector4(1.3f, 1.55f, 0, 0));
            Set(uv, "Offset", new Vector4(-.11f, .2f, 0, 0));
            var sample = c.Node(ShaderGraphNodeKind.SampleFlowMap);
            var flow = c.Node(ShaderGraphNodeKind.FlowMap);
            foreach (var node in new[] { sample, flow })
            {
                c.Connect(uv, node, "UV");
                c.Connect(phase, node, "Phase");
                Set(node, "Flow", new Vector4(.75f, -.5f, 0, 0));
                Scalar(node, "Strength", -29);
            }
            c.Connect(texture, sample, "Texture");
            sample.wrap = wrap;
            sample.filter = filter;

            var lerp = c.Node(ShaderGraphNodeKind.Lerp);
            foreach (string port in new[] { "A", "B" })
            {
                var read = c.Node(ShaderGraphNodeKind.SampleTexture);
                read.wrap = wrap;
                read.filter = filter;
                c.Connect(texture, read, "Texture");
                c.Connect(flow, read, "UV", "UV" + port);
                c.Connect(read, lerp, port, channel);
            }
            c.Connect(flow, lerp, "T", "Blend");
            var difference = c.Node(ShaderGraphNodeKind.Subtract);
            c.Connect(sample, difference, "A", channel);
            c.Connect(lerp, difference, "B");
            c.Finish(difference, default);
            c.expectedPixel = (_, _) => channel == "Out" ? Color.clear : Gray(0);
            c.tolerance = .00002f;
            yield return c;
        }
    }

    static IEnumerable<GpuCase> ConnectionBranchCases()
    {
        var fallback = new Color(.2f, .4f, .6f, 1);
        foreach (string mode in new[] { "unconnected", "dangling reroute", "connected zero", "inactive buffer", "independent instances" })
        {
            var c = new GpuCase { label = "Branch On Input Connection/" + mode };
            var sub = new ShaderGraphSubGraph { name = "Optional Mask" };
            c.graph.subGraphs.Add(sub);
            var input = new ShaderGraphInterfacePort { name = "Mask", value = Vector4.one * .7f };
            var output = new ShaderGraphInterfacePort { name = "Result", type = ShaderGraphValueType.Float4 };
            sub.inputs.Add(input); sub.outputs.Add(output);
            ShaderGraphNode Node(ShaderGraphNodeKind kind)
            {
                var node = (ShaderGraphNode)Static("ShaderGraphNodes", "Create", kind, Vector2.zero);
                sub.nodes.Add(node);
                return node;
            }
            void Link(ShaderGraphNode from, ShaderGraphNode to, string port) => sub.edges.Add(new ShaderGraphEdge
                { outputNode = from.id, outputPort = "Out", inputNode = to.id, inputPort = port });
            var mask = Node(ShaderGraphNodeKind.SubGraphInput); mask.parameterId = input.id;
            var branch = Node(ShaderGraphNodeKind.BranchOnInputConnection); branch.parameterId = input.id;
            var end = Node(ShaderGraphNodeKind.SubGraphOutput);
            var alternate = Node(ShaderGraphNodeKind.Value);
            alternate.literal = new ShaderParameter { type = ShaderParameterType.Vector, vectorValue = fallback };
            if (mode == "inactive buffer")
            {
                var buffer = Node(ShaderGraphNodeKind.Buffer);
                Link(alternate, buffer, "In"); alternate = buffer;
            }
            Link(mask, branch, "Connected"); Link(alternate, branch, "NotConnected"); Link(branch, end, output.id);
            var first = c.Node(ShaderGraphNodeKind.SubGraph); first.subGraphId = sub.id;
            if (mode is "dangling reroute" or "connected zero")
            {
                var reroute = c.Node(ShaderGraphNodeKind.Reroute);
                c.Connect(reroute, first, input.id);
                if (mode == "connected zero") c.Connect(c.Parameter(0), reroute, "In");
            }
            if (mode is "inactive buffer" or "independent instances") c.Connect(c.Parameter(.125f), first, input.id);
            if (mode == "independent instances")
            {
                var second = c.Node(ShaderGraphNodeKind.SubGraph); second.subGraphId = sub.id;
                var add = c.Node(ShaderGraphNodeKind.Add);
                c.Connect(first, add, "A", output.id); c.Connect(second, add, "B", output.id);
                c.Finish(add, fallback + new Color(.125f, .125f, .125f, .125f));
            }
            else
            {
                var expected = mode == "connected zero" ? Color.clear : mode == "inactive buffer"
                    ? new Color(.125f, .125f, .125f, .125f) : fallback;
                c.Finish(first, expected, output.id);
            }
            yield return c;
        }
    }

    static List<GpuCase> SpherizeCases(TestContext t)
    {
        var cases = new List<GpuCase>();
        // At half the radius, asin(0.5) is pi/6 and sin(pi/4) is sqrt(0.5).
        float pinch = Mathf.Sqrt(.5f);
        foreach (var (label, radius, strength, mapped) in new[]
        {
            ("bulge", .5f, 1f, 1f / 3f), ("pinch", .5f, -1f, pinch),
            ("strong bulge", .5f, 2f, Mathf.Pow(2, -2f / 3f) / 3f),
            ("strong pinch", .5f, -2f, 1 - (1 - pinch) * Mathf.Pow(2, -pinch)),
            ("zero strength", .5f, 0f, .5f), ("zero radius", 0f, 1f, .5f)
        })
        {
            var c = new GpuCase { label = "Spherize UV/" + label };
            var node = c.Node(ShaderGraphNodeKind.Spherize);
            Set(node, "UV", new Vector4(.625f, .625f, 0, 0), ShaderGraphValueType.Float2);
            node.FindInput("UV").source = ShaderGraphInputSource.Value;
            Set(node, "Center", new Vector4(.375f, .625f, 0, 0));
            Scalar(node, "Radius", radius); Scalar(node, "Strength", strength);
            c.Finish(node, new Color(.375f + .5f * mapped, .625f, 0, 1), "UV");
            var cache = Activator.CreateInstance(Find("ShaderGraphTypeCache"), true);
            Call(cache.GetType(), cache, "Prepare", c.graph);
            t.Equal(ShaderGraphValueType.Float2, (ShaderGraphValueType)Call(cache.GetType(), cache, "Output", node, "UV"), c.label + " output type");
            cases.Add(c);
        }

        const float sample = 3.5f / Size;
        foreach (var (label, centerX, radius, strength, expected) in new[]
        {
            ("center", sample, .25f, 0f, 1f),
            ("antialiased edge", sample + .25f, .25f, -2f, .5f),
            ("outside", sample + .375f, .25f, 2f, 0f),
            ("negative radius", sample, -.25f, 1f, 0f)
        })
        {
            var c = new GpuCase { label = "Spherize Mask/" + label };
            var node = c.Node(ShaderGraphNodeKind.Spherize);
            Set(node, "Center", new Vector4(centerX, sample, 0, 0));
            Scalar(node, "Radius", radius); Scalar(node, "Strength", strength);
            c.Finish(node, Gray(expected), "Mask");
            var cache = Activator.CreateInstance(Find("ShaderGraphTypeCache"), true);
            Call(cache.GetType(), cache, "Prepare", c.graph);
            t.Equal(ShaderGraphValueType.Float, (ShaderGraphValueType)Call(cache.GetType(), cache, "Output", node, "Mask"), c.label + " output type");
            cases.Add(c);
        }
        return cases;
    }

    static List<GpuCase> PreviewNandCases(TestContext t)
    {
        var cases = new List<GpuCase>();
        foreach (var (type, value, expected) in new[]
        {
            (ShaderGraphValueType.Float, new Vector4(.25f, 0, 0, 0), Gray(.25f)),
            (ShaderGraphValueType.Float2, new Vector4(.2f, .4f, 0, 0), new Color(.2f, .4f, 0, 1)),
            (ShaderGraphValueType.Float3, new Vector4(.1f, .3f, .6f, 0), new Color(.1f, .3f, .6f, 1)),
            (ShaderGraphValueType.Float4, new Vector4(-.25f, .3f, 1.25f, .4f), new Color(-.25f, .3f, 1.25f, .4f)),
            (ShaderGraphValueType.Color, new Vector4(-.25f, .3f, 1.25f, .4f),
                (Color)Static("HdrUtility", "Decode", new Color(-.25f, .3f, 1.25f, .4f)))
        })
        {
            var c = new GpuCase { label = "Preview/" + type };
            var valueNode = c.Node(ShaderGraphNodeKind.Value);
            var parameterType = type switch
            {
                ShaderGraphValueType.Float2 => ShaderParameterType.Vector2,
                ShaderGraphValueType.Float3 => ShaderParameterType.Vector3,
                ShaderGraphValueType.Float4 => ShaderParameterType.Vector,
                ShaderGraphValueType.Color => ShaderParameterType.Color,
                _ => ShaderParameterType.Float
            };
            Static("ShaderGraphNodes", "SetValueKind", valueNode, parameterType);
            valueNode.literal.floatValue = value.x;
            valueNode.literal.vectorValue = value;
            valueNode.literal.colorValue = value;
            var preview = c.Node(ShaderGraphNodeKind.Preview);
            c.Connect(valueNode, preview, "In");
            c.Finish(preview, expected);
            var cache = Activator.CreateInstance(Find("ShaderGraphTypeCache"), true);
            Call(cache.GetType(), cache, "Prepare", c.graph);
            t.Equal(type == ShaderGraphValueType.Color ? ShaderGraphValueType.Float4 : type,
                (ShaderGraphValueType)Call(cache.GetType(), cache, "Output", preview, "Out"), c.label + " output type");
            ulong before = (ulong)Static("ShaderGraphCompiler", "CodeFingerprint", c.graph);
            preview.previewOutput = "A"; preview.previewHeight = true;
            t.Equal(before, (ulong)Static("ShaderGraphCompiler", "CodeFingerprint", c.graph), c.label + " presentation does not affect compiled graph");
            cases.Add(c);
        }
        foreach (bool a in new[] { false, true })
        foreach (bool b in new[] { false, true })
        {
            var c = new GpuCase { label = $"Nand/{a}/{b}" };
            var nand = c.Node(ShaderGraphNodeKind.Nand);
            Scalar(nand, "A", a ? 1 : 0); Scalar(nand, "B", b ? 1 : 0);
            c.Finish(c.Select(nand), Gray(a && b ? 0 : 1));
            var cache = Activator.CreateInstance(Find("ShaderGraphTypeCache"), true);
            Call(cache.GetType(), cache, "Prepare", c.graph);
            t.Equal(ShaderGraphValueType.Boolean, (ShaderGraphValueType)Call(cache.GetType(), cache, "Output", nand, "Out"),
                c.label + " output type");
            cases.Add(c);
        }
        return cases;
    }

    public static Task<object> Run() => RunCases();
    public static Task<object> RunSpherize() => RunCases(SpherizeCases, "Spherize UV and antialiased Mask");
    public static Task<object> RunPreviewNand() => RunCases(PreviewNandCases, "Preview pass-through and Nand truth table");

    static List<GpuCase> DropdownCases(TestContext t)
    {
        var cases = new List<GpuCase>();
        var light = new Color(.125f, .25f, .375f, .5f);
        var dark = new Color(.625f, .375f, .25f, .125f);
        foreach (string mode in new[] { "default", "selected", "independent instances", "nested" })
        {
            var c = new GpuCase { label = "Dropdown/" + mode };
            var definition = new ShaderGraphSubGraph { name = "Colors" };
            c.graph.subGraphs.Add(definition);
            var output = new ShaderGraphInterfacePort { name = "Result", type = ShaderGraphValueType.Float4 };
            definition.outputs.Add(output);
            var dropdown = new ShaderGraphNode { kind = ShaderGraphNodeKind.Dropdown, dropdownDefault = "dark", dropdownOptions = new()
            {
                new() { id = "light", name = "Light" }, new() { id = "dark", name = "Dark" }, new() { id = "buffered", name = "Buffered" }
            } };
            ShaderGraphNode Value(Color color) => new ShaderGraphNode { kind = ShaderGraphNodeKind.Value,
                literal = new ShaderParameter { type = ShaderParameterType.Vector, vectorValue = color } };
            var a = Value(light); var b = Value(dark);
            var inactive = new ShaderGraphNode { kind = ShaderGraphNodeKind.Buffer };
            var end = new ShaderGraphNode { kind = ShaderGraphNodeKind.SubGraphOutput };
            definition.nodes.AddRange(new[] { dropdown, a, b, inactive, end });
            void Edge(ShaderGraphSubGraph sub, ShaderGraphNode source, ShaderGraphNode target, string input, string port = "Out") =>
                sub.edges.Add(new ShaderGraphEdge { outputNode = source.id, outputPort = port, inputNode = target.id, inputPort = input });
            Edge(definition, a, dropdown, "light"); Edge(definition, b, dropdown, "dark");
            Edge(definition, a, inactive, "In"); Edge(definition, inactive, dropdown, "buffered");
            Edge(definition, dropdown, end, output.id);

            var instance = c.Node(ShaderGraphNodeKind.SubGraph); instance.subGraphId = definition.id;
            var choice = new ShaderGraphDropdownSelection { nodeId = dropdown.id, optionId = "light" };
            ulong defaultStamp = (ulong)Static("ShaderGraphCompiler", "CodeFingerprint", c.graph);
            if (mode is "selected" or "independent instances")
            {
                instance.dropdownSelections = new() { choice };
                t.True(defaultStamp != (ulong)Static("ShaderGraphCompiler", "CodeFingerprint", c.graph), c.label + " invalidates compiled code");
            }
            if (mode == "nested")
            {
                var outer = new ShaderGraphSubGraph { name = "Nested Colors" }; c.graph.subGraphs.Add(outer);
                var external = new ShaderGraphInterfacePort { type = ShaderGraphValueType.Float4 }; outer.outputs.Add(external);
                var inner = new ShaderGraphNode { kind = ShaderGraphNodeKind.SubGraph, subGraphId = definition.id, dropdownSelections = new() { choice } };
                var terminal = new ShaderGraphNode { kind = ShaderGraphNodeKind.SubGraphOutput };
                outer.nodes.Add(inner); outer.nodes.Add(terminal); Edge(outer, inner, terminal, external.id, output.id);
                instance.subGraphId = outer.id; output = external;
            }
            if (mode == "independent instances")
            {
                var other = c.Node(ShaderGraphNodeKind.SubGraph); other.subGraphId = definition.id;
                var add = c.Node(ShaderGraphNodeKind.Add);
                c.Connect(instance, add, "A", output.id); c.Connect(other, add, "B", output.id);
                c.Finish(add, light + dark);
            }
            else c.Finish(instance, mode == "default" ? dark : light, output.id);
            var compilation = Static("ShaderGraphCompiler", "Compile", c.graph, c.root.id, c.port, false);
            t.Equal(0, ((IList)Get(compilation, "buffers")).Count, c.label + " prunes the inactive Buffer before HLSL generation");
            t.Equal(4, definition.edges.Count(e => e.inputNode == dropdown.id || e.outputNode == dropdown.id), c.label + " keeps stored option connections");
            cases.Add(c);
        }
        return cases;
    }

    public static Task<object> RunDropdown() => RunCases(DropdownCases, "Dropdown default, override, independent instances and nested compilation");

    static async Task<object> RunCases(Func<TestContext, List<GpuCase>> focusedCases = null, string description = null)
    {
        var t = new TestContext();
        // Public API only, read without changing build target or encoding settings:
        // https://docs.unity.cn/Documentation/ScriptReference/PlayerSettings.GetNormalMapEncoding.html
        var namedTarget = NamedBuildTarget.FromBuildTargetGroup(BuildPipeline.GetBuildTargetGroup(EditorUserBuildSettings.activeBuildTarget));
        var encoding = PlayerSettings.GetNormalMapEncoding(namedTarget);
        t.True(encoding == NormalMapEncoding.XYZ || encoding == NormalMapEncoding.DXT5nm, "Known normal-map encoding");
        var cases = focusedCases?.Invoke(t) ?? Cases(t, encoding);
        var timer = Stopwatch.StartNew();
        var previousActive = RenderTexture.active; bool previousSrgb = GL.sRGBWrite;
        WhimTexDocument document = null; RenderTexture target = null; Texture2D pixels = null, atlas = null;
        float maxError = 0, maxDifference = 0;
        try
        {
            if (focusedCases == null)
            {
                atlas = new Texture2D(2, 2, TextureFormat.RGBAFloat, false, true) { hideFlags = HideFlags.HideAndDontSave };
                cases.AddRange(ChannelAndFlipbookCases(t, atlas));
                cases.AddRange(GatherCases());
                cases.AddRange(HalftoneCases(t));
                cases.AddRange(FlowMapCases(t));
                cases.AddRange(SampleFlowMapCases());
                cases.AddRange(ConnectionBranchCases());
                ModelChecks(t, cases);
            }
            foreach (var c in cases.Where(c => c.image != null))
                c.image.textureValue = atlas;
            document = ScriptableObject.CreateInstance<WhimTexDocument>(); document.hideFlags = HideFlags.HideAndDontSave;
            document.width = document.height = Size;
            Layer layer = AddLayer(document, cases[0].graph);
            var owner = (ShaderLayerBehaviour)layer.Behaviour;
            target = new RenderTexture(Size, Size, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear) { hideFlags = HideFlags.HideAndDontSave };
            pixels = new Texture2D(Size, Size, TextureFormat.RGBAFloat, false, true) { hideFlags = HideFlags.HideAndDontSave };
            t.True(target.Create(), "Float target allocation");
            var context = Activator.CreateInstance(Find("LayerRenderContext"), new object[] { document, null, Size, Size, 1f, false, false, false });
            var requestType = Find("ShaderProgramRuntime+CompilationRequest"); var vmType = Find("ShaderGraphPreviewVM");
            async Task Until(Func<bool> condition, string label)
            {
                while (!condition())
                {
                    if (timer.Elapsed.TotalSeconds > 50) throw new TimeoutException("Utility suite budget: " + label);
                    await Task.Delay(25);
                }
            }
            Color[] Read()
            {
                var active = RenderTexture.active;
                try { RenderTexture.active = target; pixels.ReadPixels(new Rect(0, 0, Size, Size), 0, 0); pixels.Apply(); return pixels.GetPixels(); }
                finally { RenderTexture.active = active; }
            }
            foreach (var c in cases)
            {
                if (timer.Elapsed.TotalSeconds > 50) throw new TimeoutException("Utility suite budget before " + c.label);
                owner.draftGraph = c.graph;
                using var request = (IDisposable)Activator.CreateInstance(requestType, BindingFlags.Instance | F, null,
                    new object[] { c.graph, c.root.id, c.port, false, false, "Packages/com.dcfapixels.whimtex/ShaderGraph.hlsl", true }, null);
                object[] completed = { null };
                await Until(() => (bool)Call(requestType, request, "TryComplete", completed), c.label + " HLSL");
                using var runtime = (IDisposable)completed[0]; var rt = runtime.GetType();
                CleanDiagnostics(t, (IEnumerable)Get(runtime, "DiagnosticMessages"), c.label + " HLSL");
                Call(rt, runtime, "Bind", c.graph, context, null, true, false);
                Call(rt, runtime, "PrepareCoordinates", layer, context);
                GL.sRGBWrite = false; Call(rt, runtime, "Render", Texture2D.blackTexture, target, context);
                Color[] native = Read();
                IDisposable svm;
                if (c.hybrid)
                    svm = (IDisposable)Call(vmType, null, "BeginHybrid", c.graph, c.root.id, c.port, false, false, false);
                else
                {
                    object[] build = { c.graph, c.root.id, c.port, null };
                    t.True((bool)Call(vmType, null, "TryCreate", build), c.label + " pure SVM build"); svm = (IDisposable)build[3];
                }
                using (svm)
                {
                    t.True(svm != null, c.label + " preview VM");
                    bool useRenderContext = c.hybrid || c.image != null || c.canvas;
                    if (useRenderContext) Call(vmType, svm, "ConfigureHybrid", document, layer, false, true);
                    await Until(() => {
                        bool ready = (bool)Call(vmType, svm, "UpdatePreparation");
                        if ((bool)Get(svm, "Failed"))
                        {
                            var reason = vmType.GetProperty("LastFallbackReason", F | BindingFlags.Static)?.GetValue(null);
                            throw new InvalidOperationException(c.label + " SVM failed: " + reason);
                        }
                        return ready;
                    }, c.label + " SVM preparation");
                    t.True(useRenderContext ? (bool)Call(vmType, svm, "RenderBoundaries", target, context) :
                        (bool)Call(vmType, svm, "Render", target, 0f), c.label + " SVM render");
                    var material = (Material)Get(svm, "material");
                    t.True(material != null, c.label + " SVM material");
                    CleanDiagnostics(t, (IEnumerable)Static("ShaderDiagnostics", "ReadCompiler", material.shader), c.label + " SVM");
                    if (c.hybrid) CleanDiagnostics(t, (IEnumerable)Get(Get(svm, "hybridRuntime"), "DiagnosticMessages"), c.label + " hybrid producer");
                    Color[] vm = Read();
                    if (c.fullTexture) CheckShape(t, c, native, vm, ref maxDifference);
                    else for (int sample = c.expectedPixel == null ? 3 * Size + 3 : 0;
                        sample < (c.expectedPixel == null ? 3 * Size + 4 : native.Length); sample++)
                    {
                        Color expected = c.expectedPixel?.Invoke(sample % Size, sample / Size) ?? c.expected;
                        for (int channel = 0; channel < 4; channel++)
                        {
                            float error = Mathf.Max(Mathf.Abs(native[sample][channel] - expected[channel]), Mathf.Abs(vm[sample][channel] - expected[channel]));
                            float difference = Mathf.Abs(native[sample][channel] - vm[sample][channel]);
                            t.True(float.IsFinite(error) && error <= c.tolerance,
                                $"{c.label} pixel {sample}[{channel}]: expected {expected[channel]:R}, HLSL {native[sample][channel]:R}, SVM {vm[sample][channel]:R}");
                            t.True(float.IsFinite(difference) && difference <= c.tolerance, c.label + " HLSL/SVM difference " + difference);
                            maxError = Mathf.Max(maxError, error); maxDifference = Mathf.Max(maxDifference, difference);
                        }
                    }
                }
            }
        }
        finally
        {
            RenderTexture.active = previousActive; GL.sRGBWrite = previousSrgb;
            if (pixels != null) Object.DestroyImmediate(pixels);
            if (atlas != null) Object.DestroyImmediate(atlas);
            if (target != null) { target.Release(); Object.DestroyImmediate(target); }
            if (document != null) Object.DestroyImmediate(document);
        }
        if (focusedCases != null)
            return TestContext.Result("passed", t.Checks,
                $"{cases.Count} cases, {description}. Max error {maxError:R}, max HLSL/SVM difference {maxDifference:R}.");
        return new TestResult { status = "passed", checks = t.Checks, failures = Array.Empty<string>(),
            message = $"{cases.Count} GPU cases; independent numeric expectations, pure SVM plus one Custom Function hybrid case; channel selection, flipbook color/alpha, Gather Texture 2D channel, neighbor order, wrap and texel offset on a 2x2 texture, Halftone coverage and sampling, Flow Map outputs and loop seams, Sample Flow Map versus an explicit sampling graph on every pixel, full-texture Rounded Polygon/Star AA, Star distance against independent tessellated fillets; clean compiler diagnostics; JSON/native roundtrips, deep snapshots and branch invalidation. Normal encoding {encoding}. Max error {maxError:R}, max HLSL/SVM difference {maxDifference:R}." };
    }

    static void CheckShape(TestContext t, GpuCase c, Color[] native, Color[] svm, ref float maxDifference)
    {
        bool distance = c.port == "Distance";
        var contour = distance && c.root.option == 8 ? StarContour(c.root) : null;
        int nativeAA = 0, svmAA = 0;
        for (int i = 0; i < native.Length; i++)
        {
            for (int channel = 0; channel < 4; channel++)
            {
                float a = native[i][channel], b = svm[i][channel];
                t.True(float.IsFinite(a) && float.IsFinite(b) && (distance || a >= -.0001f && a <= 1.0001f && b >= -.0001f && b <= 1.0001f),
                    c.label + " finite bounded coverage at " + i + "/" + channel);
                float difference = Mathf.Abs(a - b); maxDifference = Mathf.Max(maxDifference, difference);
                t.True(difference <= .002f, c.label + " full-texture HLSL/SVM parity at " + i + "/" + channel + ": " + difference);
            }
            if (native[i].r > .001f && native[i].r < .999f) nativeAA++;
            if (svm[i].r > .001f && svm[i].r < .999f) svmAA++;
            t.Near(1, native[i].a, .0001, c.label + " HLSL alpha"); t.Near(1, svm[i].a, .0001, c.label + " SVM alpha");
            if (contour != null)
            {
                Vector2 half = (Vector2)c.root.FindInput("Size").value * .5f;
                Vector2 p = new Vector2((i % Size + .5f) / Size - .5f, (i / Size + .5f) / Size - .5f);
                float angle = -c.root.FindInput("Rotation").value.x * Mathf.Deg2Rad;
                p = new Vector2(p.x * Mathf.Cos(angle) - p.y * Mathf.Sin(angle), p.x * Mathf.Sin(angle) + p.y * Mathf.Cos(angle));
                p = new Vector2(p.x / half.x, p.y / half.y);
                float expected = ContourDistance(p, contour) * Mathf.Min(half.x, half.y);
                t.Near(expected, native[i].r, .0003, c.label + " independent contour at " + i);
            }
        }
        if (distance) return;
        foreach (var rendered in new[] { native, svm })
        {
            int center = (Size / 2) * Size + Size / 2;
            if (c.root.option != 8 || c.root.FindInput("InnerRadius").value.x >= .1f)
                t.Near(1, rendered[center].r, .0001, c.label + " independent center-inside expectation");
            foreach (int corner in new[] { 0, Size - 1, Size * (Size - 1), Size * Size - 1 })
                t.Near(0, rendered[corner].r, .0001, c.label + " independent corner-outside expectation");
        }
        t.True(nativeAA > 0 && svmAA > 0, c.label + " nonempty antialiased boundary");
    }

    static List<Vector2> StarContour(ShaderGraphNode node)
    {
        int count = Mathf.Clamp(Mathf.RoundToInt(node.FindInput("Sides").value.x), 2, 64) * 2;
        float inner = Mathf.Clamp(node.FindInput("InnerRadius").value.x, .001f, 1);
        float trim = Mathf.Clamp01(node.FindInput("Roundness").value.x) * .5f;
        var vertices = Enumerable.Range(0, count).Select(i => {
            float angle = 2 * Mathf.PI * i / count;
            return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * ((i & 1) == 0 ? 1 : inner);
        }).ToArray();
        var contour = new List<Vector2>();
        float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;
        for (int i = 0; i < count; i++)
        {
            var p = vertices[i]; var u = vertices[(i + count - 1) % count] - p;
            var v = vertices[(i + 1) % count] - p;
            var a = p + u * trim; var b = p + v * trim;
            var nu = new Vector2(-u.y, u.x); var nv = new Vector2(-v.y, v.x);
            if (trim == 0 || Mathf.Abs(Cross(nu, nv)) < 1e-6f ||
                (i & 1) != 0 && Mathf.Abs(Mathf.Cos(2 * Mathf.PI / count) - inner) <= 1e-3f)
            { contour.Add(p); continue; }
            var center = a + nu * (Cross(b - a, nv) / Cross(nu, nv));
            var start = a - center; var end = b - center;
            float angle = Mathf.Atan2(start.y, start.x), sweep = Mathf.Atan2(Cross(start, end), Vector2.Dot(start, end));
            for (int step = 0; step <= 64; step++)
            {
                float phase = angle + sweep * step / 64;
                contour.Add(center + start.magnitude * new Vector2(Mathf.Cos(phase), Mathf.Sin(phase)));
            }
        }
        return contour;
    }
    static float ContourDistance(Vector2 p, List<Vector2> contour)
    {
        float minimum = float.PositiveInfinity; bool inside = false;
        for (int i = 0; i < contour.Count; i++)
        {
            var a = contour[i]; var b = contour[(i + 1) % contour.Count]; var edge = b - a;
            var delta = p - a - edge * Mathf.Clamp01(Vector2.Dot(p - a, edge) / Mathf.Max(edge.sqrMagnitude, 1e-20f));
            minimum = Mathf.Min(minimum, delta.sqrMagnitude);
            if ((a.y > p.y) != (b.y > p.y) && p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y) + a.x) inside = !inside;
        }
        return Mathf.Sqrt(minimum) * (inside ? -1 : 1);
    }
}
