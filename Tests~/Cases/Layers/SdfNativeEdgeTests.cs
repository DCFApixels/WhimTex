using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using DCFApixels.WhimTex;
using Unity.Collections;
using UnityEngine;
using WhimTex.Tests;

public static class SdfNativeEdgeTests
{
    static readonly MethodInfo compute = typeof(SDFLayerBehaviour).GetMethod("ComputeSourceDistance",
        BindingFlags.Static | BindingFlags.NonPublic);
    const byte Threshold = 120;

    static void Compute(NativeArray<Color32> pixels, NativeArray<float> field, int w, int h, Vector2 offset,
        SDFLayerBehaviour.SourceEdges edge) => compute.Invoke(null, new object[] { pixels, field, w, h, Threshold, 0,
            DistanceMetric.EuclideanAntialiased, offset, edge });

    public static string Run() => TestContext.Run("Round AA source borders and subpixel sampling", t =>
    {
        foreach (Vector2Int size in new[] {new Vector2Int(13,9), new Vector2Int(1,7), new Vector2Int(8,1)})
        {
            int w=size.x, h=size.y;
            using var pixels = new NativeArray<Color32>(w*h, Allocator.TempJob);
            using var field = new NativeArray<float>(w*h, Allocator.TempJob);
            var write = pixels;
            for (int y=0;y<h;y++) for (int x=0;x<w;x++)
                write[y*w+x] = new Color32(0,0,0,(byte)((x*83 + y*149 + x*y*11 + 97)%256));
            foreach (SDFLayerBehaviour.SourceEdges edge in Enum.GetValues(typeof(SDFLayerBehaviour.SourceEdges)))
            {
                // Use analytic distances to every threshold crossing between adjacent texel centres.
                // Extend beyond all queries plus a full image period in both axes.
                var crossings = new List<Vector2>();
                int Value(int x, int y)
                {
                    int Index(int i, int n)
                    {
                        if (edge == SDFLayerBehaviour.SourceEdges.Repeat) return (i%n+n)%n;
                        if (edge == SDFLayerBehaviour.SourceEdges.Mirror)
                        {
                            int p = (i%(2*n)+2*n)%(2*n);
                            return p<n ? p : 2*n-1-p;
                        }
                        return Mathf.Clamp(i,0,n-1);
                    }
                    if (edge == SDFLayerBehaviour.SourceEdges.Transparent && (x<0||x>=w||y<0||y>=h)) return 0;
                    return pixels[Index(y,h)*w+Index(x,w)].a;
                }
                for (int y=-32;y<=h+32;y++) for (int x=-32;x<=w+32;x++)
                {
                    int a=Value(x,y), b=Value(x+1,y), c=Value(x,y+1);
                    if ((a>Threshold)!=(b>Threshold)) crossings.Add(new Vector2(x+(Threshold-a)/(float)(b-a),y));
                    if ((a>Threshold)!=(c>Threshold)) crossings.Add(new Vector2(x,y+(Threshold-a)/(float)(c-a)));
                }
                var exact = new Dictionary<Vector2Int,float>();
                float Distance(int x,int y)
                {
                    var key=new Vector2Int(x,y);
                    if (exact.TryGetValue(key,out float answer)) return answer;
                    float squared=float.PositiveInfinity;
                    foreach (Vector2 point in crossings) squared=Mathf.Min(squared, (point-(Vector2)key).sqrMagnitude);
                    answer=Mathf.Sqrt(squared)*(Value(x,y)>Threshold ? -1 : 1);
                    exact.Add(key,answer);
                    return answer;
                }
                foreach (Vector2 offset in new[] {Vector2.zero, new Vector2(1e-8f,1e-8f), new Vector2(.375f,-.75f), new Vector2(-9.25f,6.625f)})
                {
                    Compute(pixels,field,w,h,offset,edge);
                    float worst=0;
                    for (int y=0;y<h;y++) for (int x=0;x<w;x++)
                    {
                        float qx=x-offset.x, qy=y-offset.y;
                        int ix=Mathf.FloorToInt(qx), iy=Mathf.FloorToInt(qy);
                        float lo=Mathf.Lerp(Distance(ix,iy),Distance(ix+1,iy),qx-ix);
                        float hi=Mathf.Lerp(Distance(ix,iy+1),Distance(ix+1,iy+1),qx-ix);
                        worst=Mathf.Max(worst,Mathf.Abs(Mathf.Lerp(lo,hi,qy-iy)-field[y*w+x]));
                    }
                    t.Near(0,worst,.0002,"All pixels "+size+" "+edge+" offset "+offset);
                }
            }
        }
    });

    // This optional kernel test has no GPU allocation and performs no readback. The viewport test
    // separately covers real composition and presentation. Only run with sufficient available RAM.
    public static string Large() => TestContext.Run("Full 8192 squared Round AA kernel with a periodic seam", t =>
    {
        const int side=8192, row=side/2;
        using var mask=new NativeArray<Color32>(side*side,Allocator.Persistent);
        using var field=new NativeArray<float>(side*side,Allocator.Persistent,NativeArrayOptions.UninitializedMemory);
        var write=mask;
        for (int y=row-4;y<=row+4;y++) write[y*side]=new Color32(0,0,0,255);
        var watch=Stopwatch.StartNew();
        Compute(mask,field,side,side,Vector2.zero,SDFLayerBehaviour.SourceEdges.Repeat);
        watch.Stop();
        float fraction=Threshold/255f;
        t.Near(-(1-fraction),field[row*side],.001,"Native seam pixel interior");
        t.Near(fraction,field[row*side+side-1],.001,"Last column sees feature across periodic seam");
        t.Near(4096-(1-fraction),field[row*side+4096],.003,"Unbounded distance at farthest column");
        string path=Path.Combine(Application.dataPath,"../Temp/WhimTex/distance-fields/native-round-8k.txt");
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllText(path,"CPU Round AA 8192x8192 Repeat; wall (includes immediate job completion) "+
            watch.Elapsed.TotalMilliseconds.ToString("0.0",CultureInfo.InvariantCulture)+" ms.\n"+
            "Input RGBA8 + output RFloat = 512 MiB excluding private workspace. No GPU or document buffers in this measurement.\n");
    });
}
