using System;
using DCFApixels.WhimTex.Storage;
using UnityEngine;

namespace DCFApixels.WhimTex
{
    public sealed partial class FileLayerBehaviour
    {
        internal sealed class StorageRecord : LayerBehaviourRecord
        {
            internal FileLayerBehaviour Data;
            internal TextureStorageRecord Texture;
            internal override LayerBehaviour Value=>Data;
            internal static readonly RecordSchema<StorageRecord> Schema = new RecordSchema<StorageRecord>(
                "whimtex.file",_=>new StorageRecord {Data=new FileLayerBehaviour {sourceTexture=null,externalSourcePath=null,
                    sourceAssigned=false,portableAssetGuid=null,portableAssetLocalId=null}},new[]{new RecordLayout(1,1,
                    new FieldKey(0,"sourceTexture"),new FieldKey(1,"externalSourcePath"),new FieldKey(2,"sourceAssigned"),
                    new FieldKey(3,"portableAssetGuid"),new FieldKey(4,"portableAssetLocalId"),new FieldKey(5,"recoveryId"))},
                versionKey:"behaviourVersion");
            internal static StorageRecord Capture(FileLayerBehaviour value,Func<object,string,Texture2D,TextureStorageRecord> texture)
                =>new StorageRecord {Data=value,Texture=texture(value,"sourceTexture",value.sourceTexture)};
            internal FileLayerBehaviour Restore(Func<TextureStorageRecord,object,string,Texture2D> texture)
            {Data.sourceTexture=texture(Texture,Data,"sourceTexture");return Data;}
            public override void Transfer(ReadWriter rw)
            {
                while(rw.Next())switch(rw.FieldID)
                {
                    case 0: rw.Field(ref Texture, "sourceTexture",TextureStorageRecord.Schema);break;
                    case 1: rw.Field(ref Data.externalSourcePath, "externalSourcePath");break;
                    case 2: rw.Field(ref Data.sourceAssigned, "sourceAssigned");break;
                    case 3: rw.Field(ref Data.portableAssetGuid, "portableAssetGuid");break;
                    case 4: rw.Field(ref Data.portableAssetLocalId, "portableAssetLocalId");break;
                    case 5: Data.TransferRecoveryId(rw);break;
                    default: rw.EndWrite();break;
                }
            }
        }
    }
}
