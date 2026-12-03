using DCFApixels.WhimTex.Storage;
using UnityEngine;

namespace DCFApixels.WhimTex
{
    public sealed partial class SDFLayerBehaviour
    {
        internal sealed class StorageRecord : LayerBehaviourRecord
        {
            internal SDFLayerBehaviour Data;
            internal StorageRecord(SDFLayerBehaviour value) { Data = value; }
            internal override LayerBehaviour Value => Data;
            // Frozen layout defaults, independent of future tool defaults.
            static SDFLayerBehaviour CreateV1() => new SDFLayerBehaviour
            {
                metric = DistanceMetric.EuclideanAntialiased,
                sharpMode = SharpDistanceMode.Unrestricted,
                miterLimit = 4f,
                contourMergeDistance = 0f,
                sourceChannel = SourceChannel.Alpha,
                threshold = 128,
                distancePosition = DistancePosition.Signed,
                inverted = false,
                maxDistanceNormalization = 0f,
                sourceOffset = Vector2.zero,
                sourceEdges = SourceEdges.Transparent,
                contourOffset = 0f,
                insideDistance = 0f,
                outsideDistance = 0f,
                profile = AnimationCurve.Linear(0, 0, 1, 1),
                encoding = OutputEncoding.Gradient,
                gradient = WhimTexGradient.StorageRecord.CreateV1(),
                inputMode = EffectInputMode.Previous,
                TargetLayerId = null
            };
            internal static readonly RecordSchema<StorageRecord> Schema = new RecordSchema<StorageRecord>(
                "whimtex.sdf", _ => new StorageRecord(CreateV1()), new[] { new RecordLayout(1, 1,
                    new FieldKey(0, "metric"),
                    new FieldKey(1, "sharpMode"),
                    new FieldKey(2, "miterLimit"),
                    new FieldKey(3, "contourMergeDistance"),
                    new FieldKey(4, "sourceChannel"),
                    new FieldKey(5, "threshold"),
                    new FieldKey(6, "distancePosition"),
                    new FieldKey(7, "inverted"),
                    new FieldKey(8, "maxDistanceNormalization"),
                    new FieldKey(9, "sourceOffset"),
                    new FieldKey(10, "sourceEdges"),
                    new FieldKey(11, "contourOffset"),
                    new FieldKey(12, "insideDistance"),
                    new FieldKey(13, "outsideDistance"),
                    new FieldKey(14, "profile"),
                    new FieldKey(15, "encoding"),
                    new FieldKey(16, "gradient"),
                    new FieldKey(17, "inputMode"),
                    new FieldKey(18, "targetLayerId"),
                    new FieldKey(19, "recoveryId")) }, versionKey: "behaviourVersion");
            public override void Transfer(ReadWriter rw)
            {
                while (rw.Next()) switch (rw.FieldID)
                {
                    case 0: OwnerStorage.Enum(rw, ref Data.metric); break;
                    case 1: OwnerStorage.Enum(rw, ref Data.sharpMode); break;
                    case 2: OwnerStorage.Field(rw, ref Data.miterLimit); break;
                    case 3: OwnerStorage.Field(rw, ref Data.contourMergeDistance); break;
                    case 4: OwnerStorage.Enum(rw, ref Data.sourceChannel); break;
                    case 5: rw.Field(ref Data.threshold, "threshold"); break;
                    case 6: OwnerStorage.Enum(rw, ref Data.distancePosition); break;
                    case 7: rw.Field(ref Data.inverted, "inverted"); break;
                    case 8: OwnerStorage.Field(rw, ref Data.maxDistanceNormalization); break;
                    case 9: OwnerStorage.Field(rw, ref Data.sourceOffset); break;
                    case 10: OwnerStorage.Enum(rw, ref Data.sourceEdges); break;
                    case 11: OwnerStorage.Field(rw, ref Data.contourOffset); break;
                    case 12: OwnerStorage.Field(rw, ref Data.insideDistance); break;
                    case 13: OwnerStorage.Field(rw, ref Data.outsideDistance); break;
                    case 14: CurveStorageRecord.TransferValue(rw, ref Data.profile); break;
                    case 15: OwnerStorage.Enum(rw, ref Data.encoding); break;
                    case 16: WhimTexGradient.StorageRecord.TransferValue(rw, ref Data.gradient); break;
                    case 17: OwnerStorage.Enum(rw, ref Data.inputMode); break;
                    case 18: LayerDataStorage.Target(rw, Data); break;
                    case 19: Data.TransferRecoveryId(rw); break;
                    default: rw.EndWrite(); break;
                }
            }
        }
    }
}
