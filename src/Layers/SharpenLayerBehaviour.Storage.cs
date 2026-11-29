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
            internal static readonly RecordSchema<StorageRecord> Schema = new RecordSchema<StorageRecord>(
                "whimtex.sharpen", _ => new StorageRecord(CreateV1()), new[] { new RecordLayout(1,1,
                    new FieldKey(0,"algorithm"),
                    new FieldKey(1,"strength"),
                    new FieldKey(2,"radius"),
                    new FieldKey(3,"threshold"),
                    new FieldKey(4,"noiseReduction"),
                    new FieldKey(5,"haloSuppression"),
                    new FieldKey(6,"channelMode"),
                    new FieldKey(7,"edges"),
                    new FieldKey(8,"inputMode"),
                    new FieldKey(9,"targetLayerId"),
                    new FieldKey(10,"recoveryId")) }, versionKey: "behaviourVersion");
            public override void Transfer(ReadWriter rw)
            {
                while (rw.Next()) switch (rw.FieldID)
                {
                    case 0: OwnerStorage.Enum(rw, ref Data.algorithm); break;
                    case 1: OwnerStorage.Field(rw, ref Data.strength); break;
                    case 2: OwnerStorage.Field(rw, ref Data.radius); break;
                    case 3: OwnerStorage.Field(rw, ref Data.threshold); break;
                    case 4: OwnerStorage.Field(rw, ref Data.noiseReduction); break;
                    case 5: OwnerStorage.Field(rw, ref Data.haloSuppression); break;
                    case 6: OwnerStorage.Enum(rw, ref Data.channelMode); break;
                    case 7: OwnerStorage.Enum(rw, ref Data.edges); break;
                    case 8: OwnerStorage.Enum(rw, ref Data.inputMode); break;
                    case 9: LayerDataStorage.Target(rw, Data); break;
                    case 10: Data.TransferRecoveryId(rw); break;
                    default: rw.EndWrite(); break;
                }
            }
        }
    }
}
