// Pipeline run_script. Append Tests~/Framework/TestApi.cs; no Newtonsoft compile reference.
// All documents, FX, Undo records and TIFF paths are test-owned. Never touches Default registries.
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using DCFApixels.WhimTex;
using UnityEditor;
using UnityEngine;
using WhimTex.Tests;
using Object = UnityEngine.Object;

public static class FxIdentityContractTests
{
    const BindingFlags F = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static object Invoke(MethodInfo method, object owner, params object[] arguments)
    {
        try { return method.Invoke(owner, arguments); }
        catch (TargetInvocationException error) when (error.InnerException != null)
        { System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(error.InnerException).Throw(); throw; }
    }

    sealed class Json
    {
        internal static readonly Type ObjectType = typeof(WhimTexDocumentContract).GetMethod("Upgrade").GetParameters()[0].ParameterType;
        static readonly Type TokenType = ObjectType.Assembly.GetType("Newtonsoft.Json.Linq.JToken", true);
        static readonly Type ValueType = ObjectType.Assembly.GetType("Newtonsoft.Json.Linq.JValue", true);
        static readonly PropertyInfo ItemProperty = TokenType.GetProperty("Item", new[] { typeof(object) });
        internal readonly object Raw;
        internal Json(object raw) { Raw = raw; }
        internal static Json Parse(string text) => new Json(Invoke(ObjectType.GetMethod("Parse", new[] { typeof(string) }), null, text));
        internal static Json Scalar(object value) => new Json(ValueType.GetConstructor(new[] { typeof(object) }).Invoke(new[] { value }));
        internal static bool DeepEquals(Json left, Json right) => (bool)Invoke(TokenType.GetMethod("DeepEquals", new[] { TokenType, TokenType }), null, left?.Raw, right?.Raw);
        internal Json DeepClone() => new Json(Invoke(TokenType.GetMethod("DeepClone", System.Type.EmptyTypes), Raw));
        internal bool Remove(string name) => (bool)Invoke(ObjectType.GetMethod("Remove", new[] { typeof(string) }), Raw, name);
        internal void RemoveAll() => Invoke(ObjectType.GetMethod("RemoveAll", System.Type.EmptyTypes), Raw);
        internal string Type => TokenType.GetProperty("Type").GetValue(Raw).ToString();
        internal int Count => (int)Raw.GetType().GetProperty("Count").GetValue(Raw);
        internal IEnumerable<string> PropertyNames()
        {
            var properties = (System.Collections.IEnumerable)Invoke(ObjectType.GetMethod("Properties", System.Type.EmptyTypes), Raw);
            foreach (var property in properties)
                yield return (string)property.GetType().GetProperty("Name").GetValue(property);
        }
        public Json this[object key]
        {
            get { var value = ItemProperty.GetValue(Raw, new[] { key }); return value == null ? null : new Json(value); }
            set => ItemProperty.SetValue(Raw, value?.Raw, new[] { key });
        }
        public override string ToString() => Raw.ToString();
        public static implicit operator Json(string value) => Scalar(value);
        public static implicit operator Json(int value) => Scalar(value);
        public static implicit operator Json(double value) => Scalar(value);
        public static implicit operator Json(bool value) => Scalar(value);
        public static explicit operator int(Json value) => Convert.ToInt32(ValueType.GetProperty("Value").GetValue(value.Raw));
        public static explicit operator double(Json value) => Convert.ToDouble(ValueType.GetProperty("Value").GetValue(value.Raw));
        public static explicit operator string(Json value) => value == null || value.Type == "Null" ? null : (string)ValueType.GetProperty("Value").GetValue(value.Raw);
    }

    static void SameJson(TestContext t, Json expected, Json actual, string label)
    {
        bool equal = Json.DeepEquals(expected, actual);
        t.True(equal, equal ? label : label + "\n" + JsonDifferences(expected, actual));
    }

    static string JsonDifferences(Json expected, Json actual)
    {
        const int limit = 8;
        var differences = new List<string>();
        string Brief(Json value)
        {
            if (value == null) return "<missing>";
            if (value.Type == "Object") return "Object(" + value.Count + " properties)";
            if (value.Type == "Array") return "Array(" + value.Count + " items)";
            string text = value.ToString().Replace("\r", "\\r").Replace("\n", "\\n").Replace("\t", "\\t");
            if (text.Length > 160) text = text.Substring(0, 160) + "...";
            return value.Type + ": " + (value.Type == "Null" ? "null" : text);
        }
        void Difference(string path, string left, string right)
        {
            if (differences.Count < limit) differences.Add(path + ": expected " + left + "; actual " + right);
        }
        void Visit(Json left, Json right, string path)
        {
            if (differences.Count >= limit || Json.DeepEquals(left, right)) return;
            if (left == null || right == null || left.Type != right.Type)
            { Difference(path, Brief(left), Brief(right)); return; }
            if (left.Type == "Object")
            {
                var names = new HashSet<string>(StringComparer.Ordinal);
                foreach (string name in left.PropertyNames())
                {
                    names.Add(name); Visit(left[name], right[name], path + "." + name);
                    if (differences.Count >= limit) return;
                }
                foreach (string name in right.PropertyNames())
                {
                    if (!names.Contains(name)) Visit(null, right[name], path + "." + name);
                    if (differences.Count >= limit) return;
                }
                return;
            }
            if (left.Type == "Array")
            {
                if (left.Count != right.Count) Difference(path + ".length", left.Count.ToString(), right.Count.ToString());
                for (int i = 0; i < Math.Max(left.Count, right.Count) && differences.Count < limit; i++)
                    Visit(i < left.Count ? left[i] : null, i < right.Count ? right[i] : null, path + "[" + i + "]");
                return;
            }
            Difference(path, Brief(left), Brief(right));
        }
        Visit(expected, actual, "$");
        return "First differences (up to " + limit + "):\n" + string.Join("\n", differences);
    }

    sealed class Owned : IDisposable
    {
        readonly List<Object> objects = new List<Object>();
        readonly RenderTexture previous = RenderTexture.active;
        readonly bool srgb = GL.sRGBWrite;
        string folder;
        internal T Track<T>(T value) where T : Object { objects.Add(value); return value; }
        internal string Folder()
        {
            if (folder != null) return folder;
            string name = "__WhimTexFxIdentity_" + Guid.NewGuid().ToString("N");
            string candidate = "Assets/" + name;
            if (Directory.Exists(candidate) || File.Exists(candidate + ".meta")) throw new IOException("Owned fixture path already exists.");
            string guid = AssetDatabase.CreateFolder("Assets", name);
            if (string.IsNullOrEmpty(guid)) throw new IOException("Cannot create owned TIFF fixture folder.");
            folder = candidate;
            return folder;
        }
        public void Dispose()
        {
            try
            {
                foreach (var obj in objects) if (obj != null) Undo.ClearUndo(obj);
                // Documents own their Drawing textures and embedded FX; fallback entries handle partial setup.
                foreach (var obj in objects) if (obj is WhimTexDocument && obj != null) Object.DestroyImmediate(obj);
                foreach (var obj in objects) if (obj != null) Object.DestroyImmediate(obj);
            }
            finally
            {
                RenderTexture.active = previous; GL.sRGBWrite = srgb;
                if (folder != null && !AssetDatabase.DeleteAsset(folder) && Directory.Exists(folder))
                    throw new IOException("Failed to remove owned TIFF fixture: " + folder);
            }
        }
    }

    static object Call(object owner, string name, params object[] arguments)
    {
        Type type = owner as Type ?? owner.GetType();
        return Invoke(type.GetMethod(name, F) ?? throw new MissingMethodException(type.FullName, name), owner is Type ? null : owner, arguments);
    }
    static Type Model(string name) => typeof(ShaderFX).Assembly.GetType("DCFApixels.WhimTex." + name, true);
    static ShaderProgram Program(ShaderFX fx) => (ShaderProgram)typeof(ShaderFX).GetProperty("Program", F).GetValue(fx);
    static Json Full(WhimTexDocument document) => Json.Parse(WhimTexDocumentJson.Write(document,
        new WhimTexJsonWriteOptions { Mode = WhimTexJsonWriteMode.Full }).Json);
    static Json ProgramJson(ShaderFX fx) => new Json(Call(typeof(WhimTexDocumentJson), "ShaderProgramSnapshot", Program(fx), null, null));
    static ShaderParameter Copy(ShaderParameter parameter) => (ShaderParameter)Call(parameter, "Copy");
    static ShaderGraph CopyGraph(ShaderGraph graph) => (ShaderGraph)Call(typeof(WhimTexDocumentJson), "ReadShaderGraph",
        Call(typeof(WhimTexDocumentJson), "ShaderGraphSnapshot", graph, null));

    sealed class Fixture
    {
        internal WhimTexDocument Document;
        internal Layer First, Second, ShaderLayer;
        internal ShaderFX Code, Graph;
    }

    static Layer Add(WhimTexDocument document, LayerBehaviour behaviour, string name)
    {
        var layer = new Layer(behaviour) { layerName = name };
        Call(layer, "AssignNewId"); document.layers.Add(layer); return layer;
    }

    static ShaderGraph GraphFixture(string label)
    {
        var graph = ShaderGraph.CreateDefault();
        graph.parameters[0].colorValue = new Color(.125f, .375f, .625f, .75f);
        var enabled = new ShaderParameter { name = "_Enabled", type = ShaderParameterType.Toggle, floatValue = 1 };
        graph.parameters.Add(enabled);
        var node = (ShaderGraphNode)Call(Model("ShaderGraphNodes"), "Create", ShaderGraphNodeKind.Parameter, new Vector2(60, 240));
        node.parameterId = enabled.id; graph.nodes.Add(node);
        // The common layout normalizer prevents an empty factory layout from becoming
        // an apparent persistence change when a reader materializes parameter rows.
        Call(Model("ShaderGraphParameterLayout"), "Normalize", graph);
        graph.parameterLayout = new List<ShaderGraphParameterItem> {
            new ShaderGraphParameterItem { kind = ShaderContainerKind.Group, title = "Owned controls",
                containerId = 1, headerParameterId = enabled.id, children = graph.parameterLayout }
        };
        Call(Model("ShaderGraphParameterLayout"), "Validate", graph);
        graph.notes.Add(new ShaderGraphNote { title = label, contents = "Stored authoring state", position = new Vector2(17, 29) });
        return graph;
    }

    static ShaderProgram ProgramFixture(ShaderProgramMode mode)
    {
        const string declarations = "// @param float _Gain = 0.625\n// @param float _Bias = 0.125\n";
        string working = declarations + "float4 ApplyFX(float4 color) { return color * _Gain + _Bias; }";
        string draft = declarations + "// unapplied owned draft\nfloat4 ApplyFX(float4 color) { return color * _Gain - _Bias; }";
        var values = (List<ShaderParameter>)Call(Model("ShaderMetadata"), "Parse", working, false, null);
        values[0].floatValue = .8125f; values[1].floatValue = .0625f;
        var workingValues = new List<ShaderParameter>();
        foreach (var parameter in values) workingValues.Add(Copy(parameter));
        workingValues[0].floatValue = .4375f;
        var graph = GraphFixture("Draft Graph");
        var workingGraph = CopyGraph(graph);
        workingGraph.notes[0].title = "Working Graph";
        workingGraph.parameters[0].colorValue = new Color(.75f, .5f, .25f, .625f);
        return new ShaderProgram { mode = mode, draftCode = draft, workingCode = working,
            draftCodeParameters = values, workingCodeParameters = workingValues,
            draftGraph = graph, workingGraph = workingGraph };
    }

    static Fixture Create(Owned owned, bool prepare = false)
    {
        var document = owned.Track(ScriptableObject.CreateInstance<WhimTexDocument>());
        document.hideFlags = HideFlags.HideAndDontSave; document.width = 12; document.height = 8;
        document.outputSrgb = false; document.outputFilter = FilterMode.Point;
        var fixture = new Fixture { Document = document };
        fixture.First = Add(document, new ColorFillLayerBehaviour { color = new Color(.25f, .5f, .75f, 1) }, "Same display name");
        fixture.Second = Add(document, new ColorFillLayerBehaviour { color = new Color(.75f, .25f, .5f, .5f) }, "Same display name");
        fixture.Code = owned.Track((ShaderFX)Call(document, "AddEmbeddedShaderFX", fixture.First));
        fixture.Graph = owned.Track((ShaderFX)Call(document, "AddEmbeddedShaderFX", fixture.First));
        fixture.Code.name = fixture.Graph.name = "Same FX name";
        Call(fixture.Code, "ReplaceProgram", ProgramFixture(ShaderProgramMode.Code));
        Call(fixture.Graph, "ReplaceProgram", ProgramFixture(ShaderProgramMode.Graph));
        fixture.Graph.Active = false;
        fixture.Second.fx.Add(fixture.Graph); fixture.Second.fx.Add(fixture.Code);
        var layerProgram = ProgramFixture(ShaderProgramMode.Code);
        // Match ShaderLayerBehaviour.DefaultCode's public layer signature explicitly.
        layerProgram.draftCode = layerProgram.draftCode.Replace("ApplyFX(float4 color)", "ApplyFX(PinnedUV uv, float4 color)");
        layerProgram.workingCode = layerProgram.workingCode.Replace("ApplyFX(float4 color)", "ApplyFX(PinnedUV uv, float4 color)");
        fixture.ShaderLayer = Add(document, new ShaderLayerBehaviour { program = layerProgram }, "Shader owner");
        fixture.ShaderLayer.enabled = false;
        Call(document, "NormalizeModel");
        if (prepare)
        {
            foreach (var layer in document.layers)
                foreach (var fx in layer.fx)
                    if (fx != null && !(bool)Call(fx, "PrepareWorkingProgram"))
                        throw new InvalidOperationException("Owned FX programs did not prepare for persistence.");
            var shader = (ShaderLayerBehaviour)fixture.ShaderLayer.Behaviour;
            if (!(bool)Call(shader, "PrepareWorkingProgram", document)) throw new InvalidOperationException("Owned Shader program did not prepare.");
        }
        return fixture;
    }

    static void CheckState(TestContext t, Fixture fixture)
    {
        var code = Program(fixture.Code); var graph = Program(fixture.Graph);
        t.True(!string.IsNullOrWhiteSpace(fixture.Code.Id) && fixture.Code.Id != fixture.Graph.Id, "Distinct FX have distinct stable IDs");
        t.Equal(ShaderProgramMode.Code, code.mode, "Code is active on first FX");
        t.Equal(ShaderProgramMode.Graph, graph.mode, "Graph is active on second FX");
        t.True(!fixture.Graph.Active, "Graph FX is disabled without losing its state");
        foreach (var program in new[] { code, graph })
        {
            t.True(program.draftCode != program.workingCode, "Draft and working Code are distinct");
            t.True(program.draftGraph != null && program.workingGraph != null, "Both Graph snapshots are present");
            t.True(program.draftCodeParameters.Count == 2 && program.workingCodeParameters.Count == 2, "Both Code parameter snapshots are present");
            for (int i = 0; i < 2; i++) t.Equal(program.draftCodeParameters[i].id, program.workingCodeParameters[i].id, "Code snapshots share logical parameter identity " + i);
            t.Equal(program.draftGraph.parameters[0].id, program.workingGraph.parameters[0].id, "Graph snapshots share logical parameter identity");
        }
    }

    static Dictionary<string, Json> Records(TestContext t, Json root)
    {
        var records = new Dictionary<string, Json>(StringComparer.Ordinal);
        var refs = new List<string>();
        void Visit(Json layers)
        {
            for (int i = 0; i < layers.Count; i++)
            {
                var effects = layers[i]["fx"];
                if (effects?.Type == "Array") for (int j = 0; j < effects.Count; j++)
                {
                    var fx = effects[j];
                    if (fx["ref"] != null)
                    {
                        t.Equal(1, fx.Count, "Repeated FX is exactly {ref:id}");
                        refs.Add((string)fx["ref"]); continue;
                    }
                    t.Equal(fx["formerIds"] == null ? 4 : 5, fx.Count, "FX record contains owner data and optional identity aliases");
                    t.True(fx["id"]?.Type == "String" && fx["name"]?.Type == "String" &&
                        fx["active"]?.Type == "Boolean" && fx["program"]?.Type == "Object", "Canonical FX field types");
                    t.True(fx["fxVersion"] == null && fx["$type"] == null && fx["$id"] == null &&
                        fx["$name"] == null && fx["shaderKey"] == null && fx["$ref"] == null, "FX emits no version or legacy/internal metadata");
                    string id = (string)fx["id"];
                    t.True(!records.ContainsKey(id), "Writer emits each FX definition once: " + id);
                    records.Add(id, fx);
                }
                if (layers[i]["children"]?.Type == "Array") Visit(layers[i]["children"]);
            }
        }
        Visit(root["layers"]);
        foreach (string id in refs) t.True(records.ContainsKey(id), "Every reference resolves to a document FX: " + id);
        t.Equal(4, records.Count, "Fixture has four independent FX definitions"); t.Equal(0, refs.Count, "Writer never emits shared references");
        return records;
    }

    static ShaderFX Find(WhimTexDocument document, string id)
    {
        foreach (var layer in document.layers) foreach (var fx in layer.fx) if (fx.Id == id) return fx;
        throw new InvalidOperationException("Missing fixture FX " + id);
    }

    public static string RunJson() => TestContext.Run("FX stable identity, canonical records and all program states", t =>
    {
        using var owned = new Owned(); var fixture = Create(owned); CheckState(t, fixture);
        var original = Full(fixture.Document); var records = Records(t, original);
        t.Equal(fixture.Code.Id, (string)original["layers"][0]["fx"][0]["id"], "FX ID is its stable public identity");
        SameJson(t, ProgramJson(fixture.Code), records[fixture.Code.Id]["program"], "Code FX writes all four program snapshots");
        SameJson(t, ProgramJson(fixture.Graph), records[fixture.Graph.Id]["program"], "Disabled Graph FX writes active and inactive snapshots");
        foreach (WhimTexJsonWriteMode mode in Enum.GetValues(typeof(WhimTexJsonWriteMode)))
        {
            string json = WhimTexDocumentJson.Write(fixture.Document, new WhimTexJsonWriteOptions { Mode = mode }).Json;
            using var read = WhimTexDocumentJson.Read(json, false);
            SameJson(t, original, Full(read.Document), "Lossless FX and parameter identity across " + mode);
            t.True(!ReferenceEquals(read.Document.layers[0].fx[0], read.Document.layers[1].fx[1]), "Independent Code identity after " + mode);
            t.True(!ReferenceEquals(read.Document.layers[0].fx[1], read.Document.layers[1].fx[0]), "Independent Graph identity after " + mode);
        }
        fixture.Document.layers.Reverse(); fixture.First.fx.Reverse(); fixture.Second.fx.Reverse();
        fixture.Code.name = "Renamed Code FX";
        Program(fixture.Code).draftCodeParameters.Reverse();
        var reordered = Full(fixture.Document); var after = Records(t, reordered);
        t.True(after.ContainsKey(fixture.Code.Id) && after.ContainsKey(fixture.Graph.Id), "Layer/FX reorder does not renumber IDs");
        t.Equal((string)records[fixture.Code.Id]["program"]["draftCodeParameters"][0]["id"],
            (string)after[fixture.Code.Id]["program"]["draftCodeParameters"][1]["id"], "Parameter identity survives declaration reorder");
        using var reopened = WhimTexDocumentJson.Read(reordered.ToString(), false);
        SameJson(t, reordered, Full(reopened.Document), "Reordered identities reopen exactly");
    });

    static void Reject(TestContext t, Json root, string label)
    {
        Exception caught = null;
        try { using var read = WhimTexDocumentJson.Read(root.ToString(), false); }
        catch (Exception error) when (error is WhimTexDocumentException || error is FormatException || error is ArgumentException) { caught = error; }
        t.True(caught != null, label + " must reject input");
        t.True(!string.IsNullOrWhiteSpace(caught.Message), label + " supplies a diagnostic");
    }

    public static string RunMigration() => TestContext.Run("Shared v1 FX migrate to independent owners with stable parameter addresses", t =>
    {
        using var owned = new Owned(); var fixture = Create(owned);
        var legacy = Full(fixture.Document);
        legacy["layers"][1]["layerVersion"] = 1;
        legacy["layers"][1]["fx"][0] = Json.Parse("{\"ref\":\"" + fixture.Graph.Id + "\"}");
        legacy["layers"][1]["fx"][1] = Json.Parse("{\"ref\":\"" + fixture.Code.Id + "\"}");
        string original = legacy.ToString();
        using var first = WhimTexDocumentJson.Read(original, false);
        using var second = WhimTexDocumentJson.Read(original, false);
        var document = first.Document;
        var code = document.layers[1].fx[1]; var graph = document.layers[1].fx[0];
        t.True(code.Id != fixture.Code.Id && graph.Id != fixture.Graph.Id, "Repeated references acquire distinct permanent IDs");
        t.Equal(code.Id, second.Document.layers[1].fx[1].Id, "Migration ID is deterministic across reads");
        t.Equal(graph.Id, second.Document.layers[1].fx[0].Id, "Graph migration ID is deterministic");
        t.True(!ReferenceEquals(code, document.layers[0].fx[0]) && !ReferenceEquals(Program(code), Program(document.layers[0].fx[0])), "Program and FX objects belong to one owner");
        SameJson(t, ProgramJson(fixture.Code), ProgramJson(code), "All Code values, dormant Graph and links survive migration");
        SameJson(t, ProgramJson(fixture.Graph), ProgramJson(graph), "Disabled Graph, groups, references and dormant Code survive migration");
        t.True(!graph.Active, "Disabled state survives");
        string parameterId = Program(code).draftCodeParameters[0].id;
        var address = new ShaderParameterAddress(fixture.Second.Id, fixture.Code.Id, parameterId);
        Resolve(t, address, document, Program(code).draftCodeParameters[0], "Old owner-scoped address resolves independent instance");
        var graphId = Program(graph).draftGraph.parameters[0].id;
        Resolve(t, new ShaderParameterAddress(fixture.Second.Id, fixture.Graph.Id, graphId), document,
            Program(graph).draftGraph.parameters[0], "Graph parameter identity remains linked");
        var canonical = Full(document); Records(t, canonical);
        t.Equal(1, (int)canonical["documentVersion"], "Root stays at its minimum version");
        t.Equal(1, (int)canonical["layers"][0]["layerVersion"], "Plain independent FX retains layer v1");
        t.Equal(2, (int)canonical["layers"][1]["layerVersion"], "Identity aliases require layer v2");
        t.Equal(original, legacy.ToString(), "Migration never modifies original input");
        Call(document, "NormalizeModel"); Call(document, "NormalizeModel");
        t.True(ReferenceEquals(code, document.layers[1].fx[1]), "Repeated normalization does not clone independent FX again");
        SameJson(t, canonical, Full(document), "Normalization preserves IDs, aliases and values");

        using var container = new WhimTexDocumentContainer();
        // Independent old model framing: do not obtain the legacy bytes from the new writer.
        var legacyBytes = System.Text.Encoding.UTF8.GetBytes("WTDocument\0" + original);
        var legacyRead = Call(Model("WhimTexDocumentSerializer"), "Deserialize", legacyBytes, container, typeof(WhimTexDocument), null, false);
        var legacyDocument = owned.Track((WhimTexDocument)legacyRead.GetType().GetProperty("Model", F).GetValue(legacyRead));
        SameJson(t, canonical, Full(legacyDocument), "Old TIFF model framing runs the same ownership migration");
        t.True(address.TryResolve(legacyDocument, out var legacyParameter) && legacyParameter.id == parameterId,
            "Legacy model migration retains the old parameter address");
        var bytes = (byte[])Call(Model("WhimTexDocumentSerializer"), "Serialize", document, container);
        var loadedResult = Call(Model("WhimTexDocumentSerializer"), "Deserialize", bytes, container, typeof(WhimTexDocument), null, false);
        var loaded = owned.Track((WhimTexDocument)loadedResult.GetType().GetProperty("Model", F).GetValue(loadedResult));
        SameJson(t, canonical, Full(loaded), "Binary persistence retains v2 aliases and all snapshots");
        t.True(address.TryResolve(loaded, out var parameter) && parameter.id == parameterId, "Old address survives binary reopen");

        var loadedFx = owned.Track(loaded.layers[1].fx[1]);
        Undo.IncrementCurrentGroup();
        Undo.RegisterCompleteObjectUndo(new Object[] { loaded, loadedFx }, "Owned migrated FX value");
        parameter.floatValue = .123f; loadedFx.name = "Independent edit";
        Undo.FlushUndoRecordObjects();
        t.True(Program(loaded.layers[0].fx[0]).draftCodeParameters[0].floatValue != .123f, "Edit cannot change another owner's value");
        Undo.PerformUndo();
        t.True(address.TryResolve(loaded, out var undone) && undone.floatValue == .8125f, "Undo preserves old address and restores value");
        Undo.PerformRedo();
        t.True(address.TryResolve(loaded, out var redone) && redone.floatValue == .123f, "Redo preserves old address and edited value");
        Undo.IncrementCurrentGroup();
        using var jsonRead = WhimTexDocumentJson.Read(Full(loaded).ToString(), false);
        t.True(address.TryResolve(jsonRead.Document, out var reopened) && reopened.floatValue == .123f, "Redo then JSON reopen retains alias and edited value");

        var malformed = canonical.DeepClone(); malformed["layers"][1]["layerVersion"] = 1;
        Reject(t, malformed, "Aliases cannot be mislabeled as layer v1");
        malformed = canonical.DeepClone(); malformed["layers"][1]["fx"][1] = Json.Parse("{\"ref\":\"" + fixture.Code.Id + "\"}");
        Reject(t, malformed, "New v2 cannot encode shared references");
        malformed = canonical.DeepClone(); malformed["layers"][1]["fx"][1]["formerIds"] = Json.Parse("{\"bad\":1}");
        Reject(t, malformed, "Alias shape must be a bounded list");
        malformed = canonical.DeepClone(); malformed["layers"][1]["fx"][1]["formerIds"] = Json.Parse("{\"ids\":[\"" + code.Id + "\"]}")["ids"];
        Reject(t, malformed, "Alias cannot equal canonical ID");
    });

    public static string RunValidation() => TestContext.Run("FX forward references and malformed identities", t =>
    {
        using var owned = new Owned(); var fixture = Create(owned); var baseline = Full(fixture.Document);
        var forward = baseline.DeepClone(); var definition = forward["layers"][0]["fx"][0].DeepClone();
        forward["layers"][0]["fx"][0] = Json.Parse("{\"ref\":\"" + fixture.Code.Id + "\"}");
        forward["layers"][1]["fx"][1] = definition;
        using (var read = WhimTexDocumentJson.Read(forward.ToString(), false))
        {
            t.True(!ReferenceEquals(read.Document.layers[0].fx[0], read.Document.layers[1].fx[1]), "Forward reference migrates to an independent instance");
            SameJson(t, ProgramJson(fixture.Code), ProgramJson(read.Document.layers[0].fx[0]), "Forward migration preserves all program state");
        }
        var cases = new List<(string, Action<Json>)> {
            ("Duplicate conflicting FX ID", root => root["layers"][0]["fx"][1]["id"] = fixture.Code.Id),
            ("Duplicate identical FX definition", root => root["layers"][1]["fx"][1] = root["layers"][0]["fx"][0].DeepClone()),
            ("Unknown FX reference", root => root["layers"][1]["fx"][1]["ref"] = Guid.NewGuid().ToString("N")),
            ("Layer ID is not an FX reference", root => root["layers"][1]["fx"][1]["ref"] = fixture.First.Id),
            ("Reference cannot carry editable fields", root => root["layers"][1]["fx"][1] = Json.Parse("{\"ref\":\"" + fixture.Code.Id + "\",\"active\":false}")),
            ("Reference cannot also define identity", root => root["layers"][1]["fx"][1]["id"] = fixture.Code.Id),
            ("Unknown FX field", root => root["layers"][0]["fx"][0]["unknown"] = 1),
            ("No FX version field", root => root["layers"][0]["fx"][0]["fxVersion"] = 1),
            ("No internal ShaderKey field", root => root["layers"][0]["fx"][0]["shaderKey"] = fixture.Code.Id),
            ("No legacy FX discriminator", root => root["layers"][0]["fx"][0]["$type"] = "ShaderFX"),
            ("Unknown program field", root => root["layers"][0]["fx"][0]["program"]["unknown"] = 1),
            ("Unknown parameter field", root => root["layers"][0]["fx"][0]["program"]["draftCodeParameters"][0]["unknown"] = 1),
            ("Duplicate Code parameter ID", root => root["layers"][0]["fx"][0]["program"]["draftCodeParameters"][1]["id"] =
                root["layers"][0]["fx"][0]["program"]["draftCodeParameters"][0]["id"].DeepClone()),
            ("Duplicate Graph parameter ID", root => root["layers"][0]["fx"][1]["program"]["draftGraph"]["parameters"][1]["id"] =
                root["layers"][0]["fx"][1]["program"]["draftGraph"]["parameters"][0]["id"].DeepClone())
        };
        foreach (var test in cases)
        { var malformed = baseline.DeepClone(); test.Item2(malformed); Reject(t, malformed, test.Item1); }
        foreach (var invalid in new[] { Json.Scalar(null), Json.Scalar(""), Json.Scalar(" "), Json.Scalar(17) })
        {
            var malformed = baseline.DeepClone(); malformed["layers"][0]["fx"][0]["id"] = invalid.DeepClone();
            Reject(t, malformed, "Invalid FX id " + invalid.Type);
            malformed = baseline.DeepClone(); malformed["layers"][1]["fx"][1]["ref"] = invalid.DeepClone();
            Reject(t, malformed, "Invalid FX ref " + invalid.Type);
        }
        SameJson(t, baseline, Full(fixture.Document), "Malformed reads leave owned source unchanged");
    });

    static void Resolve(TestContext t, ShaderParameterAddress address, WhimTexDocument document,
        ShaderParameter expected, string label, ShaderProgramMode? mode = null)
    {
        ShaderParameter actual;
        bool found = mode.HasValue ? address.TryResolve(document, mode.Value, out actual) : address.TryResolve(document, out actual);
        t.True(found && ReferenceEquals(expected, actual), label);
    }

    static void NotResolved(TestContext t, ShaderParameterAddress address, WhimTexDocument document, string label)
    {
        t.True(!address.TryResolve(document, out var result) && result == null, label);
    }

    public static string RunAddresses() => TestContext.Run("Shader parameter addresses use owner IDs and explicit mode", t =>
    {
        using var owned = new Owned(); var fixture = Create(owned);
        var program = Program(fixture.Code); var parameter = program.draftCodeParameters[0];
        var address = new ShaderParameterAddress(fixture.First.Id, fixture.Code.Id, parameter.id);
        t.Equal(fixture.First.Id, address.LayerId, "Address stores layer identity");
        t.Equal(fixture.Code.Id, address.FxId, "Address stores FX identity");
        t.Equal(parameter.id, address.ParameterId, "Address stores parameter identity");
        Resolve(t, address, fixture.Document, parameter, "Active Code draft resolves by identity");
        Resolve(t, new ShaderParameterAddress(fixture.Second.Id, fixture.Code.Id, parameter.id), fixture.Document, Program(fixture.Second.fx[1]).draftCodeParameters[0], "Legacy address resolves to independent owner");
        fixture.Document.layers.Reverse(); fixture.First.fx.Reverse(); program.draftCodeParameters.Reverse();
        fixture.Code.name = "Renamed"; fixture.First.layerName = "Renamed"; parameter.name = "_Renamed";
        Resolve(t, address, fixture.Document, parameter, "Reorder and display-name edits do not change the address");
        var graphParameter = program.draftGraph.parameters[0];
        var graphAddress = new ShaderParameterAddress(fixture.First.Id, fixture.Code.Id, graphParameter.id);
        NotResolved(t, graphAddress, fixture.Document, "Inactive Graph parameter does not accidentally resolve in Code");
        Resolve(t, graphAddress, fixture.Document, graphParameter, "Explicit inactive Graph draft resolves", ShaderProgramMode.Graph);
        program.mode = ShaderProgramMode.Graph;
        Resolve(t, graphAddress, fixture.Document, graphParameter, "Active mode switch selects Graph draft");
        NotResolved(t, address, fixture.Document, "Code address does not fall back to inactive data");
        Resolve(t, address, fixture.Document, parameter, "Explicit Code resolves inactive draft, not working snapshot", ShaderProgramMode.Code);

        var shader = (ShaderLayerBehaviour)fixture.ShaderLayer.Behaviour;
        var shaderParameter = shader.program.draftCodeParameters[0];
        var shaderAddress = new ShaderParameterAddress(fixture.ShaderLayer.Id, null, shaderParameter.id);
        Resolve(t, shaderAddress, fixture.Document, shaderParameter, "Null FX ID addresses Shader-layer program");
        var inactive = shader.program.draftGraph.parameters[0];
        Resolve(t, new ShaderParameterAddress(fixture.ShaderLayer.Id, null, inactive.id), fixture.Document, inactive,
            "Shader-layer inactive Graph draft resolves explicitly", ShaderProgramMode.Graph);
        NotResolved(t, new ShaderParameterAddress(fixture.First.Id, null, shaderParameter.id), fixture.Document, "Ordinary layer has no Shader-layer program");
        NotResolved(t, new ShaderParameterAddress(fixture.ShaderLayer.Id, fixture.Code.Id, parameter.id), fixture.Document, "FX must actually belong to the addressed layer");
        foreach (string wrong in new[] { fixture.Code.name, "0", Guid.NewGuid().ToString("N") })
            NotResolved(t, new ShaderParameterAddress(fixture.First.Id, wrong, parameter.id), fixture.Document, "FX names and indices never resolve: " + wrong);
        foreach (string wrong in new[] { shaderParameter.name, "0", Guid.NewGuid().ToString("N") })
            NotResolved(t, new ShaderParameterAddress(fixture.ShaderLayer.Id, null, wrong), fixture.Document, "Parameter names and indices never resolve: " + wrong);
        NotResolved(t, new ShaderParameterAddress("missing-layer", fixture.Code.Id, parameter.id), fixture.Document, "Missing owner does not resolve");
        NotResolved(t, address, null, "Null document does not resolve");
        NotResolved(t, default(ShaderParameterAddress), fixture.Document, "Default address does not resolve");
    });

    static Dictionary<string, string> CheckRenewedParameters(TestContext t, ShaderProgram source, ShaderProgram copy)
    {
        var map = new Dictionary<string, string>(StringComparer.Ordinal); var allocated = new HashSet<string>(StringComparer.Ordinal);
        void Parameters(List<ShaderParameter> before, List<ShaderParameter> after, string label)
        {
            t.Equal(before.Count, after.Count, label + " parameter count");
            for (int i = 0; i < before.Count; i++)
            {
                var oldParameter = before[i]; var newParameter = after[i];
                t.Equal(oldParameter.name, newParameter.name, label + " parameter name " + i);
                t.True(!ReferenceEquals(oldParameter, newParameter), label + " owns parameter object " + i);
                t.True(!string.IsNullOrWhiteSpace(newParameter.id) && oldParameter.id != newParameter.id, label + " renews ID " + i);
                if (map.TryGetValue(oldParameter.id, out var mapped)) t.Equal(mapped, newParameter.id, label + " shares logical ID across snapshots " + i);
                else { t.True(allocated.Add(newParameter.id), "Renewed IDs do not collide"); map.Add(oldParameter.id, newParameter.id); }
            }
        }
        Parameters(source.draftCodeParameters, copy.draftCodeParameters, "Draft Code");
        Parameters(source.workingCodeParameters, copy.workingCodeParameters, "Working Code");
        Parameters(source.draftGraph.parameters, copy.draftGraph.parameters, "Draft Graph");
        Parameters(source.workingGraph.parameters, copy.workingGraph.parameters, "Working Graph");
        void Graph(ShaderGraph before, ShaderGraph after, string label)
        {
            t.Equal(before.nodes.Count, after.nodes.Count, label + " node count");
            for (int i = 0; i < before.nodes.Count; i++)
            {
                t.Equal(before.nodes[i].kind, after.nodes[i].kind, label + " node kind");
                if (before.nodes[i].kind == ShaderGraphNodeKind.Parameter)
                    t.Equal(map[before.nodes[i].parameterId], after.nodes[i].parameterId, label + " remaps Parameter node " + i);
            }
            void Layout(List<ShaderGraphParameterItem> left, List<ShaderGraphParameterItem> right)
            {
                t.Equal(left.Count, right.Count, label + " layout count");
                for (int i = 0; i < left.Count; i++)
                {
                    if (!string.IsNullOrEmpty(left[i].parameterId))
                        t.Equal(map[left[i].parameterId], right[i].parameterId, label + " remaps layout parameter");
                    if (!string.IsNullOrEmpty(left[i].headerParameterId))
                        t.Equal(map[left[i].headerParameterId], right[i].headerParameterId, label + " remaps group header parameter");
                    if (left[i].children != null) Layout(left[i].children, right[i].children);
                }
            }
            Layout(before.parameterLayout, after.parameterLayout);
        }
        Graph(source.draftGraph, copy.draftGraph, "Draft Graph"); Graph(source.workingGraph, copy.workingGraph, "Working Graph");
        return map;
    }

    static void RestoreParameterIds(Json token, Dictionary<string, string> reverse)
    {
        // Normalize only renewed parameter identities for a semantic equality assertion.
        // Production data is never changed; this operates on a test-owned snapshot.
        if (token.Type == "Object") foreach (string name in token.PropertyNames())
        {
            var value = token[name];
            if (value.Type == "String" && reverse.TryGetValue((string)value, out string oldId)) token[name] = oldId;
            else RestoreParameterIds(value, reverse);
        }
        else if (token.Type == "Array") for (int i = 0; i < token.Count; i++) RestoreParameterIds(token[i], reverse);
    }

    static Dictionary<string, string> GraphReferences(ShaderGraph graph)
    {
        var result = new Dictionary<string, string>();
        for (int i = 0; i < graph.nodes.Count; i++) if (graph.nodes[i].kind == ShaderGraphNodeKind.Parameter)
            result.Add("nodes[" + i + "]", graph.nodes[i].parameterId);
        void Layout(List<ShaderGraphParameterItem> items, string path)
        {
            for (int i = 0; i < items.Count; i++)
            {
                var item = items[i]; string at = path + "[" + i + "]";
                if (!string.IsNullOrEmpty(item.parameterId))
                { result.Add(at + ".parameterId", item.parameterId); result.Add(at + ".id", item.id); }
                if (!string.IsNullOrEmpty(item.headerParameterId)) result.Add(at + ".headerParameterId", item.headerParameterId);
                if (item.children != null) Layout(item.children, at + ".children");
            }
        }
        Layout(graph.parameterLayout, "layout"); return result;
    }

    static void CheckPresetRefresh(TestContext t)
    {
        // Exercise the real preservation boundary with managed fixture data. No linked
        // preset file or asset is needed to test source IDs becoming an existing copy's IDs.
        var incoming = GraphFixture("Incoming preset"); var working = CopyGraph(incoming);
        var previous = GraphFixture("Existing independent copy");
        previous.parameters[0].colorValue = new Color(.875f, .625f, .375f, .5f);
        previous.parameters.Reverse();
        var previousJson = new Json(Call(typeof(WhimTexDocumentJson), "ShaderGraphSnapshot", previous, null));
        var before = GraphReferences(incoming); var workingBefore = GraphReferences(working);
        var map = new Dictionary<string, string>();
        var workingValues = new Dictionary<string, Color>();
        foreach (var parameter in incoming.parameters)
        {
            var retained = previous.parameters.Find(value => value.name == parameter.name);
            map.Add(parameter.id, retained.id);
            workingValues.Add(parameter.name, working.parameters.Find(value => value.name == parameter.name).colorValue);
        }
        Call(Model("ShaderPresetLink"), "Preserve", incoming.parameters, previous.parameters, incoming, working.parameters, working);
        foreach (var graph in new[] { incoming, working })
            foreach (var parameter in graph.parameters)
                t.Equal(previous.parameters.Find(value => value.name == parameter.name).id, parameter.id, "Preset refresh preserves the copy's logical parameter ID");
        t.Equal(previous.parameters.Find(value => value.name == "_Tint").colorValue, incoming.parameters[0].colorValue,
            "Preset refresh retains the saved draft value by name, despite declaration reorder");
        foreach (var parameter in working.parameters)
            t.Equal(workingValues[parameter.name], parameter.colorValue, "Preset refresh retains independent Working values");
        var after = GraphReferences(incoming); var workingAfter = GraphReferences(working);
        foreach (var pair in before) t.Equal(map[pair.Value], after[pair.Key], "Preset Draft remaps " + pair.Key);
        foreach (var pair in workingBefore) t.Equal(map[pair.Value], workingAfter[pair.Key], "Preset Working remaps " + pair.Key);
        Call(Model("ShaderGraphParameterLayout"), "Validate", incoming);
        Call(Model("ShaderGraphParameterLayout"), "Validate", working);
        SameJson(t, previousJson, new Json(Call(typeof(WhimTexDocumentJson), "ShaderGraphSnapshot", previous, null)),
            "Preset refresh never rewrites the retained source graph");
    }

    public static string RunClone() => TestContext.Run("Independent FX copy renews identities and remaps graph references", t =>
    {
        using var owned = new Owned(); var fixture = Create(owned, true);
        foreach (ShaderFX source in new[] { fixture.Code, fixture.Graph })
        {
            var before = ProgramJson(source); string sourceId = source.Id;
            var sameIdentity = owned.Track((ShaderFX)Call(source, "CloneForDocument", fixture.Document, true));
            t.True(!ReferenceEquals(source, sameIdentity), "Preserving snapshot is a separate object");
            t.Equal(sourceId, sameIdentity.Id, "Ordinary snapshot preserves FX ID");
            SameJson(t, before, ProgramJson(sameIdentity), "Ordinary snapshot preserves every parameter ID and program field");
            var copy = owned.Track((ShaderFX)Call(source, "CloneForDocument", fixture.Document, false));
            t.True(copy.Id != sourceId && !string.IsNullOrWhiteSpace(copy.Id), "Independent copy renews FX identity");
            t.Equal(source.name, copy.name, "Independent copy preserves display name");
            t.Equal(source.Active, copy.Active, "Independent copy preserves enabled state");
            var map = CheckRenewedParameters(t, Program(source), Program(copy));
            var reverse = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var pair in map) reverse.Add(pair.Value, pair.Key);
            var normalized = ProgramJson(copy); RestoreParameterIds(normalized, reverse);
            SameJson(t, before, normalized, "Independent copy preserves all non-identity program state");
            Program(copy).draftCodeParameters[0].floatValue = .03125f;
            Program(copy).draftGraph.parameters[0].colorValue = Color.red;
            copy.Active = !source.Active;
            SameJson(t, before, ProgramJson(source), "Editing copy parameters cannot change source");
            Undo.ClearUndo(copy); Object.DestroyImmediate(copy);
            t.Equal(sourceId, source.Id, "Destroying independent copy retains source FX");
            SameJson(t, before, ProgramJson(source), "Destroying copy retains source program");
        }
        var shaderBefore = ((ShaderLayerBehaviour)fixture.ShaderLayer.Behaviour).program;
        var copies = (Dictionary<Layer, Layer>)Call(fixture.Document, "DuplicateLayersForAgent", new List<Layer> { fixture.ShaderLayer }, false);
        var duplicated = copies[fixture.ShaderLayer];
        t.True(duplicated.Id != fixture.ShaderLayer.Id, "Independent Shader-layer duplicate renews layer identity");
        var copiedProgram = ((ShaderLayerBehaviour)duplicated.Behaviour).program;
        CheckRenewedParameters(t, shaderBefore, copiedProgram);
        var copiedAddress = new ShaderParameterAddress(duplicated.Id, null, copiedProgram.draftCodeParameters[0].id);
        Resolve(t, copiedAddress, fixture.Document, copiedProgram.draftCodeParameters[0], "Duplicated Shader-layer parameter resolves under its new address");
        CheckPresetRefresh(t);
    });

    static void Edit(Owned owned, Fixture fixture, Layer layer, string edits)
    {
        var request = Json.Parse("{\"edits\":" + edits + "}");
        Call(typeof(WhimTexApi), "ApplyFxOperations", fixture.Document, layer, request["edits"].Raw, true, new Dictionary<string, Layer>());
        foreach (var effect in layer.fx) owned.Track(effect);
    }

    static string ParameterIdentities(ShaderProgram program)
    {
        var ids = new List<string>();
        foreach (var parameters in new[] { program.draftCodeParameters, program.workingCodeParameters,
            program.draftGraph.parameters, program.workingGraph.parameters })
        { foreach (var parameter in parameters) ids.Add(parameter.id); ids.Add("|"); }
        return string.Join(",", ids);
    }

    static void RejectApi(TestContext t, Action operation, string diagnostic, string label)
    {
        Exception caught = null;
        try { operation(); } catch (Exception error) { caught = error; }
        t.True(caught != null && caught.Message.IndexOf(diagnostic, StringComparison.OrdinalIgnoreCase) >= 0,
            label + ": " + (caught?.Message ?? "unexpected success"));
    }

    static void CheckParameterKeyConflicts(TestContext t, Owned owned)
    {
        var document = owned.Track(ScriptableObject.CreateInstance<WhimTexDocument>());
        document.hideFlags = HideFlags.HideAndDontSave; document.width = document.height = 8;
        var layer = Add(document, new ColorFillLayerBehaviour(), "Seed owner");
        var other = Add(document, new ColorFillLayerBehaviour(), "Other seed owner");
        var effect = owned.Track((ShaderFX)Call(document, "AddEmbeddedShaderFX", layer));
        const string code = "// @param seed(float) _Seed = 2 [0 .. 10]\nfloat4 ApplyFX(float4 color) { return color; }";
        var parameters = (List<ShaderParameter>)Call(Model("ShaderMetadata"), "Parse", code, false, null);
        Call(effect, "ReplaceProgram", new ShaderProgram { mode = ShaderProgramMode.Code,
            draftCode = code, workingCode = null, draftCodeParameters = parameters, workingCodeParameters = new List<ShaderParameter>() });
        string id = parameters[0].id;
        foreach (bool shared in new[] { false, true })
        {
            if (shared) other.fx.Add(effect);
            var original = Full(document);
            foreach (var pair in new[] {
                ("{\"" + id + "\":3,\"_Seed\":4}", "", "same parameter"),
                ("{\"" + id + "\":3}", ",\"randomizeSeeds\":[\"_Seed\"]", "set and randomize") })
            {
                var request = Json.Parse("{\"edits\":[{\"op\":\"set\",\"fxId\":\"" + effect.Id +
                    "\",\"compile\":false,\"parameters\":" + pair.Item1 + pair.Item2 + "}]}");
                // Dry execution validates the whole production operation, including old-ID
                // keys after shared-copy renewal, without consuming random values or compiling.
                RejectApi(t, () => Call(typeof(WhimTexApi), "ApplyFxOperations", document, layer, request["edits"].Raw,
                    false, new Dictionary<string, Layer>()), pair.Item3, "Conflicting parameter keys (shared=" + shared + ")");
                SameJson(t, original, Full(document), "Rejected conflicting keys preserve source and shared owner");
            }
        }
    }

    public static string RunApi() => TestContext.Run("Independent FX selectors, legacy aliases and parameter keys", t =>
    {
        using var owned = new Owned(); var fixture = Create(owned, true);
        string fxId = fixture.Code.Id; string parameterId = Program(fixture.Code).draftCodeParameters[0].id;
        string identities = ParameterIdentities(Program(fixture.Code));
        var address = new ShaderParameterAddress(fixture.First.Id, fxId, parameterId);
        fixture.First.fx.Reverse(); Program(fixture.Code).draftCodeParameters.Reverse();
        identities = ParameterIdentities(Program(fixture.Code));
        Edit(owned, fixture, fixture.First, "[{\"op\":\"set\",\"fxId\":\"" + fxId +
            "\",\"compile\":false,\"enabled\":false,\"parameters\":{\"" + parameterId + "\":0.25}}]");
        var edited = Find(fixture.Document, fxId);
        t.Equal(fxId, edited.Id, "Ordinary API set preserves FX ID after list reorder");
        t.Equal(identities, ParameterIdentities(Program(edited)), "Ordinary set preserves IDs across all program snapshots");
        t.True(address.TryResolve(fixture.Document, out var resolved), "Existing address survives ordinary API set");
        t.Equal(.25f, resolved.floatValue, "Parameter ID key updates the intended declaration after reorder");
        t.True(!edited.Active, "Stable selector updates requested FX enabled state");

        var migrated = Create(owned, true);
        var otherOwner = migrated.Second.fx[1];
        string oldId = migrated.Code.Id;
        string stableParameters = ParameterIdentities(Program(migrated.Code));
        string sourceParameterId = Program(migrated.Code).draftCodeParameters[0].id;
        var sourceBefore = ProgramJson(otherOwner);
        Edit(owned, migrated, migrated.First, "[{\"op\":\"set\",\"fxId\":\"" + oldId +
            "\",\"compile\":false,\"parameters\":{\"" + sourceParameterId + "\":0.375}}]");
        var editedOwner = migrated.First.fx[0];
        t.Equal(oldId, editedOwner.Id, "Set preserves independent owner identity");
        t.Equal(stableParameters, ParameterIdentities(Program(editedOwner)), "Set preserves every parameter ID");
        SameJson(t, sourceBefore, ProgramJson(otherOwner), "Set cannot change the formerly shared owner");
        Resolve(t, new ShaderParameterAddress(migrated.Second.Id, oldId, sourceParameterId), migrated.Document,
            Program(otherOwner).draftCodeParameters[0], "Old address retains the second owner through its alias");
        int insertion = migrated.First.fx.Count;
        Edit(owned, migrated, migrated.First, "[{\"op\":\"copy\",\"sourceLayer\":\"" + migrated.Second.Id +
            "\",\"sourceFxId\":\"" + oldId + "\",\"index\":" + insertion + ",\"compile\":false}]");
        var explicitCopy = migrated.First.fx[insertion];
        t.True(explicitCopy.Id != oldId && explicitCopy.Id != otherOwner.Id, "Copy by legacy alias creates a fresh FX");
        CheckRenewedParameters(t, Program(otherOwner), Program(explicitCopy));
        SameJson(t, sourceBefore, ProgramJson(otherOwner), "Copy leaves the source unchanged");
        // Two migrated occurrences may carry one old ID after its canonical owner is removed.
        var aliasCopy = owned.Track((ShaderFX)Call(otherOwner, "CloneForOwnership", migrated.Document, Guid.NewGuid().ToString("N")));
        migrated.Second.fx.Add(aliasCopy); Call(migrated.Document, "NormalizeModel");
        t.True(!new ShaderParameterAddress(migrated.Second.Id, oldId, sourceParameterId).TryResolve(migrated.Document, out _),
            "Ambiguous old address never chooses an arbitrary occurrence");
        int aliasIndex = migrated.Second.fx.Count - 1;
        Edit(owned, migrated, migrated.Second, "[{\"op\":\"set\",\"fxId\":\"" + oldId +
            "\",\"index\":" + aliasIndex + ",\"compile\":false,\"parameters\":{\"" + sourceParameterId + "\":0.625}}]");
        t.Equal(.625f, Program(migrated.Second.fx[aliasIndex]).draftCodeParameters[0].floatValue,
            "Explicit index disambiguates a legacy identity alias");
        SameJson(t, sourceBefore, ProgramJson(otherOwner), "Disambiguated edit leaves the other occurrence unchanged");
    });

    public static string RunUndo() => TestContext.Run("Native complete-object Undo and Redo preserve durable FX addresses", t =>
    {
        using var owned = new Owned(); var fixture = Create(owned);
        string codeId = fixture.Code.Id, graphId = fixture.Graph.Id;
        string layerId = fixture.First.Id, parameterId = Program(fixture.Code).draftCodeParameters[0].id;
        var address = new ShaderParameterAddress(layerId, codeId, parameterId);
        string AddressState()
        {
            bool found = address.TryResolve(fixture.Document, out var value);
            var details = new List<string> { "found=" + found + "; value=" +
                (value == null ? "<null>" : value.floatValue.ToString("R", System.Globalization.CultureInfo.InvariantCulture)) +
                "; address=" + layerId + "/" + codeId + "/" + parameterId };
            var direct = Program(fixture.Code);
            details.Add("fixture.Code mode=" + direct.mode);
            foreach (var parameter in direct.draftCodeParameters)
                details.Add("direct Code parameter=" + parameter.id + "; name=" + parameter.name + "; value=" +
                    parameter.floatValue.ToString("R", System.Globalization.CultureInfo.InvariantCulture));
            foreach (var layer in fixture.Document.layers)
            {
                details.Add("layer=" + layer.Id + "; name=" + layer.layerName + "; FX count=" + layer.fx.Count);
                foreach (var effect in layer.fx)
                    details.Add(effect == null ? "FX=<null>" : "FX=" + effect.Id + "; name=" + effect.name +
                        "; mode=" + Program(effect).mode + "; same Code object=" + ReferenceEquals(effect, fixture.Code));
            }
            return string.Join("\n", details);
        }
        string beforeNormalization = AddressState();
        string secondId = fixture.Second.Id, shaderLayerId = fixture.ShaderLayer.Id;
        string codeParameters = ParameterIdentities(Program(fixture.Code)), graphParameters = ParameterIdentities(Program(fixture.Graph));
        var fixtureFxReferences = new Dictionary<string, List<ShaderFX>>(StringComparer.Ordinal);
        foreach (var layer in fixture.Document.layers)
            fixtureFxReferences.Add(layer.Id, new List<ShaderFX>(layer.fx));
        // Unity inline serialization materializes null strings and managed values. Start
        // native Undo from that normal form, retaining every field in the equality checks.
        // JSON/TIFF and independent-copy cases still test the original authored null state.
        foreach (var obj in new Object[] { fixture.Code, fixture.Graph, fixture.Document })
            EditorJsonUtility.FromJsonOverwrite(EditorJsonUtility.ToJson(obj), obj);
        // EditorJsonUtility cannot restore this fixture's transient FX object references.
        // Rebind the exact original lists only during setup, before recording the baseline.
        // Native Undo/Redo below must restore references on its own, with no repair step.
        t.Equal(fixtureFxReferences.Count, fixture.Document.layers.Count, "Fixture normalization retains all layer owners");
        foreach (var layer in fixture.Document.layers)
        {
            t.True(fixtureFxReferences.TryGetValue(layer.Id, out var references), "Fixture normalization retains layer ID " + layer.Id);
            t.Equal(references.Count, layer.fx.Count, "Fixture normalization retains FX slots for " + layer.Id);
            layer.fx = new List<ShaderFX>(references);
        }
        fixture.First = fixture.Document.layers.Find(layer => layer.Id == layerId);
        fixture.Second = fixture.Document.layers.Find(layer => layer.Id == secondId);
        fixture.ShaderLayer = fixture.Document.layers.Find(layer => layer.Id == shaderLayerId);
        t.Equal(codeId, fixture.Code.Id, "Unity fixture normalization preserves Code FX ID");
        t.Equal(graphId, fixture.Graph.Id, "Unity fixture normalization preserves Graph FX ID");
        t.Equal(codeParameters, ParameterIdentities(Program(fixture.Code)), "Unity fixture normalization preserves Code FX parameter IDs");
        t.Equal(graphParameters, ParameterIdentities(Program(fixture.Graph)), "Unity fixture normalization preserves Graph FX parameter IDs");
        t.True(address.TryResolve(fixture.Document, out var initial) && initial.floatValue == .8125f,
            "Unity fixture normalization preserves the authored parameter value .8125\nBefore normalization:\n" +
            beforeNormalization + "\nAfter normalization:\n" + AddressState());
        var before = Full(fixture.Document);
        Undo.FlushUndoRecordObjects(); Undo.ClearUndo(fixture.Document); Undo.ClearUndo(fixture.Code); Undo.ClearUndo(fixture.Graph);
        Undo.IncrementCurrentGroup(); int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Owned FX identity roundtrip");
        Undo.RegisterCompleteObjectUndo(new Object[] { fixture.Document, fixture.Code, fixture.Graph }, "Owned FX identity roundtrip");
        fixture.Document.layers.Reverse(); fixture.First.fx.Reverse(); fixture.Second.fx.Reverse();
        fixture.Code.name = "Changed owned FX"; fixture.Code.Active = false; fixture.Graph.Active = true;
        Program(fixture.Code).draftCodeParameters[0].floatValue = .1875f;
        Program(fixture.Code).draftCodeParameters.Reverse();
        Program(fixture.Graph).draftGraph.parameters[0].colorValue = Color.cyan;
        Program(fixture.Graph).workingCodeParameters[0].floatValue = .09375f;
        EditorUtility.SetDirty(fixture.Document); EditorUtility.SetDirty(fixture.Code); EditorUtility.SetDirty(fixture.Graph);
        Undo.FlushUndoRecordObjects(); Undo.CollapseUndoOperations(group); Undo.IncrementCurrentGroup();
        var after = Full(fixture.Document);
        t.True(!Json.DeepEquals(before, after), "Undo fixture contains actual edits");
        t.True(address.TryResolve(fixture.Document, out var changed) && changed.floatValue == .1875f, "Address follows edited/reordered parameter");
        for (int cycle = 0; cycle < 2; cycle++)
        {
            Undo.PerformUndo();
            SameJson(t, before, Full(fixture.Document), "Native Undo restores all snapshots and references " + cycle);
            t.Equal(codeId, Find(fixture.Document, codeId).Id, "Undo retains Code FX ID");
            t.Equal(graphId, Find(fixture.Document, graphId).Id, "Undo retains Graph FX ID");
            t.True(address.TryResolve(fixture.Document, out var restored) && restored.id == parameterId && restored.floatValue == .8125f,
                "Undo restores the addressed parameter value");
            Undo.PerformRedo();
            SameJson(t, after, Full(fixture.Document), "Native Redo restores edits without renewed identities " + cycle);
            t.True(address.TryResolve(fixture.Document, out var redone) && redone.id == parameterId && redone.floatValue == .1875f,
                "Redo preserves address and edited value");
        }
    });

    public static string RunTiff() => TestContext.Run("FX canonical JSON and normal TIFF save/reopen preserve durable identities", t =>
    {
        using var owned = new Owned(); var fixture = Create(owned, true);
        var document = fixture.Document;
        string codeId = fixture.Code.Id, graphId = fixture.Graph.Id;
        var parameter = Program(fixture.Code).draftCodeParameters[0];
        var address = new ShaderParameterAddress(fixture.First.Id, codeId, parameter.id);
        string draftCode = Program(fixture.Code).draftCode, workingCode = Program(fixture.Code).workingCode;
        string codeParameters = ParameterIdentities(Program(fixture.Code)), graphParameters = ParameterIdentities(Program(fixture.Graph));
        string shaderParameters = ParameterIdentities(((ShaderLayerBehaviour)fixture.ShaderLayer.Behaviour).program);
        // Native Undo serialization materializes unused null managed fields, and rendering
        // synchronizes current parameter values into Working. Initialize both before the
        // file baseline, then compare every field exactly through save/reopen/resave.
        // RunJson and RunClone independently retain exact authored nulls and distinct values.
        Undo.FlushUndoRecordObjects();
        owned.Track(document.ComposeCanvas());
        t.True(draftCode != workingCode, "File fixture retains a distinct unapplied Code draft");
        t.Equal(draftCode, Program(fixture.Code).draftCode, "Native Undo and render initialization preserve draft Code");
        t.Equal(workingCode, Program(fixture.Code).workingCode, "Rendering does not compile the unapplied draft over Working Code");
        t.Equal(codeId, fixture.Code.Id, "File fixture initialization preserves Code FX ID");
        t.Equal(graphId, fixture.Graph.Id, "File fixture initialization preserves Graph FX ID");
        t.Equal(codeParameters, ParameterIdentities(Program(fixture.Code)), "File fixture initialization preserves all Code FX parameter IDs");
        t.Equal(graphParameters, ParameterIdentities(Program(fixture.Graph)), "File fixture initialization preserves all Graph FX parameter IDs");
        t.Equal(shaderParameters, ParameterIdentities(((ShaderLayerBehaviour)fixture.ShaderLayer.Behaviour).program), "File fixture initialization preserves Shader-layer parameter IDs");
        t.True(address.TryResolve(document, out var current), "File fixture initialization preserves the authored parameter address");
        t.Equal(.8125f, current.floatValue, "File fixture initialization preserves the authored current value");
        var workingParameter = Program(fixture.Code).workingCodeParameters.Find(value => value.id == parameter.id);
        t.True(workingParameter != null && workingParameter.floatValue == .8125f,
            "Rendering synchronizes the current value into its matching Working parameter");
        var before = Full(document); Records(t, before);
        string jsonPath = owned.Folder() + "/fx-identity.json";
        WhimTexDocumentFile.SaveJson(document, jsonPath, new WhimTexJsonWriteOptions { Mode = WhimTexJsonWriteMode.Full });
        SameJson(t, before, Full(document), "Source remains unchanged immediately after SaveJson");
        var json = owned.Track(WhimTexDocumentFile.Load(jsonPath));
        SameJson(t, before, Full(document), "Source remains unchanged immediately after JSON Load");
        SameJson(t, before, Full(json), "Normal JSON file API preserves the complete FX contract");
        t.True(address.TryResolve(json, out var jsonParameter) && jsonParameter.id == parameter.id, "Parameter address survives normal JSON reopen");
        string path = WhimTexDocumentFile.Save(document, owned.Folder() + "/fx-identity.tiff");
        SameJson(t, before, Full(document), "Source remains unchanged immediately after TIFF Save");
        t.True(File.Exists(path) && WhimTexDocumentFile.IsDocument(path), "Normal file API writes an owned TIFF document");
        t.True(AssetImporter.GetAtPath(path) is TextureImporter, "TIFF uses the ordinary texture importer");
        var reopened = owned.Track(WhimTexDocumentFile.Load(path));
        SameJson(t, before, Full(reopened), "TIFF preserves Code/Graph, draft/working, inactive and disabled FX state");
        t.True(!ReferenceEquals(reopened.layers[0].fx[0], reopened.layers[1].fx[1]) &&
            !ReferenceEquals(reopened.layers[0].fx[1], reopened.layers[1].fx[0]), "TIFF preserves independent FX instances");
        t.Equal(codeId, reopened.layers[0].fx[0].Id, "Code FX ID survives TIFF");
        t.Equal(graphId, reopened.layers[0].fx[1].Id, "Graph FX ID survives TIFF");
        t.True(address.TryResolve(reopened, out var restored) && restored.id == parameter.id, "Persistent parameter address resolves after TIFF reopen");
        t.Equal(parameter.floatValue, restored.floatValue, "Persistent address retrieves the exact saved draft value");
        reopened.layers.Reverse(); foreach (var layer in reopened.layers) layer.fx.Reverse();
        Find(reopened, codeId).name = "Renamed after reopen";
        var reordered = Full(reopened); Records(t, reordered);
        WhimTexDocumentFile.Save(reopened, path);
        var again = owned.Track(WhimTexDocumentFile.Load(path));
        SameJson(t, reordered, Full(again), "Reordered TIFF resave retains the same FX identities");
        t.True(address.TryResolve(again, out var second) && second.id == parameter.id, "Address survives rename, reorder, resave and reopen");
        SameJson(t, before, Full(document), "File operations do not change the original owned model");
    });

    static (WhimTexDocument document, ShaderFX effect) RenderDocument(Owned owned, ShaderFX source)
    {
        var document = owned.Track(ScriptableObject.CreateInstance<WhimTexDocument>());
        document.hideFlags = HideFlags.HideAndDontSave; document.width = 12; document.height = 8;
        document.outputSrgb = false; document.outputFilter = FilterMode.Point;
        var layer = Add(document, new ColorFillLayerBehaviour { color = new Color(.2f, .4f, .6f, 1) }, "Active FX render");
        var effect = owned.Track((ShaderFX)Call(source, "CloneForDocument", document, false));
        Call(document, "AdoptAgentShaderFX", effect, null); layer.fx.Add(effect);
        effect.Active = true;
        if (!(bool)Call(effect, "PrepareWorkingProgram")) throw new InvalidOperationException("Active render fixture did not prepare.");
        Call(document, "NormalizeModel");
        return (document, effect);
    }

    static Color[] Pixels(Owned owned, WhimTexDocument document)
        => owned.Track(document.ComposeCanvas()).GetPixels();

    static void SamePixels(TestContext t, Color[] expected, Color[] actual, string label)
    {
        t.Equal(expected.Length, actual.Length, label + " pixel count");
        for (int i = 0; i < expected.Length; i++) for (int channel = 0; channel < 4; channel++)
            t.Near(expected[i][channel], actual[i][channel], .00001, label + " pixel " + i + " channel " + channel);
    }

    public static string RunRender() => TestContext.Run("Active Code and Graph FX pixel parity after independent copy and TIFF reopen", t =>
    {
        using var owned = new Owned(); var fixture = Create(owned, true);
        foreach (ShaderFX template in new[] { fixture.Code, fixture.Graph })
        {
            string mode = Program(template).mode.ToString();
            var source = RenderDocument(owned, template);
            source.effect.Active = false; var plain = Pixels(owned, source.document);
            source.effect.Active = true; var expected = Pixels(owned, source.document);
            float difference = 0;
            for (int i = 0; i < plain.Length; i++) for (int channel = 0; channel < 4; channel++)
                difference = Mathf.Max(difference, Mathf.Abs(expected[i][channel] - plain[i][channel]));
            t.True(difference > .001f, "Enabled " + mode + " FX produces visible output, not a disabled/passthrough comparison");
            var copy = RenderDocument(owned, source.effect);
            t.True(copy.effect.Id != source.effect.Id, "Rendered independent " + mode + " copy has a new FX ID");
            CheckRenewedParameters(t, Program(source.effect), Program(copy.effect));
            SamePixels(t, expected, Pixels(owned, copy.document), "Active " + mode + " independent-copy parity");
            string path = WhimTexDocumentFile.Save(source.document, owned.Folder() + "/active-" + mode + ".tiff");
            var reopened = owned.Track(WhimTexDocumentFile.Load(path));
            t.True(reopened.layers[0].fx[0].Active, "Reopened " + mode + " effect stays active");
            t.Equal(source.effect.Id, reopened.layers[0].fx[0].Id, "Active " + mode + " persistent FX ID survives reopen");
            SamePixels(t, expected, Pixels(owned, reopened), "Active " + mode + " TIFF reopen parity");
            string copyPath = WhimTexDocumentFile.Save(copy.document, owned.Folder() + "/active-copy-" + mode + ".tiff");
            var copyAgain = owned.Track(WhimTexDocumentFile.Load(copyPath));
            t.Equal(copy.effect.Id, copyAgain.layers[0].fx[0].Id, "Independent " + mode + " identity persists on disk");
            SamePixels(t, expected, Pixels(owned, copyAgain), "Active " + mode + " copied TIFF reopen parity");
        }
    });

}
