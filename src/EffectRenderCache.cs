using System;
using System.Collections.Generic;
using UnityEngine;

namespace DCFApixels.WhimTex
{
    // Window-owned derived data. Never serialized, registered with Undo, or saved in documents.
    internal sealed class EffectRenderCache : IDisposable
    {
        internal const long DefaultBudget = 256L * 1024 * 1024;
        internal const string PaintBackdropSuffix = "/paint-below";
        private const int BackdropBytesPerPixel = 8 + 4; // ARGBHalf and the original ARGB32 error mask.
        private sealed class Entry
        {
            internal string key;
            internal ulong stamp;
            internal float scale;
            internal bool approximate, alphaOnly, temporary;
            internal RenderTexture pixels, errors;
            internal long bytes, used;
        }
        private sealed class SettingsEntry
        {
            internal string source, normalized;
            internal long usedFrame;
        }
        private readonly Dictionary<string, Entry> entries = new Dictionary<string, Entry>();
        private readonly Dictionary<Layer, ulong> stamps = new Dictionary<Layer, ulong>();
        private readonly Dictionary<Layer, SettingsEntry> normalizedSettings = new Dictionary<Layer, SettingsEntry>();
        private readonly List<Layer> unusedSettings = new List<Layer>();
        private readonly HashSet<Layer> visiting = new HashSet<Layer>();
        private readonly HashSet<Layer> colorSources = new HashSet<Layer>();
        private readonly HashSet<Layer> timeDependents = new HashSet<Layer>();
        private readonly HashSet<string> requiredEntries = new HashSet<string>();
        private readonly List<Entry> unused = new List<Entry>();
        private WhimTexDocument document;
        // Optional viewport hint. Preparing the next stroke must not mark an idle layer as live.
        internal Layer PaintTarget;
        private DrawingLayerBehaviour liveDrawing;
        private ShaderEvaluationContext evaluationContext;
        private bool cacheStaticSources;
        private bool distanceInputs;
        internal bool HasTimeDependencies { get; private set; }
        private readonly bool snapshotShaders;
        private long clock, frame;
        internal long BudgetBytes { get; set; } = DefaultBudget;
        internal long Bytes { get; private set; }
        internal int Count => entries.Count;
        // A cached subtree must report the same refinement need as its original render.
        internal int Approximations { get; private set; }
        internal bool NeedsRefinement => Approximations != 0;
        internal void MarkApproximation() => Approximations++;
        internal int Hits { get; private set; }
        internal int Misses { get; private set; }

        internal EffectRenderCache() : this(false) { }
        internal EffectRenderCache(bool snapshotShaders) => this.snapshotShaders = snapshotShaders;

        internal void BeginFrame(WhimTexDocument owner, DrawingLayerBehaviour painting = null)
        {
            using var profile = WhimTexProfiler.Measure("cache.prepare", owner);
            if (document != owner) { Dispose(); document = owner; }
            evaluationContext = owner.EvaluationContext;
            HasTimeDependencies = false;
            Approximations = 0;
            WhimTexProfiler.BeginCauseFrame();
            if (WhimTexProfiler.Recording)
                foreach (Entry entry in entries.Values)
                {
                    WhimTexProfiler.TrackTexture(entry.pixels, "effect cache", existing: true);
                    WhimTexProfiler.TrackTexture(entry.errors, "effect cache diagnostics", existing: true);
                }
            owner.RefreshTransformHierarchy();
            liveDrawing = painting;
            frame++;
            // Retain normalization across frames, but release deleted/unused layer data.
            unusedSettings.Clear();
            foreach (var pair in normalizedSettings)
                if (pair.Value.usedFrame < frame - 1) unusedSettings.Add(pair.Key);
            foreach (var layer in unusedSettings) normalizedSettings.Remove(layer);
            unusedSettings.Clear();
            stamps.Clear(); visiting.Clear(); colorSources.Clear(); timeDependents.Clear(); requiredEntries.Clear();
            VisitVisible(owner.layers);
            if ((painting?.BoundOwner ?? PaintTarget) is Layer target) requiredEntries.Add(target.Id + PaintBackdropSuffix);
            cacheStaticSources = owner.IsPreviewEvaluation && HasTimeDependencies;
            if (cacheStaticSources)
                foreach (var layer in visiting)
                    if (ShouldCacheLayer(layer))
                    {
                        RequireEntry(layer, "effect");
                        if (layer.IsGroup && !layer.IsPassThrough) RequireEntry(layer, "group-composite");
                    }
            ReleaseUnusedDistancePreparation(owner.layers);
            visiting.Clear();
            unused.Clear();
            foreach (Entry entry in entries.Values)
                if (!IsRequired(entry.key)) unused.Add(entry);
            foreach (Entry entry in unused) Remove(entry, "unused");
            unused.Clear();
            TrimToBudget(0);
        }

        private void VisitVisible(List<Layer> layers)
        {
            if (layers == null) return;
            foreach (Layer layer in layers)
                if (layer != null && layer.enabled) VisitRequired(layer);
        }

        private void ReleaseUnusedDistancePreparation(List<Layer> layers)
        {
            if (layers == null) return;
            foreach (Layer layer in layers)
            {
                if (layer == null) continue;
                if (!requiredEntries.Contains(layer.Id + "/effect"))
                {
                    if (layer.Behaviour is SDFLayerBehaviour sdf) sdf.ReleaseDistancePreparation();
                    if (layer.Behaviour is OutlineLayerBehaviour outline) outline.ReleaseDistancePreparation();
                }
                if (layer.IsGroup) ReleaseUnusedDistancePreparation(layer.layers);
            }
        }

        private void VisitRequired(Layer layer)
        {
            if (layer == null || !visiting.Add(layer)) return;
            layer.PrepareShaderPrograms(document);
            bool usesTime = layer.UsesTime;
            HasTimeDependencies |= usesTime;
            if (usesTime) timeDependents.Add(layer);
            RequireEntry(layer, "viewport-source");
            if (layer?.AsGroup() is Layer group)
            {
                VisitVisible(group.layers);
                if (group.Behaviour is MorphGroupLayerBehaviour morph && document.IsPreviewEvaluation)
                {
                    morph.Sample(evaluationContext.Time, out var from, out var to, out _, out _);
                    if (from != null) RequireEntry(from, "morph-key");
                    if (to != null) RequireEntry(to, "morph-key");
                }
                if (!group.IsPassThrough && CanCacheLayer(layer))
                    RequireEntry(layer, "group-composite");
            }
            if (layer?.Behaviour is TargetedLayerBehaviour effect)
            {
                RequireEntry(layer, "effect");
                if (effect is MakeSeamlessLayerBehaviour seamless && seamless.EffectiveMode == MakeSeamlessLayerBehaviour.SeamlessMode.PatchQuilting)
                    RequireEntry(layer, "quilting");
                if (effect.inputMode == EffectInputMode.AllBelow)
                {
                    if (document.TryFindLayer(layer, out var below, out int effectIndex))
                        for (int i = effectIndex + 1; i < below.Count; i++)
                            if (below[i]?.enabled == true) VisitRequired(below[i]);
                }
                else
                {
                    Layer input = document.FindEffectInput(effect);
                    if (input?.IsGroup == true) RequireEntry(input, "group");
                    if (effect.RequiresColorInput) colorSources.Add(input);
                    VisitRequired(input);
                }
            }
            else if (CanCacheLayer(layer))
                RequireEntry(layer, "effect");
            if (layer.Behaviour is ShaderLayerBehaviour shader)
            {
                if (shader.inputMode == ShaderLayerInputMode.Layer)
                {
                    var source = document.FindLayer(shader.inputLayerId);
                    if (source != null) { RequireEntry(source, "fx-input"); colorSources.Add(source); VisitRequired(source); }
                }
                if (shader.inputMode == ShaderLayerInputMode.CompositeBelow)
                    foreach (var below in document.CompositeBackdropLayers(layer)) VisitRequired(below);
                foreach (var parameter in ShaderProgramStorage.ActiveTextureLayerParameters(shader))
                {
                    Layer input = document.FindLayer(parameter.textureLayerId);
                    if (input == null) continue;
                    RequireEntry(input, "fx-input");
                    colorSources.Add(input);
                    VisitRequired(input);
                }
            }
            if (layer.fx != null)
                foreach (var fxEntry in layer.fx)
                    if (fxEntry is ShaderFX fx && fx.Active)
                        foreach (var parameter in fx.TextureLayerParameters())
                        {
                            Layer input = document.FindLayer(parameter.textureLayerId);
                            if (input == null) continue;
                            RequireEntry(input, "fx-input");
                            colorSources.Add(input);
                            VisitRequired(input);
                        }
            if (layer.clippingMask) VisitRequired(document.GetClippingBase(layer));
        }

        internal bool NeedsColor(Layer group) => colorSources.Contains(group);

        private bool IsRequired(string key)
        {
            if (requiredEntries.Contains(key)) return true;
            int variant = key.IndexOf("/viewport", StringComparison.Ordinal);
            // viewport-source is a render kind, not a viewport cache suffix.
            if (variant >= 0 && key.IndexOf("/viewport-source", StringComparison.Ordinal) == variant)
                variant = key.IndexOf("/viewport", variant + 1, StringComparison.Ordinal);
            int prefix = key.IndexOf("/prefix/", StringComparison.Ordinal);
            if (prefix >= 0 && (variant < 0 || prefix < variant)) variant = prefix;
            return variant >= 0 && requiredEntries.Contains(key.Substring(0, variant));
        }

        private void RequireEntry(Layer layer, string kind)
        {
            requiredEntries.Add(layer.Id + "/" + kind);
            requiredEntries.Add(layer.Id + "/" + kind + "/debug");
        }

        private static bool CanCacheLayer(Layer layer)
        {
            if (layer?.Behaviour is TargetedLayerBehaviour || layer?.Behaviour is ShaderLayerBehaviour)
                return true;
            if (layer?.fx == null) return false;
            bool found = false;
            foreach (var fxEntry in layer.fx)
            {
                if (!(fxEntry is ShaderFX fx) || !fx.Active) continue;
                found = true;
                if (fx.UsesUnityTimeInputs) return false;
            }
            return found;
        }

        internal bool ShouldCacheLayer(Layer layer)
        {
            if (CanCacheLayer(layer)) return true;
            if (!cacheStaticSources || layer?.Behaviour == null || layer.Behaviour is DrawingLayerBehaviour or FileLayerBehaviour)
                return false;
            return !layer.HasEnabledFx;
        }

        private ulong InputStamp(TargetedLayerBehaviour effect)
        {
            if (effect.inputMode != EffectInputMode.AllBelow) return DependencyStamp(effect.Owner, document.FindEffectInput(effect), "target input");
            return BelowStamp(effect.Owner);
        }

        // Used by a document-owned stamp walker, including thumbnail/export paths without
        // an image cache. Visit only this input's dependencies. BeginFrame would also
        // visit the entire document and could evict the very field this query is testing.
        private DrawingLayerBehaviour revisionSource;
        private ulong priorRevision;

        internal ulong DistanceInputStamp(WhimTexDocument owner, TargetedLayerBehaviour effect,
            DrawingLayerBehaviour source = null, ulong revision = 0)
        {
            document = owner;
            evaluationContext = owner.EvaluationContext;
            distanceInputs = true;
            revisionSource = source;
            priorRevision = revision;
            try
            {
                ulong hash = InputStamp(effect);
                if (hash == 0) return 0;
                hash = Mix(hash, (ulong)effect.inputMode);
                hash = Mix(hash, (ulong)owner.width);
                hash = Mix(hash, (ulong)owner.height);
                hash = RenderFingerprint.Float(hash, owner.GetPixelScale());
                hash = Mix(hash, (ulong)QualitySettings.activeColorSpace);
                return hash == 0 ? 1 : hash;
            }
            finally
            {
                stamps.Clear(); visiting.Clear(); timeDependents.Clear();
                distanceInputs = false;
                revisionSource = null;
            }
        }

        // Walk up from the bottom. A live input can stop reuse without invalidating
        // the static stack underneath it. Only commit a cut between complete chains.
        internal ulong PaintBackdropStamp(int index, int w, int h, out int lastIndex)
        {
            lastIndex = int.MaxValue;
            var layers = document.layers;
            if (index == layers.Count - 1 || !layers[index].enabled ||
                (long)w * h * BackdropBytesPerPixel > BudgetBytes ||
                (SystemInfo.copyTextureSupport & UnityEngine.Rendering.CopyTextureSupport.Basic) == 0 ||
                layers.Exists(layer => layer?.Behaviour is PendingLayerBehaviour)) return 0;
            ulong hash = Mix(14695981039346656037UL, (ulong)QualitySettings.activeColorSpace);
            hash = Mix(Mix(hash, (uint)document.width), (uint)document.height);
            hash = RenderFingerprint.Float(hash, document.GetPixelScale());
            ulong backdrop = 0;
            bool visible = false;
            for (int i = layers.Count - 1; i > index; i--)
            {
                Layer layer = layers[i];
                if (layer == null) break;
                // Even a hidden clipping row isolates a pass-through base.
                if (!layer.enabled || layer.opacity <= 0)
                    hash = Mix(hash, layer.clippingMask ? 1UL : 0UL);
                else
                {
                    ulong stamp = PaintLayerStamp(layer);
                    if (stamp == 0 || timeDependents.Contains(layer)) break;
                    hash = Mix(hash, stamp);
                    visible = true;
                }
                if (visible && layers[i - 1]?.clippingMask != true)
                {
                    backdrop = hash == 0 ? 1 : hash;
                    lastIndex = i - 1;
                }
            }
            return backdrop;
        }

        // Keep the common paint stack free of full layer serialization.
        private ulong PaintLayerStamp(Layer layer)
        {
            if (layer.HasEnabledFx || layer.clippingMask) return Stamp(layer);
            ulong hash = layer.transformCache.version;
            if (layer.Behaviour is DrawingLayerBehaviour drawing)
            {
                if (drawing == liveDrawing || drawing.HasBufferedStroke) return 0;
                hash = Mix(MixTexture(hash, layer.SamplingSource), drawing.PaintSurfaceRevision);
            }
            else if (layer.Behaviour is not ColorFillLayerBehaviour) return Stamp(layer);
            return LayerInputSettings(layer, hash);
        }

        private ulong BelowStamp(Layer consumer, bool inheritBackdrop = false)
        {
            ulong hash = 14695981039346656037UL;
            if (inheritBackdrop)
            {
                foreach (var belowLayer in document.CompositeBackdropLayers(consumer))
                {
                    ulong dependency = DependencyStamp(consumer, belowLayer, "Shader backdrop input");
                    if (dependency == 0) return 0;
                    hash = Mix(hash, dependency);
                }
                return hash == 0 ? 1 : hash;
            }
            if (!document.TryFindLayer(consumer, out var below, out int index)) return 0;
            for (int i = index + 1; i < below.Count; i++)
            {
                if (below[i]?.enabled != true || below[i].Behaviour is PendingLayerBehaviour) continue;
                ulong dependency = DependencyStamp(consumer, below[i], "all-below input");
                if (dependency == 0) return 0;
                hash = Mix(hash, dependency);
            }
            return hash == 0 ? 1 : hash;
        }

        private static bool CanCacheFx(ShaderFX fx) =>
            !fx.Active || !fx.UsesUnityTimeInputs && !fx.LastCompileFailed;

        internal ulong Stamp(Layer layer)
        {
            if (layer == null) return 1;
            if (distanceInputs && layer.Behaviour == null) return 0;
            if (stamps.TryGetValue(layer, out ulong ready)) return ready;
            // A failed draft may retain a compiled program whose inputs are no longer
            // present in the editable graph. Do not reuse a stamp for that fallback.
            if (distanceInputs) layer.PrepareShaderPrograms(document);
            if (layer.Behaviour is ShaderLayerBehaviour shaderLayer &&
                (shaderLayer.HasCompileError || !snapshotShaders && shaderLayer.UsesUnityTimeInputs))
                return stamps[layer] = 0;
            // Live stroke pixels change every input batch. Avoid serializing/hashing
            // their entire Drawing state and retaining a single-frame FX cache.
            if (!distanceInputs && layer.Behaviour is DrawingLayerBehaviour live &&
                (live == liveDrawing || live.HasBufferedStroke)) return stamps[layer] = 0;
            if (!visiting.Add(layer)) return 0;
            try
            {
                // Unity time inputs bypass reusable caching.
                // Thumbnail snapshots may explicitly capture their current result.
                if (!snapshotShaders && layer.fx != null)
                    foreach (var fxEntry in layer.fx)
                        if (fxEntry != null && !CanCacheFx(fxEntry))
                            return stamps[layer] = 0;
                ulong dependencies = 14695981039346656037UL;
                if (layer?.AsGroup() is Layer group && group.layers != null)
                    foreach (Layer child in group.layers)
                    {
                        if (child?.enabled != true || child.Behaviour is PendingLayerBehaviour) continue;
                        ulong dependency = DependencyStamp(layer, child, "group child");
                        if (dependency == 0) return stamps[layer] = 0;
                        dependencies = Mix(dependencies, dependency);
                    }
                if (layer?.Behaviour is TargetedLayerBehaviour effect)
                {
                    ulong dependency = InputStamp(effect);
                    if (dependency == 0) return stamps[layer] = 0;
                    dependencies = Mix(dependencies, dependency);
                }
                if (layer.clippingMask)
                {
                    ulong dependency = DependencyStamp(layer, document.GetClippingBase(layer), "clipping base");
                    if (dependency == 0) return stamps[layer] = 0;
                    dependencies = Mix(dependencies, dependency);
                }
                ulong hash = Mix(Mix(14695981039346656037UL, layer.transformCache?.version ?? 0), dependencies);
                if (layer.UsesTime) hash = RenderFingerprint.Float(hash, evaluationContext.Time);
                if (layer.UsesInstanceIndex) hash = Mix(hash, evaluationContext.InstanceIndex);
                if (layer.HasFeedback) hash = Mix(hash, document.FeedbackRevision);
                if (layer.UsesLighting) hash = Mix(hash, document.LightingFingerprint);
                if (distanceInputs) hash = LayerInputSettings(layer, hash);
                else
                {
                    string settings = CachedLayerSettings(layer);
                    WhimTexProfiler.ObserveSettings(document, layer, settings);
                    foreach (char c in settings) hash = Mix(hash, c);
                }
                if (layer.Behaviour is TextLayerBehaviour text)
                {
                    hash = Mix(hash, unchecked((uint)SystemFontCatalog.Revision));
                    hash = Mix(hash, text.FontAvailable ? 1UL : 0UL);
                }
                if (layer.Behaviour is ShaderLayerBehaviour shader)
                {
                    hash = Mix(hash, shader.RuntimeRevision);
                    if (shader.inputMode == ShaderLayerInputMode.Texture && shader.inputTexture != null)
                        hash = MixTexture(hash, shader.inputTexture);
                    else if (shader.inputMode == ShaderLayerInputMode.Layer || shader.inputMode == ShaderLayerInputMode.CompositeBelow)
                    {
                        ulong dependency = shader.inputMode == ShaderLayerInputMode.Layer
                            ? DependencyStamp(layer, document.FindLayer(shader.inputLayerId), "Shader input") : BelowStamp(layer, inheritBackdrop: true);
                        if (dependency == 0) return stamps[layer] = 0;
                        hash = Mix(hash, dependency);
                    }
                    foreach (var parameter in ShaderProgramStorage.ActiveTextureParameters(shader))
                    {
                        if (parameter.type == ShaderParameterType.Texture2DArray)
                            hash = MixTexture(hash, parameter.textureArrayValue);
                        else if (parameter.type == ShaderParameterType.Texture3D)
                            hash = MixTexture(hash, parameter.texture3DValue);
                        else if (parameter.textureSource == ShaderTextureSource.Texture && parameter.textureValue != null)
                            hash = MixTexture(hash, parameter.textureValue);
                        else if (parameter.textureSource == ShaderTextureSource.Layer && !string.IsNullOrEmpty(parameter.textureLayerId))
                        {
                            ulong dependency = DependencyStamp(layer, document.FindLayer(parameter.textureLayerId), "Shader texture input");
                            if (dependency == 0) return stamps[layer] = 0;
                            hash = Mix(hash, dependency);
                        }
                    }
                }
                if (layer.fx != null)
                    foreach (var fxEntry in layer.fx)
                    {
                        if (fxEntry == null || distanceInputs && !fxEntry.Active) continue;
                        hash = Mix(hash, unchecked((ulong)UnityEditor.EditorUtility.GetDirtyCount(fxEntry)));
                        if (fxEntry is ShaderFX shaderFX)
                        {
                            hash = Mix(hash, shaderFX.RenderCacheStamp());
                            foreach (var parameter in ShaderProgramStorage.StoredTextureParameters(shaderFX.Program))
                            {
                                if (parameter?.textureValue != null) hash = MixTexture(hash, parameter.textureValue);
                                if (parameter?.textureArrayValue != null) hash = MixTexture(hash, parameter.textureArrayValue);
                                if (parameter?.texture3DValue != null) hash = MixTexture(hash, parameter.texture3DValue);
                            }
                            foreach (var parameter in shaderFX.TextureLayerParameters())
                            {
                                ulong dependency = DependencyStamp(layer, document.FindLayer(parameter.textureLayerId), "FX texture input");
                                if (dependency == 0) return stamps[layer] = 0;
                                hash = Mix(hash, dependency);
                            }
                        }
                    }
                Texture texture = layer.SamplingSource;
                if (layer.Behaviour is FileLayerBehaviour file && !file.HasExternalSource)
                    texture = document.ResolveOriginalFileTexture(file.sourceTexture);
                bool paintSource = layer.Behaviour is DrawingLayerBehaviour sourceDrawing && sourceDrawing.HasPaintSurface;
                if (texture != null)
                {
                    hash = Mix(hash, unchecked((ulong)texture.GetHashCode()));
                    // CPU Undo/storage pages catch up asynchronously. Rendering already reads
                    // the completed Half surface, whose revision tracks actual image changes.
                    if (!paintSource) hash = Mix(hash, texture.updateCount);
                    hash = Mix(hash, (ulong)texture.width);
                    hash = Mix(hash, (ulong)texture.height);
                    hash = Mix(hash, (ulong)texture.graphicsFormat);
                    if (!paintSource) hash = Mix(hash, unchecked((ulong)UnityEditor.EditorUtility.GetDirtyCount(texture)));
                    hash = Mix(hash, (ulong)texture.filterMode);
                    hash = Mix(hash, (ulong)texture.wrapModeU);
                    hash = Mix(hash, (ulong)texture.wrapModeV);
                }
                if (layer.Behaviour is DrawingLayerBehaviour drawing)
                    hash = Mix(Mix(hash, drawing == revisionSource ? priorRevision : drawing.PaintSurfaceRevision), drawing.PaintGpuRecoveryVersion);
                return stamps[layer] = hash == 0 ? 1 : hash;
            }
            finally { visiting.Remove(layer); }
        }

        // The hierarchy revision already covers Transform and its parents. Children,
        // clipping, texture inputs and FX are traversed separately by Stamp.
        private static ulong LayerInputSettings(Layer layer, ulong hash)
        {
            foreach (char c in layer.Id ?? layer.BehaviourId ?? string.Empty) hash = Mix(hash, c);
            hash = RenderFingerprint.Float(hash, layer.opacity);
            hash = Mix(hash, (ulong)layer.blendMode);
            hash = Mix(hash, (ulong)layer.blendRange);
            hash = Mix(hash, (ulong)layer.colorRange);
            hash = Mix(hash, (ulong)layer.filterMode);
            hash = Mix(hash, (ulong)layer.compositing);
            hash = Mix(hash, layer.groupFxInLayerSpace ? 1UL : 0UL);
            hash = Mix(hash, (ulong)layer.booleanOperation);
            hash = Mix(hash, layer.enabled ? 1UL : 0UL);
            hash = Mix(hash, layer.clippingMask ? 1UL : 0UL);
            hash = Mix(hash, (uint)layer.sourceCanvasSize.x);
            hash = Mix(hash, (uint)layer.sourceCanvasSize.y);
            hash = RenderFingerprint.Float(hash, layer.sourcePixelScale);
            hash = RenderFingerprint.Float(hash, layer.sourceCanvasScale.x);
            hash = RenderFingerprint.Float(hash, layer.sourceCanvasScale.y);
            for (int i = 0; i < 4; i++) hash = Mix(hash, (ulong)layer.channelMapping[i]);
            if (layer.Behaviour is DrawingLayerBehaviour drawing) return drawing.StampDrawingInput(hash);
            string settings = RenderFingerprint.BehaviourSettings(layer.Behaviour);
            foreach (char c in settings) hash = Mix(hash, c);
            return hash;
        }

        // The raw quilting result does not depend on downstream Poisson, FX, transforms,
        // opacity or channelMapping. Input dependency stamps still cover all upstream changes.
        internal ulong QuiltingStamp(MakeSeamlessLayerBehaviour layer, WhimTexDocument owner)
        {
            // Direct thumbnail/export callers may not have begun a cache frame.
            if(!ReferenceEquals(document,owner)) return 0;
            ulong hash=InputStamp(layer);
            if(hash==0) return 0;
            hash=Mix(hash,(ulong)layer.quiltingEdges);
            hash=Mix(hash,unchecked((uint)layer.quiltingWidth.GetHashCode()));
            hash=Mix(hash,unchecked((uint)layer.quiltingAlongSearch.GetHashCode()));
            hash=Mix(hash,unchecked((uint)layer.quiltingFeather.GetHashCode()));
            hash=Mix(hash,layer.quiltingContrastCompensation?1UL:0UL);
            hash=Mix(hash,unchecked((uint)layer.quiltingContrast.GetHashCode()));
            hash=Mix(hash,(ulong)layer.quiltingQuality);
            hash=Mix(hash,unchecked((uint)layer.quiltingSeed));
            hash=Mix(hash,(ulong)layer.quiltingChannels);
            hash=Mix(hash,(ulong)((layer.processRed?1:0)|(layer.processGreen?2:0)|(layer.processBlue?4:0)|(layer.processAlpha?8:0)));
            return hash==0 ? 1 : hash;
        }

        private static ulong Mix(ulong hash, ulong value) => unchecked((hash ^ value) * 1099511628211UL);

        private ulong DependencyStamp(Layer consumer, Layer input, string relation)
        {
            ulong stamp = Stamp(input);
            if (input != null && timeDependents.Contains(input)) timeDependents.Add(consumer);
            WhimTexProfiler.DependencyCause(document, consumer, input, relation);
            return stamp;
        }

        internal bool DependsOnTime(WhimTexDocument owner, Layer layer)
        {
            if (document != owner || layer == null) return true;
            return Stamp(layer) == 0 ? HasTimeDependencies : timeDependents.Contains(layer);
        }

        private static ulong MixTexture(ulong hash, Texture texture)
        {
            if (texture == null) return Mix(hash, 0);
            hash = Mix(hash, unchecked((ulong)texture.GetHashCode()));
            hash = Mix(hash, texture.updateCount);
            hash = Mix(hash, (ulong)texture.width);
            hash = Mix(hash, (ulong)texture.height);
            hash = Mix(hash, (ulong)texture.graphicsFormat);
            hash = Mix(hash, unchecked((ulong)UnityEditor.EditorUtility.GetDirtyCount(texture)));
            hash = Mix(hash, (ulong)texture.filterMode);
            hash = Mix(hash, (ulong)texture.wrapModeU);
            hash = Mix(hash, (ulong)texture.wrapModeV);
            return hash;
        }

        internal bool TryGet(string key, ulong stamp, int width, int height, float scale, bool interactive,
            bool requireColor, out RenderTexture pixels, out RenderTexture errors, out bool alphaOnly)
        {
            pixels = errors = null; alphaOnly = false;
            string miss = !entries.TryGetValue(key, out Entry entry) ? "miss:not_retained" :
                entry.stamp != stamp ? "miss:content_or_settings" : entry.approximate && !interactive ? "miss:quality" :
                entry.scale != scale ? "miss:scale" : entry.pixels == null || !entry.pixels.IsCreated() ||
                !ReferenceEquals(entry.errors, null) && (entry.errors == null || !entry.errors.IsCreated()) ? "miss:resource_lost" :
                entry.pixels.width != width || entry.pixels.height != height ? "miss:dimensions" :
                requireColor && entry.alphaOnly ? "miss:color_required" : null;
            if (miss != null)
            {
                WhimTexProfiler.Event("effect.cache", "cache", miss);
                ProfileCacheReason(key, miss);
                Misses++; return false;
            }
            if (entry.approximate) MarkApproximation();
            entry.used = ++clock;
            pixels = entry.pixels; errors = entry.errors; alphaOnly = entry.alphaOnly;
            Hits++;
            WhimTexProfiler.Event("effect.cache", "cache", "hit", entry.bytes);
            return true;
        }

        // The root starts with empty diagnostics, so all approximations so far belong to this snapshot.
        internal void StorePaintBackdrop(string key, ulong stamp, float scale, RenderTexture pixels, RenderTexture errors)
        {
            if (pixels.format != RenderTextureFormat.ARGBHalf || errors.format != RenderTextureFormat.ARGB32) return;
            using var profile = WhimTexProfiler.Measure("cache.store");
            if (entries.TryGetValue(key, out var old)) Remove(old);
            var entry = new Entry { key = key, stamp = stamp, scale = scale, temporary = true, approximate = NeedsRefinement,
                bytes = (long)pixels.width * pixels.height * BackdropBytesPerPixel, used = ++clock };
            TrimToBudget(entry.bytes);
            try
            {
                entry.pixels = ProfiledRenderTexture.GetTemporary(pixels.descriptor);
                entry.errors = ProfiledRenderTexture.GetTemporary(errors.descriptor);
                Graphics.CopyTexture(pixels, entry.pixels);
                Graphics.CopyTexture(errors, entry.errors);
                entries.Add(key, entry);
                Bytes += entry.bytes;
                WhimTexProfiler.Event("effect.cache", "cache", "stored", entry.bytes);
            }
            catch { Destroy(entry); throw; }
        }

        internal void Store(string key, ulong stamp, float scale, bool approximate, bool alphaOnly,
            RenderTexture pixels, RenderTexture errors)
            => StoreCore(key,stamp,scale,approximate,alphaOnly,pixels,errors,false);

        internal void StoreFullPrecision(string key, ulong stamp, float scale, bool approximate, RenderTexture pixels)
            => StoreCore(key,stamp,scale,approximate,false,pixels,null,true);

        private void StoreCore(string key, ulong stamp, float scale, bool approximate, bool alphaOnly,
            RenderTexture pixels, RenderTexture errors, bool fullPrecision)
        {
            if (pixels == null || stamp == 0) return;
            using var profile = WhimTexProfiler.Measure("cache.store");
            if (entries.TryGetValue(key, out Entry old)) Remove(old);
            RenderTextureFormat format = fullPrecision ? RenderTextureFormat.ARGBFloat : alphaOnly && SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.RFloat)
                ? RenderTextureFormat.RFloat : RenderTextureFormat.ARGBHalf;
            RenderTextureFormat errorFormat = SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.R8)
                ? RenderTextureFormat.R8 : RenderTextureFormat.ARGB32;
            long area = (long)pixels.width * pixels.height;
            long size = area * (format == RenderTextureFormat.ARGBFloat ? 16 : format == RenderTextureFormat.RFloat ? 4 : 8) +
                (errors == null ? 0 : area * (errorFormat == RenderTextureFormat.R8 ? 1 : 4));
            if (size > BudgetBytes) { WhimTexProfiler.Event("effect.cache", "cache", "bypass:budget", size); return; }
            TrimToBudget(size);
            var entry = new Entry { key = key, stamp = stamp, scale = scale, approximate = approximate,
                alphaOnly = alphaOnly, bytes = size, used = ++clock };
            RenderTexture previous = RenderTexture.active;
            bool srgb = GL.sRGBWrite;
            try
            {
                GL.sRGBWrite = false;
                entry.pixels = Allocate(pixels.width, pixels.height, format);
                entry.pixels.filterMode = pixels.filterMode;
                if (alphaOnly) Graphics.Blit(pixels, entry.pixels, WhimTexMaterials.EffectCache, 0);
                else Graphics.Blit(pixels, entry.pixels);
                if (errors != null)
                {
                    entry.errors = Allocate(pixels.width, pixels.height, errorFormat);
                    entry.errors.filterMode = FilterMode.Point;
                    Graphics.Blit(errors, entry.errors);
                }
                entries.Add(key, entry);
                Bytes += size;
                WhimTexProfiler.Event("effect.cache", "cache", "stored", size);
                WhimTexProfiler.Event("effect.cache.bytes", "counter", value: Bytes);
            }
            catch { Destroy(entry); throw; }
            finally { GL.sRGBWrite = srgb; RenderTexture.active = previous; }
        }

        private string CachedLayerSettings(Layer layer)
        {
            string json = JsonUtility.ToJson(layer);
            if (!RenderFingerprint.ContainsShaderGraph(layer))
            {
                normalizedSettings.Remove(layer);
                return json;
            }
            if (!normalizedSettings.TryGetValue(layer, out var cached))
                normalizedSettings.Add(layer, cached = new SettingsEntry());
            cached.usedFrame = frame;
            // Compare content, not string identity: ToJson returns a fresh string.
            if (string.Equals(cached.source, json, StringComparison.Ordinal)) return cached.normalized;
            string normalized = RenderFingerprint.NormalizeLayerSettings(layer, json);
            cached.source = json;
            cached.normalized = normalized;
            return normalized;
        }

        private void TrimToBudget(long additionalBytes)
        {
            while (Bytes + additionalBytes > Math.Max(0, BudgetBytes) && entries.Count > 0)
            {
                Entry oldest = null;
                foreach (Entry candidate in entries.Values)
                    if (oldest == null || candidate.used < oldest.used) oldest = candidate;
                Remove(oldest, "budget");
            }
        }

        private static RenderTexture Allocate(int width, int height, RenderTextureFormat format)
        {
            var texture = new RenderTexture(width, height, 0, format, RenderTextureReadWrite.Linear)
            { hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            if (!texture.Create()) { UnityEngine.Object.DestroyImmediate(texture); throw new InvalidOperationException("Cannot allocate effect cache texture."); }
            WhimTexProfiler.TrackTexture(texture, "effect cache");
            return texture;
        }

        private void Remove(Entry entry, string reason = "replaced")
        {
            ProfileCacheReason(entry.key, reason, "cache.release");
            WhimTexProfiler.Event("effect.cache.release", "cache", reason, entry.bytes);
            entries.Remove(entry.key); Bytes -= entry.bytes; Destroy(entry);
        }
        private static void Destroy(Entry entry)
        {
            if (entry.temporary)
            {
                if (entry.pixels != null) ProfiledRenderTexture.ReleaseTemporary(entry.pixels);
                if (entry.errors != null) ProfiledRenderTexture.ReleaseTemporary(entry.errors);
                return;
            }
            WhimTexProfiler.ReleaseTexture(entry.pixels);
            WhimTexProfiler.ReleaseTexture(entry.errors);
            if (entry.pixels != null) UnityEngine.Object.DestroyImmediate(entry.pixels);
            if (entry.errors != null) UnityEngine.Object.DestroyImmediate(entry.errors);
        }
        public void Dispose()
        {
            if (entries.Count > 0)
                WhimTexProfiler.Reason("cache.invalidate", "cache.disposed", document, count: entries.Count);
            foreach (Entry entry in entries.Values) Destroy(entry);
            entries.Clear(); stamps.Clear(); visiting.Clear(); colorSources.Clear(); timeDependents.Clear(); requiredEntries.Clear(); unused.Clear();
            normalizedSettings.Clear(); unusedSettings.Clear();
            Bytes = 0; document = null; liveDrawing = null;
        }

        private void ProfileCacheReason(string key, string reason, string phase = "cache.miss")
        {
            if (!WhimTexProfiler.Recording) return;
            int separator = key.IndexOf('/');
            Layer layer = document?.FindLayer(separator < 0 ? key : key.Substring(0, separator));
            WhimTexProfiler.Reason(phase, reason, document, layer, key);
        }
    }
}
