using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEngine;
using DCFApixels.WhimTex;
using WhimTex.Tests;
using Object = UnityEngine.Object;

public static partial class DocumentVersioningTests
{
    const string DirectFolder="Temp/WhimTex/DirectDocumentStorage";
    const string DirectFixtures="Packages/com.dcfapixels.whimtex/Tests~/Fixtures/DirectDocumentV2/";
    public static string DirectContracts()=>TestContext.Run("Direct restoration: wire parity and rejection cleanup",t=> {
        using var owned=new Owned();var manifest=Json.Parse(File.ReadAllText(DirectFixtures+"manifest.json"));
        using(var sha=SHA256.Create())for(int i=0;i<manifest["files"].Count;i++) {
            var f=manifest["files"][i];t.Equal((string)f["sha256"],BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(DirectFixtures+(string)f["file"]))).Replace("-","").ToLowerInvariant(),"Frozen input authentication");
        }
        byte[] bytes=File.ReadAllBytes(DirectFixtures+"before.bin");using var input=WhimTexDocumentContainer.Parse(File.ReadAllBytes(DirectFixtures+"before.container"));
        var doc=owned.Track(RasterRead(bytes,input));SameJson(t,Json.Parse(File.ReadAllText(DirectFixtures+"before-state.json")),Full(doc),"Pre-change model unchanged");
        using var output=new WhimTexDocumentContainer();t.True(bytes.SequenceEqual(RasterWrite(doc,output)),"Exact binary model unchanged");
        object Root()=>Storage("ReadRecords",bytes);
        object LayerAt(object r,int g,int i)=>((Array)RasterGet(((Array)RasterGet(r,"Layers")).GetValue(g),"Children")).GetValue(i);
        object Fx(object r,int g,int i)=>((Array)RasterGet(LayerAt(r,g,i),"TypedEffects")).GetValue(0);
        t.True((bool)RasterStatic("WhimTexDocumentJson","CanReadTypedDocument",Root()),"Current records use the direct path");
        var mixed=Root();var legacyType=StorageAdapter.GetNestedType("JsonBehaviourRecord",System.Reflection.BindingFlags.NonPublic);
        var legacy=Activator.CreateInstance(legacyType,true);
        RasterSet(legacy,"Json",Full(doc)["layers"][0]["children"][0]["behaviour"].ToString());
        RasterSet(LayerAt(mixed,0,0),"Generator",legacy);
        t.True(!(bool)RasterStatic("WhimTexDocumentJson","CanReadTypedDocument",mixed),"Mixed JSON owners retain the migration path");
        SameJson(t,Full(doc),Full(owned.Track(RasterRead((byte[])Storage("EncodeRecords",mixed),input))),"Mixed old and typed owners");
        var historical=Root();RasterSet(LayerAt(historical,0,1),"Effects"," { \"fx\" : [] } ");
        SameJson(t,Full(doc),Full(owned.Track(RasterRead((byte[])Storage("EncodeRecords",historical),input))),"Noncanonical historical FX JSON remains readable");
        foreach(Action<object> corrupt in new Action<object>[] {
            r=>RasterSet(r,"Width",0),r=>RasterSet(r,"PixelScale",float.NaN),r=>RasterSet(r,"WriteMode","invalid"),
            r=>RasterSet(r,"Layers",null),r=>RasterSet(LayerAt(r,0,1),"Id",RasterGet(LayerAt(r,0,0),"Id")),
            r=>RasterSet(Fx(r,0,4),"Id",RasterGet(Fx(r,0,0),"Id")),
            r=>RasterSet(Fx(r,0,0),"FormerIds",new[]{(string)RasterGet(Fx(r,0,0),"Id")}),
            r=>RasterSet(Fx(r,0,0),"FormerIds",null),
            r=>RasterSet(Fx(r,0,0),"Name",null),
            r=>RasterSet(RasterGet(Fx(r,1,0),"Program"),"DraftCodeBlock","missing-source-block")
        }) {
            var record=Root();corrupt(record);var malformed=(byte[])Storage("EncodeRecords",record);
            int docs=Resources.FindObjectsOfTypeAll<WhimTexDocument>().Length, effects=Resources.FindObjectsOfTypeAll<ShaderFX>().Length;
            Throws<Exception>(t,()=>owned.Track(RasterRead(malformed,input)),"Invalid record rejects");
            t.Equal(docs,Resources.FindObjectsOfTypeAll<WhimTexDocument>().Length,"Failure releases documents");
            t.Equal(effects,Resources.FindObjectsOfTypeAll<ShaderFX>().Length,"Failure releases FX");
        }
    });
    static WhimTexDocument DirectFixture(Owned owned)
    {
        var doc=owned.Track(ScriptableObject.CreateInstance<WhimTexDocument>());
        doc.hideFlags=HideFlags.HideAndDontSave;doc.width=32;doc.height=24;
        for(int g=0;g<8;g++) {
            var group=Add(doc.layers,new GroupLayerBehaviour(),"Group "+g);
            for(int i=0;i<16;i++) {
                var layer=Add(group.children,new ColorFillLayerBehaviour {color=new Color(i/16f,g/8f,.5f,.75f)},"Color "+i);
                if(i%4!=0)continue;
                var fx=owned.Track(ScriptableObject.CreateInstance<ShaderFX>());fx.hideFlags=HideFlags.HideAndDontSave;
                var program=new ShaderProgram {draftCode="float4 ApplyFX(float4 c) { return c; }",workingCode="float4 ApplyFX(float4 c) { return c; }"};
                RasterStatic("ShaderGraphParameterLayout","Normalize",program.draftGraph);
                Call(fx,"RestoreStorage",Guid.NewGuid().ToString("N"),"Owned FX",true,program);
                layer.fx.Add(fx);Call(doc,"AdoptAgentShaderFX",fx,null);
            }
        }
        Call(doc,"NormalizeModel");return doc;
    }
    public static string DirectBefore()=>DirectBenchmark("before");
    public static string DirectAfter()=>DirectBenchmark("after");
    static string DirectBenchmark(string label)=>TestContext.Run("Direct document restore "+label,t=> {
        Directory.CreateDirectory(DirectFolder);string path=DirectFolder+"/"+label;
        if(File.Exists(path+".json"))throw new IOException("Refusing to replace measurements");
        using var owned=new Owned();var doc=DirectFixture(owned);using var container=new WhimTexDocumentContainer();using var meter=new RasterMeter();
        meter.Start();var data=RasterWrite(doc,container);var firstWrite=meter.Stop();
        meter.Start();var loaded=RasterRead(data,container);var firstRead=meter.Stop();
        var expected=Full(doc);try {SameJson(t,expected,Full(loaded),"All values and independent FX");}finally{Object.DestroyImmediate(loaded);}
        var timer=new Stopwatch();double[] write=new double[5],read=new double[5];
        for(int b=0;b<5;b++)for(int i=0;i<8;i++) {
            timer.Restart();RasterWrite(doc,container);timer.Stop();write[b]+=timer.Elapsed.TotalMilliseconds/8;
            timer.Restart();loaded=RasterRead(data,container);timer.Stop();read[b]+=timer.Elapsed.TotalMilliseconds/8;Object.DestroyImmediate(loaded);
        }
        Array.Sort(write);Array.Sort(read);
        meter.Start();RasterWrite(doc,container);var wa=meter.Stop();meter.Start();loaded=RasterRead(data,container);var ra=meter.Stop();
        try {SameJson(t,expected,Full(loaded),"Repeated read");}finally{Object.DestroyImmediate(loaded);}
        Json Sample(RasterSample s){var j=Json.Parse("{}");j["ms"]=s.ms;j["bytes"]=(double)s.bytes;j["events"]=s.events;return j;}
        var report=Json.Parse("{}");report["bytes"]=data.Length;report["warmWriteMs"]=write[2];report["warmReadMs"]=read[2];
        report["firstWrite"]=Sample(firstWrite);report["firstRead"]=Sample(firstRead);report["writeAlloc"]=Sample(wa);report["readAlloc"]=Sample(ra);
        File.WriteAllText(path+".json",report.ToString());File.WriteAllBytes(path+".bin",data);
        File.WriteAllBytes(path+".container",container.Serialize());File.WriteAllText(path+"-state.json",expected.ToString());
    });
}
