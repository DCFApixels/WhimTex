using StorageApi = DCFApixels.WhimTex.Storage.Storage;
using System;
using System.Collections.Generic;
using DCFApixels.WhimTex.Storage;
using UnityEngine;

namespace DCFApixels.WhimTex
{
    public sealed partial class NormalMapLayerBehaviour
    {
        internal sealed class StorageRecord : LayerBehaviourRecord
        {
            internal NormalMapLayerBehaviour Data;
            internal StorageRecord(NormalMapLayerBehaviour value) { Data = value; }
            internal override LayerBehaviour Value => Data;
            internal static NormalMapLayerBehaviour CreateV1() => new NormalMapLayerBehaviour
            {
                mode = default,
                sourceChannel = default,
                inputSpace = default,
                edges = default,
                derivative = default,
                alphaMode = default,
                output = default,
                encoding = default,
                strength = 4f,
                blackLevel = default,
                whiteLevel = 1f,
                gamma = 1f,
                smoothing = 1f,
                mediumRadius = 4f,
                largeRadius = 32f,
                fineDetail = 1f,
                mediumDetail = 1f,
                largeDetail = .5f,
                lightRemoval = .75f,
                inverted = default,
                flipX = default,
                flipY = default,
                ignoreTransparent = true,
                inputMode = EffectInputMode.Previous,
                TargetLayerId = null
            };
            public override void Transfer(ReadWriter rw)
            {
                rw.Record("whimtex.normalmap", "behaviourVersion");
                rw.DefineVersion(1, 1);
                while (rw.Next()) switch (rw.FieldID)
                {
                    case 0: OwnerStorage.Enum(rw, ref Data.mode, "mode"); break;
                    case 1: OwnerStorage.Enum(rw, ref Data.sourceChannel, "sourceChannel"); break;
                    case 2: OwnerStorage.Enum(rw, ref Data.inputSpace, "inputSpace"); break;
                    case 3: OwnerStorage.Enum(rw, ref Data.edges, "edges"); break;
                    case 4: OwnerStorage.Enum(rw, ref Data.derivative, "derivative"); break;
                    case 5: OwnerStorage.Enum(rw, ref Data.alphaMode, "alphaMode"); break;
                    case 6: OwnerStorage.Enum(rw, ref Data.output, "output"); break;
                    case 7: OwnerStorage.Enum(rw, ref Data.encoding, "encoding"); break;
                    case 8: OwnerStorage.Field(rw, ref Data.strength, "strength"); break;
                    case 9: OwnerStorage.Field(rw, ref Data.blackLevel, "blackLevel"); break;
                    case 10: OwnerStorage.Field(rw, ref Data.whiteLevel, "whiteLevel"); break;
                    case 11: OwnerStorage.Field(rw, ref Data.gamma, "gamma"); break;
                    case 12: OwnerStorage.Field(rw, ref Data.smoothing, "smoothing"); break;
                    case 13: OwnerStorage.Field(rw, ref Data.mediumRadius, "mediumRadius"); break;
                    case 14: OwnerStorage.Field(rw, ref Data.largeRadius, "largeRadius"); break;
                    case 15: OwnerStorage.Field(rw, ref Data.fineDetail, "fineDetail"); break;
                    case 16: OwnerStorage.Field(rw, ref Data.mediumDetail, "mediumDetail"); break;
                    case 17: OwnerStorage.Field(rw, ref Data.largeDetail, "largeDetail"); break;
                    case 18: OwnerStorage.Field(rw, ref Data.lightRemoval, "lightRemoval"); break;
                    case 19: rw.Field(ref Data.inverted, "inverted"); break;
                    case 20: rw.Field(ref Data.flipX, "flipX"); break;
                    case 21: rw.Field(ref Data.flipY, "flipY"); break;
                    case 22: rw.Field(ref Data.ignoreTransparent, "ignoreTransparent"); break;
                    case 23: OwnerStorage.Enum(rw, ref Data.inputMode, "inputMode"); break;
                    case 24: LayerDataStorage.Target(rw, Data, "targetLayerId"); break;
                    case 25: Data.TransferRecoveryId(rw, "recoveryId"); break;
                    default: rw.EndWrite(); break;
                }
            }
            internal static readonly RecordSchema<StorageRecord> Schema =
                StorageApi.CreateSchema<StorageRecord>(_ => new StorageRecord(CreateV1()));
        }
    }
}
