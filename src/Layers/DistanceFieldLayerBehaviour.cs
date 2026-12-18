using System;
using System.Collections.Generic;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Pool;

namespace DCFApixels.WhimTex
{
    // Source-space lookup for SdfGradient. One header per 8x8 tile points to
    // at most four pairs of (vertex, reach, orientation) and incident normals.
    internal sealed class SharpJoinMap
    {
        readonly List<float4> records = new List<float4>();
        readonly int limit;
        internal bool Full => records.Count >= limit;
        internal int Bytes => records.Capacity * 16;
        internal SharpJoinMap(int width, int height) => limit = 128 + width * height / 16;
        internal void Add(float2 vertex, float reach, float orientation, float4 normals)
        {
            records.Add(new float4(vertex, reach, orientation));
            records.Add(normals);
        }

        internal Texture2D Upload(int width, int height, float2 origin)
        {
            if (records.Count == 0 || Full || !SystemInfo.SupportsTextureFormat(TextureFormat.RGBAFloat)) return null;
            int columns = (width + 7) / 8, rows = (height + 7) / 8;
            int first = columns * rows, count = first + records.Count;
            int stride = math.min(count, math.max(256, (int)math.ceil(math.sqrt(count))));
            int lines = (count + stride - 1) / stride;
            if (lines > SystemInfo.maxTextureSize) return null;
            var atlas = new Texture2D(stride, lines, TextureFormat.RGBAFloat, false, true)
                { hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            try
            {
                var data = atlas.GetRawTextureData<float4>().AsSpan();
                data.Clear();
                for (int i = 0; i < records.Count; i += 2)
                {
                    float4 v = records[i];
                    v.xy += origin;
                    int2 lo = math.max(0, (int2)math.floor((v.xy - v.z) / 8));
                    int2 hi = math.min(new int2(columns - 1, rows - 1), (int2)math.floor((v.xy + v.z) / 8));
                    data[first + i] = v;
                    data[first + i + 1] = records[i + 1];
                    for (int y = lo.y; y <= hi.y; y++)
                    for (int x = lo.x; x <= hi.x; x++)
                    {
                        ref var tile = ref data[y * columns + x];
                        if (tile.x < 0) continue;
                        if (tile.w != 0) { tile = new float4(-1); continue; } // Ambiguous, keep scalar.
                        tile = new float4(first + i, tile.xyz);
                    }
                }
                atlas.Apply(false, true);
                WhimTexProfiler.TrackTexture(atlas, "sharp joins");
                return atlas;
            }
            catch { DistanceFieldLayerBehaviour.DestroyField(atlas); throw; }
        }
    }

    internal readonly struct DistanceFieldSpec
    {
        internal readonly DistanceMetric metric;
        internal readonly int channel;
        internal readonly byte threshold;
        internal readonly Vector2 offset;
        internal readonly SDFLayerBehaviour.SourceEdges edges;
        internal readonly SharpDistanceMode sharp;
        internal readonly float miter, merge;
        internal readonly bool multi;

        internal DistanceFieldSpec(DistanceMetric metric, int channel, byte threshold, Vector2 offset,
            SDFLayerBehaviour.SourceEdges edges, SharpDistanceMode sharp, float miter, float merge, bool multi)
        {
            this.metric = metric; this.channel = channel; this.threshold = threshold;
            this.offset = offset; this.edges = edges; this.sharp = sharp;
            this.miter = miter; this.merge = merge; this.multi = multi;
        }

        internal ulong Stamp(ulong source, int w, int h)
        {
            if (source == 0) return 0;
            ulong key = RenderFingerprint.Mix(source, (uint)w);
            key = RenderFingerprint.Mix(key, (uint)h);
            key = RenderFingerprint.Mix(key, (uint)metric);
            key = RenderFingerprint.Mix(key, (uint)channel);
            key = RenderFingerprint.Mix(key, threshold);
            key = RenderFingerprint.Mix(key, (uint)edges);
            key = RenderFingerprint.Float(RenderFingerprint.Float(key, offset.x), offset.y);
            if (metric == DistanceMetric.Sharp || metric == DistanceMetric.MTSDF)
            {
                key = RenderFingerprint.Mix(key, (uint)sharp);
                key = RenderFingerprint.Float(key, miter);
                key = RenderFingerprint.Float(key, merge);
            }
            return key;
        }
    }

    [Serializable]
    public abstract class DistanceFieldLayerBehaviour : TargetedLayerBehaviour
    {
        // One budget for all resident canonical fields, including documents shown in multiple windows.
        const long FieldBudget = 256L * 1024 * 1024;
        static readonly LinkedList<DistanceFieldLayerBehaviour> resident = new LinkedList<DistanceFieldLayerBehaviour>();
        static long residentBytes;
        [NonSerialized] LinkedListNode<DistanceFieldLayerBehaviour> entry;
        [NonSerialized] WhimTexDocument residentDocument;
        [NonSerialized] Texture2D field;
        [NonSerialized] Texture2D sharpAtlas;
        [NonSerialized] internal RoundPaintField paintField;
        [NonSerialized] NativeArray<byte> sourceSamples;
        [NonSerialized] ArtisticDistanceField.ContourCache contours;
        [NonSerialized] DistanceFieldSpec sampleSpec;
        [NonSerialized] ulong version;
        [NonSerialized] long bytes;
        [NonSerialized] internal ReconstructedDistanceCache reconstructedCache;
        [NonSerialized] Material material;

        internal abstract DistanceFieldSpec Describe(float unit);
        internal abstract void ConfigurePresentation(Material shader, int width, int height, float unit);
        internal abstract string TimingName { get; }

        internal Texture2D FindField(ulong key)
        {
            if (entry == null || key == 0 || key != version || field == null) return null;
            resident.Remove(entry); resident.AddLast(entry);
            return field;
        }

        internal void ForgetField()
        {
            contours = null;
            if (sourceSamples.IsCreated)
            {
                sourceSamples.Dispose(); sourceSamples = default;
                WhimTexProfiler.NativeCacheBytes(this, 0);
            }
            paintField?.Dispose(); paintField = null;
            ReleaseTexture();
        }

        void ReleaseTexture()
        {
            if (entry != null) { resident.Remove(entry); entry = null; residentBytes -= bytes; }
            DestroyField(field); field = null; bytes = 0; version = 0; residentDocument = null;
            DestroyField(sharpAtlas); sharpAtlas = null;
        }

        // A source revision can change without affecting the channel the contour uses.
        // Compare post-FX samples exactly, including coverage below the threshold.
        internal Texture2D PrepareSharpSource(NativeArray<Color32> pixels, int w, int h, DistanceFieldSpec spec)
        {
            // This job indexes the source before the solver's normal validation.
            if ((uint)spec.channel > 4) throw new ArgumentOutOfRangeException(nameof(spec.channel));
            bool compare = entry != null && field != null && field.width == w && field.height == h &&
                sourceSamples.IsCreated && sampleSpec.metric == spec.metric && sampleSpec.channel == spec.channel &&
                sampleSpec.threshold == spec.threshold && sampleSpec.offset.Equals(spec.offset) && sampleSpec.edges == spec.edges &&
                sampleSpec.sharp == spec.sharp && sampleSpec.miter == spec.miter && sampleSpec.merge == spec.merge;
            if (!compare)
            {
                ForgetField();
                int size = pixels.Length * (spec.channel == 4 ? 4 : 1);
                long total = size + (long)pixels.Length * (spec.multi ? 16 : 4);
                if (total > FieldBudget) return null;
                MakeRoom(total);
                sourceSamples = new NativeArray<byte>(size, Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
                WhimTexProfiler.NativeCacheBytes(this, size);
                sampleSpec = spec;
            }
            using var changed = new NativeArray<int2>(1, Allocator.TempJob);
            new ChannelJob { input = pixels, samples = sourceSamples, channel = spec.channel, compare = compare, changed = changed }.Run();
            if (changed[0].x > changed[0].y) return field;
            contours ??= new ArtisticDistanceField.ContourCache();
            contours.Begin(changed[0] / w);
            if (compare) ReleaseTexture();
            return null;
        }

        [BurstCompile(FloatMode = FloatMode.Strict)]
        struct ChannelJob : IJob
        {
            [ReadOnly] public NativeArray<Color32> input;
            public NativeArray<byte> samples;
            [WriteOnly] public NativeArray<int2> changed;
            public int channel;
            public bool compare;
            public void Execute()
            {
                int first = compare ? input.Length : 0, last = compare ? -1 : input.Length - 1;
                if (channel == 4)
                {
                    var values = samples.Reinterpret<float>(1);
                    for (int i = 0; i < input.Length; i++)
                    {
                        float value = DistanceFieldSource.Value(input[i], 4);
                        if (compare && values[i] == value) continue;
                        first = math.min(first, i); last = i;
                        values[i] = value;
                    }
                }
                else
                {
                    var pixels = input.Reinterpret<byte>(4);
                    int component = channel == 0 ? 3 : channel - 1;
                    for (int i = 0; i < input.Length; i++)
                    {
                        byte value = pixels[4 * i + component];
                        if (compare && samples[i] == value) continue;
                        first = math.min(first, i); last = i;
                        samples[i] = value;
                    }
                }
                changed[0] = new int2(first, last);
            }
        }

        internal Texture2D PatchField(NativeArray<Color32> pixels, RectInt read, RectInt write,
            DistanceFieldSpec spec, int radius, ulong key)
        {
            paintField.Apply(field, pixels, read, write, spec, radius);
            version = key;
            return field;
        }

        internal bool RetainField(WhimTexDocument document, Texture2D texture, ulong key, bool multi)
        {
            if (entry != null && ReferenceEquals(texture, field))
            {
                version = key;
                resident.Remove(entry); resident.AddLast(entry);
                return true;
            }
            long size = (long)texture.width * texture.height * (multi ? 16 : 4) + sourceSamples.Length;
            if (sharpAtlas != null) size += (long)sharpAtlas.width * sharpAtlas.height * 16;
            if (key == 0 || size > FieldBudget) return false;
            if (contours != null)
            {
                if (size + contours.Bytes > FieldBudget) contours = null;
                else size += contours.Bytes;
            }
            MakeRoom(size);
            entry = resident.AddLast(this); residentDocument = document;
            version = key; field = texture; bytes = size; residentBytes += size;
            return true;
        }

        // Undo can replace a SerializeReference instance without detaching it, even when its ID survives.
        internal static void Prune(WhimTexDocument document, bool closing = false)
        {
            if (resident.Count == 0) return;
            using var pooled = HashSetPool<DistanceFieldLayerBehaviour>.Get(out var removed);
            foreach (var layer in resident)
                if (ReferenceEquals(layer.residentDocument, document)) removed.Add(layer);
            if (!closing && removed.Count != 0) Keep(document.layers);
            foreach (var orphan in removed) orphan.ReleaseTransientResources();

            void Keep(List<Layer> layers)
            {
                if (layers == null) return;
                foreach (var layer in layers)
                {
                    if (layer?.BehaviourWithoutBinding is DistanceFieldLayerBehaviour distance) removed.Remove(distance);
                    if (removed.Count == 0) return;
                    if (layer?.children != null) Keep(layer.children);
                }
            }
        }

        private static void MakeRoom(long size)
        {
            while (resident.Count > 0 && residentBytes + size > FieldBudget) resident.First.Value.ForgetField();
        }

        internal static void DestroyField(Texture2D texture)
        {
            if (texture == null) return;
            WhimTexProfiler.ReleaseTexture(texture);
            UnityEngine.Object.DestroyImmediate(texture);
        }

        internal Texture2D BuildField(NativeArray<Color32> pixels, int width, int height, DistanceFieldSpec spec, bool direct)
            => BuildTextures(pixels, width, height, spec, direct, out sharpAtlas);

        Texture2D BuildTextures(NativeArray<Color32> pixels, int width, int height, DistanceFieldSpec spec, bool direct, out Texture2D joins)
        {
            joins = null;
            if (direct && ReconstructedDistanceCache.Supports(spec.metric)) reconstructedCache ??= new ReconstructedDistanceCache();
            else ReleaseDistancePreparation();
            if (!direct) MakeRoom((long)width * height * (spec.multi ? 16 : 4));
            var texture = new Texture2D(width, height, spec.multi ? TextureFormat.RGBAFloat : TextureFormat.RFloat, false, true)
                { hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            try
            {
                // Solve into the upload texture's own CPU storage. Apply drops that copy immediately afterwards.
                using var scalarScratch = spec.multi ? new NativeArray<float>(pixels.Length, Allocator.TempJob, NativeArrayOptions.UninitializedMemory) : default;
                var scalar = spec.multi ? scalarScratch : texture.GetRawTextureData<float>();
                var channels = spec.multi ? texture.GetRawTextureData<float4>() : default;
                joins = SDFLayerBehaviour.ComputeCachedSourceFieldCore(pixels, scalar, width, height, spec.threshold, spec.channel,
                    spec.metric, spec.offset, spec.edges, spec.miter, channels, spec.merge, reconstructedCache, spec.sharp, true,
                    direct ? null : contours);
                if (!direct) paintField?.Initialize(scalar, pixels, spec.channel);
                using (DistanceFieldTiming.Measure("output.upload")) texture.Apply(false, true);
                WhimTexProfiler.TrackTexture(texture, "distance field");
                return texture;
            }
            catch { DestroyField(joins); joins = null; DestroyField(texture); throw; }
        }

        // Direct callers supply an external RT without a dependency stamp. Keep exact pixel validation on that path.
        internal override RenderTexture Render(in LayerRenderContext context)
        {
            using var timing = DistanceFieldTiming.Measure(TimingName);
            if (context.input == null) { ReleaseDistancePreparation(); return null; }
            float unit = context.pixelScale / context.scaleMultiplier;
            var spec = Describe(unit);
            SDFLayerBehaviour.ValidateSourceFieldSize(context.width, context.height, spec.metric, spec.offset, spec.edges);
            Texture2D input = null, built = null, joins = null;
            try
            {
                using (DistanceFieldTiming.Measure("input.readback"))
                    input = WhimTexDocument.CopyToTexture2D(context.input, uploadToGpu: false);
                built = BuildTextures(input.GetRawTextureData<Color32>(), context.width, context.height, spec, true, out joins);
                return PresentTextures(built, context, unit, joins);
            }
            finally { DestroyField(input); DestroyField(built); DestroyField(joins); }
        }

        internal RenderTexture Present(Texture2D source, in LayerRenderContext context, float unit)
            => PresentTextures(source, context, unit, sharpAtlas);

        RenderTexture PresentTextures(Texture2D source, in LayerRenderContext context, float unit, Texture2D joins)
        {
            using var submit = DistanceFieldTiming.Measure("output.submit");
            if (material == null)
            {
                var shader = Shader.Find("Hidden/WhimTex/SdfGradient");
                if (shader == null || !shader.isSupported) throw new InvalidOperationException("Distance field output shader unavailable.");
                material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
                if (this is OutlineLayerBehaviour) material.EnableKeyword("WHIMTEX_OUTLINE");
            }
            ConfigurePresentation(material, source.width, source.height, unit);
            if (joins != null)
            {
                var spec = Describe(unit);
                var offset = SDFLayerBehaviour.NormalizeOffset(spec.offset, source.width, source.height, spec.edges);
                material.EnableKeyword("WHIMTEX_SHARP_JOINS");
                material.SetTexture("_SharpJoins", joins);
                material.SetVector("_SharpSource", new Vector4(offset.x, offset.y, (float)spec.edges,
                    spec.sharp == SharpDistanceMode.GuardedSharp ? spec.miter : 0));
            }
            else material.DisableKeyword("WHIMTEX_SHARP_JOINS");
            RenderTexture previous = RenderTexture.active, level = null;
            bool srgb = GL.sRGBWrite;
            try
            {
                GL.sRGBWrite = false;
                // Shade native texels before averaging: profiles, narrow outlines and MTSDF medians are nonlinear.
                bool regional = context.activeDocument.RenderingViewport;
                var region = regional ? context.activeDocument.ViewportToCanvas : ProjectiveMatrix.Identity;
                int nativeWidth = Mathf.Max(1, Mathf.RoundToInt((float)(region.m00 * source.width)));
                int nativeHeight = Mathf.Max(1, Mathf.RoundToInt((float)(region.m11 * source.height)));
                int w = Mathf.Max(context.width, (nativeWidth + 1) / 2);
                int h = Mathf.Max(context.height, (nativeHeight + 1) / 2);
                bool averageColor = this is OutlineLayerBehaviour || this is SDFLayerBehaviour sdf && sdf.encoding == SDFLayerBehaviour.OutputEncoding.Gradient;
                material.SetFloat("_AveragingColor", averageColor ? 1 : 0);
                material.SetFloat("_ShadedInput", 0);
                material.SetVector("_FieldRegion", new Vector4((float)region.m00, (float)region.m11, (float)region.m02, (float)region.m12));
                // Each step covers at most two texel widths, hence at most three intersected texels per axis.
                bool SetFootprint(int fromW, int fromH, int toW, int toH, float scaleX, float scaleY)
                {
                    bool fractional = fromW > toW && fromW != 2 * toW || fromH > toH && fromH != 2 * toH;
                    material.SetVector("_BoxSpan", fractional ? new Vector2(fromW > toW ? (float)fromW / toW : 0,
                        fromH > toH ? (float)fromH / toH : 0) : Vector2.zero);
                    material.SetVector("_ReduceUv", new Vector2(fromW > toW ? scaleX * .25f / toW : 0, fromH > toH ? scaleY * .25f / toH : 0));
                    return fractional;
                }
                SetFootprint(nativeWidth, nativeHeight, w, h, (float)region.m00, (float)region.m11);
                level = HdrUtility.Temporary(w, h, fullPrecision: true);
                Graphics.Blit(source, level, material, 0);
                while (w > context.width || h > context.height)
                {
                    int lastWidth = w, lastHeight = h;
                    w = Mathf.Max(context.width, (w + 1) / 2);
                    h = Mathf.Max(context.height, (h + 1) / 2);
                    var next = HdrUtility.Temporary(w, h, fullPrecision: true);
                    try
                    {
                        bool fractional = SetFootprint(lastWidth, lastHeight, w, h, 1, 1);
                        if (averageColor || fractional)
                        {
                            level.filterMode = FilterMode.Point;
                            material.SetFloat("_ShadedInput", 1);
                            material.SetVector("_FieldRegion", new Vector4(1, 1, 0, 0));
                            Graphics.Blit(level, next, material, 0);
                        }
                        else Graphics.Blit(level, next);
                    }
                    catch { ProfiledRenderTexture.ReleaseTemporary(next); throw; }
                    ProfiledRenderTexture.ReleaseTemporary(level); level = next;
                }
                return regional && context.applyTransform
                    ? Owner.ApplyTransformAndFx(level, context, sourceToLocal: region)
                    : ApplyTransformAndFx(level, context);
            }
            finally
            {
                RenderTexture.active = previous; GL.sRGBWrite = srgb;
                if (level != null) ProfiledRenderTexture.ReleaseTemporary(level);
            }
        }

        internal void ReleaseDistancePreparation() { reconstructedCache?.Dispose(); reconstructedCache = null; }
        internal override void ReleaseTransientResources()
        {
            ForgetField(); ReleaseDistancePreparation();
            if (material != null) UnityEngine.Object.DestroyImmediate(material);
            material = null;
            base.ReleaseTransientResources();
        }
    }
}
