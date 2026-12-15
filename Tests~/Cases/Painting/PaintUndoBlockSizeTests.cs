using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using WhimTex.Tests;
using Object = UnityEngine.Object;

public static partial class PaintTileHistoryTests
{
    public static string CheckUndoBlocks() => TestContext.Run("Exact 256px history with partial edges and masks", t =>
    {
        using var disk = new DiskScope();
        var active = RenderTexture.active; bool srgb = GL.sRGBWrite;
        var mask = new Texture2D(32, 32, TextureFormat.RGBA32, false, true) { wrapMode = TextureWrapMode.Clamp };
        var values = new Color32[1024];
        for (int y = 0; y < 32; y++) for (int x = 0; x < 32; x++)
            values[y * 32 + x] = new Color32((byte)(x < 24 ? 0 : y < 16 ? 64 : 255), 0, 0, 255);
        try
        {
            foreach (bool hdr in new[] { false, true })
            {
                mask.SetPixels32(values); mask.Apply(false, false);
                using var f = new Fixture(518, hdr);
                var pattern = new Color[518 * 518];
                for (int i = 0; i < pattern.Length; i++) pattern[i] = new Color(hdr ? -.3f : .3f, hdr ? 1.7f : .7f,
                    (i % 518) / 517f, i % 7 == 0 ? 0f : .001f + i % 50 * .008f);
                f.pixels.SetPixels(pattern); f.pixels.Apply(false, false); Call(f.layer, "InvalidatePaintSurface");
                Call(f.layer, "EnsurePaintSurface", 518, 518); Set(f.settings, "brushSize", 518f);
                var rect = new RectInt(0, 0, 518, 518);
                var halves = new List<byte[]> { Probe(f.surface, rect) };
                var stored = new List<byte[]> { f.pixels.GetRawTextureData<byte>().ToArray() };
                var points = new[] { new Vector2(.31f, .24f), new Vector2(.96f, .96f) };
                int bpp = hdr ? 8 : 4;
                for (int stroke = 0; stroke < 3; stroke++)
                {
                    Set(f.dynamics, "flow", stroke == 1 ? .0001f : .13f);
                    f.Stroke(points, mask, erase: stroke == 2);
                    Static("PaintHistoryStore", "FlushWrites");
                    halves.Add(Probe(f.surface, rect));
                    stored.Add(f.pixels.GetRawTextureData<byte>().ToArray());
                    for (int y = 0; y < 518; y++)
                    {
                        int at = y * 518 * bpp;
                        t.True(stored[0].AsSpan(at, 256 * bpp).SequenceEqual(stored[stroke + 1].AsSpan(at, 256 * bpp)),
                            "Zero-mask area preserves all stored bytes including hidden RGB");
                    }
                    t.True(!halves[stroke].AsSpan().SequenceEqual(halves[stroke + 1]), "Each masked edit changes the Half surface");
                }
                void Check(int i)
                {
                    Exact(t, stored[i], f.pixels.GetRawTextureData<byte>().ToArray(), "Ordered exact stored revision " + i);
                    Exact(t, halves[i], Probe(f.surface, rect), "Ordered exact Half revision " + i);
                }
                for (int i = 2; i >= 0; i--) { Undo.PerformUndo(); Check(i); }
                for (int i = 1; i <= 3; i++) { Undo.PerformRedo(); Check(i); }
                t.Equal("Present", CoverageState(f.layer, 518), "Restoring partial tiles preserves occupancy");

                // A blocked edit still captures the full touched area, including six-pixel edges.
                mask.SetPixels32(new Color32[1024]); mask.Apply(false, false);
                f.Stroke(new[] { new Vector2(.5f, .5f) }, mask);
                Static("PaintHistoryStore", "FlushWrites");
                var step = Static("PaintHistoryStore", "Get", (string)Get(Get(f.layer, "PixelUndoObject"), "Revision"));
                long bytes = 0; int blocks = 0;
                foreach (var page in (Array)Get(step, "payload")) { bytes += (long)Get(page, "bytes"); blocks += (int)Get(page, "blockCount"); }
                t.Equal(9, blocks, "One history block per touched 256px tile");
                t.Equal(518L * 518 * (16 + 2 * bpp), bytes, "No padding recorded outside the source");
                Check(3); Undo.PerformUndo(); Check(3); Undo.PerformRedo(); Check(3);
                Call(f.layer, "InvalidatePaintSurface");
                Exact(t, halves[3], Probe((RenderTexture)Call(f.layer, "EnsurePaintSurface", 518, 518), rect), "Exact Half reconstruction");
            }
        }
        finally { Object.DestroyImmediate(mask); RenderTexture.active = active; GL.sRGBWrite = srgb; }
    });
}
