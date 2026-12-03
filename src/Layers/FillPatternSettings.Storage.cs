using System;
using DCFApixels.WhimTex.Storage;
using UnityEngine;

namespace DCFApixels.WhimTex
{
    public sealed partial class FillPatternSettings
    {
        internal sealed class StorageRecord : StorageObject
        {
            internal FillPatternSettings Value;
            internal StorageRecord(FillPatternSettings value) { Value = value; }
            internal static readonly RecordSchema<StorageRecord> Schema = new RecordSchema<StorageRecord>(
                "whimtex.fill-pattern", _ => new StorageRecord(CreateV1()), new[] { new RecordLayout(1, 1,
                    new FieldKey(0, "cellColor"),
                    new FieldKey(1, "colorBlend"),
                    new FieldKey(2, "seed"),
                    new FieldKey(3, "variation"),
                    new FieldKey(4, "palette"),
                    new FieldKey(5, "shape"),
                    new FieldKey(6, "circleLayout"),
                    new FieldKey(7, "size"),
                    new FieldKey(8, "sizeY"),
                    new FieldKey(9, "linkSize"),
                    new FieldKey(10, "rotation"),
                    new FieldKey(11, "offset"),
                    new FieldKey(12, "seamless"),
                    new FieldKey(13, "gap"),
                    new FieldKey(14, "roundness"),
                    new FieldKey(15, "bulge"),
                    new FieldKey(16, "distanceRange"),
                    new FieldKey(17, "position"),
                    new FieldKey(18, "inverted"),
                    new FieldKey(19, "profile"),
                    new FieldKey(20, "gradient")) },
                versionKey: "recordVersion");
            // Frozen defaults for layout 1, independent of future UI defaults.
            internal static FillPatternSettings CreateV1() => new FillPatternSettings
            {
                cellColor = CellColor.Uniform, colorBlend = ColorBlend.Multiply, seed = 0, variation = 1,
                palette = WhimTexGradient.StorageRecord.CreatePatternV1(), shape = Shape.Hexagons, circleLayout = CircleLayout.Dense,
                size = 64, sizeY = 64, linkSize = true, rotation = 0, offset = Vector2.zero, seamless = false,
                gap = 0, roundness = 0, bulge = 0, distanceRange = 1, position = SDFLayerBehaviour.DistancePosition.Signed,
                inverted = false, profile = AnimationCurve.Linear(0, 0, 1, 1), gradient = WhimTexGradient.StorageRecord.CreatePatternV1()
            };
            public override void Transfer(ReadWriter rw)
            {
                while (rw.Next())
                    switch (rw.FieldID)
                    {
                        case 0: OwnerStorage.Enum(rw, ref Value.cellColor); break;
                        case 1: OwnerStorage.Enum(rw, ref Value.colorBlend); break;
                        case 2: rw.Field(ref Value.seed, "seed"); break;
                        case 3: OwnerStorage.Field(rw, ref Value.variation); break;
                        case 4: WhimTexGradient.StorageRecord.TransferValue(rw, ref Value.palette); break;
                        case 5: OwnerStorage.Enum(rw, ref Value.shape); break;
                        case 6: OwnerStorage.Enum(rw, ref Value.circleLayout); break;
                        case 7: OwnerStorage.Field(rw, ref Value.size); break;
                        case 8: OwnerStorage.Field(rw, ref Value.sizeY); break;
                        case 9: rw.Field(ref Value.linkSize, "linkSize"); break;
                        case 10: OwnerStorage.Field(rw, ref Value.rotation); break;
                        case 11: OwnerStorage.Field(rw, ref Value.offset); break;
                        case 12: rw.Field(ref Value.seamless, "seamless"); break;
                        case 13: OwnerStorage.Field(rw, ref Value.gap); break;
                        case 14: OwnerStorage.Field(rw, ref Value.roundness); break;
                        case 15: OwnerStorage.Field(rw, ref Value.bulge); break;
                        case 16: OwnerStorage.Field(rw, ref Value.distanceRange); break;
                        case 17: OwnerStorage.Enum(rw, ref Value.position); break;
                        case 18: rw.Field(ref Value.inverted, "inverted"); break;
                        case 19: CurveStorageRecord.TransferValue(rw, ref Value.profile); break;
                        case 20: WhimTexGradient.StorageRecord.TransferValue(rw, ref Value.gradient); break;
                        default: rw.EndWrite(); break;
                    }
            }
            internal static void TransferValue(ReadWriter rw, ref FillPatternSettings value)
            {
                var record = rw.IsReading || value == null ? null : new StorageRecord(value);
                rw.Value(ref record, Schema);
                if (rw.IsReading) value = record?.Value;
            }
        }
    }
}
