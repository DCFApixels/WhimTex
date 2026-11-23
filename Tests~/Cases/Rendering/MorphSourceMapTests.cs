using System;
using System.IO;
using System.Reflection;
using System.Globalization;
using System.Text;
using DCFApixels.WhimTex;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using WhimTex.Tests;
using Object = UnityEngine.Object;

public static class MorphSourceMapTests
{
    private const int W = 128, H = 96;
    private const string Output = "Temp/WhimTex/MorphSourceMap";
    private const BindingFlags Flags = BindingFlags.Static | BindingFlags.NonPublic;
    private static readonly Vector2 Start = new Vector2(52, 45), End = new Vector2(72, 52);

    private static Vector2 Rotate(Vector2 p, float angle)
    {
        float c = Mathf.Cos(angle), s = Mathf.Sin(angle);
        return new Vector2(c*p.x - s*p.y, s*p.x + c*p.y);
    }

    private static Texture2D Key(bool second)
    {
        var texture = new Texture2D(W, H, TextureFormat.RGBAFloat, false, true);
        var data = new Color[W*H];
        for (int y = 0; y < H; y++)
        for (int x = 0; x < W; x++)
        {
            var p = Rotate(new Vector2(x+.5f,y+.5f) - (second ? End : Start), second ? -.82f : 0);
            float side = Mathf.Max(Mathf.Abs(p.y)-7, Mathf.Max(-29-p.x, p.x-15));
            float head = Mathf.Max(8-p.x, Mathf.Abs(p.y) - (34-p.x)*.7f);
            float alpha = Mathf.Clamp01(.5f - Mathf.Min(side, head));
            Color ink = Color.Lerp(new Color(.04f,.36f,.79f), new Color(.22f,.82f,.59f), Mathf.Clamp01((p.x+28)/62));
            ink = Color.Lerp(ink, new Color(1,.45f,.07f), Mathf.Clamp01(4.3f - (p-new Vector2(-19,1)).magnitude));
            ink = Color.Lerp(ink, Color.white, Mathf.Clamp01(1.2f-Mathf.Abs(p.y+3))*Mathf.Clamp01(8-Mathf.Abs(p.x+3)));
            ink.a = alpha;
            data[y*W+x] = ink;
        }
        texture.SetPixels(data);
        texture.Apply();
        return texture;
    }

    public static string Run() => TestContext.Run(nameof(MorphSourceMapTests), Check);

    private static void Check(TestContext check)
    {
        var assembly = typeof(MorphTransition).Assembly;
        var raster = assembly.GetType("DCFApixels.WhimTex.MorphRasterRenderer", true);
        var bake = raster.GetMethod("BakeMap", Flags);
        var render = raster.GetMethod("Render", Flags);
        var release = assembly.GetType("DCFApixels.WhimTex.ProfiledRenderTexture", true).GetMethod("ReleaseTemporary", Flags);
        var save = assembly.GetType("DCFApixels.WhimTex.MorphGroupEditorWindow", true).GetMethod("SaveBakedMap", Flags);
        Directory.CreateDirectory(Output);
        string asset = "Assets/WhimTex-Test-Morph-" + Guid.NewGuid().ToString("N") + ".exr";
        var previous = RenderTexture.active;
        bool srgb = GL.sRGBWrite;
        var a = Key(false);
        var b = Key(true);
        RenderTexture Target() => RenderTexture.GetTemporary(W,H,0,RenderTextureFormat.ARGBFloat,RenderTextureReadWrite.Linear);
        var frameA = Target();
        var frameB = Target();
        var target = Target();
        var cpu = new Texture2D(W,H,TextureFormat.RGBAFloat,false,true);
        var scene = EditorSceneManager.NewPreviewScene();
        var go = new GameObject("Morph validation", typeof(SpriteRenderer)) {hideFlags = HideFlags.HideAndDontSave};
        SceneManager.MoveGameObjectToScene(go, scene);
        var sprite = Sprite.Create(a, new Rect(0,0,W,H), Vector2.one*.5f, 1, 0, SpriteMeshType.FullRect);
        var renderer = go.GetComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        var material = new Material(Shader.Find("WhimTex/Sprites/Baked Morph"));
        renderer.sharedMaterial = material;
        var cmd = new CommandBuffer();
        var cache = Activator.CreateInstance(raster.GetNestedType("FlowCache", BindingFlags.NonPublic), true);
        var csv = new StringBuilder("trajectory,t,mean,p95,max,visibleMean\n");
        try
        {
            GL.sRGBWrite = false;
            Graphics.Blit(a, frameA);
            Graphics.Blit(b, frameB);
            material.SetTexture("_ToTex", b);
            var transition = new MorphTransition();
            foreach (var p in new[] {new Vector2(-20,1), new Vector2(29,0), new Vector2(9,12)})
            {
                Vector2 size = new Vector2(W,H);
                transition.anchors.Add(new MorphAnchor {from=(Start+p)/size, to=(End+Rotate(p,.82f))/size});
            }
            foreach (MorphInterpolation mode in Enum.GetValues(typeof(MorphInterpolation)))
            {
                var settings = new MorphGroupLayerBehaviour {interpolation=mode};
                var map = (Texture2D)bake.Invoke(null,new object[]{frameA,frameB,settings,transition});
                try
                {
                    float bend = 0;
                    foreach(var v in map.GetPixels()) bend = Mathf.Max(bend, Mathf.Abs(v.b), Mathf.Abs(v.a));
                    check.True(mode == MorphInterpolation.Linear ? bend == 0 : bend > .001f, "Trajectory channels " + mode + " " + bend);
                    foreach (var anchor in transition.anchors)
                    {
                        var texel = map.GetPixelBilinear(anchor.from.x, anchor.from.y);
                        var predicted = anchor.from + new Vector2(texel.r, texel.g);
                        float error = Vector2.Scale(predicted - anchor.to, new Vector2(W,H)).magnitude;
                        check.True(error < 3f, "A-space displacement at a guide: " + error + " pixels");
                    }
                    save.Invoke(null,new object[]{map,asset});
                }
                finally { Object.DestroyImmediate(map); }
                var imported = AssetDatabase.LoadAssetAtPath<Texture2D>(asset);
                check.True(imported != null && imported.width == W && imported.height == H && imported.format == TextureFormat.RGBAHalf, "Signed RGBAHalf import");
                material.SetTexture("_MorphMap", imported);
                for (int i=0; i<=4; i++)
                {
                    float t = i*.25f;
                    material.SetFloat("_Progress",t);
                    cmd.Clear();
                    cmd.SetRenderTarget(target);
                    cmd.ClearRenderTarget(false,true,Color.clear);
                    cmd.SetViewProjectionMatrices(Matrix4x4.identity, Matrix4x4.Ortho(-W*.5f,W*.5f,-H*.5f,H*.5f,-1,1));
                    cmd.DrawRenderer(renderer,material);
                    Graphics.ExecuteCommandBuffer(cmd);
                    Color[] baked = Read(target);
                    var reference = (RenderTexture)render.Invoke(null,new object[]{frameA,frameB,transition.anchors,t,cache,
                        default((Layer,Layer,ulong,ulong,int,int,float)),mode,false,false,null,false,true,false,MorphMaskBlend.Original});
                    Color[] editor;
                    try { editor = Read(reference); }
                    finally { release.Invoke(null,new object[]{reference}); }
                    var errors = new float[W*H];
                    double total = 0, visibleTotal = 0;
                    int visibleCount = 0;
                    for(int j=0;j<errors.Length;j++)
                    {
                        var v = editor[j];
                        editor[j] = new Color(v.r*v.a,v.g*v.a,v.b*v.a,v.a);
                        var d = baked[j]-editor[j];
                        errors[j] = Mathf.Max(Mathf.Abs(d.r),Mathf.Abs(d.g),Mathf.Abs(d.b),Mathf.Abs(d.a));
                        total += errors[j];
                        if (Mathf.Max(v.a, baked[j].a) > .01f)
                        {
                            visibleTotal += errors[j];
                            visibleCount++;
                        }
                    }
                    Array.Sort(errors);
                    float max = errors[errors.Length-1];
                    double mean = total/errors.Length;
                    double visibleMean = visibleTotal / Math.Max(1, visibleCount);
                    csv.AppendLine(string.Format(CultureInfo.InvariantCulture,"{0},{1},{2:F7},{3:F7},{4:F7},{5:F7}",mode,t,mean,errors[(int)(.95f*errors.Length)],max,visibleMean));
                    File.WriteAllText(Path.Combine(Output,"comparison.csv"),csv.ToString());
                    SaveImage(editor,mode+"-"+i+"-editor");
                    SaveImage(baked,mode+"-"+i+"-sprite");
                    check.True(visibleCount > 500 && (i==0 || i==4 ? max < .005 : visibleMean < .012),
                        "Pixel comparison " + mode + " " + t + " visible mean=" + visibleMean + " max=" + max);
                }
            }
        }
        finally
        {
            cache.GetType().GetMethod("Clear", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(cache,null);
            cmd.Release();
            Object.DestroyImmediate(go);
            EditorSceneManager.ClosePreviewScene(scene);
            Object.DestroyImmediate(sprite);
            Object.DestroyImmediate(material);
            Object.DestroyImmediate(cpu);
            Object.DestroyImmediate(a);
            Object.DestroyImmediate(b);
            RenderTexture.active=previous;
            GL.sRGBWrite=srgb;
            RenderTexture.ReleaseTemporary(target);
            RenderTexture.ReleaseTemporary(frameA);
            RenderTexture.ReleaseTemporary(frameB);
            if (File.Exists(asset)) AssetDatabase.DeleteAsset(asset);
        }

        Color[] Read(RenderTexture rt)
        {
            RenderTexture.active=rt;
            cpu.ReadPixels(new Rect(0,0,W,H),0,0,false);
            return cpu.GetPixels();
        }

        void SaveImage(Color[] pixels, string name)
        {
            var png = new Texture2D(W,H,TextureFormat.RGBA32,false,true);
            try
            {
                var display = new Color[pixels.Length];
                for(int j=0;j<pixels.Length;j++)
                {
                    var p = pixels[j] + new Color(.018f,.025f,.035f,0)*(1-pixels[j].a);
                    display[j] = new Color(p.r,p.g,p.b,1).gamma;
                }
                png.SetPixels(display);
                png.Apply();
                File.WriteAllBytes(Path.Combine(Output,name+".png"),png.EncodeToPNG());
            }
            finally { Object.DestroyImmediate(png); }
        }
    }
}
