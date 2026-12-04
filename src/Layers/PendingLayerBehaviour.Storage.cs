using StorageApi = DCFApixels.WhimTex.Storage.Storage;
using DCFApixels.WhimTex.Storage;

namespace DCFApixels.WhimTex
{
    public sealed partial class PendingLayerBehaviour
    {
        internal sealed class StorageRecord : LayerBehaviourRecord
        {
            internal PendingLayerBehaviour Data;
            internal StorageRecord(PendingLayerBehaviour value) { Data = value; }
            internal override LayerBehaviour Value => Data;
            public override void Transfer(ReadWriter rw)
            {
                rw.Record("whimtex.pending", "behaviourVersion");
                rw.DefineVersion(1, 1);
                while (rw.Next()) switch (rw.FieldID)
                {
                    case 0: rw.Field(ref Data.jobId, "jobId"); break;
                    case 1: Data.TransferRecoveryId(rw, "recoveryId"); break;
                    default: rw.EndWrite(); break;
                }
            }
            internal static readonly RecordSchema<StorageRecord> Schema =
                StorageApi.CreateSchema<StorageRecord>(_ => new StorageRecord(new PendingLayerBehaviour { jobId = null }));
        }
    }
}
