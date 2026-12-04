using StorageApi = DCFApixels.WhimTex.Storage.Storage;
using System;
using System.Collections.Generic;
using DCFApixels.WhimTex.Storage;
using UnityEngine;

namespace DCFApixels.WhimTex
{
    public sealed partial class ShapeLayerBehaviour
    {
        internal sealed class StorageRecord : LayerBehaviourRecord
        {
            internal ShapeLayerBehaviour Data;
            internal StorageRecord(ShapeLayerBehaviour value) { Data = value; }
            internal override LayerBehaviour Value => Data;
            internal static ShapeLayerBehaviour CreateV1() => new ShapeLayerBehaviour
            {
                kind = default,
                fillColor = Color.white,
                fillMode = VectorFillMode.Solid,
                gradient = WhimTexGradient.StorageRecord.CreateV1(),
                freeform = LayerDataStorage.FreeformGradientRecord.CreateV1(),
                gradientStart = Vector2.zero,
                gradientEnd = Vector2.right,
                gradientRepetitions = 1f,
                fill = true,
                stroke = default,
                strokeColor = Color.black,
                strokeMode = VectorFillMode.Solid,
                strokeGradient = WhimTexGradient.StorageRecord.CreateV1(),
                strokeFreeform = LayerDataStorage.FreeformGradientRecord.CreateV1(),
                strokeGradientStart = Vector2.zero,
                strokeGradientEnd = Vector2.right,
                strokeGradientRepetitions = 1f,
                strokeWidth = 2f,
                arcThickness = 8f,
                strokePosition = default,
                strokeJoin = VectorStrokeJoin.Round,
                strokeCap = default,
                miterLimit = 4,
                dashPattern = new List<float>(),
                dashOffset = default,
                lineCap = LineCap.Round,
                edgeMode = default,
                feather = default,
                featherPosition = FeatherPosition.Centered,
                rectangleCorners = new ShapeLayerBehaviour.Corner[4],
                polygonCorners = new ShapeLayerBehaviour.Corner[5],
                outerCorner = default,
                innerCorner = default,
                linkCorners = true,
                sides = 5,
                innerRadius = .5f,
                startAngle = default,
                sweepAngle = 90f
            };
            public override void Transfer(ReadWriter rw)
            {
                rw.Record("whimtex.shape", "behaviourVersion");
                rw.DefineVersion(2, 2);
                bool rectanglePresent = false, polygonPresent = false;
                while (rw.Next()) switch (rw.FieldID)
                {
                    case 0: OwnerStorage.Enum(rw, ref Data.kind, "kind"); break;
                    case 1: OwnerStorage.Field(rw, ref Data.fillColor, "fillColor"); break;
                    case 2: OwnerStorage.Enum(rw, ref Data.fillMode, "fillMode"); break;
                    case 3: WhimTexGradient.StorageRecord.TransferValue(rw, ref Data.gradient, "gradient"); break;
                    case 4: LayerDataStorage.FreeformGradientRecord.TransferValue(rw, ref Data.freeform, "freeform"); break;
                    case 5: OwnerStorage.Field(rw, ref Data.gradientStart, "gradientStart"); break;
                    case 6: OwnerStorage.Field(rw, ref Data.gradientEnd, "gradientEnd"); break;
                    case 7: OwnerStorage.Field(rw, ref Data.gradientRepetitions, "gradientRepetitions"); break;
                    case 8: rw.Field(ref Data.fill, "fill"); break;
                    case 9: rw.Field(ref Data.stroke, "stroke"); break;
                    case 10: OwnerStorage.Field(rw, ref Data.strokeColor, "strokeColor"); break;
                    case 11: OwnerStorage.Enum(rw, ref Data.strokeMode, "strokeMode"); break;
                    case 12: WhimTexGradient.StorageRecord.TransferValue(rw, ref Data.strokeGradient, "strokeGradient"); break;
                    case 13: LayerDataStorage.FreeformGradientRecord.TransferValue(rw, ref Data.strokeFreeform, "strokeFreeform"); break;
                    case 14: OwnerStorage.Field(rw, ref Data.strokeGradientStart, "strokeGradientStart"); break;
                    case 15: OwnerStorage.Field(rw, ref Data.strokeGradientEnd, "strokeGradientEnd"); break;
                    case 16: OwnerStorage.Field(rw, ref Data.strokeGradientRepetitions, "strokeGradientRepetitions"); break;
                    case 17: OwnerStorage.Field(rw, ref Data.strokeWidth, "strokeWidth"); break;
                    case 18: OwnerStorage.Field(rw, ref Data.arcThickness, "arcThickness"); break;
                    case 19: OwnerStorage.Enum(rw, ref Data.strokePosition, "strokePosition"); break;
                    case 20: OwnerStorage.Enum(rw, ref Data.strokeJoin, "strokeJoin"); break;
                    case 21: OwnerStorage.Enum(rw, ref Data.strokeCap, "strokeCap"); break;
                    case 22: OwnerStorage.Field(rw, ref Data.miterLimit, "miterLimit"); break;
                    case 23: break;
                    case 24: OwnerStorage.Field(rw, ref Data.dashOffset, "dashOffset"); break;
                    case 25: OwnerStorage.Enum(rw, ref Data.lineCap, "lineCap"); break;
                    case 26: OwnerStorage.Enum(rw, ref Data.edgeMode, "edgeMode"); break;
                    case 27: OwnerStorage.Field(rw, ref Data.feather, "feather"); break;
                    case 28: OwnerStorage.Enum(rw, ref Data.featherPosition, "featherPosition"); break;
                    case 29: rectanglePresent = true; rw.Items(ref Data.rectangleCorners, "rectangleCorners", LayerDataStorage.ShapeCornerRecord.Item); break;
                    case 30: polygonPresent = true; rw.Items(ref Data.polygonCorners, "polygonCorners", LayerDataStorage.ShapeCornerRecord.Item); break;
                    case 31: LayerDataStorage.ShapeCornerRecord.TransferValue(rw, ref Data.outerCorner, "outerCorner"); break;
                    case 32: LayerDataStorage.ShapeCornerRecord.TransferValue(rw, ref Data.innerCorner, "innerCorner"); break;
                    case 33: rw.Field(ref Data.linkCorners, "linkCorners"); break;
                    case 34: rw.Field(ref Data.sides, "sides"); break;
                    case 35: OwnerStorage.Field(rw, ref Data.innerRadius, "innerRadius"); break;
                    case 36: OwnerStorage.Field(rw, ref Data.startAngle, "startAngle"); break;
                    case 37: OwnerStorage.Field(rw, ref Data.sweepAngle, "sweepAngle"); break;
                    case 38: Data.TransferRecoveryId(rw, "recoveryId"); break;
                    case 39: StorageSequences.List(rw, ref Data.dashPattern, LayerDataStorage.floatItem, "dashPatternChunks"); break;
                    default: rw.EndWrite(); break;
                }
                if (rw.IsPreparing) return;
                if (rw.IsReading)
                {
                    if (rectanglePresent && (Data.rectangleCorners == null || Data.rectangleCorners.Length != 4))
                        throw new WhimTexDocumentException("Expected four rectangle corner objects.");
                    if (polygonPresent && (Data.polygonCorners == null || Data.polygonCorners.Length != Mathf.Clamp(Data.sides, 3, 32)))
                        throw new WhimTexDocumentException("Polygon corner count must match Sides.");
                }
                WhimTexDocumentJson.ValidateVectorStorage(Data);
            }
            internal static readonly RecordSchema<StorageRecord> Schema =
                StorageApi.CreateSchema<StorageRecord>(_ => new StorageRecord(CreateV1()));
        }
    }
}
