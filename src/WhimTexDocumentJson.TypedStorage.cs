
namespace DCFApixels.WhimTex
{
    public static partial class WhimTexDocumentJson
    {
        private static byte[] WriteTypedStorage(WhimTexDocument document, StorageContext storage, bool? outputSrgb = null)
        {
            RestoreMissingAssets(document);
            document.EnsureCommentNumbers();
            ValidateStoredShaderPrograms(document, null);
            var context = new Writer(new WhimTexJsonWriteOptions
                { Mode = WhimTexJsonWriteMode.Full, Storage = storage, AllowDataLoss = true }, document);
            var typedSettings = context.CaptureSettings(document);
            if (outputSrgb.HasValue) typedSettings.OutputSrgb = outputSrgb.Value;
            var record = WhimTexDocumentStorage.CaptureTyped(document, typedSettings, context.CaptureEffect, context.CaptureShaderLayer,
                context.CaptureDrawing, context.CaptureFile, context.CaptureText);
            ValidateTypedReferences(record.Layers);
            return WhimTexDocumentStorage.EncodePreserving(record, document.storagePreservation);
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
            internal Layer RestoreTypedLayer(WhimTexDocumentStorage.LayerRecord record)
            {
                // A shared deferred Drawing texture may materialize while restoring
                // its brush tip. Bind the real owner before that can access Owner.
                record.Common.Value.layerName = record.Name;
                record.Generator.Value?.Bind(record.Common.Value);
                var generator = record.Generator is ShaderLayerBehaviour.StorageRecord shader ? RestoreShaderLayer(shader) :
                    record.Generator is DrawingLayerBehaviour.StorageRecord drawing ? drawing.Restore(RestoreTexture,RestoreParameterTexture) :
                    record.Generator is FileLayerBehaviour.StorageRecord file ? file.Restore(RestoreTexture) :
                    record.Generator.Value;
                var effects = RestoreTypedEffects(record);
                var children = RestoreTypedLayers(record.Children);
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
