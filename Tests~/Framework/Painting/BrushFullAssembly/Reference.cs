using System;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEngine;
using DCFApixels.WhimTex;
using DCFApixels.WhimTex.TiledPaint;
using WhimTex.Tests;

// Frozen pre-region shaders: no production-region uniforms or tests that reconstruct the same bounds.
public static class BrushFullAssemblyReference
{
    // Rebuild the independent full-frame input from the public pre-composite tile views.
    public static void Render(TiledPaintSurface surface, Material material, RenderTexture target, int pass)
    {
        const BindingFlags f = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        var type = surface.GetType();
        var settings = (TiledStrokeSettings)type.GetField("settings", f).GetValue(surface);
        var mapping = (ProjectiveMatrix)type.GetField("canvasMapping", f).GetValue(surface);
        int width = target.width, height = target.height;
        var before = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear);
        var stroke = RenderTexture.GetTemporary(before.descriptor);
        var previous = RenderTexture.active;
        bool srgb = GL.sRGBWrite;
        try
        {
            GL.sRGBWrite = false;
            surface.CopyRegion(new RectInt(0, 0, width, height), before);
            if (!settings.StampAccumulation) { RenderTexture.active = stroke; GL.Clear(false, true, Color.clear); }
            else if (settings.PressureOpacity)
            {
                var copy = new Material(Shader.Find("Hidden/WhimTex/Blend"));
                try { Graphics.Blit(before, stroke, copy, 2); }
                finally { UnityEngine.Object.DestroyImmediate(copy); }
            }
            else Graphics.Blit(before, stroke);
            RenderTexture.active = null;
            foreach (var tile in surface.PendingTiles)
            {
                int x = tile.Key.x * 256, y = tile.Key.y * 256;
                if (x < 0 || y < 0 || x >= width || y >= height) continue;
                var slot = tile.PhysicalRect;
                Graphics.CopyTexture(tile.Texture, 0, 0, slot.x, slot.y, Math.Min(256, width - x), Math.Min(256, height - y), stroke, 0, 0, x, y);
            }
            material.SetFloat("_Mode", 1);
            material.SetFloat("_PendingBrush", 1);
            material.SetTexture("_BrushStroke", stroke);
            material.SetFloat("_StrokeOpacity", settings.Opacity);
            material.SetFloat("_StrokeMode", (int)settings.Mode);
            material.SetFloat("_HdrBlend", settings.HDRBlend ? 1 : 0);
            material.SetFloat("_BrushErase", settings.Erase ? 1 : 0);
            material.SetFloat("_BrushStandard", settings.StandardColor ? 1 : 0);
            material.SetFloat("_BrushStampAccumulation", settings.StampAccumulation ? 1 : 0);
            material.SetFloat("_BrushPressureOpacity", settings.PressureOpacity ? 1 : 0);
            material.SetFloat("_BrushUseSelection", settings.Selection != null ? 1 : 0);
            material.SetTexture("_BrushSelection", settings.Selection);
            material.SetFloat("_BrushSelectionWrap", settings.SelectionWrap ? 1 : 0);
            material.SetFloat("_BrushStraightFallback", settings.OriginalStraight != null ? 1 : 0);
            material.SetTexture("_BrushOriginalStraight", settings.OriginalStraight);
            int c = settings.WriteChannels;
            material.SetVector("_BrushWriteChannels", new Vector4(c & 1, c >> 1 & 1, c >> 2 & 1, c >> 3 & 1));
            var uv = mapping * ProjectiveMatrix.Scale(width, height);
            typeof(ProjectiveMatrix).GetMethod("SetShader", f).Invoke(uv, new object[] { material, "_BrushCanvasRow" });
            Graphics.Blit(before, target, material, pass);
        }
        finally
        {
            material.SetTexture("_BrushStroke", null);
            RenderTexture.active = previous; GL.sRGBWrite = srgb;
            RenderTexture.ReleaseTemporary(stroke); RenderTexture.ReleaseTemporary(before);
        }
    }
    const string Package = "Packages/com.dcfapixels.whimtex/";
    const string Root = "Tests~/Framework/Painting/BrushFullAssembly/";
    public static Shader Compile(string file)
    {
        string source = File.ReadAllText(Package + Root + file)
            .Replace("Hidden/WhimTex/", "Hidden/WhimTex/FullAssemblyReference/")
            .Replace("\"BrushComposite.cginc\"", "\"" + Package + Root + "BrushComposite.cginc\"")
            .Replace("\"HdrColor.cginc\"", "\"" + Package + "src/Shaders/HdrColor.cginc\"")
            .Replace("\"ColorBlend.cginc\"", "\"" + Package + "src/Shaders/ColorBlend.cginc\"");
        // Inline the frozen include so its own sibling includes resolve explicitly too.
        string include = File.ReadAllText(Package + Root + "BrushComposite.cginc")
            .Replace("\"HdrColor.cginc\"", "\"" + Package + "src/Shaders/HdrColor.cginc\"")
            .Replace("\"ColorBlend.cginc\"", "\"" + Package + "src/Shaders/ColorBlend.cginc\"");
        source = source.Replace("#include \"" + Package + Root + "BrushComposite.cginc\"", include);
        var shader = ShaderUtil.CreateShaderAsset(source, true);
        if (shader == null) throw new InvalidOperationException("Cannot compile full assembly reference.");
        shader.hideFlags = HideFlags.HideAndDontSave;
        foreach (var message in ShaderUtil.GetShaderMessages(shader))
            if (message.severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error)
            { UnityEngine.Object.DestroyImmediate(shader); throw new InvalidOperationException(message.message); }
        return shader;
    }
    public static void Validate(TestContext t)
    {
        // Public managed JSON; ephemeral test DTOs need no Unity native registration.
        var json = Assembly.Load("Newtonsoft.Json").GetType("Newtonsoft.Json.JsonConvert");
        var manifest = (Manifest)json.GetMethod("DeserializeObject", new[] { typeof(string), typeof(Type) })
            .Invoke(null, new object[] { File.ReadAllText(Package + Root + "provenance.json"), typeof(Manifest) });
        foreach (var file in manifest.files)
        {
            using var sha = SHA256.Create();
            string hash = BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(File.ReadAllText(Package + file.path).Replace("\r\n", "\n")))).Replace("-", "").ToLowerInvariant();
            t.Equal(file.sha256, hash, "Frozen full assembly reference: " + file.path);
        }
    }
    public sealed class Manifest { public Entry[] files; }
    public sealed class Entry { public string path, sha256; }
}
