using System.Collections.Generic;
using Newtonsoft.Json.Linq;

namespace DCFApixels.WhimTex
{
    public static partial class WhimTexDocumentJson
    {
        private static byte[] WriteTypedStorage(WhimTexDocument document, StorageContext storage)
        {
            RestoreMissingAssets(document);
            document.EnsureCommentNumbers();
            ValidateStoredShaderPrograms(document, null);
            var context = new Writer(new WhimTexJsonWriteOptions
                { Mode = WhimTexJsonWriteMode.Full, Storage = storage, AllowDataLoss = true }, document);
            var typedSettings = context.CaptureSettings(document);
            var settings = typedSettings==null ? context.ObjectFields(document) : null;
            if (document.commentNumberSequence == 0) settings?.Remove("commentNumberSequence");
            if (document.agentReceipts == null || document.agentReceipts.Count == 0) settings?.Remove("agentReceipts");
            var record = WhimTexDocumentStorage.CaptureTyped(document, settings, typedSettings, context.Value, context.CaptureEffect, context.CaptureShaderLayer,
                context.CaptureDrawing, context.CaptureFile, context.CaptureText);
            if (CanReadTypedDocument(record)) ValidateTypedReferences(record.Layers);
            else ValidateLayerReferences(WhimTexDocumentStorage.ReadTree(record, out _));
            return WhimTexDocumentStorage.EncodeRecords(record);
        }

        // Full diagnostic materialization only; production loading uses the sparse tree.
        internal static JObject StorageOwnerFields(object owner, bool allowDrawingOmission = false)
        {
            var writer = new Writer(new WhimTexJsonWriteOptions { Mode = WhimTexJsonWriteMode.Full,
                AllowDrawingOmission = allowDrawingOmission }, null);
            return owner is Layer layer ? (JObject)writer.Value(layer, typeof(Layer)) : writer.ObjectFields(owner);
        }

        private sealed partial class Writer
        {
            internal WhimTexDocument.SettingsRecord CaptureSettings(WhimTexDocument value)
            {
                var mesh = IsNull(value.uvReferenceMesh) && TryGetMissingAsset(value,nameof(value.uvReferenceMesh),out var missing)
                    ? missing : Value(value.uvReferenceMesh,typeof(UnityEngine.Mesh));
                return WhimTexDocument.SettingsRecord.Capture(value,AssetStorageRecord.Capture(mesh),CaptureTexture);
            }
            internal TextLayerBehaviour.StorageRecord CaptureText(TextLayerBehaviour value)
            {
                PrepareText(value);
                return new TextLayerBehaviour.StorageRecord(value);
            }
            void PrepareText(TextLayerBehaviour value)
            {
                // Diagnostic record JSON has no document and must retain the saved
                // appearance as read. Production capture prepares it exactly once.
                if (document != null) value.PrepareSavedAppearance(document.width, document.height);
                if (value.Notice != null) Warnings.Add(value.Notice);
            }
        }

        private sealed partial class Reader
        {
            internal void RestoreTypedSettings(WhimTexDocument document,WhimTexDocument.SettingsRecord record)
            {
                var mesh=record.UvMesh==null ? null : (UnityEngine.Mesh)Value(record.UvMesh.Json(),typeof(UnityEngine.Mesh),document,nameof(document.uvReferenceMesh));
                record.Restore(document,mesh,RestoreTexture);
            }
            internal Dictionary<string, WhimTexDocumentStorage.LayerRecord> TypedLayers;
            internal Layer RestoreTypedLayer(JObject node, WhimTexDocumentStorage.LayerRecord record)
            {
                // A shared deferred Drawing texture may materialize while restoring
                // its brush tip. Bind the real owner before that can access Owner.
                record.Common.Value.layerName = record.Name;
                record.Generator.Value?.Bind(record.Common.Value);
                var generator = record.Generator is ShaderLayerBehaviour.StorageRecord shader ? RestoreShaderLayer(shader) :
                    record.Generator is DrawingLayerBehaviour.StorageRecord drawing ? drawing.Restore(RestoreTexture,RestoreParameterTexture) :
                    record.Generator is FileLayerBehaviour.StorageRecord file ? file.Restore(RestoreTexture) :
                    record.Generator.Value ?? (LayerBehaviour)Value(node["behaviour"], typeof(LayerBehaviour));
                var effects = node == null ? RestoreTypedEffects(record) : (List<ShaderFX>)Value(node["fx"], typeof(List<ShaderFX>));
                var children = node == null ? RestoreTypedLayers(record.Children) : (List<Layer>)Value(node["children"], typeof(List<Layer>));
                var layer = record.Common.Restore(record.Id, record.Name, record.Enabled, record.ClippingMask, generator, effects, children);
                if (record.Generator is TextLayerBehaviour.StorageRecord && generator is TextLayerBehaviour text && text.Notice != null)
                    Warnings.Add(text.Notice);
                ValidateVectorStorage(layer);
                storage?.AfterRead(layer);
                return layer;
            }
        }
    }
}
