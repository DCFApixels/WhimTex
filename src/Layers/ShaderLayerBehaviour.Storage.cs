using StorageApi = DCFApixels.WhimTex.Storage.Storage;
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
            public override void Transfer(ReadWriter rw)
            {
                rw.Record("whimtex.shader", "behaviourVersion");
                rw.DefineVersion(2, 2);
                while(rw.Next()) switch(rw.FieldID)
                {
                    case 0: rw.Field(ref Program, "program",ShaderProgram.StorageRecord.Schema); break;
                    case 1: OwnerStorage.Enum(rw, ref Data.inputMode, "inputMode"); break;
                    case 2: break;
                    case 3: rw.Field(ref Data.inputLayerId, "inputLayerId"); break;
                    case 4: Data.TransferRecoveryId(rw, "recoveryId"); break;
                    case 5: rw.Field(ref Texture, "inputTextureReference",TextureStorageRecord.Schema); break;
                    default: rw.EndWrite(); break;
                }
                if (rw.IsPreparing) return;
                if(Program==null) throw new WhimTexDocumentException("Shader layer requires a typed program.");
            }
            internal static readonly RecordSchema<StorageRecord> Schema =
                StorageApi.CreateSchema<StorageRecord>(_ => new StorageRecord());
        }
    }
}
