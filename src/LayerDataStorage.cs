using StorageApi = DCFApixels.WhimTex.Storage.Storage;
using System;
using System.Collections.Generic;
using DCFApixels.WhimTex.Storage;
using UnityEngine;

namespace DCFApixels.WhimTex
{
    internal static class LayerDataStorage
    {
        internal static void List<T>(ReadWriter rw, ref List<T> values, TransferItem<T> item, string name = null)
        {
            if (name != null && rw.PrepareCustomField(name)) return;
            T[] array = rw.IsReading ? null : values?.ToArray();
            rw.Items(ref array, item);
            if (rw.IsReading) values = array == null ? null : new List<T>(array);
        }
        internal static void Target(ReadWriter rw, TargetedLayerBehaviour value, string name = null)
        {
            if (name != null && rw.PrepareCustomField(name)) return;
            string id=value.TargetLayerId; rw.Value(ref id);
            if (rw.IsReading) value.TargetLayerId=id;
        }
        internal static WhimTexGradient GradientDefaultV1() => WhimTexGradient.StorageRecord.CreateWhiteToBlackV1();
        internal static readonly TransferItem<float> floatItem = (ReadWriter rw, ref float value) => OwnerStorage.Field(rw, ref value);
        internal static readonly TransferItem<Vector2> Vector2Item = (ReadWriter rw, ref Vector2 value) => OwnerStorage.Field(rw, ref value);
        internal static readonly TransferItem<Vector3> Vector3Item = (ReadWriter rw, ref Vector3 value) => OwnerStorage.Field(rw, ref value);
        internal static readonly TransferItem<Color> ColorItem = (ReadWriter rw, ref Color value) => OwnerStorage.Field(rw, ref value);
        internal static readonly TransferItem<MeshGradientNodeMode> MeshGradientNodeModeItem = (ReadWriter rw, ref MeshGradientNodeMode value) => OwnerStorage.Enum(rw, ref value);

        internal sealed class FreeformGradientPointRecord : ITransferable, IStorageExtensible
        {
            public ExtensionData Extensions { get; set; }
            internal FreeformGradientPoint Data;
            internal FreeformGradientPointRecord(FreeformGradientPoint value) { Data = value; }
            internal static FreeformGradientPoint CreateV1() => new FreeformGradientPoint
            {
                position = default,
                color = default,
                influence = default
            };
            internal static readonly TransferItem<FreeformGradientPoint> Item = (ReadWriter rw, ref FreeformGradientPoint value) => TransferValue(rw, ref value);
            internal static void TransferValue(ReadWriter rw, ref FreeformGradientPoint value, string name = null)
            {
                if (name != null && rw.PrepareCustomField(name)) return;
                var record = rw.IsReading ? null : new FreeformGradientPointRecord(value);
                rw.Value(ref record, Schema);
                if (record == null) throw new WhimTexDocumentException("A stored value cannot be null.");
                if (rw.IsReading) value = record.Data;
            }
            public void Transfer(ReadWriter rw)
            {
                rw.Record("whimtex.freeform-point", "recordVersion");
                rw.DefineVersion(1, 1);
                while (rw.Next()) switch (rw.FieldID)
                {
                    case 0: OwnerStorage.Field(rw, ref Data.position, "position"); break;
                    case 1: OwnerStorage.Field(rw, ref Data.color, "color"); break;
                    case 2: OwnerStorage.Field(rw, ref Data.influence, "influence"); break;
                    default: rw.EndWrite(); break;
                }
            }
            internal static readonly RecordSchema<FreeformGradientPointRecord> Schema =
                StorageApi.CreateSchema<FreeformGradientPointRecord>(_ => new FreeformGradientPointRecord(CreateV1()));
        }

        internal sealed class FreeformGradientRecord : ITransferable, IStorageExtensible
        {
            public ExtensionData Extensions { get; set; }
            internal FreeformGradient Data;
            internal FreeformGradientRecord(FreeformGradient value) { Data = value; }
            internal static FreeformGradient CreateV1() => new FreeformGradient
            {
                colorMode = WhimTexGradientColorMode.Perceptual,
                points = new List<FreeformGradientPoint> { new FreeformGradientPoint(new Vector2(.25f,.3f),new Color(.95f,.35f,.2f),.35f), new FreeformGradientPoint(new Vector2(.75f,.3f),new Color(.2f,.5f,.95f),.35f), new FreeformGradientPoint(new Vector2(.5f,.75f),new Color(.7f,.25f,.85f),.35f) }
            };
            internal static readonly TransferItem<FreeformGradient> Item = (ReadWriter rw, ref FreeformGradient value) => TransferValue(rw, ref value);
            internal static void TransferValue(ReadWriter rw, ref FreeformGradient value, string name = null)
            {
                if (name != null && rw.PrepareCustomField(name)) return;
                var record = rw.IsReading ? null : value == null ? null : new FreeformGradientRecord(value);
                rw.Value(ref record, Schema);
                if (rw.IsReading) value = record?.Data;
            }
            public void Transfer(ReadWriter rw)
            {
                rw.Record("whimtex.freeform-gradient", "recordVersion");
                rw.DefineVersion(1, 1);
                while (rw.Next()) switch (rw.FieldID)
                {
                    case 0: OwnerStorage.Enum(rw, ref Data.colorMode, "colorMode"); break;
                    case 1: LayerDataStorage.List(rw, ref Data.points, LayerDataStorage.FreeformGradientPointRecord.Item, "points"); break;
                    default: rw.EndWrite(); break;
                }
                if (rw.IsPreparing) return;
                if (rw.IsReading) Data.Validate();
            }
            internal static readonly RecordSchema<FreeformGradientRecord> Schema =
                StorageApi.CreateSchema<FreeformGradientRecord>(_ => new FreeformGradientRecord(CreateV1()));
        }

        internal sealed class MeshGradientRecord : ITransferable, IStorageExtensible
        {
            public ExtensionData Extensions { get; set; }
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
            internal static readonly TransferItem<MeshGradient> Item = (ReadWriter rw, ref MeshGradient value) => TransferValue(rw, ref value);
            internal static void TransferValue(ReadWriter rw, ref MeshGradient value, string name = null)
            {
                if (name != null && rw.PrepareCustomField(name)) return;
                var record = rw.IsReading ? null : value == null ? null : new MeshGradientRecord(value);
                rw.Value(ref record, Schema);
                if (rw.IsReading) value = record?.Data;
            }
            public void Transfer(ReadWriter rw)
            {
                rw.Record("whimtex.mesh-gradient", "recordVersion");
                rw.DefineVersion(1, 1);
                while (rw.Next()) switch (rw.FieldID)
                {
                    case 0: rw.Field(ref Data.columns, "columns"); break;
                    case 1: rw.Field(ref Data.rows, "rows"); break;
                    case 2: OwnerStorage.Enum(rw, ref Data.colorMode, "colorMode"); break;
                    case 3: rw.Items(ref Data.positions, "positions", LayerDataStorage.Vector2Item); break;
                    case 4: rw.Items(ref Data.colors, "colors", LayerDataStorage.ColorItem); break;
                    case 5: rw.Items(ref Data.hueChroma, "hueChroma", LayerDataStorage.floatItem); break;
                    case 6: rw.Items(ref Data.nodeModes, "nodeModes", LayerDataStorage.MeshGradientNodeModeItem); break;
                    case 7: rw.Items(ref Data.patchPriorities, "patchPriorities", LayerDataStorage.Vector3Item); break;
                    default: rw.EndWrite(); break;
                }
                if (rw.IsPreparing) return;
                Data.Validate();
            }
            internal static readonly RecordSchema<MeshGradientRecord> Schema =
                StorageApi.CreateSchema<MeshGradientRecord>(_ => new MeshGradientRecord(CreateV1()));
        }

        internal sealed class ShapeCornerRecord : ITransferable, IStorageExtensible
        {
            public ExtensionData Extensions { get; set; }
            internal ShapeLayerBehaviour.Corner Data;
            internal ShapeCornerRecord(ShapeLayerBehaviour.Corner value) { Data = value; }
            internal static ShapeLayerBehaviour.Corner CreateV1() => new ShapeLayerBehaviour.Corner
            {
                style = ShapeLayerBehaviour.CornerStyle.Round,
                amount = 0
            };
            internal static readonly TransferItem<ShapeLayerBehaviour.Corner> Item = (ReadWriter rw, ref ShapeLayerBehaviour.Corner value) => TransferValue(rw, ref value);
            internal static void TransferValue(ReadWriter rw, ref ShapeLayerBehaviour.Corner value, string name = null)
            {
                if (name != null && rw.PrepareCustomField(name)) return;
                var record = rw.IsReading ? null : new ShapeCornerRecord(value);
                rw.Value(ref record, Schema);
                if (record == null) throw new WhimTexDocumentException("A stored value cannot be null.");
                if (rw.IsReading) value = record.Data;
            }
            public void Transfer(ReadWriter rw)
            {
                rw.Record("whimtex.shape-corner", "recordVersion");
                rw.DefineVersion(1, 1);
                while (rw.Next()) switch (rw.FieldID)
                {
                    case 0: OwnerStorage.Enum(rw, ref Data.style, "style"); break;
                    case 1: OwnerStorage.Field(rw, ref Data.amount, "amount"); break;
                    default: rw.EndWrite(); break;
                }
                if (rw.IsPreparing) return;
                if (rw.IsReading && (Data.amount < 0 || Data.amount > 1))
                    throw new WhimTexDocumentException("Corner amount must be between 0 and 1.");
            }
            internal static readonly RecordSchema<ShapeCornerRecord> Schema =
                StorageApi.CreateSchema<ShapeCornerRecord>(_ => new ShapeCornerRecord(CreateV1()));
        }

        internal sealed class VectorShapeRecord : ITransferable, IStorageExtensible
        {
            public ExtensionData Extensions { get; set; }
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
            internal static readonly TransferItem<VectorShape> Item = (ReadWriter rw, ref VectorShape value) => TransferValue(rw, ref value);
            internal static void TransferValue(ReadWriter rw, ref VectorShape value, string name = null)
            {
                if (name != null && rw.PrepareCustomField(name)) return;
                var record = rw.IsReading ? null : value == null ? null : new VectorShapeRecord(value);
                rw.Value(ref record, Schema);
                if (rw.IsReading) value = record?.Data;
            }
            public void Transfer(ReadWriter rw)
            {
                rw.Record("whimtex.vector-style", "recordVersion");
                rw.DefineVersion(1, 1);
                while (rw.Next()) switch (rw.FieldID)
                {
                    case 0: rw.Field(ref Data.id, "id"); break;
                    case 1: rw.Field(ref Data.name, "name"); break;
                    case 2: rw.Field(ref Data.visible, "visible"); break;
                    case 3: LayerDataStorage.List(rw, ref Data.contours, LayerDataStorage.VectorContourRecord.Item, "contours"); break;
                    case 4: OwnerStorage.Enum(rw, ref Data.fillMode, "fillMode"); break;
                    case 5: OwnerStorage.Field(rw, ref Data.fillColor, "fillColor"); break;
                    case 6: WhimTexGradient.StorageRecord.TransferValue(rw, ref Data.gradient, "gradient"); break;
                    case 7: LayerDataStorage.FreeformGradientRecord.TransferValue(rw, ref Data.freeform, "freeform"); break;
                    case 8: OwnerStorage.Field(rw, ref Data.gradientStart, "gradientStart"); break;
                    case 9: OwnerStorage.Field(rw, ref Data.gradientEnd, "gradientEnd"); break;
                    case 10: OwnerStorage.Field(rw, ref Data.gradientRepetitions, "gradientRepetitions"); break;
                    case 11: OwnerStorage.Enum(rw, ref Data.fillRule, "fillRule"); break;
                    case 12: rw.Field(ref Data.stroke, "stroke"); break;
                    case 13: OwnerStorage.Field(rw, ref Data.strokeColor, "strokeColor"); break;
                    case 14: OwnerStorage.Enum(rw, ref Data.strokeMode, "strokeMode"); break;
                    case 15: WhimTexGradient.StorageRecord.TransferValue(rw, ref Data.strokeGradient, "strokeGradient"); break;
                    case 16: LayerDataStorage.FreeformGradientRecord.TransferValue(rw, ref Data.strokeFreeform, "strokeFreeform"); break;
                    case 17: OwnerStorage.Field(rw, ref Data.strokeGradientStart, "strokeGradientStart"); break;
                    case 18: OwnerStorage.Field(rw, ref Data.strokeGradientEnd, "strokeGradientEnd"); break;
                    case 19: OwnerStorage.Field(rw, ref Data.strokeGradientRepetitions, "strokeGradientRepetitions"); break;
                    case 20: OwnerStorage.Field(rw, ref Data.strokeWidth, "strokeWidth"); break;
                    case 21: OwnerStorage.Enum(rw, ref Data.strokePosition, "strokePosition"); break;
                    case 22: OwnerStorage.Enum(rw, ref Data.join, "join"); break;
                    case 23: OwnerStorage.Enum(rw, ref Data.cap, "cap"); break;
                    case 24: OwnerStorage.Field(rw, ref Data.miterLimit, "miterLimit"); break;
                    case 25: LayerDataStorage.List(rw, ref Data.dashPattern, LayerDataStorage.floatItem, "dashPattern"); break;
                    case 26: rw.Field(ref Data.dashPatternRelative, "dashPatternRelative"); break;
                    case 27: OwnerStorage.Field(rw, ref Data.dashOffset, "dashOffset"); break;
                    default: rw.EndWrite(); break;
                }
            }
            internal static readonly RecordSchema<VectorShapeRecord> Schema =
                StorageApi.CreateSchema<VectorShapeRecord>(_ => new VectorShapeRecord(CreateV1()));
        }

        internal sealed class VectorContourRecord : ITransferable, IStorageExtensible
        {
            public ExtensionData Extensions { get; set; }
            internal VectorContour Data;
            internal VectorContourRecord(VectorContour value) { Data = value; }
            internal static VectorContour CreateV1() => new VectorContour
            {
                id = Guid.NewGuid().ToString("N"),
                closed = true,
                points = new List<VectorPoint>()
            };
            internal static readonly TransferItem<VectorContour> Item = (ReadWriter rw, ref VectorContour value) => TransferValue(rw, ref value);
            internal static void TransferValue(ReadWriter rw, ref VectorContour value, string name = null)
            {
                if (name != null && rw.PrepareCustomField(name)) return;
                var record = rw.IsReading ? null : value == null ? null : new VectorContourRecord(value);
                rw.Value(ref record, Schema);
                if (rw.IsReading) value = record?.Data;
            }
            public void Transfer(ReadWriter rw)
            {
                rw.Record("whimtex.vector-contour", "recordVersion");
                rw.DefineVersion(1, 1);
                while (rw.Next()) switch (rw.FieldID)
                {
                    case 0: rw.Field(ref Data.id, "id"); break;
                    case 1: rw.Field(ref Data.closed, "closed"); break;
                    case 2: LayerDataStorage.List(rw, ref Data.points, LayerDataStorage.VectorPointRecord.Item, "points"); break;
                    default: rw.EndWrite(); break;
                }
            }
            internal static readonly RecordSchema<VectorContourRecord> Schema =
                StorageApi.CreateSchema<VectorContourRecord>(_ => new VectorContourRecord(CreateV1()));
        }

        internal sealed class VectorPointRecord : ITransferable, IStorageExtensible
        {
            public ExtensionData Extensions { get; set; }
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
            internal static readonly TransferItem<VectorPoint> Item = (ReadWriter rw, ref VectorPoint value) => TransferValue(rw, ref value);
            internal static void TransferValue(ReadWriter rw, ref VectorPoint value, string name = null)
            {
                if (name != null && rw.PrepareCustomField(name)) return;
                var record = rw.IsReading ? null : value == null ? null : new VectorPointRecord(value);
                rw.Value(ref record, Schema);
                if (rw.IsReading) value = record?.Data;
            }
            public void Transfer(ReadWriter rw)
            {
                rw.Record("whimtex.vector-point", "recordVersion");
                rw.DefineVersion(1, 1);
                while (rw.Next()) switch (rw.FieldID)
                {
                    case 0: rw.Field(ref Data.id, "id"); break;
                    case 1: OwnerStorage.Field(rw, ref Data.position, "position"); break;
                    case 2: OwnerStorage.Field(rw, ref Data.inTangent, "inTangent"); break;
                    case 3: OwnerStorage.Field(rw, ref Data.outTangent, "outTangent"); break;
                    case 4: OwnerStorage.Enum(rw, ref Data.tangentMode, "tangentMode"); break;
                    default: rw.EndWrite(); break;
                }
            }
            internal static readonly RecordSchema<VectorPointRecord> Schema =
                StorageApi.CreateSchema<VectorPointRecord>(_ => new VectorPointRecord(CreateV1()));
        }

        internal sealed class MorphTransitionRecord : ITransferable, IStorageExtensible
        {
            public ExtensionData Extensions { get; set; }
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
            internal static readonly TransferItem<MorphTransition> Item = (ReadWriter rw, ref MorphTransition value) => TransferValue(rw, ref value);
            internal static void TransferValue(ReadWriter rw, ref MorphTransition value, string name = null)
            {
                if (name != null && rw.PrepareCustomField(name)) return;
                var record = rw.IsReading ? null : value == null ? null : new MorphTransitionRecord(value);
                rw.Value(ref record, Schema);
                if (rw.IsReading) value = record?.Data;
            }
            public void Transfer(ReadWriter rw)
            {
                rw.Record("whimtex.morph-transition", "recordVersion");
                rw.DefineVersion(2, 2);
                while (rw.Next()) switch (rw.FieldID)
                {
                    case 0: rw.Field(ref Data.fromId, "fromId"); break;
                    case 1: rw.Field(ref Data.toId, "toId"); break;
                    case 2: OwnerStorage.Field(rw, ref Data.duration, "duration"); break;
                    case 3: break;
                    case 4: break;
                    case 5: LayerDataStorage.List(rw, ref Data.marcoAnchors, LayerDataStorage.MorphAnchorRecord.Item, "marcoAnchors"); break;
                    case 6: break;
                    case 7: break;
                    case 8: StorageSequences.List(rw, ref Data.segments, LayerDataStorage.MorphSegmentRecord.Item, "segmentChunks"); break;
                    case 9: StorageSequences.List(rw, ref Data.anchors, LayerDataStorage.MorphAnchorRecord.Item, "anchorChunks"); break;
                    case 10: StorageSequences.List(rw, ref Data.nodes, LayerDataStorage.MorphGuideNodeRecord.Item, "nodeChunks"); break;
                    case 11: StorageSequences.List(rw, ref Data.guides, LayerDataStorage.MorphGuidePathRecord.Item, "guideChunks"); break;
                    default: rw.EndWrite(); break;
                }
            }
            internal static readonly RecordSchema<MorphTransitionRecord> Schema =
                StorageApi.CreateSchema<MorphTransitionRecord>(_ => new MorphTransitionRecord(CreateV1()));
        }

        internal sealed class MorphSegmentRecord : ITransferable, IStorageExtensible
        {
            public ExtensionData Extensions { get; set; }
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
            internal static readonly TransferItem<MorphSegment> Item = (ReadWriter rw, ref MorphSegment value) => TransferValue(rw, ref value);
            internal static void TransferValue(ReadWriter rw, ref MorphSegment value, string name = null)
            {
                if (name != null && rw.PrepareCustomField(name)) return;
                var record = rw.IsReading ? null : value == null ? null : new MorphSegmentRecord(value);
                rw.Value(ref record, Schema);
                if (rw.IsReading) value = record?.Data;
            }
            public void Transfer(ReadWriter rw)
            {
                rw.Record("whimtex.morph-segment", "recordVersion");
                rw.DefineVersion(2, 2);
                while (rw.Next()) switch (rw.FieldID)
                {
                    case 0: OwnerStorage.Field(rw, ref Data.fromStart, "fromStart"); break;
                    case 1: OwnerStorage.Field(rw, ref Data.fromEnd, "fromEnd"); break;
                    case 2: OwnerStorage.Field(rw, ref Data.toStart, "toStart"); break;
                    case 3: OwnerStorage.Field(rw, ref Data.toEnd, "toEnd"); break;
                    case 4: OwnerStorage.Field(rw, ref Data.radius, "radius"); break;
                    case 5: LayerDataStorage.MorphGuideCorrectionRecord.TransferValue(rw, ref Data.correction, "correction"); break;
                    case 6: rw.Field(ref Data.boundary, "boundary"); break;
                    case 7: rw.Field(ref Data.foreground, "foreground"); break;
                    case 8: rw.Field(ref Data.startNode, "startNode"); break;
                    case 9: rw.Field(ref Data.endNode, "endNode"); break;
                    case 10: rw.Field(ref Data.bezier, "bezier"); break;
                    case 11: OwnerStorage.Field(rw, ref Data.fromOut, "fromOut"); break;
                    case 12: OwnerStorage.Field(rw, ref Data.fromIn, "fromIn"); break;
                    case 13: OwnerStorage.Field(rw, ref Data.toOut, "toOut"); break;
                    case 14: OwnerStorage.Field(rw, ref Data.toIn, "toIn"); break;
                    case 15: break;
                    case 16: StorageSequences.List(rw, ref Data.marks, LayerDataStorage.Vector2Item, "markChunks"); break;
                    default: rw.EndWrite(); break;
                }
            }
            internal static readonly RecordSchema<MorphSegmentRecord> Schema =
                StorageApi.CreateSchema<MorphSegmentRecord>(_ => new MorphSegmentRecord(CreateV1()));
        }

        internal sealed class MorphAnchorRecord : ITransferable, IStorageExtensible
        {
            public ExtensionData Extensions { get; set; }
            internal MorphAnchor Data;
            internal MorphAnchorRecord(MorphAnchor value) { Data = value; }
            internal static MorphAnchor CreateV1() => new MorphAnchor
            {
                from = default,
                to = default,
                radius = default,
                correction = default
            };
            internal static readonly TransferItem<MorphAnchor> Item = (ReadWriter rw, ref MorphAnchor value) => TransferValue(rw, ref value);
            internal static void TransferValue(ReadWriter rw, ref MorphAnchor value, string name = null)
            {
                if (name != null && rw.PrepareCustomField(name)) return;
                var record = rw.IsReading ? null : value == null ? null : new MorphAnchorRecord(value);
                rw.Value(ref record, Schema);
                if (rw.IsReading) value = record?.Data;
            }
            public void Transfer(ReadWriter rw)
            {
                rw.Record("whimtex.morph-anchor", "recordVersion");
                rw.DefineVersion(1, 1);
                while (rw.Next()) switch (rw.FieldID)
                {
                    case 0: OwnerStorage.Field(rw, ref Data.from, "from"); break;
                    case 1: OwnerStorage.Field(rw, ref Data.to, "to"); break;
                    case 2: OwnerStorage.Field(rw, ref Data.radius, "radius"); break;
                    case 3: LayerDataStorage.MorphGuideCorrectionRecord.TransferValue(rw, ref Data.correction, "correction"); break;
                    default: rw.EndWrite(); break;
                }
            }
            internal static readonly RecordSchema<MorphAnchorRecord> Schema =
                StorageApi.CreateSchema<MorphAnchorRecord>(_ => new MorphAnchorRecord(CreateV1()));
        }

        internal sealed class MorphGuideCorrectionRecord : ITransferable, IStorageExtensible
        {
            public ExtensionData Extensions { get; set; }
            internal MorphGuideCorrection Data;
            internal MorphGuideCorrectionRecord(MorphGuideCorrection value) { Data = value; }
            internal static MorphGuideCorrection CreateV1() => new MorphGuideCorrection
            {
                mode = default,
                width = default,
                feather = default,
                strength = default
            };
            internal static readonly TransferItem<MorphGuideCorrection> Item = (ReadWriter rw, ref MorphGuideCorrection value) => TransferValue(rw, ref value);
            internal static void TransferValue(ReadWriter rw, ref MorphGuideCorrection value, string name = null)
            {
                if (name != null && rw.PrepareCustomField(name)) return;
                var record = rw.IsReading ? null : new MorphGuideCorrectionRecord(value);
                rw.Value(ref record, Schema);
                if (record == null) throw new WhimTexDocumentException("A stored value cannot be null.");
                if (rw.IsReading) value = record.Data;
            }
            public void Transfer(ReadWriter rw)
            {
                rw.Record("whimtex.morph-correction", "recordVersion");
                rw.DefineVersion(1, 1);
                while (rw.Next()) switch (rw.FieldID)
                {
                    case 0: OwnerStorage.Enum(rw, ref Data.mode, "mode"); break;
                    case 1: OwnerStorage.Field(rw, ref Data.width, "width"); break;
                    case 2: OwnerStorage.Field(rw, ref Data.feather, "feather"); break;
                    case 3: OwnerStorage.Field(rw, ref Data.strength, "strength"); break;
                    default: rw.EndWrite(); break;
                }
            }
            internal static readonly RecordSchema<MorphGuideCorrectionRecord> Schema =
                StorageApi.CreateSchema<MorphGuideCorrectionRecord>(_ => new MorphGuideCorrectionRecord(CreateV1()));
        }

        internal sealed class MorphGuideNodeRecord : ITransferable, IStorageExtensible
        {
            public ExtensionData Extensions { get; set; }
            internal MorphGuideNode Data;
            internal MorphGuideNodeRecord(MorphGuideNode value) { Data = value; }
            internal static MorphGuideNode CreateV1() => new MorphGuideNode
            {
                from = default,
                to = default,
                smooth = default
            };
            internal static readonly TransferItem<MorphGuideNode> Item = (ReadWriter rw, ref MorphGuideNode value) => TransferValue(rw, ref value);
            internal static void TransferValue(ReadWriter rw, ref MorphGuideNode value, string name = null)
            {
                if (name != null && rw.PrepareCustomField(name)) return;
                var record = rw.IsReading ? null : value == null ? null : new MorphGuideNodeRecord(value);
                rw.Value(ref record, Schema);
                if (rw.IsReading) value = record?.Data;
            }
            public void Transfer(ReadWriter rw)
            {
                rw.Record("whimtex.morph-node", "recordVersion");
                rw.DefineVersion(1, 1);
                while (rw.Next()) switch (rw.FieldID)
                {
                    case 0: OwnerStorage.Field(rw, ref Data.from, "from"); break;
                    case 1: OwnerStorage.Field(rw, ref Data.to, "to"); break;
                    case 2: rw.Field(ref Data.smooth, "smooth"); break;
                    default: rw.EndWrite(); break;
                }
            }
            internal static readonly RecordSchema<MorphGuideNodeRecord> Schema =
                StorageApi.CreateSchema<MorphGuideNodeRecord>(_ => new MorphGuideNodeRecord(CreateV1()));
        }

        internal sealed class MorphGuidePathRecord : ITransferable, IStorageExtensible
        {
            public ExtensionData Extensions { get; set; }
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
            internal static readonly TransferItem<MorphGuidePath> Item = (ReadWriter rw, ref MorphGuidePath value) => TransferValue(rw, ref value);
            internal static void TransferValue(ReadWriter rw, ref MorphGuidePath value, string name = null)
            {
                if (name != null && rw.PrepareCustomField(name)) return;
                var record = rw.IsReading ? null : value == null ? null : new MorphGuidePathRecord(value);
                rw.Value(ref record, Schema);
                if (rw.IsReading) value = record?.Data;
            }
            public void Transfer(ReadWriter rw)
            {
                rw.Record("whimtex.morph-path", "recordVersion");
                rw.DefineVersion(2, 2);
                while (rw.Next()) switch (rw.FieldID)
                {
                    case 0: break;
                    case 1: break;
                    case 2: rw.Field(ref Data.closed, "closed"); break;
                    case 3: rw.Field(ref Data.boundary, "boundary"); break;
                    case 4: rw.Field(ref Data.foreground, "foreground"); break;
                    case 5: OwnerStorage.Field(rw, ref Data.radius, "radius"); break;
                    case 6: LayerDataStorage.MorphGuideCorrectionRecord.TransferValue(rw, ref Data.correction, "correction"); break;
                    case 7: break;
                    case 8: StorageSequences.List(rw, ref Data.from, LayerDataStorage.MorphPathKnotRecord.Item, "fromChunks"); break;
                    case 9: StorageSequences.List(rw, ref Data.to, LayerDataStorage.MorphPathKnotRecord.Item, "toChunks"); break;
                    case 10: StorageSequences.List(rw, ref Data.marks, LayerDataStorage.Vector2Item, "markChunks"); break;
                    default: rw.EndWrite(); break;
                }
            }
            internal static readonly RecordSchema<MorphGuidePathRecord> Schema =
                StorageApi.CreateSchema<MorphGuidePathRecord>(_ => new MorphGuidePathRecord(CreateV1()));
        }

        internal sealed class MorphPathKnotRecord : ITransferable, IStorageExtensible
        {
            public ExtensionData Extensions { get; set; }
            internal MorphPathKnot Data;
            internal MorphPathKnotRecord(MorphPathKnot value) { Data = value; }
            internal static MorphPathKnot CreateV1() => new MorphPathKnot
            {
                position = default,
                inTangent = default,
                outTangent = default,
                smooth = default
            };
            internal static readonly TransferItem<MorphPathKnot> Item = (ReadWriter rw, ref MorphPathKnot value) => TransferValue(rw, ref value);
            internal static void TransferValue(ReadWriter rw, ref MorphPathKnot value, string name = null)
            {
                if (name != null && rw.PrepareCustomField(name)) return;
                var record = rw.IsReading ? null : value == null ? null : new MorphPathKnotRecord(value);
                rw.Value(ref record, Schema);
                if (rw.IsReading) value = record?.Data;
            }
            public void Transfer(ReadWriter rw)
            {
                rw.Record("whimtex.morph-knot", "recordVersion");
                rw.DefineVersion(1, 1);
                while (rw.Next()) switch (rw.FieldID)
                {
                    case 0: OwnerStorage.Field(rw, ref Data.position, "position"); break;
                    case 1: OwnerStorage.Field(rw, ref Data.inTangent, "inTangent"); break;
                    case 2: OwnerStorage.Field(rw, ref Data.outTangent, "outTangent"); break;
                    case 3: rw.Field(ref Data.smooth, "smooth"); break;
                    default: rw.EndWrite(); break;
                }
            }
            internal static readonly RecordSchema<MorphPathKnotRecord> Schema =
                StorageApi.CreateSchema<MorphPathKnotRecord>(_ => new MorphPathKnotRecord(CreateV1()));
        }
    }
}
