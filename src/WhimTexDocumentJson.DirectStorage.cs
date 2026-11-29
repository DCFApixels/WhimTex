using System;
using System.Collections.Generic;
using UnityEngine;

namespace DCFApixels.WhimTex
{
    public static partial class WhimTexDocumentJson
    {
        // Historical envelopes and oversized JSON owners still need their data-only migrations.
        // Current typed owners can be restored without projecting the hierarchy into JSON.
        private static bool CanReadTypedDocument(WhimTexDocumentStorage.DocumentRecord record)
        {
            if (record.TypedSettings == null || record.Layers == null) return false;
            bool Supports(WhimTexDocumentStorage.LayerRecord[] layers)
            {
                if (layers == null) return true;
                foreach (var layer in layers)
                {
                    if (layer == null || layer.Version < 3 || layer.Generator is WhimTexDocumentStorage.JsonBehaviourRecord)
                        return false;
                    if (layer.Version == 3 && layer.Effects != "{\"fx\":[]}" && layer.Effects != "{\"fx\":null}")
                        return false;
                    if (!Supports(layer.Children)) return false;
                }
                return true;
            }
            return Supports(record.Layers);
        }

        private static void ValidateTypedReferences(WhimTexDocumentStorage.LayerRecord[] roots)
        {
            var ids = new HashSet<string>(StringComparer.Ordinal);
            var effectIds = new HashSet<string>(StringComparer.Ordinal);
            var targets = new List<string>();
            void Visit(WhimTexDocumentStorage.LayerRecord[] layers)
            {
                if (layers == null) return;
                foreach (var layer in layers)
                {
                    if (layer == null || string.IsNullOrEmpty(layer.Id) || !ids.Add(layer.Id))
                        throw new WhimTexDocumentException("Layer IDs must be present and unique.");
                    if (ids.Count > 1024) throw new WhimTexDocumentException("At most 1024 layers are supported.");
                    if (layer.Common == null || layer.Generator == null)
                        throw new WhimTexDocumentException("Incomplete typed layer record.");
                    if (layer.Generator.Value is TargetedLayerBehaviour target && target.inputMode == EffectInputMode.Specific && target.TargetLayerId != null)
                        targets.Add(target.TargetLayerId);
                    if (layer.TypedEffects != null) foreach (var fx in layer.TypedEffects)
                    {
                        if (fx == null) continue;
                        if (!IsEffectId(fx.Id)) throw new WhimTexDocumentException("Invalid FX id.");
                        if (fx.Name == null) throw new WhimTexDocumentException("FX name must be a string.");
                        if (!effectIds.Add(fx.Id)) throw new WhimTexDocumentException("Duplicate FX id: " + fx.Id);
                        ValidateEffectFormerIds(fx.Id, fx.FormerIds);
                        if (fx.Program == null) throw new WhimTexDocumentException("FX requires a typed program.");
                    }
                    Visit(layer.Children);
                }
            }
            Visit(roots);
            foreach (string target in targets) if (!ids.Contains(target))
                throw new WhimTexDocumentException("Include the referenced layer in the fragment: " + target);
        }

        private static WhimTexJsonReadResult ReadTypedDocument(WhimTexDocumentStorage.DocumentRecord record, StorageContext storage)
        {
            using var profile = WhimTexProfiler.Measure("storage.deserialize_records");
            ValidateTypedReferences(record.Layers);
            var mode = ReadWriteMode(record.WriteMode);
            if (!float.IsFinite(record.PixelScale)) throw new WhimTexDocumentException("document.pixelScale must be finite.");
            ValidateCanvasSize(record.Width, record.Height);
            var context = new Reader(storage);
            var result = new WhimTexJsonReadResult { HasCanvasSize = true, Effects = context.Effects };
            try
            {
                var document = ScriptableObject.CreateInstance<WhimTexDocument>();
                document.hideFlags = HideFlags.HideAndDontSave;
                context.Created.Add(document);
                result.Document = document;
                document.width = record.Width; document.height = record.Height; document.pixelScale = record.PixelScale;
                document.jsonWriteMode = mode;
                document.layers = context.RestoreTypedLayers(record.Layers);
                storage?.AfterRead(document);
                context.RestoreTypedSettings(document, record.TypedSettings);
                return FinishRead(context, result, false);
            }
            catch
            {
                DiscardRead(context, result);
                throw;
            }
        }

        private static WhimTexJsonWriteMode ReadWriteMode(string text)
        {
            if (!Enum.TryParse(text, out WhimTexJsonWriteMode mode) || !Enum.IsDefined(typeof(WhimTexJsonWriteMode), mode) || mode.ToString() != text)
                throw new WhimTexDocumentException("writeMode must be Full, FullOptimized or Compact.");
            return mode;
        }

        private static void ValidateCanvasSize(int width, int height)
        {
            if (width < 1 || height < 1 || width > 16384 || height > 16384 || (long)width * height > 16777216)
                throw new WhimTexDocumentException("document.width / document.height: canvas must be 1..16384 per axis, at most 16,777,216 pixels.");
        }

        private static WhimTexJsonReadResult FinishRead(Reader context, WhimTexJsonReadResult result, bool prepareEffects)
        {
            result.Document.NormalizeModel();
            CaptureMissingAssets(result.Document);
            foreach (var effect in result.Effects)
            {
                effect.ValidatePresetReference();
                effect.RestoreDocumentOwner(result.Document);
                result.Document.AdoptAgentShaderFX(effect, null);
                effect.SuspendDocumentCatalogReload();
                if (prepareEffects)
                {
                    effect.TryPrepareDocumentEffect(out string warning);
                    if (warning != null) context.Warnings.Add(warning);
                }
            }
            ValidateModelInputs(result.Document);
            result.Warnings = context.Warnings.ToArray();
            return result;
        }

        private static void DiscardRead(Reader context, WhimTexJsonReadResult result)
        {
            foreach (var obj in context.Created) if (obj != null) UnityEngine.Object.DestroyImmediate(obj);
            result.Document = null;
            result.Effects.Clear();
        }

        private sealed partial class Reader
        {
            internal List<Layer> RestoreTypedLayers(WhimTexDocumentStorage.LayerRecord[] records)
            {
                if (records == null) return null;
                var layers = new List<Layer>(records.Length);
                foreach (var record in records) layers.Add(RestoreTypedLayer(null, record));
                return layers;
            }
            List<ShaderFX> RestoreTypedEffects(WhimTexDocumentStorage.LayerRecord layer)
            {
                if (layer.Version == 3) return layer.Effects == "{\"fx\":null}" ? null : new List<ShaderFX>();
                if (layer.TypedEffects == null) return null;
                var effects = new List<ShaderFX>(layer.TypedEffects.Length);
                foreach (var record in layer.TypedEffects)
                    effects.Add(record == null ? null : CreateEffect(record.Id, record.Name, record.Active,
                        RestoreProgram(record.Program), record.FormerIds));
                return effects;
            }
        }
    }
}
