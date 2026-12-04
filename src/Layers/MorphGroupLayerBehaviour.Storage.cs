using StorageApi = DCFApixels.WhimTex.Storage.Storage;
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
            public override void Transfer(ReadWriter rw)
            {
                rw.Record("whimtex.morphgroup", "behaviourVersion");
                rw.DefineVersion(2, 2);
                while (rw.Next()) switch (rw.FieldID)
                {
                    case 0: OwnerStorage.Enum(rw, ref Data.mode, "mode"); break;
                    case 1: rw.Field(ref Data.classicLiao, "classicLiao"); break;
                    case 2: OwnerStorage.Enum(rw, ref Data.matching, "matching"); break;
                    case 3: rw.Field(ref Data.visibilityMask, "visibilityMask"); break;
                    case 4: OwnerStorage.Enum(rw, ref Data.maskBlend, "maskBlend"); break;
                    case 5: rw.Field(ref Data.preserveGeometry, "preserveGeometry"); break;
                    case 6: rw.Field(ref Data.preserveStationaryDetails, "preserveStationaryDetails"); break;
                    case 7: OwnerStorage.Enum(rw, ref Data.interpolation, "interpolation"); break;
                    case 8: break;
                    case 9: Data.TransferRecoveryId(rw, "recoveryId"); break;
                    case 10: StorageSequences.List(rw, ref Data.transitions, LayerDataStorage.MorphTransitionRecord.Item, "transitionChunks"); break;
                    default: rw.EndWrite(); break;
                }
                if (rw.IsPreparing) return;
                WhimTexDocumentJson.ValidateVectorStorage(Data);
            }
            internal static readonly RecordSchema<StorageRecord> Schema =
                StorageApi.CreateSchema<StorageRecord>(_ => new StorageRecord(CreateV1()));
        }
    }
}
