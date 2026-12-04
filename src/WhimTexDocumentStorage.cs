using StorageApi = DCFApixels.WhimTex.Storage.Storage;
using System;
using System.IO;
using DCFApixels.WhimTex.Storage;

namespace DCFApixels.WhimTex
{
    // Current typed document contract. Historical pre-release layouts are not registered.
    internal static partial class WhimTexDocumentStorage
    {
        const int MaximumBytes = 64 * 1024 * 1024;
        const int MaximumLayers = 1024;
        internal const int MaximumSequenceItems = 65536;
        static readonly StorageLimits Limits = new StorageLimits(maxDepth: 256, maxItems: MaximumSequenceItems,
            maxStringBytes: MaximumBytes, maxBytes: MaximumBytes);
        // This holder has no Registry dependency, even when the runtime initializes a child record first.
        static class LayerItems
        {
            internal static readonly TransferItem<LayerRecord> Value =
                (ReadWriter rw, ref LayerRecord value) => rw.Value(ref value, LayerRecord.Schema);
        }
        static readonly StorageRegistry Registry = new StorageRegistry()
            .Register(DocumentRecord.Schema).Register(LayerRecord.Schema)
            .Register(ColorFillLayerBehaviour.StorageRecord.Schema)
            .Register(NoiseLayerBehaviour.StorageRecord.Schema)
            .Register(ShaderLayerBehaviour.StorageRecord.Schema)
            .Register(GradientLayerBehaviour.StorageRecord.Schema)
            .Register(ShapeLayerBehaviour.StorageRecord.Schema)
            .Register(GroupLayerBehaviour.StorageRecord.Schema)
            .Register(BooleanGroupLayerBehaviour.StorageRecord.Schema)
            .Register(MorphGroupLayerBehaviour.StorageRecord.Schema)
            .Register(BlurLayerBehaviour.StorageRecord.Schema)
            .Register(SharpenLayerBehaviour.StorageRecord.Schema)
            .Register(NormalMapLayerBehaviour.StorageRecord.Schema)
            .Register(MakeSeamlessLayerBehaviour.StorageRecord.Schema)
            .Register(VectorLayerBehaviour.StorageRecord.Schema)
            .Register(SDFLayerBehaviour.StorageRecord.Schema)
            .Register(OutlineLayerBehaviour.StorageRecord.Schema)
            .Register(PendingLayerBehaviour.StorageRecord.Schema)
            .Register(DrawingLayerBehaviour.StorageRecord.Schema)
            .Register(FileLayerBehaviour.StorageRecord.Schema)
            .Register(TextLayerBehaviour.StorageRecord.Schema).Seal();

        internal sealed class DocumentRecord : ITransferable, IStorageExtensible
        {
            public ExtensionData Storage { get; set; }
            internal int Width = 512, Height = 512;
            internal float PixelScale = 1;
            internal string WriteMode = "FullOptimized";
            internal WhimTexDocument.SettingsRecord TypedSettings;
            internal LayerRecord[] Layers = Array.Empty<LayerRecord>();

            internal const int CurrentVersion = 3;

            public void Transfer(ReadWriter rw)
            {
                rw.Record("whimtex.document", "documentVersion");
                rw.DefineVersion(CurrentVersion, CurrentVersion);
                while (rw.Next())
                    switch (rw.FieldID)
                    {
                        case 0: rw.Field(ref Width, "width"); break;
                        case 1: rw.Field(ref Height, "height"); break;
                        case 2: rw.Field(ref PixelScale, "pixelScale"); break;
                        case 3: break;
                        case 4: rw.Items(ref Layers, "layers", LayerItems.Value); break;
                        case 5: rw.Field(ref WriteMode, "writeMode"); break;
                        case 6: rw.Field(ref TypedSettings, "settings",WhimTexDocument.SettingsRecord.Schema); break;
                        default: rw.EndWrite(); break;
                    }
                if (rw.IsPreparing) return;
                if(TypedSettings==null) throw new WhimTexDocumentException("Document settings are required.");
            }
            internal static readonly RecordSchema<DocumentRecord> Schema =
                StorageApi.CreateSchema<DocumentRecord>(_ => new DocumentRecord());
        }

        internal sealed class LayerRecord : ITransferable, IStorageExtensible
        {
            public ExtensionData Storage { get; set; }
            internal string Id, Name = "New Layer";
            internal bool Enabled = true, ClippingMask;
            internal LayerRecord[] Children;
            internal Layer.StorageRecord Common;
            internal LayerBehaviourRecord Generator;
            internal ShaderFX.StorageRecord[] TypedEffects;
            static readonly TransferItem<ShaderFX.StorageRecord> EffectItem =
                (ReadWriter rw, ref ShaderFX.StorageRecord value) => rw.Value(ref value, ShaderFX.StorageRecord.Schema);


            public void Transfer(ReadWriter rw)
            {
                rw.Record("whimtex.layer", "layerVersion");
                rw.DefineVersion(4, 4);
                while (rw.Next())
                    switch (rw.FieldID)
                    {
                        case 0: rw.Field(ref Id, "id"); break;
                        case 1: rw.Field(ref Name, "name"); break;
                        case 2: rw.Field(ref Enabled, "enabled"); break;
                        case 3: rw.Field(ref ClippingMask, "clippingMask"); break;
                        case 4: rw.Items(ref Children, "children", LayerItems.Value); break;
                        case 5: case 6: case 9: break;
                        case 7: rw.Field(ref Common, "settings", Layer.StorageRecord.Schema); break;
                        case 8: rw.Field(ref Generator, "behaviour", StorageFieldEncoding.Polymorphic); break;
                        case 10: rw.Items(ref TypedEffects, "effects", EffectItem); break;
                        default: rw.EndWrite(); break;
                    }
                if (rw.IsPreparing) return;
                if (Common == null || Generator == null)
                    throw new WhimTexDocumentException("A typed layer requires settings and a behaviour record.");
            }
            internal static readonly RecordSchema<LayerRecord> Schema =
                StorageApi.CreateSchema<LayerRecord>(_ => new LayerRecord());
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

        internal static DocumentRecord ReadRecords(byte[] bytes)
        {
            using var stream = new MemoryStream(bytes, false);
            var serializer = new StorageSerializer(Registry, Limits);
            var record = serializer.ReadBinary(stream, DocumentRecord.Schema);
            RequireUnderstood(serializer);
            return record;
        }

        internal static string EncodeRecordsJson(DocumentRecord record)
        {
            using var writer = new StringWriter(System.Globalization.CultureInfo.InvariantCulture);
            new StorageSerializer(Registry, Limits).WriteJson(writer, ref record, DocumentRecord.Schema, true);
            return writer.ToString();
        }

        internal static DocumentRecord ReadRecordsJson(string json)
        {
            var serializer = new StorageSerializer(Registry, Limits);
            using var reader = new StringReader(json);
            var record = serializer.ReadJson(reader, DocumentRecord.Schema);
            RequireUnderstood(serializer);
            return record;
        }

        static void RequireUnderstood(StorageSerializer serializer)
        {
            // Retaining opaque bytes in a record alone cannot preserve their external
            // pixel/code blocks or survive native Undo. Refuse before creating Unity objects.
            if (serializer.LastReadReport is not StorageReadReport report || !report.IsFullyUnderstood)
                throw new WhimTexDocumentException("This document contains unsupported storage records or fields. " +
                    "Open it in a compatible editor; this build cannot preserve their resources when saving.");
        }

        static void CountLayer(ref int count)
        { if (++count > MaximumLayers) throw new WhimTexDocumentException("The document exceeds 1024 layers."); }
    }
}
