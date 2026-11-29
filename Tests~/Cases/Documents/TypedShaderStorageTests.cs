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

public static class TypedShaderStorageTests
{
    const string Folder = "Temp/WhimTex/TypedShaderStorage";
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
        ShaderProgram Program(int index)
        {
            var p = new ShaderProgram { mode = index % 2 == 0 ? ShaderProgramMode.Code : ShaderProgramMode.Graph,
                draftCode = "float4 ApplyFX(float4 c) { return c; }", workingCode = "float4 ApplyFX(float4 c) { return c * 0.75; }" };
            for (int n = 0; n < 8; n++)
            {
                ShaderParameter Parameter(float offset) => new ShaderParameter { id = Guid.NewGuid().ToString("N"), name = "_Value" + n,
                    type = ShaderParameterType.Float, floatValue = n * .125f + offset,
                    colorValue = new Color(.125f, 2.5f, -.25f, .625f), vectorValue = new Vector4(1,2,3,4),
                    hasMinimum = true, hasMaximum = true, minimum = -4, maximum = 8, pixelUnits = n % 3 == 0,
                    controls = new List<ShaderParameterControl> { new ShaderParameterControl { label = "Value " + n,
                        tooltip = "Retained metadata", headers = new[] { "Settings" }, optionNames = new[] { "A", "B" },
                        optionValues = new[] { 0d, 2.5d }, containers = new[] { new ShaderLayoutContainer { kind = ShaderContainerKind.Group, id = 2, title = "Settings" } },
                        enableIf = new[] { new ShaderEnableCondition { parameter = "_Value0", value = 1 } } } } };
                p.draftCodeParameters.Add(Parameter(index)); p.workingCodeParameters.Add(Parameter(index + .5f));
            }
            Call(Model("ShaderGraphParameterLayout"), "Normalize", p.draftGraph);
            return p;
        }
        for (int i = 0; i < 4; i++)
        {
            LayerBehaviour behaviour = i % 2 == 0 ? new ColorFillLayerBehaviour { color = new Color(.125f*i,.25f,.5f,.75f) }
                : new ShaderLayerBehaviour { program = Program(i) };
            var layer = new Layer(behaviour) { layerName = "Shader owner " + i, opacity = .75f };
            var fx = ScriptableObject.CreateInstance<ShaderFX>(); fx.hideFlags = HideFlags.HideAndDontSave;
            Call(fx, "RestoreStorage", Guid.NewGuid().ToString("N"), "FX " + i, i % 3 != 0, Program(i));
            layer.fx.Add(fx); doc.layers.Add(layer); Call(doc, "AdoptAgentShaderFX", fx, null);
        }
        Call(doc, "NormalizeModel"); return doc;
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
        ProfilerRecorder events = new ProfilerRecorder(ProfilerCategory.Internal, "GC.Alloc", 1048576, ProfilerRecorderOptions.CollectOnlyOnCurrentThread);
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
    public static string Before() => Benchmark("before-fx");
    public static string After() => Benchmark("after-fx");
    public static string ColdBefore() => ColdRead("before-fx");
    public static string ColdAfter() => ColdRead("after-fx");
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
