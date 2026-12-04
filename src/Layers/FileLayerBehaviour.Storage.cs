using StorageApi = DCFApixels.WhimTex.Storage.Storage;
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
            internal static StorageRecord Capture(FileLayerBehaviour value,Func<object,string,Texture2D,TextureStorageRecord> texture)
                =>new StorageRecord {Data=value,Texture=texture(value,"sourceTexture",value.sourceTexture)};
            internal FileLayerBehaviour Restore(Func<TextureStorageRecord,object,string,Texture2D> texture)
            {Data.sourceTexture=texture(Texture,Data,"sourceTexture");return Data;}
            public override void Transfer(ReadWriter rw)
            {
                rw.Record("whimtex.file", "behaviourVersion");
                rw.DefineVersion(1, 1);
                while(rw.Next())switch(rw.FieldID)
                {
                    case 0: rw.Field(ref Texture, "sourceTexture",TextureStorageRecord.Schema);break;
                    case 1: rw.Field(ref Data.externalSourcePath, "externalSourcePath");break;
                    case 2: rw.Field(ref Data.sourceAssigned, "sourceAssigned");break;
                    case 3: rw.Field(ref Data.portableAssetGuid, "portableAssetGuid");break;
                    case 4: rw.Field(ref Data.portableAssetLocalId, "portableAssetLocalId");break;
                    case 5: Data.TransferRecoveryId(rw, "recoveryId");break;
                    default: rw.EndWrite();break;
                }
            }
            internal static readonly RecordSchema<StorageRecord> Schema =
                StorageApi.CreateSchema<StorageRecord>(_=>new StorageRecord {Data=new FileLayerBehaviour {sourceTexture=null,externalSourcePath=null,
                    sourceAssigned=false,portableAssetGuid=null,portableAssetLocalId=null}});
        }
    }
}
