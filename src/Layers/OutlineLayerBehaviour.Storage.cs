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
            internal static readonly RecordSchema<StorageRecord> Schema = new RecordSchema<StorageRecord>(
                "whimtex.outline", _ => new StorageRecord(CreateV1()), new[] { new RecordLayout(1, 1,
                    new FieldKey(0, "metric"),
                    new FieldKey(1, "sharpMode"),
                    new FieldKey(2, "miterLimit"),
                    new FieldKey(3, "sourceChannel"),
                    new FieldKey(4, "outlineColor"),
                    new FieldKey(5, "outlineWidth"),
                    new FieldKey(6, "outlineSoftness"),
                    new FieldKey(7, "outlineOffset"),
                    new FieldKey(8, "fillCenter"),
                    new FieldKey(9, "fillColor"),
                    new FieldKey(10, "outlinePosition"),
                    new FieldKey(11, "inputMode"),
                    new FieldKey(12, "targetLayerId"),
                    new FieldKey(13, "recoveryId")) }, versionKey: "behaviourVersion");
            public override void Transfer(ReadWriter rw)
            {
                while (rw.Next()) switch (rw.FieldID)
                {
                    case 0: OwnerStorage.Enum(rw, ref Data.metric); break;
                    case 1: OwnerStorage.Enum(rw, ref Data.sharpMode); break;
                    case 2: OwnerStorage.Field(rw, ref Data.miterLimit); break;
                    case 3: OwnerStorage.Enum(rw, ref Data.sourceChannel); break;
                    case 4: OwnerStorage.Field(rw, ref Data.outlineColor); break;
                    case 5: OwnerStorage.Field(rw, ref Data.outlineWidth); break;
                    case 6: OwnerStorage.Field(rw, ref Data.outlineSoftness); break;
                    case 7: OwnerStorage.Field(rw, ref Data.outlineOffset); break;
                    case 8: rw.Field(ref Data.fillCenter, "fillCenter"); break;
                    case 9: OwnerStorage.Field(rw, ref Data.fillColor); break;
                    case 10: OwnerStorage.Enum(rw, ref Data.outlinePosition); break;
                    case 11: OwnerStorage.Enum(rw, ref Data.inputMode); break;
                    case 12: LayerDataStorage.Target(rw, Data); break;
                    case 13: Data.TransferRecoveryId(rw); break;
                    default: rw.EndWrite(); break;
                }
            }
        }
    }
}
