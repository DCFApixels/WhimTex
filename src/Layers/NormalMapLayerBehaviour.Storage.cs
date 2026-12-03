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
            internal static readonly RecordSchema<StorageRecord> Schema = new RecordSchema<StorageRecord>(
                "whimtex.normalmap", _ => new StorageRecord(CreateV1()), new[] { new RecordLayout(1,1,
                    new FieldKey(0,"mode"),
                    new FieldKey(1,"sourceChannel"),
                    new FieldKey(2,"inputSpace"),
                    new FieldKey(3,"edges"),
                    new FieldKey(4,"derivative"),
                    new FieldKey(5,"alphaMode"),
                    new FieldKey(6,"output"),
                    new FieldKey(7,"encoding"),
                    new FieldKey(8,"strength"),
                    new FieldKey(9,"blackLevel"),
                    new FieldKey(10,"whiteLevel"),
                    new FieldKey(11,"gamma"),
                    new FieldKey(12,"smoothing"),
                    new FieldKey(13,"mediumRadius"),
                    new FieldKey(14,"largeRadius"),
                    new FieldKey(15,"fineDetail"),
                    new FieldKey(16,"mediumDetail"),
                    new FieldKey(17,"largeDetail"),
                    new FieldKey(18,"lightRemoval"),
                    new FieldKey(19,"inverted"),
                    new FieldKey(20,"flipX"),
                    new FieldKey(21,"flipY"),
                    new FieldKey(22,"ignoreTransparent"),
                    new FieldKey(23,"inputMode"),
                    new FieldKey(24,"targetLayerId"),
                    new FieldKey(25,"recoveryId")) }, versionKey: "behaviourVersion");
            public override void Transfer(ReadWriter rw)
            {
                while (rw.Next()) switch (rw.FieldID)
                {
                    case 0: OwnerStorage.Enum(rw, ref Data.mode); break;
                    case 1: OwnerStorage.Enum(rw, ref Data.sourceChannel); break;
                    case 2: OwnerStorage.Enum(rw, ref Data.inputSpace); break;
                    case 3: OwnerStorage.Enum(rw, ref Data.edges); break;
                    case 4: OwnerStorage.Enum(rw, ref Data.derivative); break;
                    case 5: OwnerStorage.Enum(rw, ref Data.alphaMode); break;
                    case 6: OwnerStorage.Enum(rw, ref Data.output); break;
                    case 7: OwnerStorage.Enum(rw, ref Data.encoding); break;
                    case 8: OwnerStorage.Field(rw, ref Data.strength); break;
                    case 9: OwnerStorage.Field(rw, ref Data.blackLevel); break;
                    case 10: OwnerStorage.Field(rw, ref Data.whiteLevel); break;
                    case 11: OwnerStorage.Field(rw, ref Data.gamma); break;
                    case 12: OwnerStorage.Field(rw, ref Data.smoothing); break;
                    case 13: OwnerStorage.Field(rw, ref Data.mediumRadius); break;
                    case 14: OwnerStorage.Field(rw, ref Data.largeRadius); break;
                    case 15: OwnerStorage.Field(rw, ref Data.fineDetail); break;
                    case 16: OwnerStorage.Field(rw, ref Data.mediumDetail); break;
                    case 17: OwnerStorage.Field(rw, ref Data.largeDetail); break;
                    case 18: OwnerStorage.Field(rw, ref Data.lightRemoval); break;
                    case 19: rw.Field(ref Data.inverted, "inverted"); break;
                    case 20: rw.Field(ref Data.flipX, "flipX"); break;
                    case 21: rw.Field(ref Data.flipY, "flipY"); break;
                    case 22: rw.Field(ref Data.ignoreTransparent, "ignoreTransparent"); break;
                    case 23: OwnerStorage.Enum(rw, ref Data.inputMode); break;
                    case 24: LayerDataStorage.Target(rw, Data); break;
                    case 25: Data.TransferRecoveryId(rw); break;
                    default: rw.EndWrite(); break;
                }
            }
        }
    }
}
