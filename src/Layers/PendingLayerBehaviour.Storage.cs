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
            internal static readonly RecordSchema<StorageRecord> Schema = new RecordSchema<StorageRecord>(
                "whimtex.pending", _ => new StorageRecord(new PendingLayerBehaviour { jobId = null }),
                new[] { new RecordLayout(1, 1, new FieldKey(0, "jobId"), new FieldKey(1, "recoveryId")) },
                versionKey: "behaviourVersion");
            public override void Transfer(ReadWriter rw)
            {
                while (rw.Next()) switch (rw.FieldID)
                {
                    case 0: rw.Field(ref Data.jobId, "jobId"); break;
                    case 1: Data.TransferRecoveryId(rw); break;
                    default: rw.EndWrite(); break;
                }
            }
        }
    }
}
