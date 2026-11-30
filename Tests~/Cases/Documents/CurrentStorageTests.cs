using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEditor;
using DCFApixels.WhimTex;
using WhimTex.Tests;

public static partial class DocumentVersioningTests
{
    static WhimTexDocument CurrentFixture(Owned owned)
    {
        var doc=DocumentFixture(owned,2);
        var types=typeof(LayerBehaviour).Assembly.GetTypes().Where(x=>typeof(LayerBehaviour).IsAssignableFrom(x)&&!x.IsAbstract&&x.Name!="ShaderProcessorLayerBehaviour").OrderBy(x=>x.FullName);
        foreach(var type in types) {
            var behaviour=(LayerBehaviour)Activator.CreateInstance(type,true);
            if(behaviour is ShaderLayerBehaviour shader) {
                RasterStatic("ShaderGraphParameterLayout","Normalize",shader.program.draftGraph);
                if(shader.program.workingGraph!=null)RasterStatic("ShaderGraphParameterLayout","Normalize",shader.program.workingGraph);
            }
            Add(doc.layers,behaviour,type.Name);
        }
        var effect=owned.Track(ScriptableObject.CreateInstance<ShaderFX>());effect.hideFlags=HideFlags.HideAndDontSave;
        var program=new ShaderProgram {mode=ShaderProgramMode.Code,draftCode="float4 ApplyFX(float4 c) { return c; }",workingCode="float4 ApplyFX(float4 c) { return c; }"};
        RasterStatic("ShaderGraphParameterLayout","Normalize",program.draftGraph);
        Call(effect,"RestoreStorage",Guid.NewGuid().ToString("N"),"Owned effect",false,program);
        doc.layers[0].fx.Add(effect);Call(doc,"AdoptAgentShaderFX",effect,null);Call(doc,"NormalizeModel");return doc;
    }
    static WhimTexDocument[] CurrentFixtures(Owned owned)=>new[] {
        CurrentFixture(owned), RasterFixture(owned,1),
        owned.Track((WhimTexDocument)Invoke(typeof(TypedGraphStorageTests).GetMethod("Fixture",BindingFlags.Static|BindingFlags.NonPublic),null))
    };
    static void CurrentRoundtrip(TestContext t,Owned owned,WhimTexDocument source)
    {
        using var resources=new WhimTexDocumentContainer();var bytes=RasterWrite(source,resources);
        var record=Storage("ReadRecords",bytes);
        var json=(string)Storage("EncodeRecordsJson",record);
        t.Equal(3,(int)Json.Parse(json)["$root"]["documentVersion"],"Current binary document generation");
        t.True(bytes.SequenceEqual((byte[])Storage("EncodeRecords",Storage("ReadRecordsJson",json))),"Record JSON and binary share the current contract");
        var loaded=owned.Track(RasterRead(bytes,resources));
        SameJson(t,RasterSnapshot(source),RasterSnapshot(loaded),"Current model fields");
        using var next=new WhimTexDocumentContainer();var after=RasterWrite(loaded,next);
        t.True(bytes.SequenceEqual(after),"Stable typed bytes after reopen");
        foreach(var name in resources.Names)t.True(resources.Get(name).SequenceEqual(next.Get(name)),"Exact resource block "+name);
    }
    public static string CurrentStorageRecords()=>TestContext.Run("Current typed owners, resources, record JSON and binary",t=> {
        using var owned=new Owned();foreach(var doc in CurrentFixtures(owned))CurrentRoundtrip(t,owned,doc);
    });
    static Json CurrentUndoSnapshot(WhimTexDocument document)
    {
        var snapshot=RasterSnapshot(document);
        void Visit(Json layers) {
            if(layers==null || layers.Type=="Null")return;
            for(int i=0;i<layers.Count;i++) {
                var layer=layers[i];
                if((string)layer["behaviour"]["type"]=="whimtex.text") {
                    var data=layer["behaviour"]["data"];
                    foreach(string key in new[]{"fallbackPaint","fallbackPaintKey"})
                        if(data[key]!=null && data[key].Type=="Null")data[key]="";
                }
                Visit(layer["children"]);
            }
        }
        Visit(snapshot["layers"]);
        return snapshot;
    }
    public static string CurrentStorageFile()=>TestContext.Run("Current TIFF save/open, copies and native Undo/Redo",t=> {
        using var owned=new Owned();int i=0;
        foreach(var doc in CurrentFixtures(owned)) {
            // Native Undo normalizes optional null strings before the observation starts.
            Undo.IncrementCurrentGroup();Undo.RegisterCompleteObjectUndo(doc,"Prime current storage");doc.pixelScale=3;
            Undo.FlushUndoRecordObjects();Undo.PerformUndo();Undo.ClearUndo(doc);
            var before=CurrentUndoSnapshot(doc);
            Undo.IncrementCurrentGroup();Undo.RegisterCompleteObjectUndo(doc,"Current storage edit");
            doc.pixelScale=1.75f;doc.layers[0].layerName="Edited current owner";doc.outputFilter=FilterMode.Trilinear;
            var edited=CurrentUndoSnapshot(doc);Undo.FlushUndoRecordObjects();
            Undo.PerformUndo();SameJson(t,before,CurrentUndoSnapshot(doc),"Native Undo restores model");
            Undo.PerformRedo();SameJson(t,edited,CurrentUndoSnapshot(doc),"Native Redo restores model");
            var copy=owned.Track((WhimTexDocument)Invoke(typeof(WhimTexDocumentFile).GetMethod("CreateEditableCopy",BindingFlags.Static|BindingFlags.NonPublic),null,doc,false));
            SameJson(t,edited,CurrentUndoSnapshot(copy),"Editable copy retains state");
            copy.layers[0].layerName="Independent copy";t.Equal("Edited current owner",doc.layers[0].layerName,"Copy owns independent layer");
            string path=owned.Folder()+"/current-"+(i++)+".tiff";
            WhimTexDocumentFile.Save(doc,path);
            var expected=CurrentUndoSnapshot(doc);var restored=owned.Track(WhimTexDocumentFile.Load(path));
            SameJson(t,expected,CurrentUndoSnapshot(restored),"TIFF restores model");
            using var a=new WhimTexDocumentContainer();using var b=new WhimTexDocumentContainer();
            t.True(RasterWrite(doc,a).SequenceEqual(RasterWrite(restored,b)),"TIFF restores all typed bytes");
            foreach(var name in a.Names)t.True(a.Get(name).SequenceEqual(b.Get(name)),"TIFF restores resource "+name);
            WhimTexDocumentFile.Save(restored,path);
            SameJson(t,expected,CurrentUndoSnapshot(owned.Track(WhimTexDocumentFile.Load(path))),"Second save/open");
        }
    });
    public static string CurrentStorageRejection()=>TestContext.Run("Retired storage formats reject without writing originals",t=> {
        using var owned=new Owned();var doc=CurrentFixture(owned);using var c=new WhimTexDocumentContainer();
        var valid=RasterWrite(doc,c);
        var json=System.Text.Encoding.UTF8.GetBytes("WTDocument\0"+Full(doc,true).ToString());
        const string frozen="Packages/com.dcfapixels.whimtex/Tests~/Fixtures/DirectDocumentV2/";
        var oldBytes=File.ReadAllBytes(frozen+"before.bin");
        using(var hash=System.Security.Cryptography.SHA256.Create())
            t.Equal((string)Json.Parse(File.ReadAllText(frozen+"manifest.json"))["files"][0]["sha256"],
                BitConverter.ToString(hash.ComputeHash(oldBytes)).Replace("-","").ToLowerInvariant(),"Retired input authenticated");
        foreach(var bytes in new[] {json, new byte[]{1,0,0,0,29}, oldBytes}) {
            int count=Resources.FindObjectsOfTypeAll<WhimTexDocument>().Length;
            Throws<Exception>(t,()=>owned.Track(RasterRead(bytes,c)),"Retired model encoding/layout rejected");
            t.Equal(count,Resources.FindObjectsOfTypeAll<WhimTexDocument>().Length,"Rejected input creates no live document");
        }
        // A real carrier with an old model cannot be silently opened then overwritten.
        c.Set("document",json);var image=owned.Track(new Texture2D(2,2,TextureFormat.RGBA32,false,true));
        image.SetPixels(new[]{Color.red,Color.green,Color.blue,Color.white});image.Apply();
        var carrier=(byte[])RasterStatic("WhimTexTiffCarrier","Write",c,image,null);
        string path=owned.Folder()+"/retired.tiff";File.WriteAllBytes(path,carrier);AssetDatabase.ImportAsset(path);
        Throws<WhimTexDocumentException>(t,()=>owned.Track(WhimTexDocumentFile.Load(path)),"Old carrier model fails clearly");
        t.True(carrier.SequenceEqual(File.ReadAllBytes(path)),"Original rejected file remains byte-identical");
        // Current malformed records still validate before object restore.
        foreach(Action<object> corrupt in new Action<object>[] {
            r=>RasterSet(r,"Width",0), r=>RasterSet(r,"PixelScale",float.NaN),
            r=>RasterSet(r,"WriteMode","invalid"),r=>RasterSet(r,"Layers",null),
            r=>{var layers=(Array)RasterGet(r,"Layers");RasterSet(layers.GetValue(1),"Id",RasterGet(layers.GetValue(0),"Id"));}
        }) {
            var record=Storage("ReadRecords",valid);corrupt(record);var bad=(byte[])Storage("EncodeRecords",record);
            int docs=Resources.FindObjectsOfTypeAll<WhimTexDocument>().Length;
            Throws<Exception>(t,()=>owned.Track(RasterRead(bad,c)),"Invalid current model rejects");
            t.Equal(docs,Resources.FindObjectsOfTypeAll<WhimTexDocument>().Length,"Failure releases its document");
        }
    });
}
