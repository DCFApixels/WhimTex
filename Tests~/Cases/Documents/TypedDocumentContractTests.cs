using System;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;
using DCFApixels.WhimTex;
using WhimTex.Tests;

public static partial class DocumentVersioningTests
{
    const string DocumentFixtures="Packages/com.dcfapixels.whimtex/Tests~/Fixtures/StorageDocumentV1/";
    static WhimTexDocumentContainer DocumentContainer()=>WhimTexDocumentContainer.Parse(File.ReadAllBytes(DocumentFixtures+"before-document.container"));
    static Json DocumentFull(WhimTexDocument doc)=>Json.Parse(WhimTexDocumentJson.Write(doc,new WhimTexJsonWriteOptions {Mode=WhimTexJsonWriteMode.Full,AllowDataLoss=true}).Json);
    static WhimTexDocument DocumentRoundtrip(Owned owned,WhimTexDocument doc)
    {using var c=new WhimTexDocumentContainer();return owned.Track(RasterRead(RasterWrite(doc,c),c));}
    static byte[] CommentBytes(WhimTexDocument doc)
    {using var c=new WhimTexDocumentContainer();RasterWrite(doc,c);return c.Get("comments");}
    public static string RunTypedDocument()=>TestContext.Run("Typed document settings, comments and attachments",t=>
    {
        using var owned=new Owned();var manifest=Json.Parse(File.ReadAllText(DocumentFixtures+"manifest.json"));
        using(var sha=SHA256.Create())for(int i=0;i<manifest["files"].Count;i++) {
            var f=manifest["files"][i];t.Equal((string)f["sha256"],BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(DocumentFixtures+(string)f["file"]))).Replace("-","").ToLowerInvariant(),"Frozen file authentication");
        }
        using var old=DocumentContainer();var doc=owned.Track(RasterRead(File.ReadAllBytes(DocumentFixtures+"before-document.bin"),old));
        var expected=Json.Parse(File.ReadAllText(DocumentFixtures+"before-document-state.json"));
        SameJson(t,expected,Full(doc),"Read previous settings and tagged comments");
        var next=DocumentRoundtrip(owned,doc);SameJson(t,expected,Full(next),"Typed roundtrip retains every persisted field");
        using var c=new WhimTexDocumentContainer();var bytes=RasterWrite(next,c);
        t.True(c.Get("comments")[0]=='W',"Comments use streaming encoding");
        var wire=Json.Parse((string)Storage("EncodeRecordsJson",Storage("ReadRecords",bytes)));
        t.Equal(2,(int)wire["$root"]["documentVersion"],"Typed settings require document reader 2");
        t.True(wire["$root"]["$fields"]["settingsV1"]==null,"No settings JSON body in the current record");
        var publicModel=new Json(Storage("DecodeJson",wire.ToString()));
        using(var json=WhimTexDocumentJson.Read(publicModel.ToString(),false)) {
            json.Document.comments=doc.comments;
            SameJson(t,expected,Full(json.Document),"Record JSON settings parity");
            json.Document.comments=null;
        }
        using(var json=WhimTexDocumentJson.Read(Full(next).ToString(),false))SameJson(t,expected,Full(json.Document),"Public JSON preserves settings/comments");
        var copy=owned.Track((WhimTexDocument)Invoke(typeof(WhimTexDocumentFile).GetMethod("CreateEditableCopy",BindingFlags.Static|BindingFlags.NonPublic),null,next,false));
        copy.lights[0].intensity=7;copy.comments[0].messages[0].text="Copy edit";
        copy.comments[0].messages[0].attachments[2].mask.localToCanvas=ProjectiveMatrix.Translate(.1,.2);
        SameJson(t,expected,Full(next),"Editable copy owns independent lights/comments/masks");
        // Native Undo first canonicalizes optional null strings, without weakening file equality.
        Undo.IncrementCurrentGroup();Undo.RegisterCompleteObjectUndo(next,"Prime document Undo");next.pixelScale=3;
        Undo.FlushUndoRecordObjects();Undo.PerformUndo();Undo.ClearUndo(next);var before=Full(next);
        Undo.IncrementCurrentGroup();Undo.RegisterCompleteObjectUndo(next,"Settings and discussion edit");
        next.outputFilter=FilterMode.Trilinear;next.pixelScale=1.75f;next.ambientColor=Color.red;next.lights[0].intensity=6;
        next.comments[0].messages[0].text="Edited Ω";next.comments[0].anchor=new Vector2(.8f,.2f);
        next.comments[0].messages[0].attachments[2].mask.localToCanvas=ProjectiveMatrix.Translate(.2,.3);
        next.commentNumberSequence+=10;next.agentReceipts[0].resultJson="{\"edited\":true}";var after=Full(next);
        Undo.FlushUndoRecordObjects();Undo.PerformUndo();SameJson(t,before,Full(next),"Native Undo");
        Undo.PerformRedo();SameJson(t,after,Full(next),"Native Redo");SameJson(t,after,Full(DocumentRoundtrip(owned,next)),"Save after Redo");
        foreach(var thread in doc.comments) {
            var a=thread.messages[0].attachments[2].mask;var b=DocumentRoundtripMask(next,thread.number);
            // next's first mask was deliberately moved; encoded coverage is unchanged.
            t.Equal(Convert.ToBase64String(a.Decode()),Convert.ToBase64String(b.Decode()),"Exact mask coverage");
        }
        for(int i=0;i<6;i++) {
            var bad=wire.DeepClone();var settings=bad["$root"]["$fields"]["settings"]["$fields"];
            if(i==0)settings["outputFilter"]=999;
            if(i==1)settings["commentNumberSequence"]=-1;
            if(i==2)settings["unknown"]=1;
            if(i==3)bad["$root"]["$fields"]["settings"]=Json.Scalar(null);
            if(i==4)settings["agentReceipts"]["$items"][0]["$fields"]["resultJson"]="{";
            if(i==5)settings["uvReferenceMesh"]=Json.Parse("{\"$type\":\"whimtex.asset\",\"recordVersion\":1,\"$minimumReaderVersion\":1,\"$fields\":{\"localId\":\"bad\"}}");
            Throws<Exception>(t,()=>{var model=new Json(Storage("DecodeJson",bad.ToString()));using var parsed=WhimTexDocumentJson.Read(model.ToString(),false);},"Reject malformed settings "+i);
        }
        var badComments=CommentBytes(doc);Array.Resize(ref badComments,badComments.Length-1);
        using(var corrupt=DocumentContainer()) {
            corrupt.Set("comments",badComments);
            Throws<Exception>(t,()=>owned.Track(RasterRead(bytes,corrupt)),"Truncated comments fail");
            var valid=CommentBytes(doc);var unknown=new byte[valid.Length+5];Array.Copy(valid,unknown,valid.Length-1);
            unknown[valid.Length-1]=67; // Unknown field 1, Int32 wire kind; zero value then End.
            corrupt.Set("comments",unknown);
            var forward=owned.Track(RasterRead(bytes,corrupt));
            using var saved=new WhimTexDocumentContainer();RasterWrite(forward,saved);
            var retained=saved.Get("comments");
            t.Equal(67,(int)retained[retained.Length-6],"Unknown streaming comment field survives resave");
        }
        var empty=DocumentFixture(owned,0);using var ec=new WhimTexDocumentContainer();ec.Set("comments",CommentBytes(doc));
        RasterWrite(empty,ec);t.True(!ec.Contains("comments"),"Empty document removes stale comments block");
        // Missing current settings fields use frozen defaults; no live constructor dependence.
        var missing=wire.DeepClone();missing["$root"]["$fields"]["settings"]["$fields"].RemoveAll();
        using(var defaults=WhimTexDocumentJson.Read(new Json(Storage("DecodeJson",missing.ToString())).ToString(),false)) {
            t.Equal(FilterMode.Bilinear,defaults.Document.outputFilter,"Frozen output filter");t.Equal(Color.white,defaults.Document.ambientColor,"Frozen ambient");
        }
        using(var dc=new WhimTexDocumentContainer()) {
            var defaults=owned.Track(RasterRead(IndependentDocumentWire(false),dc));
            t.Equal(FilterMode.Point,defaults.outputFilter,"Independent binary pins settings field 0");
            t.Equal(23,defaults.commentNumberSequence,"Independent binary pins settings field 11");
            t.Equal(512,defaults.width,"Frozen absent width");
            Throws<Exception>(t,()=>owned.Track(RasterRead(IndependentDocumentWire(true),dc)),"Future required document version rejects");
        }
        var large=DocumentFixture(owned,1);var colors=new System.Collections.Generic.List<Color>(65537);
        for(int i=0;i<65537;i++)colors.Add(Color.white);RasterSet(large,"colorHistory",colors);
        using(var legacy=new WhimTexDocumentContainer()) {
            var lb=RasterWrite(large,legacy);var lw=Json.Parse((string)Storage("EncodeRecordsJson",Storage("ReadRecords",lb)));
            t.Equal(2,(int)lw["$root"]["documentVersion"],"Oversized history uses typed document reader 2");
            t.Equal((int)'W',(int)legacy.Get("comments")[0],"Large history keeps typed comments");
            var lr=owned.Track(RasterRead(lb,legacy));
            t.Equal(65537,((System.Collections.IList)RasterGet(lr,"colorHistory")).Count,"Oversized history is not truncated");
            t.Equal(large.comments[0].messages[0].text,lr.comments[0].messages[0].text,"Typed history retains comments");
        }
    });
    static byte[] IndependentDocumentWire(bool future)
    {
        using var stream=new MemoryStream();using var w=new BinaryWriter(stream,System.Text.Encoding.UTF8,true);
        void Var(uint x){while(x>=128){w.Write((byte)(x|128));x>>=7;}w.Write((byte)x);}
        void Text(string s){var bytes=System.Text.Encoding.UTF8.GetBytes(s);Var((uint)bytes.Length);w.Write(bytes);}
        void Tag(int id,uint kind)=>Var(((uint)id+1)<<5|kind);
        w.Write(new byte[]{87,84,82,87,1});Text("whimtex.document");Var(future?3u:2u);Var(future?3u:2u);
        Tag(6,18);Text("");Var(1);Var(1);Tag(0,3);w.Write((int)FilterMode.Point);Tag(11,3);w.Write(23);Var(0);Var(0);
        return stream.ToArray();
    }
    static WhimTexCommentMask DocumentRoundtripMask(WhimTexDocument doc,int number)=>doc.comments.Find(x=>x.number==number).messages[0].attachments[2].mask;
    public static string RunTypedDocumentFile()=>TestContext.Run("Document settings TIFF, references and attachments",t=>
    {
        using var owned=new Owned();var doc=DocumentFixture(owned,2);string folder=owned.Folder();
        var mesh=new Mesh {name="Storage UV mesh",vertices=new[]{Vector3.zero,Vector3.right,Vector3.up},triangles=new[]{0,1,2},uv=new[]{Vector2.zero,Vector2.right,Vector2.up}};
        string meshPath=folder+"/mesh.asset";AssetDatabase.CreateAsset(mesh,meshPath);RasterSet(doc,"uvReferenceMesh",mesh);
        var cookie=new Texture2D(2,2);cookie.SetPixels(new[]{Color.red,Color.green,Color.blue,Color.white});cookie.Apply();
        string cookiePath=folder+"/cookie.asset";AssetDatabase.CreateAsset(cookie,cookiePath);doc.lights[0].cookie=cookie;
        doc.comments[0].messages[0].attachments.Add(WhimTexCommentAttachment.ForAsset(mesh));
        doc.comments[1].messages[0].attachments.Add(WhimTexCommentAttachment.ForAsset(cookie));
        var expected=Full(doc);var baseline=owned.Track(doc.ComposeCanvas()).GetPixels();
        string path=WhimTexDocumentFile.Save(doc,folder+"/document.tiff");
        var loaded=owned.Track(WhimTexDocumentFile.Load(path));SameJson(t,expected,Full(loaded),"TIFF settings and attachments");
        t.True(RasterGet(loaded,"uvReferenceMesh")==mesh,"UV mesh identity");t.True(loaded.lights[0].cookie==cookie,"Cookie identity");
        t.True(loaded.comments[0].messages[0].attachments[3].ResolveAsset()==mesh,"Attachment asset identity");
        var image=owned.Track(loaded.ComposeCanvas()).GetPixels();for(int i=0;i<image.Length;i++)for(int ch=0;ch<4;ch++)t.Near(baseline[i][ch],image[i][ch],.00001,"TIFF pixels");
        WhimTexDocumentFile.Save(loaded,path);SameJson(t,expected,Full(owned.Track(WhimTexDocumentFile.Load(path))),"TIFF resave");
        // Delete only owned assets. Both the settings reader and comments retain the identities.
        AssetDatabase.DeleteAsset(meshPath);AssetDatabase.DeleteAsset(cookiePath);
        var absent=owned.Track(WhimTexDocumentFile.Load(path));
        t.True(RasterGet(absent,"uvReferenceMesh")==null,"Missing UV mesh");t.True(absent.lights[0].cookie==null,"Missing cookie");
        var missing=DocumentFull(absent);SameJson(t,expected,missing,"Missing references retain full identity");
        WhimTexDocumentFile.Save(absent,path,allowDataLoss:true);
        SameJson(t,missing,DocumentFull(owned.Track(WhimTexDocumentFile.Load(path))),"Missing references survive resave");
        // Shared embedded cookie and layer texture still resolve through one resource cache.
        var embedded=DocumentFixture(owned,1);var pixels=RasterTexture(owned,4,4,TextureFormat.RGBA32,true);
        var file=new FileLayerBehaviour {sourceTexture=pixels};RasterSet(file,"sourceAssigned",true);
        embedded.layers.Add(new Layer(file));embedded.lights[0].cookie=pixels;embedded.lights[1].cookie=pixels;
        Call(embedded,"NormalizeModel");
        var restored=DocumentRoundtrip(owned,embedded);
        t.True(restored.lights[0].cookie==restored.lights[1].cookie && restored.lights[0].cookie==((FileLayerBehaviour)restored.layers[1].Behaviour).sourceTexture,"Shared texture identity across lights and layers");
        t.Equal(Convert.ToBase64String(pixels.GetRawTextureData()),Convert.ToBase64String(restored.lights[0].cookie.GetRawTextureData()),"Embedded cookie pixels");
    });
}
