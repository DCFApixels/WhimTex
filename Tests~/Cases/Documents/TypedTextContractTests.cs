using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using DCFApixels.WhimTex;
using UnityEditor;
using UnityEngine;
using WhimTex.Tests;

public static partial class DocumentVersioningTests
{
    const string TextFixtures="Packages/com.dcfapixels.whimtex/Tests~/Fixtures/StorageTextV4/";
    sealed class TextCodec:IDisposable
    {
        internal readonly Owned owned=new Owned();
        internal WhimTexDocument Read(byte[] bytes)
        {using var container=new WhimTexDocumentContainer();return owned.Track(RasterRead(bytes,container));}
        internal WhimTexDocument Read(string name)=>Read(File.ReadAllBytes(TextFixtures+name+".bin"));
        internal byte[] Write(WhimTexDocument doc)
        {using var container=new WhimTexDocumentContainer();return RasterWrite(doc,container);}
        public void Dispose()=>owned.Dispose();
    }
    static TextLayerBehaviour TextOwner(WhimTexDocument doc,int index=0)=>(TextLayerBehaviour)doc.layers[index].Behaviour;
    static Json TextFull(WhimTexDocument doc)=>Json.Parse(WhimTexDocumentJson.Write(doc,new WhimTexJsonWriteOptions {Mode=WhimTexJsonWriteMode.Full,AllowDataLoss=true}).Json);
    static Json TextFields(Json wire)=>wire["$root"]["$fields"]["layers"]["$items"][0]["$fields"]["behaviour"]["$fields"];
    static void TextUndoEqual(TestContext t,Json expected,Json actual,string label)
    {
        // Native Undo canonicalizes absent strings to empty. Only these two optional
        // paint strings become absent again when an installed font rebakes solid text.
        expected=expected.DeepClone();actual=actual.DeepClone();
        foreach(var state in new[]{expected,actual})for(int i=0;i<state["layers"].Count;i++)
            foreach(string key in new[]{"fallbackPaint","fallbackPaintKey"}) {
                var fields=state["layers"][i]["behaviour"]["data"];
                if(string.IsNullOrEmpty((string)fields[key]))fields[key]=Json.Scalar(null);
            }
        SameJson(t,expected,actual,label);
    }
    static void TextRawState(TestContext t,WhimTexDocument doc,Json expected,string label)
    {
        for(int i=0;i<doc.layers.Count;i++)
            SameJson(t,expected["layers"][i]["behaviour"]["data"],Json.Parse(new Json(RasterStatic("WhimTexDocumentJson","StorageOwnerFields",TextOwner(doc,i),false)).ToString()),label+"/"+i);
    }
    static Color[] TextRender(Owned owned,WhimTexDocument doc)=>owned.Track(doc.ComposeCanvas()).GetPixels();
    static void TextOracle(TestContext t,Color[] actual,string file)
    {
        using var reader=new BinaryReader(File.OpenRead(TextFixtures+file));
        t.Equal((long)actual.Length*16,reader.BaseStream.Length,"Oracle dimensions "+file);
        bool visible=false;
        for(int i=0;i<actual.Length;i++) {
            visible|=actual[i].a>.01f;
            for(int c=0;c<4;c++)t.Near(reader.ReadSingle(),actual[i][c],.00001,"Oracle "+file+"/"+i+"/"+c);
        }
        t.True(visible,"Text oracle is not blank: "+file);
    }
    public static string RunTypedText()=>TestContext.Run("Typed Text: migration, retained appearance, Undo, defaults and rejection",t=>
    {
        using var codec=new TextCodec();var manifest=Json.Parse(File.ReadAllText(TextFixtures+"manifest.json"));
        using(var sha=SHA256.Create())for(int i=0;i<manifest["files"].Count;i++) {
            var file=manifest["files"][i];byte[] data=File.ReadAllBytes(TextFixtures+(string)file["file"]);
            t.Equal((string)file["sha256"],BitConverter.ToString(sha.ComputeHash(data)).Replace("-","").ToLowerInvariant(),"Authenticate frozen Text file");
        }
        var doc=codec.Read("before-text");var expected=Json.Parse(File.ReadAllText(TextFixtures+"before-text-state.json"));
        TextRawState(t,doc,expected,"Previous bridge retains exact fields before any rebake");
        var bytes=codec.Write(doc);var loaded=codec.Read(bytes);
        TextRawState(t,loaded,expected,"Typed records retain exact fields before any rebake");
        SameJson(t,expected,TextFull(loaded),"Full model roundtrip");
        var wire=Json.Parse((string)Storage("EncodeRecordsJson",Storage("ReadRecords",bytes)));
        t.True(!wire.ToString().Contains("whimtex.behaviour-json"),"Text uses explicit records");
        t.Equal("whimtex.text",(string)wire["$root"]["$fields"]["layers"]["$items"][0]["$fields"]["behaviour"]["$type"],"Stable Text type ID");
        using(var json=WhimTexDocumentJson.Read(new Json(Storage("DecodeJson",wire.ToString())).ToString(),false))
            TextRawState(t,json.Document,expected,"Diagnostic JSON parity");
        string alias=wire.ToString().Replace("\"whimtex.text\"","\"text\"");
        using(var json=WhimTexDocumentJson.Read(new Json(Storage("DecodeJson",alias)).ToString(),false))
            TextRawState(t,json.Document,expected,"Short alias remains readable");
        var copy=codec.owned.Track((WhimTexDocument)Invoke(typeof(WhimTexDocumentFile).GetMethod("CreateEditableCopy",BindingFlags.Static|BindingFlags.NonPublic),null,loaded,false));
        TextOwner(copy).text="Independent copy";TextOwner(copy).gradient.SetKeys(new[]{new GradientColorKey(Color.red,0),new GradientColorKey(Color.blue,1)},new[]{new GradientAlphaKey(.5f,0),new GradientAlphaKey(1,1)});
        TextRawState(t,loaded,expected,"Copy edits leave source unchanged");

        var edited=codec.Read(bytes);Undo.IncrementCurrentGroup();Undo.RegisterCompleteObjectUndo(edited,"Text native baseline");
        TextOwner(edited).fontSize+=1;Undo.FlushUndoRecordObjects();Undo.PerformUndo();Undo.ClearUndo(edited);
        var before=TextFull(edited);Undo.IncrementCurrentGroup();Undo.RegisterCompleteObjectUndo(edited,"Text storage edit");
        TextOwner(edited).text="Edited Ω";TextOwner(edited).fontSize=29;TextOwner(edited).spacing=new TextSpacing {character=.12f};
        TextOwner(edited).layoutMode=TextLayoutMode.Frame;TextOwner(edited).frameSize=new Vector2(130,70);
        TextOwner(edited,2).gradientEnd=new Vector2(.8f,.2f);
        var after=TextFull(edited);Undo.FlushUndoRecordObjects();Undo.PerformUndo();
        TextUndoEqual(t,before,TextFull(edited),"Native Undo retains source, layout and fallback");
        Undo.PerformRedo();TextUndoEqual(t,after,TextFull(edited),"Native Redo retains the edit");
        TextUndoEqual(t,after,TextFull(codec.Read(codec.Write(edited))),"Redo save/read");

        for(int variant=0;variant<7;variant++) {
            var bad=wire.DeepClone();var fields=TextFields(bad);
            if(variant==0)fields["fontSize"]=0;
            if(variant==1)fields["spacing"]["$fields"]["word"]=11;
            if(variant==2)fields["alignment"]=999;
            if(variant==3)fields["gradient"]=Json.Scalar(null);
            if(variant==4)fields["text"]=new string('x',8193);
            if(variant==5)fields["unexpected"]=1;
            if(variant==6)fields["fallbackPixelScale"]=0;
            Throws<Exception>(t,()=>Storage("DecodeJson",bad.ToString()),"Reject invalid Text field "+variant);
        }
        var defaults=codec.Read(TextIndependentWire(false));var text=TextOwner(defaults);
        t.Equal("Ω\nTyped",text.text,"Independent wire pins string field 0");t.Equal(23.5f,text.fontSize,"Independent wire pins float field 5");
        t.Equal(new Vector2(256,128),text.frameSize,"Frozen missing frame default");
        t.Equal(TextWrapping.Words,text.wrapping,"Frozen missing wrapping default");
        t.Equal(1f,(float)RasterGet(text,"fallbackPixelScale"),"Frozen fallback scale");
        t.True(RasterGet(text,"fallbackPng")==null,"Missing appearance remains null");
        Throws<Exception>(t,()=>codec.Read(TextIndependentWire(true)),"Future required Text version rejected");
        var truncated=new byte[bytes.Length-1];Array.Copy(bytes,truncated,truncated.Length);
        Throws<Exception>(t,()=>codec.Read(truncated),"Truncated Text document rejected");
    });
    static byte[] TextIndependentWire(bool future)
    {
        using var stream=new MemoryStream();using var w=new BinaryWriter(stream,Encoding.UTF8,true);
        void Var(uint x){while(x>=128){w.Write((byte)(x|128));x>>=7;}w.Write((byte)x);}
        void Tag(int id,uint kind)=>Var(((uint)id+1)<<5|kind);
        void Text(string value){var data=Encoding.UTF8.GetBytes(value);Var((uint)data.Length);w.Write(data);}
        void Header(string type,uint version,uint minimum){Text(type);Var(version);Var(minimum);}
        w.Write(new byte[]{87,84,82,87,1});Header("whimtex.document",1,1);
        Tag(0,3);w.Write(160);Tag(1,3);w.Write(96);Tag(3,9);Text("{}");
        Tag(4,19);Var(1);w.Write((byte)18);Header("",3,3);
        Tag(0,9);Text("independent-text");Tag(7,18);Header("",1,1);Var(0);
        Tag(8,18);Header("whimtex.text",future?2u:1u,future?2u:1u);
        Tag(0,9);Text("Ω\nTyped");Tag(1,9);Text("__WhimTexAbsentTestFont__");Tag(5,7);w.Write(23.5f);
        Var(0);Var(0);Var(0);w.Flush();return stream.ToArray();
    }
    public static string RunTypedTextFiles()=>TestContext.Run("Text TIFF: original render, missing font, Undo and resave",t=>
    {
        using var codec=new TextCodec();
        for(int variant=0;variant<4;variant++) {
            string name="render-"+variant;var doc=codec.Read(name);var owner=TextOwner(doc);string font=owner.fontFamily;
            t.True((bool)RasterStatic("SystemFontCatalog","Contains",font),"Frozen fixture font is installed for native render comparison");
            var expected=Json.Parse(File.ReadAllText(TextFixtures+name+"-state.json"));
            TextRawState(t,doc,expected,"Old appearance before rebake");
            var typed=codec.Read(codec.Write(doc));TextOracle(t,TextRender(codec.owned,typed),name+".rgba");
            string path=WhimTexDocumentFile.Save(typed,codec.owned.Folder()+"/text-"+variant+".tiff");
            var reopened=codec.owned.Track(WhimTexDocumentFile.Load(path));TextRawState(t,reopened,expected,"TIFF preserves saved fields");
            TextOracle(t,TextRender(codec.owned,reopened),name+".rgba");
            using(new MissingTextFont(font)) {
                var absent=codec.owned.Track(WhimTexDocumentFile.Load(path));var text=TextOwner(absent);
                t.True(!(bool)text.GetType().GetProperty("FontAvailable",Instance).GetValue(text),"Reader sees unavailable font");
                t.True((bool)text.GetType().GetProperty("HasSavedAppearance",Instance).GetValue(text),"Matching saved appearance retained");
                TextRawState(t,absent,expected,"Missing-font load does not regenerate saved appearance");
                t.True(!string.IsNullOrEmpty((string)RasterGet(absent,"documentLoadWarning")),"Missing-font notice retained");
                TextOracle(t,TextRender(codec.owned,absent),name+"-missing.rgba");
                // The existing file API asks for acknowledgement of load warnings.
                WhimTexDocumentFile.Save(absent,path,allowDataLoss:true);
                var again=codec.owned.Track(WhimTexDocumentFile.Load(path));TextRawState(t,again,expected,"Missing-font resave preserves exact blobs");
                TextOracle(t,TextRender(codec.owned,again),name+"-missing.rgba");
                Undo.IncrementCurrentGroup();Undo.RegisterCompleteObjectUndo(again,"Missing-font Text edit");TextOwner(again).text="Different layout";
                Undo.FlushUndoRecordObjects();
                var blank=TextRender(codec.owned,again);bool visible=false;foreach(var p in blank)visible|=p.a>.0001f;
                t.True(!visible,"A stale saved layout is not displayed after source edit");
                Undo.PerformUndo();TextOracle(t,TextRender(codec.owned,again),name+"-missing.rgba");
                Undo.PerformRedo();visible=false;foreach(var p in TextRender(codec.owned,again))visible|=p.a>.0001f;
                t.True(!visible,"Redo restores the unmatched layout");Undo.PerformUndo();
            }
            var restored=codec.owned.Track(WhimTexDocumentFile.Load(path));
            TextOracle(t,TextRender(codec.owned,restored),name+".rgba");
            WhimTexDocumentFile.Save(restored,path);
            TextRawState(t,codec.owned.Track(WhimTexDocumentFile.Load(path)),expected,"Font returns; second native save/open retains metadata");
        }
    });
}
