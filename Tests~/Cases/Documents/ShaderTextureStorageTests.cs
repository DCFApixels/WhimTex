using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;
using DCFApixels.WhimTex;
using WhimTex.Tests;

public static partial class DocumentVersioningTests
{
    const string ShaderTextureFixtures="Packages/com.dcfapixels.whimtex/Tests~/Fixtures/ShaderTextureStrings/";
    static ShaderParameter TextureParameter(string id, ShaderParameterType type) => new ShaderParameter {
        id=id, name="_"+id, type=type, textureSource=ShaderTextureSource.Texture
    };
    static WhimTexDocument ShaderTextureFixture(Owned owned)
    {
        var doc=owned.Track(ScriptableObject.CreateInstance<WhimTexDocument>());
        doc.hideFlags=HideFlags.HideAndDontSave;doc.width=8;doc.height=8;
        var shader=new ShaderLayerBehaviour();Add(doc.layers,shader,"Texture references");
        var p=shader.program;p.draftCode=p.workingCode="float4 ApplyShader(float2 uv) { return float4(uv,0,1); }";
        p.draftCodeParameters.Clear();p.workingCodeParameters.Clear();
        var embedded=TextureParameter("embedded",ShaderParameterType.Texture2D);
        embedded.textureValue=RasterTexture(owned,4,4,TextureFormat.RGBA32,true);
        p.draftCodeParameters.Add(embedded);shader.inputTexture=embedded.textureValue;
        p.workingCodeParameters.Add((ShaderParameter)Call(embedded,"Copy"));
        foreach(var type in new[]{ShaderParameterType.Texture2D,ShaderParameterType.Texture2DArray,ShaderParameterType.Texture3D}) {
            var item=TextureParameter("missing"+type,type);
            string field=type==ShaderParameterType.Texture2D ? "missingTextureAsset" : type==ShaderParameterType.Texture2DArray ? "missingTextureArrayAsset" : "missingTexture3DAsset";
            RasterSet(item,field,"{\"$asset\":{\"guid\":\"78787878787878787878787878787878\",\"path\":\"Assets/MissingShader"+type+".asset\",\"localId\":\"2800000\",\"type\":\"UnityEngine."+type+"\"}}");
            p.draftCodeParameters.Add(item);
        }
        p.draftCodeParameters.Add(TextureParameter("empty",ShaderParameterType.Texture2D));
        p.draftGraph.parameters.Add((ShaderParameter)Call(embedded,"Copy"));
        RasterStatic("ShaderGraphParameterLayout","Normalize",p.draftGraph);
        var fx=owned.Track(ScriptableObject.CreateInstance<ShaderFX>());fx.hideFlags=HideFlags.HideAndDontSave;
        Call(fx,"RestoreStorage",Guid.NewGuid().ToString("N"),"Texture FX",true,(ShaderProgram)RasterStatic("ShaderProgramStorage","CopyProgram",p));
        doc.layers[0].fx.Add(fx);Call(doc,"AdoptAgentShaderFX",fx,null);Call(doc,"NormalizeModel");return doc;
    }
    public static string CaptureShaderTextureStrings()=>TestContext.Run("Capture pre-change shader texture strings",t=> {
        const string folder="Temp/WhimTex/ShaderTextureStrings";
        if(Directory.Exists(folder) && Directory.GetFiles(folder).Length!=0)throw new IOException("Refusing to replace frozen inputs");
        Directory.CreateDirectory(folder);using var owned=new Owned();var doc=ShaderTextureFixture(owned);
        using var c=new WhimTexDocumentContainer();var bytes=RasterWrite(doc,c);
        using var input=RasterCopy(c);var loaded=owned.Track(RasterRead(bytes,input));SameJson(t,RasterSnapshot(doc),RasterSnapshot(loaded),"Pre-change roundtrip");
        File.WriteAllBytes(folder+"/before.bin",bytes);File.WriteAllBytes(folder+"/before.container",c.Serialize());
        File.WriteAllText(folder+"/before-state.json",RasterSnapshot(doc).ToString());
        File.WriteAllText(folder+"/before-records.json",(string)Storage("EncodeRecordsJson",Storage("ReadRecords",bytes)));
    });
    static ShaderLayerBehaviour TextureShader(WhimTexDocument doc)=>(ShaderLayerBehaviour)doc.layers[0].Behaviour;
    static Json TextureWire(byte[] bytes)=>Json.Parse((string)Storage("EncodeRecordsJson",Storage("ReadRecords",bytes)));
    static Json TextureBehaviour(Json wire)=>wire["$root"]["$fields"]["layers"]["$items"][0]["$fields"]["behaviour"];
    static WhimTexDocument TextureRoundtrip(Owned owned,WhimTexDocument doc)
    {using var c=new WhimTexDocumentContainer();return owned.Track(RasterRead(RasterWrite(doc,c),c));}
    public static string RunShaderTextureRecords()=>TestContext.Run("Typed Shader textures: migration, ownership and validation",t=> {
        using var owned=new Owned();var manifest=Json.Parse(File.ReadAllText(ShaderTextureFixtures+"manifest.json"));
        using(var sha=SHA256.Create())for(int i=0;i<manifest["files"].Count;i++) {
            var f=manifest["files"][i];t.Equal((string)f["sha256"],BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(ShaderTextureFixtures+(string)f["file"]))).Replace("-","").ToLowerInvariant(),"Frozen input authentication");
        }
        using var old=WhimTexDocumentContainer.Parse(File.ReadAllBytes(ShaderTextureFixtures+"before.container"));
        var doc=owned.Track(RasterRead(File.ReadAllBytes(ShaderTextureFixtures+"before.bin"),old));
        var expected=Json.Parse(File.ReadAllText(ShaderTextureFixtures+"before-state.json"));
        SameJson(t,expected,RasterSnapshot(doc),"Old parameter v1/v2/v3 and behaviour v1 read unchanged");
        using var c=new WhimTexDocumentContainer();var bytes=RasterWrite(doc,c);using var input=RasterCopy(c);
        var next=owned.Track(RasterRead(bytes,input));SameJson(t,expected,RasterSnapshot(next),"Migration to typed references");
        var shader=TextureShader(next);var p=shader.program;var texture=shader.inputTexture;
        t.True(texture==p.draftCodeParameters[0].textureValue && texture==p.workingCodeParameters[0].textureValue && texture==p.draftGraph.parameters.Find(v=>v.id=="embedded").textureValue,"One embedded resource shared across input/Code/Graph");
        var fx=(ShaderProgram)RasterGet(next.layers[0].fx[0],"program");
        t.True(texture==fx.draftCodeParameters[0].textureValue,"Shader and FX share resource, not parameter state");
        t.True(!ReferenceEquals(p.draftCodeParameters[0],fx.draftCodeParameters[0]),"Mutable parameter ownership remains independent");
        using(var again=new WhimTexDocumentContainer())t.True(bytes.SequenceEqual(RasterWrite(next,again)),"New format is deterministic after reopening");
        var wire=TextureWire(bytes);var behaviour=TextureBehaviour(wire);var fields=behaviour["$fields"];
        t.Equal(2,(int)behaviour["behaviourVersion"],"Typed input requires behaviour v2");
        t.Equal(2,(int)behaviour["$minimumReaderVersion"],"Old required behaviour reader rejects");
        t.True(fields["inputTexture"]==null,"Retired input string omitted");
        t.True(fields["inputTextureReference"]["$fields"]["block"]!=null,"Nested texture descriptor");
        var parameters=fields["program"]["$fields"]["draftCodeParameters"]["$items"];
        for(int i=0;i<4;i++) {
            t.Equal(4,(int)parameters[i]["recordVersion"],"Typed parameter v4 "+i);
            t.Equal(4,(int)parameters[i]["$minimumReaderVersion"],"Required parameter reader v4 "+i);
            foreach(string name in new[]{"texture","textureArray","texture3D"})t.True(parameters[i]["$fields"][name]==null,"Retired string omitted "+name);
        }
        t.Equal(1,(int)parameters[4]["recordVersion"],"Empty Texture2D retains minimum v1");
        var publicModel=new Json(Storage("DecodeJson",wire.ToString()));
        SameJson(t,new Json(Storage("Decode",bytes)),publicModel,"Binary/JSON record backends expose the same model");
        t.True(publicModel["layers"][0]["behaviour"]["data"]["inputTexture"]["$texture"]!=null,"Diagnostic projection preserves public texture reference");
        var missingFields=wire.DeepClone();var mf=TextureBehaviour(missingFields)["$fields"];
        mf.Remove("inputTextureReference");
        var mp=mf["program"]["$fields"]["draftCodeParameters"]["$items"][0]["$fields"];
        foreach(string key in new[]{"textureReference","textureArrayReference","texture3DReference"})mp.Remove(key);
        var defaults=new Json(Storage("DecodeJson",missingFields.ToString()))["layers"][0]["behaviour"]["data"];
        t.Equal("Null",defaults["inputTexture"].Type,"Absent typed input defaults to null");
        t.Equal("Null",defaults["program"]["draftCodeParameters"][0]["textureValue"].Type,"Absent typed parameter texture defaults to null");
        // Old and typed descriptors for the same embedded resource share the existing cache.
        var mixed=Storage("ReadRecords",bytes);var generator=RasterGet(((Array)RasterGet(mixed,"Layers")).GetValue(0),"Generator");
        RasterSet(generator,"TypedTexture",false);
        RasterSet(generator,"InputTexture",(string)TextureBehaviour(Json.Parse(File.ReadAllText(ShaderTextureFixtures+"before-records.json")))["$fields"]["inputTexture"]);
        using(var mc=RasterCopy(c)) {
            var mr=owned.Track(RasterRead((byte[])Storage("EncodeRecords",mixed),mc));var ms=TextureShader(mr);
            t.True(ms.inputTexture==ms.program.draftCodeParameters[0].textureValue,"Mixed old/new descriptor identity");
        }
        foreach(int n in Enumerable.Range(0,6)) {
            var bad=wire.DeepClone();var bf=TextureBehaviour(bad)["$fields"];
            var refs=bf["program"]["$fields"]["draftCodeParameters"]["$items"];
            if(n==0)refs[0]["$minimumReaderVersion"]=5;
            if(n==1)bf["inputTextureReference"]["$fields"]["width"]=-1;
            if(n==2)refs[2]["$fields"]["textureArrayReference"]["$fields"]["localId"]="invalid";
            if(n==3)refs[0]["$fields"]["textureReference"]["$fields"]["kind"]=99;
            if(n==4)refs[3]["$fields"]["texture3DReference"]["$fields"]["unknown"]=1;
            if(n==5)bf["inputTextureReference"]["$fields"]["format"]="NotAFormat";
            Throws<Exception>(t,()=>Storage("DecodeJson",bad.ToString()),"Malformed typed reference rejected "+n);
        }
        // Clear references explicitly; no stale string is allowed to resurrect the old input.
        shader.inputTexture=null;p.draftCodeParameters[0].textureValue=null;
        var cleared=TextureRoundtrip(owned,next);
        t.True(TextureShader(cleared).inputTexture==null && TextureShader(cleared).program.draftCodeParameters[0].textureValue==null,"Explicit clearing survives reopen");
        using(var clearContainer=new WhimTexDocumentContainer())t.Equal(1,(int)TextureBehaviour(TextureWire(RasterWrite(cleared,clearContainer)))["behaviourVersion"],"Cleared input uses minimum behaviour v1");
    });
    public static string RunShaderTextureAssets()=>TestContext.Run("Shader texture assets: GUID, Undo/Redo, missing refs and TIFF",t=> {
        using var owned=new Owned();string folder=owned.Folder();
        var t2=new Texture2D(4,4,TextureFormat.RGBA32,false);t2.SetPixels(Enumerable.Repeat(Color.cyan,16).ToArray());t2.Apply();
        AssetDatabase.CreateAsset(t2,folder+"/two.asset");
        var ta=new Texture2DArray(4,4,2,TextureFormat.RGBA32,false);AssetDatabase.CreateAsset(ta,folder+"/array.asset");
        var t3=new Texture3D(4,4,2,TextureFormat.RGBA32,false);AssetDatabase.CreateAsset(t3,folder+"/volume.asset");
        var doc=ShaderTextureFixture(owned);var shader=TextureShader(doc);var p=shader.program;
        foreach(var program in new[]{p,(ShaderProgram)RasterGet(doc.layers[0].fx[0],"program")})
            foreach(var parameter in program.draftCodeParameters.Concat(program.workingCodeParameters).Concat(program.draftGraph.parameters)) {
                if(parameter.type==ShaderParameterType.Texture2D)Call(parameter,"SetTextureValue",t2);
                if(parameter.type==ShaderParameterType.Texture2DArray)Call(parameter,"SetTextureArrayValue",ta);
                if(parameter.type==ShaderParameterType.Texture3D)Call(parameter,"SetTexture3DValue",t3);
            }
        p.draftCodeParameters[0].textureValue=t2;shader.inputTexture=t2;
        p.draftCodeParameters[0].textureArrayValue=ta;p.draftCodeParameters[0].texture3DValue=t3;
        p.draftCodeParameters[2].textureArrayValue=ta;p.draftCodeParameters[3].texture3DValue=t3;
        var next=TextureRoundtrip(owned,doc);var np=TextureShader(next).program;
        t.True(TextureShader(next).inputTexture==t2 && np.draftCodeParameters[0].textureValue==t2,"Texture2D GUID resolves");
        t.True(np.draftCodeParameters[2].textureArrayValue==ta,"Texture2DArray GUID resolves");
        t.True(np.draftCodeParameters[3].texture3DValue==t3,"Texture3D GUID resolves");
        t.True(np.draftCodeParameters[0].textureArrayValue==ta && np.draftCodeParameters[0].texture3DValue==t3,"Inactive texture slots retain their values");
        Undo.IncrementCurrentGroup();Undo.RegisterCompleteObjectUndo(next,"Prime texture Undo");next.pixelScale=2;
        Undo.FlushUndoRecordObjects();Undo.PerformUndo();Undo.ClearUndo(next);
        var before=RasterSnapshot(next);Undo.IncrementCurrentGroup();Undo.RegisterCompleteObjectUndo(next,"Texture references edit");
        np=TextureShader(next).program;np.draftCodeParameters[0].textureValue=null;np.draftCodeParameters[2].textureArrayValue=null;np.draftCodeParameters[3].texture3DValue=null;
        var after=RasterSnapshot(next);Undo.FlushUndoRecordObjects();Undo.PerformUndo();SameJson(t,before,RasterSnapshot(next),"Native Undo references");
        Undo.PerformRedo();SameJson(t,after,RasterSnapshot(next),"Native Redo references");SameJson(t,after,RasterSnapshot(TextureRoundtrip(owned,next)),"Save after Redo");
        var copy=owned.Track((WhimTexDocument)RasterStatic("WhimTexDocumentFile","CreateEditableCopy",doc,false));
        TextureShader(copy).program.draftCodeParameters[0].textureValue=null;
        t.True(p.draftCodeParameters[0].textureValue==t2,"Editable copy keeps independent parameter values");
        // Compile only the owned default graphs before testing the normal TIFF entry point.
        t.True((bool)Call(shader,"CompileGraph",doc),"Owned Shader graph compiles");
        var fx=doc.layers[0].fx[0];t.True((bool)Call(fx,"CompileGraph"),"Owned FX working graph compiles");
        var saved=RasterSnapshot(doc);string path=folder+"/textures.tiff";
        WhimTexDocumentFile.Save(doc,path,allowDataLoss:true);
        var reopened=owned.Track(WhimTexDocumentFile.Load(path));SameJson(t,saved,RasterSnapshot(reopened),"Normal TIFF save/open");
        foreach(string name in new[]{"two","array","volume"})t.True(AssetDatabase.DeleteAsset(folder+"/"+name+".asset"),"Delete only owned texture asset");
        var missing=owned.Track(WhimTexDocumentFile.Load(path));var missingExpected=RasterSnapshot(missing);
        t.True(TextureShader(missing).inputTexture==null && TextureShader(missing).program.draftCodeParameters[3].texture3DValue==null,"Unavailable assets remain null");
        SameJson(t,saved,missingExpected,"Missing resources retain exact asset identity");
        WhimTexDocumentFile.Save(missing,path,allowDataLoss:true);
        SameJson(t,missingExpected,RasterSnapshot(owned.Track(WhimTexDocumentFile.Load(path))),"Missing resources survive save/open again");
    });
}
