using DCFApixels.WhimTex.Storage;

namespace DCFApixels.WhimTex
{
    public sealed partial class ShaderLayerBehaviour
    {
        internal sealed class StorageRecord : LayerBehaviourRecord
        {
            internal ShaderLayerBehaviour Data = new ShaderLayerBehaviour { program=null };
            internal ShaderProgram.StorageRecord Program;
            internal string InputTexture="null";
            internal bool TypedTexture;
            internal TextureStorageRecord Texture;
            internal override LayerBehaviour Value => Data;
            internal static readonly RecordSchema<StorageRecord> Schema = new RecordSchema<StorageRecord>(
                "whimtex.shader", version => new StorageRecord { TypedTexture=version>=2 }, new[] { new RecordLayout(1,1,
                    new FieldKey(0,"program"), new FieldKey(1,"inputMode"), new FieldKey(2,"inputTexture"),
                    new FieldKey(3,"inputLayerId"), new FieldKey(4,"recoveryId")),
                    new RecordLayout(2,2,new FieldKey(0,"program"),new FieldKey(1,"inputMode"),
                        new FieldKey(3,"inputLayerId"),new FieldKey(4,"recoveryId"),new FieldKey(5,"inputTextureReference")) },
                canWrite: (in StorageRecord value,int version) => version==1 ? !value.TypedTexture || value.Texture==null : value.TypedTexture,
                versionKey:"behaviourVersion");
            public override void Transfer(ReadWriter rw)
            {
                while(rw.Next()) switch(rw.FieldID)
                {
                    case 0: rw.Field(ref Program,ShaderProgram.StorageRecord.Schema); break;
                    case 1: OwnerStorage.Enum(rw,ref Data.inputMode); break;
                    case 2: if(rw.Version==1) rw.Field(ref InputTexture); break;
                    case 3: rw.Field(ref Data.inputLayerId); break;
                    case 4: Data.TransferRecoveryId(rw); break;
                    case 5: if(rw.Version>=2) rw.Field(ref Texture,TextureStorageRecord.Schema); else rw.EndWrite(); break;
                    default: rw.EndWrite(); break;
                }
                if(Program==null) throw new WhimTexDocumentException("Shader layer requires a typed program.");
            }
        }
    }
}
