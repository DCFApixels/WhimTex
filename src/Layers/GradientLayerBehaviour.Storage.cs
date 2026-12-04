using StorageApi = DCFApixels.WhimTex.Storage.Storage;
using System;
using System.Collections.Generic;
using DCFApixels.WhimTex.Storage;
using UnityEngine;

namespace DCFApixels.WhimTex
{
    public sealed partial class GradientLayerBehaviour
    {
        internal sealed class StorageRecord : LayerBehaviourRecord
        {
            internal GradientLayerBehaviour Data;
            internal StorageRecord(GradientLayerBehaviour value) { Data = value; }
            internal override LayerBehaviour Value => Data;
            internal static GradientLayerBehaviour CreateV1() => new GradientLayerBehaviour
            {
                gradientType = GradientType.Linear,
                gradient = LayerDataStorage.GradientDefaultV1(),
                freeform = LayerDataStorage.FreeformGradientRecord.CreateV1(),
                mesh = LayerDataStorage.MeshGradientRecord.CreateV1(),
                circularRepetitions = 1f,
                circularStartAngle = 0f,
                circularWrapMode = WrapMode.Repeat
            };
            public override void Transfer(ReadWriter rw)
            {
                rw.Record("whimtex.gradient", "behaviourVersion");
                rw.DefineVersion(1, 1);
                while (rw.Next()) switch (rw.FieldID)
                {
                    case 0: OwnerStorage.Enum(rw, ref Data.gradientType, "gradientType"); break;
                    case 1: WhimTexGradient.StorageRecord.TransferValue(rw, ref Data.gradient, "gradient"); break;
                    case 2: LayerDataStorage.FreeformGradientRecord.TransferValue(rw, ref Data.freeform, "freeform"); break;
                    case 3: LayerDataStorage.MeshGradientRecord.TransferValue(rw, ref Data.mesh, "mesh"); break;
                    case 4: OwnerStorage.Field(rw, ref Data.circularRepetitions, "circularRepetitions"); break;
                    case 5: OwnerStorage.Field(rw, ref Data.circularStartAngle, "circularStartAngle"); break;
                    case 6: OwnerStorage.Enum(rw, ref Data.circularWrapMode, "circularWrapMode"); break;
                    case 7: Data.TransferRecoveryId(rw, "recoveryId"); break;
                    default: rw.EndWrite(); break;
                }
                if (rw.IsPreparing) return;
                WhimTexDocumentJson.ValidateMeshStorage(Data);
            }
            internal static readonly RecordSchema<StorageRecord> Schema =
                StorageApi.CreateSchema<StorageRecord>(_ => new StorageRecord(CreateV1()));
        }
    }
}
