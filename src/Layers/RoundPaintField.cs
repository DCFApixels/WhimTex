using System;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using UnityEngine;
using UnityEngine.Rendering;

namespace DCFApixels.WhimTex
{
    // Metadata for a resident Round AA field. Only ordinary, untransformed
    // Drawing inputs can supply a complete history in native pixel coordinates.
    internal sealed class RoundPaintField : IDisposable
    {
        const int Tile = 64;
        const int Margin = 48; // ceil(diagonal of half a tile) + crossing/rounding guard
        readonly int width, height, columns;
        readonly DrawingLayerBehaviour source;
        // The editor submits these synchronous jobs serially. Only the last
        // active field keeps scratch storage, regardless of open document count.
        static RoundPaintField scratchOwner;
        readonly SdfRoundField.Workspace workspace = new SdfRoundField.Workspace();
        readonly bool cacheChannel;
        NativeArray<byte> mask;
        int[] bounds;
        int validRadius = int.MaxValue;
        Texture2D upload;
        internal ulong Revision { get; private set; }

        internal RoundPaintField(DrawingLayerBehaviour drawing, int width, int height, int radius)
        {
            source = drawing;
            cacheChannel = radius == int.MaxValue && source.HasTiledSource;
            Revision = drawing.PaintSurfaceRevision;
            this.width = width;
            this.height = height;
            columns = (width + Tile - 1) / Tile;
        }

        internal static DrawingLayerBehaviour Source(WhimTexDocument doc, DistanceFieldLayerBehaviour layer, DistanceFieldSpec spec)
        {
            if (spec.metric != DistanceMetric.EuclideanAntialiased || !spec.offset.Equals(Vector2.zero) ||
                spec.edges == SDFLayerBehaviour.SourceEdges.Repeat ||
                (SystemInfo.copyTextureSupport & CopyTextureSupport.Basic) == 0) return null;
            var input = doc.FindEffectInput(layer);
            if (input?.Behaviour is not DrawingLayerBehaviour drawing || input.HasEnabledFx || input.clippingMask ||
                input.EffectiveTiling is not (TransformTilingMode.Unbounded or TransformTilingMode.Clip) ||
                drawing.HasBakedPixelFrame || drawing.TiledSourceWidth != doc.width || drawing.TiledSourceHeight != doc.height ||
                !input.PixelCanvasTransform.ToMatrix(doc.width, doc.height).Equals(ProjectiveMatrix.Identity)) return null;
            return drawing;
        }

        // Beyond this distance both signs already map to their respective endpoints.
        // Outline uses neighboring derivatives and always needs the exact field.
        internal static int Radius(DistanceFieldLayerBehaviour layer, float unit)
        {
            if (layer is not SDFLayerBehaviour sdf) return int.MaxValue;
            float range = sdf.maxDistanceNormalization > 0 ? sdf.maxDistanceNormalization : float.PositiveInfinity;
            if (sdf.distancePosition == SDFLayerBehaviour.DistancePosition.Signed)
                range = Mathf.Max(sdf.insideDistance > 0 ? sdf.insideDistance : range,
                    sdf.outsideDistance > 0 ? sdf.outsideDistance : range);
            float radius = (range + Mathf.Abs(sdf.contourOffset)) * unit;
            return radius >= 0 && radius < 32768 ? Mathf.CeilToInt(radius) + 3 : int.MaxValue;
        }

        internal bool Covers(int radius) => radius <= validRadius;

        // One byte per native texel, at most 1/4 of the RFloat residency budget.
        // Luminance has fractional values and must never be quantized to bytes.
        internal void Initialize(NativeArray<float> field, NativeArray<Color32> pixels, int channel)
        {
            if (!cacheChannel || channel == 4 || pixels.Length > 64 * 1024 * 1024) return;
            mask = new NativeArray<byte>(pixels.Length, Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
            bounds = new int[columns * ((height + Tile - 1) / Tile)];
            var full = new RectInt(0, 0, width, height);
            CopyChannel(pixels, channel, full);
            UpdateBounds(field, full);
        }

        void CopyChannel(NativeArray<Color32> pixels, int channel, RectInt read)
        {
            new CopyRows
            {
                pixels = pixels.Reinterpret<byte>(4), mask = mask, component = channel == 0 ? 3 : channel - 1,
                row = read.width, pitch = width, start = read.y * width + read.x
            }.Schedule(read.height, 8).Complete();
        }

        [BurstCompile]
        struct CopyRows : IJobParallelFor
        {
            [ReadOnly] public NativeArray<byte> pixels;
            [WriteOnly, NativeDisableParallelForRestriction] public NativeArray<byte> mask;
            public int component, row, pitch, start;
            public void Execute(int y)
            {
                int i = y * row * 4 + component, j = start + y * pitch;
                for (int x = 0; x < row; x++) mask[j + x] = pixels[i + 4 * x];
            }
        }

        // Distance to the nearest crossing can grow by at most the displacement.
        // A single sample therefore bounds every pixel in its tile, even across signs.
        int Upper(NativeArray<float> field, RectInt read, int x, int y)
        {
            int i = Math.Min(x + Tile / 2, width - 1) - read.x;
            int j = Math.Min(y + Tile / 2, height - 1) - read.y;
            return Mathf.CeilToInt(Mathf.Min(Mathf.Abs(field[i + j * read.width]), width + height)) + Margin;
        }

        void UpdateBounds(NativeArray<float> field, RectInt write)
        {
            for (int y = write.y; y < write.yMax; y += Tile)
            for (int x = write.x; x < write.xMax; x += Tile)
                bounds[y / Tile * columns + x / Tile] = Upper(field, write, x, y);
        }

        RectInt Expand(RectInt area, int radius)
        {
            int x = Math.Max(0, area.x - radius) / Tile * Tile;
            int y = Math.Max(0, area.y - radius) / Tile * Tile;
            int right = Math.Min(width, (area.xMax + radius + Tile - 1) / Tile * Tile);
            int top = Math.Min(height, (area.yMax + radius + Tile - 1) / Tile * Tile);
            return new RectInt(x, y, right - x, top - y);
        }

        internal bool Plan(DrawingLayerBehaviour drawing, int radius, out RectInt read, out RectInt write)
        {
            read = write = default;
            if (source != drawing || !Covers(radius) || !source.TryBrushChanges(Revision, out var dirty)) return false;
            dirty.ClampToBounds(new RectInt(0, 0, width, height));
            if (dirty.width <= 0 || dirty.height <= 0) return false;
            if (radius < int.MaxValue)
            {
                write = Expand(dirty, radius);
                read = Expand(write, radius);
            }
            else
            {
                // A changed crossing must be within one pixel of the painted area.
                // If even the old nearest point is closer, a tile cannot change.
                if (!mask.IsCreated) return false;
                int left = width, bottom = height, right = 0, top = 0;
                for (int y = 0; y < height; y += Tile)
                for (int x = 0; x < width; x += Tile)
                {
                    int reach = bounds[y / Tile * columns + x / Tile] + 2;
                    int dx = Math.Max(0, Math.Max(x - dirty.xMax, dirty.x - x - Tile));
                    int dy = Math.Max(0, Math.Max(y - dirty.yMax, dirty.y - y - Tile));
                    if (dx * dx + dy * dy > (long)reach * reach) continue;
                    left = Math.Min(left, x); right = Math.Max(right, x + Tile);
                    bottom = Math.Min(bottom, y); top = Math.Max(top, y + Tile);
                }
                write = new RectInt(left, bottom, Math.Min(right, width) - left, Math.Min(top, height) - bottom);
                read = Expand(dirty, 2);
            }
            long count = (long)read.width * read.height;
            return count <= 4 * 1024 * 1024 && count * 4 < 3L * width * height;
        }

        internal void Apply(Texture2D target, NativeArray<Color32> pixels, RectInt read, RectInt write,
            DistanceFieldSpec spec, int radius)
        {
            DistanceFieldUtility.ValidatePhysical(pixels.Length, read.width * read.height, read.width, read.height,
                spec.channel, spec.metric, spec.miter, spec.merge);
            DistanceFieldUtility.ValidateSharpMode(spec.sharp);
            if (scratchOwner != this)
            {
                scratchOwner?.ReleaseScratch();
                scratchOwner = this;
            }
            bool global = radius == int.MaxValue;
            int seeds = global ? Math.Max(write.width * height, write.height * width) : pixels.Length;
            var buffers = seeds <= 16 * 1024 * 1024 ? workspace : null;
            try
            {
                if (upload == null || upload.width != write.width || upload.height != write.height)
                {
                    DistanceFieldLayerBehaviour.DestroyField(upload);
                    upload = new Texture2D(write.width, write.height, TextureFormat.RFloat, false, true)
                        { hideFlags = HideFlags.HideAndDontSave };
                }
                var field = upload.GetRawTextureData<float>();
                using (DistanceFieldTiming.Measure("field.total"))
                {
                    if (global)
                    {
                        CopyChannel(pixels, spec.channel, read);
                        // A deletion can reveal any more distant crossing. Search the full
                        // cached input but only evaluate queries inside the affected tiles.
                        SdfRoundField.ComputeRegion(mask, field, width, height, spec.threshold, -1,
                            Vector2.zero, spec.edges, default, write, buffers);
                        UpdateBounds(field, write);
                    }
                    else SdfRoundField.ComputeRegion(pixels.Reinterpret<byte>(4), field, read.width, read.height,
                        spec.threshold, spec.channel, Vector2.zero, spec.edges, read.position, write, buffers);
                }
                using (DistanceFieldTiming.Measure("output.upload"))
                {
                    upload.Apply(false, false);
                    Graphics.CopyTexture(upload, 0, 0, 0, 0, write.width, write.height,
                        target, 0, 0, write.x, write.y);
                }
                validRadius = radius;
                Revision = source.PaintSurfaceRevision;
            }
            finally
            {
                if (write.width * write.height > 4 * 1024 * 1024)
                {
                    DistanceFieldLayerBehaviour.DestroyField(upload);
                    upload = null;
                }
            }
        }

        void ReleaseScratch()
        {
            workspace.Dispose();
            DistanceFieldLayerBehaviour.DestroyField(upload);
            upload = null;
            scratchOwner = null;
        }

        public void Dispose()
        {
            if (mask.IsCreated) mask.Dispose();
            if (scratchOwner == this) ReleaseScratch();
        }
    }
}
