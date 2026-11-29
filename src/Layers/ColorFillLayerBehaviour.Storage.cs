using System;
using DCFApixels.WhimTex.Storage;
using UnityEngine;

namespace DCFApixels.WhimTex
{
    public sealed partial class ColorFillLayerBehaviour
    {
        internal sealed class StorageRecord : LayerBehaviourRecord
        {
            internal ColorFillLayerBehaviour Data;
            internal override LayerBehaviour Value => Data;
            internal StorageRecord(ColorFillLayerBehaviour value) { Data = value; }
            internal static readonly RecordSchema<StorageRecord> Schema = new RecordSchema<StorageRecord>(
                "whimtex.color", _ => new StorageRecord(CreateV1()), new[] { new RecordLayout(1, 1,
                    new FieldKey(0, "storedColor"),
                    new FieldKey(1, "mode"),
                    new FieldKey(2, "pattern"),
                    new FieldKey(3, "recoveryId")) },
                versionKey: "behaviourVersion");
            // Frozen defaults for layout 1, independent of future UI defaults.
            static ColorFillLayerBehaviour CreateV1() => new ColorFillLayerBehaviour
            {
                storedColor = Color.white, mode = FillMode.Color, pattern = FillPatternSettings.StorageRecord.CreateV1()
            };
            public override void Transfer(ReadWriter rw)
            {
                while (rw.Next())
                    switch (rw.FieldID)
                    {
                        case 0: OwnerStorage.Field(rw, ref Data.storedColor); break;
                        case 1: OwnerStorage.Enum(rw, ref Data.mode); break;
                        case 2: FillPatternSettings.StorageRecord.TransferValue(rw, ref Data.pattern); break;
                        case 3: Data.TransferRecoveryId(rw); break;
                        default: rw.EndWrite(); break;
                    }
            }
        }
    }
}
