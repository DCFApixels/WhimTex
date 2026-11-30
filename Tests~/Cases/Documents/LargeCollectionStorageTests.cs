using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;
using DCFApixels.WhimTex;
using WhimTex.Tests;

public static partial class DocumentVersioningTests
{
    const string LargeFixtures="Packages/com.dcfapixels.whimtex/Tests~/Fixtures/LargeCollectionsV1/";
    static List<float> LargeFloats(int count)=>Enumerable.Range(0,count).Select(i=>.5f+i%17*.125f).ToList();
    static WhimTexDocument LargeFixture(Owned owned,int count)
    {
        var doc=owned.Track(ScriptableObject.CreateInstance<WhimTexDocument>());doc.hideFlags=HideFlags.HideAndDontSave;
        doc.width=8;doc.height=8;
        Add(doc.layers,new ShapeLayerBehaviour {dashPattern=LargeFloats(count)},"Shape");
        var boolean=new BooleanGroupLayerBehaviour();boolean.style.dashPattern=LargeFloats(2);
        Add(doc.layers,boolean,"Boolean");
        var morph=new MorphGroupLayerBehaviour();var group=Add(doc.layers,morph,"Morph");
        var a=Add(group.children,new ShapeLayerBehaviour(),"A");var b=Add(group.children,new ShapeLayerBehaviour(),"B");
        var transition=new MorphTransition {fromId=a.Id,toId=b.Id};
        var segment=new MorphSegment {fromStart=new Vector2(.1f,.2f),fromEnd=new Vector2(.8f,.7f),toStart=new Vector2(.2f,.2f),toEnd=new Vector2(.7f,.8f)};segment.marks=Enumerable.Range(0,count).Select(i=>new Vector2((i+1f)/(count+1),(i+1f)/(count+1))).ToList();
        transition.segments.Add(segment);morph.transitions.Add(transition);
        RasterSet(doc,"colorHistory",Enumerable.Range(0,count).Select(i=>new Color(i%11/11f,.25f,.5f,1)).ToList());
        var names=(IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(RasterType("WhimTexDocument+LayerNameCounter")));
        for(int i=0;i<count;i++){var name=Activator.CreateInstance(RasterType("WhimTexDocument+LayerNameCounter"),true);RasterSet(name,"prefix","n"+i);RasterSet(name,"next",i+1);names.Add(name);}
        RasterSet(doc,"layerNameCounters",names);
        doc.comments.Add(new WhimTexComment {id="large-comment",number=1,messages=new List<WhimTexCommentMessage>{new WhimTexCommentMessage{id="large-message",text="Large collections",author="Test"}}});
        Call(doc,"NormalizeModel");return doc;
    }
    static void LargeCheck(TestContext t,WhimTexDocument doc,int count)
    {
        var shape=(ShapeLayerBehaviour)doc.layers[0].Behaviour;var boolean=(BooleanGroupLayerBehaviour)doc.layers[1].Behaviour;
        var marks=((MorphGroupLayerBehaviour)doc.layers[2].Behaviour).transitions[0].segments[0].marks;
        var colors=(List<Color>)RasterGet(doc,"colorHistory");var names=(IList)RasterGet(doc,"layerNameCounters");
        t.Equal(count,shape.dashPattern.Count,"Shape count");t.Equal(2,boolean.style.dashPattern.Count,"Boolean retains its geometry limit");
        t.Equal(count,marks.Count,"Morph count");t.Equal(count,colors.Count,"History count");t.True(names.Count>=count,"Name counters count");
        bool same=true;for(int i=0;i<count;i++)same &= shape.dashPattern[i]==.5f+i%17*.125f &&
            marks[i]==new Vector2((i+1f)/(count+1),(i+1f)/(count+1)) && colors[i]==new Color(i%11/11f,.25f,.5f,1) &&
            (string)RasterGet(names[i],"prefix")=="n"+i && (int)RasterGet(names[i],"next")==i+1;
        t.True(same,"Every value and its order");t.Equal("Large collections",doc.comments[0].messages[0].text,"Comments retained");
    }
    static void LargeZip(string path,byte[] bytes){using var file=File.Create(path);using var zip=new GZipStream(file,System.IO.Compression.CompressionLevel.Optimal);zip.Write(bytes,0,bytes.Length);}
    static byte[] LargeUnzip(string path){using var file=File.OpenRead(path);using var zip=new GZipStream(file,CompressionMode.Decompress);using var bytes=new MemoryStream();zip.CopyTo(bytes);return bytes.ToArray();}
    public static string CaptureLargeCollections()=>TestContext.Run("Freeze pre-change large JSON fallback",t=> {
        const string folder="Temp/WhimTex/LargeCollectionsV1";if(Directory.Exists(folder)&&Directory.GetFiles(folder).Length>0)throw new IOException("Frozen input exists");Directory.CreateDirectory(folder);
        using var owned=new Owned();var doc=LargeFixture(owned,65537);LargeCheck(t,doc,65537);using var c=new WhimTexDocumentContainer();
        var bytes=RasterWrite(doc,c);using var copy=RasterCopy(c);var loaded=owned.Track(RasterRead(bytes,copy));LargeCheck(t,loaded,65537);
        LargeZip(folder+"/before.bin.gz",bytes);LargeZip(folder+"/before.container.gz",c.Serialize());
        t.True(((string)Storage("EncodeRecordsJson",Storage("ReadRecords",bytes))).Contains("whimtex.behaviour-json"),"Old fallback captured");
    });
    static WhimTexDocument LargeReadFrozen(Owned owned)
    {using var c=WhimTexDocumentContainer.Parse(LargeUnzip(LargeFixtures+"before.container.gz"));return owned.Track(RasterRead(LargeUnzip(LargeFixtures+"before.bin.gz"),c));}
    public static string RunLargeMigration()=>TestContext.Run("Large collections: old JSON migration and typed chunks",t=> {
        using var owned=new Owned();var manifest=Json.Parse(File.ReadAllText(LargeFixtures+"manifest.json"));
        using(var sha=SHA256.Create())for(int i=0;i<manifest["files"].Count;i++) {
            var f=manifest["files"][i];t.Equal((string)f["sha256"],BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(LargeFixtures+(string)f["file"]))).Replace("-","").ToLowerInvariant(),"Frozen bytes authenticated");
        }
        var doc=LargeReadFrozen(owned);LargeCheck(t,doc,65537);
        using var c=new WhimTexDocumentContainer();byte[] bytes=RasterWrite(doc,c);
        var wire=Json.Parse((string)Storage("EncodeRecordsJson",Storage("ReadRecords",bytes)));
        t.Equal(2,(int)wire["$root"]["documentVersion"],"Typed document envelope");
        var fields=wire["$root"]["$fields"];t.True(fields["settingsV1"]==null,"No settings JSON fallback");
        t.Equal(2,(int)fields["settings"]["recordVersion"],"Large settings layout 2");
        t.True(!wire.ToString().Contains("whimtex.behaviour-json"),"No behaviour JSON fallback");
        t.True(c.Get("comments")[0]=='W',"Comments always use typed storage");
        var shape=fields["layers"]["$items"][0]["$fields"]["behaviour"];
        t.Equal(2,(int)shape["behaviourVersion"],"Large Shape layout 2");
        t.Equal(2,(int)shape["$minimumReaderVersion"],"Required reader advances");
        var chunks=shape["$fields"]["dashPatternChunks"];
        t.Equal(2,(int)chunks["$count"],"Two chunks");t.Equal(65536,(int)chunks["$items"][0]["$count"],"Full first chunk");t.Equal(1,(int)chunks["$items"][1]["$count"],"Final tail");
        using var input=RasterCopy(c);var loaded=owned.Track(RasterRead(bytes,input));LargeCheck(t,loaded,65537);
        using var again=new WhimTexDocumentContainer();t.True(bytes.SequenceEqual(RasterWrite(loaded,again)),"Deterministic typed rewrite");
        // Each chunk remains an ordinary bounded WTRW sequence; reject malformed partitions.
        foreach(int kind in Enumerable.Range(0,5)) {
            var bad=wire.DeepClone();var b=bad["$root"]["$fields"]["layers"]["$items"][0]["$fields"]["behaviour"];
            var items=b["$fields"]["dashPatternChunks"]["$items"];
            if(kind==0)items[0]=Json.Scalar(null);
            if(kind==1)items[0]=Json.Parse("{\"$count\":0,\"$items\":[]}");
            if(kind==2)items[0]=Json.Parse("{\"$count\":1,\"$items\":[1]}");
            if(kind==3)items[0]["$count"]=65537;
            if(kind==4)b["$minimumReaderVersion"]=3;
            Throws<Exception>(t,()=>Storage("DecodeJson",bad.ToString()),"Malformed chunk/reader rejected "+kind);
        }
    });
    public static string RunLargeBoundaries()=>TestContext.Run("Large sequence boundaries and lossless minimum layouts",t=> {
        using var owned=new Owned();var doc=owned.Track(ScriptableObject.CreateInstance<WhimTexDocument>());
        var shape=new ShapeLayerBehaviour();Add(doc.layers,shape,"Boundary");Call(doc,"NormalizeModel");
        foreach(int size in new[]{0,1,65535,65536,65537,131072,131073}) {
            shape.dashPattern=LargeFloats(size);using var c=new WhimTexDocumentContainer();var bytes=RasterWrite(doc,c);
            var wire=Json.Parse((string)Storage("EncodeRecordsJson",Storage("ReadRecords",bytes)));
            var b=wire["$root"]["$fields"]["layers"]["$items"][0]["$fields"]["behaviour"];
            t.Equal(size<=65536?1:2,(int)b["behaviourVersion"],"Minimum layout "+size);
            var loaded=owned.Track(RasterRead(bytes,c));t.True(shape.dashPattern.SequenceEqual(((ShapeLayerBehaviour)loaded.layers[0].Behaviour).dashPattern),"Every element across boundary "+size);
        }
        var boolean=new BooleanGroupLayerBehaviour();boolean.style.dashPattern=LargeFloats(257);
        var invalid=owned.Track(ScriptableObject.CreateInstance<WhimTexDocument>());Add(invalid.layers,boolean,"Invalid geometry");
        using var badContainer=new WhimTexDocumentContainer();
        Throws<Exception>(t,()=>RasterWrite(invalid,badContainer),"Existing geometry limit is not relaxed by chunking");
    });
    public static string RunLargeFile()=>TestContext.Run("Large typed collections: Undo/Redo and TIFF",t=> {
        using var owned=new Owned();var doc=LargeReadFrozen(owned);LargeCheck(t,doc,65537);
        Undo.IncrementCurrentGroup();Undo.RegisterCompleteObjectUndo(doc,"Prime large document");doc.pixelScale=2;
        Undo.FlushUndoRecordObjects();Undo.PerformUndo();Undo.ClearUndo(doc);
        Undo.IncrementCurrentGroup();Undo.RegisterCompleteObjectUndo(doc,"Edit chunk boundary");
        ((ShapeLayerBehaviour)doc.layers[0].Behaviour).dashPattern[65536]=19;
        ((List<Color>)RasterGet(doc,"colorHistory"))[65536]=Color.red;
        Undo.FlushUndoRecordObjects();Undo.PerformUndo();LargeCheck(t,doc,65537);
        Undo.PerformRedo();t.Equal(19f,((ShapeLayerBehaviour)doc.layers[0].Behaviour).dashPattern[65536],"Redo tail edit");
        t.Equal(Color.red,((List<Color>)RasterGet(doc,"colorHistory"))[65536],"Redo history tail");
        foreach(var layer in doc.layers)layer.enabled=false;
        Add(doc.layers,new ColorFillLayerBehaviour {color=Color.cyan},"Visible");
        string path=owned.Folder()+"/large.tiff";WhimTexDocumentFile.Save(doc,path);
        var loaded=owned.Track(WhimTexDocumentFile.Load(path));t.Equal(19f,((ShapeLayerBehaviour)loaded.layers[0].Behaviour).dashPattern[65536],"TIFF tail after Redo");
        t.Equal(Color.red,((List<Color>)RasterGet(loaded,"colorHistory"))[65536],"TIFF history edit");
        ((ShapeLayerBehaviour)loaded.layers[0].Behaviour).dashPattern[65536]=.5f+65536%17*.125f;
        ((List<Color>)RasterGet(loaded,"colorHistory"))[65536]=new Color(65536%11/11f,.25f,.5f,1);
        LargeCheck(t,loaded,65537);WhimTexDocumentFile.Save(loaded,path);LargeCheck(t,owned.Track(WhimTexDocumentFile.Load(path)),65537);
    });
}
