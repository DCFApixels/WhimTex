using System.Collections.Generic;
using DCFApixels.WhimTex.TiledPaint;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace DCFApixels.WhimTex
{
    public sealed partial class DrawingLayerBehaviour
    {
        private static partial class PaintBrushRenderer
        {
            private static Mesh brushMesh;
            private static CommandBuffer brushCommands;
            private static readonly List<Vector3> meshPositions = new(1024);
            private static readonly List<Vector2> meshUv = new(1024);
            private static readonly List<Vector3> meshClipMin = new(1024), meshClipMax = new(1024);
            private static readonly List<Vector3> meshClips = new(1024), meshColors = new(1024);
            private static readonly List<Vector4> meshTiles = new(1024), meshContexts = new(1024);
            private static readonly List<Vector4> meshStamps = new(1024);
            private static readonly List<int> meshIndices = new(1024);
            private static bool meshSequence, meshMotion, meshHadSequence;
            private static Vector3 meshColor;
            private static Vector4 meshStamp;
            private static Vector2 meshPickup;
            private static readonly PaintTileSet meshDrawTiles = new PaintTileSet();
            private static MaterialPropertyBlock tileProperties;
            private static RenderTexture tileBackdrop;

            static PaintBrushRenderer()
            {
                AssemblyReloadEvents.beforeAssemblyReload += ReleaseBrushMesh;
                EditorApplication.quitting += ReleaseBrushMesh;
            }

            private static void BeginBrushMesh(PaintTileSet tiles)
            {
                if (brushMesh == null)
                {
                    brushMesh = new Mesh { name = "Brush Stamp Batch", hideFlags = HideFlags.HideAndDontSave, indexFormat = IndexFormat.UInt32 };
                    brushMesh.MarkDynamic();
                }
                meshPositions.Clear(); meshUv.Clear(); meshClipMin.Clear(); meshClipMax.Clear();
                meshClips.Clear(); meshTiles.Clear(); meshColors.Clear(); meshStamps.Clear();
                meshContexts.Clear();
                tiles?.Clear();
            }

            private static void AddBrushMeshVertex(float x, float y, in PaintStamp stamp)
            {
                meshPositions.Add(new Vector3(x, y, 0f));
                // The pickup variant uses UV0 for the slice and pen amount. Sequence data stays in UV7.
                meshUv.Add(meshPickup);
                // Reuse spare clip components; dynamic stamps need no extra UV channel/pass.
                meshClipMin.Add(new Vector3(stamp.clipRect.x, stamp.clipRect.y, meshMotion ? stamp.dynamicContext.deltaPixels.x : 0f));
                meshClipMax.Add(new Vector3(stamp.clipRect.z, stamp.clipRect.w, meshMotion ? stamp.dynamicContext.deltaPixels.y : 0f));
                meshClips.Add(new Vector3(stamp.clipMode, stamp.clipAngleCenter, stamp.clipAngleHalfWidth));
                meshTiles.Add(new Vector4(stamp.center.x, stamp.center.y, 0, stamp.opacityPressure));
                meshColors.Add(meshColor);
                meshStamps.Add(meshStamp);
                if (meshSequence) meshContexts.Add(stamp.dynamicContext.StampVertex);
            }

            private static void EndBrushMesh(RenderTexture target, Material material, Rect region, PaintStrokeBuffer preview,
                TiledPaintSurface raster, bool stampBlend, bool pressureOpacity)
            {
                if (meshPositions.Count == 0) return;
                if (raster != null) nativeRasterBatch.Prepare(material, stampBlend, pressureOpacity);
                using (WhimTexProfiler.Measure("brush.mesh_upload"))
                {
                    brushMesh.Clear(meshSequence == meshHadSequence);
                    meshHadSequence = meshSequence;
                    brushMesh.SetVertices(meshPositions);
                    brushMesh.SetUVs(0, meshUv);
                    brushMesh.SetUVs(1, meshClipMin);
                    brushMesh.SetUVs(2, meshClipMax);
                    brushMesh.SetUVs(3, meshClips);
                    brushMesh.SetUVs(4, meshTiles);
                    brushMesh.SetUVs(5, meshColors);
                    brushMesh.SetUVs(6, meshStamps);
                    if (meshSequence) brushMesh.SetUVs(7, meshContexts);
                    if (raster == null)
                    {
                        while (meshIndices.Count < meshPositions.Count) meshIndices.Add(meshIndices.Count);
                        brushMesh.SetIndices(meshIndices, 0, meshPositions.Count, MeshTopology.Quads, 0, false);
                    }
                    brushMesh.bounds = new Bounds(new Vector3(.5f, .5f, 0f), new Vector3(2f, 2f, 2f));
                }
                using var submit = WhimTexProfiler.Measure("brush.mesh_submit");
                using var gpu = submit.Gpu();
                if (raster != null)
                {
                    using var source = stampBlend ? raster.AcquireSnapshot() : null;
                    nativeRasterBatch.Source = source;
                    try { raster.Append(nativeRasterBatch); }
                    finally { nativeRasterBatch.Source = null; }
                    return;
                }
                brushCommands ??= new CommandBuffer { name = "Brush Stamp Batch" };
                brushCommands.Clear();
                if (preview == null)
                {
                    brushCommands.SetRenderTarget(target);
                    brushCommands.SetViewport(new Rect(0, 0, target.width, target.height));
                    brushCommands.SetViewProjectionMatrices(Matrix4x4.identity, Matrix4x4.Ortho(region.xMin, region.xMax, region.yMin, region.yMax, -1f, 1f));
                    brushCommands.DrawMesh(brushMesh, Matrix4x4.identity, material, 0, 0);
                }
                else
                {
                    tileProperties ??= new MaterialPropertyBlock();
                    bool sequential = stampBlend || pressureOpacity;
                    if (sequential) EnsureScratch(ref tileBackdrop, "WhimTex stroke tile backdrop");
                    for (int i = 0; i < meshDrawTiles.Count; i++)
                    {
                        var tile = meshDrawTiles[i];
                        var block = preview.Ensure(tile);
                        var slot = preview.Slot(tile);
                        tileProperties.Clear();
                        if (sequential)
                        {
                            if ((SystemInfo.copyTextureSupport & CopyTextureSupport.Basic) != 0)
                            {
                                brushCommands.CopyTexture(block, 0, 0, slot.x, slot.y, PaintStrokeBuffer.TileSize,
                                    PaintStrokeBuffer.TileSize, tileBackdrop, 0, 0, 0, 0);
                            }
                            else
                            {
                                brushCommands.Blit(block, tileBackdrop, Vector2.one * (PaintStrokeBuffer.TileSize / (float)block.width),
                                    new Vector2(slot.x, slot.y) / block.width);
                            }
                            tileProperties.SetTexture("_Backdrop", tileBackdrop);
                            tileProperties.SetVector("_BackdropTransform", new Vector4(target.width / (float)PaintStrokeBuffer.TileSize,
                                target.height / (float)PaintStrokeBuffer.TileSize, -tile.x / (float)PaintStrokeBuffer.TileSize, -tile.y / (float)PaintStrokeBuffer.TileSize));
                        }
                        brushCommands.SetRenderTarget(block);
                        brushCommands.SetViewport(new Rect(slot.x, slot.y, slot.width, slot.height));
                        float x = tile.x / (float)target.width, y = tile.y / (float)target.height;
                        brushCommands.SetViewProjectionMatrices(Matrix4x4.identity, Matrix4x4.Ortho(x,
                            x + PaintStrokeBuffer.TileSize / (float)target.width, y,
                            y + PaintStrokeBuffer.TileSize / (float)target.height, -1f, 1f));
                        brushCommands.DrawMesh(brushMesh, Matrix4x4.identity, material, 0, 0, tileProperties);
                    }
                }
                Graphics.ExecuteCommandBuffer(brushCommands);
                brushCommands.Clear();
            }

            private static void ReleaseBrushMesh()
            {
                ReleaseNativeRasterBatch();
                ReleaseBrushSdfGradient();
                if (brushMesh != null) Object.DestroyImmediate(brushMesh);
                brushMesh = null;
                meshHadSequence = false;
                brushCommands?.Release();
                brushCommands = null;
                if (tileBackdrop != null) Object.DestroyImmediate(tileBackdrop);
                tileBackdrop = null;
                tileProperties = null;
            }
        }
    }
}
