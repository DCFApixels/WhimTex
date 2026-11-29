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

public static class TypedBehaviourStorageTests
{
    const string Folder = "Temp/WhimTex/TypedBehaviourStorage";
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
    public static WhimTexDocument Fixture(int copies = 3, int only = -1)
    {
        var doc=ScriptableObject.CreateInstance<WhimTexDocument>();
        doc.hideFlags=HideFlags.HideAndDontSave; doc.width=32; doc.height=24; doc.outputSrgb=false;
        for(int c=0;c<copies;c++)for(int i=0;i<9;i++)
        {
            if(only>=0 && i!=only)continue;
            LayerBehaviour value=i switch {
                0 => new GradientLayerBehaviour {gradientType=GradientLayerBehaviour.GradientType.Mesh,circularRepetitions=2.5f,circularStartAngle=37},
                1 => Shape(), 2 => new GroupLayerBehaviour(),
                3 => new BooleanGroupLayerBehaviour(),
                4 => new MorphGroupLayerBehaviour {mode=MorphMode.Vector,preserveGeometry=true,visibilityMask=false},
                5 => new BlurLayerBehaviour {mode=BlurType.Linear,radius=3.5f,distance=4,angle=27,arc=31},
                6 => new SharpenLayerBehaviour {algorithm=SharpenLayerBehaviour.Algorithm.Adaptive,strength=.7f,radius=2.5f,threshold=.03f,noiseReduction=.2f,haloSuppression=.4f},
                7 => new NormalMapLayerBehaviour {sourceChannel=NormalMapLayerBehaviour.HeightChannel.Red,strength=2.5f,flipY=true,mediumRadius=3,largeRadius=5},
                _ => new MakeSeamlessLayerBehaviour {mode=MakeSeamlessLayerBehaviour.SeamlessMode.OffsetBlend,offsetSeamCorrection=false,quiltingSeed=1337,processAlpha=false}
            };
            if(value is GradientLayerBehaviour g) {
                g.mesh=MeshGradient.Create(g.gradient,2,2);g.mesh.nodeModes[0]=MeshGradientNodeMode.Corner;
                g.mesh.positions[5]+=new Vector2(.03f,-.02f);
                g.freeform.points[0]=new FreeformGradientPoint(new Vector2(.1f,.4f),new Color(2,.3f,.5f,.6f),.42f);
            }
            var layer=new Layer(value) {layerName="Typed owner "+c+"/"+i,opacity=.85f};
            if(i>=2 && i<=4) {
                var first=new Layer(Shape()) {layerName="First"};var second=new Layer(Shape()) {layerName="Second"};
                Call(first,"AssignNewId");Call(second,"AssignNewId");
                second.transform.position=new Double2(.6,.4);second.transform.scale=new Double2(.65,.7);
                layer.children.Add(first);layer.children.Add(second);
                if(value is BooleanGroupLayerBehaviour boolean) { boolean.style.fillMode=VectorFillMode.RadialGradient;boolean.style.stroke=true;boolean.style.dashPattern=new List<float> {2,1}; }
                if(value is MorphGroupLayerBehaviour morph) {
                    morph.transitions.Add(new MorphTransition {fromId=first.Id,toId=second.Id,duration=1.7f,
                        anchors=new List<MorphAnchor> {new MorphAnchor {from=new Vector2(.2f,.3f),to=new Vector2(.3f,.4f),radius=.2f,correction=MorphGuideCorrection.Create(MorphCorrectionMode.MatchTone)}},
                        segments=new List<MorphSegment> {new MorphSegment {fromStart=new Vector2(.1f,.2f),fromEnd=new Vector2(.8f,.7f),toStart=new Vector2(.2f,.2f),toEnd=new Vector2(.7f,.8f),radius=.25f,bezier=true,fromOut=new Vector2(.1f,0),toIn=new Vector2(-.05f,.02f),marks=new List<Vector2> {new Vector2(.4f,.5f)}}} });
                }
            }
            if(value is TargetedLayerBehaviour targeted) {
                var input=new Layer(Shape()) {layerName="Input "+c+"/"+i};doc.layers.Add(input);
                Call(input,"AssignNewId");
                targeted.inputMode=EffectInputMode.Specific;targeted.TargetLayerId=input.Id;
            }
            doc.layers.Add(layer);
        }
        Call(doc,"NormalizeModel");return doc;
    }
    static ShapeLayerBehaviour Shape() => new ShapeLayerBehaviour {
        kind=ShapeLayerBehaviour.ShapeKind.Polygon,fillMode=VectorFillMode.RadialGradient,
        gradientStart=new Vector2(.3f,.4f),gradientEnd=new Vector2(.85f,.7f),gradientRepetitions=1.7f,
        stroke=true,strokeMode=VectorFillMode.Freeform,strokeWidth=1.5f,strokeGradientRepetitions=2.25f,
        dashPattern=new List<float> {2,1},dashOffset=.25f,feather=.3f,outerCorner=new ShapeLayerBehaviour.Corner(.12f),
        rectangleCorners=new[] {new ShapeLayerBehaviour.Corner(.1f),new ShapeLayerBehaviour.Corner(.2f),new ShapeLayerBehaviour.Corner(.3f),new ShapeLayerBehaviour.Corner(.4f)} };
    public static string RenderBefore() => TestContext.Run("Frozen behaviour rendering before typed transfer",t=> {
        Directory.CreateDirectory(Folder);
        for(int i=0;i<9;i++) {
            string path=Folder+"/render-"+i;
            if(File.Exists(path+".rgba"))throw new IOException("Refusing to replace render evidence.");
            var doc=Fixture(1,i);Texture2D image=null;
            try {
                image=doc.ComposeCanvas();var pixels=image.GetPixels();
                using(var stream=File.Create(path+".rgba"))using(var writer=new BinaryWriter(stream))
                    foreach(var p in pixels) {writer.Write(p.r);writer.Write(p.g);writer.Write(p.b);writer.Write(p.a);}
                using var container=new WhimTexDocumentContainer();
                File.WriteAllBytes(path+".bin",Write(doc,container));File.WriteAllText(path+"-model.json",Full(doc));
                t.Equal(0,container.Names.Count,"Fixture has no external blocks");
            } finally { if(image!=null)Object.DestroyImmediate(image);Object.DestroyImmediate(doc); }
        }
    });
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
            if (allocated < 0 || events.Count >= events.Capacity) throw new IOException("Allocation interval overflowed.");
            return new Sample { ms=watch.Elapsed.TotalMilliseconds, allocationBytes=allocated, allocationEvents=events.Count };
        }
        public void Dispose() { events.Dispose(); bytes.Dispose(); }
    }
    public static string Before() => Benchmark("before-behaviours");
    public static string After() => Benchmark("after-behaviours-checked");
    public static string ColdBefore() => ColdRead("before-behaviours");
    public static string ColdAfter() => ColdRead("after-behaviours-checked", "");
    static string Benchmark(string label) => TestContext.Run("Typed owner storage measurements: " + label, t =>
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
            File.WriteAllBytes(path+".bin",bytes); File.WriteAllText(path+"-model.json",expected);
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
        using var container=new WhimTexDocumentContainer(); using var meter=new Meter();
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
