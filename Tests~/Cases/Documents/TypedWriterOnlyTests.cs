using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using System.Security.Cryptography;
using DCFApixels.WhimTex;
using UnityEngine;
using WhimTex.Tests;

public static partial class DocumentVersioningTests
{
    const string LegacyWriterFixtures="Packages/com.dcfapixels.whimtex/Tests~/Fixtures/LegacyWriterV1/";

    public static string TypedWriterOnly()=>TestContext.Run("Only typed document writes; legacy migration reads",t=> {
        using var owned=new Owned();
        var manifest=Json.Parse(File.ReadAllText(LegacyWriterFixtures+"manifest.json"));
        using(var sha=SHA256.Create())for(int i=0;i<manifest["files"].Count;i++) {
            var f=manifest["files"][i];t.Equal((string)f["sha256"],BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(LegacyWriterFixtures+(string)f["file"]))).Replace("-","").ToLowerInvariant(),"Frozen legacy fixture hash");
        }
        using var c=new WhimTexDocumentContainer();
        object ReadLegacy(string file,Type type,WhimTexDocumentContainer container) {
            var result=RasterStatic("WhimTexDocumentSerializer","Deserialize",File.ReadAllBytes(LegacyWriterFixtures+file),container,type,null,false);
            return result.GetType().GetProperty("Model",Instance).GetValue(result);
        }
        t.Equal(new Bounds(new Vector3(1,2,3),new Vector3(4,5,6)),(Bounds)ReadLegacy("bounds.bin",typeof(Bounds),c),"Old Bounds read");
        t.True(((List<string>)ReadLegacy("strings.bin",typeof(List<string>),c)).SequenceEqual(new[]{"a",null,"b"}),"Old lists retain null slots");
        using(var pixels=WhimTexDocumentContainer.Parse(File.ReadAllBytes(LegacyWriterFixtures+"texture.container"))) {
            var tex=owned.Track((Texture2D)ReadLegacy("texture.bin",typeof(Texture2D),pixels));
            t.Equal(Color.red,tex.GetPixel(0,0),"Old texture resource read");
            var metadata=(byte[])RasterStatic("WhimTexDocumentSerializer","EncodeTexture",tex,c,0);
            var restored=owned.Track((Texture2D)RasterStatic("WhimTexDocumentSerializer","DecodeTexture",metadata,c,null,null));
            t.True(tex.GetRawTextureData().SequenceEqual(restored.GetRawTextureData()),"Legacy texture migrates to typed descriptor");
        }
        Throws<WhimTexDocumentException>(t,()=>RasterStatic("WhimTexDocumentSerializer","Serialize",new object(),c),"No generic writer fallback");
        var doc=owned.Track(ScriptableObject.CreateInstance<WhimTexDocument>());doc.width=16;doc.height=16;
        var types=typeof(LayerBehaviour).Assembly.GetTypes().Where(x=>typeof(LayerBehaviour).IsAssignableFrom(x)&&!x.IsAbstract&&x.Name!="ShaderProcessorLayerBehaviour").OrderBy(x=>x.FullName).ToArray();
        foreach(var type in types) {
            var behaviour=(LayerBehaviour)Activator.CreateInstance(type,true);
            if(behaviour is ShaderLayerBehaviour shader) {
                RasterStatic("ShaderGraphParameterLayout","Normalize",shader.program.draftGraph);
                if(shader.program.workingGraph!=null)RasterStatic("ShaderGraphParameterLayout","Normalize",shader.program.workingGraph);
            }
            Add(doc.layers,behaviour,type.Name);
        }
        Call(doc,"NormalizeModel");
        byte[] current=RasterWrite(doc,c);var records=(Array)RasterGet(Storage("ReadRecords",current),"Layers");
        t.Equal(types.Length,records.Length,"Every concrete built-in behaviour has a typed record");
        for(int i=0;i<records.Length;i++) {
            t.True(RasterGet(records.GetValue(i),"Generator").GetType().Name!="JsonBehaviourRecord","No JSON fallback for "+types[i].Name);
        }
        using var copy=RasterCopy(c);var loaded=owned.Track(RasterRead(current,copy));
        SameJson(t,Full(doc,true),Full(loaded,true),"All built-ins retain model state");
        using var next=new WhimTexDocumentContainer();t.True(current.SequenceEqual(RasterWrite(loaded,next)),"Typed bytes stable after reopen");
        var retired=(LayerBehaviour)Activator.CreateInstance(RasterType("ShaderProcessorLayerBehaviour"),true);
        var unsupported=owned.Track(ScriptableObject.CreateInstance<WhimTexDocument>());Add(unsupported.layers,retired,"Unsupported raw owner");
        Throws<WhimTexDocumentException>(t,()=>RasterWrite(unsupported,c),"Unconverted owner cannot silently write JSON");
    });
}
