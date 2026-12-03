using System;
using System.Collections.Generic;
using DCFApixels.WhimTex.Storage;
using UnityEngine;

namespace DCFApixels.WhimTex
{
    public sealed partial class WhimTexDocument
    {
        internal sealed class SettingsRecord : StorageObject
        {
            internal FilterMode OutputFilter=FilterMode.Bilinear;
            internal WhimTexOutputPrecision OutputPrecision=WhimTexOutputPrecision.Auto;
            internal bool OutputSrgb=true;
            internal AssetStorageRecord UvMesh;
            internal int UvChannel, UvSubmesh=-1, NextCopyNumber=1, CommentNumberSequence;
            internal List<Color> ColorHistory=new();
            internal Color AmbientColor=Color.white;
            internal LightRecord[] Lights=Array.Empty<LightRecord>();
            List<LayerNameCounter> Names=new();
            internal List<WhimTexAgentReceipt> Receipts=new();
            internal static readonly RecordSchema<SettingsRecord> Schema = new RecordSchema<SettingsRecord>(
                "whimtex.document-settings", _ => new SettingsRecord(),new[] { new RecordLayout(2, 2,new FieldKey(0,"outputFilter"),
                new FieldKey(1,"outputPrecision"),
                new FieldKey(2,"outputSrgb"),
                new FieldKey(3,"uvReferenceMesh"),
                new FieldKey(4,"uvReferenceChannel"),
                new FieldKey(5,"uvReferenceSubmesh"),
                new FieldKey(7,"lights"),
                new FieldKey(8,"ambientColor"),
                new FieldKey(10,"nextCopyNumber"),
                new FieldKey(11,"commentNumberSequence"),
                new FieldKey(12,"agentReceipts"),
                    new FieldKey(13,"colorHistoryChunks"),
                    new FieldKey(14,"layerNameCounterChunks")) });
            internal static SettingsRecord Capture(WhimTexDocument doc, AssetStorageRecord mesh,
                Func<object,string,Texture2D,TextureStorageRecord> captureTexture)
            {
                var result=new SettingsRecord { OutputFilter=doc.outputFilter, OutputPrecision=doc.outputPrecision,
                    OutputSrgb=doc.outputSrgb, UvMesh=mesh, UvChannel=doc.uvReferenceChannel, UvSubmesh=doc.uvReferenceSubmesh,
                    ColorHistory=doc.colorHistory, AmbientColor=doc.ambientColor, Names=doc.layerNameCounters,
                    NextCopyNumber=doc.nextCopyNumber, CommentNumberSequence=doc.commentNumberSequence, Receipts=doc.agentReceipts,
                    Lights=doc.lights==null ? null : new LightRecord[doc.lights.Count] };
                if(result.Lights!=null) for(int i=0;i<result.Lights.Length;i++) {
                    var light=doc.lights[i];
                    if(light!=null) result.Lights[i]=new LightRecord(light) { Cookie=captureTexture(light,nameof(light.cookie),light.cookie) };
                }
                return result;
            }
            internal void Restore(WhimTexDocument doc,Mesh mesh,Func<TextureStorageRecord,object,string,Texture2D> texture)
            {
                doc.outputFilter=OutputFilter;doc.outputPrecision=OutputPrecision;doc.outputSrgb=OutputSrgb;
                doc.uvReferenceMesh=mesh;doc.uvReferenceChannel=UvChannel;doc.uvReferenceSubmesh=UvSubmesh;
                doc.colorHistory=ColorHistory;doc.ambientColor=AmbientColor;doc.layerNameCounters=Names;
                doc.nextCopyNumber=NextCopyNumber;doc.commentNumberSequence=CommentNumberSequence;doc.agentReceipts=Receipts;
                doc.lights=Lights==null ? null : new List<WhimTexLight>(Lights.Length);
                if(Lights!=null) foreach(var item in Lights) {
                    if(item==null) {doc.lights.Add(null);continue;}
                    item.Data.cookie=texture(item.Cookie,item.Data,nameof(WhimTexLight.cookie));doc.lights.Add(item.Data);
                }
            }
            public override void Transfer(ReadWriter rw)
            {
                while(rw.Next()) switch(rw.FieldID) {
                    case 0: OwnerStorage.Enum(rw,ref OutputFilter); break;
                    case 1: OwnerStorage.Enum(rw,ref OutputPrecision); break;
                    case 2: rw.Field(ref OutputSrgb, "outputSrgb"); break;
                    case 3: rw.Field(ref UvMesh, "uvReferenceMesh",AssetStorageRecord.Schema); break;
                    case 4: rw.Field(ref UvChannel, "uvReferenceChannel"); break;
                    case 5: rw.Field(ref UvSubmesh, "uvReferenceSubmesh"); break;
                    case 6: break;
                    case 7: rw.Items(ref Lights,LightRecord.Item); break;
                    case 8: OwnerStorage.Field(rw,ref AmbientColor); break;
                    case 9: break;
                    case 10: rw.Field(ref NextCopyNumber, "nextCopyNumber"); break;
                    case 11: rw.Field(ref CommentNumberSequence, "commentNumberSequence"); break;
                    case 12: LayerDataStorage.List(rw,ref Receipts,ReceiptRecord.Item); break;
                    case 13: StorageSequences.List(rw, ref ColorHistory, LayerDataStorage.ColorItem); break;
                    case 14: StorageSequences.List(rw, ref Names, NameRecord.Item); break;
                    default: rw.EndWrite(); break;
                }
            }
            sealed class NameRecord : StorageObject
            {
                LayerNameCounter Data;
                static readonly RecordSchema<NameRecord> Schema=new RecordSchema<NameRecord>("whimtex.layer-name-counter",_=>new NameRecord {Data=new LayerNameCounter {prefix=null,next=1} },new[]{new RecordLayout(1,1,
                    new FieldKey(0,"prefix"),
                    new FieldKey(1,"next")) });
                internal static readonly TransferItem<LayerNameCounter> Item=TransferValue;
                static void TransferValue(ReadWriter rw,ref LayerNameCounter value)
                {
                    var record=rw.IsReading || value==null ? null : new NameRecord {Data=value};
                    rw.Value(ref record,Schema);if(rw.IsReading)value=record?.Data;
                }
                public override void Transfer(ReadWriter rw)
                {
                    while(rw.Next()) switch(rw.FieldID) {
                        case 0: rw.Field(ref Data.prefix, "prefix"); break;
                        case 1: rw.Field(ref Data.next, "next"); break;
                        default: rw.EndWrite(); break;
                    }
                }
            }
            sealed class ReceiptRecord : StorageObject
            {
                WhimTexAgentReceipt Data;
                static readonly RecordSchema<ReceiptRecord> Schema=new RecordSchema<ReceiptRecord>("whimtex.agent-receipt",_=>new ReceiptRecord {Data=new WhimTexAgentReceipt {workId=null,requestId=null,requestHash=null,resultJson=null,createdUtcTicks=0} },new[]{new RecordLayout(1,1,
                    new FieldKey(0,"workId"),
                    new FieldKey(1,"requestId"),
                    new FieldKey(2,"requestHash"),
                    new FieldKey(3,"resultJson"),
                    new FieldKey(4,"createdUtcTicks")) });
                internal static readonly TransferItem<WhimTexAgentReceipt> Item=TransferValue;
                static void TransferValue(ReadWriter rw,ref WhimTexAgentReceipt value)
                {
                    var record=rw.IsReading || value==null ? null : new ReceiptRecord {Data=value};
                    rw.Value(ref record,Schema);if(rw.IsReading)value=record?.Data;
                }
                public override void Transfer(ReadWriter rw)
                {
                    while(rw.Next()) switch(rw.FieldID) {
                        case 0: rw.Field(ref Data.workId, "workId"); break;
                        case 1: rw.Field(ref Data.requestId, "requestId"); break;
                        case 2: rw.Field(ref Data.requestHash, "requestHash"); break;
                        case 3: rw.Field(ref Data.resultJson, "resultJson"); break;
                        case 4: rw.Field(ref Data.createdUtcTicks, "createdUtcTicks"); break;
                        default: rw.EndWrite(); break;
                    }
                }
            }
            internal sealed class LightRecord : StorageObject
            {
                internal WhimTexLight Data;
                internal TextureStorageRecord Cookie;
                internal LightRecord(WhimTexLight data) {Data=data;}
                static readonly RecordSchema<LightRecord> Schema=new RecordSchema<LightRecord>("whimtex.light",_=>new LightRecord(new WhimTexLight {
                    id=null,name="Light",enabled=true,type=WhimTexLightType.Directional,color=Color.white,intensity=1,
                    position=new Vector3(256,256,256),direction=new Vector3(-.5f,.5f,1),range=1024,falloff=2,angle=60,
                    softness=.25f,areaShape=WhimTexAreaLightShape.Rectangle,size=new Vector2(256,256),rotation=0,cookie=null }),new[]{new RecordLayout(1,1,
                    new FieldKey(0,"id"),
                    new FieldKey(1,"name"),
                    new FieldKey(2,"enabled"),
                    new FieldKey(3,"type"),
                    new FieldKey(4,"color"),
                    new FieldKey(5,"intensity"),
                    new FieldKey(6,"position"),
                    new FieldKey(7,"direction"),
                    new FieldKey(8,"range"),
                    new FieldKey(9,"falloff"),
                    new FieldKey(10,"angle"),
                    new FieldKey(11,"softness"),
                    new FieldKey(12,"areaShape"),
                    new FieldKey(13,"size"),
                    new FieldKey(14,"rotation"),new FieldKey(15,"cookie")) });
                internal static readonly TransferItem<LightRecord> Item=(ReadWriter rw,ref LightRecord value)=>rw.Value(ref value,Schema);
                public override void Transfer(ReadWriter rw)
                {
                    bool directionRead=false;
                    while(rw.Next()) switch(rw.FieldID) {
                        case 0: rw.Field(ref Data.id, "id"); break;
                        case 1: rw.Field(ref Data.name, "name"); break;
                        case 2: rw.Field(ref Data.enabled, "enabled"); break;
                        case 3: OwnerStorage.Enum(rw,ref Data.type); break;
                        case 4: OwnerStorage.Field(rw,ref Data.color); break;
                        case 5: OwnerStorage.Field(rw,ref Data.intensity); break;
                        case 6: OwnerStorage.Field(rw,ref Data.position); break;
                        case 7: OwnerStorage.Field(rw,ref Data.direction); directionRead=true; break;
                        case 8: OwnerStorage.Field(rw,ref Data.range); break;
                        case 9: OwnerStorage.Field(rw,ref Data.falloff); break;
                        case 10: OwnerStorage.Field(rw,ref Data.angle); break;
                        case 11: OwnerStorage.Field(rw,ref Data.softness); break;
                        case 12: OwnerStorage.Enum(rw,ref Data.areaShape); break;
                        case 13: OwnerStorage.Field(rw,ref Data.size); break;
                        case 14: OwnerStorage.Field(rw,ref Data.rotation); break;
                        case 15: rw.Field(ref Cookie, "cookie",TextureStorageRecord.Schema); break;
                        default: rw.EndWrite(); break;
                    }
                    if(rw.IsReading && !directionRead && Data.EmitsAlongDirection)Data.direction=Vector3.back;
                }
            }
        }
    }
}
