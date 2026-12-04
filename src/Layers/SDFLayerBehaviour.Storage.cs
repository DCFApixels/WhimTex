using StorageApi = DCFApixels.WhimTex.Storage.Storage;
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
            public override void Transfer(ReadWriter rw)
            {
                rw.Record("whimtex.sdf", "behaviourVersion");
                rw.DefineVersion(1, 1);
                while (rw.Next()) switch (rw.FieldID)
                {
                    case 0: OwnerStorage.Enum(rw, ref Data.metric, "metric"); break;
                    case 1: OwnerStorage.Enum(rw, ref Data.sharpMode, "sharpMode"); break;
                    case 2: OwnerStorage.Field(rw, ref Data.miterLimit, "miterLimit"); break;
                    case 3: OwnerStorage.Field(rw, ref Data.contourMergeDistance, "contourMergeDistance"); break;
                    case 4: OwnerStorage.Enum(rw, ref Data.sourceChannel, "sourceChannel"); break;
                    case 5: rw.Field(ref Data.threshold, "threshold"); break;
                    case 6: OwnerStorage.Enum(rw, ref Data.distancePosition, "distancePosition"); break;
                    case 7: rw.Field(ref Data.inverted, "inverted"); break;
                    case 8: OwnerStorage.Field(rw, ref Data.maxDistanceNormalization, "maxDistanceNormalization"); break;
                    case 9: OwnerStorage.Field(rw, ref Data.sourceOffset, "sourceOffset"); break;
                    case 10: OwnerStorage.Enum(rw, ref Data.sourceEdges, "sourceEdges"); break;
                    case 11: OwnerStorage.Field(rw, ref Data.contourOffset, "contourOffset"); break;
                    case 12: OwnerStorage.Field(rw, ref Data.insideDistance, "insideDistance"); break;
                    case 13: OwnerStorage.Field(rw, ref Data.outsideDistance, "outsideDistance"); break;
                    case 14: CurveStorageRecord.TransferValue(rw, ref Data.profile, "profile"); break;
                    case 15: OwnerStorage.Enum(rw, ref Data.encoding, "encoding"); break;
                    case 16: WhimTexGradient.StorageRecord.TransferValue(rw, ref Data.gradient, "gradient"); break;
                    case 17: OwnerStorage.Enum(rw, ref Data.inputMode, "inputMode"); break;
                    case 18: LayerDataStorage.Target(rw, Data, "targetLayerId"); break;
                    case 19: Data.TransferRecoveryId(rw, "recoveryId"); break;
                    default: rw.EndWrite(); break;
                }
            }
            internal static readonly RecordSchema<StorageRecord> Schema =
                StorageApi.CreateSchema<StorageRecord>(_ => new StorageRecord(CreateV1()));
        }
    }
}
