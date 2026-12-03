using DCFApixels.WhimTex.Storage;

namespace DCFApixels.WhimTex
{
    public sealed partial class ShaderLayerBehaviour
    {
        internal sealed class StorageRecord : LayerBehaviourRecord
        {
            internal ShaderLayerBehaviour Data = new ShaderLayerBehaviour { program=null };
            internal ShaderProgram.StorageRecord Program;
            internal TextureStorageRecord Texture;
            internal override LayerBehaviour Value => Data;
            internal static readonly RecordSchema<StorageRecord> Schema = new RecordSchema<StorageRecord>(
                "whimtex.shader", _ => new StorageRecord(), new[] {
                    new RecordLayout(2,2,new FieldKey(0,"program"),new FieldKey(1,"inputMode"),
                        new FieldKey(3,"inputLayerId"),new FieldKey(4,"recoveryId"),new FieldKey(5,"inputTextureReference")) },
                versionKey:"behaviourVersion");
            public override void Transfer(ReadWriter rw)
            {
                while(rw.Next()) switch(rw.FieldID)
                {
                    case 0: rw.Field(ref Program, "program",ShaderProgram.StorageRecord.Schema); break;
                    case 1: OwnerStorage.Enum(rw,ref Data.inputMode); break;
                    case 2: break;
                    case 3: rw.Field(ref Data.inputLayerId, "inputLayerId"); break;
                    case 4: Data.TransferRecoveryId(rw); break;
                    case 5: rw.Field(ref Texture, "inputTextureReference",TextureStorageRecord.Schema); break;
                    default: rw.EndWrite(); break;
                }
                if(Program==null) throw new WhimTexDocumentException("Shader layer requires a typed program.");
            }
        }
    }
}
