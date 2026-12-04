using StorageApi = DCFApixels.WhimTex.Storage.Storage;
using System;
using System.Collections.Generic;
using DCFApixels.WhimTex.Storage;
using UnityEngine;

namespace DCFApixels.WhimTex
{
    public sealed partial class SharpenLayerBehaviour
    {
        internal sealed class StorageRecord : LayerBehaviourRecord
        {
            internal SharpenLayerBehaviour Data;
            internal StorageRecord(SharpenLayerBehaviour value) { Data = value; }
            internal override LayerBehaviour Value => Data;
            internal static SharpenLayerBehaviour CreateV1() => new SharpenLayerBehaviour
            {
                algorithm = Algorithm.Gaussian,
                strength = 1f,
                radius = 1f,
                threshold = default,
                noiseReduction = default,
                haloSuppression = default,
                channelMode = ChannelMode.RGB,
                edges = EdgeMode.Clamp,
                inputMode = EffectInputMode.Previous,
                TargetLayerId = null
            };
            public override void Transfer(ReadWriter rw)
            {
                rw.Record("whimtex.sharpen", "behaviourVersion");
                rw.DefineVersion(1, 1);
                while (rw.Next()) switch (rw.FieldID)
                {
                    case 0: OwnerStorage.Enum(rw, ref Data.algorithm, "algorithm"); break;
                    case 1: OwnerStorage.Field(rw, ref Data.strength, "strength"); break;
                    case 2: OwnerStorage.Field(rw, ref Data.radius, "radius"); break;
                    case 3: OwnerStorage.Field(rw, ref Data.threshold, "threshold"); break;
                    case 4: OwnerStorage.Field(rw, ref Data.noiseReduction, "noiseReduction"); break;
                    case 5: OwnerStorage.Field(rw, ref Data.haloSuppression, "haloSuppression"); break;
                    case 6: OwnerStorage.Enum(rw, ref Data.channelMode, "channelMode"); break;
                    case 7: OwnerStorage.Enum(rw, ref Data.edges, "edges"); break;
                    case 8: OwnerStorage.Enum(rw, ref Data.inputMode, "inputMode"); break;
                    case 9: LayerDataStorage.Target(rw, Data, "targetLayerId"); break;
                    case 10: Data.TransferRecoveryId(rw, "recoveryId"); break;
                    default: rw.EndWrite(); break;
                }
            }
            internal static readonly RecordSchema<StorageRecord> Schema =
                StorageApi.CreateSchema<StorageRecord>(_ => new StorageRecord(CreateV1()));
        }
    }
}
