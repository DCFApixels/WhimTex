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
            internal static readonly RecordSchema<StorageRecord> Schema = new RecordSchema<StorageRecord>(
                "whimtex.shape", _ => new StorageRecord(CreateV1()), StorageSequences.Layouts(new[] {
                    new FieldKey(0,"kind"),
                    new FieldKey(1,"fillColor"),
                    new FieldKey(2,"fillMode"),
                    new FieldKey(3,"gradient"),
                    new FieldKey(4,"freeform"),
                    new FieldKey(5,"gradientStart"),
                    new FieldKey(6,"gradientEnd"),
                    new FieldKey(7,"gradientRepetitions"),
                    new FieldKey(8,"fill"),
                    new FieldKey(9,"stroke"),
                    new FieldKey(10,"strokeColor"),
                    new FieldKey(11,"strokeMode"),
                    new FieldKey(12,"strokeGradient"),
                    new FieldKey(13,"strokeFreeform"),
                    new FieldKey(14,"strokeGradientStart"),
                    new FieldKey(15,"strokeGradientEnd"),
                    new FieldKey(16,"strokeGradientRepetitions"),
                    new FieldKey(17,"strokeWidth"),
                    new FieldKey(18,"arcThickness"),
                    new FieldKey(19,"strokePosition"),
                    new FieldKey(20,"strokeJoin"),
                    new FieldKey(21,"strokeCap"),
                    new FieldKey(22,"miterLimit"),
                    new FieldKey(23,"dashPattern"),
                    new FieldKey(24,"dashOffset"),
                    new FieldKey(25,"lineCap"),
                    new FieldKey(26,"edgeMode"),
                    new FieldKey(27,"feather"),
                    new FieldKey(28,"featherPosition"),
                    new FieldKey(29,"rectangleCorners"),
                    new FieldKey(30,"polygonCorners"),
                    new FieldKey(31,"outerCorner"),
                    new FieldKey(32,"innerCorner"),
                    new FieldKey(33,"linkCorners"),
                    new FieldKey(34,"sides"),
                    new FieldKey(35,"innerRadius"),
                    new FieldKey(36,"startAngle"),
                    new FieldKey(37,"sweepAngle"),
                    new FieldKey(38,"recoveryId") }, (23, 39, "dashPatternChunks")), versionKey: "behaviourVersion", canWrite: (in StorageRecord value, int version) => version >= 2 || StorageSequences.Fits(value.Data.dashPattern));
            public override void Transfer(ReadWriter rw)
            {
                bool rectanglePresent = false, polygonPresent = false;
                while (rw.Next()) switch (rw.FieldID)
                {
                    case 0: OwnerStorage.Enum(rw, ref Data.kind); break;
                    case 1: OwnerStorage.Field(rw, ref Data.fillColor); break;
                    case 2: OwnerStorage.Enum(rw, ref Data.fillMode); break;
                    case 3: WhimTexGradient.StorageRecord.TransferValue(rw, ref Data.gradient); break;
                    case 4: LayerDataStorage.FreeformGradientRecord.TransferValue(rw, ref Data.freeform); break;
                    case 5: OwnerStorage.Field(rw, ref Data.gradientStart); break;
                    case 6: OwnerStorage.Field(rw, ref Data.gradientEnd); break;
                    case 7: OwnerStorage.Field(rw, ref Data.gradientRepetitions); break;
                    case 8: rw.Field(ref Data.fill); break;
                    case 9: rw.Field(ref Data.stroke); break;
                    case 10: OwnerStorage.Field(rw, ref Data.strokeColor); break;
                    case 11: OwnerStorage.Enum(rw, ref Data.strokeMode); break;
                    case 12: WhimTexGradient.StorageRecord.TransferValue(rw, ref Data.strokeGradient); break;
                    case 13: LayerDataStorage.FreeformGradientRecord.TransferValue(rw, ref Data.strokeFreeform); break;
                    case 14: OwnerStorage.Field(rw, ref Data.strokeGradientStart); break;
                    case 15: OwnerStorage.Field(rw, ref Data.strokeGradientEnd); break;
                    case 16: OwnerStorage.Field(rw, ref Data.strokeGradientRepetitions); break;
                    case 17: OwnerStorage.Field(rw, ref Data.strokeWidth); break;
                    case 18: OwnerStorage.Field(rw, ref Data.arcThickness); break;
                    case 19: OwnerStorage.Enum(rw, ref Data.strokePosition); break;
                    case 20: OwnerStorage.Enum(rw, ref Data.strokeJoin); break;
                    case 21: OwnerStorage.Enum(rw, ref Data.strokeCap); break;
                    case 22: OwnerStorage.Field(rw, ref Data.miterLimit); break;
                    case 23: if (rw.Version == 1) LayerDataStorage.List(rw, ref Data.dashPattern, LayerDataStorage.floatItem); break;
                    case 24: OwnerStorage.Field(rw, ref Data.dashOffset); break;
                    case 25: OwnerStorage.Enum(rw, ref Data.lineCap); break;
                    case 26: OwnerStorage.Enum(rw, ref Data.edgeMode); break;
                    case 27: OwnerStorage.Field(rw, ref Data.feather); break;
                    case 28: OwnerStorage.Enum(rw, ref Data.featherPosition); break;
                    case 29: rectanglePresent = true; rw.Items(ref Data.rectangleCorners, LayerDataStorage.ShapeCornerRecord.Item); break;
                    case 30: polygonPresent = true; rw.Items(ref Data.polygonCorners, LayerDataStorage.ShapeCornerRecord.Item); break;
                    case 31: LayerDataStorage.ShapeCornerRecord.TransferValue(rw, ref Data.outerCorner); break;
                    case 32: LayerDataStorage.ShapeCornerRecord.TransferValue(rw, ref Data.innerCorner); break;
                    case 33: rw.Field(ref Data.linkCorners); break;
                    case 34: rw.Field(ref Data.sides); break;
                    case 35: OwnerStorage.Field(rw, ref Data.innerRadius); break;
                    case 36: OwnerStorage.Field(rw, ref Data.startAngle); break;
                    case 37: OwnerStorage.Field(rw, ref Data.sweepAngle); break;
                    case 38: Data.TransferRecoveryId(rw); break;
                    case 39: if (rw.Version >= 2) StorageSequences.List(rw, ref Data.dashPattern, LayerDataStorage.floatItem); else rw.EndWrite(); break;
                    default: rw.EndWrite(); break;
                }
                if (rw.IsReading)
                {
                    if (rectanglePresent && (Data.rectangleCorners == null || Data.rectangleCorners.Length != 4))
                        throw new WhimTexDocumentException("Expected four rectangle corner objects.");
                    if (polygonPresent && (Data.polygonCorners == null || Data.polygonCorners.Length != Mathf.Clamp(Data.sides, 3, 32)))
                        throw new WhimTexDocumentException("Polygon corner count must match Sides.");
                }
                WhimTexDocumentJson.ValidateVectorStorage(Data);
            }
        }
    }
}
