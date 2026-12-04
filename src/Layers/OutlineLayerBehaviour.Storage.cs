using StorageApi = DCFApixels.WhimTex.Storage.Storage;
using DCFApixels.WhimTex.Storage;
using UnityEngine;

namespace DCFApixels.WhimTex
{
    public sealed partial class OutlineLayerBehaviour
    {
        internal sealed class StorageRecord : LayerBehaviourRecord
        {
            internal OutlineLayerBehaviour Data;
            internal StorageRecord(OutlineLayerBehaviour value) { Data = value; }
            internal override LayerBehaviour Value => Data;
            // Frozen layout defaults, independent of future tool defaults.
            static OutlineLayerBehaviour CreateV1() => new OutlineLayerBehaviour
            {
                metric = DistanceMetric.EuclideanAntialiased,
                sharpMode = SharpDistanceMode.Unrestricted,
                miterLimit = 4f,
                sourceChannel = SourceChannel.Alpha,
                outlineColor = Color.white,
                outlineWidth = 4f,
                outlineSoftness = 1f,
                outlineOffset = 0f,
                fillCenter = false,
                fillColor = Color.white,
                outlinePosition = OutlinePosition.Outside,
                inputMode = EffectInputMode.Previous,
                TargetLayerId = null
            };
            public override void Transfer(ReadWriter rw)
            {
                rw.Record("whimtex.outline", "behaviourVersion");
                rw.DefineVersion(1, 1);
                while (rw.Next()) switch (rw.FieldID)
                {
                    case 0: OwnerStorage.Enum(rw, ref Data.metric, "metric"); break;
                    case 1: OwnerStorage.Enum(rw, ref Data.sharpMode, "sharpMode"); break;
                    case 2: OwnerStorage.Field(rw, ref Data.miterLimit, "miterLimit"); break;
                    case 3: OwnerStorage.Enum(rw, ref Data.sourceChannel, "sourceChannel"); break;
                    case 4: OwnerStorage.Field(rw, ref Data.outlineColor, "outlineColor"); break;
                    case 5: OwnerStorage.Field(rw, ref Data.outlineWidth, "outlineWidth"); break;
                    case 6: OwnerStorage.Field(rw, ref Data.outlineSoftness, "outlineSoftness"); break;
                    case 7: OwnerStorage.Field(rw, ref Data.outlineOffset, "outlineOffset"); break;
                    case 8: rw.Field(ref Data.fillCenter, "fillCenter"); break;
                    case 9: OwnerStorage.Field(rw, ref Data.fillColor, "fillColor"); break;
                    case 10: OwnerStorage.Enum(rw, ref Data.outlinePosition, "outlinePosition"); break;
                    case 11: OwnerStorage.Enum(rw, ref Data.inputMode, "inputMode"); break;
                    case 12: LayerDataStorage.Target(rw, Data, "targetLayerId"); break;
                    case 13: Data.TransferRecoveryId(rw, "recoveryId"); break;
                    default: rw.EndWrite(); break;
                }
            }
            internal static readonly RecordSchema<StorageRecord> Schema =
                StorageApi.CreateSchema<StorageRecord>(_ => new StorageRecord(CreateV1()));
        }
    }
}
