using System;
using System.Collections.Generic;
using DCFApixels.WhimTex.Storage;
using UnityEngine;

namespace DCFApixels.WhimTex
{
    internal static class LayerDataStorage
    {
        internal static void List<T>(ReadWriter rw, ref List<T> values, TransferItem<T> item)
        {
            T[] array = rw.IsReading ? null : values?.ToArray();
            rw.Items(ref array, item);
            if (rw.IsReading) values = array == null ? null : new List<T>(array);
        }
        internal static void Target(ReadWriter rw, TargetedLayerBehaviour value)
        {
            string id=value.TargetLayerId; rw.Field(ref id);
            if (rw.IsReading) value.TargetLayerId=id;
        }
        internal static WhimTexGradient GradientDefaultV1() => WhimTexGradient.StorageRecord.CreateWhiteToBlackV1();
        internal static readonly TransferItem<float> floatItem = (ReadWriter rw, ref float value) => OwnerStorage.Field(rw, ref value);
        internal static readonly TransferItem<Vector2> Vector2Item = (ReadWriter rw, ref Vector2 value) => OwnerStorage.Field(rw, ref value);
        internal static readonly TransferItem<Vector3> Vector3Item = (ReadWriter rw, ref Vector3 value) => OwnerStorage.Field(rw, ref value);
        internal static readonly TransferItem<Color> ColorItem = (ReadWriter rw, ref Color value) => OwnerStorage.Field(rw, ref value);
        internal static readonly TransferItem<MeshGradientNodeMode> MeshGradientNodeModeItem = (ReadWriter rw, ref MeshGradientNodeMode value) => OwnerStorage.Enum(rw, ref value);

        internal sealed class FreeformGradientPointRecord : StorageObject
        {
            internal FreeformGradientPoint Data;
            internal FreeformGradientPointRecord(FreeformGradientPoint value) { Data = value; }
            internal static FreeformGradientPoint CreateV1() => new FreeformGradientPoint
            {
                position = default,
                color = default,
                influence = default
            };
            internal static readonly RecordSchema<FreeformGradientPointRecord> Schema = new RecordSchema<FreeformGradientPointRecord>(
                "whimtex.freeform-point", _ => new FreeformGradientPointRecord(CreateV1()), new[] { new RecordLayout(1,1,
                    new FieldKey(0,"position"),
                    new FieldKey(1,"color"),
                    new FieldKey(2,"influence")) }, versionKey: "recordVersion");
            internal static readonly TransferItem<FreeformGradientPoint> Item = TransferValue;
            internal static void TransferValue(ReadWriter rw, ref FreeformGradientPoint value)
            {
                var record = rw.IsReading ? null : new FreeformGradientPointRecord(value);
                rw.Field(ref record, Schema);
                if (record == null) throw new WhimTexDocumentException("A stored value cannot be null.");
                if (rw.IsReading) value = record.Data;
            }
            public override void Transfer(ReadWriter rw)
            {
                while (rw.Next()) switch (rw.FieldID)
                {
                    case 0: OwnerStorage.Field(rw, ref Data.position); break;
                    case 1: OwnerStorage.Field(rw, ref Data.color); break;
                    case 2: OwnerStorage.Field(rw, ref Data.influence); break;
                    default: rw.EndWrite(); break;
                }
            }
        }

        internal sealed class FreeformGradientRecord : StorageObject
        {
            internal FreeformGradient Data;
            internal FreeformGradientRecord(FreeformGradient value) { Data = value; }
            internal static FreeformGradient CreateV1() => new FreeformGradient
            {
                colorMode = WhimTexGradientColorMode.Perceptual,
                points = new List<FreeformGradientPoint> { new FreeformGradientPoint(new Vector2(.25f,.3f),new Color(.95f,.35f,.2f),.35f), new FreeformGradientPoint(new Vector2(.75f,.3f),new Color(.2f,.5f,.95f),.35f), new FreeformGradientPoint(new Vector2(.5f,.75f),new Color(.7f,.25f,.85f),.35f) }
            };
            internal static readonly RecordSchema<FreeformGradientRecord> Schema = new RecordSchema<FreeformGradientRecord>(
                "whimtex.freeform-gradient", _ => new FreeformGradientRecord(CreateV1()), new[] { new RecordLayout(1,1,
                    new FieldKey(0,"colorMode"),
                    new FieldKey(1,"points")) }, versionKey: "recordVersion");
            internal static readonly TransferItem<FreeformGradient> Item = TransferValue;
            internal static void TransferValue(ReadWriter rw, ref FreeformGradient value)
            {
                var record = rw.IsReading ? null : value == null ? null : new FreeformGradientRecord(value);
                rw.Field(ref record, Schema);
                if (rw.IsReading) value = record?.Data;
            }
            public override void Transfer(ReadWriter rw)
            {
                while (rw.Next()) switch (rw.FieldID)
                {
                    case 0: OwnerStorage.Enum(rw, ref Data.colorMode); break;
                    case 1: LayerDataStorage.List(rw, ref Data.points, LayerDataStorage.FreeformGradientPointRecord.Item); break;
                    default: rw.EndWrite(); break;
                }
                if (rw.IsReading) Data.Validate();
            }
        }

        internal sealed class MeshGradientRecord : StorageObject
        {
            internal MeshGradient Data;
            internal MeshGradientRecord(MeshGradient value) { Data = value; }
            internal static MeshGradient CreateV1()
            {
                var value = new MeshGradient {
                    columns = 1, rows = 1, colorMode = WhimTexGradientColorMode.Perceptual,
                    positions = new Vector2[16], colors = new Color[16], hueChroma = null,
                    nodeModes = new MeshGradientNodeMode[4], patchPriorities = new[] { new Vector3(.01f,.049f,.931f) }
                };
                for (int y=0;y<4;y++) for (int x=0;x<4;x++) {
                    value.positions[y*4+x] = new Vector2(x/3f,y/3f);
                    value.colors[y*4+x] = new Color(1-x/3f,0,0,1);
                }
                return value;
            }
            internal static readonly RecordSchema<MeshGradientRecord> Schema = new RecordSchema<MeshGradientRecord>(
                "whimtex.mesh-gradient", _ => new MeshGradientRecord(CreateV1()), new[] { new RecordLayout(1,1,
                    new FieldKey(0,"columns"),
                    new FieldKey(1,"rows"),
                    new FieldKey(2,"colorMode"),
                    new FieldKey(3,"positions"),
                    new FieldKey(4,"colors"),
                    new FieldKey(5,"hueChroma"),
                    new FieldKey(6,"nodeModes"),
                    new FieldKey(7,"patchPriorities")) }, versionKey: "recordVersion");
            internal static readonly TransferItem<MeshGradient> Item = TransferValue;
            internal static void TransferValue(ReadWriter rw, ref MeshGradient value)
            {
                var record = rw.IsReading ? null : value == null ? null : new MeshGradientRecord(value);
                rw.Field(ref record, Schema);
                if (rw.IsReading) value = record?.Data;
            }
            public override void Transfer(ReadWriter rw)
            {
                while (rw.Next()) switch (rw.FieldID)
                {
                    case 0: rw.Field(ref Data.columns); break;
                    case 1: rw.Field(ref Data.rows); break;
                    case 2: OwnerStorage.Enum(rw, ref Data.colorMode); break;
                    case 3: rw.Items(ref Data.positions, LayerDataStorage.Vector2Item); break;
                    case 4: rw.Items(ref Data.colors, LayerDataStorage.ColorItem); break;
                    case 5: rw.Items(ref Data.hueChroma, LayerDataStorage.floatItem); break;
                    case 6: rw.Items(ref Data.nodeModes, LayerDataStorage.MeshGradientNodeModeItem); break;
                    case 7: rw.Items(ref Data.patchPriorities, LayerDataStorage.Vector3Item); break;
                    default: rw.EndWrite(); break;
                }
                Data.Validate();
            }
        }

        internal sealed class ShapeCornerRecord : StorageObject
        {
            internal ShapeLayerBehaviour.Corner Data;
            internal ShapeCornerRecord(ShapeLayerBehaviour.Corner value) { Data = value; }
            internal static ShapeLayerBehaviour.Corner CreateV1() => new ShapeLayerBehaviour.Corner
            {
                style = ShapeLayerBehaviour.CornerStyle.Round,
                amount = 0
            };
            internal static readonly RecordSchema<ShapeCornerRecord> Schema = new RecordSchema<ShapeCornerRecord>(
                "whimtex.shape-corner", _ => new ShapeCornerRecord(CreateV1()), new[] { new RecordLayout(1,1,
                    new FieldKey(0,"style"),
                    new FieldKey(1,"amount")) }, versionKey: "recordVersion");
            internal static readonly TransferItem<ShapeLayerBehaviour.Corner> Item = TransferValue;
            internal static void TransferValue(ReadWriter rw, ref ShapeLayerBehaviour.Corner value)
            {
                var record = rw.IsReading ? null : new ShapeCornerRecord(value);
                rw.Field(ref record, Schema);
                if (record == null) throw new WhimTexDocumentException("A stored value cannot be null.");
                if (rw.IsReading) value = record.Data;
            }
            public override void Transfer(ReadWriter rw)
            {
                while (rw.Next()) switch (rw.FieldID)
                {
                    case 0: OwnerStorage.Enum(rw, ref Data.style); break;
                    case 1: OwnerStorage.Field(rw, ref Data.amount); break;
                    default: rw.EndWrite(); break;
                }
                if (rw.IsReading && (Data.amount < 0 || Data.amount > 1))
                    throw new WhimTexDocumentException("Corner amount must be between 0 and 1.");
            }
        }

        internal sealed class VectorShapeRecord : StorageObject
        {
            internal VectorShape Data;
            internal VectorShapeRecord(VectorShape value) { Data = value; }
            internal static VectorShape CreateV1() => new VectorShape
            {
                id = Guid.NewGuid().ToString("N"),
                name = "Shape",
                visible = true,
                contours = new List<VectorContour>(),
                fillMode = VectorFillMode.Solid,
                fillColor = Color.white,
                gradient = WhimTexGradient.StorageRecord.CreateV1(),
                freeform = LayerDataStorage.FreeformGradientRecord.CreateV1(),
                gradientStart = Vector2.zero,
                gradientEnd = Vector2.right,
                gradientRepetitions = 1f,
                fillRule = default,
                stroke = default,
                strokeColor = Color.black,
                strokeMode = VectorFillMode.Solid,
                strokeGradient = WhimTexGradient.StorageRecord.CreateV1(),
                strokeFreeform = LayerDataStorage.FreeformGradientRecord.CreateV1(),
                strokeGradientStart = Vector2.zero,
                strokeGradientEnd = Vector2.right,
                strokeGradientRepetitions = 1f,
                strokeWidth = 2,
                strokePosition = default,
                join = default,
                cap = default,
                miterLimit = 4,
                dashPattern = new List<float>(),
                dashPatternRelative = default,
                dashOffset = default
            };
            internal static VectorShape CreateBooleanV1() { var value=CreateV1(); value.name="Boolean Result"; value.id=Guid.NewGuid().ToString("N"); return value; }
            internal static readonly RecordSchema<VectorShapeRecord> Schema = new RecordSchema<VectorShapeRecord>(
                "whimtex.vector-style", _ => new VectorShapeRecord(CreateV1()), new[] { new RecordLayout(1,1,
                    new FieldKey(0,"id"),
                    new FieldKey(1,"name"),
                    new FieldKey(2,"visible"),
                    new FieldKey(3,"contours"),
                    new FieldKey(4,"fillMode"),
                    new FieldKey(5,"fillColor"),
                    new FieldKey(6,"gradient"),
                    new FieldKey(7,"freeform"),
                    new FieldKey(8,"gradientStart"),
                    new FieldKey(9,"gradientEnd"),
                    new FieldKey(10,"gradientRepetitions"),
                    new FieldKey(11,"fillRule"),
                    new FieldKey(12,"stroke"),
                    new FieldKey(13,"strokeColor"),
                    new FieldKey(14,"strokeMode"),
                    new FieldKey(15,"strokeGradient"),
                    new FieldKey(16,"strokeFreeform"),
                    new FieldKey(17,"strokeGradientStart"),
                    new FieldKey(18,"strokeGradientEnd"),
                    new FieldKey(19,"strokeGradientRepetitions"),
                    new FieldKey(20,"strokeWidth"),
                    new FieldKey(21,"strokePosition"),
                    new FieldKey(22,"join"),
                    new FieldKey(23,"cap"),
                    new FieldKey(24,"miterLimit"),
                    new FieldKey(25,"dashPattern"),
                    new FieldKey(26,"dashPatternRelative"),
                    new FieldKey(27,"dashOffset")) }, versionKey: "recordVersion");
            internal static readonly TransferItem<VectorShape> Item = TransferValue;
            internal static void TransferValue(ReadWriter rw, ref VectorShape value)
            {
                var record = rw.IsReading ? null : value == null ? null : new VectorShapeRecord(value);
                rw.Field(ref record, Schema);
                if (rw.IsReading) value = record?.Data;
            }
            public override void Transfer(ReadWriter rw)
            {
                while (rw.Next()) switch (rw.FieldID)
                {
                    case 0: rw.Field(ref Data.id); break;
                    case 1: rw.Field(ref Data.name); break;
                    case 2: rw.Field(ref Data.visible); break;
                    case 3: LayerDataStorage.List(rw, ref Data.contours, LayerDataStorage.VectorContourRecord.Item); break;
                    case 4: OwnerStorage.Enum(rw, ref Data.fillMode); break;
                    case 5: OwnerStorage.Field(rw, ref Data.fillColor); break;
                    case 6: WhimTexGradient.StorageRecord.TransferValue(rw, ref Data.gradient); break;
                    case 7: LayerDataStorage.FreeformGradientRecord.TransferValue(rw, ref Data.freeform); break;
                    case 8: OwnerStorage.Field(rw, ref Data.gradientStart); break;
                    case 9: OwnerStorage.Field(rw, ref Data.gradientEnd); break;
                    case 10: OwnerStorage.Field(rw, ref Data.gradientRepetitions); break;
                    case 11: OwnerStorage.Enum(rw, ref Data.fillRule); break;
                    case 12: rw.Field(ref Data.stroke); break;
                    case 13: OwnerStorage.Field(rw, ref Data.strokeColor); break;
                    case 14: OwnerStorage.Enum(rw, ref Data.strokeMode); break;
                    case 15: WhimTexGradient.StorageRecord.TransferValue(rw, ref Data.strokeGradient); break;
                    case 16: LayerDataStorage.FreeformGradientRecord.TransferValue(rw, ref Data.strokeFreeform); break;
                    case 17: OwnerStorage.Field(rw, ref Data.strokeGradientStart); break;
                    case 18: OwnerStorage.Field(rw, ref Data.strokeGradientEnd); break;
                    case 19: OwnerStorage.Field(rw, ref Data.strokeGradientRepetitions); break;
                    case 20: OwnerStorage.Field(rw, ref Data.strokeWidth); break;
                    case 21: OwnerStorage.Enum(rw, ref Data.strokePosition); break;
                    case 22: OwnerStorage.Enum(rw, ref Data.join); break;
                    case 23: OwnerStorage.Enum(rw, ref Data.cap); break;
                    case 24: OwnerStorage.Field(rw, ref Data.miterLimit); break;
                    case 25: LayerDataStorage.List(rw, ref Data.dashPattern, LayerDataStorage.floatItem); break;
                    case 26: rw.Field(ref Data.dashPatternRelative); break;
                    case 27: OwnerStorage.Field(rw, ref Data.dashOffset); break;
                    default: rw.EndWrite(); break;
                }
            }
        }

        internal sealed class VectorContourRecord : StorageObject
        {
            internal VectorContour Data;
            internal VectorContourRecord(VectorContour value) { Data = value; }
            internal static VectorContour CreateV1() => new VectorContour
            {
                id = Guid.NewGuid().ToString("N"),
                closed = true,
                points = new List<VectorPoint>()
            };
            internal static readonly RecordSchema<VectorContourRecord> Schema = new RecordSchema<VectorContourRecord>(
                "whimtex.vector-contour", _ => new VectorContourRecord(CreateV1()), new[] { new RecordLayout(1,1,
                    new FieldKey(0,"id"),
                    new FieldKey(1,"closed"),
                    new FieldKey(2,"points")) }, versionKey: "recordVersion");
            internal static readonly TransferItem<VectorContour> Item = TransferValue;
            internal static void TransferValue(ReadWriter rw, ref VectorContour value)
            {
                var record = rw.IsReading ? null : value == null ? null : new VectorContourRecord(value);
                rw.Field(ref record, Schema);
                if (rw.IsReading) value = record?.Data;
            }
            public override void Transfer(ReadWriter rw)
            {
                while (rw.Next()) switch (rw.FieldID)
                {
                    case 0: rw.Field(ref Data.id); break;
                    case 1: rw.Field(ref Data.closed); break;
                    case 2: LayerDataStorage.List(rw, ref Data.points, LayerDataStorage.VectorPointRecord.Item); break;
                    default: rw.EndWrite(); break;
                }
            }
        }

        internal sealed class VectorPointRecord : StorageObject
        {
            internal VectorPoint Data;
            internal VectorPointRecord(VectorPoint value) { Data = value; }
            internal static VectorPoint CreateV1() => new VectorPoint
            {
                id = Guid.NewGuid().ToString("N"),
                position = default,
                inTangent = default,
                outTangent = default,
                tangentMode = default
            };
            internal static readonly RecordSchema<VectorPointRecord> Schema = new RecordSchema<VectorPointRecord>(
                "whimtex.vector-point", _ => new VectorPointRecord(CreateV1()), new[] { new RecordLayout(1,1,
                    new FieldKey(0,"id"),
                    new FieldKey(1,"position"),
                    new FieldKey(2,"inTangent"),
                    new FieldKey(3,"outTangent"),
                    new FieldKey(4,"tangentMode")) }, versionKey: "recordVersion");
            internal static readonly TransferItem<VectorPoint> Item = TransferValue;
            internal static void TransferValue(ReadWriter rw, ref VectorPoint value)
            {
                var record = rw.IsReading ? null : value == null ? null : new VectorPointRecord(value);
                rw.Field(ref record, Schema);
                if (rw.IsReading) value = record?.Data;
            }
            public override void Transfer(ReadWriter rw)
            {
                while (rw.Next()) switch (rw.FieldID)
                {
                    case 0: rw.Field(ref Data.id); break;
                    case 1: OwnerStorage.Field(rw, ref Data.position); break;
                    case 2: OwnerStorage.Field(rw, ref Data.inTangent); break;
                    case 3: OwnerStorage.Field(rw, ref Data.outTangent); break;
                    case 4: OwnerStorage.Enum(rw, ref Data.tangentMode); break;
                    default: rw.EndWrite(); break;
                }
            }
        }

        internal sealed class MorphTransitionRecord : StorageObject
        {
            internal MorphTransition Data;
            internal MorphTransitionRecord(MorphTransition value) { Data = value; }
            internal static MorphTransition CreateV1() => new MorphTransition
            {
                fromId = default,
                toId = default,
                duration = 1f,
                segments = new List<MorphSegment>(),
                anchors = new List<MorphAnchor>(),
                marcoAnchors = new(),
                nodes = new(),
                guides = new()
            };
            internal static readonly RecordSchema<MorphTransitionRecord> Schema = new RecordSchema<MorphTransitionRecord>(
                "whimtex.morph-transition", _ => new MorphTransitionRecord(CreateV1()), StorageSequences.Layouts(new[] {
                    new FieldKey(0,"fromId"),
                    new FieldKey(1,"toId"),
                    new FieldKey(2,"duration"),
                    new FieldKey(3,"segments"),
                    new FieldKey(4,"anchors"),
                    new FieldKey(5,"marcoAnchors"),
                    new FieldKey(6,"nodes"),
                    new FieldKey(7,"guides") }, (3, 8, "segmentChunks"), (4, 9, "anchorChunks"), (6, 10, "nodeChunks"), (7, 11, "guideChunks")), versionKey: "recordVersion", canWrite: (in MorphTransitionRecord value, int version) => version >= 2 || StorageSequences.Fits(value.Data.segments) && StorageSequences.Fits(value.Data.anchors) && StorageSequences.Fits(value.Data.nodes) && StorageSequences.Fits(value.Data.guides));
            internal static readonly TransferItem<MorphTransition> Item = TransferValue;
            internal static void TransferValue(ReadWriter rw, ref MorphTransition value)
            {
                var record = rw.IsReading ? null : value == null ? null : new MorphTransitionRecord(value);
                rw.Field(ref record, Schema);
                if (rw.IsReading) value = record?.Data;
            }
            public override void Transfer(ReadWriter rw)
            {
                while (rw.Next()) switch (rw.FieldID)
                {
                    case 0: rw.Field(ref Data.fromId); break;
                    case 1: rw.Field(ref Data.toId); break;
                    case 2: OwnerStorage.Field(rw, ref Data.duration); break;
                    case 3: if (rw.Version == 1) LayerDataStorage.List(rw, ref Data.segments, LayerDataStorage.MorphSegmentRecord.Item); break;
                    case 4: if (rw.Version == 1) LayerDataStorage.List(rw, ref Data.anchors, LayerDataStorage.MorphAnchorRecord.Item); break;
                    case 5: LayerDataStorage.List(rw, ref Data.marcoAnchors, LayerDataStorage.MorphAnchorRecord.Item); break;
                    case 6: if (rw.Version == 1) LayerDataStorage.List(rw, ref Data.nodes, LayerDataStorage.MorphGuideNodeRecord.Item); break;
                    case 7: if (rw.Version == 1) LayerDataStorage.List(rw, ref Data.guides, LayerDataStorage.MorphGuidePathRecord.Item); break;
                    case 8: if (rw.Version >= 2) StorageSequences.List(rw, ref Data.segments, LayerDataStorage.MorphSegmentRecord.Item); else rw.EndWrite(); break;
                    case 9: if (rw.Version >= 2) StorageSequences.List(rw, ref Data.anchors, LayerDataStorage.MorphAnchorRecord.Item); else rw.EndWrite(); break;
                    case 10: if (rw.Version >= 2) StorageSequences.List(rw, ref Data.nodes, LayerDataStorage.MorphGuideNodeRecord.Item); else rw.EndWrite(); break;
                    case 11: if (rw.Version >= 2) StorageSequences.List(rw, ref Data.guides, LayerDataStorage.MorphGuidePathRecord.Item); else rw.EndWrite(); break;
                    default: rw.EndWrite(); break;
                }
            }
        }

        internal sealed class MorphSegmentRecord : StorageObject
        {
            internal MorphSegment Data;
            internal MorphSegmentRecord(MorphSegment value) { Data = value; }
            internal static MorphSegment CreateV1() => new MorphSegment
            {
                fromStart = default,
                fromEnd = default,
                toStart = default,
                toEnd = default,
                radius = default,
                correction = default,
                boundary = default,
                foreground = default,
                startNode = default,
                endNode = default,
                bezier = default,
                fromOut = default,
                fromIn = default,
                toOut = default,
                toIn = default,
                marks = new()
            };
            internal static readonly RecordSchema<MorphSegmentRecord> Schema = new RecordSchema<MorphSegmentRecord>(
                "whimtex.morph-segment", _ => new MorphSegmentRecord(CreateV1()), StorageSequences.Layouts(new[] {
                    new FieldKey(0,"fromStart"),
                    new FieldKey(1,"fromEnd"),
                    new FieldKey(2,"toStart"),
                    new FieldKey(3,"toEnd"),
                    new FieldKey(4,"radius"),
                    new FieldKey(5,"correction"),
                    new FieldKey(6,"boundary"),
                    new FieldKey(7,"foreground"),
                    new FieldKey(8,"startNode"),
                    new FieldKey(9,"endNode"),
                    new FieldKey(10,"bezier"),
                    new FieldKey(11,"fromOut"),
                    new FieldKey(12,"fromIn"),
                    new FieldKey(13,"toOut"),
                    new FieldKey(14,"toIn"),
                    new FieldKey(15,"marks") }, (15, 16, "markChunks")), versionKey: "recordVersion", canWrite: (in MorphSegmentRecord value, int version) => version >= 2 || StorageSequences.Fits(value.Data.marks));
            internal static readonly TransferItem<MorphSegment> Item = TransferValue;
            internal static void TransferValue(ReadWriter rw, ref MorphSegment value)
            {
                var record = rw.IsReading ? null : value == null ? null : new MorphSegmentRecord(value);
                rw.Field(ref record, Schema);
                if (rw.IsReading) value = record?.Data;
            }
            public override void Transfer(ReadWriter rw)
            {
                while (rw.Next()) switch (rw.FieldID)
                {
                    case 0: OwnerStorage.Field(rw, ref Data.fromStart); break;
                    case 1: OwnerStorage.Field(rw, ref Data.fromEnd); break;
                    case 2: OwnerStorage.Field(rw, ref Data.toStart); break;
                    case 3: OwnerStorage.Field(rw, ref Data.toEnd); break;
                    case 4: OwnerStorage.Field(rw, ref Data.radius); break;
                    case 5: LayerDataStorage.MorphGuideCorrectionRecord.TransferValue(rw, ref Data.correction); break;
                    case 6: rw.Field(ref Data.boundary); break;
                    case 7: rw.Field(ref Data.foreground); break;
                    case 8: rw.Field(ref Data.startNode); break;
                    case 9: rw.Field(ref Data.endNode); break;
                    case 10: rw.Field(ref Data.bezier); break;
                    case 11: OwnerStorage.Field(rw, ref Data.fromOut); break;
                    case 12: OwnerStorage.Field(rw, ref Data.fromIn); break;
                    case 13: OwnerStorage.Field(rw, ref Data.toOut); break;
                    case 14: OwnerStorage.Field(rw, ref Data.toIn); break;
                    case 15: if (rw.Version == 1) LayerDataStorage.List(rw, ref Data.marks, LayerDataStorage.Vector2Item); break;
                    case 16: if (rw.Version >= 2) StorageSequences.List(rw, ref Data.marks, LayerDataStorage.Vector2Item); else rw.EndWrite(); break;
                    default: rw.EndWrite(); break;
                }
            }
        }

        internal sealed class MorphAnchorRecord : StorageObject
        {
            internal MorphAnchor Data;
            internal MorphAnchorRecord(MorphAnchor value) { Data = value; }
            internal static MorphAnchor CreateV1() => new MorphAnchor
            {
                from = default,
                to = default,
                radius = default,
                correction = default
            };
            internal static readonly RecordSchema<MorphAnchorRecord> Schema = new RecordSchema<MorphAnchorRecord>(
                "whimtex.morph-anchor", _ => new MorphAnchorRecord(CreateV1()), new[] { new RecordLayout(1,1,
                    new FieldKey(0,"from"),
                    new FieldKey(1,"to"),
                    new FieldKey(2,"radius"),
                    new FieldKey(3,"correction")) }, versionKey: "recordVersion");
            internal static readonly TransferItem<MorphAnchor> Item = TransferValue;
            internal static void TransferValue(ReadWriter rw, ref MorphAnchor value)
            {
                var record = rw.IsReading ? null : value == null ? null : new MorphAnchorRecord(value);
                rw.Field(ref record, Schema);
                if (rw.IsReading) value = record?.Data;
            }
            public override void Transfer(ReadWriter rw)
            {
                while (rw.Next()) switch (rw.FieldID)
                {
                    case 0: OwnerStorage.Field(rw, ref Data.from); break;
                    case 1: OwnerStorage.Field(rw, ref Data.to); break;
                    case 2: OwnerStorage.Field(rw, ref Data.radius); break;
                    case 3: LayerDataStorage.MorphGuideCorrectionRecord.TransferValue(rw, ref Data.correction); break;
                    default: rw.EndWrite(); break;
                }
            }
        }

        internal sealed class MorphGuideCorrectionRecord : StorageObject
        {
            internal MorphGuideCorrection Data;
            internal MorphGuideCorrectionRecord(MorphGuideCorrection value) { Data = value; }
            internal static MorphGuideCorrection CreateV1() => new MorphGuideCorrection
            {
                mode = default,
                width = default,
                feather = default,
                strength = default
            };
            internal static readonly RecordSchema<MorphGuideCorrectionRecord> Schema = new RecordSchema<MorphGuideCorrectionRecord>(
                "whimtex.morph-correction", _ => new MorphGuideCorrectionRecord(CreateV1()), new[] { new RecordLayout(1,1,
                    new FieldKey(0,"mode"),
                    new FieldKey(1,"width"),
                    new FieldKey(2,"feather"),
                    new FieldKey(3,"strength")) }, versionKey: "recordVersion");
            internal static readonly TransferItem<MorphGuideCorrection> Item = TransferValue;
            internal static void TransferValue(ReadWriter rw, ref MorphGuideCorrection value)
            {
                var record = rw.IsReading ? null : new MorphGuideCorrectionRecord(value);
                rw.Field(ref record, Schema);
                if (record == null) throw new WhimTexDocumentException("A stored value cannot be null.");
                if (rw.IsReading) value = record.Data;
            }
            public override void Transfer(ReadWriter rw)
            {
                while (rw.Next()) switch (rw.FieldID)
                {
                    case 0: OwnerStorage.Enum(rw, ref Data.mode); break;
                    case 1: OwnerStorage.Field(rw, ref Data.width); break;
                    case 2: OwnerStorage.Field(rw, ref Data.feather); break;
                    case 3: OwnerStorage.Field(rw, ref Data.strength); break;
                    default: rw.EndWrite(); break;
                }
            }
        }

        internal sealed class MorphGuideNodeRecord : StorageObject
        {
            internal MorphGuideNode Data;
            internal MorphGuideNodeRecord(MorphGuideNode value) { Data = value; }
            internal static MorphGuideNode CreateV1() => new MorphGuideNode
            {
                from = default,
                to = default,
                smooth = default
            };
            internal static readonly RecordSchema<MorphGuideNodeRecord> Schema = new RecordSchema<MorphGuideNodeRecord>(
                "whimtex.morph-node", _ => new MorphGuideNodeRecord(CreateV1()), new[] { new RecordLayout(1,1,
                    new FieldKey(0,"from"),
                    new FieldKey(1,"to"),
                    new FieldKey(2,"smooth")) }, versionKey: "recordVersion");
            internal static readonly TransferItem<MorphGuideNode> Item = TransferValue;
            internal static void TransferValue(ReadWriter rw, ref MorphGuideNode value)
            {
                var record = rw.IsReading ? null : value == null ? null : new MorphGuideNodeRecord(value);
                rw.Field(ref record, Schema);
                if (rw.IsReading) value = record?.Data;
            }
            public override void Transfer(ReadWriter rw)
            {
                while (rw.Next()) switch (rw.FieldID)
                {
                    case 0: OwnerStorage.Field(rw, ref Data.from); break;
                    case 1: OwnerStorage.Field(rw, ref Data.to); break;
                    case 2: rw.Field(ref Data.smooth); break;
                    default: rw.EndWrite(); break;
                }
            }
        }

        internal sealed class MorphGuidePathRecord : StorageObject
        {
            internal MorphGuidePath Data;
            internal MorphGuidePathRecord(MorphGuidePath value) { Data = value; }
            internal static MorphGuidePath CreateV1() => new MorphGuidePath
            {
                from = new(),
                to = new(),
                closed = default,
                boundary = default,
                foreground = default,
                radius = default,
                correction = default,
                marks = new()
            };
            internal static readonly RecordSchema<MorphGuidePathRecord> Schema = new RecordSchema<MorphGuidePathRecord>(
                "whimtex.morph-path", _ => new MorphGuidePathRecord(CreateV1()), StorageSequences.Layouts(new[] {
                    new FieldKey(0,"from"),
                    new FieldKey(1,"to"),
                    new FieldKey(2,"closed"),
                    new FieldKey(3,"boundary"),
                    new FieldKey(4,"foreground"),
                    new FieldKey(5,"radius"),
                    new FieldKey(6,"correction"),
                    new FieldKey(7,"marks") }, (0, 8, "fromChunks"), (1, 9, "toChunks"), (7, 10, "markChunks")), versionKey: "recordVersion", canWrite: (in MorphGuidePathRecord value, int version) => version >= 2 || StorageSequences.Fits(value.Data.from) && StorageSequences.Fits(value.Data.to) && StorageSequences.Fits(value.Data.marks));
            internal static readonly TransferItem<MorphGuidePath> Item = TransferValue;
            internal static void TransferValue(ReadWriter rw, ref MorphGuidePath value)
            {
                var record = rw.IsReading ? null : value == null ? null : new MorphGuidePathRecord(value);
                rw.Field(ref record, Schema);
                if (rw.IsReading) value = record?.Data;
            }
            public override void Transfer(ReadWriter rw)
            {
                while (rw.Next()) switch (rw.FieldID)
                {
                    case 0: if (rw.Version == 1) LayerDataStorage.List(rw, ref Data.from, LayerDataStorage.MorphPathKnotRecord.Item); break;
                    case 1: if (rw.Version == 1) LayerDataStorage.List(rw, ref Data.to, LayerDataStorage.MorphPathKnotRecord.Item); break;
                    case 2: rw.Field(ref Data.closed); break;
                    case 3: rw.Field(ref Data.boundary); break;
                    case 4: rw.Field(ref Data.foreground); break;
                    case 5: OwnerStorage.Field(rw, ref Data.radius); break;
                    case 6: LayerDataStorage.MorphGuideCorrectionRecord.TransferValue(rw, ref Data.correction); break;
                    case 7: if (rw.Version == 1) LayerDataStorage.List(rw, ref Data.marks, LayerDataStorage.Vector2Item); break;
                    case 8: if (rw.Version >= 2) StorageSequences.List(rw, ref Data.from, LayerDataStorage.MorphPathKnotRecord.Item); else rw.EndWrite(); break;
                    case 9: if (rw.Version >= 2) StorageSequences.List(rw, ref Data.to, LayerDataStorage.MorphPathKnotRecord.Item); else rw.EndWrite(); break;
                    case 10: if (rw.Version >= 2) StorageSequences.List(rw, ref Data.marks, LayerDataStorage.Vector2Item); else rw.EndWrite(); break;
                    default: rw.EndWrite(); break;
                }
            }
        }

        internal sealed class MorphPathKnotRecord : StorageObject
        {
            internal MorphPathKnot Data;
            internal MorphPathKnotRecord(MorphPathKnot value) { Data = value; }
            internal static MorphPathKnot CreateV1() => new MorphPathKnot
            {
                position = default,
                inTangent = default,
                outTangent = default,
                smooth = default
            };
            internal static readonly RecordSchema<MorphPathKnotRecord> Schema = new RecordSchema<MorphPathKnotRecord>(
                "whimtex.morph-knot", _ => new MorphPathKnotRecord(CreateV1()), new[] { new RecordLayout(1,1,
                    new FieldKey(0,"position"),
                    new FieldKey(1,"inTangent"),
                    new FieldKey(2,"outTangent"),
                    new FieldKey(3,"smooth")) }, versionKey: "recordVersion");
            internal static readonly TransferItem<MorphPathKnot> Item = TransferValue;
            internal static void TransferValue(ReadWriter rw, ref MorphPathKnot value)
            {
                var record = rw.IsReading ? null : value == null ? null : new MorphPathKnotRecord(value);
                rw.Field(ref record, Schema);
                if (rw.IsReading) value = record?.Data;
            }
            public override void Transfer(ReadWriter rw)
            {
                while (rw.Next()) switch (rw.FieldID)
                {
                    case 0: OwnerStorage.Field(rw, ref Data.position); break;
                    case 1: OwnerStorage.Field(rw, ref Data.inTangent); break;
                    case 2: OwnerStorage.Field(rw, ref Data.outTangent); break;
                    case 3: rw.Field(ref Data.smooth); break;
                    default: rw.EndWrite(); break;
                }
            }
        }
    }
}
