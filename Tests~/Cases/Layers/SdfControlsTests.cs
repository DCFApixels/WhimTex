using System;
using System.Collections.Generic;
using System.Reflection;
using System.IO;
using Unity.Collections;
using UnityEngine;
using DCFApixels.WhimTex;

public static class SdfControlsTests
{
    // Use the product PNG path: composed/readback textures contain linear float pixels.
    static byte[] EncodePng(UnityEngine.Texture2D texture)
    {
        var assembly = typeof(DCFApixels.WhimTex.WhimTexDocument).Assembly;
        var encoder = assembly.GetType("DCFApixels.WhimTex.WhimTexRasterEncoder", true);
        var format = System.Enum.Parse(assembly.GetType("DCFApixels.WhimTex.RasterImageFormat", true), "Png");
        return (byte[])encoder.GetMethod("Encode", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)
            .Invoke(null, new object[] { texture, format, 95, UnityEngine.Texture2D.EXRFlags.CompressZIP });
    }

    // Support: Tests~/Framework/TestApi.cs and Framework/Unity/UnityCFixture.cs.
    const BindingFlags F = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
    static string ExecuteMain()
    {
        int checks=0;
        void Check(bool ok,string text) { WhimTex.Tests.UnityC.FixtureContext.Context.True(ok, text); checks++; }
        const int w=8,h=7;
        using var pixelOwner=new NativeArray<Color32>(w*h,Allocator.TempJob);
        var pixels=pixelOwner;
        using var output=new NativeArray<float>(w*h,Allocator.TempJob);
        bool Original(int x,int y)=> (x<3 && y>=2 && y<=5) || (x==6 && y==1);
        for(int y=0;y<h;y++)for(int x=0;x<w;x++)pixels[y*w+x]=new Color32(255,255,255,(byte)(Original(x,y)?255:0));
        int Wrap(int p,int n)=>((p%n)+n)%n;
        int Mirror(int p,int n) {p=Wrap(p,2*n);return p<n?p:2*n-1-p;}
        bool Sample(int x,int y,int mode)
        {
            if(mode==0 && (x<0||y<0||x>=w||y>=h))return false;
            if(mode==2)return Original(Wrap(x,w),Wrap(y,h));
            if(mode==3)return Original(Mirror(x,w),Mirror(y,h));
            return Original(Mathf.Clamp(x,0,w-1),Mathf.Clamp(y,0,h-1));
        }
        var compute=typeof(SDFLayerBehaviour).GetMethod("ComputeSourceDistance",F);
        for(int mode=0;mode<4;mode++)
        {
            // Independent threshold intersections of the declared binary fixture. The AA
            // contour lies between pixel centers; nearest opposite center is not its distance.
            var contour = new List<Vector2>();
            for(int yy=-32;yy<=32;yy++)for(int xx=-32;xx<=32;xx++)
            {
                bool a=Sample(xx,yy,mode);
                float fraction=a ? 127f/255f : 128f/255f;
                if(a!=Sample(xx+1,yy,mode))contour.Add(new Vector2(xx+fraction,yy));
                if(a!=Sample(xx,yy+1,mode))contour.Add(new Vector2(xx,yy+fraction));
            }
            Check(contour.Count>0,"Declared source-edge fixture has threshold crossings: "+mode);
            foreach(var shift in new[]{Vector2.zero,new Vector2(3,-2),new Vector2(-11,9)})
            {
                compute.Invoke(null,new object[]{pixels,output,w,h,(byte)128,0,DistanceMetric.EuclideanAntialiased,shift,(SDFLayerBehaviour.SourceEdges)mode});
                for(int y=0;y<h;y++)for(int x=0;x<w;x++)
                {
                    int qx=x-(int)shift.x,qy=y-(int)shift.y;bool inside=Sample(qx,qy,mode);float best=float.PositiveInfinity;
                    foreach(var p in contour)best=Mathf.Min(best,(p.x-qx)*(p.x-qx)+(p.y-qy)*(p.y-qy));
                    float expected=Mathf.Sqrt(best)*(inside?-1:1);
                    Check(Mathf.Abs(output[y*w+x]-expected)<.001,$"AA boundary {mode} {shift} at {x},{y}: {output[y*w+x]} != {expected}");
                }
            }
        }
        object Read(string json)=>typeof(WhimTexApi).GetMethod("ReadProceduralClipboard",F).Invoke(null,new object[]{json,128,128});
        const string json="{\"format\":\"whimtex.document\",\"documentVersion\":1,\"layers\":[{\"id\":\"sdf\",\"behaviour\":{\"type\":\"whimtex.sdf\",\"data\":{\"inputMode\":\"Specific\",\"targetLayerId\":\"shape\",\"sourceOffset\":[4,-3],\"sourceEdges\":\"Repeat\",\"contourOffset\":3,\"insideDistance\":8,\"outsideDistance\":24}}},{\"id\":\"shape\",\"enabled\":false,\"behaviour\":{\"type\":\"whimtex.shape\",\"data\":{\"kind\":\"Ellipse\"}},\"transform\":{\"scale\":{\"x\":0.5,\"y\":0.5}}}]}";
        using var data=(IDisposable)Read(json);
        var doc=(WhimTexDocument)data.GetType().GetField("Document",F).GetValue(data);
        string exported=(string)typeof(WhimTexApi).GetMethod("WritePortableClipboard",F).Invoke(null,new object[]{doc,doc.layers});
        using var copy=(IDisposable)Read(exported);
        var copied=(WhimTexDocument)copy.GetType().GetField("Document",F).GetValue(copy);
        var sdf=(SDFLayerBehaviour)copied.layers[0].Behaviour;
        Check(sdf.metric == DistanceMetric.EuclideanAntialiased, "JSON without metric defaults to Round AA");
        Check(Math.Abs(sdf.miterLimit - 4f) < .0001f, "JSON without miter limit defaults to 4");
        Check(sdf.encoding == SDFLayerBehaviour.OutputEncoding.Gradient, "Default Gradient output");
        Check(WhimTexApi.Describe().Contains("sdfEncodings"), "Output choices discoverable");
        foreach (var outputMode in new[] { "LinearData", "Gradient" })
        {
            string request = "{\"format\":\"whimtex.document\",\"documentVersion\":1,\"layers\":[{\"id\":\"sdf\",\"behaviour\":{\"type\":\"whimtex.sdf\",\"data\":{\"encoding\":\"" + outputMode + "\"}}}]}";
            using var parsed = (IDisposable)Read(request);
            var parsedDoc = (WhimTexDocument)parsed.GetType().GetField("Document",F).GetValue(parsed);
            Check(((SDFLayerBehaviour)parsedDoc.layers[0].Behaviour).encoding.ToString() == outputMode, "Explicit output accepted: " + outputMode);
        }
        bool rejected = false;
        try { using var invalid = (IDisposable)Read("{\"format\":\"whimtex.document\",\"documentVersion\":1,\"layers\":[{\"id\":\"sdf\",\"behaviour\":{\"type\":\"whimtex.sdf\",\"data\":{\"encoding\":\"ColorValues\"}}}]}"); }
        catch (TargetInvocationException e) { rejected = e.GetBaseException() is WhimTexDocumentException; }
        Check(rejected, "ColorValues is not an SDF output");
        Check(sdf.sourceOffset==new Vector2(4,-3)&&sdf.sourceEdges==SDFLayerBehaviour.SourceEdges.Repeat&&sdf.contourOffset==3&&sdf.insideDistance==8&&sdf.outsideDistance==24,"clipboard controls roundtrip");
        var texture=copied.ComposeCanvas();
        try
        {
            foreach(var p in texture.GetPixels())Check(!float.IsNaN(p.r)&&!float.IsInfinity(p.r),"finite render");
            System.IO.Directory.CreateDirectory(WhimTex.Tests.UnityC.FixtureContext.Scope.Temp);File.WriteAllBytes(WhimTex.Tests.UnityC.FixtureContext.Scope.Temp + "/sdf-controls.png",EncodePng(texture));
        }
        finally{WhimTex.Tests.UnityC.FixtureContext.Scope.Destroy(texture);}
        sdf.profile=AnimationCurve.Linear(0,1,1,1);
        texture=copied.ComposeCanvas();
        try {var colors=texture.GetPixels();foreach(var c in colors)Check(Mathf.Abs(c.r-colors[0].r)<.002,"constant profile");}
        finally{WhimTex.Tests.UnityC.FixtureContext.Scope.Destroy(texture);}
        return "PASS: "+checks+" SDF boundaries, offsets, clipboard, rendering and profile checks.";
    }

    public static string Main() => WhimTex.Tests.UnityC.FixtureContext.Run("SdfControlsTests.Main", () => { ExecuteMain(); });
}
