using System;
using System.IO;
using DCFApixels.WhimTex.Storage;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace DCFApixels.WhimTex
{
    // Layouts 1/2 retain JSON owners; v3 types Layer/Color/Noise, v4 types shader owners.
    internal static partial class WhimTexDocumentStorage
    {
        const int MaximumBytes = 64 * 1024 * 1024;
        const int MaximumLayers = 1024;
        internal const int MaximumSequenceItems = 65536;
        static readonly StorageLimits Limits = new StorageLimits(maxDepth: 256, maxItems: MaximumSequenceItems,
            maxStringBytes: MaximumBytes, maxBytes: MaximumBytes);
        static readonly StorageRegistry Registry = new StorageRegistry()
            .Register(DocumentRecord.Schema, "document").Register(LayerRecord.Schema, "layer")
            .Register(ColorFillLayerBehaviour.StorageRecord.Schema, "color")
            .Register(NoiseLayerBehaviour.StorageRecord.Schema, "noise")
            .Register(ShaderLayerBehaviour.StorageRecord.Schema, "shader")
            .Register(GradientLayerBehaviour.StorageRecord.Schema, "gradient")
            .Register(ShapeLayerBehaviour.StorageRecord.Schema, "shape")
            .Register(GroupLayerBehaviour.StorageRecord.Schema, "group")
            .Register(BooleanGroupLayerBehaviour.StorageRecord.Schema, "booleangroup")
            .Register(MorphGroupLayerBehaviour.StorageRecord.Schema, "morphgroup")
            .Register(BlurLayerBehaviour.StorageRecord.Schema, "blur")
            .Register(SharpenLayerBehaviour.StorageRecord.Schema, "sharpen")
            .Register(NormalMapLayerBehaviour.StorageRecord.Schema, "normalmap")
            .Register(MakeSeamlessLayerBehaviour.StorageRecord.Schema, "makeseamless")
            .Register(VectorLayerBehaviour.StorageRecord.Schema, "vector")
            .Register(SDFLayerBehaviour.StorageRecord.Schema, "sdf")
            .Register(OutlineLayerBehaviour.StorageRecord.Schema, "outline")
            .Register(PendingLayerBehaviour.StorageRecord.Schema, "pending")
            .Register(DrawingLayerBehaviour.StorageRecord.Schema, "drawing")
            .Register(FileLayerBehaviour.StorageRecord.Schema, "file")
            .Register(TextLayerBehaviour.StorageRecord.Schema, "text")
            .Register(JsonBehaviourRecord.Schema).Seal();
        static readonly TransferItem<LayerRecord> LayerItem =
            (ReadWriter rw, ref LayerRecord value) => rw.Field(ref value, LayerRecord.Schema);

        internal sealed class DocumentRecord : StorageObject
        {
            internal int Width = 512, Height = 512;
            internal float PixelScale = 1;
            internal string Settings = "{}", WriteMode = "FullOptimized";
            internal WhimTexDocument.SettingsRecord TypedSettings;
            internal LayerRecord[] Layers = Array.Empty<LayerRecord>();

            internal static readonly RecordSchema<DocumentRecord> Schema = new RecordSchema<DocumentRecord>(
                "whimtex.document", _ => new DocumentRecord(), new[] { new RecordLayout(1, 1,
                    new FieldKey(0, "width"), new FieldKey(1, "height"), new FieldKey(2, "pixelScale"),
                    new FieldKey(3, "settingsV1"), new FieldKey(4, "layers"), new FieldKey(5, "writeMode")),
                new RecordLayout(2,2,new FieldKey(0,"width"),new FieldKey(1,"height"),new FieldKey(2,"pixelScale"),
                    new FieldKey(4,"layers"),new FieldKey(5,"writeMode"),new FieldKey(6,"settings")) },
                canWrite: (in DocumentRecord value,int version) => version == (value.TypedSettings == null ? 1 : 2),
                versionKey: "documentVersion");

            public override void Transfer(ReadWriter rw)
            {
                while (rw.Next())
                    switch (rw.FieldID)
                    {
                        case 0: rw.Field(ref Width); break;
                        case 1: rw.Field(ref Height); break;
                        case 2: rw.Field(ref PixelScale); break;
                        case 3: if(rw.Version==1) rw.Field(ref Settings); break;
                        case 4: rw.Items(ref Layers, LayerItem); break;
                        case 5: rw.Field(ref WriteMode); break;
                        case 6: if(rw.Version>=2) rw.Field(ref TypedSettings,WhimTexDocument.SettingsRecord.Schema); else rw.EndWrite(); break;
                        default: rw.EndWrite(); break;
                    }
                if(rw.Version>=2 && TypedSettings==null) throw new WhimTexDocumentException("Document settings are required.");
            }
        }

        internal sealed class LayerRecord : StorageObject
        {
            internal int Version = 1;
            internal string Id, Name = "New Layer", Settings = "{}", Behaviour;
            internal bool Enabled = true, ClippingMask;
            internal LayerRecord[] Children;
            internal Layer.StorageRecord Common;
            internal LayerBehaviourRecord Generator;
            internal string Effects = "{\"fx\":[]}";
            internal ShaderFX.StorageRecord[] TypedEffects;
            static readonly TransferItem<ShaderFX.StorageRecord> EffectItem =
                (ReadWriter rw, ref ShaderFX.StorageRecord value) => rw.Field(ref value, ShaderFX.StorageRecord.Schema);

            internal static readonly RecordSchema<LayerRecord> Schema = new RecordSchema<LayerRecord>(
                "whimtex.layer", version => new LayerRecord { Version = version }, new[] { Layout(1), Layout(2),
                    new RecordLayout(3, 3, new FieldKey(0, "id"), new FieldKey(1, "name"), new FieldKey(2, "enabled"),
                        new FieldKey(3, "clippingMask"), new FieldKey(4, "children"),
                        new FieldKey(7, "settings"), new FieldKey(8, "behaviour"), new FieldKey(9, "effectsV1")),
                    new RecordLayout(4,4, new FieldKey(0,"id"), new FieldKey(1,"name"), new FieldKey(2,"enabled"),
                        new FieldKey(3,"clippingMask"), new FieldKey(4,"children"), new FieldKey(7,"settings"),
                        new FieldKey(8,"behaviour"), new FieldKey(10,"effects")) },
                canWrite: (in LayerRecord value, int version) => value.Version == version, versionKey: "layerVersion");

            static RecordLayout Layout(int version) => new RecordLayout(version, version,
                    new FieldKey(0, "id"), new FieldKey(1, "name"), new FieldKey(2, "enabled"),
                    new FieldKey(3, "clippingMask"), new FieldKey(4, "children"),
                    new FieldKey(5, "settingsV1"), new FieldKey(6, "behaviourV1"));

            public override void Transfer(ReadWriter rw)
            {
                while (rw.Next())
                    switch (rw.FieldID)
                    {
                        case 0: rw.Field(ref Id); break;
                        case 1: rw.Field(ref Name); break;
                        case 2: rw.Field(ref Enabled); break;
                        case 3: rw.Field(ref ClippingMask); break;
                        case 4: rw.Items(ref Children, LayerItem); break;
                        // Retired slots are skipped, never reused by a different wire kind.
                        case 5: if (rw.Version < 3) rw.Field(ref Settings); break;
                        case 6: if (rw.Version < 3) rw.Field(ref Behaviour); break;
                        case 7: if (rw.Version >= 3) rw.Field(ref Common, Layer.StorageRecord.Schema); else rw.EndWrite(); break;
                        case 8: if (rw.Version >= 3) rw.Polymorphic(ref Generator); else rw.EndWrite(); break;
                        case 9: if (rw.Version == 3) rw.Field(ref Effects); else if(rw.Version < 3) rw.EndWrite(); break;
                        case 10: if(rw.Version == 4) rw.Items(ref TypedEffects, EffectItem); else rw.EndWrite(); break;
                        default: rw.EndWrite(); break;
                    }
                if (rw.Version >= 3 && (Common == null || Generator == null))
                    throw new WhimTexDocumentException("A typed layer requires settings and a behaviour record.");
            }
        }

        internal static byte[] Encode(JObject model)
        {
            var record = Capture(model);
            return EncodeRecords(record);
        }

        internal static byte[] EncodeRecords(DocumentRecord record) => EncodePreserving(record, null);

        internal static byte[] EncodePreserving(DocumentRecord record, StoragePreservation retained)
        {
            using var stream = new MemoryStream();
            var serializer = new StorageSerializer(Registry, Limits);
            if (retained?.Any == true) serializer.Observer = retained.Writer("model", new StorageSerializer(Registry, Limits));
            serializer.WriteBinary(stream, ref record, DocumentRecord.Schema);
            return stream.ToArray();
        }

        internal static DocumentRecord ReadPreserving(byte[] bytes, ref StoragePreservation retained)
            => StoragePreservation.Read(bytes, new StorageSerializer(Registry, Limits), DocumentRecord.Schema, "model", ref retained);

        internal static JObject Decode(byte[] bytes)
            => Restore(ReadRecords(bytes));

        internal static DocumentRecord ReadRecords(byte[] bytes)
        {
            using var stream = new MemoryStream(bytes, false);
            var serializer = new StorageSerializer(Registry, Limits);
            var record = serializer.ReadBinary(stream, DocumentRecord.Schema);
            RequireUnderstood(serializer);
            return record;
        }

        // The same contracts have a JSON encoding for diagnostics and parity checks.
        // This is distinct from the public compact authoring/clipboard JSON contract.
        internal static string EncodeJson(JObject model)
        {
            var record = Capture(model);
            return EncodeRecordsJson(record);
        }

        internal static string EncodeRecordsJson(DocumentRecord record)
        {
            using var writer = new StringWriter(System.Globalization.CultureInfo.InvariantCulture);
            new StorageSerializer(Registry, Limits).WriteJson(writer, ref record, DocumentRecord.Schema, true);
            return writer.ToString();
        }

        internal static JObject DecodeJson(string json)
        {
            var serializer = new StorageSerializer(Registry, Limits);
            using var reader = new StringReader(json);
            var record = serializer.ReadJson(reader, DocumentRecord.Schema);
            RequireUnderstood(serializer);
            return Restore(record);
        }

        static void RequireUnderstood(StorageSerializer serializer)
        {
            // Retaining opaque bytes in a record alone cannot preserve their external
            // pixel/code blocks or survive native Undo. Refuse before creating Unity objects.
            if (serializer.LastReadReport is not StorageReadReport report || !report.IsFullyUnderstood)
                throw new WhimTexDocumentException("This document contains unsupported storage records or fields. " +
                    "Open it in a compatible editor; this build cannot preserve their resources when saving.");
        }

        static DocumentRecord Capture(JObject model)
        {
            RequireVersion(model, "documentVersion");
            RequireKeys(model, "format", "documentVersion", "document", "layers", "writeMode");
            if ((string)model["format"] != "whimtex.document")
                throw new WhimTexDocumentException("Unsupported document record type.");
            var settings = (JObject)model["document"].DeepClone();
            int count = 0;
            return new DocumentRecord
            {
                Width = Take<int>(settings, "width"), Height = Take<int>(settings, "height"),
                PixelScale = Take<float>(settings, "pixelScale"), Settings = Compact(settings),
                Layers = CaptureLayers(model["layers"], ref count),
                WriteMode = (string)model["writeMode"] ?? "FullOptimized"
            };
        }

        static LayerRecord[] CaptureLayers(JToken token, ref int count)
        {
            if (token == null || token.Type == JTokenType.Null) return null;
            var array = token as JArray ?? throw new WhimTexDocumentException("Invalid layer list.");
            var result = new LayerRecord[array.Count];
            for (int i = 0; i < result.Length; i++)
            {
                CountLayer(ref count);
                var settings = (JObject)array[i].DeepClone();
                int version = RequireVersion(settings, "layerVersion", 2);
                settings.Remove("layerVersion");
                result[i] = new LayerRecord
                {
                    Version = version,
                    Id = Take<string>(settings, "id"), Name = Take<string>(settings, "layerName"),
                    Enabled = Take<bool>(settings, "enabled"), ClippingMask = Take<bool>(settings, "clippingMask"),
                    Children = CaptureLayers(Take(settings, "children"), ref count),
                    Behaviour = Compact(Take(settings, "behaviour")), Settings = Compact(settings)
                };
            }
            return result;
        }

        static JObject Restore(DocumentRecord record)
        {
            var settings = record.TypedSettings?.Json() ?? Body(record.Settings, "width", "height", "pixelScale", "layers");
            settings["width"] = record.Width; settings["height"] = record.Height;
            settings["pixelScale"] = record.PixelScale;
            int count = 0;
            return new JObject { ["format"] = "whimtex.document", ["documentVersion"] = 1,
                ["document"] = settings, ["layers"] = RestoreLayers(record.Layers, ref count),
                ["writeMode"] = record.WriteMode };
        }

        static JToken RestoreLayers(LayerRecord[] records, ref int count)
        {
            if (records == null) return JValue.CreateNull();
            var array = new JArray();
            foreach (var record in records)
            {
                CountLayer(ref count);
                if (record == null || string.IsNullOrEmpty(record.Id))
                    throw new WhimTexDocumentException("A layer record requires a permanent ID.");
                if (record.Version >= 3)
                {
                    array.Add(RestoreTypedLayer(record, RestoreLayers(record.Children, ref count), null));
                    continue;
                }
                var settings = Body(record.Settings, "layerVersion", "id", "layerName", "enabled",
                    "clippingMask", "children", "behaviour");
                settings["layerVersion"] = record.Version; settings["id"] = record.Id; settings["layerName"] = record.Name;
                settings["enabled"] = record.Enabled; settings["clippingMask"] = record.ClippingMask;
                settings["children"] = RestoreLayers(record.Children, ref count);
                settings["behaviour"] = ParseBody(record.Behaviour);
                array.Add(settings);
            }
            return array;
        }

        static JObject Body(string json, params string[] reserved)
        {
            var body = ParseBody(json);
            foreach (string key in reserved)
                if (body.ContainsKey(key)) throw new WhimTexDocumentException("Duplicate storage field: " + key);
            return body;
        }

        static JObject ParseBody(string json)
        {
            if (json == null || json.Length > MaximumBytes)
                throw new WhimTexDocumentException("Invalid version-one storage body.");
            using var reader = new JsonTextReader(new StringReader(json)) { MaxDepth = 128, DateParseHandling = DateParseHandling.None };
            var result = JObject.Load(reader, new JsonLoadSettings { DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error });
            if (reader.Read()) throw new WhimTexDocumentException("Unexpected data after storage body.");
            return result;
        }

        static void CountLayer(ref int count)
        { if (++count > MaximumLayers) throw new WhimTexDocumentException("The document exceeds 1024 layers."); }
        static int RequireVersion(JObject value, string key, int maximum = 1)
        {
            if (value[key]?.Type != JTokenType.Integer || (int)value[key] < 1 || (int)value[key] > maximum)
                throw new WhimTexDocumentException("Unsupported storage bridge " + key + ".");
            return (int)value[key];
        }
        static void RequireKeys(JObject value, params string[] keys)
        {
            foreach (var property in value.Properties())
                if (Array.IndexOf(keys, property.Name) < 0)
                    throw new WhimTexDocumentException("Unsupported storage envelope field: " + property.Name);
        }
        static JToken Take(JObject value, string key)
        {
            var token = value[key] ?? throw new WhimTexDocumentException("Missing storage field: " + key);
            value.Remove(key); return token;
        }
        static T Take<T>(JObject value, string key) => Take(value, key).Value<T>();
        static string Compact(JToken token) => token.ToString(Formatting.None);
    }
}
