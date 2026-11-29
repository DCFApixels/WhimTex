using System;
using System.Collections;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using DCFApixels.WhimTex;
using UnityEditor;
using UnityEngine;
using WhimTex.Tests;
using Object = UnityEngine.Object;

public static partial class DocumentVersioningTests
{
    const string RasterFixtures="Packages/com.dcfapixels.whimtex/Tests~/Fixtures/StorageRasterOwnersV4/";
    sealed class RasterCodec:IDisposable
    {
        internal readonly Owned owned=new Owned();
        internal WhimTexDocument Frozen()
        {
            using var container=WhimTexDocumentContainer.Parse(File.ReadAllBytes(RasterFixtures+"before-raster.container"));
            return owned.Track(RasterRead(File.ReadAllBytes(RasterFixtures+"before-raster.bin"),container));
        }
        internal WhimTexDocument Roundtrip(WhimTexDocument doc)
        {using var container=new WhimTexDocumentContainer();var bytes=RasterWrite(doc,container);return owned.Track(RasterRead(bytes,container));}
        public void Dispose()=>owned.Dispose();
    }
    static DrawingLayerBehaviour RasterDrawing(WhimTexDocument doc,int index=0)=>(DrawingLayerBehaviour)doc.layers[index].Behaviour;
    static Texture2D RasterPixels(WhimTexDocument doc,int index=0)=>(Texture2D)RasterGet(RasterDrawing(doc,index),"pixels");
    static Json RasterWire(WhimTexDocument doc)
    {using var container=new WhimTexDocumentContainer();return Json.Parse((string)Storage("EncodeRecordsJson",Storage("ReadRecords",RasterWrite(doc,container))));}
    static Json RasterFields(Json wire,int layer=0)=>wire["$root"]["$fields"]["layers"]["$items"][layer]["$fields"]["behaviour"]["$fields"];
    // The old JSON storage envelope exercises diagnostic materialization with actual resource blocks.
    static WhimTexDocument RasterDiagnostic(Owned owned,Json model,WhimTexDocumentContainer resources)
    {
        byte[] bytes=Encoding.UTF8.GetBytes("WTDocument\0"+model);
        using var copy=RasterCopy(resources);return owned.Track(RasterRead(bytes,copy));
    }
    public static string RunTypedRasterOwners()=>TestContext.Run("Drawing/File typed records: old fixtures, JSON, sharing, Undo and validation",t=>
    {
        using var codec=new RasterCodec();
        var manifest=Json.Parse(File.ReadAllText(RasterFixtures+"manifest.json"));
        using(var sha=SHA256.Create())for(int i=0;i<manifest["files"].Count;i++) {
            var file=manifest["files"][i];var bytes=File.ReadAllBytes(RasterFixtures+(string)file["file"]);
            t.Equal((string)file["sha256"],BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","").ToLowerInvariant(),"Frozen fixture authenticated");
        }
        var doc=codec.Frozen();var expected=Json.Parse(File.ReadAllText(RasterFixtures+"before-raster-state.json"));
        // Texture2DArray was added after this immutable fixture was captured.
        for(int i=0;i<expected["layers"].Count;i++) {
            var brush=expected["layers"][i]["behaviour"]["data"]["brushDynamics"];
            if(brush==null || brush.Type=="Null")continue;
            var parameters=brush["hlslParameters"];
            for(int p=0;p<parameters.Count;p++)parameters[p]["textureArrayValue"]=Json.Scalar(null);
        }
        SameJson(t,expected,RasterSnapshot(doc),"Legacy texture descriptors and JSON owners retain every field");
        var loaded=codec.Roundtrip(doc);SameJson(t,expected,RasterSnapshot(loaded),"New records preserve pixels, sampling and settings");
        SameJson(t,expected,RasterSnapshot(doc),"Saving does not mutate the source");
        t.True(ReferenceEquals(RasterPixels(loaded),((FileLayerBehaviour)loaded.layers[2].Behaviour).sourceTexture),"Drawing and File share one loaded texture");
        t.True(ReferenceEquals(RasterPixels(loaded),RasterGet(RasterGet(RasterDrawing(loaded),"brushDynamics"),"tip")),"Brush tip shares the same texture");
        using var resources=new WhimTexDocumentContainer();var modelBytes=RasterWrite(doc,resources);
        var wire=Json.Parse((string)Storage("EncodeRecordsJson",Storage("ReadRecords",modelBytes)));
        t.True(!wire.ToString().Contains("whimtex.behaviour-json"),"No legacy behaviour JSON in Drawing/File fixture");
        t.Equal(32,(int)RasterFields(wire)["pixels"]["$fields"]["width"],"Concrete texture record retains typed metadata");
        SameJson(t,expected,RasterSnapshot(RasterDiagnostic(codec.owned,new Json(Storage("Decode",modelBytes)),resources)),"Binary diagnostic tree retains resources");
        SameJson(t,expected,RasterSnapshot(RasterDiagnostic(codec.owned,new Json(Storage("DecodeJson",wire.ToString())),resources)),"Shared JSON Transfer retains resources");
        string aliases=wire.ToString().Replace("\"whimtex.drawing\"","\"drawing\"").Replace("\"whimtex.file\"","\"file\"");
        SameJson(t,expected,RasterSnapshot(RasterDiagnostic(codec.owned,new Json(Storage("DecodeJson",aliases)),resources)),"Owner aliases migrate");
        var copy=codec.owned.Track((WhimTexDocument)Invoke(typeof(WhimTexDocumentFile).GetMethod("CreateEditableCopy",BindingFlags.Static|BindingFlags.NonPublic),null,loaded,false));
        t.True(RasterPixels(copy)!=RasterPixels(loaded),"Editable copy owns independent texture");
        RasterPixels(copy).SetPixel(0,0,Color.magenta);RasterPixels(copy).Apply(false,false);
        RasterDrawing(copy).brushSize=83;
        SameJson(t,expected,RasterSnapshot(loaded),"Copy pixels and metadata edits leave source unchanged");

        var edited=codec.Roundtrip(doc);Call(edited,"NormalizeModel");
        // Native Unity Undo canonicalizes null inline strings/lists/classes. A no-op
        // round trip establishes that representation without destroying owned textures.
        Undo.IncrementCurrentGroup();Undo.RegisterCompleteObjectUndo(edited,"Owned raster native baseline");
        RasterDrawing(edited).brushSize+=1;Undo.FlushUndoRecordObjects();Undo.PerformUndo();Undo.ClearUndo(edited);
        var before=RasterSnapshot(edited);var pixels=RasterPixels(edited);
        Undo.IncrementCurrentGroup();Undo.RegisterCompleteObjectUndo(new Object[]{edited,pixels},"Owned raster storage edit");
        RasterDrawing(edited).brushSize=91;RasterDrawing(edited).fillTolerance=11;
        ((FileLayerBehaviour)edited.layers[2].Behaviour).sourceTexture=RasterPixels(edited,1);
        RasterSet(RasterGet(RasterDrawing(edited),"brushDynamics"),"opacity",.25f);
        pixels.SetPixel(0,0,Color.cyan);pixels.Apply(false,false);pixels.filterMode=FilterMode.Point;
        var after=RasterSnapshot(edited);Undo.FlushUndoRecordObjects();Undo.PerformUndo();
        SameJson(t,before,RasterSnapshot(edited),"Undo restores Drawing, File, brush and pixels");
        Undo.PerformRedo();SameJson(t,after,RasterSnapshot(edited),"Redo restores edited values and links");
        SameJson(t,after,RasterSnapshot(codec.Roundtrip(edited)),"Redo state survives save/read");

        var nullable=codec.Roundtrip(doc);RasterSet(RasterDrawing(nullable),"brushDynamics",null);RasterSet(RasterDrawing(nullable),"pixels",null);
        SameJson(t,RasterSnapshot(nullable),RasterSnapshot(codec.Roundtrip(nullable)),"Null Drawing base/dynamics preserved");
        var bad=wire.DeepClone();RasterFields(bad)["pixels"]["$fields"]["width"]=0;
        Throws<Exception>(t,()=>Storage("DecodeJson",bad.ToString()),"Zero width rejected");
        bad=wire.DeepClone();RasterFields(bad)["pixels"]["$fields"]["mipCount"]=100;
        Throws<Exception>(t,()=>Storage("DecodeJson",bad.ToString()),"Impossible mip count rejected");
        bad=wire.DeepClone();RasterFields(bad)["pixels"]["$fields"]["format"]="NotAFormat";
        Throws<Exception>(t,()=>Storage("DecodeJson",bad.ToString()),"Unknown texture format rejected");
        bad=wire.DeepClone();RasterFields(bad)["unexpected"]=17;
        Throws<Exception>(t,()=>Storage("DecodeJson",bad.ToString()),"Unknown data rejected without lossy restore");
        using(var broken=RasterCopy(resources)) {
            broken.Set("texture:0",new byte[4]);
            Throws<Exception>(t,()=>RasterRead(modelBytes,broken),"Wrong raw pixel length rejected");
        }
        using(var broken=RasterCopy(resources)) {
            broken.Set("texture:0:sampling",new byte[4]);
            Throws<Exception>(t,()=>RasterRead(modelBytes,broken),"Truncated sampling block rejected");
        }
        var duplicate=codec.Roundtrip(doc);var tiles=(IList)RasterGet(RasterDrawing(duplicate,1),"tiledPixels");
        RasterSet(tiles[1],"key",RasterGet(tiles[0],"key"));
        Throws<Exception>(t,()=>codec.Roundtrip(duplicate),"Duplicate sparse tile keys rejected");
        var truncated=new byte[modelBytes.Length-1];Array.Copy(modelBytes,truncated,truncated.Length);
        Throws<Exception>(t,()=>Storage("ReadRecords",truncated),"Truncated document rejected");
    });
    public static string RunTypedRasterFiles()=>TestContext.Run("Drawing/File: TIFF, deferred pixels, assets and frozen render",t=>
    {
        using var codec=new RasterCodec();var doc=codec.Roundtrip(codec.Frozen());var expected=RasterSnapshot(doc);
        var pixels=codec.owned.Track(doc.ComposeCanvas()).GetPixels();
        using(var reader=new BinaryReader(File.OpenRead(RasterFixtures+"before-raster.rgba"))) {
            t.Equal((long)pixels.Length*16,reader.BaseStream.Length,"Frozen image dimensions");
            for(int i=0;i<pixels.Length;i++)for(int c=0;c<4;c++)t.Near(reader.ReadSingle(),pixels[i][c],.00001,"Legacy render "+i+"/"+c);
        }
        string path=WhimTexDocumentFile.Save(doc,codec.owned.Folder()+"/raster.tiff");
        var reopened=codec.owned.Track(WhimTexDocumentFile.Load(path));
        t.True(RasterGet(RasterDrawing(reopened,1),"deferredTexture")!=null,"Unshared HDR base remains deferred");
        SameJson(t,expected,RasterSnapshot(reopened),"TIFF reload retains all values and raw texture hashes");
        var actual=codec.owned.Track(reopened.ComposeCanvas()).GetPixels();
        for(int i=0;i<pixels.Length;i++)for(int c=0;c<4;c++)t.Near(pixels[i][c],actual[i][c],.00001,"TIFF render "+i+"/"+c);
        WhimTexDocumentFile.Save(reopened,path);
        SameJson(t,expected,RasterSnapshot(codec.owned.Track(WhimTexDocumentFile.Load(path))),"Second save/open retains values");

        var asset=new Texture2D(4,4,TextureFormat.RGBA32,false);asset.SetPixels(new Color[16]);asset.Apply();
        string assetPath=codec.owned.Folder()+"/source.asset";AssetDatabase.CreateAsset(asset,assetPath);AssetDatabase.SaveAssets();
        var file=(FileLayerBehaviour)doc.layers[2].Behaviour;file.sourceTexture=asset;
        var withAsset=codec.Roundtrip(doc);t.True(((FileLayerBehaviour)withAsset.layers[2].Behaviour).sourceTexture==asset,"Project asset reference resolves to original asset");
        SameJson(t,RasterSnapshot(doc),RasterSnapshot(withAsset),"Asset GUID/local ID preserved");
        string external=codec.owned.Folder(false)+"/external.png";File.WriteAllBytes(external,RasterPixels(doc).EncodeToPNG());
        file.externalSourcePath=Path.GetFullPath(external);file.sourceTexture=null;
        var externalLoaded=codec.Roundtrip(doc);t.Equal(file.externalSourcePath,((FileLayerBehaviour)externalLoaded.layers[2].Behaviour).externalSourcePath,"External file path retained");
        SameJson(t,RasterSnapshot(doc),RasterSnapshot(externalLoaded),"External File state retained");
        var missing=RasterWire(withAsset);var reference=RasterFields(missing,2)["sourceTexture"]["$fields"];
        reference["guid"]="00000000000000000000000000000000";reference["path"]="Assets/__MissingRasterStorage.png";
        using var resourceCopy=new WhimTexDocumentContainer();RasterWrite(withAsset,resourceCopy);
        var absent=RasterDiagnostic(codec.owned,new Json(Storage("DecodeJson",missing.ToString())),resourceCopy);
        t.True(((FileLayerBehaviour)absent.layers[2].Behaviour).sourceTexture==null,"Missing asset remains unresolved");
        SameJson(t,RasterSnapshot(absent),RasterSnapshot(codec.Roundtrip(absent)),"Unresolved asset identity survives resave");
    });
}
