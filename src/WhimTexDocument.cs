using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace DCFApixels.WhimTex
{
    public sealed partial class WhimTexDocument : ScriptableObject, ISerializationCallbackReceiver
    {
        private const int MinimumOutputSize = 1;
        private const int MaximumOutputSize = 16384;
        private const int AlphaUnionMode = 100;

        public int width = 512;
        public int height = 512;
        public float pixelScale = 1f;
        internal const float MaximumPixelScale = 16384f;
        internal static void ValidatePixelScale(float value)
        {
            if (float.IsNaN(value) || float.IsInfinity(value) || value <= 0f || value > MaximumPixelScale)
                throw new WhimTexDocumentException("pixelScale must be finite, greater than zero and at most 16384.");
        }
        internal float GetPixelScale() { ValidatePixelScale(pixelScale); return pixelScale; }
        public FilterMode outputFilter = FilterMode.Bilinear;
        public WhimTexOutputPrecision outputPrecision = WhimTexOutputPrecision.Auto;
        // Pending output encoding, initialized from the TIFF importer when opened.
        public bool outputSrgb = true;
        [SerializeField, HideInInspector] internal Mesh uvReferenceMesh;
        [SerializeField, HideInInspector] internal int uvReferenceChannel;
        [SerializeField, HideInInspector] internal int uvReferenceSubmesh = -1;
        [SerializeReference] public List<Layer> layers = new List<Layer>();
        [SerializeField, HideInInspector] private List<ShaderFX> embeddedShaderFX = new List<ShaderFX>();

        internal static event Action<WhimTexDocument> Changed;
        // Compiled resources changed, but the editable document did not.
        internal static event Action<WhimTexDocument> RenderResourcesChanged;
        internal static ShaderLayerBehaviour ShaderLayerNotificationSource { get; private set; }
        internal void NotifyShaderProgramReady(ShaderLayerBehaviour source)
        {
            WhimTexProfiler.Changed(this, "shader.resources_changed");
            var previous = ShaderLayerNotificationSource; ShaderLayerNotificationSource = source;
            try { RenderResourcesChanged?.Invoke(this); }
            finally { ShaderLayerNotificationSource = previous; }
        }
        [SerializeField, HideInInspector] internal string documentLoadWarning;
        [SerializeField, HideInInspector] internal WhimTexDocumentBinding documentBinding;
        [NonSerialized] private Dictionary<UnityObjectID, OriginalFileCacheEntry> originalFileTextureCache;

        // Event-scoped source distinguishes a graph's own delayed FX notification from external input changes.
        internal static ShaderFX ShaderNotificationSource { get; private set; }

        internal static void NotifyShaderFXChanged(ShaderFX effect, bool contentChanged)
        {
            // Only loaded documents need repainting; never load or rebake saved assets here.
            foreach (WhimTexDocument document in Resources.FindObjectsOfTypeAll<WhimTexDocument>())
                if (ContainsShaderFX(document.layers, effect))
                {
                    if (contentChanged)
                    {
                        WhimTexProfiler.Changed(document, "shader.content_changed");
                        if (document.documentBinding != null) document.documentBinding.dirty = true;
                        var previous = ShaderNotificationSource; ShaderNotificationSource = effect;
                        try { Changed?.Invoke(document); }
                        finally { ShaderNotificationSource = previous; }
                    }
                    else
                    {
                        WhimTexProfiler.Changed(document, "shader.resources_changed");
                        var previous = ShaderNotificationSource; ShaderNotificationSource = effect;
                        try { RenderResourcesChanged?.Invoke(document); }
                        finally { ShaderNotificationSource = previous; }
                    }
                }
        }

        private static bool ContainsShaderFX(List<Layer> source, ShaderFX effect)
        {
            if (source == null)
                return false;
            foreach (Layer layer in source)
            {
                if (layer?.fx != null && layer.fx.Contains(effect))
                    return true;
                if (layer?.AsGroup() is Layer group && ContainsShaderFX(group.layers, effect))
                    return true;
            }
            return false;
        }

        private void OnEnable()
        {
            EditorApplication.update -= PollExternalFiles;
            EditorApplication.update += PollExternalFiles;
            NormalizeModel();
            WhimTexDocumentJson.RestoreMissingAssets(this);
            undoDeserialized = Undo.isProcessing;
            feedbackInputRevision++;
            CaptureNativeUndoVersions();
        }

        private void OnDisable()
        {
            EditorApplication.update -= PollExternalFiles;
            DistanceFieldLayerBehaviour.Prune(this, closing: true);
            ReleaseExternalFileTextures();
            ReleaseLightCookies();
            ForgetLayerPreviewCache();
            WhimTexDocumentSession.StopFor(this, "document disabled");
            ReleaseLayerThumbnails();
            ReleaseOriginalFileTextureCache();
            ReleaseLayerResources(layers, preserveDrawingPixels: true);
            ReleaseShaderBuffers();
            ReleaseDiagnostics();
        }

        private void OnDestroy()
        {
            EditorApplication.update -= PollExternalFiles;
            ReleaseExternalFileTextures();
            ReleaseLightCookies();
            if (documentBinding != null && documentBinding.owner == this) DestroyImmediate(documentBinding);
            ReleaseLayerThumbnails();
            ReleaseOriginalFileTextureCache();
            ReleaseLayerResources(layers);
            ReleaseShaderBuffers();
            foreach (ShaderFX effect in embeddedShaderFX)
                if (effect != null && effect.EmbeddedOwner == this && !AssetDatabase.Contains(effect))
                    DestroyImmediate(effect);
        }

        internal ShaderFX AddEmbeddedShaderFX(Layer layer)
        {
            ShaderFX effect = ShaderFX.CreateEmbedded(this);
            Undo.RecordObject(this, "Add Shader FX");
            embeddedShaderFX.Add(effect);
            layer.fx.Add(effect);
            return effect;
        }

        internal void AddCatalogShaderFX(Layer layer, ShaderPresetCatalog.Entry entry)
        {
            ShaderFX effect;
            try { effect = ShaderFX.FromCatalog(this, entry); }
            catch (Exception error) { Debug.LogError("WhimTex FX: " + error.Message); return; }
            Undo.RecordObject(this, "Add Catalog FX");
            AdoptAgentShaderFX(effect, "Add Catalog FX");
            layer.fx.Add(effect);
        }

        internal void AdoptAgentShaderFX(ShaderFX effect, string undoName)
        {
            if (effect == null || effect.EmbeddedOwner != this || embeddedShaderFX.Contains(effect)) return;
            if (undoName != null)
            {
                effect.RegisterCreatedCopyUndo(undoName);
                Undo.RegisterCompleteObjectUndo(this, undoName);
            }
            embeddedShaderFX.Add(effect);
        }

        internal void RemoveUnusedEmbeddedShaderFX()
        {
            if (Undo.isProcessing)
                return;

            HashSet<ShaderFX> unused = null;
            foreach (ShaderFX effect in embeddedShaderFX)
                if (effect != null && effect.EmbeddedOwner == this && !ContainsShaderFX(layers, effect))
                {
                    unused ??= new HashSet<ShaderFX>();
                    unused.Add(effect);
                }
            if (unused == null)
                return;

            Undo.FlushUndoRecordObjects();
            Undo.RegisterCompleteObjectUndo(this, "Remove Unused Shader FX");
            embeddedShaderFX.RemoveAll(effect => effect == null || unused.Contains(effect));
            foreach (ShaderFX effect in unused)
                effect.DestroyEmbeddedWithUndo(this);
            EditorUtility.SetDirty(this);
        }

        public Texture2D ComposeCanvas()
        {
            NormalizeModel();
            return ComposeCanvasAtSize(width, height, 1f);
        }

        internal Texture2D ComposeCanvas(int maxSize)
        {
            GetCanvasRenderSize(maxSize, out int renderWidth, out int renderHeight, out float scaleMultiplier);
            return ComposeCanvasAtSize(renderWidth, renderHeight, scaleMultiplier);
        }

        internal RenderTexture RenderCanvas(int maxSize)
        {
            GetCanvasRenderSize(maxSize, out int renderWidth, out int renderHeight, out float scaleMultiplier);
            return RenderCanvasCore(renderWidth, renderHeight, scaleMultiplier);
        }

        internal RenderTexture RenderLayerPreview(Layer layer, int maxSize) =>
            RenderLayerPreviewCore(layer, maxSize, false, false);

        internal RenderTexture RenderShaderGraphPreview(Layer layer, int maxSize, float time) =>
            RenderLayerPreviewCore(layer, maxSize, false, false, time);

        internal RenderTexture RenderLayerAndBelow(Layer layer, int outputWidth, int outputHeight)
        {
            using var profile = WhimTexProfiler.Measure("document.layer_and_below", this, layer);
            if (layer == null || !TryFindLayer(layer, out List<Layer> container, out int index))
                return null;
            RefreshTransformHierarchy();
            RenderTexture result = GetClearRenderTexture(outputWidth, outputHeight);
            try
            {
                CompositeLayers(container, ref result, outputWidth, outputHeight, 1f,
                    new HashSet<Layer>(), firstIndex: index);
                return result;
            }
            catch
            {
                ProfiledRenderTexture.ReleaseTemporary(result);
                throw;
            }
        }

        // Snapshot the complete visible composition for tools that need to sample
        // the final result without changing the layer being edited.
        internal RenderTexture RenderCanvasAtSize(int outputWidth, int outputHeight) =>
            RenderCanvasCore(outputWidth, outputHeight, 1f);

        internal RenderTexture RenderAgentLayerPreview(Layer layer, int maxSize) =>
            RenderLayerPreviewCore(layer, maxSize, true, true);

        private RenderTexture RenderLayerPreviewCore(Layer layer, int maxSize, bool includeDisabled, bool preserveGroupColor,
            float? shaderGraphPreviewTime = null)
        {
            using var profile = WhimTexProfiler.Measure("document.layer_preview", this, layer);
            if (layer == null || !TryFindLayer(layer, out List<Layer> container, out int index))
                return null;

            RefreshTransformHierarchy();
            // Unlike RenderCanvasCore, these paths enter layer rendering directly.
            // Do not leave their temporary output bound in the caller's render state.
            RenderTexture previous = RenderTexture.active;
            try
            {
                GetCanvasRenderSize(maxSize, out int renderWidth, out int renderHeight, out float scaleMultiplier);
                // Animated graph previews must neither consume nor populate the layer's time-zero caches.
                if (shaderGraphPreviewTime.HasValue && layer.IsGroup)
                    return RenderShaderFXPreview(layer, int.MaxValue, renderWidth, renderHeight, scaleMultiplier,
                        shaderGraphPreviewTime, finishLayer: true, includeDisabled: includeDisabled);
                if (shaderGraphPreviewTime.HasValue && !layer.IsGroup)
                    return RenderStandaloneUncached(container, index, renderWidth, renderHeight, scaleMultiplier,
                        new HashSet<Layer>(), includeDisabled: includeDisabled, shaderGraphPreviewTime: shaderGraphPreviewTime);
                if (preserveGroupColor && layer?.AsGroup() is Layer group)
                    return RenderGroupEffectInput(group, renderWidth, renderHeight, scaleMultiplier,
                        new HashSet<Layer>(), preserveColor: true, includeDisabled: includeDisabled);
                return RenderStandalone(
                    container,
                    index,
                    renderWidth,
                    renderHeight,
                    scaleMultiplier,
                    new HashSet<Layer>(), includeDisabled: includeDisabled);
            }
            finally
            {
                RenderTexture.active = previous;
            }
        }

        internal Layer FindLayer(string id)
        {
            if (string.IsNullOrEmpty(id))
                return null;
            return FindLayerRecursive(layers, id);
        }

        internal Texture2D RasterizeLayer(Layer layer, bool applyTransform)
        {
            using var complete = ShaderProgramUpdate.CompleteResults();
            if (layer == null || !TryFindLayer(layer, out List<Layer> container, out int index))
                throw new InvalidOperationException("The layer no longer belongs to this composition.");

            RenderTexture previous = RenderTexture.active;
            RefreshTransformHierarchy();
            RenderTexture rendered = null;
            using var originalFiles = UseOriginalFilePixels(new[] { layer });
            try
            {
                if (layer?.AsGroup() is Layer group)
                {
                    if (IsGroupIsolatedByClipping(group))
                        rendered = RenderClippingSource(container, index, width, height, 1f, new HashSet<Layer>());
                    else
                    {
                        rendered = GetClearRenderTexture(width, height);
                        CompositeGroup(group, ref rendered, width, height, 1f, new HashSet<Layer>());
                    }
                }
                else
                {
                    rendered = RenderStandalone(container, index, width, height, 1f, new HashSet<Layer>(),
                        applyTransform: applyTransform, applyFx: false, includeDisabled: true, applyClipping: false);
                    if (rendered == null)
                        rendered = GetClearRenderTexture(width, height);
                }
                Texture2D linear = HdrUtility.ReadLinear(rendered);
                if (layer.colorRange == LayerColorRange.HDR || layer?.IsGroup == true || layer?.Behaviour is DrawingLayerBehaviour drawing &&
                    (drawing.HasTiledSource || HdrUtility.IsHdr(drawing.StoredTexture)))
                    return linear;
                try { return HdrUtility.ToLdr(linear); }
                finally { DestroyImmediate(linear); }
            }
            finally
            {
                // Unbind our output before returning it to Unity's temporary pool.
                RenderTexture.active = previous;
                if (rendered != null)
                    ProfiledRenderTexture.ReleaseTemporary(rendered);
            }
        }

        private IDisposable UseOriginalFilePixels(IEnumerable<Layer> roots)
        {
            return new OriginalFilePixelsScope(roots);
        }

        /// <summary>
        /// Returns a cached decode of the source file when the File layer points at a
        /// format for which WhimTex can read source bytes. The imported Unity texture
        /// remains the fallback for unsupported/generated textures.
        /// </summary>
        internal Texture2D ResolveOriginalFileTexture(Texture2D source)
        {
            if (source == null)
                return null;

            string path = AssetDatabase.GetAssetPath(source);
            string extension = Path.GetExtension(path ?? string.Empty).ToLowerInvariant();
            if (!IsOriginalFileDecodeSupported(extension) || string.IsNullOrEmpty(path) || !File.Exists(path))
                return source;

            FileInfo info;
            try { info = new FileInfo(path); }
            catch { return source; }

            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            bool linear = importer != null && !importer.sRGBTexture;
            UnityObjectID key = UnityObjectID.FromObject(source);
            originalFileTextureCache ??= new Dictionary<UnityObjectID, OriginalFileCacheEntry>();
            if (originalFileTextureCache.TryGetValue(key, out OriginalFileCacheEntry cached))
            {
                if (cached.Matches(path, info.Length, info.LastWriteTimeUtc.Ticks, source, linear))
                    return cached.decoded ?? source;
                cached.Dispose();
                originalFileTextureCache.Remove(key);
            }

            Texture2D decoded = null;
            TryDecodeOriginalFileTexture(source, out decoded);
            originalFileTextureCache[key] = new OriginalFileCacheEntry(
                path, info.Length, info.LastWriteTimeUtc.Ticks, source, linear, decoded);
            return decoded ?? source;
        }

        private static bool IsOriginalFileDecodeSupported(string extension) =>
            extension == ".png" || extension == ".jpg" || extension == ".jpeg" ||
            extension == ".exr" || extension == ".tga" || extension == ".bmp";

        private void ReleaseOriginalFileTextureCache()
        {
            if (originalFileTextureCache == null)
                return;
            foreach (OriginalFileCacheEntry entry in originalFileTextureCache.Values)
                entry.Dispose();
            originalFileTextureCache.Clear();
            originalFileTextureCache = null;
        }

        internal static bool TryDecodeOriginalFileTexture(Texture2D source, out Texture2D decoded)
        {
            decoded = null;
            if (source == null) return false;
            string path = AssetDatabase.GetAssetPath(source);
            string extension = Path.GetExtension(path ?? string.Empty).ToLowerInvariant();
            if (!IsOriginalFileDecodeSupported(extension)) return false;
            try
            {
                byte[] bytes = File.ReadAllBytes(path);
                TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
                bool linear = importer != null && !importer.sRGBTexture;
                if (extension == ".tga")
                    return WhimTexTgaDecoder.TryDecode(bytes, linear, source.filterMode, source.wrapModeU,
                        source.wrapModeV, out decoded);
                if (extension == ".bmp")
                    return WhimTexBmpDecoder.TryDecode(bytes, linear, source.filterMode, source.wrapModeU,
                        source.wrapModeV, out decoded);
                decoded = new Texture2D(2, 2, TextureFormat.RGBA32, false, linear)
                {
                    hideFlags = HideFlags.HideAndDontSave,
                    filterMode = source.filterMode,
                    wrapModeU = source.wrapModeU,
                    wrapModeV = source.wrapModeV
                };
                if (!ImageConversion.LoadImage(decoded, bytes, false))
                {
                    DestroyImmediate(decoded);
                    decoded = null;
                }
                return decoded != null;
            }
#if WHIMTEX_DEBUG
            catch (System.Exception exception)
#else
            catch (System.Exception)
#endif
            {
                if (decoded != null) DestroyImmediate(decoded);
#if WHIMTEX_DEBUG
                Debug.LogWarning("WhimTex: original image decode failed for " + path + ": " + exception.Message);
#endif
                decoded = null;
                return false;
            }
        }

        private sealed class OriginalFilePixelsScope : IDisposable
        {
            private readonly List<Entry> entries = new List<Entry>();

            internal OriginalFilePixelsScope(IEnumerable<Layer> roots)
            {
                if (roots == null) return;
                foreach (Layer root in roots) Collect(root);
            }

            private void Collect(Layer layer)
            {
                if (layer == null) return;
                if (layer.Behaviour is FileLayerBehaviour file &&
                    TryDecodeOriginalFileTexture(file.sourceTexture, out Texture2D decoded))
                {
                    entries.Add(new Entry(file, file.sourceTexture, decoded));
                    file.sourceTexture = decoded;
                }
                if (layer.AsGroup() is Layer group && group.layers != null)
                    foreach (Layer child in group.layers) Collect(child);
            }

            public void Dispose()
            {
                for (int i = entries.Count - 1; i >= 0; i--)
                {
                    Entry entry = entries[i];
                    entry.file.sourceTexture = entry.imported;
                    if (entry.decoded != null) DestroyImmediate(entry.decoded);
                }
                entries.Clear();
            }

            private readonly struct Entry
            {
                internal readonly FileLayerBehaviour file;
                internal readonly Texture2D imported;
                internal readonly Texture2D decoded;
                internal Entry(FileLayerBehaviour file, Texture2D imported, Texture2D decoded)
                { this.file = file; this.imported = imported; this.decoded = decoded; }
            }
        }

        private sealed class OriginalFileCacheEntry
        {
            internal readonly string path;
            internal readonly long length;
            internal readonly long writeTicks;
            internal readonly int filter;
            internal readonly int wrapU;
            internal readonly int wrapV;
            internal readonly bool linear;
            internal readonly Texture2D decoded;

            internal OriginalFileCacheEntry(string path, long length, long writeTicks, Texture2D source,
                bool linear, Texture2D decoded)
            {
                this.path = path;
                this.length = length;
                this.writeTicks = writeTicks;
                filter = source != null ? (int)source.filterMode : -1;
                wrapU = source != null ? (int)source.wrapModeU : -1;
                wrapV = source != null ? (int)source.wrapModeV : -1;
                this.linear = linear;
                this.decoded = decoded;
            }

            internal bool Matches(string candidatePath, long candidateLength, long candidateTicks,
                Texture2D source, bool candidateLinear)
            {
                return string.Equals(path, candidatePath, StringComparison.OrdinalIgnoreCase) &&
                    length == candidateLength && writeTicks == candidateTicks &&
                    source != null && filter == (int)source.filterMode &&
                    wrapU == (int)source.wrapModeU && wrapV == (int)source.wrapModeV &&
                    linear == candidateLinear;
            }

            internal void Dispose()
            {
                if (decoded != null)
                    DestroyImmediate(decoded);
            }
        }

        internal bool TryFindLayer(Layer target, out List<Layer> container, out int index)
        {
            return TryFindLayerRecursive(layers, target, out container, out index);
        }

        internal bool TryFindParentGroup(List<Layer> childList, out Layer parent, out List<Layer> parentContainer, out int parentIndex)
        {
            return TryFindParentGroupRecursive(layers, childList, out parent, out parentContainer, out parentIndex);
        }

        internal void GetEffectTargetOptions(
            TargetedLayerBehaviour consumer,
            List<string> targetIds,
            List<string> labels)
        {
            if (targetIds == null)
                throw new ArgumentNullException(nameof(targetIds));
            if (labels == null)
                throw new ArgumentNullException(nameof(labels));

            targetIds.Clear();
            labels.Clear();
            if (consumer == null)
                return;

            CollectEffectTargetOptions(layers, consumer, 0, targetIds, labels, new HashSet<Layer>());
        }

        internal bool IsUsableEffectTarget(TargetedLayerBehaviour consumer, string targetId)
        {
            Layer target = FindLayer(targetId);
            return target?.Behaviour != null && !(target.Behaviour is PendingLayerBehaviour) && !LayerDependsOn(target, consumer, new HashSet<Layer>());
        }

        internal bool HasUsableEffectInput(
            TargetedLayerBehaviour effect,
            List<Layer> container,
            int index)
            => HasUsableEffectInputCore(effect, container, index, false);

        internal bool HasUsableStoredEffectInput(TargetedLayerBehaviour effect, List<Layer> container, int index)
            => HasUsableEffectInputCore(effect, container, index, true);

        private bool HasUsableEffectInputCore(TargetedLayerBehaviour effect, List<Layer> container, int index, bool storedFx)
        {
            if (effect == null)
                return false;
            if (effect.inputMode == EffectInputMode.Specific)
                return storedFx ? IsUsableStoredShaderTexture(effect, effect.TargetLayerId) : IsUsableEffectTarget(effect, effect.TargetLayerId);
            if (effect.inputMode == EffectInputMode.AllBelow)
                return container != null && !HasCyclicAllBelowInput(effect, container, index, storedFx);
            return container != null && NextContentLayer(container, index) < container.Count;
        }

        private bool HasCyclicAllBelowInput(Layer effect, List<Layer> container, int index, bool storedFx = false)
        {
            var visited = new HashSet<Layer>();
            for (int i = index + 1; i < container.Count; i++)
                if (container[i]?.enabled == true && LayerDependsOn(container[i], effect, visited, storedFx)) return true;
            return false;
        }

        internal static int NextContentLayer(List<Layer> container, int index)
        {
            do { index++; } while (index < container.Count && (container[index]?.Behaviour == null || container[index].Behaviour is PendingLayerBehaviour));
            return index;
        }

        internal void NormalizeModel()
        {
            NormalizeModelData();
            DistanceFieldLayerBehaviour.Prune(this);
        }

        // Validation may run during deserialization. Unity dispatches our Undo refresh on the main thread.
        private void OnValidate() => NormalizeModelData();

        private void NormalizeModelData()
        {
            NormalizeLights();
            NormalizeComments();
            GetPixelScale();
            width = Mathf.Clamp(width, MinimumOutputSize, MaximumOutputSize);
            height = Mathf.Clamp(height, MinimumOutputSize, MaximumOutputSize);
            if (outputFilter != FilterMode.Point && outputFilter != FilterMode.Bilinear && outputFilter != FilterMode.Trilinear)
                outputFilter = FilterMode.Bilinear;
            layers ??= new List<Layer>();
            VectorLayerStructure.Normalize(layers, width, height);
            HashSet<string> usedIds = new HashSet<string>();
            NormalizeLayers(layers, usedIds);
            NormalizeFxOwnership();
            RefreshTransformHierarchy();
            NormalizeShapeCorners(layers);
            SynchronizeNextAutomaticNumbers();
            PruneExternalFileTextures();
        }

        private void NormalizeShapeCorners(List<Layer> list)
        {
            foreach (var layer in list)
            {
                if (layer?.Behaviour is ShapeLayerBehaviour shape) shape.NormalizeCorners(shape.GeometryHalfSize(this));
                if (layer?.IsGroup == true) NormalizeShapeCorners(layer.children);
            }
        }

        internal void MarkChanged()
        {
            feedbackInputRevision++;
            if (WhimTexProfiler.Recording) WhimTexProfiler.Changed(this, Undo.GetCurrentGroupName());
            if (documentBinding != null) documentBinding.dirty = true;
            undoDeserialized = false;
            NormalizeModel();
            RemoveUnusedEmbeddedShaderFX();
            CaptureNativeUndoVersions();
            Changed?.Invoke(this);
        }

        internal void SyncDrawingLayerTextures()
        {
            VisitDrawingLayers(layers, drawing => drawing.SyncPendingSurfaceToTexture());
        }

        internal static void FinishDrawingStrokesBeforeReload()
        {
            foreach (var document in Resources.FindObjectsOfTypeAll<WhimTexDocument>())
                VisitDrawingLayers(document.layers, drawing =>
                {
                    if (!drawing.HasBufferedStroke) return;
                    try { drawing.EndStroke(); }
                    catch (Exception error) { Debug.LogException(error); }
                });
        }

        internal void InvalidateDrawingLayerSurfaces()
        {
            VisitDrawingLayers(layers, drawing => drawing.InvalidatePaintSurface());
        }

        internal void DestroyLayerAssets(Layer layer)
        {
            if (layer?.Behaviour is DrawingLayerBehaviour drawing)
                drawing.DestroyStoredTextureWithUndo();
            if (!(layer?.AsGroup() is Layer group) || group.layers == null)
                return;
            for (int i = 0; i < group.layers.Count; i++)
                DestroyLayerAssets(group.layers[i]);
        }

        internal static Texture2D CopyToTexture2D(RenderTexture source, bool uploadToGpu = true)
        {
            if (source == null)
                return null;

            RenderTexture encoded = ProfiledRenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            RenderTexture previous = RenderTexture.active;
            Texture2D texture = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false)
            {
                hideFlags = HideFlags.HideAndDontSave,
                filterMode = source.filterMode,
                wrapMode = TextureWrapMode.Clamp
            };
            try
            {
                var conversion = WhimTexMaterials.Hdr;
                conversion.SetFloat("_Saturate", 1f);
                conversion.SetFloat("_Encode", 1f);
                conversion.SetFloat("_UseChannelMapping", 0f);
                using (var encode = WhimTexProfiler.Measure("transfer.encode"))
                using (encode.Gpu())
                    Graphics.Blit(source, encoded, conversion, 0);
                RenderTexture.active = encoded;
                // Readback/upload include CPU work and synchronization; GPU timestamp intervals
                // cannot isolate transfer-engine time, so retain wall timing for these calls.
                using (WhimTexProfiler.Measure("transfer.texture_readback"))
                    WhimTexProfiler.ReadPixels(texture, new Rect(0, 0, source.width, source.height), 0, 0, false);
                if (uploadToGpu)
                    using (WhimTexProfiler.Measure("transfer.texture_upload"))
                        texture.Apply(false, false);
                return texture;
            }
            catch
            {
                DestroyImmediate(texture);
                throw;
            }
            finally
            {
                RenderTexture.active = previous;
                ProfiledRenderTexture.ReleaseTemporary(encoded);
            }
        }

        private Texture2D ComposeCanvasAtSize(int outputWidth, int outputHeight, float scaleMultiplier)
        {
            using var complete = ShaderProgramUpdate.CompleteResults();
            using var profile = WhimTexProfiler.Measure("document.compose_readback", this);
            RenderTexture composite = RenderCanvasCore(outputWidth, outputHeight, scaleMultiplier);
            try
            {
                Texture2D result;
                using (WhimTexProfiler.Measure("transfer.canvas_readback", this))
                    result = HdrUtility.ReadLinear(composite);
                result.filterMode = outputFilter;
                return result;
            }
            finally
            {
                ProfiledRenderTexture.ReleaseTemporary(composite);
            }
        }

        private RenderTexture RenderCanvasCore(int outputWidth, int outputHeight, float scaleMultiplier)
        {
            using var profile = WhimTexProfiler.Measure("document.render", this);
            WhimTexProfiler.Event("render.width", "counter", value: outputWidth);
            WhimTexProfiler.Event("render.height", "counter", value: outputHeight);
            RefreshTransformHierarchy();
            EffectRenderCache localCache = null;
            if (effectCache == null)
            {
                localCache = effectCache = new EffectRenderCache();
            }
            RenderTexture previous = RenderTexture.active;
            RenderTexture accumulator = null;
            try
            {
                localCache?.BeginFrame(this);
                BeginDiagnostics(outputWidth, outputHeight);
                accumulator = GetClearRenderTexture(outputWidth, outputHeight);
                CompositeLayers(
                    layers,
                    ref accumulator,
                    outputWidth,
                    outputHeight,
                    scaleMultiplier,
                    new HashSet<Layer>());
                EndDiagnostics();
                accumulator.filterMode = outputFilter;
                return accumulator;
            }
            catch
            {
                RenderTexture.active = previous;
                if (accumulator != null) ProfiledRenderTexture.ReleaseTemporary(accumulator);
                ReleaseDiagnostics();
                throw;
            }
            finally
            {
                RenderTexture.active = previous;
                if (localCache != null) { localCache.Dispose(); effectCache = null; }
            }
        }

        private void CompositeLayers(
            List<Layer> sourceLayers,
            ref RenderTexture accumulator,
            int outputWidth,
            int outputHeight,
            float scaleMultiplier,
            HashSet<Layer> renderStack,
            HashSet<Layer> included = null, int firstIndex = 0, bool localAccumulator = true)
        {
            if (sourceLayers == null)
                return;

            // Data and UI are ordered top-to-bottom. Rendering therefore walks backwards.
            if (sourceLayers.Exists(layer => layer?.Behaviour is PendingLayerBehaviour))
            {
                var content = new List<Layer>(sourceLayers.Count);
                int start = 0;
                for (int n = 0; n < sourceLayers.Count; n++)
                    if (!(sourceLayers[n]?.Behaviour is PendingLayerBehaviour))
                    {
                        if (n < firstIndex) start++;
                        content.Add(sourceLayers[n]);
                    }
                sourceLayers = content;
                firstIndex = start;
            }
            for (int i = sourceLayers.Count - 1; i >= firstIndex; i--)
            {
                Layer layer = sourceLayers[i];
                // A chain is resolved before selection/visibility filtering: a hidden base
                // still owns (and hides) its clipping layers. Orphans never render freely.
                if (layer == null || layer.clippingMask) continue;
                int top = i;
                while (!layer.IsClippingBarrier && top > firstIndex && sourceLayers[top - 1] != null &&
                    !sourceLayers[top - 1].IsClippingBarrier && sourceLayers[top - 1].clippingMask) top--;
                if (top < i)
                {
                    CompositeClippingChain(sourceLayers, i, top, ref accumulator,
                        outputWidth, outputHeight, scaleMultiplier, renderStack, included);
                    i = top;
                    continue;
                }
                if (included != null && !included.Contains(layer))
                    continue;
                if (layer?.Behaviour == null || !layer.enabled || layer.opacity <= 0f)
                    continue;

                if (layer?.AsGroup() is Layer group)
                {
                    CompositeGroup(group, ref accumulator, outputWidth, outputHeight, scaleMultiplier, renderStack, included);
                    continue;
                }

                RenderTexture rendered = RenderStandalone(
                    sourceLayers,
                    i,
                    outputWidth,
                    outputHeight,
                    scaleMultiplier,
                    renderStack, accumulatedInput: included == null &&
                        (localAccumulator && layer.Behaviour is TargetedLayerBehaviour targetEffect && targetEffect.inputMode == EffectInputMode.AllBelow ||
                         layer.ReadsCompositeBelow)
                        ? accumulator : null);
                if (rendered == null)
                    continue;

                try
                {
                    PublishLayerPreview(layer, rendered);
                    BlendInto(ref accumulator, rendered, layer.CompositeBlendMode, layer.opacity, layer.blendRange);
                }
                finally
                {
                    ProfiledRenderTexture.ReleaseTemporary(rendered);
                }
            }
        }

        private void CompositeGroup(Layer group, ref RenderTexture accumulator, int w, int h,
            float scale, HashSet<Layer> stack, HashSet<Layer> included = null)
        {
            using var profile = WhimTexProfiler.Measure("layer.group", this, group, detail: group.layerName);
            if (group.opacity <= 0f) return;
            bool passThrough = group.IsPassThrough;
            if (passThrough && group.opacity >= 1f)
            {
                CompositeLayers(group.layers, ref accumulator, w, h, scale, stack, included, localAccumulator: false);
                return;
            }
            RenderTexture content = null;
            try
            {
                if (!passThrough && (effectCache?.ShouldCacheLayer(group) ?? EffectRenderCache.CanCacheLayer(group)))
                {
                    content = CachedEffectRender(group, "group-composite", w, h, scale, false, () =>
                    {
                        RenderTexture result = RenderGroupPixels(group, w, h, scale, stack, included);
                        try
                        {
                            result = FinishStage(result, group.colorRange == LayerColorRange.Standard, group.channelMapping);
                            return result;
                        }
                        catch
                        {
                            if (result != null) ProfiledRenderTexture.ReleaseTemporary(result);
                            throw;
                        }
                    });
                }
                else
                {
                    content = GetClearRenderTexture(w, h);
                    if (passThrough)
                    {
                        using var copy = WhimTexProfiler.Measure("render.backdrop_copy", this, group);
                        using (copy.Gpu()) Graphics.Blit(accumulator, content);
                    }
                    if (passThrough) RenderGroupGeometry(group, ref content, w, h, scale, stack, included, localAccumulator: false);
                    else
                    {
                        ProfiledRenderTexture.ReleaseTemporary(content); content = null;
                        content = RenderGroupPixels(group, w, h, scale, stack, included);
                        content = FinishStage(content, group.colorRange == LayerColorRange.Standard, group.channelMapping);
                    }
                }
                if (!passThrough) PublishLayerPreview(group, content);
                BlendInto(ref accumulator, content, passThrough ? (BlendMode)101 : group.EffectiveBlendMode,
                    group.opacity, group.blendRange);
            }
            finally { if (content != null) ProfiledRenderTexture.ReleaseTemporary(content); }
        }

        private RenderTexture RenderStandaloneUncached(
            List<Layer> container,
            int index,
            int outputWidth,
            int outputHeight,
            float scaleMultiplier,
            HashSet<Layer> renderStack,
            bool applyTransform = true,
            bool applyFx = true,
            bool includeDisabled = false,
            bool applyClipping = true,
            bool finishLayer = true, RenderTexture accumulatedInput = null, float? shaderGraphPreviewTime = null)
        {
            if (container == null || index < 0 || index >= container.Count)
                return null;

            Layer layer = container[index];
            if (layer == null || (!includeDisabled && !layer.enabled))
                return null;
            if (layer?.AsGroup() is Layer group && !layer.GeneratesGroupContent)
                return RenderGroupEffectInput(group, outputWidth, outputHeight, scaleMultiplier, renderStack,
                    preserveColor: false, includeDisabled: includeDisabled);

            int prefix = renderingViewport ? ViewportFullPrefix(layer, applyFx) : -1;
            if (prefix >= 0)
            {
                RenderTexture region = RenderViewportPrefix(layer, outputWidth, outputHeight, scaleMultiplier, prefix,
                    applyFx, applyTransform, (w, h) => RenderStandaloneUncached(container, index, w, h,
                        scaleMultiplier, renderStack, applyTransform, applyFx, includeDisabled, false, false,
                        shaderGraphPreviewTime: shaderGraphPreviewTime), shaderGraphPreviewTime);
                try
                {
                    if (finishLayer) region = FinishStage(region, layer.colorRange == LayerColorRange.Standard,
                        applyFx ? layer.channelMapping : default);
                    if (applyClipping && region != null && layer.clippingMask)
                        ApplyClippingCoverage(ref region, container, index, outputWidth, outputHeight, scaleMultiplier, renderStack);
                    return region;
                }
                catch { if (region != null) ProfiledRenderTexture.ReleaseTemporary(region); throw; }
            }
            renderStack ??= new HashSet<Layer>();
            if (!renderStack.Add(layer))
                return null;

            RenderTexture input = null;
            try
            {
                if (layer.ReadsCompositeBelow && IsUsableShaderInput(layer, (ShaderLayerBehaviour)layer.Behaviour))
                {
                    input = accumulatedInput ?? RenderBackdropBefore(layer, renderStack, outputWidth, outputHeight, scaleMultiplier);
                    // Disabled backdrop filters remain bypassed when read as effect inputs.
                    if (!layer.enabled)
                    {
                        RenderTexture bypass = input;
                        input = null;
                        return bypass;
                    }
                }
                if (layer.Behaviour is TargetedLayerBehaviour effect && !(effect is DistanceFieldLayerBehaviour))
                {
                    if (effect.inputMode == EffectInputMode.AllBelow && accumulatedInput != null && HasCyclicAllBelowInput(effect, container, index)) return null;
                    input = effect.inputMode == EffectInputMode.AllBelow && accumulatedInput != null ? accumulatedInput : RenderEffectInput(
                        effect,
                        container,
                        index,
                        outputWidth,
                        outputHeight,
                        scaleMultiplier,
                        renderStack);
                }

                LayerRenderContext context = new LayerRenderContext(
                    this,
                    input,
                    outputWidth,
                    outputHeight,
                    scaleMultiplier,
                    applyTransform,
                    applyFx).WithShaderGraphPreviewTime(shaderGraphPreviewTime);
                RenderTexture raw = layer.Behaviour is DistanceFieldLayerBehaviour distance
                    ? RenderDocumentDistance(distance, context, container, index, renderStack)
                    : layer.Render(context);
                try
                {
                    if (finishLayer)
                        raw = FinishStage(raw, layer.colorRange == LayerColorRange.Standard, applyFx ? layer.channelMapping : default);
                    if (finishLayer && applyFx && !shaderGraphPreviewTime.HasValue) OfferLayerContent(layer, raw, applyTransform, scaleMultiplier);
                    if (applyClipping && raw != null && layer.clippingMask)
                        ApplyClippingCoverage(ref raw, container, index, outputWidth, outputHeight, scaleMultiplier, renderStack);
                    return raw;
                }
                catch { if (raw != null) ProfiledRenderTexture.ReleaseTemporary(raw); throw; }
            }
            finally
            {
                if (input != null && input != accumulatedInput)
                    ProfiledRenderTexture.ReleaseTemporary(input);
                renderStack.Remove(layer);
            }
        }

        private RenderTexture RenderEffectInput(
            TargetedLayerBehaviour effect,
            List<Layer> container,
            int index,
            int outputWidth,
            int outputHeight,
            float scaleMultiplier,
            HashSet<Layer> renderStack)
        {
            if (effect.inputMode == EffectInputMode.AllBelow)
            {
                if (HasCyclicAllBelowInput(effect, container, index)) return null;
                var combined = GetClearRenderTexture(outputWidth, outputHeight);
                try
                {
                    CompositeLayers(container, ref combined, outputWidth, outputHeight, scaleMultiplier, renderStack, firstIndex: index + 1);
                    return combined;
                }
                catch { ProfiledRenderTexture.ReleaseTemporary(combined); throw; }
            }
            if (effect.inputMode != EffectInputMode.Specific)
            {
                return RenderPreviousEffectInput(
                    container,
                    index,
                    outputWidth,
                    outputHeight,
                    scaleMultiplier,
                    renderStack, effect.RequiresColorInput);
            }

            Layer target = FindLayer(effect.TargetLayerId);
            if (target == null ||
                !IsUsableEffectTarget(effect, effect.TargetLayerId))
                return null;

            if (target?.AsGroup() is Layer group)
                return RenderGroupEffectInput(group, outputWidth, outputHeight, scaleMultiplier, renderStack,
                    effect.RequiresColorInput, includeDisabled: true);
            if (!TryFindLayer(target, out List<Layer> targetContainer, out int targetIndex))
                return null;

            return RenderStandalone(
                targetContainer,
                targetIndex,
                outputWidth,
                outputHeight,
                scaleMultiplier,
                renderStack, includeDisabled: true);
        }

        private RenderTexture RenderPreviousInput(
            List<Layer> container, int currentIndex, int outputWidth, int outputHeight,
            float scaleMultiplier, HashSet<Layer> renderStack) => RenderPreviousEffectInput(
                container, currentIndex, outputWidth, outputHeight, scaleMultiplier, renderStack, false);

        private RenderTexture RenderPreviousEffectInput(
            List<Layer> container,
            int currentIndex,
            int outputWidth,
            int outputHeight,
            float scaleMultiplier,
            HashSet<Layer> renderStack, bool preserveGroupColor)
        {
            int previousIndex = NextContentLayer(container, currentIndex);
            if (previousIndex >= container.Count)
                return null;

            Layer previous = container[previousIndex];
            if (previous?.AsGroup() is Layer group)
                return RenderGroupEffectInput(group, outputWidth, outputHeight, scaleMultiplier, renderStack,
                    preserveGroupColor, includeDisabled: true);
            return RenderStandalone(
                container,
                previousIndex,
                outputWidth,
                outputHeight,
                scaleMultiplier,
                renderStack, includeDisabled: true);
        }

        private RenderTexture RenderGroupAlpha(
            Layer group, int outputWidth, int outputHeight, float scaleMultiplier,
            HashSet<Layer> renderStack) => RenderGroupEffectInput(group, outputWidth, outputHeight, scaleMultiplier, renderStack, false);

        private RenderTexture RenderGroupEffectInputUncached(
            Layer group,
            int outputWidth,
            int outputHeight,
            float scaleMultiplier,
            HashSet<Layer> renderStack, bool preserveColor, bool includeDisabled = false)
        {
            if (group == null || (!includeDisabled && !group.enabled))
                return null;

            renderStack ??= new HashSet<Layer>();
            if (!renderStack.Add(group)) return null;

            RenderTexture previous = RenderTexture.active;
            RenderTexture mask = null;
            RenderTexture scaled = null;
            try
            {
                // Render only the group's own content against transparency, never its external backdrop.
                // This also respects nested opacity and alpha-replacing blend modes.
                mask = RenderGroupPixels(group, outputWidth, outputHeight, scaleMultiplier, renderStack);
                if (preserveColor || !group.channelMapping.IsIdentity)
                    mask = FinishStage(mask, group.colorRange == LayerColorRange.Standard, group.channelMapping);
                if (group.clippingMask && TryFindLayer(group, out var container, out int index))
                    ApplyClippingCoverage(ref mask, container, index, outputWidth, outputHeight, scaleMultiplier, renderStack);
                scaled = GetClearRenderTexture(outputWidth, outputHeight);
                BlendInto(ref scaled, mask, preserveColor ? BlendMode.Normal : (BlendMode)AlphaUnionMode,
                    group.opacity, preserveColor ? LayerBlendRange.HDR : LayerBlendRange.Standard);
                RenderTexture result = scaled;
                scaled = null;
                return result;
            }
            finally
            {
                renderStack.Remove(group);
                RenderTexture.active = previous;
                if (mask != null)
                    ProfiledRenderTexture.ReleaseTemporary(mask);
                if (scaled != null)
                    ProfiledRenderTexture.ReleaseTemporary(scaled);
            }
        }

        private void BlendInto(ref RenderTexture accumulator, RenderTexture layer, BlendMode mode, float opacity,
            LayerBlendRange blendRange = LayerBlendRange.Standard, bool preserveAlpha = false)
        {
            using var profile = WhimTexProfiler.Measure("render.blend", this);
            RenderTexture previous = RenderTexture.active;
            Material material = WhimTexMaterials.Blend;
            RenderTexture result = ProfiledRenderTexture.GetTemporary(
                accumulator.width,
                accumulator.height,
                0,
                RenderTextureFormat.ARGBFloat,
                RenderTextureReadWrite.Linear);
            try
            {
                result.filterMode = FilterMode.Bilinear;
                result.wrapMode = TextureWrapMode.Clamp;
                // The submitted blend and its finishing passes, excluding layer generation.
                using var gpu = profile.Gpu();
                if (material == null)
                {
                    Graphics.Blit(layer, result);
                }
                else
                {
                    material.SetTexture("_Blend", layer);
                    material.SetFloat("_Mode", (int)mode);
                    material.SetFloat("_HdrBlend", blendRange == LayerBlendRange.HDR ? 1f : 0f);
                    material.SetFloat("_Opacity", Mathf.Clamp01(opacity));
                    material.SetFloat("_PreserveAlpha", preserveAlpha ? 1f : 0f);
                    Graphics.Blit(accumulator, result, material, 0);
                }
                result = FinishStage(result);
            }
            catch
            {
                RenderTexture.active = previous;
                ProfiledRenderTexture.ReleaseTemporary(result);
                throw;
            }

            ProfiledRenderTexture.ReleaseTemporary(accumulator);
            accumulator = result;
        }

        private static RenderTexture GetClearRenderTexture(int outputWidth, int outputHeight)
        {
            RenderTexture result = ProfiledRenderTexture.GetTemporary(
                outputWidth,
                outputHeight,
                0,
                RenderTextureFormat.ARGBFloat,
                RenderTextureReadWrite.Linear);
            RenderTexture previous = RenderTexture.active;
            try
            {
                result.filterMode = FilterMode.Bilinear;
                result.wrapMode = TextureWrapMode.Clamp;
                RenderTexture.active = result;
                using var profile = WhimTexProfiler.Measure("render.clear");
                using (profile.Gpu()) GL.Clear(true, true, Color.clear);
            }
            catch
            {
                RenderTexture.active = previous;
                ProfiledRenderTexture.ReleaseTemporary(result);
                throw;
            }
            finally
            {
                RenderTexture.active = previous;
            }
            return result;
        }

        private void GetCanvasRenderSize(int maxSize, out int renderWidth, out int renderHeight, out float scaleMultiplier)
        {
            maxSize = Mathf.Max(1, maxSize);
            float scale = Mathf.Min(1f, (float)maxSize / Mathf.Max(width, height));
            renderWidth = Mathf.Max(1, Mathf.RoundToInt(width * scale));
            renderHeight = Mathf.Max(1, Mathf.RoundToInt(height * scale));
            scaleMultiplier = Mathf.Max((float)width / renderWidth, (float)height / renderHeight);
        }

        private void CollectEffectTargetOptions(
            List<Layer> sourceLayers,
            TargetedLayerBehaviour consumer,
            int depth,
            List<string> targetIds,
            List<string> labels,
            HashSet<Layer> visited)
        {
            if (sourceLayers == null)
                return;

            for (int i = 0; i < sourceLayers.Count; i++)
            {
                Layer candidate = sourceLayers[i];
                if (candidate == null || candidate?.Behaviour is PendingLayerBehaviour)
                    continue;

                bool isGroup = candidate?.IsGroup == true;
                visited.Clear();
                if (!LayerDependsOn(candidate, consumer, visited))
                {
                    string candidateName = string.IsNullOrWhiteSpace(candidate.layerName)
                        ? candidate.Behaviour?.GetType().Name ?? "Missing Behaviour"
                        : candidate.layerName;
                    string indentation = depth > 0 ? new string(' ', depth * 4) + "↳ " : string.Empty;
                    targetIds.Add(candidate.Id);
                    labels.Add(indentation + candidateName + (isGroup ? "  [Group]" : string.Empty));
                }

                if (candidate?.AsGroup() is Layer group)
                {
                    CollectEffectTargetOptions(
                        group.layers,
                        consumer,
                        depth + 1,
                        targetIds,
                        labels,
                        visited);
                }
            }
        }

        private bool LayerDependsOn(Layer candidate, Layer soughtLayer, HashSet<Layer> visited, bool storedFx = false)
        {
            if (candidate == null)
                return false;
            if (ReferenceEquals(candidate, soughtLayer) || soughtLayer != null && candidate.Id == soughtLayer.Id)
                return true;
            if (!visited.Add(candidate))
                return false;

            if (candidate.Behaviour is ShaderLayerBehaviour shader)
            {
                if (shader.inputMode == ShaderLayerInputMode.Layer &&
                    LayerDependsOn(FindLayer(shader.inputLayerId), soughtLayer, visited, storedFx)) return true;
                if (shader.inputMode == ShaderLayerInputMode.CompositeBelow)
                    foreach (var below in CompositeBackdropLayers(candidate, includeDisabled: storedFx))
                        if (LayerDependsOn(below, soughtLayer, visited, storedFx)) return true;
                foreach (var parameter in storedFx ? ShaderProgramStorage.StoredTextureLayerParameters(shader) : ShaderProgramStorage.ActiveTextureLayerParameters(shader))
                    if (LayerDependsOn(FindLayer(parameter.textureLayerId), soughtLayer, visited, storedFx)) return true;
            }

            if (candidate.fx != null)
                foreach (var fxEntry in candidate.fx)
                    if (fxEntry is ShaderFX fx)
                        foreach (var parameter in storedFx ? fx.StoredTextureLayerParameters() : fx.TextureLayerParameters())
                            if (LayerDependsOn(FindLayer(parameter.textureLayerId), soughtLayer, visited, storedFx)) return true;

            if (candidate.clippingMask && LayerDependsOn(GetClippingBase(candidate), soughtLayer, visited, storedFx))
                return true;

            if (candidate?.AsGroup() is Layer group)
            {
                if (group.layers == null)
                    return false;
                for (int i = 0; i < group.layers.Count; i++)
                {
                    if (LayerDependsOn(group.layers[i], soughtLayer, visited, storedFx))
                        return true;
                }
                return false;
            }

            if (!(candidate?.Behaviour is TargetedLayerBehaviour effect))
                return false;

            if (effect.inputMode == EffectInputMode.AllBelow)
            {
                if (TryFindLayer(candidate, out var siblings, out int effectIndex))
                    for (int i = effectIndex + 1; i < siblings.Count; i++)
                        if (siblings[i]?.enabled == true && LayerDependsOn(siblings[i], soughtLayer, visited, storedFx)) return true;
                return false;
            }

            Layer input = null;
            if (effect.inputMode == EffectInputMode.Specific)
            {
                input = FindLayer(effect.TargetLayerId);
            }
            else if (TryFindLayer(effect, out List<Layer> container, out int index) &&
                     NextContentLayer(container, index) < container.Count)
            {
                input = container[NextContentLayer(container, index)];
            }

            return LayerDependsOn(input, soughtLayer, visited, storedFx);
        }

        private static void NormalizeLayers(List<Layer> sourceLayers, HashSet<string> usedIds)
        {
            for (int i = 0; i < sourceLayers.Count; i++)
            {
                Layer layer = sourceLayers[i];
                if (layer == null)
                    continue;

                layer.EnsureId(usedIds);
                if (layer.Behaviour is ShaderProcessorLayerBehaviour)
                {
                    var shader = new ShaderLayerBehaviour
                    {
                        mode = ShaderProgramMode.Code, inputMode = ShaderLayerInputMode.CompositeBelow,
                        draftCode = ShaderLayerBehaviour.PassthroughCode, workingCode = ShaderLayerBehaviour.PassthroughCode
                    };
                    layer.SetBehaviour(shader);
                    if (layer.blendMode == BlendMode.Normal) layer.blendMode = BlendMode.Crossfade;
                    if (layer.transform.tiling == TransformTilingMode.Source) layer.transform.tiling = TransformTilingMode.Clip;
                }
                layer.opacity = Mathf.Clamp01(layer.opacity);
                if (layer?.Behaviour is DrawingLayerBehaviour drawing)
                    drawing.NormalizeSettings();
                if (layer?.AsGroup() is Layer group)
                {
                    group.layers ??= new List<Layer>();
                    NormalizeLayers(group.layers, usedIds);
                }
            }
        }

        private static int SynchronizeCounter(int nextNumber, int highestNumber)
        {
            int numberAfterExisting = highestNumber < int.MaxValue ? highestNumber + 1 : int.MaxValue;
            return Mathf.Max(1, Mathf.Max(nextNumber, numberAfterExisting));
        }

        private static Layer FindLayerRecursive(List<Layer> sourceLayers, string id)
        {
            if (sourceLayers == null)
                return null;

            for (int i = 0; i < sourceLayers.Count; i++)
            {
                Layer layer = sourceLayers[i];
                if (layer == null)
                    continue;
                if (layer.Id == id)
                    return layer;
                if (layer?.AsGroup() is Layer group)
                {
                    Layer found = FindLayerRecursive(group.layers, id);
                    if (found != null)
                        return found;
                }
            }
            return null;
        }

        private static bool TryFindLayerRecursive(
            List<Layer> sourceLayers,
            Layer target,
            out List<Layer> container,
            out int index)
        {
            if (sourceLayers != null)
            {
                for (int i = 0; i < sourceLayers.Count; i++)
                {
                    Layer layer = sourceLayers[i];
                    if (ReferenceEquals(layer, target))
                    {
                        container = sourceLayers;
                        index = i;
                        return true;
                    }

                    if (layer?.AsGroup() is Layer group &&
                        TryFindLayerRecursive(group.layers, target, out container, out index))
                        return true;
                }
            }

            container = null;
            index = -1;
            return false;
        }

        private static bool TryFindParentGroupRecursive(
            List<Layer> sourceLayers,
            List<Layer> childList,
            out Layer parent,
            out List<Layer> parentContainer,
            out int parentIndex)
        {
            if (sourceLayers != null)
            {
                for (int i = 0; i < sourceLayers.Count; i++)
                {
                    if (!(sourceLayers[i]?.AsGroup() is Layer group))
                        continue;
                    if (ReferenceEquals(group.layers, childList))
                    {
                        parent = group;
                        parentContainer = sourceLayers;
                        parentIndex = i;
                        return true;
                    }
                    if (TryFindParentGroupRecursive(group.layers, childList, out parent, out parentContainer, out parentIndex))
                        return true;
                }
            }

            parent = null;
            parentContainer = null;
            parentIndex = -1;
            return false;
        }

        private static void ReleaseLayerResources(List<Layer> sourceLayers, bool preserveDrawingPixels = false)
        {
            if (sourceLayers == null)
                return;
            for (int i = 0; i < sourceLayers.Count; i++)
            {
                Layer layer = sourceLayers[i];
                if (layer == null)
                    continue;
                try
                {
                    if (preserveDrawingPixels && layer.Behaviour is DrawingLayerBehaviour drawing)
                        drawing.ReleasePaintResources();
                    else layer.ReleaseTransientResources();
                }
                catch (Exception error) { Debug.LogException(error); }
                if (layer?.AsGroup() is Layer group)
                    ReleaseLayerResources(group.layers, preserveDrawingPixels);
            }
        }

        private static void VisitDrawingLayers(List<Layer> sourceLayers, Action<DrawingLayerBehaviour> visitor)
        {
            if (sourceLayers == null || visitor == null)
                return;
            for (int i = 0; i < sourceLayers.Count; i++)
            {
                Layer layer = sourceLayers[i];
                if (layer?.Behaviour is DrawingLayerBehaviour drawing)
                    visitor(drawing);
                if (layer?.AsGroup() is Layer group)
                    VisitDrawingLayers(group.layers, visitor);
            }
        }
    }
}
