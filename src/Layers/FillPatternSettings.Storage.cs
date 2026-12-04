using StorageApi = DCFApixels.WhimTex.Storage.Storage;
using System;
using DCFApixels.WhimTex.Storage;
using UnityEngine;

namespace DCFApixels.WhimTex
{
    public sealed partial class FillPatternSettings
    {
        internal sealed class StorageRecord : ITransferable, IStorageExtensible
        {
            public ExtensionData Extensions { get; set; }
            internal FillPatternSettings Value;
            internal StorageRecord(FillPatternSettings value) { Value = value; }
            // Frozen defaults for layout 1, independent of future UI defaults.
            internal static FillPatternSettings CreateV1() => new FillPatternSettings
            {
                cellColor = CellColor.Uniform, colorBlend = ColorBlend.Multiply, seed = 0, variation = 1,
                palette = WhimTexGradient.StorageRecord.CreatePatternV1(), shape = Shape.Hexagons, circleLayout = CircleLayout.Dense,
                size = 64, sizeY = 64, linkSize = true, rotation = 0, offset = Vector2.zero, seamless = false,
                gap = 0, roundness = 0, bulge = 0, distanceRange = 1, position = SDFLayerBehaviour.DistancePosition.Signed,
                inverted = false, profile = AnimationCurve.Linear(0, 0, 1, 1), gradient = WhimTexGradient.StorageRecord.CreatePatternV1()
            };
            public void Transfer(ReadWriter rw)
            {
                rw.Record("whimtex.fill-pattern", "recordVersion");
                rw.DefineVersion(1, 1);
                while (rw.Next())
                    switch (rw.FieldID)
                    {
                        case 0: OwnerStorage.Enum(rw, ref Value.cellColor, "cellColor"); break;
                        case 1: OwnerStorage.Enum(rw, ref Value.colorBlend, "colorBlend"); break;
                        case 2: rw.Field(ref Value.seed, "seed"); break;
                        case 3: OwnerStorage.Field(rw, ref Value.variation, "variation"); break;
                        case 4: WhimTexGradient.StorageRecord.TransferValue(rw, ref Value.palette, "palette"); break;
                        case 5: OwnerStorage.Enum(rw, ref Value.shape, "shape"); break;
                        case 6: OwnerStorage.Enum(rw, ref Value.circleLayout, "circleLayout"); break;
                        case 7: OwnerStorage.Field(rw, ref Value.size, "size"); break;
                        case 8: OwnerStorage.Field(rw, ref Value.sizeY, "sizeY"); break;
                        case 9: rw.Field(ref Value.linkSize, "linkSize"); break;
                        case 10: OwnerStorage.Field(rw, ref Value.rotation, "rotation"); break;
                        case 11: OwnerStorage.Field(rw, ref Value.offset, "offset"); break;
                        case 12: rw.Field(ref Value.seamless, "seamless"); break;
                        case 13: OwnerStorage.Field(rw, ref Value.gap, "gap"); break;
                        case 14: OwnerStorage.Field(rw, ref Value.roundness, "roundness"); break;
                        case 15: OwnerStorage.Field(rw, ref Value.bulge, "bulge"); break;
                        case 16: OwnerStorage.Field(rw, ref Value.distanceRange, "distanceRange"); break;
                        case 17: OwnerStorage.Enum(rw, ref Value.position, "position"); break;
                        case 18: rw.Field(ref Value.inverted, "inverted"); break;
                        case 19: CurveStorageRecord.TransferValue(rw, ref Value.profile, "profile"); break;
                        case 20: WhimTexGradient.StorageRecord.TransferValue(rw, ref Value.gradient, "gradient"); break;
                        default: rw.EndWrite(); break;
                    }
            }
            internal static void TransferValue(ReadWriter rw, ref FillPatternSettings value, string name = null)
            {
                if (name != null && rw.PrepareCustomField(name)) return;
                var record = rw.IsReading || value == null ? null : new StorageRecord(value);
                rw.Value(ref record, Schema);
                if (rw.IsReading) value = record?.Value;
            }
            internal static readonly RecordSchema<StorageRecord> Schema =
                StorageApi.CreateSchema<StorageRecord>(_ => new StorageRecord(CreateV1()));
        }
    }
}
