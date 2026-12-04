using StorageApi = DCFApixels.WhimTex.Storage.Storage;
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
            // Frozen defaults for layout 1, independent of future UI defaults.
            static ColorFillLayerBehaviour CreateV1() => new ColorFillLayerBehaviour
            {
                storedColor = Color.white, mode = FillMode.Color, pattern = FillPatternSettings.StorageRecord.CreateV1()
            };
            public override void Transfer(ReadWriter rw)
            {
                rw.Record("whimtex.color", "behaviourVersion");
                rw.DefineVersion(1, 1);
                while (rw.Next())
                    switch (rw.FieldID)
                    {
                        case 0: OwnerStorage.Field(rw, ref Data.storedColor, "storedColor"); break;
                        case 1: OwnerStorage.Enum(rw, ref Data.mode, "mode"); break;
                        case 2: FillPatternSettings.StorageRecord.TransferValue(rw, ref Data.pattern, "pattern"); break;
                        case 3: Data.TransferRecoveryId(rw, "recoveryId"); break;
                        default: rw.EndWrite(); break;
                    }
            }
            internal static readonly RecordSchema<StorageRecord> Schema =
                StorageApi.CreateSchema<StorageRecord>(_ => new StorageRecord(CreateV1()));
        }
    }
}
