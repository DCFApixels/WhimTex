using System;
using System.Collections.Generic;
using DCFApixels.WhimTex.Storage;
using UnityEngine;

namespace DCFApixels.WhimTex
{
    public sealed partial class MorphGroupLayerBehaviour
    {
        internal sealed class StorageRecord : LayerBehaviourRecord
        {
            internal MorphGroupLayerBehaviour Data;
            internal StorageRecord(MorphGroupLayerBehaviour value) { Data = value; }
            internal override LayerBehaviour Value => Data;
            internal static MorphGroupLayerBehaviour CreateV1() => new MorphGroupLayerBehaviour
            {
                mode = default,
                classicLiao = default,
                matching = default,
                visibilityMask = true,
                maskBlend = default,
                preserveGeometry = default,
                preserveStationaryDetails = default,
                interpolation = default,
                transitions = new List<MorphTransition>()
            };
            internal static readonly RecordSchema<StorageRecord> Schema = new RecordSchema<StorageRecord>(
                "whimtex.morphgroup", _ => new StorageRecord(CreateV1()), StorageSequences.Layouts(new[] {
                    new FieldKey(0,"mode"),
                    new FieldKey(1,"classicLiao"),
                    new FieldKey(2,"matching"),
                    new FieldKey(3,"visibilityMask"),
                    new FieldKey(4,"maskBlend"),
                    new FieldKey(5,"preserveGeometry"),
                    new FieldKey(6,"preserveStationaryDetails"),
                    new FieldKey(7,"interpolation"),
                    new FieldKey(8,"transitions"),
                    new FieldKey(9,"recoveryId") }, (8, 10, "transitionChunks")), versionKey: "behaviourVersion", canWrite: (in StorageRecord value, int version) => version >= 2 || StorageSequences.Fits(value.Data.transitions));
            public override void Transfer(ReadWriter rw)
            {
                while (rw.Next()) switch (rw.FieldID)
                {
                    case 0: OwnerStorage.Enum(rw, ref Data.mode); break;
                    case 1: rw.Field(ref Data.classicLiao); break;
                    case 2: OwnerStorage.Enum(rw, ref Data.matching); break;
                    case 3: rw.Field(ref Data.visibilityMask); break;
                    case 4: OwnerStorage.Enum(rw, ref Data.maskBlend); break;
                    case 5: rw.Field(ref Data.preserveGeometry); break;
                    case 6: rw.Field(ref Data.preserveStationaryDetails); break;
                    case 7: OwnerStorage.Enum(rw, ref Data.interpolation); break;
                    case 8: if (rw.Version == 1) LayerDataStorage.List(rw, ref Data.transitions, LayerDataStorage.MorphTransitionRecord.Item); break;
                    case 9: Data.TransferRecoveryId(rw); break;
                    case 10: if (rw.Version >= 2) StorageSequences.List(rw, ref Data.transitions, LayerDataStorage.MorphTransitionRecord.Item); else rw.EndWrite(); break;
                    default: rw.EndWrite(); break;
                }
                WhimTexDocumentJson.ValidateVectorStorage(Data);
            }
        }
    }
}
