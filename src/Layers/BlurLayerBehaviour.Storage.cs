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
            internal static readonly RecordSchema<StorageRecord> Schema = new RecordSchema<StorageRecord>(
                "whimtex.blur", _ => new StorageRecord(CreateV1()), new[] { new RecordLayout(1,1,
                    new FieldKey(0,"strength"),
                    new FieldKey(1,"radius"),
                    new FieldKey(2,"distance"),
                    new FieldKey(3,"angle"),
                    new FieldKey(4,"arc"),
                    new FieldKey(5,"center"),
                    new FieldKey(6,"direction"),
                    new FieldKey(7,"edges"),
                    new FieldKey(8,"mode"),
                    new FieldKey(9,"inputMode"),
                    new FieldKey(10,"targetLayerId"),
                    new FieldKey(11,"recoveryId")) }, versionKey: "behaviourVersion");
            public override void Transfer(ReadWriter rw)
            {
                while (rw.Next()) switch (rw.FieldID)
                {
                    case 0: OwnerStorage.Field(rw, ref Data.strength); break;
                    case 1: OwnerStorage.Field(rw, ref Data.radius); break;
                    case 2: OwnerStorage.Field(rw, ref Data.distance); break;
                    case 3: OwnerStorage.Field(rw, ref Data.angle); break;
                    case 4: OwnerStorage.Field(rw, ref Data.arc); break;
                    case 5: OwnerStorage.Field(rw, ref Data.center); break;
                    case 6: OwnerStorage.Enum(rw, ref Data.direction); break;
                    case 7: OwnerStorage.Enum(rw, ref Data.edges); break;
                    case 8: OwnerStorage.Enum(rw, ref Data.mode); break;
                    case 9: OwnerStorage.Enum(rw, ref Data.inputMode); break;
                    case 10: LayerDataStorage.Target(rw, Data); break;
                    case 11: Data.TransferRecoveryId(rw); break;
                    default: rw.EndWrite(); break;
                }
            }
        }
    }
}
