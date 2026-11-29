using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using UnityEngine;
using DCFApixels.WhimTex;
using WhimTex.Tests;
using Object = UnityEngine.Object;

public static partial class DocumentVersioningTests
{
    const string DocumentStorageFolder="Temp/WhimTex/TypedDocumentStorage";
    static WhimTexDocument DocumentFixture(Owned owned,int threads=64)
    {
        var doc=owned.Track(ScriptableObject.CreateInstance<WhimTexDocument>());doc.hideFlags=HideFlags.HideAndDontSave;
        doc.width=48;doc.height=32;doc.pixelScale=2.5f;doc.outputFilter=FilterMode.Point;doc.outputSrgb=false;
        doc.ambientColor=new Color(.1f,.2f,.4f,.8f);
        doc.layers.Add(new Layer(new ColorFillLayerBehaviour()){layerName="Storage source"});
        Call(doc,"NormalizeModel");
        RasterSet(doc,"uvReferenceChannel",2);RasterSet(doc,"uvReferenceSubmesh",3);
        RasterSet(doc,"colorHistory",new List<Color>{new Color(2,.4f,.2f,.7f),Color.cyan});
        RasterSet(doc,"nextCopyNumber",71);
        for(int i=0;i<32;i++)doc.lights.Add(new WhimTexLight {id="light-"+i,name="Lamp "+i,enabled=i%2==0,
            type=(WhimTexLightType)(i%4),color=new Color(.4f,.7f,1.2f,1),intensity=1.3f,
            position=new Vector3(i,17,38),direction=new Vector3(.2f,-.3f,-1),range=128,falloff=1.7f,
            angle=47,softness=.31f,areaShape=(WhimTexAreaLightShape)(i%2),size=new Vector2(23,31),rotation=37});
        for(int i=0;i<threads;i++) {
            var comment=new WhimTexComment {id="thread-"+i,number=i+1,anchor=new Vector2(-.1f+i*.01f,1.2f),
                resolved=i%3==0,awaitingReview=i%3==1,color=new Color(.3f,.5f,.7f),useAuthorColor=i%2==0};
            for(int j=0;j<4;j++) {
                var message=new WhimTexCommentMessage {id="message-"+i+"-"+j,author="Author "+j,
                    text="Текст / 评论 / Ω\n"+new string('x',192),createdUtcTicks=638000000000000000L+i,
                    editedUtcTicks=638000000000000010L+i,agentWorkId="work-"+i,agentContentHash="hash-"+j};
                message.attachments.Add(WhimTexCommentAttachment.ForLayer(doc.layers[0]));
                message.attachments.Add(new WhimTexCommentAttachment {assetGuid="abcdef0123456789abcdef0123456789",localId=11400000,name="Unavailable asset"});
                if(j==0) {var pixels=new byte[64];for(int p=0;p<pixels.Length;p++)pixels[p]=(byte)(1+(p+i)%254);
                    var mask=WhimTexCommentMask.Capture(pixels,8,8);mask.id=i.ToString("x32");
                    message.attachments.Add(WhimTexCommentAttachment.ForMask(mask));}
                comment.messages.Add(message);
            }
            doc.comments.Add(comment);
            doc.agentReceipts.Add(new WhimTexAgentReceipt {workId="work-"+i,requestId="request-"+i,requestHash="hash-"+i,
                resultJson="{\"ok\":true,\"number\":"+i+"}",createdUtcTicks=638000000000000000L+i});
        }
        doc.commentNumberSequence=threads+100;Call(doc,"NormalizeModel");return doc;
    }
    public static string DocumentBefore()=>DocumentBenchmark("before-document");
    public static string DocumentAfter()=>DocumentBenchmark("after-document");
    static string DocumentBenchmark(string label)=>TestContext.Run("Document settings and comments measurements "+label,t=>
    {
        Directory.CreateDirectory(DocumentStorageFolder);string path=DocumentStorageFolder+"/"+label;
        if(File.Exists(path+".json"))throw new IOException("Refusing to overwrite measurement evidence");
        using var owned=new Owned();var doc=DocumentFixture(owned);using var container=new WhimTexDocumentContainer();using var meter=new RasterMeter();
        meter.Start();var bytes=RasterWrite(doc,container);var firstWrite=meter.Stop();
        meter.Start();var loaded=RasterRead(bytes,container);var firstRead=meter.Stop();
        var expected=Full(doc);try{SameJson(t,expected,Full(loaded),"Full settings/comments roundtrip");}finally{Object.DestroyImmediate(loaded);}
        var timer=new Stopwatch();double[] writes=new double[5],reads=new double[5];
        for(int batch=0;batch<5;batch++)for(int i=0;i<8;i++) {
            timer.Restart();RasterWrite(doc,container);timer.Stop();writes[batch]+=timer.Elapsed.TotalMilliseconds/8;
            timer.Restart();loaded=RasterRead(bytes,container);timer.Stop();reads[batch]+=timer.Elapsed.TotalMilliseconds/8;Object.DestroyImmediate(loaded);
        }
        Array.Sort(writes);Array.Sort(reads);meter.Start();RasterWrite(doc,container);var wa=meter.Stop();
        meter.Start();loaded=RasterRead(bytes,container);var ra=meter.Stop();
        try{SameJson(t,expected,Full(loaded),"Repeated transfer parity");}finally{Object.DestroyImmediate(loaded);}
        Json Sample(RasterSample s){var j=Json.Parse("{}");j["ms"]=s.ms;j["allocationBytes"]=(double)s.bytes;j["allocationEvents"]=s.events;return j;}
        var report=Json.Parse("{}");report["label"]=label;report["modelBytes"]=bytes.Length;report["commentsBytes"]=container.Get("comments").Length;
        report["warmWriteMs"]=writes[2];report["warmReadMs"]=reads[2];report["firstWrite"]=Sample(firstWrite);report["firstRead"]=Sample(firstRead);
        report["writeAllocation"]=Sample(wa);report["readAllocation"]=Sample(ra);
        File.WriteAllText(path+".json",report.ToString());File.WriteAllBytes(path+".bin",bytes);
        File.WriteAllBytes(path+".container",container.Serialize());File.WriteAllText(path+"-state.json",expected.ToString());
    });
}
