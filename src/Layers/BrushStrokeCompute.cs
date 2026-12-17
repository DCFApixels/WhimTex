using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

namespace DCFApixels.WhimTex
{
    internal static class BrushStrokeCompute
    {
        private static ComputeShader shader;
        private static ComputeShader Program => shader != null ? shader :
            shader = AssetDatabase.LoadAssetAtPath<ComputeShader>("Packages/com.dcfapixels.whimtex/src/Shaders/BrushCommit.compute");

        internal const int PickupCapacity = 32; // BatchPickup in BrushCommit.compute
        internal static ComputeShader PickupProgram => SystemInfo.supportsComputeShaders && SystemInfo.supports2DArrayTextures &&
            SystemInfo.maxTextureArraySlices >= PickupCapacity && SystemInfo.SupportsRandomWriteOnRenderTextureFormat(RenderTextureFormat.ARGBHalf)
            ? Program : null;

        private static readonly int Surface = Shader.PropertyToID("_BrushSurface");
        private static readonly int Rect = Shader.PropertyToID("_BrushCommitRect");
        private static readonly int Coverage = Shader.PropertyToID("_AlphaCoverage");
        private static readonly Vector4[] clearTiles = new Vector4[16];
        internal static bool Supported
        {
            get
            {
                if (!SystemInfo.supportsComputeShaders ||
                    !SystemInfo.IsFormatSupported(GraphicsFormat.R16G16B16A16_SFloat, GraphicsFormatUsage.LoadStore))
                    return false;
                return Program != null && shader.HasKernel("ScanCoverage") && shader.IsSupported(shader.FindKernel("ScanCoverage")) &&
                    shader.HasKernel("ClearCoverage") && shader.IsSupported(shader.FindKernel("ClearCoverage"));
            }
        }

        private static void PrepareCoverage(CommandBuffer commands, int kernel, PaintAlphaCoverage coverage, RectInt[] tiles)
        {
            int clear = shader.FindKernel("ClearCoverage");
            commands.SetComputeBufferParam(shader, clear, Coverage, coverage.buffer);
            commands.SetComputeBufferParam(shader, kernel, Coverage, coverage.buffer);
            commands.SetComputeIntParam(shader, "_CoverageColumns", coverage.columns);
            commands.SetComputeIntParam(shader, "_CoverageCount", coverage.buffer.count);
            if (tiles == null)
            {
                commands.SetComputeIntParam(shader, "_CoverageClearCount", -1);
                commands.DispatchCompute(shader, clear, (coverage.buffer.count + 63) / 64, 1, 1);
                return;
            }
            for (int start = 0; start < tiles.Length; start += clearTiles.Length)
            {
                int count = Mathf.Min(clearTiles.Length, tiles.Length - start);
                for (int i = 0; i < count; i++)
                {
                    var tile = tiles[start + i];
                    clearTiles[i] = new Vector4(tile.y / 256 * coverage.columns + tile.x / 256, 0, 0, 0);
                }
                commands.SetComputeIntParam(shader, "_CoverageClearCount", count);
                commands.SetComputeVectorArrayParam(shader, "_CoverageClearTiles", clearTiles);
                commands.DispatchCompute(shader, clear, 1, 1, 1);
            }
        }

        internal static void ScanCoverage(RenderTexture surface, PaintAlphaCoverage coverage, RectInt[] tiles)
        {
            int kernel = shader.FindKernel("ScanCoverage");
            using var commands = new CommandBuffer { name = "WhimTex alpha block coverage" };
            PrepareCoverage(commands, kernel, coverage, tiles);
            commands.SetComputeTextureParam(shader, kernel, Surface, surface);
            for (int i = 0, count = tiles?.Length ?? 1; i < count; i++)
            {
                var tile = tiles == null ? new RectInt(0, 0, surface.width, surface.height) : tiles[i];
                commands.SetComputeVectorParam(shader, Rect, new Vector4(tile.x, tile.y, tile.width, tile.height));
                commands.DispatchCompute(shader, kernel, (tile.width + 7) / 8, (tile.height + 7) / 8, 1);
            }
            Graphics.ExecuteCommandBuffer(commands);
        }
    }
}
