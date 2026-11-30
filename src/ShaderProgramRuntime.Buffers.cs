using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DCFApixels.WhimTex
{
    internal sealed partial class ShaderProgramRuntime
    {
        sealed class BufferImage
        {
            internal ShaderGraphBufferPass pass;
            internal int property;
            internal RenderTexture texture;
            internal RenderTexture[] lightingTargets;
            internal RenderBuffer[] colors;
            internal BufferImage lightingSource, imageSource;
            internal BufferImage feedbackTarget;
            internal Material material;
            internal BufferProperty[] properties;
            internal int[] vectors;
            internal bool usesTime, usesLighting, usesInstanceIndex, usesCanvasPosition, externalCode, volatileInput;
            internal ShaderGraphBufferCache.Entry shared;
            internal ShaderGraphBufferCache.Key key;
            internal float scalar;
        }
        sealed class BufferProperty
        {
            internal int id;
            internal ShaderPropertyType type;
            internal RenderFingerprint.ObjectStamp identity;
            internal BufferImage dependency;
        }
        BufferImage[] bufferImages;
        FeedbackState feedback, stillFeedback;
        internal const int FeedbackStepsPerSecond = 30;
        private const int FeedbackStepsPerRender = 8;
        private readonly bool feedbackCompiled;
        internal bool HasFeedback => feedbackCompiled;
        internal static long FeedbackStep(double time) =>
            (long)Math.Min(long.MaxValue / 2, Math.Floor(time * FeedbackStepsPerSecond + 1e-9));

        sealed class FeedbackState : IDisposable
        {
            internal readonly Dictionary<BufferImage, FeedbackPair> pairs = new();
            internal long step = -1;
            internal ulong stamp;
            internal void SetSize(BufferImage image, int width, int height, bool doubleBuffered)
            {
                if (pairs.TryGetValue(image, out var pair) && pair.current != null && pair.current.IsCreated() &&
                    (!doubleBuffered || pair.other != null && pair.other.IsCreated()) &&
                    pair.current.width == width && pair.current.height == height) return;
                pair?.Dispose();
                pair = new FeedbackPair();
                pairs[image] = pair;
                pair.current = ShaderGraphBufferCache.CreateTexture(width, height);
                if (doubleBuffered) pair.other = ShaderGraphBufferCache.CreateTexture(width, height);
                step = -1;
            }
            public void Dispose()
            {
                foreach (var pair in pairs.Values) pair.Dispose();
                pairs.Clear();
            }
        }

        sealed class FeedbackPair : IDisposable
        {
            internal RenderTexture current, other;
            public void Dispose() { Release(current); Release(other); current = other = null; }
            static void Release(RenderTexture texture)
            {
                if (texture == null) return;
                WhimTexProfiler.ReleaseTexture(texture);
                UnityEngine.Object.DestroyImmediate(texture);
            }
        }

        internal int BufferDrawCount { get; private set; }
        internal int BufferReuseCount { get; private set; }
        static readonly int MainTextureId = Shader.PropertyToID("_MainTex");
        static readonly int ViewportId = Shader.PropertyToID("_WhimTex_Viewport");
        static readonly int BakeSizeId = Shader.PropertyToID("_GraphBakeSize");

        static RenderTexture ImageFilterTemporary(int width, int height, bool randomWrite = false)
        {
            var descriptor = new RenderTextureDescriptor(width, height, RenderTextureFormat.ARGBFloat, 0) {
                enableRandomWrite = randomWrite, sRGB = false, msaaSamples = 1 };
            var texture = ProfiledRenderTexture.GetTemporary(descriptor);
            texture.filterMode = FilterMode.Point; texture.wrapMode = TextureWrapMode.Clamp;
            return texture;
        }

        void InitializeBuffers()
        {
            bufferImages = new BufferImage[compilation.buffers.Count];
            for (int i = 0; i < bufferImages.Length; i++)
            {
                var pass = compilation.buffers[i];
                int id = Shader.PropertyToID(pass.textureName);
                bufferImages[i] = new BufferImage { pass = pass, property = id, material = bufferMaterials[i] };
            }
            foreach (var image in bufferImages)
                if (image.pass.lightingSource != null)
                    foreach (var other in bufferImages) if (ReferenceEquals(other.pass, image.pass.lightingSource)) image.lightingSource = other;
            foreach (var image in bufferImages)
                if (image.pass.imageSource != null)
                    foreach (var other in bufferImages) if (ReferenceEquals(other.pass, image.pass.imageSource)) image.imageSource = other;
            foreach (var image in bufferImages)
                if (image.pass.feedbackSeed != null)
                    foreach (var other in bufferImages) if (ReferenceEquals(other.pass, image.pass.feedbackSeed)) other.feedbackTarget = image;
            foreach (var image in bufferImages)
            {
                var properties = new List<BufferProperty>(); var ids = new HashSet<int>();
                var vectors = new HashSet<int>();
                AddProgram(image.pass.program, image.material.shader);
                if (image.lightingSource != null) AddProgram(image.lightingSource.pass.program, image.lightingSource.material.shader);
                if (image.imageSource != null) AddProgram(image.imageSource.pass.program, image.imageSource.material.shader);
                foreach (string prefix in new[] { "_UvRow", "_WhimTex_LayerToLocalRow", "_GraphCanvasRow" })
                    for (int i = 0; i < 3; i++) vectors.Add(Shader.PropertyToID(prefix + i));
                foreach (string name in new[] { "_CanvasSize", "_InputSize" }) vectors.Add(Shader.PropertyToID(name));
                image.properties = properties.ToArray(); image.vectors = new int[vectors.Count]; vectors.CopyTo(image.vectors);

                void AddProgram(ShaderGraphCompilation program, Shader producer)
                {
                    image.usesTime |= program.usesTime; image.usesLighting |= program.usesLighting;
                    image.usesInstanceIndex |= program.usesInstanceIndex; image.usesCanvasPosition |= program.usesCanvasPosition;
                    image.externalCode |= program.bufferExternalCode;
                    // Compiler-owned Sample Input emits _MainTex. External HLSL remains conservative,
                    // including includes/globals and the implicit color argument.
                    bool input = program.bufferExternalCode || program.ExecutableSource.Contains("_MainTex", StringComparison.Ordinal);
                    for (int i = 0; i < producer.GetPropertyCount(); i++)
                    {
                        int id = producer.GetPropertyNameId(i);
                        if (id == ViewportId || id == image.property ||
                            !input && (id == MainTextureId || id == ShaderTextureView.MainMapId || id == ShaderTextureView.MainSizeId) || !ids.Add(id)) continue;
                        BufferImage dependency = null;
                        foreach (var other in bufferImages) if (other.property == id) { dependency = other; break; }
                        properties.Add(new BufferProperty { id = id, type = producer.GetPropertyType(i), dependency = dependency });
                    }
                    foreach (var parameter in program.shaderParameters)
                        if (parameter.type == ShaderParameterType.Transform2D)
                            foreach (string direction in new[] { "ToLocal", "ToInput" })
                                for (int i = 0; i < 3; i++) vectors.Add(Shader.PropertyToID(parameter.InternalPrefix + direction + "Row" + i));
                }
            }
        }

        internal void Render(Texture input, RenderTexture destination, in LayerRenderContext context)
            => RenderPrepared(input, destination, context, true);

        internal void RenderPrepared(Texture input, RenderTexture destination, in LayerRenderContext context, bool drawFinal,
            ShaderProgramRuntime feedbackOwner = null)
        {
            if (drawFinal && compilation.bindingsOnly) throw new InvalidOperationException("A binding carrier cannot render a final image.");
            if (compilation.buffers.Count == 0) { if (drawFinal) Graphics.Blit(input, destination, Material, 0); return; }
            if (bufferImages == null) InitializeBuffers();
            var previous = RenderTexture.active;
            bool srgb = GL.sRGBWrite;
            Texture previousInput = Material.GetTexture(MainTextureId);
            Vector4 viewport = BufferVector(ViewportId);
            Vector4 bakeSize = BufferVector(BakeSizeId);
            Material.SetVector("_GraphLightingViewport", viewport);
            try
            {
                Material.SetTexture(MainTextureId, input);
                GL.sRGBWrite = false;
                Material.SetVector(ViewportId, new Vector4(0, 0, 1, 1));
                var renderSize = new Vector2Int(destination.width, destination.height);
                if (HasFeedback && TryBorrowFeedback(feedbackOwner, out var borrowed))
                    RenderBufferPasses(input, renderSize, context, viewport, borrowed);
                else if (HasFeedback) RenderFeedback(input, destination, context, viewport);
                else RenderBufferPasses(input, renderSize, context, viewport);
                Material.SetVector(ViewportId, viewport);
                GL.sRGBWrite = srgb;
                if (drawFinal) Graphics.Blit(input, destination, Material, 0);
            }
            finally
            {
                foreach (var image in bufferImages)
                {
                    if (image.pass.lightingInputs) ReleaseBuffer(image);
                    if (image.pass.feedbackPrevious != null)
                    {
                        SetFeedbackTexture(image.pass.textureName, null);
                        SetFeedbackTexture(image.pass.feedbackPrevious, null);
                        image.texture = null;
                    }
                }
                Material.SetVector(ViewportId, viewport);
                Material.SetTexture(MainTextureId, previousInput);
                Material.SetVector(BakeSizeId, bakeSize);
                RenderTexture.active = previous;
                GL.sRGBWrite = srgb;
            }
        }

        void SetFeedbackTexture(string property, Texture texture)
        { if (Material.HasProperty(property)) Material.SetTexture(property, texture); }

        enum FeedbackPhase { Display, Seed, Update }

        bool TryBorrowFeedback(ShaderProgramRuntime owner, out FeedbackState state)
        {
            state = null;
            if (owner?.feedback == null || owner.feedback.step < 0 || owner.fingerprint != fingerprint) return false;
            var borrowed = new FeedbackState { step = owner.feedback.step };
            foreach (var image in bufferImages)
            {
                if (image.pass.feedbackSeed == null) continue;
                var source = Array.Find(owner.bufferImages, candidate => candidate.pass.textureName == image.pass.textureName);
                if (source == null || !owner.feedback.pairs.TryGetValue(source, out var pair) || pair.current == null) return false;
                borrowed.pairs.Add(image, pair);
            }
            state = borrowed;
            return true;
        }

        internal RenderTexture GetFeedbackImage(string nodeId, double time)
        {
            if (feedback == null || feedback.step != FeedbackStep(time)) return null;
            foreach (var pair in feedback.pairs)
                if (pair.Key.pass.nodeId == nodeId) return pair.Value.current;
            return null;
        }

        void RenderFeedback(Texture input, RenderTexture destination, in LayerRenderContext context, Vector4 viewport)
        {
            var document = context.activeDocument;
            bool live = context.shaderGraphPreview || document.IsPreviewEvaluation;
            var state = live ? feedback ??= new FeedbackState() : stillFeedback ??= new FeedbackState();
            long target = FeedbackStep(context.shaderContext.Seconds);
            ulong stamp = document.FeedbackInputRevision;
            stamp = RenderFingerprint.Mix(stamp, context.shaderContext.InstanceIndex);
            foreach (var image in bufferImages)
            {
                if (image.pass.feedbackSeed == null) continue;
                int w = image.pass.resolution == ShaderGraphBufferResolution.Canvas ? document.width : image.pass.size.x;
                int h = image.pass.resolution == ShaderGraphBufferResolution.Canvas ? document.height : image.pass.size.y;
                if (w > SystemInfo.maxTextureSize || h > SystemInfo.maxTextureSize)
                    throw new ShaderGraphException(image.pass.nodeId, "Feedback Buffer resolution exceeds this device's maximum texture size.");
                state.SetSize(image, w, h, doubleBuffered: live || target > 0);
            }
            if (state.stamp != stamp || target < state.step) state.step = -1;
            state.stamp = stamp;
            long before = state.step;
            try
            {
                var canvasSize = new Vector2Int(document.width, document.height);
                Material.SetFloat("_RenderScale", 1f);
                if (state.step < 0) RenderStep(0, FeedbackPhase.Seed, input, canvasSize, context, state);
                long end = Math.Min(target, state.step + FeedbackStepsPerRender);
                while (state.step < end) RenderStep(state.step + 1, FeedbackPhase.Update, input, canvasSize, context, state);
                if (live && (state.step != before || state.step < target)) document.RequestFeedbackRefresh();
            }
            finally
            {
                context.shaderContext.Bind(Material);
                Material.SetFloat("_RenderScale", context.scaleMultiplier);
            }
            RenderBufferPasses(input, new Vector2Int(destination.width, destination.height), context, viewport, state);
        }

        void RenderStep(long step, FeedbackPhase phase, Texture input, Vector2Int canvasSize,
            in LayerRenderContext context, FeedbackState state)
        {
            var sampleTime = new ShaderEvaluationContext(step / (double)FeedbackStepsPerSecond, context.shaderContext.InstanceIndex);
            sampleTime.Bind(Material);
            try
            {
                RenderBufferPasses(input, canvasSize, context.WithShaderContext(sampleTime), new Vector4(0, 0, 1, 1), state, phase);
                state.step = step;
            }
            catch { state.step = -1; throw; }
        }

        void RenderBufferPasses(Texture input, Vector2Int renderSize, in LayerRenderContext context, Vector4 viewport,
            FeedbackState state = null, FeedbackPhase phase = FeedbackPhase.Display)
        {
            // Dependencies become available in topological order. Never bind the image
            // being written; shared cache entries are immutable after publication.
            foreach (var image in bufferImages)
            {
                if (image.pass.isFeedbackSeed) continue;
                if (image.pass.feedbackSeed != null)
                {
                    var pair = state.pairs[image];
                    var previous = phase == FeedbackPhase.Display && state.step > 0 ? pair.other : pair.current;
                    SetFeedbackTexture(image.pass.feedbackPrevious, previous);
                    SetFeedbackTexture(image.pass.textureName, null);
                }
                else if (image.pass.scalarBinding == null) Material.SetTexture(image.property, null);
            }
            for (int i = 0; i < bufferImages.Length; i++)
            {
                var image = bufferImages[i];
                if (image.pass.lightingInputs || image.pass.imageInput) continue;
                if (image.pass.isFeedbackSeed)
                {
                    if (phase == FeedbackPhase.Seed) DrawFeedback(input, image, state.pairs[image.feedbackTarget].current, context);
                    continue;
                }
                if (image.pass.feedbackSeed != null)
                {
                    var pair = state.pairs[image];
                    if (phase == FeedbackPhase.Update)
                    {
                        DrawFeedback(input, image, pair.other, context);
                        (pair.current, pair.other) = (pair.other, pair.current);
                    }
                    image.texture = pair.current;
                    image.volatileInput = true;
                    SetFeedbackTexture(image.pass.textureName, image.texture);
                    continue;
                }
                int width = image.pass.resolution == ShaderGraphBufferResolution.Canvas ? renderSize.x : image.pass.size.x;
                int height = image.pass.resolution == ShaderGraphBufferResolution.Canvas ? renderSize.y : image.pass.size.y;
                if (image.imageSource != null)
                {
                    var canvas = BufferVector(Shader.PropertyToID("_CanvasSize"));
                    width = Mathf.Max(1, Mathf.RoundToInt(canvas.x)); height = Mathf.Max(1, Mathf.RoundToInt(canvas.y));
                }
                if (image.pass.causticsHeight) { width = Mathf.Clamp(width, 16, 512); height = Mathf.Clamp(height, 16, 512); }
                if (width > SystemInfo.maxTextureSize || height > SystemInfo.maxTextureSize)
                    throw new ShaderGraphException(image.pass.nodeId, "Buffer resolution exceeds this device's maximum texture size.");
                ulong stamp = BufferFingerprint(image, viewport, context, out image.volatileInput);
                var key = new ShaderGraphBufferCache.Key(bufferExecutables[i],
                    (image.lightingSource ?? image.imageSource) == null ? null : bufferExecutables[Array.IndexOf(bufferImages, image.lightingSource ?? image.imageSource)],
                    stamp, width, height, image.pass.wrap, image.pass.caustics);
                if (!image.volatileInput)
                {
                    if (image.shared == null || !image.key.Equals(key) || image.texture == null || !image.texture.IsCreated())
                    {
                        ReleaseBuffer(image); image.key = key;
                        image.shared = context.activeDocument.ShaderBuffers.Acquire(key);
                        image.texture = image.shared.texture;
                    }
                }
                else
                {
                    if (image.shared != null || image.texture != null &&
                        (!image.texture.IsCreated() || image.texture.width != width || image.texture.height != height)) ReleaseBuffer(image);
                    image.texture ??= ShaderGraphBufferCache.CreateTexture(width, height);
                }
                if (image.shared?.valid != true)
                {
                    var producer = bufferMaterials[i];
                    producer.CopyPropertiesFromMaterial(Material);
                    if (image.pass.program.usesLighting) context.activeDocument.BindLighting(producer);
                    if (image.pass.screenSpace) producer.SetVector(ViewportId, viewport);
                    if (image.pass.median) RenderMedian(input, image, context);
                    else if (image.imageSource != null) RenderKuwahara(input, image, context);
                    else if (image.pass.lightingSource != null) RenderLighting(input, image, viewport, context);
                    else if (image.pass.caustics) RenderCaustics(input, image.texture, image.pass, producer);
                    else Graphics.Blit(input, image.texture, producer, 0);
                    image.texture.IncrementUpdateCount(); BufferDrawCount++;
                    if (image.pass.scalarBinding != null)
                    {
                        image.scalar = ReadUniformScalar(image.texture);
                        if (image.shared != null) image.shared.scalar = image.scalar;
                    }
                    if (image.shared != null) image.shared.valid = true;
                }
                else BufferReuseCount++;
                if (image.pass.scalarBinding != null)
                    Material.SetVector(image.pass.scalarBinding, new Vector4(image.shared?.scalar ?? image.scalar, 0, 0, 0));
                else Material.SetTexture(image.property, image.texture);
            }
        }

        void DrawFeedback(Texture input, BufferImage image, RenderTexture target, in LayerRenderContext context)
        {
            var producer = image.material;
            producer.CopyPropertiesFromMaterial(Material);
            context.shaderContext.Bind(producer);
            if (image.pass.program.usesLighting) context.activeDocument.BindLighting(producer);
            Graphics.Blit(input, target, producer, 0);
            target.IncrementUpdateCount();
            BufferDrawCount++;
        }

        internal RenderTexture BufferTexture(string name)
        {
            if (bufferImages != null) foreach (var image in bufferImages)
                if (image.pass.textureName == name) return image.texture;
            throw new InvalidOperationException("Missing compiled image boundary: " + name);
        }

        // Coordinate uniforms can be absent until their host path binds them. Check at
        // read time: a later render may enable transforms on the same runtime material.
        Vector4 BufferVector(int id) => Material.HasVector(id) ? Material.GetVector(id) : Vector4.zero;
        int BufferInt(string name) => Material.HasProperty(name) ? Material.GetInt(name) : 0;

        ulong BufferFingerprint(BufferImage image, Vector4 viewport, in LayerRenderContext context, out bool volatileInput)
        {
            ulong hash = 14695981039346656037UL;
            // Scalar entries also own a CPU readback; keep them distinct from ordinary 1x1 images.
            if (image.pass.scalarBinding != null) hash = RenderFingerprint.Mix(hash, 1);
            if (image.pass.causticsColor) hash = RenderFingerprint.Mix(hash, image.pass.causticsWhiteBalance ? 1UL : 0UL);
            if (image.imageSource != null)
            {
                hash = RenderFingerprint.Mix(hash, image.pass.median ? 1UL : 0UL);
                hash = RenderFingerprint.Mix(hash, image.pass.kuwaharaHighPrecision ? 1UL : 0UL);
                hash = RenderFingerprint.Float(hash, Material.GetVector(image.pass.imageRadius).x);
                hash = RenderFingerprint.Mix(hash, image.pass.kuwaharaAnisotropic ? 1UL : 0UL);
                if (image.pass.kuwaharaAnisotropic)
                {
                    hash = RenderFingerprint.Float(hash, Material.GetVector(image.pass.kuwaharaSharpness).x);
                    hash = RenderFingerprint.Float(hash, Material.GetVector(image.pass.kuwaharaUniformity).x);
                    hash = RenderFingerprint.Float(hash, Material.GetVector(image.pass.kuwaharaEccentricity).x);
                }
            }
            bool volatileTexture = image.externalCode;
            void Vector(Vector4 value)
            { for (int i = 0; i < 4; i++) hash = RenderFingerprint.Float(hash, value[i]); }
            foreach (var property in image.properties)
            {
                switch (property.type)
                {
                    case ShaderPropertyType.Texture:
                        var texture = Material.GetTexture(property.id);
                        hash = RenderFingerprint.Mix(hash, property.identity.Get(texture));
                        if (texture != null)
                        {
                            hash = RenderFingerprint.Mix(hash, texture.updateCount);
                            if (texture is Texture2DArray or Texture3D)
                                hash = RenderFingerprint.Mix(hash, unchecked((ulong)UnityEditor.EditorUtility.GetDirtyCount(texture)));
                            // A GPU writer need not increment Texture.updateCount. Reuse
                            // its result only within this render, never assume it is static.
                            volatileTexture |= property.dependency != null ? property.dependency.volatileInput : texture is RenderTexture;
                            hash = RenderFingerprint.Mix(hash, (ulong)texture.filterMode);
                            hash = RenderFingerprint.Mix(hash, (ulong)texture.wrapMode);
                        }
                        break;
                    case ShaderPropertyType.Color: case ShaderPropertyType.Vector: Vector(Material.GetVector(property.id)); break;
                    case ShaderPropertyType.Int: hash = RenderFingerprint.Mix(hash, unchecked((uint)Material.GetInteger(property.id))); break;
                    default: hash = RenderFingerprint.Float(hash, Material.GetFloat(property.id)); break;
                }
            }
            foreach (var id in image.vectors) Vector(BufferVector(id));
            if (image.pass.screenSpace) Vector(viewport);
            hash = RenderFingerprint.Float(hash, context.scaleMultiplier);
            hash = RenderFingerprint.Float(hash, context.pixelScale);
            if (image.usesTime) hash = RenderFingerprint.Float(hash, context.shaderContext.Time);
            if (image.usesLighting) hash = RenderFingerprint.Mix(hash, context.activeDocument.LightingFingerprint);
            if (image.usesInstanceIndex) hash = RenderFingerprint.Mix(hash, context.shaderContext.InstanceIndex);
            hash = RenderFingerprint.Mix(hash, unchecked((uint)BufferInt("_UnboundedUv")));
            if (image.usesCanvasPosition)
            {
                hash = RenderFingerprint.Mix(hash, unchecked((uint)BufferInt("_GraphCanvasCoordinates")));
                hash = RenderFingerprint.Mix(hash, unchecked((uint)BufferInt("_GraphTransformUsesFxFrame")));
                hash = RenderFingerprint.Mix(hash, unchecked((uint)BufferInt("_GraphTiling")));
            }
            volatileInput = volatileTexture;
            return hash;
        }

        // Only the result is full-sized. Surface inputs are evaluated in aligned tiles,
        // so four float32 MRTs do not add gigabytes of scratch storage to an 8K render.
        void RenderLighting(Texture input, BufferImage image, Vector4 viewport, in LayerRenderContext context)
        {
            const int tileSize = 512;
            var inputs = image.lightingSource;
            var surface = inputs.material; var lighting = image.material;
            surface.CopyPropertiesFromMaterial(Material);
            if (inputs.pass.program.usesLighting) context.activeDocument.BindLighting(surface);
            lighting.SetVector(ViewportId, new Vector4(0, 0, 1, 1));
            int width = image.texture.width, height = image.texture.height;
            try
            {
                for (int y = 0; y < height; y += tileSize)
                for (int x = 0; x < width; x += tileSize)
                {
                    int w = Mathf.Min(tileSize, width - x), h = Mathf.Min(tileSize, height - y);
                    AllocateLightingInputs(inputs, w, h);
                    surface.SetVector(ViewportId, new Vector4(viewport.x + viewport.z * x / width,
                        viewport.y + viewport.w * y / height, viewport.z * w / width, viewport.w * h / height));
                    RenderTexture tile = null;
                    try
                    {
                        if (inputs.pass.previewSurface != null)
                            inputs.pass.previewSurface.RenderLightingSurface(this, input, inputs.colors, inputs.texture.depthBuffer,
                                surface.GetVector(ViewportId), context);
                        else RenderLightingInputs(input, inputs, surface);
                        lighting.SetVector("_GraphLightSize", new Vector4(w, h, 0, 0));
                        for (int slot = 0; slot < 4; slot++) lighting.SetTexture("_GraphLightData" + slot, inputs.lightingTargets[slot]);
                        if (w == width && h == height) Graphics.Blit(input, image.texture, lighting, 0);
                        else
                        {
                            tile = ProfiledRenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
                            Graphics.Blit(input, tile, lighting, 0);
                            Graphics.CopyTexture(tile, 0, 0, 0, 0, w, h, image.texture, 0, 0, x, y);
                        }
                    }
                    finally
                    {
                        for (int slot = 0; slot < 4; slot++) lighting.SetTexture("_GraphLightData" + slot, null);
                        if (tile != null) ProfiledRenderTexture.ReleaseTemporary(tile);
                        ReleaseBuffer(inputs);
                    }
                    BufferDrawCount++;
                }
            }
            finally { ReleaseBuffer(inputs); }
        }

        static void RenderLightingInputs(Texture input, BufferImage image, Material material)
        {
            material.SetTexture(MainTextureId, input);
            Graphics.SetRenderTarget(image.colors, image.texture.depthBuffer);
            GL.Clear(false, true, Color.clear);
            // This overload preserves the active MRT binding and uses the same
            // fullscreen geometry/UV interpolation as the ordinary graph path.
            Graphics.Blit(input, material, 0);
        }

        static void AllocateLightingInputs(BufferImage image, int width, int height)
        {
            image.lightingTargets ??= new RenderTexture[4]; image.colors ??= new RenderBuffer[4];
            for (int i = 0; i < 4; i++)
            {
                var texture = ProfiledRenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
                texture.filterMode = FilterMode.Point; texture.wrapMode = TextureWrapMode.Clamp;
                image.lightingTargets[i] = texture; image.colors[i] = texture.colorBuffer;
            }
            image.texture = image.lightingTargets[0];
        }
        static void ReleaseBuffer(BufferImage image)
        {
            if (image.pass.lightingInputs)
            {
                if (image.lightingTargets != null) for (int i = 0; i < image.lightingTargets.Length; i++)
                {
                    if (image.lightingTargets[i] != null) ProfiledRenderTexture.ReleaseTemporary(image.lightingTargets[i]);
                    image.lightingTargets[i] = null;
                }
                image.texture = null; return;
            }
            if (image.shared != null) { image.shared.Release(); image.shared = null; }
            else if (image.texture != null) { WhimTexProfiler.ReleaseTexture(image.texture); UnityEngine.Object.DestroyImmediate(image.texture); }
            image.texture = null;
        }
        void ReleaseBuffers()
        {
            feedback?.Dispose(); feedback = null;
            stillFeedback?.Dispose(); stillFeedback = null;
            if (causticsMaterial != null) UnityEngine.Object.DestroyImmediate(causticsMaterial);
            causticsMaterial = null;
            if (uniformReadback != null) UnityEngine.Object.DestroyImmediate(uniformReadback);
            uniformReadback = null;
            if (bufferImages != null) foreach (var image in bufferImages) ReleaseBuffer(image);
            bufferImages = null;
        }
    }
}
