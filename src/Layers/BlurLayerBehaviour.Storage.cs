using StorageApi = DCFApixels.WhimTex.Storage.Storage;
using System;
using System.Collections.Generic;
using DCFApixels.WhimTex.Storage;
using UnityEngine;

namespace DCFApixels.WhimTex
{
    public sealed partial class BlurLayerBehaviour
    {
        internal sealed class StorageRecord : LayerBehaviourRecord
        {
            internal BlurLayerBehaviour Data;
            internal StorageRecord(BlurLayerBehaviour value) { Data = value; }
            internal override LayerBehaviour Value => Data;
            internal static BlurLayerBehaviour CreateV1() => new BlurLayerBehaviour
            {
                strength = 1f,
                radius = 8f,
                distance = 16f,
                angle = default,
                arc = 15f,
                center = new Vector2(.5f, .5f),
                direction = default,
                edges = default,
                mode = default,
                inputMode = EffectInputMode.Previous,
                TargetLayerId = null
            };
            public override void Transfer(ReadWriter rw)
            {
                rw.Record("whimtex.blur", "behaviourVersion");
                rw.DefineVersion(1, 1);
                while (rw.Next()) switch (rw.FieldID)
                {
                    case 0: OwnerStorage.Field(rw, ref Data.strength, "strength"); break;
                    case 1: OwnerStorage.Field(rw, ref Data.radius, "radius"); break;
                    case 2: OwnerStorage.Field(rw, ref Data.distance, "distance"); break;
                    case 3: OwnerStorage.Field(rw, ref Data.angle, "angle"); break;
                    case 4: OwnerStorage.Field(rw, ref Data.arc, "arc"); break;
                    case 5: OwnerStorage.Field(rw, ref Data.center, "center"); break;
                    case 6: OwnerStorage.Enum(rw, ref Data.direction, "direction"); break;
                    case 7: OwnerStorage.Enum(rw, ref Data.edges, "edges"); break;
                    case 8: OwnerStorage.Enum(rw, ref Data.mode, "mode"); break;
                    case 9: OwnerStorage.Enum(rw, ref Data.inputMode, "inputMode"); break;
                    case 10: LayerDataStorage.Target(rw, Data, "targetLayerId"); break;
                    case 11: Data.TransferRecoveryId(rw, "recoveryId"); break;
                    default: rw.EndWrite(); break;
                }
            }
            internal static readonly RecordSchema<StorageRecord> Schema =
                StorageApi.CreateSchema<StorageRecord>(_ => new StorageRecord(CreateV1()));
        }
    }
}
