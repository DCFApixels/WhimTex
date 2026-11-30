// Pipeline run_script entries: RunRegistry, RunUpgrades, RunExports, RunJson, RunTiff.
// Append Tests~/Framework/TestApi.cs. Requires the loaded WhimTex and Newtonsoft.Json assemblies.
// No Default registrations. Synthetic contracts use existing concrete behaviours because
// LayerBehaviour.Render is internal abstract and cannot be implemented by an external test assembly.
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using DCFApixels.WhimTex;
using UnityEditor;
using UnityEngine;
using WhimTex.Tests;
using Object = UnityEngine.Object;

public static partial class DocumentVersioningTests
{
    const BindingFlags Instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    // The ephemeral compiler also sees Unity.Localization's Newtonsoft copy. Resolve every
    // JSON type from the production contract signature so callbacks have the exact required type.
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

    sealed class Types
    {
        readonly WhimTexDocumentTypes registry;
        readonly Dictionary<WhimTexDocumentContract, VersionContract> wrappers = new Dictionary<WhimTexDocumentContract, VersionContract>();
        internal static readonly Types Default = new Types(WhimTexDocumentTypes.Default);
        internal Types() : this(new WhimTexDocumentTypes()) { }
        Types(WhimTexDocumentTypes value) { registry = value; }
        VersionContract Wrap(WhimTexDocumentContract value)
        {
            if (value == null) return null;
            if (!wrappers.TryGetValue(value, out var wrapper)) wrappers.Add(value, wrapper = new VersionContract(value));
            return wrapper;
        }
        internal VersionContract Document => Wrap(registry.Document);
        internal VersionContract Layer => Wrap(registry.Layer);
        internal VersionContract Register(Type type, string id, int currentVersion = 1, bool builtIn = false)
            => Wrap(registry.Register(type, id, currentVersion, builtIn));
        internal VersionContract Resolve(string id) => Wrap(registry.Resolve(id));
        internal VersionContract ForType(Type type) => Wrap(registry.ForType(type));
        internal Json SelectVersions(Json root) => new Json(Invoke(typeof(WhimTexDocumentTypes).GetMethod("SelectVersions"), registry, root.Raw));
    }

    sealed class VersionContract
    {
        internal readonly WhimTexDocumentContract Raw;
        internal VersionContract(WhimTexDocumentContract raw) { Raw = raw; }
        internal Type Type => Raw.Type;
        internal string Id => Raw.Id;
        internal int CurrentVersion => Raw.CurrentVersion;
        static Delegate UpgradeDelegate<T>(Action<Json> callback) => new Action<T>(value => callback(new Json(value)));
        static Delegate ExportDelegate<T>(Func<Json, bool> callback) => new Func<T, bool>(value => callback(new Json(value)));
        static Delegate Callback(string name, object callback) => callback == null ? null :
            (Delegate)Invoke(typeof(VersionContract).GetMethod(name, BindingFlags.Static | BindingFlags.NonPublic)
                .MakeGenericMethod(Json.ObjectType), null, callback);
        internal VersionContract UpgradeFrom(int version, Action<Json> callback)
        { Invoke(typeof(WhimTexDocumentContract).GetMethod("UpgradeFrom"), Raw, version, Callback("UpgradeDelegate", callback)); return this; }
        internal VersionContract ExportTo(int version, Func<Json, bool> callback)
        { Invoke(typeof(WhimTexDocumentContract).GetMethod("ExportTo"), Raw, version, Callback("ExportDelegate", callback)); return this; }
        internal Json Upgrade(Json fields, int version) => new Json(Invoke(typeof(WhimTexDocumentContract).GetMethod("Upgrade"), Raw, fields?.Raw, version));
        internal Json SelectVersion(Json fields, out int version)
        {
            object[] arguments = { fields?.Raw, 0 };
            var value = Invoke(typeof(WhimTexDocumentContract).GetMethod("SelectVersion"), Raw, arguments);
            version = (int)arguments[1]; return new Json(value);
        }
    }

    static bool SameReference(object left, object right)
        => ReferenceEquals(left is Json l ? l.Raw : left, right is Json r ? r.Raw : right);

    static T Throws<T>(TestContext t, Action action, string label) where T : Exception
    {
        Exception caught = null;
        try { action(); } catch (Exception error) { caught = error; }
        t.True(caught is T, label + ": expected " + typeof(T).Name + ", got " + (caught?.ToString() ?? "success"));
        t.True(!string.IsNullOrWhiteSpace(caught.Message), label + ": diagnostic is not empty");
        return (T)caught;
    }

    static void SameJson(TestContext t, Json expected, Json actual, string label)
    {
        bool equal = Json.DeepEquals(expected, actual);
        t.True(equal, equal ? label : label + "\n" + JsonDifferences(expected, actual));
    }

    // Compare historical snapshots with the current full writer's new optional field.
    static void AddFrozenTextureArrayDefaults(Json snapshot)
    {
        if (snapshot.Type == "Array")
        {
            for (int i = 0; i < snapshot.Count; i++) AddFrozenTextureArrayDefaults(snapshot[i]);
        }
        else if (snapshot.Type == "Object")
        {
            foreach (string property in snapshot.PropertyNames()) AddFrozenTextureArrayDefaults(snapshot[property]);
            if (snapshot["textureValue"] != null && snapshot["controls"] != null && snapshot["textureArrayValue"] == null)
                snapshot["textureArrayValue"] = Json.Scalar(null);
        }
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

    static Json Clone(Json value) => (Json)value.DeepClone();
    static Json Fields() => Json.Parse("{\"threshold\":0.12345678901234566,\"count\":7,\"optional\":null," +
        "\"nested\":{\"samples\":[1,2,3],\"mode\":\"normal\"},\"gain\":1}");

    static VersionContract Contract(int version = 3)
        => new Types().Register(typeof(NoiseLayerBehaviour), "tests.versioned_noise", version);

    static VersionContract Migrations()
        => Contract().UpgradeFrom(1, data =>
        {
            data["threshold"] = data["oldThreshold"].DeepClone();
            data.Remove("oldThreshold");
            data["nested"]["mode"] = "normal";
        }).UpgradeFrom(2, data => data["gain"] = 1);

    static bool ExportV1(Json data)
    {
        data["oldThreshold"] = data["threshold"].DeepClone();
        data.Remove("threshold"); data.Remove("gain");
        ((Json)data["nested"]).Remove("mode");
        return true;
    }

    static bool ExportV2(Json data) { data.Remove("gain"); return true; }

    public static string RunRegistry() => TestContext.Run("Document v1 registry identity and validation", t =>
    {
        var defaults = Types.Default;
        t.Equal(typeof(WhimTexDocument), defaults.Document.Type, "Default document type");
        t.Equal("whimtex.document", defaults.Document.Id, "Default document permanent ID");
        t.Equal(typeof(Layer), defaults.Layer.Type, "Default layer type");
        t.Equal("whimtex.layer", defaults.Layer.Id, "Default layer permanent ID");
        t.Equal(1, defaults.Document.CurrentVersion, "Document starts at v1");
        t.Equal(1, defaults.Layer.CurrentVersion, "Authoring JSON layer contract is independent of binary layouts");
        t.True(SameReference(defaults.Document, defaults.ForType(typeof(WhimTexDocument))), "Document contract identity");
        t.True(SameReference(defaults.Layer, defaults.Resolve("layer")), "Built-in layer alias");
        foreach (Type type in new[] { typeof(GroupLayerBehaviour), typeof(DrawingLayerBehaviour),
            typeof(GradientLayerBehaviour), typeof(NoiseLayerBehaviour), typeof(ShaderLayerBehaviour) })
        {
            var builtin = defaults.ForType(type);
            t.Equal(type, builtin.Type, "Builtin type " + type.Name);
            t.Equal(1, builtin.CurrentVersion, "Builtin starts at v1 " + type.Name);
            t.True(SameReference(builtin, defaults.Resolve(builtin.Id)), "Builtin permanent identity " + type.Name);
        }

        var registry = new Types();
        Throws<WhimTexDocumentException>(t, () => registry.Resolve("whimtex.document"), "Independent registry starts empty");
        Throws<WhimTexDocumentException>(t, () => registry.ForType(typeof(NoiseLayerBehaviour)), "Unregistered type");
        var external = registry.Register(typeof(NoiseLayerBehaviour), "vendor.noise", 4);
        var builtinNoise = registry.Register(typeof(GradientLayerBehaviour), "whimtex.noise", builtIn: true);
        t.Equal(4, external.CurrentVersion, "Explicit current version");
        t.True(SameReference(builtinNoise, registry.Resolve("noise")), "Builtin alias wins when registered second");
        t.True(SameReference(external, registry.Resolve("vendor.noise")), "Permanent external ID remains exact");
        t.True(SameReference(external, registry.ForType(typeof(NoiseLayerBehaviour))), "Type lookup keeps external identity");
        registry.Register(typeof(ColorFillLayerBehaviour), "other.noise");
        t.True(SameReference(builtinNoise, registry.Resolve("noise")), "Builtin remains preferred after later external registration");
        Throws<ArgumentException>(t, () => registry.Register(typeof(GroupLayerBehaviour), "vendor.noise"), "Duplicate permanent ID");
        Throws<ArgumentException>(t, () => registry.Register(typeof(NoiseLayerBehaviour), "vendor.other"), "Duplicate type");
        Throws<ArgumentException>(t, () => registry.Register(typeof(GroupLayerBehaviour), "other_builtin.noise", builtIn: true), "Duplicate builtin alias");
        var recovered = registry.Register(typeof(GroupLayerBehaviour), "vendor.group");
        t.True(SameReference(recovered, registry.Resolve("vendor.group")), "Rejected registrations do not reserve the type");
        Throws<WhimTexDocumentException>(t, () => registry.Resolve("vendor.missing"), "Unknown permanent ID");
        Throws<WhimTexDocumentException>(t, () => registry.Resolve("missing"), "Unknown alias");
        Throws<WhimTexDocumentException>(t, () => registry.Resolve("missing.noise"), "Unknown permanent ID does not fall back to its suffix");

        var ambiguous = new Types();
        var left = ambiguous.Register(typeof(NoiseLayerBehaviour), "left.shared");
        var right = ambiguous.Register(typeof(GradientLayerBehaviour), "right.shared");
        Throws<WhimTexDocumentException>(t, () => ambiguous.Resolve("shared"), "Ambiguous external alias");
        t.True(SameReference(left, ambiguous.Resolve("left.shared")) &&
            SameReference(right, ambiguous.Resolve("right.shared")), "Ambiguity does not damage permanent IDs");

        var aliases = new Types();
        var alias = aliases.Register(typeof(NoiseLayerBehaviour), "alias_only");
        t.True(SameReference(alias, aliases.Resolve("alias_only")) &&
            SameReference(alias, aliases.ForType(typeof(NoiseLayerBehaviour))), "Unique alias-only contract roundtrips");
        aliases.Register(typeof(GradientLayerBehaviour), "vendor.alias_only");
        Throws<WhimTexDocumentException>(t, () => aliases.Resolve("alias_only"), "Alias-only ID cannot hide ambiguity");
        Throws<WhimTexDocumentException>(t, () => aliases.ForType(typeof(NoiseLayerBehaviour)), "Ambiguous alias-only type cannot be written");
        var shadowed = new Types();
        shadowed.Register(typeof(NoiseLayerBehaviour), "noise");
        var preferred = shadowed.Register(typeof(GradientLayerBehaviour), "whimtex.noise", builtIn: true);
        t.True(SameReference(preferred, shadowed.Resolve("noise")), "Builtin beats alias-only external ID");
        Throws<WhimTexDocumentException>(t, () => shadowed.ForType(typeof(NoiseLayerBehaviour)), "Shadowed alias cannot roundtrip");

        foreach (Type type in new[] { typeof(object), typeof(string), typeof(int), typeof(ShaderFX),
            typeof(LayerBehaviour), typeof(TargetedLayerBehaviour), typeof(List<>) })
            Throws<ArgumentException>(t, () => new Types().Register(type, "tests.invalid"), "Invalid contract type " + type);
        Throws<ArgumentNullException>(t, () => registry.Register(null, "tests.null"), "Null contract type");
        foreach (string id in new[] { null, "", " ", ".noise", "noise.", "a..b", "Upper.noise", "a/b", "a-b" })
            Throws<ArgumentException>(t, () => new Types().Register(typeof(NoiseLayerBehaviour), id), "Invalid ID " + id);
        foreach (int version in new[] { 0, -1, int.MinValue })
            Throws<ArgumentOutOfRangeException>(t, () => new Types().Register(typeof(NoiseLayerBehaviour), "tests.noise", version), "Nonpositive current version");
        t.Equal(1, defaults.ForType(typeof(NoiseLayerBehaviour)).CurrentVersion, "Private registry tests leave Default unchanged");
    });

    public static string RunUpgrades() => TestContext.Run("Document v1 ordered migrations and clone isolation", t =>
    {
        var source = Json.Parse("{\"oldThreshold\":0.12345678901234566,\"count\":7,\"optional\":null,\"nested\":{\"samples\":[1,2,3]}}");
        var original = Clone(source);
        var calls = new List<int>();
        Json first = null, second = null;
        var contract = Contract().UpgradeFrom(1, data =>
        {
            first = data; calls.Add(1);
            data["threshold"] = data["oldThreshold"].DeepClone(); data.Remove("oldThreshold");
            data["nested"]["mode"] = "normal";
        }).UpgradeFrom(2, data =>
        {
            second = data; calls.Add(2);
            t.True(data["oldThreshold"] == null && data["threshold"] != null &&
                (string)data["nested"]["mode"] == "normal" && data["gain"] == null,
                "Later migration sees the preceding version's state");
            data["gain"] = 1;
        });
        Json result = contract.Upgrade(source, 1);
        SameJson(t, Fields(), result, "Ordered migration produces exact current state");
        t.True(calls.Count == 2 && calls[0] == 1 && calls[1] == 2, "Each migration runs once in version order");
        SameJson(t, original, source, "Migration leaves caller fields unchanged");
        t.True(!SameReference(first, source) && !SameReference(first["nested"], source["nested"]), "First callback receives a deep clone");
        t.True(SameReference(first, second) && SameReference(first["nested"], second["nested"]),
            "Upgrade steps evolve the same isolated clone sequentially");
        result["nested"]["samples"][0] = -123;
        SameJson(t, original, source, "Mutating the upgraded nested result cannot mutate caller input");

        calls.Clear();
        var v2 = Fields(); v2.Remove("gain");
        SameJson(t, Fields(), contract.Upgrade(v2, 2), "Starting at v2 skips v1");
        t.True(calls.Count == 1 && calls[0] == 2, "Only applicable upgrade runs");
        calls.Clear();
        var current = Fields();
        var copy = contract.Upgrade(current, 3);
        t.Equal(0, calls.Count, "Current version invokes no migration");
        copy["nested"]["samples"][0] = 99;
        SameJson(t, Fields(), current, "Current-version return also owns its nested fields");
        foreach (int version in new[] { 0, -1, 4, int.MaxValue })
        {
            Throws<WhimTexDocumentException>(t, () => contract.Upgrade(source, version), "Unsupported incoming version " + version);
            SameJson(t, original, source, "Rejected version preserves input");
        }
        var incomplete = Contract().UpgradeFrom(1, data => data["nested"]["samples"][0] = 999);
        var gap = Throws<WhimTexDocumentException>(t, () => incomplete.Upgrade(source, 1), "Missing intermediate migration");
        t.True(gap.Message.Contains("2"), "Missing migration identifies the missing step");
        SameJson(t, original, source, "Partially upgraded failure preserves input");
        var failing = Contract().UpgradeFrom(1, data =>
        { data["nested"]["samples"][0] = 999; throw new InvalidOperationException("test-upgrade-failure"); });
        Throws<InvalidOperationException>(t, () => failing.Upgrade(source, 1), "Callback failure propagates");
        SameJson(t, original, source, "Throwing callback preserves input");
        foreach (int version in new[] { -1, 0, 3, 4 })
        {
            Throws<ArgumentOutOfRangeException>(t, () => Contract().UpgradeFrom(version, _ => { }), "Invalid upgrade source " + version);
            Throws<ArgumentOutOfRangeException>(t, () => Contract().ExportTo(version, _ => false), "Invalid export target " + version);
        }
        Throws<ArgumentNullException>(t, () => Contract().UpgradeFrom(1, null), "Null upgrade callback");
        Throws<ArgumentNullException>(t, () => Contract().ExportTo(1, null), "Null export callback");
        Throws<ArgumentException>(t, () => contract.UpgradeFrom(1, _ => { }), "Duplicate upgrade registration");
        var duplicate = Contract().ExportTo(1, _ => false);
        Throws<ArgumentException>(t, () => duplicate.ExportTo(1, _ => true), "Duplicate export registration");
        Throws<ArgumentNullException>(t, () => contract.Upgrade(null, 3), "Null migration fields");
        Throws<ArgumentNullException>(t, () => contract.SelectVersion(null, out _), "Null export fields");
    });

    public static string RunExports() => TestContext.Run("Document v1 minimum lossless versions and isolated exporters", t =>
    {
        var current = Fields(); var snapshot = Clone(current);
        var order = new List<int>();
        var contract = Migrations().ExportTo(2, data => { order.Add(2); return ExportV2(data); })
            .ExportTo(1, data => { order.Add(1); return ExportV1(data); });
        var selected = contract.SelectVersion(current, out int version);
        t.Equal(1, version, "Lowest representable version wins, independently of registration order");
        t.True(order.Count == 1 && order[0] == 1, "A supported earliest target stops probing");
        t.True(selected["oldThreshold"] != null && selected["threshold"] == null && selected["gain"] == null,
            "Selected data retains historical shape after validation");
        SameJson(t, snapshot, contract.Upgrade(selected, version), "Historical export upgrades to exact current fields");
        SameJson(t, snapshot, current, "Successful export leaves input unchanged");
        selected["nested"]["samples"][0] = 99;
        SameJson(t, snapshot, current, "Returned export owns nested arrays");

        Json rejected = null, accepted = null;
        var fallback = Migrations().ExportTo(1, data =>
        {
            rejected = data; data["nested"]["samples"][0] = -999;
            data.Remove("optional"); data["poison"] = true; return false;
        }).ExportTo(2, data =>
        {
            accepted = data;
            SameJson(t, snapshot, data, "Later exporter starts with fresh current fields after false");
            return ExportV2(data);
        });
        var fallbackResult = fallback.SelectVersion(current, out int fallbackVersion);
        t.Equal(2, fallbackVersion, "False means unsupported and permits next candidate");
        t.True(!SameReference(rejected, accepted) && !SameReference(rejected["nested"], accepted["nested"]), "Export candidates share no nested objects");
        rejected["nested"]["samples"][1] = -888;
        SameJson(t, snapshot, fallback.Upgrade(fallbackResult, fallbackVersion), "Mutating rejected candidate cannot corrupt accepted candidate");
        SameJson(t, snapshot, current, "False exporter cannot mutate current data");

        var unsupported = Contract().ExportTo(1, data => { data.RemoveAll(); return false; });
        var unchanged = unsupported.SelectVersion(current, out int latest);
        t.Equal(3, latest, "No supported historical candidate selects current version");
        SameJson(t, snapshot, unchanged, "False candidate mutations do not enter current fallback");
        unchanged["nested"]["samples"][0] = 15;
        SameJson(t, snapshot, current, "Current fallback is a deep clone");

        var damages = new Action<Json>[] {
            data => data.Remove("optional"),
            data => data["count"] = 7.0,
            data => data["oldThreshold"] = (float)(double)data["oldThreshold"],
            data => data["nested"]["samples"] = Json.Parse("{\"values\":[3,2,1]}")["values"],
            data => data["unexpected"] = true,
            data => ((Json)data["nested"]).Remove("samples")
        };
        for (int i = 0; i < damages.Length; i++)
        {
            int index = i;
            bool laterCalled = false;
            var lossy = Migrations().ExportTo(1, data => { ExportV1(data); damages[index](data); return true; })
                .ExportTo(2, data => { laterCalled = true; return ExportV2(data); });
            var error = Throws<WhimTexDocumentException>(t, () => lossy.SelectVersion(current, out _), "Successful but lossy exporter " + i);
            t.True(error.Message.Contains("tests.versioned_noise"), "Lossy export identifies contract " + i);
            t.True(!laterCalled, "Lossy true result is an error, not an unsupported candidate " + i);
            SameJson(t, snapshot, current, "Lossy exporter preserves original " + i);
        }
        var noUpgrade = Contract().ExportTo(1, data => true);
        Throws<WhimTexDocumentException>(t, () => noUpgrade.SelectVersion(current, out _), "Successful export without complete reverse migration is rejected");
        var throws = Contract().ExportTo(1, data =>
        { data["nested"]["samples"][0] = 1000; throw new InvalidOperationException("test-export-failure"); });
        Throws<InvalidOperationException>(t, () => throws.SelectVersion(current, out _), "Throwing exporter propagates");
        SameJson(t, snapshot, current, "Throwing exporter leaves caller fields unchanged");

        var independent = new Types();
        var document = independent.Register(typeof(WhimTexDocument), "tests.document", 2);
        var layer = independent.Register(typeof(Layer), "tests.layer", 4).UpgradeFrom(2, data => data["v3"] = false)
            .UpgradeFrom(3, data => data["v4"] = 1).ExportTo(1, _ => false)
            .ExportTo(2, data => { data.Remove("v3"); data.Remove("v4"); return true; });
        var behaviour = independent.Register(typeof(NoiseLayerBehaviour), "tests.noise", 3)
            .UpgradeFrom(1, data => data["seed"] = 1337).UpgradeFrom(2, data => data["inactive"] = 73)
            .ExportTo(1, data => { data.Remove("seed"); data.Remove("inactive"); return true; });
        var documentFields = Json.Parse("{\"width\":16}");
        var layerFields = Json.Parse("{\"opacity\":0.5,\"v3\":false,\"v4\":1}");
        var behaviourFields = Json.Parse("{\"scale\":8,\"seed\":1337,\"inactive\":73}");
        var oldDocument = document.SelectVersion(documentFields, out int dv);
        var oldLayer = layer.SelectVersion(layerFields, out int lv);
        var oldBehaviour = behaviour.SelectVersion(behaviourFields, out int bv);
        t.Equal(2, dv, "Independent document minimum"); t.Equal(2, lv, "Independent layer minimum");
        t.Equal(1, bv, "Independent behaviour minimum");
        SameJson(t, documentFields, document.Upgrade(oldDocument, dv), "Document reverse validation");
        SameJson(t, layerFields, layer.Upgrade(oldLayer, lv), "Layer reverse validation");
        SameJson(t, behaviourFields, behaviour.Upgrade(oldBehaviour, bv), "Behaviour reverse validation including inactive field");
    });

    static Json Full(WhimTexDocument document, bool omitDrawing = false) => Json.Parse(WhimTexDocumentJson.Write(document,
        new WhimTexJsonWriteOptions { Mode = WhimTexJsonWriteMode.Full, AllowDrawingOmission = omitDrawing }).Json);

    public static string RunVersionSelection() => TestContext.Run("Minimum lossless versions selected independently for every owner", t =>
    {
        var types = new Types();
        var document = types.Register(typeof(WhimTexDocument), "tests.document", 3)
            .UpgradeFrom(1, data => data["document"]["quality"] = 0)
            .UpgradeFrom(2, data => data["document"]["mode"] = 0)
            .ExportTo(1, data =>
            {
                if ((int)data["document"]["quality"] != 0 || (int)data["document"]["mode"] != 0) return false;
                data["document"].Remove("quality"); data["document"].Remove("mode"); return true;
            })
            .ExportTo(2, data => { if ((int)data["document"]["mode"] != 0) return false; data["document"].Remove("mode"); return true; });
        var layer = types.Register(typeof(Layer), "tests.layer", 2).UpgradeFrom(1, data => data["layerSetting"] = 0)
            .ExportTo(1, data => { if ((int)data["layerSetting"] != 0) return false; data.Remove("layerSetting"); return true; });
        var behaviour = types.Register(typeof(NoiseLayerBehaviour), "tests.noise", 2).UpgradeFrom(1, data => data["inactiveSetting"] = 0)
            .ExportTo(1, data => { if ((int)data["inactiveSetting"] != 0) return false; data.Remove("inactiveSetting"); return true; });
        var baseline = Json.Parse("{\"format\":\"whimtex.document\",\"documentVersion\":3,\"document\":{\"width\":16,\"quality\":0,\"mode\":0},\"layers\":[{\"layerVersion\":2,\"id\":\"one\",\"layerSetting\":0,\"behaviour\":{\"type\":\"tests.noise\",\"behaviourVersion\":2,\"data\":{\"value\":7,\"inactiveSetting\":0}}}]}");
        foreach (int mask in new[] { 0, 1, 2, 4, 8, 15 })
        {
            var source = baseline.DeepClone();
            source["document"]["quality"] = (mask & 1) == 0 ? 0 : 5;
            source["document"]["mode"] = (mask & 2) == 0 ? 0 : 2;
            source["layers"][0]["layerSetting"] = (mask & 4) == 0 ? 0 : 9;
            source["layers"][0]["behaviour"]["data"]["inactiveSetting"] = (mask & 8) == 0 ? 0 : 13;
            var snapshot = source.DeepClone(); var selected = types.SelectVersions(source);
            t.Equal((mask & 2) != 0 ? 3 : (mask & 1) != 0 ? 2 : 1, (int)selected["documentVersion"], "Minimum document version " + mask);
            t.Equal((mask & 4) != 0 ? 2 : 1, (int)selected["layers"][0]["layerVersion"], "Minimum layer version " + mask);
            t.Equal((mask & 8) != 0 ? 2 : 1, (int)selected["layers"][0]["behaviour"]["behaviourVersion"], "Inactive behaviour state constrains version " + mask);
            SameJson(t, snapshot, source, "Version selection never mutates caller data " + mask);
            int dv = (int)selected["documentVersion"]; selected.Remove("documentVersion");
            var restored = document.Upgrade(selected, dv); restored["documentVersion"] = 3;
            var selectedLayer = restored["layers"][0]; int lv = (int)selectedLayer["layerVersion"]; selectedLayer.Remove("layerVersion");
            selectedLayer = layer.Upgrade(selectedLayer, lv); selectedLayer["layerVersion"] = 2; restored["layers"][0] = selectedLayer;
            var owner = selectedLayer["behaviour"]; owner["data"] = behaviour.Upgrade(owner["data"], (int)owner["behaviourVersion"]); owner["behaviourVersion"] = 2;
            SameJson(t, snapshot, restored, "Selected tree reconstructs every current field " + mask);
        }
        var lossy = new Types();
        lossy.Register(typeof(WhimTexDocument), "tests.document", 2).UpgradeFrom(1, data => data["document"]["quality"] = 0)
            .ExportTo(1, data => { data["document"].Remove("quality"); return true; });
        lossy.Register(typeof(Layer), "tests.layer"); lossy.Register(typeof(NoiseLayerBehaviour), "tests.noise");
        var invalid = baseline.DeepClone(); invalid["document"]["quality"] = 99;
        var before = invalid.DeepClone();
        Throws<WhimTexDocumentException>(t, () => lossy.SelectVersions(invalid), "Successful but lossy root exporter is rejected");
        SameJson(t, before, invalid, "Root export failure does not damage caller");
    });

    static void ReadRejected(TestContext t, Json root, string label)
        => Throws<WhimTexDocumentException>(t, () => { using var read = WhimTexDocumentJson.Read(root.ToString(), false); }, label);

    static void Envelopes(TestContext t, Json root)
    {
        t.Equal("whimtex.document", (string)root["format"], "Current document format");
        t.Equal(1, (int)root["documentVersion"], "Root uses documentVersion v1");
        t.True(root["version"] == null, "Old root version is absent");
        void Visit(Json layers)
        {
            for (int i = 0; i < layers.Count; i++)
            {
                var layer = layers[i]; var behaviour = layer["behaviour"];
                t.True((int)layer["layerVersion"] >= 1 && (int)layer["layerVersion"] <= 4, "Supported layer version " + i);
                t.Equal(1, (int)behaviour["behaviourVersion"], "Behaviour v1 " + i);
                t.True(behaviour.Count == 3 && behaviour["data"]?.Type == "Object" && behaviour["$type"] == null,
                    "Behaviour has exactly type/behaviourVersion/data");
                t.True(((string)behaviour["type"]).StartsWith("whimtex.", StringComparison.Ordinal), "Builtin writer emits a permanent type ID");
                t.True(layer["rendering"]?.Type == "Object" && layer["opacity"] == null && layer["blendMode"] == null,
                    "Layer rendering fields have their own wrapper");
                if (layer["children"]?.Type == "Array") Visit(layer["children"]);
            }
        }
        Visit(root["layers"]);
    }

    public static string RunJson() => TestContext.Run("Document v1 envelopes, defaults, optional IDs and inactive fields", t =>
    {
        const string minimal = "{\"format\":\"whimtex.document\",\"document\":{\"width\":16,\"height\":12}," +
            "\"layers\":[{\"behaviour\":{\"type\":\"noise\",\"data\":{}}}]}";
        using var initial = WhimTexDocumentJson.Read(minimal, false);
        t.Equal(0, initial.Warnings.Count, "Minimal current document has no warning");
        var document = initial.Document;
        var noise = (NoiseLayerBehaviour)document.layers[0].Behaviour;
        var defaults = new NoiseLayerBehaviour();
        t.Equal(defaults.seed, noise.seed, "Missing noise seed uses current default");
        t.Equal(defaults.scale, noise.scale, "Missing scale uses current default");
        t.Equal(defaults.warpStrength, noise.warpStrength, "Missing inactive field uses current default");
        t.Equal(1f, document.layers[0].opacity, "Missing rendering wrapper uses current layer defaults");
        t.True(!string.IsNullOrEmpty(document.layers[0].Id), "Missing layer ID is generated");
        var canonical = Full(document);
        Envelopes(t, canonical);
        for (int mask = 0; mask < 8; mask++)
        {
            var missing = Clone(canonical);
            if ((mask & 1) != 0) missing.Remove("documentVersion");
            if ((mask & 2) != 0) missing["layers"][0].Remove("layerVersion");
            if ((mask & 4) != 0) missing["layers"][0]["behaviour"].Remove("behaviourVersion");
            using var read = WhimTexDocumentJson.Read(missing.ToString(), false);
            SameJson(t, canonical, Full(read.Document), "Every missing-version combination defaults independently: " + mask);
        }
        var badValues = new[] { Json.Scalar(0), Json.Scalar(-1), Json.Scalar(5), Json.Scalar(int.MaxValue),
            Json.Scalar(1.5), Json.Scalar("1"), Json.Scalar(null), Json.Scalar(true) };
        foreach (var bad in badValues)
        {
            var root = Clone(canonical); root["documentVersion"] = bad.DeepClone();
            ReadRejected(t, root, "Invalid documentVersion " + bad);
            root = Clone(canonical); root["layers"][0]["layerVersion"] = bad.DeepClone();
            ReadRejected(t, root, "Invalid layerVersion " + bad);
            root = Clone(canonical); root["layers"][0]["behaviour"]["behaviourVersion"] = bad.DeepClone();
            ReadRejected(t, root, "Invalid behaviourVersion " + bad);
        }
        var legacy = Clone(canonical); legacy.Remove("documentVersion"); legacy["version"] = 3;
        ReadRejected(t, legacy, "Explicit old document format is not current missing-version shorthand");
        legacy["documentVersion"] = 1;
        ReadRejected(t, legacy, "Mixing old and new version fields is rejected");
        var legacyBehaviour = Clone(canonical);
        legacyBehaviour["layers"][0]["behaviour"] = Json.Parse("{\"$type\":\"NoiseLayerBehaviour\"}");
        ReadRejected(t, legacyBehaviour, "Old flattened behaviour format is rejected");
        foreach (string type in new[] { "missing", "vendor.missing", "whimtex.document", "whimtex.layer" })
        {
            var root = Clone(canonical); root["layers"][0]["behaviour"]["type"] = type;
            ReadRejected(t, root, "Unknown or non-behaviour type " + type);
        }
        var flatRendering = Clone(canonical); flatRendering["layers"][0]["opacity"] = .25;
        ReadRejected(t, flatRendering, "Flattened rendering field is rejected");
        var unknownRendering = Clone(canonical); unknownRendering["layers"][0]["rendering"]["unknown"] = 1;
        ReadRejected(t, unknownRendering, "Unknown rendering field is rejected");

        noise.warp = NoiseLayerBehaviour.WarpType.None; noise.warpStrength = 73;
        noise.linkScale = false; noise.scale = 3.25f; noise.scaleY = 6.75f; noise.scaleZ = 19.5f;
        noise.seed = -412; document.layers[0].enabled = false; document.layers[0].opacity = .375f;
        var transform = document.layers[0].transform;
        transform.rotation = 37.123456789012344;
        transform.position = new Double2(0.12345678901234566, -12.987654321098764);
        transform.scale = new Double2(1.0000000000000002, .9876543210987654);
        document.layers[0].transform = transform;
        var expected = Full(document);
        foreach (WhimTexJsonWriteMode mode in Enum.GetValues(typeof(WhimTexJsonWriteMode)))
        {
            var written = WhimTexDocumentJson.Write(document, new WhimTexJsonWriteOptions { Mode = mode });
            using var read = WhimTexDocumentJson.Read(written.Json, false);
            SameJson(t, expected, Full(read.Document), "Full current state survives " + mode);
            var actual = read.Document.layers[0]; var loaded = (NoiseLayerBehaviour)actual.Behaviour;
            t.Equal(73f, loaded.warpStrength, "Inactive warp strength survives " + mode);
            t.Equal(19.5f, loaded.scaleZ, "Inactive third dimension survives " + mode);
            t.True(!actual.enabled, "Disabled layer survives " + mode);
            t.Equal(BitConverter.DoubleToInt64Bits(transform.rotation), BitConverter.DoubleToInt64Bits(actual.transform.rotation), "Rotation retains every double bit " + mode);
            t.Equal(BitConverter.DoubleToInt64Bits(transform.position.x), BitConverter.DoubleToInt64Bits(actual.transform.position.x), "Position retains every double bit " + mode);
            t.Equal(BitConverter.DoubleToInt64Bits(transform.scale.x), BitConverter.DoubleToInt64Bits(actual.transform.scale.x), "Scale retains every double bit " + mode);
            using var again = WhimTexDocumentJson.Read(Full(read.Document).ToString(), false);
            SameJson(t, expected, Full(again.Document), "Repeated full roundtrip is stable " + mode);
            SameJson(t, expected, Full(document), "Writer does not change source " + mode);
        }
        using var nested = WhimTexDocumentJson.Read("{\"format\":\"whimtex.document\",\"layers\":[" +
            "{\"behaviour\":{\"type\":\"group\",\"data\":{}},\"children\":[" +
            "{\"behaviour\":{\"type\":\"noise\",\"data\":{}}}," +
            "{\"behaviour\":{\"type\":\"gradient\",\"data\":{\"gradientType\":\"Linear\"}}}]}]}", false);
        var ids = new HashSet<string>();
        var group = nested.Document.layers[0];
        t.True(ids.Add(group.Id) && ids.Add(group.children[0].Id) && ids.Add(group.children[1].Id), "Generated optional IDs are unique through children");
        var nestedFull = Full(nested.Document); Envelopes(t, nestedFull);
        using var nestedAgain = WhimTexDocumentJson.Read(nestedFull.ToString(), false);
        SameJson(t, nestedFull, Full(nestedAgain.Document), "Nested optional IDs become stable persisted IDs");
    });

    static object Call(object owner, string name, params object[] arguments)
        => Invoke(owner.GetType().GetMethod(name, Instance) ?? throw new MissingMethodException(owner.GetType().FullName, name), owner, arguments);

    sealed class Owned : IDisposable
    {
        readonly List<Object> objects = new List<Object>();
        readonly RenderTexture previous = RenderTexture.active;
        readonly bool srgb = GL.sRGBWrite;
        string folder;
        bool temporary;
        internal T Track<T>(T value) where T : Object { objects.Add(value); return value; }
        internal string Folder(bool asset = true)
        {
            if (folder != null) return folder;
            if (!asset)
            {
                temporary = true;
                folder = Path.Combine("Temp/WhimTex", "DocumentRecords_" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(folder);
                return folder;
            }
            string name = "__WhimTexDocumentV1_" + Guid.NewGuid().ToString("N");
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
                if (temporary && folder != null)
                {
                    foreach (string file in Directory.GetFiles(folder)) File.Delete(file);
                    Directory.Delete(folder);
                }
                else if (folder != null && !AssetDatabase.DeleteAsset(folder) && Directory.Exists(folder))
                    throw new IOException("Failed to remove owned TIFF fixture: " + folder);
            }
        }
    }

    static Layer Add(List<Layer> layers, LayerBehaviour behaviour, string name)
    {
        var layer = new Layer(behaviour) { layerName = name };
        Call(layer, "AssignNewId"); layers.Add(layer); return layer;
    }

    static Color32[] DrawingPixels()
    {
        var pixels = new Color32[12];
        for (int i = 0; i < pixels.Length; i++)
            pixels[i] = new Color32((byte)(i * 19 + 2), (byte)(251 - i * 17), (byte)(i * 7 + 31), (byte)(i * 23));
        return pixels;
    }

    static void VerifyDrawing(TestContext t, DrawingLayerBehaviour drawing, Color32[] expected)
    {
        // This is owned by the behaviour, not a caller-owned preview; do not destroy it.
        var pixels = drawing.GetPreviewTexture(4);
        t.True(pixels != null && pixels.width == 4 && pixels.height == 3, "Original Drawing dimensions survive canvas fitting");
        var actual = pixels.GetPixels32();
        t.Equal(expected.Length, actual.Length, "Drawing pixel count");
        for (int i = 0; i < expected.Length; i++) t.Equal(expected[i], actual[i], "Exact raw Drawing RGBA including transparent RGB " + i);
    }

    static DrawingLayerBehaviour FixtureDrawing(WhimTexDocument document)
        => (DrawingLayerBehaviour)document.layers[0].children[0].children[0].Behaviour;

    static bool Deferred(DrawingLayerBehaviour drawing)
        => (bool)typeof(DrawingLayerBehaviour).GetProperty("HasDeferredTexture", Instance).GetValue(drawing);

    public static string RunStorageRecords() => TestContext.Run("Document streaming records: frozen fields, encodings, legacy read and safe rejection", t =>
    {
        using var owned = new Owned();
        var document = owned.Track(ScriptableObject.CreateInstance<WhimTexDocument>());
        document.hideFlags = HideFlags.HideAndDontSave;
        document.width = 16; document.height = 12; document.pixelScale = 1.25f;
        var group = Add(document.layers, new GroupLayerBehaviour(), "Group / 组");
        group.children = new List<Layer>(); group.enabled = false;
        var child = Add(group.children, new ColorFillLayerBehaviour(), "Color / цвет");
        child.opacity = .3125f; child.clippingMask = true;
        child.transform.position = new Double2(.12345678901234566, -.9876543210987654);
        Call(document, "NormalizeModel");
        var model = Full(document); model["writeMode"] = "FullOptimized";
        var snapshot = model.DeepClone();
        var binary = (byte[])Storage("Encode", model.Raw);
        var decoded = new Json(Storage("Decode", binary));
        SameJson(t, snapshot, decoded, "Explicit binary records preserve every canonical field");
        SameJson(t, snapshot, model, "Capture leaves source tokens unchanged");
        t.Equal("WTRW", System.Text.Encoding.ASCII.GetString(binary, 0, 4), "Binary codec marker");
        t.Equal((byte)1, binary[4], "Binary encoding v1");
        var recordJson = (string)Storage("EncodeJson", model.Raw);
        SameJson(t, snapshot, new Json(Storage("DecodeJson", recordJson)), "Same records in stream JSON");
        var wire = Json.Parse(recordJson);
        t.Equal("whimtex.document", (string)wire["$root"]["$type"], "Canonical permanent document ID");
        t.Equal(1, (int)wire["$root"]["documentVersion"], "Document v1");
        t.Equal(1, (int)wire["$root"]["$fields"]["layers"]["$items"][0]["layerVersion"], "Nested layer v1");
        var alias = wire.DeepClone(); alias["$root"]["$type"] = "document";
        SameJson(t, snapshot, new Json(Storage("DecodeJson", alias.ToString())), "Registered alias reads canonically");

        // Defaults belong to v1 record factories, not mutable tool preferences.
        var defaults = wire.DeepClone(); defaults["$root"]["$fields"].Remove("pixelScale");
        var defaultModel = new Json(Storage("DecodeJson", defaults.ToString()));
        t.Equal(1.0, (double)defaultModel["document"]["pixelScale"], "Missing v1 pixelScale has frozen default");
        defaults = wire.DeepClone(); defaults["$root"]["$fields"]["layers"]["$items"][0]["$fields"].Remove("enabled");
        defaultModel = new Json(Storage("DecodeJson", defaults.ToString()));
        t.Equal("True", defaultModel["layers"][0]["enabled"].ToString(), "Missing layer enabled defaults true");

        void Reject(Json invalid, string label) => Throws<Exception>(t, () => Storage("DecodeJson", invalid.ToString()), label);
        var changed = wire.DeepClone(); changed["$root"]["$fields"]["future"] = 15;
        Reject(changed, "Unknown document field refuses lossy materialization");
        changed = wire.DeepClone(); changed["$root"]["documentVersion"] = 2;
        Reject(changed, "Future compatible root refuses until live opaque retention is implemented");
        changed = wire.DeepClone(); changed["$root"]["$minimumReaderVersion"] = 2;
        Reject(changed, "Incompatible root fails");
        changed = wire.DeepClone(); changed["$root"]["$type"] = "unregistered.document";
        Reject(changed, "No arbitrary type activation");
        changed = wire.DeepClone(); changed["$root"]["$fields"]["layers"]["$items"][0]["$fields"]["future"] = 9;
        Reject(changed, "Unknown nested layer field is detected");
        changed = wire.DeepClone(); changed["$root"]["$fields"]["layers"]["$items"][0]["layerVersion"] = 5;
        Reject(changed, "Future layer version detected independently");
        changed = wire.DeepClone(); changed["$root"]["$fields"]["settingsV1"] = "{\"width\":9}";
        Reject(changed, "Body cannot override explicit fields");
        changed = wire.DeepClone(); changed["$root"]["$fields"]["settingsV1"] = "{\"lights\":[],\"lights\":[]}";
        Reject(changed, "Duplicate body keys fail");
        changed = wire.DeepClone(); changed["$root"]["$fields"]["layers"]["$items"][0]["$fields"].Remove("id");
        Reject(changed, "Missing durable layer ID fails");
        changed = wire.DeepClone(); changed["$root"]["$fields"]["layers"]["$items"][0]["$fields"]["behaviourV1"] = "{} trailing";
        Reject(changed, "Trailing body data fails");

        for (int length = 0; length < binary.Length; length += Math.Max(1, binary.Length / 31))
        {
            var truncated = new byte[length]; Array.Copy(binary, truncated, length);
            Throws<Exception>(t, () => Storage("Decode", truncated), "Truncation at " + length);
        }
        var trailing = new byte[binary.Length + 1]; Array.Copy(binary, trailing, binary.Length);
        Throws<Exception>(t, () => Storage("Decode", trailing), "Trailing binary bytes fail");
        var unknownEncoding = (byte[])binary.Clone(); unknownEncoding[4] = 2;
        Throws<Exception>(t, () => Storage("Decode", unknownEncoding), "Future wire encoding fails");

        var codec = typeof(WhimTexDocument).Assembly.GetType("DCFApixels.WhimTex.WhimTexDocumentSerializer", true);
        using var container = new WhimTexDocumentContainer();
        WhimTexDocument ReadModel(byte[] data)
        {
            var result = Invoke(codec.GetMethod("Deserialize", BindingFlags.Static | BindingFlags.Public), null,
                data, container, typeof(WhimTexDocument), null, false);
            return owned.Track((WhimTexDocument)result.GetType().GetProperty("Model", Instance).GetValue(result));
        }
        // Independent legacy framing: do not ask the new writer to generate its own oracle.
        var legacy = System.Text.Encoding.UTF8.GetBytes("WTDocument\0" + snapshot.ToString());
        var oldLoaded = ReadModel(legacy);
        var newLoaded = ReadModel(binary);
        SameJson(t, Full(document), Full(oldLoaded), "Previous WTDocument v1 reads without rewriting original");
        SameJson(t, Full(document), Full(newLoaded), "New records reconstruct the same live model");
        t.Equal(child.Id, newLoaded.layers[0].children[0].Id, "Durable child ID survives");
        var resaved = (byte[])Invoke(codec.GetMethod("Serialize", BindingFlags.Static | BindingFlags.Public), null, oldLoaded, container);
        t.Equal("WTRW", System.Text.Encoding.ASCII.GetString(resaved, 0, 4), "Explicit resave upgrades old model encoding");
        SameJson(t, Full(document), Full(ReadModel(resaved)), "Legacy read / new save / read preserves state");
        Throws<Exception>(t, () => ReadModel(unknownEncoding), "Dispatch must not fall back after invalid WTRW");
        var wrongKind = (byte[])binary.Clone(); wrongKind[0] = 0;
        Throws<Exception>(t, () => ReadModel(wrongKind), "Unknown model marker fails");

        // Persistence records are transient; live native Undo continues to own the model.
        Undo.IncrementCurrentGroup();
        Undo.RegisterCompleteObjectUndo(newLoaded, "Owned streaming record test");
        newLoaded.layers[0].children[0].layerName = "Edited";
        Undo.FlushUndoRecordObjects(); Undo.PerformUndo();
        t.Equal(child.layerName, newLoaded.layers[0].children[0].layerName, "Undo on reloaded document");
        Undo.PerformRedo();
        t.Equal("Edited", newLoaded.layers[0].children[0].layerName, "Redo on reloaded document");
        var edited = (byte[])Invoke(codec.GetMethod("Serialize", BindingFlags.Static | BindingFlags.Public), null, newLoaded, container);
        t.Equal("Edited", ReadModel(edited).layers[0].children[0].layerName, "Redo then save/reopen retains edit");

        // Freeze the adapter's field IDs independently of its schema/writer.
        byte[] ReferenceRecord(bool futureField)
        {
            using var stream = new MemoryStream();
            using var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, true);
            void Var(uint value) { while (value >= 128) { writer.Write((byte)(value | 128)); value >>= 7; } writer.Write((byte)value); }
            void Tag(int id, uint kind) => Var(((uint)id + 1) << 5 | kind);
            void Text(string text) { byte[] data = System.Text.Encoding.UTF8.GetBytes(text); Var((uint)data.Length); writer.Write(data); }
            writer.Write(new byte[] { 87, 84, 82, 87, 1 }); Text("whimtex.document"); Var(1); Var(1);
            Tag(0, 3); writer.Write(17); Tag(1, 3); writer.Write(13); Tag(2, 7); writer.Write(2.5f);
            Tag(3, 9); Text("{}"); Tag(4, 19); Var(1);
            writer.Write((byte)18); // sequence item kind: record, with no declared type name
            Var(0); Var(1); Var(1);
            Tag(0, 9); Text("fixed-layer-id"); Tag(1, 9); Text("Frozen name");
            Tag(2, 2); writer.Write(false); Tag(3, 2); writer.Write(true); Tag(4, 1);
            Tag(5, 9); Text("{}"); Tag(6, 9); Text("{\"type\":\"whimtex.color\",\"behaviourVersion\":1,\"data\":{}}");
            Var(0); Tag(5, 9); Text("Compact");
            if (futureField) { Tag(50, 3); writer.Write(42); }
            Var(0); writer.Flush(); return stream.ToArray();
        }
        var oracle = new Json(Storage("Decode", ReferenceRecord(false)));
        t.Equal(17, (int)oracle["document"]["width"], "Frozen document field 0");
        t.Equal(13, (int)oracle["document"]["height"], "Frozen document field 1");
        t.Equal(2.5, (double)oracle["document"]["pixelScale"], "Frozen document field 2");
        t.Equal("Compact", (string)oracle["writeMode"], "Frozen document field 5");
        t.Equal("fixed-layer-id", (string)oracle["layers"][0]["id"], "Frozen layer field 0");
        t.Equal("Frozen name", (string)oracle["layers"][0]["layerName"], "Frozen layer field 1");
        t.Equal("False", oracle["layers"][0]["enabled"].ToString(), "Frozen layer field 2");
        t.Equal("True", oracle["layers"][0]["clippingMask"].ToString(), "Frozen layer field 3");
        t.Equal("Null", oracle["layers"][0]["children"].Type, "Frozen layer field 4");
        t.Equal("whimtex.color", (string)oracle["layers"][0]["behaviour"]["type"], "Frozen layer field 6");
        t.True(ReferenceRecord(false).AsSpan().SequenceEqual((byte[])Storage("Encode", oracle.Raw)), "Writer matches frozen independent bytes");
        Throws<WhimTexDocumentException>(t, () => Storage("Decode", ReferenceRecord(true)), "Unknown binary field cannot be lost at the live boundary");
    });

    public static string RunTiff() => TestContext.Run("Document v1 normal TIFF save, deferred reopen and graph/code persistence", t => Tiff(t, true));
    public static string RunStorageTiff() => TestContext.Run("Streaming records in temporary TIFF: pixels, comments, copy, Code/Graph and deferred reopen", t => Tiff(t, false));

    static readonly Type StorageAdapter = typeof(WhimTexDocument).Assembly.GetType("DCFApixels.WhimTex.WhimTexDocumentStorage", true);
    static object Storage(string method, params object[] args) => Invoke(StorageAdapter.GetMethod(method, BindingFlags.Static | BindingFlags.NonPublic), null, args);

    static string SaveFixture(WhimTexDocument document, string path, bool asset)
    {
        if (asset) return WhimTexDocumentFile.Save(document, path);
        // Exercise the production model writer and carrier without creating/importing assets.
        using var container = new WhimTexDocumentContainer();
        var codec = typeof(WhimTexDocument).Assembly.GetType("DCFApixels.WhimTex.WhimTexDocumentSerializer", true);
        var bytes = (byte[])Invoke(codec.GetMethod("Serialize", BindingFlags.Static | BindingFlags.Public), null, document, container);
        container.Set(WhimTexDocumentContainer.DocumentBlock, bytes, System.IO.Compression.CompressionLevel.Optimal);
        var composite = document.ComposeCanvas();
        try
        {
            var carrier = typeof(WhimTexDocument).Assembly.GetType("DCFApixels.WhimTex.WhimTexTiffCarrier", true);
            var data = (byte[])Invoke(carrier.GetMethod("Write", BindingFlags.Static | BindingFlags.Public), null, container, composite, (bool?)document.outputSrgb);
            File.WriteAllBytes(path, data);
            return path;
        }
        finally { if (composite != null) Object.DestroyImmediate(composite); }
    }

    static void Tiff(TestContext t, bool asset)
    {
        using var owned = new Owned();
        var document = owned.Track(ScriptableObject.CreateInstance<WhimTexDocument>());
        document.hideFlags = HideFlags.HideAndDontSave;
        document.width = 16; document.height = 12; document.outputSrgb = false; document.outputFilter = FilterMode.Point;
        var outer = Add(document.layers, new GroupLayerBehaviour(), "Outer v1");
        outer.children ??= new List<Layer>(); outer.opacity = .625f;
        outer.transform.position = new Double2(.12345678901234566, -.9876543210987654);
        outer.transform.rotation = 17.123456789012344;
        var inner = Add(outer.children, new GroupLayerBehaviour(), "Inner v1");
        inner.children ??= new List<Layer>();
        var drawing = new DrawingLayerBehaviour();
        var drawingLayer = Add(inner.children, drawing, "Owned pixels");
        var raw = owned.Track(new Texture2D(4, 3, TextureFormat.RGBA32, false, true));
        var expectedPixels = DrawingPixels(); raw.SetPixels32(expectedPixels); raw.Apply(false, false);
        Call(drawing, "AdoptStoredTexture", raw);
        var gradientLayer = Add(inner.children, new GradientLayerBehaviour
        { gradientType = GradientLayerBehaviour.GradientType.Linear, circularRepetitions = 3.25f, circularStartAngle = 123.75f }, "Gradient dormant angular settings");
        var noiseLayer = Add(outer.children, new NoiseLayerBehaviour
        { seed = -701, scale = 3.5f, scaleY = 7.25f, scaleZ = 19.5f, linkScale = false,
            warp = NoiseLayerBehaviour.WarpType.None, warpStrength = 73f }, "Noise dormant warp");
        noiseLayer.opacity = .25f;
        var shader = new ShaderLayerBehaviour { mode = ShaderProgramMode.Graph, draftGraph = ShaderGraph.CreateDefault() };
        shader.draftGraph.parameters[0].colorValue = new Color(.25f, .5f, .75f, .625f);
        shader.draftGraph.notes.Add(new ShaderGraphNote { title = "Stored graph", contents = "Version one", position = new Vector2(23, 41) });
        // CreateDefault leaves parameterLayout empty. Author the normal layout before
        // compilation captures workingGraph, so reader normalization is not mistaken for data loss.
        var layout = typeof(ShaderGraph).Assembly.GetType("DCFApixels.WhimTex.ShaderGraphParameterLayout", true);
        Invoke(layout.GetMethod("Normalize", BindingFlags.Static | BindingFlags.NonPublic), null, shader.draftGraph);
        t.Equal(1, shader.draftGraph.parameterLayout.Count, "Authored graph explicitly lays out its parameter");
        t.Equal(shader.draftGraph.parameters[0].id, shader.draftGraph.parameterLayout[0].parameterId, "Layout references the authored parameter");
        shader.draftCode = "float4 ApplyFX(PinnedUV uv, float4 color) { return float4(0.125,0.25,0.5,1); }";
        shader.workingCode = shader.draftCode;
        var graphLayer = Add(document.layers, shader, "Graph with inactive Code"); graphLayer.opacity = .375f;
        Call(document, "NormalizeModel");
        t.True((bool)Call(shader, "CompileGraph", document), "Owned graph compiles for normal TIFF saving");
        t.Equal(1, shader.program.workingGraph.parameterLayout.Count, "Working graph captures the normalized authored layout");
        var comment = document.AddComment(new Vector2(.25f, .75f), "Document v1 / 评论\nOwned Drawing", "Fixture author",
            attachments: new List<WhimTexCommentAttachment> { WhimTexCommentAttachment.ForLayer(drawingLayer) });
        document.AddCommentMessage(comment.id, "Retain nested pixels and inactive settings", "Fixture reviewer");
        comment.messages[0].createdUtcTicks = new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc).Ticks;
        comment.messages[1].createdUtcTicks = comment.messages[0].createdUtcTicks + TimeSpan.TicksPerMinute;
        document.SetCommentStatus(comment.id, WhimTexCommentStatus.AwaitingReview);
        var effect = owned.Track((ShaderFX)Call(document, "AddEmbeddedShaderFX", gradientLayer));
        Call(effect, "SetDraftCode", "float4 ApplyFX(PinnedUV uv, float4 color) { return color * float4(0.5,1,0.75,1); }");
        Call(effect, "CompileAgentDraft");
        t.True((bool)typeof(ShaderFX).GetProperty("HasWorkingShader", Instance).GetValue(effect), "Owned FX has an executable program");
        effect.Active = false;
        noiseLayer.fx.Add(effect);
        var beforeComposite = owned.Track(document.ComposeCanvas());
        var expectedComposite = beforeComposite.GetPixels();
        var before = Full(document, true); Envelopes(t, before);
        string path = SaveFixture(document, owned.Folder(asset) + "/document-v1.tiff", asset);
        t.True(File.Exists(path) && WhimTexDocumentFile.IsDocument(path), "Writer saves a recognized TIFF");
        if (asset) t.True(AssetImporter.GetAtPath(path) is TextureImporter, "Native texture importer owns the saved carrier");

        var carrier = typeof(WhimTexDocument).Assembly.GetType("DCFApixels.WhimTex.WhimTexTiffCarrier", true);
        using (var container = (WhimTexDocumentContainer)Invoke(carrier.GetMethod("OpenContainer", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic), null, path))
        {
            byte[] bytes = container.Get(WhimTexDocumentContainer.DocumentBlock);
            byte[] signature = { 87, 84, 82, 87, 1 };
            t.True(bytes.Length > signature.Length, "TIFF model includes streaming record signature");
            for (int i = 0; i < signature.Length; i++) t.Equal(signature[i], bytes[i], "Canonical model signature byte " + i);
            var model = new Json(Storage("Decode", bytes));
            Envelopes(t, model);
        }
        var loaded = owned.Track(WhimTexDocumentFile.Load(path));
        t.True(loaded != document && !AssetDatabase.Contains(loaded), "Load reconstructs an independent transient document");
        var reopenedDrawing = FixtureDrawing(loaded);
        t.True(Deferred(reopenedDrawing),
            "Normal TIFF reopen defers raw Drawing decoding until first access");
        SameJson(t, before, Full(loaded, true), "TIFF reconstructs full JSON model including inactive state and IDs");
        t.Equal(1, loaded.comments.Count, "TIFF restores the separate comments block");
        t.Equal(comment.id, loaded.comments[0].id, "Comment ID survives TIFF");
        t.Equal(WhimTexCommentStatus.AwaitingReview, loaded.comments[0].Status, "Comment workflow status survives TIFF");
        t.Equal(2, loaded.comments[0].messages.Count, "Comment replies survive TIFF");
        t.Equal(comment.messages[0].text, loaded.comments[0].messages[0].text, "Unicode and multiline comment text survives TIFF");
        t.Equal(comment.messages[0].createdUtcTicks, loaded.comments[0].messages[0].createdUtcTicks, "Comment timestamp survives TIFF");
        t.Equal(1, loaded.comments[0].messages[0].attachments.Count, "Comment layer attachment survives TIFF");
        t.Equal(drawingLayer.Id, loaded.layers[0].children[0].children[0].Id, "Deeply nested Drawing ID survives");
        t.True(!ReferenceEquals(loaded.layers[0].children[0].children[1].fx[0], loaded.layers[0].children[1].fx[0]), "Independent FX ownership survives TIFF");
        t.True(!loaded.layers[0].children[1].fx[0].Active, "Disabled FX retains its full program and disabled state");

        // Save through the ordinary API before any explicit Drawing pixel access. Saving may
        // materialize its source; the reopened file must still have independent deferred pixels.
        t.True(Deferred(reopenedDrawing), "Metadata inspection leaves Drawing deferred before resave");
        string deferredPath = SaveFixture(loaded, owned.Folder(asset) + "/deferred-resave.tiff", asset);
        var deferredAgain = owned.Track(WhimTexDocumentFile.Load(deferredPath));
        t.True(Deferred(FixtureDrawing(deferredAgain)), "Resaving a deferred source produces a lazily opened Drawing");
        SameJson(t, before, Full(deferredAgain, true), "Resave before pixel access preserves complete state and comments");
        VerifyDrawing(t, FixtureDrawing(deferredAgain), expectedPixels);
        t.True(!Deferred(FixtureDrawing(deferredAgain)), "First pixel access materializes the resaved deferred Drawing");

        var cloneSource = owned.Track(WhimTexDocumentFile.Load(path));
        t.True(Deferred(FixtureDrawing(cloneSource)), "Clone fixture starts with deferred pixels");
        var clone = owned.Track((WhimTexDocument)Invoke(typeof(WhimTexDocumentFile).GetMethod("CreateEditableCopy",
            BindingFlags.Static | BindingFlags.NonPublic), null, cloneSource, true));
        t.True(clone != cloneSource && !AssetDatabase.Contains(clone), "Editable copy is an independent transient document");
        SameJson(t, before, Full(clone, true), "Editable copy retains complete graph, comments, dormant settings and IDs");
        var cloneDrawing = FixtureDrawing(clone);
        VerifyDrawing(t, cloneDrawing, expectedPixels);
        var clonePixels = cloneDrawing.GetPreviewTexture(4);
        var sourcePixels = FixtureDrawing(cloneSource).GetPreviewTexture(4);
        t.True(!ReferenceEquals(clonePixels, sourcePixels), "Editable copy owns distinct Drawing pixels");
        var cloneFx = clone.layers[0].children[1].fx[0];
        var sourceFx = cloneSource.layers[0].children[1].fx[0];
        t.True(!ReferenceEquals(cloneFx, sourceFx) && !ReferenceEquals(cloneFx, clone.layers[0].children[0].children[1].fx[0]),
            "Editable copy owns distinct FX for every entry");
        t.True(!ReferenceEquals(clone.comments[0], cloneSource.comments[0]) &&
            !ReferenceEquals(clone.comments[0].messages[0], cloneSource.comments[0].messages[0]), "Editable copy owns comment objects");
        clonePixels.SetPixel(1, 0, Color.magenta); clonePixels.Apply(false, false);
        cloneFx.Active = true;
        clone.comments[0].messages[0].text = "Changed only in the owned copy";
        SameJson(t, before, Full(cloneSource, true), "Editing copy FX and comments cannot change its source model");
        VerifyDrawing(t, FixtureDrawing(cloneSource), expectedPixels);
        Undo.ClearUndo(clone); Object.DestroyImmediate(clone);
        t.True(sourceFx != null && !sourceFx.Active, "Destroying the editable copy preserves source FX");
        VerifyDrawing(t, FixtureDrawing(cloneSource), expectedPixels);

        VerifyDrawing(t, reopenedDrawing, expectedPixels);
        t.True(!Deferred(reopenedDrawing), "Drawing access materializes deferred pixels");
        var afterComposite = owned.Track(loaded.ComposeCanvas()); var actualComposite = afterComposite.GetPixels();
        t.Equal(expectedComposite.Length, actualComposite.Length, "Composite dimensions survive");
        for (int i = 0; i < expectedComposite.Length; i++)
            for (int channel = 0; channel < 4; channel++)
                t.Near(expectedComposite[i][channel], actualComposite[i][channel], .00001, "TIFF rendered pixel " + i + " channel " + channel);
        var reopenedShader = (ShaderLayerBehaviour)loaded.layers[1].Behaviour;
        t.Equal(shader.draftCode, reopenedShader.draftCode, "Inactive Code survives active Graph");
        t.Equal(shader.draftGraph.edges.Count, reopenedShader.draftGraph.edges.Count, "Graph wiring survives");
        t.Equal("Version one", reopenedShader.draftGraph.notes[0].contents, "Graph authoring state survives");
        SameJson(t, before, Full(document, true), "Save/reopen does not mutate source model");
        // A second ordinary save/reopen also exercises materialized texture storage.
        SaveFixture(loaded, deferredPath, asset);
        var again = owned.Track(WhimTexDocumentFile.Load(deferredPath));
        SameJson(t, Full(loaded, true), Full(again, true), "Resaved TIFF retains the same complete model");
        VerifyDrawing(t, (DrawingLayerBehaviour)again.layers[0].children[0].children[0].Behaviour, expectedPixels);
    }
}
