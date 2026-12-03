using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;
using DCFApixels.WhimTex;
using DCFApixels.WhimTex.Storage;
using WhimTex.Tests;

public static partial class DocumentVersioningTests
{
    // Exercise nested record contracts directly without bypassing validation in document loading.
    static object LargeRecordRoundtrip(string name,object data)
    {
        var type=RasterType(name);var record=Activator.CreateInstance(type,Instance,null,new[]{data},null);
        var schema=type.GetProperty("Schema",BindingFlags.Static|BindingFlags.NonPublic)?.GetValue(null)
            ?? type.GetField("Schema",BindingFlags.Static|BindingFlags.NonPublic)?.GetValue(null)
            ?? throw new MissingMemberException(type.FullName,"Schema");
        var codec=new StorageSerializer(new StorageRegistry().Seal(),new StorageLimits(maxItems:65536,maxBytes:64*1024*1024,maxDepth:256));
        using var stream=new MemoryStream();
        Invoke(Array.Find(typeof(StorageSerializer).GetMethods(),m=>m.Name=="WriteBinary"&&m.GetParameters().Length==3).MakeGenericMethod(type),codec,stream,record,schema);
        stream.Position=0;var loaded=Invoke(Array.Find(typeof(StorageSerializer).GetMethods(),m=>m.Name=="ReadBinary"&&m.GetParameters().Length==2).MakeGenericMethod(type),codec,stream,schema);
        return RasterGet(loaded,"Data");
    }
    public static string RunLargeNested()=>TestContext.Run("Large nested Morph lists and nullable partitions",t=> {
        const int n=65537;
        var knots=Enumerable.Range(0,n).Select(i=>new MorphPathKnot {position=new Vector2(i/(float)n,.25f),smooth=i%2==0}).ToList();
        var path=new MorphGuidePath {from=knots,to=knots,marks=Enumerable.Range(0,n).Select(i=>new Vector2((i+1f)/(n+1),(i+1f)/(n+1))).ToList()};
        var read=(MorphGuidePath)LargeRecordRoundtrip("LayerDataStorage+MorphGuidePathRecord",path);
        t.Equal(n,read.from.Count,"From knots");t.Equal(n,read.to.Count,"To knots");t.Equal(n,read.marks.Count,"Guide marks");
        t.True(read.from.Select(v=>v.position).SequenceEqual(knots.Select(v=>v.position)) && read.to.Select(v=>v.smooth).SequenceEqual(knots.Select(v=>v.smooth)) && read.marks.SequenceEqual(path.marks),"Every nested knot/mark in order");
        // Sparse records pin null items across chunk boundaries independently of owner validity rules.
        var transition=new MorphTransition {
            anchors=Enumerable.Repeat<MorphAnchor>(null,n).ToList(),nodes=Enumerable.Repeat<MorphGuideNode>(null,n).ToList(),
            segments=Enumerable.Repeat<MorphSegment>(null,n).ToList(),guides=Enumerable.Repeat<MorphGuidePath>(null,n).ToList()};
        transition.anchors[n-1]=new MorphAnchor {from=new Vector2(.1f,.2f)};
        transition.nodes[n-1]=new MorphGuideNode {to=new Vector2(.3f,.4f)};
        transition.segments[n-1]=new MorphSegment {marks=null};
        transition.guides[n-1]=new MorphGuidePath {from=null,to=new List<MorphPathKnot>()};
        var tr=(MorphTransition)LargeRecordRoundtrip("LayerDataStorage+MorphTransitionRecord",transition);
        t.Equal(n,tr.anchors.Count,"Anchors");t.Equal(n,tr.nodes.Count,"Nodes");t.Equal(n,tr.segments.Count,"Segments");t.Equal(n,tr.guides.Count,"Guides");
        t.True(tr.anchors.Take(n-1).All(v=>v==null) && tr.nodes.Take(n-1).All(v=>v==null) && tr.segments.Take(n-1).All(v=>v==null) && tr.guides.Take(n-1).All(v=>v==null),"Null records are preserved");
        t.Equal(transition.anchors[n-1].from,tr.anchors[n-1].from,"Anchor tail");t.Equal(transition.nodes[n-1].to,tr.nodes[n-1].to,"Node tail");
        path.to=null;path.marks.Clear();read=(MorphGuidePath)LargeRecordRoundtrip("LayerDataStorage+MorphGuidePathRecord",path);
        t.True(read.to==null && read.marks!=null && read.marks.Count==0,"Null and empty sequences remain distinct in v2");
    });
    public static string RunLargeBrush()=>TestContext.Run("Drawing with more than 65536 shader parameters uses typed records",t=> {
        using var owned=new Owned();var doc=owned.Track(ScriptableObject.CreateInstance<WhimTexDocument>());doc.width=8;doc.height=8;
        var drawing=new DrawingLayerBehaviour();var dynamics=RasterDynamics(null);var parameters=(IList)RasterGet(dynamics,"hlslParameters");parameters.Clear();
        for(int i=0;i<65537;i++)parameters.Add(new ShaderParameter {id="p"+i,name="_P"+i,floatValue=i%113});
        RasterSet(drawing,"brushDynamics",dynamics);Add(doc.layers,drawing,"Large brush");Call(doc,"NormalizeModel");
        using var c=new WhimTexDocumentContainer();var bytes=RasterWrite(doc,c);var records=Storage("ReadRecords",bytes);
        var generator=RasterGet(((Array)RasterGet(records,"Layers")).GetValue(0),"Generator");
        t.True(!generator.GetType().Name.Contains("JsonBehaviour"),"Drawing remains typed");
        var loaded=owned.Track(RasterRead(bytes,c));var values=(IList)RasterGet(RasterGet((DrawingLayerBehaviour)loaded.layers[0].Behaviour,"brushDynamics"),"hlslParameters");
        t.Equal(65537,values.Count,"All brush parameters restored");bool same=true;
        for(int i=0;i<values.Count;i++){var p=(ShaderParameter)values[i];same &= p.id=="p"+i && p.name=="_P"+i && p.floatValue==i%113;}
        t.True(same,"Every parameter value and stable ID");
    });
}
