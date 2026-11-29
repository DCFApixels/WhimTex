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
            internal static readonly RecordSchema<StorageRecord> Schema = new RecordSchema<StorageRecord>(
                "whimtex.gradient", _ => new StorageRecord(CreateV1()), new[] { new RecordLayout(1,1,
                    new FieldKey(0,"gradientType"),
                    new FieldKey(1,"gradient"),
                    new FieldKey(2,"freeform"),
                    new FieldKey(3,"mesh"),
                    new FieldKey(4,"circularRepetitions"),
                    new FieldKey(5,"circularStartAngle"),
                    new FieldKey(6,"circularWrapMode"),
                    new FieldKey(7,"recoveryId")) }, versionKey: "behaviourVersion");
            public override void Transfer(ReadWriter rw)
            {
                while (rw.Next()) switch (rw.FieldID)
                {
                    case 0: OwnerStorage.Enum(rw, ref Data.gradientType); break;
                    case 1: WhimTexGradient.StorageRecord.TransferValue(rw, ref Data.gradient); break;
                    case 2: LayerDataStorage.FreeformGradientRecord.TransferValue(rw, ref Data.freeform); break;
                    case 3: LayerDataStorage.MeshGradientRecord.TransferValue(rw, ref Data.mesh); break;
                    case 4: OwnerStorage.Field(rw, ref Data.circularRepetitions); break;
                    case 5: OwnerStorage.Field(rw, ref Data.circularStartAngle); break;
                    case 6: OwnerStorage.Enum(rw, ref Data.circularWrapMode); break;
                    case 7: Data.TransferRecoveryId(rw); break;
                    default: rw.EndWrite(); break;
                }
                WhimTexDocumentJson.ValidateMeshStorage(Data);
            }
        }
    }
}
