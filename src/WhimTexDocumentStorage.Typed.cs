using System;
using System.Collections.Generic;
using DCFApixels.WhimTex.Storage;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace DCFApixels.WhimTex
{
    internal static partial class WhimTexDocumentStorage
    {
        // The bridge remains explicit for owners that have not acquired a typed contract.
        internal sealed class JsonBehaviourRecord : LayerBehaviourRecord
        {
            internal string Json;
            internal override LayerBehaviour Value => null;
            internal static readonly RecordSchema<JsonBehaviourRecord> Schema = new RecordSchema<JsonBehaviourRecord>(
                "whimtex.behaviour-json", _ => new JsonBehaviourRecord(), new[] { new RecordLayout(1, 1,
                    new FieldKey(0, "behaviourV1")) });
            public override void Transfer(ReadWriter rw)
            {
                while (rw.Next())
                    switch (rw.FieldID)
                    { case 0: rw.Field(ref Json); break; default: rw.EndWrite(); break; }
            }
        }

        internal static DocumentRecord CaptureTyped(WhimTexDocument document, JObject settings, WhimTexDocument.SettingsRecord typedSettings,
            Func<object, Type, JToken> legacy, Func<ShaderFX, ShaderFX.StorageRecord> effect,
            Func<ShaderLayerBehaviour, ShaderLayerBehaviour.StorageRecord> shaderOwner,
            Func<DrawingLayerBehaviour, DrawingLayerBehaviour.StorageRecord> drawingOwner,
            Func<FileLayerBehaviour, FileLayerBehaviour.StorageRecord> fileOwner,
            Func<TextLayerBehaviour, TextLayerBehaviour.StorageRecord> textOwner)
        {
            if(settings!=null) { settings.Remove("width"); settings.Remove("height"); settings.Remove("pixelScale"); }
            int count = 0;
            LayerRecord[] Layers(List<Layer> layers, int depth)
            {
                if (layers == null) return null;
                if (depth > 128) throw new WhimTexDocumentException("Layer nesting exceeds the storage limit.");
                var records = new LayerRecord[layers.Count];
                for (int i = 0; i < records.Length; i++)
                {
                    CountLayer(ref count);
                    var layer = layers[i] ?? throw new WhimTexDocumentException("A layer cannot be null.");
                    LayerBehaviourRecord generator;
                    if (layer.Behaviour is ColorFillLayerBehaviour color) generator = new ColorFillLayerBehaviour.StorageRecord(color);
                    else if (layer.Behaviour is ShaderLayerBehaviour shader) generator = shaderOwner(shader);
                    else if (layer.Behaviour is NoiseLayerBehaviour noise) generator = new NoiseLayerBehaviour.StorageRecord(noise);
                    else if (layer.Behaviour is GradientLayerBehaviour gradient) generator = new GradientLayerBehaviour.StorageRecord(gradient);
                    else if (layer.Behaviour is ShapeLayerBehaviour shape && LayerDataStorage.CanCapture(shape)) generator = new ShapeLayerBehaviour.StorageRecord(shape);
                    else if (layer.Behaviour is GroupLayerBehaviour group) generator = new GroupLayerBehaviour.StorageRecord(group);
                    else if (layer.Behaviour is BooleanGroupLayerBehaviour booleangroup && LayerDataStorage.CanCapture(booleangroup)) generator = new BooleanGroupLayerBehaviour.StorageRecord(booleangroup);
                    else if (layer.Behaviour is MorphGroupLayerBehaviour morphgroup && LayerDataStorage.CanCapture(morphgroup)) generator = new MorphGroupLayerBehaviour.StorageRecord(morphgroup);
                    else if (layer.Behaviour is BlurLayerBehaviour blur) generator = new BlurLayerBehaviour.StorageRecord(blur);
                    else if (layer.Behaviour is SharpenLayerBehaviour sharpen) generator = new SharpenLayerBehaviour.StorageRecord(sharpen);
                    else if (layer.Behaviour is NormalMapLayerBehaviour normalmap) generator = new NormalMapLayerBehaviour.StorageRecord(normalmap);
                    else if (layer.Behaviour is MakeSeamlessLayerBehaviour makeseamless) generator = new MakeSeamlessLayerBehaviour.StorageRecord(makeseamless);
                    else if (layer.Behaviour is VectorLayerBehaviour vector) generator = new VectorLayerBehaviour.StorageRecord(vector);
                    else if (layer.Behaviour is SDFLayerBehaviour sdf) generator = new SDFLayerBehaviour.StorageRecord(sdf);
                    else if (layer.Behaviour is OutlineLayerBehaviour outline) generator = new OutlineLayerBehaviour.StorageRecord(outline);
                    else if (layer.Behaviour is PendingLayerBehaviour pending) generator = new PendingLayerBehaviour.StorageRecord(pending);
                    else if (layer.Behaviour is DrawingLayerBehaviour drawing && (drawing.brushDynamics?.hlslParameters == null ||
                        drawing.brushDynamics.hlslParameters.Count <= MaximumSequenceItems)) generator = drawingOwner(drawing);
                    else if (layer.Behaviour is FileLayerBehaviour file) generator = fileOwner(file);
                    else if (layer.Behaviour is TextLayerBehaviour text) generator = textOwner(text);
                    else
                    {
                        var body = legacy(layer.Behaviour, typeof(LayerBehaviour)) as JObject
                            ?? throw new WhimTexDocumentException("A layer requires a behaviour.");
                        var contract = WhimTexDocumentTypes.Default.Resolve((string)body["type"]);
                        body["data"] = contract.SelectVersion((JObject)body["data"], out int version);
                        body["behaviourVersion"] = version;
                        generator = new JsonBehaviourRecord { Json = Compact(body) };
                    }
                    bool shaderLayout = layer.Behaviour is ShaderLayerBehaviour || layer.fx?.Count > 0;
                    ShaderFX.StorageRecord[] effects = null;
                    if(shaderLayout && layer.fx != null)
                    {
                        effects=new ShaderFX.StorageRecord[layer.fx.Count];
                        for(int f=0;f<effects.Length;f++) effects[f]=layer.fx[f]==null ? null : effect(layer.fx[f]);
                    }
                    records[i] = new LayerRecord
                    {
                        Version = shaderLayout ? 4 : 3, Id = layer.Id, Name = layer.layerName, Enabled = layer.enabled, ClippingMask = layer.clippingMask,
                        Common = new Layer.StorageRecord(layer), Generator = generator,
                        Effects = shaderLayout ? null : Compact(new JObject { ["fx"] = legacy(layer.fx, typeof(List<ShaderFX>)) }),
                        TypedEffects = effects,
                        Children = Layers(layer.children, depth + 1)
                    };
                }
                return records;
            }
            return new DocumentRecord { Width = document.width, Height = document.height, PixelScale = document.pixelScale,
                Settings = settings==null ? null : Compact(settings), TypedSettings=typedSettings,
                WriteMode = document.jsonWriteMode.ToString(), Layers = Layers(document.layers, 0) };
        }

        internal static JObject ReadTree(DocumentRecord record, out Dictionary<string, LayerRecord> typedLayers)
        {
            var typed = new Dictionary<string, LayerRecord>(StringComparer.Ordinal);
            int count = 0;
            JToken Layers(LayerRecord[] layers)
            {
                if (layers == null) return JValue.CreateNull();
                var result = new JArray();
                foreach (var layer in layers)
                {
                    CountLayer(ref count);
                    if (layer == null || string.IsNullOrEmpty(layer.Id)) throw new WhimTexDocumentException("A layer requires a permanent ID.");
                    if (layer.Version >= 3) result.Add(RestoreTypedLayer(layer, Layers(layer.Children), typed));
                    else
                    {
                        var node = Body(layer.Settings, "layerVersion", "id", "layerName", "enabled", "clippingMask", "children", "behaviour");
                        node["layerVersion"] = layer.Version; node["id"] = layer.Id; node["layerName"] = layer.Name;
                        node["enabled"] = layer.Enabled; node["clippingMask"] = layer.ClippingMask;
                        node["behaviour"] = ParseBody(layer.Behaviour); node["children"] = Layers(layer.Children);
                        result.Add(node);
                    }
                }
                return result;
            }
            var settings = record.TypedSettings==null ? Body(record.Settings, "width", "height", "pixelScale", "layers") : new JObject();
            settings["width"] = record.Width; settings["height"] = record.Height; settings["pixelScale"] = record.PixelScale;
            var root = new JObject { ["format"] = "whimtex.document", ["documentVersion"] = 1,
                ["document"] = settings, ["layers"] = Layers(record.Layers), ["writeMode"] = record.WriteMode };
            typedLayers = typed;
            return root;
        }

        static JObject RestoreTypedLayer(LayerRecord record, JToken children, Dictionary<string, LayerRecord> typed)
        {
            if (record.Common == null || record.Generator == null) throw new WhimTexDocumentException("Incomplete typed layer record.");
            JObject node;
            if (typed != null)
            {
                if (!typed.TryAdd(record.Id, record)) throw new WhimTexDocumentException("Duplicate layer ID: " + record.Id);
                node = new JObject();
            }
            else node = WhimTexDocumentJson.StorageOwnerFields(record.Common.Value);
            node["layerVersion"] = record.Version; node["id"] = record.Id; node["layerName"] = record.Name;
            node["enabled"] = record.Enabled; node["clippingMask"] = record.ClippingMask; node["children"] = children;
            if (record.Generator is JsonBehaviourRecord json) node["behaviour"] = ParseBody(json.Json);
            else if(record.Generator is ShaderLayerBehaviour.StorageRecord shader)
                node["behaviour"] = new JObject { ["type"]="whimtex.shader", ["behaviourVersion"]=1,
                    ["data"]=typed == null ? ShaderLayerJson(shader) : new JObject() };
            else
            {
                var value = record.Generator.Value;
                var contract = WhimTexDocumentTypes.Default.ForType(value.GetType());
                // Reference validation runs before binding owners. Retain its sparse input contract.
                var data = typed == null ? RasterOwnerJson(record.Generator) : new JObject();
                if (typed != null && value is TargetedLayerBehaviour target)
                {
                    data["inputMode"] = target.inputMode.ToString();
                    data["targetLayerId"] = target.TargetLayerId;
                }
                node["behaviour"] = new JObject { ["type"] = contract.Id, ["behaviourVersion"] = 1,
                    ["data"] = data };
            }
            if(record.Version == 4)
            {
                JArray entries=null;
                if(record.TypedEffects != null)
                {
                    entries=new JArray();
                    foreach(var fx in record.TypedEffects) entries.Add(fx==null ? JValue.CreateNull() : EffectJson(fx, typed==null));
                }
                node["fx"]=(JToken)entries ?? JValue.CreateNull();
                return node;
            }
            var effects = ParseBody(record.Effects);
            RequireKeys(effects, "fx");
            if (!effects.TryGetValue("fx", out var list) || list.Type != JTokenType.Null && list is not JArray)
                throw new WhimTexDocumentException("Layer effects must be an array or null.");
            node["fx"] = list;
            return node;
        }
    }
}
