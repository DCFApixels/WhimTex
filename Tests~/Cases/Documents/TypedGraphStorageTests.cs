using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using Unity.Profiling;
using UnityEditor;
using UnityEngine;
using DCFApixels.WhimTex;
using WhimTex.Tests;
using Object = UnityEngine.Object;

public static class TypedGraphStorageTests
{
    const string Folder = "Temp/WhimTex/TypedGraphStorage";
    const BindingFlags Flags = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    static Type Model(string name) => typeof(WhimTexDocument).Assembly.GetType("DCFApixels.WhimTex." + name, true);
    static object Call(object target, string method, params object[] args)
    {
        var type = target as Type ?? target.GetType();
        try { return type.GetMethod(method, Flags).Invoke(target is Type ? null : target, args); }
        catch (TargetInvocationException error) when (error.InnerException != null)
        { System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(error.InnerException).Throw(); throw; }
    }
    static byte[] Write(WhimTexDocument document, WhimTexDocumentContainer container)
        => (byte[])Call(Model("WhimTexDocumentSerializer"), "Serialize", document, container);
    static WhimTexDocument Read(byte[] bytes, WhimTexDocumentContainer container)
    {
        object value = Call(Model("WhimTexDocumentSerializer"), "Deserialize", bytes, container, typeof(WhimTexDocument), null, false);
        return (WhimTexDocument)value.GetType().GetProperty("Model", Flags).GetValue(value);
    }
    static WhimTexDocument Fixture()
    {
        var doc = ScriptableObject.CreateInstance<WhimTexDocument>();
        doc.hideFlags = HideFlags.HideAndDontSave; doc.width = 32; doc.height = 24;
        var draft = Graph(48);
        var working = (ShaderGraph)Call(Model("ShaderProgramStorage"), "CopyWorkingGraph", draft);
        working.parameters[0].colorValue = new Color(.125f, .375f, .625f, .75f);
        var program = new ShaderProgram { mode = ShaderProgramMode.Graph, draftGraph = draft, workingGraph = working };
        doc.layers.Add(new Layer(new ShaderLayerBehaviour { program = program }) { layerName = "Graph storage fixture" });
        Call(doc, "NormalizeModel"); return doc;
    }
    static ShaderGraphNode Node(ShaderGraphNodeKind kind, int index)
        => (ShaderGraphNode)Call(Model("ShaderGraphNodes"), "Create", kind, new Vector2(index*32, index%7*48));
    static ShaderGraph Graph(int count)
    {
        var graph = ShaderGraph.CreateDefault();
        graph.parameters[0].colorValue = new Color(.2f,.4f,.6f,.8f);
        graph.parameters[0].controls.Add(new ShaderParameterControl { label="Tint", tooltip="Stored metadata" });
        var output=graph.nodes[1]; string previous=graph.nodes[0].id;
        graph.edges.Clear();
        for(int i=0;i<count;i++)
        {
            var node=Node(i%2==0 ? ShaderGraphNodeKind.Add : ShaderGraphNodeKind.Multiply,i);
            node.previewExpanded=i%3!=0; node.previewHeight=i%5==0; node.previewOutput="Out";
            node.FindInput("B").value=new Vector4(i%2==0 ? .001f : .99f,0,0,0);
            graph.nodes.Add(node); graph.edges.Add(new ShaderGraphEdge { outputNode=previous,inputNode=node.id,inputPort="A" }); previous=node.id;
        }
        graph.edges.Add(new ShaderGraphEdge { outputNode=previous,inputNode=output.id,inputPort="RGBA" });
        foreach(var kind in new[] { ShaderGraphNodeKind.PerlinNoise, ShaderGraphNodeKind.GaborNoise, ShaderGraphNodeKind.CellularNoise,
            ShaderGraphNodeKind.Fractal, ShaderGraphNodeKind.Buffer, ShaderGraphNodeKind.CausticsNoise,
            ShaderGraphNodeKind.SampleGradient, ShaderGraphNodeKind.SampleCurve, ShaderGraphNodeKind.ApplyTransform2D,
            ShaderGraphNodeKind.Switch, ShaderGraphNodeKind.Reroute, ShaderGraphNodeKind.Expression })
        {
            var node=Node(kind,graph.nodes.Count); graph.nodes.Add(node);
            if(kind==ShaderGraphNodeKind.CellularNoise) { node.noisePeriodic=true; node.noiseFiltering=true; }
        }
        var begin=Node(ShaderGraphNodeKind.ForBegin,graph.nodes.Count);
        var end=Node(ShaderGraphNodeKind.ForEnd,graph.nodes.Count+1);
        begin.loopPartnerId=end.id;end.loopPartnerId=begin.id;graph.nodes.Add(begin);graph.nodes.Add(end);
        var function=new ShaderGraphFunction { name="Stored function", body="Result = In * 0.75;", draft="Result = In * 0.5;",
            ports=new List<ShaderGraphFunctionPort> {
                new ShaderGraphFunctionPort { name="In",label="Value",type=ShaderGraphValueType.Float },
                new ShaderGraphFunctionPort { name="Result",type=ShaderGraphValueType.Float,direction=ShaderGraphFunctionDirection.Output } },
            draftPorts=new List<ShaderGraphFunctionPort>(),hasDraftPorts=true };
        graph.functions.Add(function);
        var custom=Node(ShaderGraphNodeKind.CustomFunction,graph.nodes.Count);custom.functionId=function.id;graph.nodes.Add(custom);
        var sub=new ShaderGraphSubGraph { name="Retained Sub Graph" };
        var pin=new ShaderGraphInterfacePort { name="Input",type=ShaderGraphValueType.Float,value=Vector4.one };
        var pout=new ShaderGraphInterfacePort { name="Output",type=ShaderGraphValueType.Float };
        sub.inputs.Add(pin);sub.outputs.Add(pout);
        var input=Node(ShaderGraphNodeKind.SubGraphInput,0);input.parameterId=pin.id;
        var result=Node(ShaderGraphNodeKind.SubGraphOutput,1);
        sub.nodes.Add(input);sub.nodes.Add(result);
        sub.edges.Add(new ShaderGraphEdge { outputNode=input.id,inputNode=result.id,inputPort=pout.id });
        graph.subGraphs.Add(sub);
        var call=Node(ShaderGraphNodeKind.SubGraph,graph.nodes.Count);call.subGraphId=sub.id;graph.nodes.Add(call);
        graph.notes.Add(new ShaderGraphNote { title="Storage note", contents="Unicode: граф / 节点",position=new Vector2(25,30),hueShift=35 });
        graph.groups.Add(new ShaderGraphGroup { title="Stored group",elements=new List<string> { graph.nodes[2].id,graph.notes[0].id } });
        graph.parameterLayout.Add(new ShaderGraphParameterItem { kind=ShaderContainerKind.Group,containerId=17,title="Appearance",hideTitle=true,
            children=new List<ShaderGraphParameterItem> { new ShaderGraphParameterItem { id=graph.parameters[0].id,parameterId=graph.parameters[0].id } } });
        graph.Validate(); return graph;
    }
    static string Full(WhimTexDocument document) => WhimTexDocumentJson.Write(document,
        new WhimTexJsonWriteOptions { Mode = WhimTexJsonWriteMode.Full }).Json;
    [Serializable] public struct Sample { public double ms; public long allocationBytes; public int allocationEvents; }
    [Serializable] public sealed class Measurements
    {
        public string label; public int bytes; public Sample firstWrite, firstReadAfterWrite, coldRead;
        public double warmWriteMs, warmReadMs; public Sample warmWriteAllocation, warmReadAllocation;
    }
    sealed class Meter : IDisposable
    {
        ProfilerRecorder events = new ProfilerRecorder(ProfilerCategory.Internal, "GC.Alloc", 2097152, ProfilerRecorderOptions.CollectOnlyOnCurrentThread);
        ProfilerRecorder bytes = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame", 1);
        readonly Stopwatch watch = new Stopwatch(); long initial;
        internal void Start() { if (!events.Valid || !bytes.Valid) throw new IOException("Allocation recorders unavailable."); events.Reset(); events.Start(); initial = bytes.CurrentValue; watch.Restart(); }
        internal Sample Stop()
        {
            watch.Stop(); long allocated = bytes.CurrentValue-initial; events.Stop();
            if (allocated < 0 || events.Count >= events.Capacity) throw new IOException("Allocation interval overflowed: bytes="+allocated+", events="+events.Count+", capacity="+events.Capacity);
            return new Sample { ms=watch.Elapsed.TotalMilliseconds, allocationBytes=allocated, allocationEvents=events.Count };
        }
        public void Dispose() { events.Dispose(); bytes.Dispose(); }
    }
    public static string Before() => Benchmark("before-graph");
    public static string After() => Benchmark("after-graph");
    public static string ColdBefore() => ColdRead("before-graph");
    public static string ColdAfter() => ColdRead("after-graph");
    static string Benchmark(string label) => TestContext.Run("Typed shader storage measurements: " + label, t =>
    {
        Directory.CreateDirectory(Folder);
        string path = Folder + "/" + label;
        if (File.Exists(path+".json")) throw new IOException("Refusing to replace measurement evidence.");
        var document = Fixture(); WhimTexDocument loaded = null;
        using var container = new WhimTexDocumentContainer(); using var meter = new Meter();
        var result = new Measurements { label = label };
        try
        {
            meter.Start(); var bytes = Write(document, container); result.firstWrite = meter.Stop();
            meter.Start(); loaded = Read(bytes, container); result.firstReadAfterWrite = meter.Stop();
            result.bytes = bytes.Length;
            string expected = Full(document);
            t.Equal(expected, Full(loaded), "All owner values survive the production codec");
            Object.DestroyImmediate(loaded); loaded = null;
            var writes = new double[5]; var reads = new double[5]; var watch = new Stopwatch();
            for (int batch=0;batch<5;batch++)
            {
                watch.Restart(); for (int i=0;i<8;i++) Write(document,container); watch.Stop(); writes[batch]=watch.Elapsed.TotalMilliseconds/8;
                double time=0; for (int i=0;i<8;i++) { watch.Restart(); loaded=Read(bytes,container); watch.Stop(); time+=watch.Elapsed.TotalMilliseconds; Object.DestroyImmediate(loaded); loaded=null; }
                reads[batch]=time/8;
            }
            Array.Sort(writes); Array.Sort(reads); result.warmWriteMs=writes[2]; result.warmReadMs=reads[2];
            meter.Start(); Write(document,container); result.warmWriteAllocation=meter.Stop();
            meter.Start(); loaded=Read(bytes,container); result.warmReadAllocation=meter.Stop();
            t.Equal(expected,Full(loaded),"Warm values remain unchanged");
            File.WriteAllBytes(path+".bin",bytes);
            var blockNames = new List<string>(container.Names);
            File.WriteAllLines(path+"-blocks.txt",blockNames);
            for(int i=0;i<blockNames.Count;i++) File.WriteAllBytes(path+"-block-"+i+".bin", container.Get(blockNames[i])); File.WriteAllText(path+"-model.json",expected);
            File.WriteAllText(path+".json", "{\"label\":\""+label+"\",\"bytes\":"+result.bytes+
                ",\"firstWrite\":"+SampleJson(result.firstWrite)+",\"firstReadAfterWrite\":"+SampleJson(result.firstReadAfterWrite)+
                ",\"warmWriteMs\":"+Number(result.warmWriteMs)+",\"warmReadMs\":"+Number(result.warmReadMs)+
                ",\"warmWriteAllocation\":"+SampleJson(result.warmWriteAllocation)+",\"warmReadAllocation\":"+SampleJson(result.warmReadAllocation)+"}");
        }
        finally { if(loaded!=null) Object.DestroyImmediate(loaded); Object.DestroyImmediate(document); }
    });
    static string Number(double value) => value.ToString("R", System.Globalization.CultureInfo.InvariantCulture);
    static string SampleJson(Sample value) => "{\"ms\":"+Number(value.ms)+",\"allocationBytes\":"+value.allocationBytes+",\"allocationEvents\":"+value.allocationEvents+"}";
    static string ColdRead(string label, string suffix = "") => TestContext.Run("First storage read after domain reload: " + label, t =>
    {
        var bytes=File.ReadAllBytes(Folder+"/"+label+".bin");
        using var container=new WhimTexDocumentContainer();
        var names=File.ReadAllLines(Folder+"/"+label+"-blocks.txt");
        for(int i=0;i<names.Length;i++) container.Set(names[i],File.ReadAllBytes(Folder+"/"+label+"-block-"+i+".bin"));
        using var meter=new Meter();
        WhimTexDocument document=null;
        try
        {
            meter.Start(); document=Read(bytes,container); var sample=meter.Stop();
            t.Equal(File.ReadAllText(Folder+"/"+label+"-model.json"),Full(document),"Independent saved bytes restore all values");
            string path=Folder+"/"+label+"-cold-read"+suffix+".json";
            if(File.Exists(path))throw new IOException("Refusing to replace cold evidence.");
            File.WriteAllText(path,SampleJson(sample));
        }
        finally { if(document!=null) Object.DestroyImmediate(document); }
    });
}
