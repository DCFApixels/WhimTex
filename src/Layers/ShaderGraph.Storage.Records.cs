using System;
using System.Collections.Generic;
using DCFApixels.WhimTex.Storage;
using UnityEngine;

namespace DCFApixels.WhimTex
{
    // Explicit current layouts. Never infer FieldIDs or defaults from runtime reflection.
    internal static partial class ShaderGraphStorage
    {
        internal sealed class GraphRecord : StorageObject
        {
            internal ShaderGraph Value;
            internal GraphRecord(ShaderGraph value) { Value = value; }
            static ShaderGraph CreateV1() => new ShaderGraph
            {
                version = 1,
                parameters = default,
                parameterLayout = default,
                nodes = default,
                edges = default,
                functions = default,
                sources = default,
                notes = default,
                groups = default,
                subGraphs = default
            };
            internal ShaderParameter.StorageRecord[] parametersRecords = Array.Empty<ShaderParameter.StorageRecord>();
            internal LayoutRecord[] parameterLayoutRecords = Array.Empty<LayoutRecord>();
            internal NodeRecord[] nodesRecords = Array.Empty<NodeRecord>();
            internal EdgeRecord[] edgesRecords = Array.Empty<EdgeRecord>();
            internal FunctionRecord[] functionsRecords = Array.Empty<FunctionRecord>();
            internal SourceRecord[] sourcesRecords = Array.Empty<SourceRecord>();
            internal NoteRecord[] notesRecords = Array.Empty<NoteRecord>();
            internal GroupRecord[] groupsRecords = Array.Empty<GroupRecord>();
            internal SubGraphRecord[] subGraphsRecords = Array.Empty<SubGraphRecord>();
            internal static readonly RecordSchema<GraphRecord> Schema = new RecordSchema<GraphRecord>(
                "whimtex.graph", _ => new GraphRecord(CreateV1()), new[] { new RecordLayout(1, 1,
                    new FieldKey(0, "version"),
                    new FieldKey(1, "parameters"),
                    new FieldKey(2, "parameterLayout"),
                    new FieldKey(3, "nodes"),
                    new FieldKey(4, "edges"),
                    new FieldKey(5, "functions"),
                    new FieldKey(6, "sources"),
                    new FieldKey(7, "notes"),
                    new FieldKey(8, "groups"),
                    new FieldKey(9, "subGraphs")) });
            internal static readonly TransferItem<GraphRecord> Item =
                (ReadWriter rw, ref GraphRecord value) => rw.Value(ref value, Schema);
            public override void Transfer(ReadWriter rw)
            {
                while (rw.Next())
                {
                    switch (rw.FieldID)
                    {
                        case 0: rw.Field(ref Value.version, "version"); break;
                        case 1: rw.Items(ref parametersRecords, ParameterItem); break;
                        case 2: rw.Items(ref parameterLayoutRecords, LayoutRecord.Item); break;
                        case 3: rw.Items(ref nodesRecords, NodeRecord.Item); break;
                        case 4: rw.Items(ref edgesRecords, EdgeRecord.Item); break;
                        case 5: rw.Items(ref functionsRecords, FunctionRecord.Item); break;
                        case 6: rw.Items(ref sourcesRecords, SourceRecord.Item); break;
                        case 7: rw.Items(ref notesRecords, NoteRecord.Item); break;
                        case 8: rw.Items(ref groupsRecords, GroupRecord.Item); break;
                        case 9: rw.Items(ref subGraphsRecords, SubGraphRecord.Item); break;
                        default: rw.EndWrite(); break;
                    }
                }
            }
        }

        internal sealed class NodeRecord : StorageObject
        {
            internal ShaderGraphNode Value;
            internal NodeRecord(ShaderGraphNode value) { Value = value; }
            static ShaderGraphNode CreateV1() => new ShaderGraphNode
            {
                id = null,
                swizzle = "xxxx",
                expression = "A",
                floorPredicate = true,
                noiseDimensions = ShaderGraphNoiseDimensions.TwoD,
                noiseOutput = ShaderGraphNoiseOutput.F1,
                causticsWhiteBalance = true,
                inputAngleUnit = ShaderGraphAngleUnit.Degrees,
                outputAngleUnit = ShaderGraphAngleUnit.Radians,
                rotationOrder = ShaderGraphRotationOrder.ZXY,
                outputColorSpace = ShaderGraphColorSpace.SRGB,
                hdr = true,
                filter = ShaderGraphFilter.Bilinear,
                bufferResolution = ShaderGraphBufferResolution.Canvas,
                bufferSize = new Vector2Int(512, 512),
                codeExpanded = true,
                previewExpanded = true,
                kind = default,
                position = default,
                valueType = default,
                literal = default,
                matrixRows = default,
                constant = default,
                loopPartnerId = default,
                parameterId = default,
                option = default,
                filterQuality = default,
                adaptiveSharpen = default,
                kuwaharaHighPrecision = default,
                paletteKeys = default,
                rangeLuminance = default,
                switchCases = default,
                fractal = default,
                noiseDistribution = default,
                noiseMetric = default,
                noiseFiltering = default,
                noisePeriodic = default,
                scatterPeriodic = default,
                halftoneFixedShape = default,
                halftoneInverted = default,
                noiseInverted = default,
                inputColorSpace = default,
                channel = default,
                derivative = default,
                heightSource = default,
                wrap = default,
                inputs = default,
                functionId = default,
                subGraphId = default,
                codeSize = default,
                previewHeight = default,
                previewOutput = default,
                userColor = default
            };
            internal ShaderParameter.StorageRecord literalRecords;
            internal SwitchCaseRecord[] switchCasesRecords;
            internal InputRecord[] inputsRecords = Array.Empty<InputRecord>();
            internal DropdownOptionRecord[] dropdownOptionsRecords;
            internal DropdownSelectionRecord[] dropdownSelectionsRecords;
            static readonly FieldKey[] Fields =
            {
                    new FieldKey(0, "id"),
                    new FieldKey(1, "kind"),
                    new FieldKey(2, "position"),
                    new FieldKey(3, "valueType"),
                    new FieldKey(4, "literal"),
                    new FieldKey(5, "matrixRows"),
                    new FieldKey(6, "constant"),
                    new FieldKey(7, "swizzle"),
                    new FieldKey(8, "expression"),
                    new FieldKey(9, "loopPartnerId"),
                    new FieldKey(10, "parameterId"),
                    new FieldKey(11, "option"),
                    new FieldKey(12, "filterQuality"),
                    new FieldKey(13, "floorPredicate"),
                    new FieldKey(14, "adaptiveSharpen"),
                    new FieldKey(15, "kuwaharaHighPrecision"),
                    new FieldKey(16, "paletteKeys"),
                    new FieldKey(17, "rangeLuminance"),
                    new FieldKey(18, "switchCases"),
                    new FieldKey(19, "fractal"),
                    new FieldKey(20, "noiseDimensions"),
                    new FieldKey(21, "noiseDistribution"),
                    new FieldKey(22, "noiseMetric"),
                    new FieldKey(23, "noiseOutput"),
                    new FieldKey(24, "noiseFiltering"),
                    new FieldKey(25, "noisePeriodic"),
                    new FieldKey(26, "scatterPeriodic"),
                    new FieldKey(27, "halftoneFixedShape"),
                    new FieldKey(28, "halftoneInverted"),
                    new FieldKey(29, "noiseInverted"),
                    new FieldKey(30, "causticsWhiteBalance"),
                    new FieldKey(31, "inputAngleUnit"),
                    new FieldKey(32, "outputAngleUnit"),
                    new FieldKey(33, "rotationOrder"),
                    new FieldKey(34, "inputColorSpace"),
                    new FieldKey(35, "outputColorSpace"),
                    new FieldKey(36, "channel"),
                    new FieldKey(37, "derivative"),
                    new FieldKey(38, "heightSource"),
                    new FieldKey(39, "hdr"),
                    new FieldKey(40, "wrap"),
                    new FieldKey(41, "filter"),
                    new FieldKey(42, "bufferResolution"),
                    new FieldKey(43, "bufferSize"),
                    new FieldKey(44, "inputs"),
                    new FieldKey(45, "functionId"),
                    new FieldKey(46, "subGraphId"),
                    new FieldKey(47, "codeSize"),
                    new FieldKey(48, "codeExpanded"),
                    new FieldKey(49, "previewExpanded"),
                    new FieldKey(50, "previewHeight"),
                    new FieldKey(51, "previewOutput"),
                    new FieldKey(52, "userColor"),
                    new FieldKey(53, "dropdownName"), new FieldKey(54, "dropdownDefault"),
                    new FieldKey(55, "dropdownOptions"), new FieldKey(56, "dropdownSelections"), new FieldKey(57, "portsCollapsed")
            };
            internal static readonly RecordSchema<NodeRecord> Schema = new RecordSchema<NodeRecord>(
                "whimtex.graph-node", _ => new NodeRecord(CreateV1()), new[] { new RecordLayout(3, 3, Fields) });
            internal static readonly TransferItem<NodeRecord> Item =
                (ReadWriter rw, ref NodeRecord value) => rw.Value(ref value, Schema);
            public override void Transfer(ReadWriter rw)
            {
                ulong present = 0;
                while (rw.Next())
                {
                    if ((uint)rw.FieldID < 64) present |= 1UL << rw.FieldID;
                    switch (rw.FieldID)
                    {
                        case 0: rw.Field(ref Value.id, "id"); break;
                        case 1: OwnerStorage.Enum(rw, ref Value.kind); break;
                        case 2: OwnerStorage.Field(rw, ref Value.position); break;
                        case 3: OwnerStorage.Enum(rw, ref Value.valueType); break;
                        case 4: rw.Field(ref literalRecords, "literal", ShaderParameter.StorageRecord.Schema); break;
                        case 5: rw.Items(ref Value.matrixRows, VectorItem); break;
                        case 6: OwnerStorage.Enum(rw, ref Value.constant); break;
                        case 7: rw.Field(ref Value.swizzle, "swizzle"); break;
                        case 8: rw.Field(ref Value.expression, "expression"); break;
                        case 9: rw.Field(ref Value.loopPartnerId, "loopPartnerId"); break;
                        case 10: rw.Field(ref Value.parameterId, "parameterId"); break;
                        case 11: rw.Field(ref Value.option, "option"); break;
                        case 12: OwnerStorage.Enum(rw, ref Value.filterQuality); break;
                        case 13: rw.Field(ref Value.floorPredicate, "floorPredicate"); break;
                        case 14: rw.Field(ref Value.adaptiveSharpen, "adaptiveSharpen"); break;
                        case 15: rw.Field(ref Value.kuwaharaHighPrecision, "kuwaharaHighPrecision"); break;
                        case 16: rw.Field(ref Value.paletteKeys, "paletteKeys"); break;
                        case 17: rw.Field(ref Value.rangeLuminance, "rangeLuminance"); break;
                        case 18: rw.Items(ref switchCasesRecords, SwitchCaseRecord.Item); break;
                        case 19: OwnerStorage.Enum(rw, ref Value.fractal); break;
                        case 20: OwnerStorage.Enum(rw, ref Value.noiseDimensions); break;
                        case 21: OwnerStorage.Enum(rw, ref Value.noiseDistribution); break;
                        case 22: OwnerStorage.Enum(rw, ref Value.noiseMetric); break;
                        case 23: OwnerStorage.Enum(rw, ref Value.noiseOutput); break;
                        case 24: rw.Field(ref Value.noiseFiltering, "noiseFiltering"); break;
                        case 25: rw.Field(ref Value.noisePeriodic, "noisePeriodic"); break;
                        case 26: rw.Field(ref Value.scatterPeriodic, "scatterPeriodic"); break;
                        case 27: rw.Field(ref Value.halftoneFixedShape, "halftoneFixedShape"); break;
                        case 28: rw.Field(ref Value.halftoneInverted, "halftoneInverted"); break;
                        case 29: rw.Field(ref Value.noiseInverted, "noiseInverted"); break;
                        case 30: rw.Field(ref Value.causticsWhiteBalance, "causticsWhiteBalance"); break;
                        case 31: OwnerStorage.Enum(rw, ref Value.inputAngleUnit); break;
                        case 32: OwnerStorage.Enum(rw, ref Value.outputAngleUnit); break;
                        case 33: OwnerStorage.Enum(rw, ref Value.rotationOrder); break;
                        case 34: OwnerStorage.Enum(rw, ref Value.inputColorSpace); break;
                        case 35: OwnerStorage.Enum(rw, ref Value.outputColorSpace); break;
                        case 36: OwnerStorage.Enum(rw, ref Value.channel); break;
                        case 37: OwnerStorage.Enum(rw, ref Value.derivative); break;
                        case 38: OwnerStorage.Enum(rw, ref Value.heightSource); break;
                        case 39: rw.Field(ref Value.hdr, "hdr"); break;
                        case 40: OwnerStorage.Enum(rw, ref Value.wrap); break;
                        case 41: OwnerStorage.Enum(rw, ref Value.filter); break;
                        case 42: OwnerStorage.Enum(rw, ref Value.bufferResolution); break;
                        case 43: rw.Field(ref Value.bufferSize, "bufferSize"); break;
                        case 44: rw.Items(ref inputsRecords, InputRecord.Item); break;
                        case 45: rw.Field(ref Value.functionId, "functionId"); break;
                        case 46: rw.Field(ref Value.subGraphId, "subGraphId"); break;
                        case 47: OwnerStorage.Field(rw, ref Value.codeSize); break;
                        case 48: rw.Field(ref Value.codeExpanded, "codeExpanded"); break;
                        case 49: rw.Field(ref Value.previewExpanded, "previewExpanded"); break;
                        case 50: rw.Field(ref Value.previewHeight, "previewHeight"); break;
                        case 51: rw.Field(ref Value.previewOutput, "previewOutput"); break;
                        case 52: rw.Field(ref Value.userColor, "userColor"); break;
                        case 53: rw.Field(ref Value.dropdownName, "dropdownName"); break;
                        case 54: rw.Field(ref Value.dropdownDefault, "dropdownDefault"); break;
                        case 55: rw.Items(ref dropdownOptionsRecords, DropdownOptionRecord.Item); break;
                        case 56: rw.Items(ref dropdownSelectionsRecords, DropdownSelectionRecord.Item); break;
                        case 57: rw.Field(ref Value.portsCollapsed, "portsCollapsed"); break;
                        default: rw.EndWrite(); break;
                    }
                }
                if (rw.IsReading) ApplyNodeDefaultsV1(Value, present);
            }
        }

        internal sealed class DropdownOptionRecord : StorageObject
        {
            internal readonly ShaderGraphDropdownOption Value;
            internal DropdownOptionRecord(ShaderGraphDropdownOption value) { Value = value; }
            static readonly RecordSchema<DropdownOptionRecord> Schema = new(
                "whimtex.graph-dropdown-option", _ => new DropdownOptionRecord(new() { id = null, name = null }),
                new[] { new RecordLayout(1, 1, new FieldKey(0, "id"), new FieldKey(1, "name")) });
            internal static readonly TransferItem<DropdownOptionRecord> Item = (ReadWriter rw, ref DropdownOptionRecord value) => rw.Value(ref value, Schema);
            public override void Transfer(ReadWriter rw)
            {
                while (rw.Next()) switch (rw.FieldID)
                {
                    case 0: rw.Field(ref Value.id, "id"); break;
                    case 1: rw.Field(ref Value.name, "name"); break;
                    default: rw.EndWrite(); break;
                }
            }
        }

        internal sealed class DropdownSelectionRecord : StorageObject
        {
            internal readonly ShaderGraphDropdownSelection Value;
            internal DropdownSelectionRecord(ShaderGraphDropdownSelection value) { Value = value; }
            static readonly RecordSchema<DropdownSelectionRecord> Schema = new(
                "whimtex.graph-dropdown-selection", _ => new DropdownSelectionRecord(new()),
                new[] { new RecordLayout(1, 1, new FieldKey(0, "nodeId"), new FieldKey(1, "optionId")) });
            internal static readonly TransferItem<DropdownSelectionRecord> Item = (ReadWriter rw, ref DropdownSelectionRecord value) => rw.Value(ref value, Schema);
            public override void Transfer(ReadWriter rw)
            {
                while (rw.Next()) switch (rw.FieldID)
                {
                    case 0: rw.Field(ref Value.nodeId, "nodeId"); break;
                    case 1: rw.Field(ref Value.optionId, "optionId"); break;
                    default: rw.EndWrite(); break;
                }
            }
        }

        internal sealed class InputRecord : StorageObject
        {
            internal ShaderGraphInput Value;
            internal InputRecord(ShaderGraphInput value) { Value = value; }
            static ShaderGraphInput CreateV1() => new ShaderGraphInput
            {
                port = default,
                type = default,
                value = default,
                source = default,
                resource = default
            };
            internal ShaderParameter.StorageRecord resourceRecords;
            internal static readonly RecordSchema<InputRecord> Schema = new RecordSchema<InputRecord>(
                "whimtex.graph-input", _ => new InputRecord(CreateV1()), new[] { new RecordLayout(1, 1,
                    new FieldKey(0, "port"),
                    new FieldKey(1, "type"),
                    new FieldKey(2, "value"),
                    new FieldKey(3, "source"),
                    new FieldKey(4, "resource")) });
            internal static readonly TransferItem<InputRecord> Item =
                (ReadWriter rw, ref InputRecord value) => rw.Value(ref value, Schema);
            public override void Transfer(ReadWriter rw)
            {
                while (rw.Next())
                {
                    switch (rw.FieldID)
                    {
                        case 0: rw.Field(ref Value.port, "port"); break;
                        case 1: OwnerStorage.Enum(rw, ref Value.type); break;
                        case 2: OwnerStorage.Field(rw, ref Value.value); break;
                        case 3: OwnerStorage.Enum(rw, ref Value.source); break;
                        case 4: rw.Field(ref resourceRecords, "resource", ShaderParameter.StorageRecord.Schema); break;
                        default: rw.EndWrite(); break;
                    }
                }
            }
        }

        internal sealed class EdgeRecord : StorageObject
        {
            internal ShaderGraphEdge Value;
            internal EdgeRecord(ShaderGraphEdge value) { Value = value; }
            static ShaderGraphEdge CreateV1() => new ShaderGraphEdge
            {
                outputPort = "Out",
                outputNode = default,
                inputNode = default,
                inputPort = default
            };
            internal static readonly RecordSchema<EdgeRecord> Schema = new RecordSchema<EdgeRecord>(
                "whimtex.graph-edge", _ => new EdgeRecord(CreateV1()), new[] { new RecordLayout(1, 1,
                    new FieldKey(0, "outputNode"),
                    new FieldKey(1, "outputPort"),
                    new FieldKey(2, "inputNode"),
                    new FieldKey(3, "inputPort")) });
            internal static readonly TransferItem<EdgeRecord> Item =
                (ReadWriter rw, ref EdgeRecord value) => rw.Value(ref value, Schema);
            public override void Transfer(ReadWriter rw)
            {
                while (rw.Next())
                {
                    switch (rw.FieldID)
                    {
                        case 0: rw.Field(ref Value.outputNode, "outputNode"); break;
                        case 1: rw.Field(ref Value.outputPort, "outputPort"); break;
                        case 2: rw.Field(ref Value.inputNode, "inputNode"); break;
                        case 3: rw.Field(ref Value.inputPort, "inputPort"); break;
                        default: rw.EndWrite(); break;
                    }
                }
            }
        }

        internal sealed class NoteRecord : StorageObject
        {
            internal ShaderGraphNote Value;
            internal NoteRecord(ShaderGraphNote value) { Value = value; }
            static ShaderGraphNote CreateV1() => new ShaderGraphNote
            {
                id = null,
                title = "Note",
                contents = "",
                size = new Vector2(200, 160),
                fontSize = 1,
                position = default,
                theme = default,
                hueShift = default
            };
            internal static readonly RecordSchema<NoteRecord> Schema = new RecordSchema<NoteRecord>(
                "whimtex.graph-note", _ => new NoteRecord(CreateV1()), new[] { new RecordLayout(1, 1,
                    new FieldKey(0, "id"),
                    new FieldKey(1, "title"),
                    new FieldKey(2, "contents"),
                    new FieldKey(3, "position"),
                    new FieldKey(4, "size"),
                    new FieldKey(5, "theme"),
                    new FieldKey(6, "fontSize"),
                    new FieldKey(7, "hueShift")) });
            internal static readonly TransferItem<NoteRecord> Item =
                (ReadWriter rw, ref NoteRecord value) => rw.Value(ref value, Schema);
            public override void Transfer(ReadWriter rw)
            {
                while (rw.Next())
                {
                    switch (rw.FieldID)
                    {
                        case 0: rw.Field(ref Value.id, "id"); break;
                        case 1: rw.Field(ref Value.title, "title"); break;
                        case 2: rw.Field(ref Value.contents, "contents"); break;
                        case 3: OwnerStorage.Field(rw, ref Value.position); break;
                        case 4: OwnerStorage.Field(rw, ref Value.size); break;
                        case 5: rw.Field(ref Value.theme, "theme"); break;
                        case 6: rw.Field(ref Value.fontSize, "fontSize"); break;
                        case 7: OwnerStorage.Field(rw, ref Value.hueShift); break;
                        default: rw.EndWrite(); break;
                    }
                }
            }
        }

        internal sealed class GroupRecord : StorageObject
        {
            internal ShaderGraphGroup Value;
            internal GroupRecord(ShaderGraphGroup value) { Value = value; }
            static ShaderGraphGroup CreateV1() => new ShaderGraphGroup
            {
                id = null,
                title = "Group",
                position = default,
                elements = new List<string>()
            };
            internal static readonly RecordSchema<GroupRecord> Schema = new RecordSchema<GroupRecord>(
                "whimtex.graph-group", _ => new GroupRecord(CreateV1()), new[] { new RecordLayout(1, 1,
                    new FieldKey(0, "id"),
                    new FieldKey(1, "title"),
                    new FieldKey(2, "position"),
                    new FieldKey(3, "elements")) });
            internal static readonly TransferItem<GroupRecord> Item =
                (ReadWriter rw, ref GroupRecord value) => rw.Value(ref value, Schema);
            public override void Transfer(ReadWriter rw)
            {
                while (rw.Next())
                {
                    switch (rw.FieldID)
                    {
                        case 0: rw.Field(ref Value.id, "id"); break;
                        case 1: rw.Field(ref Value.title, "title"); break;
                        case 2: OwnerStorage.Field(rw, ref Value.position); break;
                        case 3: StringList(rw, ref Value.elements); break;
                        default: rw.EndWrite(); break;
                    }
                }
            }
        }

        internal sealed class LayoutRecord : StorageObject
        {
            internal ShaderGraphParameterItem Value;
            internal LayoutRecord(ShaderGraphParameterItem value) { Value = value; }
            static ShaderGraphParameterItem CreateV1() => new ShaderGraphParameterItem
            {
                id = null,
                parameterId = default,
                kind = default,
                containerId = default,
                title = default,
                hideTitle = default,
                headerParameterId = default,
                children = default
            };
            internal LayoutRecord[] childrenRecords = Array.Empty<LayoutRecord>();
            internal static readonly RecordSchema<LayoutRecord> Schema = new RecordSchema<LayoutRecord>(
                "whimtex.graph-parameter-layout", _ => new LayoutRecord(CreateV1()), new[] { new RecordLayout(1, 1,
                    new FieldKey(0, "id"),
                    new FieldKey(1, "parameterId"),
                    new FieldKey(2, "kind"),
                    new FieldKey(3, "containerId"),
                    new FieldKey(4, "title"),
                    new FieldKey(5, "hideTitle"),
                    new FieldKey(6, "headerParameterId"),
                    new FieldKey(7, "children")) });
            internal static readonly TransferItem<LayoutRecord> Item =
                (ReadWriter rw, ref LayoutRecord value) => rw.Value(ref value, Schema);
            public override void Transfer(ReadWriter rw)
            {
                while (rw.Next())
                {
                    switch (rw.FieldID)
                    {
                        case 0: rw.Field(ref Value.id, "id"); break;
                        case 1: rw.Field(ref Value.parameterId, "parameterId"); break;
                        case 2: OwnerStorage.Enum(rw, ref Value.kind); break;
                        case 3: rw.Field(ref Value.containerId, "containerId"); break;
                        case 4: rw.Field(ref Value.title, "title"); break;
                        case 5: rw.Field(ref Value.hideTitle, "hideTitle"); break;
                        case 6: rw.Field(ref Value.headerParameterId, "headerParameterId"); break;
                        case 7: rw.Items(ref childrenRecords, LayoutRecord.Item); break;
                        default: rw.EndWrite(); break;
                    }
                }
            }
        }

        internal sealed class SwitchCaseRecord : StorageObject
        {
            internal ShaderGraphSwitchCase Value;
            internal SwitchCaseRecord(ShaderGraphSwitchCase value) { Value = value; }
            static ShaderGraphSwitchCase CreateV1() => new ShaderGraphSwitchCase
            {
                port = null,
                comparison = ShaderGraphComparison.Equal,
                threshold = default
            };
            internal static readonly RecordSchema<SwitchCaseRecord> Schema = new RecordSchema<SwitchCaseRecord>(
                "whimtex.graph-switch-case", _ => new SwitchCaseRecord(CreateV1()), new[] { new RecordLayout(1, 1,
                    new FieldKey(0, "port"),
                    new FieldKey(1, "comparison"),
                    new FieldKey(2, "threshold")) });
            internal static readonly TransferItem<SwitchCaseRecord> Item =
                (ReadWriter rw, ref SwitchCaseRecord value) => rw.Value(ref value, Schema);
            public override void Transfer(ReadWriter rw)
            {
                while (rw.Next())
                {
                    switch (rw.FieldID)
                    {
                        case 0: rw.Field(ref Value.port, "port"); break;
                        case 1: OwnerStorage.Enum(rw, ref Value.comparison); break;
                        case 2: OwnerStorage.Field(rw, ref Value.threshold); break;
                        default: rw.EndWrite(); break;
                    }
                }
            }
        }

        internal sealed class InterfaceRecord : StorageObject
        {
            internal ShaderGraphInterfacePort Value;
            internal InterfaceRecord(ShaderGraphInterfacePort value) { Value = value; }
            static ShaderGraphInterfacePort CreateV1() => new ShaderGraphInterfacePort
            {
                id = null,
                name = "Value",
                type = default,
                value = default,
                uvDefault = default
            };
            internal static readonly RecordSchema<InterfaceRecord> Schema = new RecordSchema<InterfaceRecord>(
                "whimtex.graph-interface", _ => new InterfaceRecord(CreateV1()), new[] { new RecordLayout(1, 1,
                    new FieldKey(0, "id"),
                    new FieldKey(1, "name"),
                    new FieldKey(2, "type"),
                    new FieldKey(3, "value"),
                    new FieldKey(4, "uvDefault")) });
            internal static readonly TransferItem<InterfaceRecord> Item =
                (ReadWriter rw, ref InterfaceRecord value) => rw.Value(ref value, Schema);
            public override void Transfer(ReadWriter rw)
            {
                while (rw.Next())
                {
                    switch (rw.FieldID)
                    {
                        case 0: rw.Field(ref Value.id, "id"); break;
                        case 1: rw.Field(ref Value.name, "name"); break;
                        case 2: OwnerStorage.Enum(rw, ref Value.type); break;
                        case 3: OwnerStorage.Field(rw, ref Value.value); break;
                        case 4: rw.Field(ref Value.uvDefault, "uvDefault"); break;
                        default: rw.EndWrite(); break;
                    }
                }
            }
        }

        internal sealed class FunctionPortRecord : StorageObject
        {
            internal ShaderGraphFunctionPort Value;
            internal FunctionPortRecord(ShaderGraphFunctionPort value) { Value = value; }
            static ShaderGraphFunctionPort CreateV1() => new ShaderGraphFunctionPort
            {
                maximum = 1,
                name = default,
                label = default,
                type = default,
                direction = default,
                value = default,
                uvDefault = default,
                option = default,
                visibleIf = default,
                hasRange = default,
                minimum = default
            };
            internal static readonly RecordSchema<FunctionPortRecord> Schema = new RecordSchema<FunctionPortRecord>(
                "whimtex.graph-function-port", _ => new FunctionPortRecord(CreateV1()), new[] { new RecordLayout(1, 1,
                    new FieldKey(0, "name"),
                    new FieldKey(1, "label"),
                    new FieldKey(2, "type"),
                    new FieldKey(3, "direction"),
                    new FieldKey(4, "value"),
                    new FieldKey(5, "uvDefault"),
                    new FieldKey(6, "option"),
                    new FieldKey(7, "visibleIf"),
                    new FieldKey(8, "hasRange"),
                    new FieldKey(9, "minimum"),
                    new FieldKey(10, "maximum")) });
            internal static readonly TransferItem<FunctionPortRecord> Item =
                (ReadWriter rw, ref FunctionPortRecord value) => rw.Value(ref value, Schema);
            public override void Transfer(ReadWriter rw)
            {
                while (rw.Next())
                {
                    switch (rw.FieldID)
                    {
                        case 0: rw.Field(ref Value.name, "name"); break;
                        case 1: rw.Field(ref Value.label, "label"); break;
                        case 2: OwnerStorage.Enum(rw, ref Value.type); break;
                        case 3: OwnerStorage.Enum(rw, ref Value.direction); break;
                        case 4: OwnerStorage.Field(rw, ref Value.value); break;
                        case 5: rw.Field(ref Value.uvDefault, "uvDefault"); break;
                        case 6: rw.Field(ref Value.option, "option"); break;
                        case 7: ConditionField(rw, ref Value.visibleIf); break;
                        case 8: rw.Field(ref Value.hasRange, "hasRange"); break;
                        case 9: OwnerStorage.Field(rw, ref Value.minimum); break;
                        case 10: OwnerStorage.Field(rw, ref Value.maximum); break;
                        default: rw.EndWrite(); break;
                    }
                }
            }
        }

        internal sealed class ConditionRecord : StorageObject
        {
            internal ShaderEnableCondition Value;
            internal ConditionRecord(ShaderEnableCondition value) { Value = value; }
            static ShaderEnableCondition CreateV1() => new ShaderEnableCondition
            {
                parameter = default,
                notEqual = default,
                value = default
            };
            internal static readonly RecordSchema<ConditionRecord> Schema = new RecordSchema<ConditionRecord>(
                "whimtex.graph-enable-condition", _ => new ConditionRecord(CreateV1()), new[] { new RecordLayout(1, 1,
                    new FieldKey(0, "parameter"),
                    new FieldKey(1, "notEqual"),
                    new FieldKey(2, "value")) });
            internal static readonly TransferItem<ConditionRecord> Item =
                (ReadWriter rw, ref ConditionRecord value) => rw.Value(ref value, Schema);
            public override void Transfer(ReadWriter rw)
            {
                while (rw.Next())
                {
                    switch (rw.FieldID)
                    {
                        case 0: rw.Field(ref Value.parameter, "parameter"); break;
                        case 1: rw.Field(ref Value.notEqual, "notEqual"); break;
                        case 2: OwnerStorage.Field(rw, ref Value.value); break;
                        default: rw.EndWrite(); break;
                    }
                }
            }
        }

        internal sealed class FunctionRecord : StorageObject
        {
            internal ShaderGraphFunction Value;
            internal FunctionRecord(ShaderGraphFunction value) { Value = value; }
            static ShaderGraphFunction CreateV1() => new ShaderGraphFunction
            {
                id = null,
                name = "Custom Function",
                menuPath = "Custom Function",
                inline = true,
                entryPoint = "Function",
                returnType = "void",
                returnName = "Result",
                body = null,
                draft = null,
                fullSource = default,
                returnValueType = default,
                ports = default,
                draftPorts = default,
                hasDraftPorts = default,
                sourceId = default,
                sourcePath = default,
                presetId = default,
                sourceFingerprint = default,
                presetVersion = default,
                reflected = default
            };
            internal FunctionPortRecord[] portsRecords = Array.Empty<FunctionPortRecord>();
            internal FunctionPortRecord[] draftPortsRecords;
            internal string bodyBlock;
            internal string draftBlock;
            internal static readonly RecordSchema<FunctionRecord> Schema = new RecordSchema<FunctionRecord>(
                "whimtex.graph-function", _ => new FunctionRecord(CreateV1()), new[] { new RecordLayout(1, 1,
                    new FieldKey(0, "id"),
                    new FieldKey(1, "name"),
                    new FieldKey(2, "menuPath"),
                    new FieldKey(3, "inline"),
                    new FieldKey(4, "fullSource"),
                    new FieldKey(5, "entryPoint"),
                    new FieldKey(6, "returnType"),
                    new FieldKey(7, "returnName"),
                    new FieldKey(8, "returnValueType"),
                    new FieldKey(9, "ports"),
                    new FieldKey(10, "draftPorts"),
                    new FieldKey(11, "hasDraftPorts"),
                    new FieldKey(12, "bodyBlock"),
                    new FieldKey(13, "draftBlock"),
                    new FieldKey(14, "sourceId"),
                    new FieldKey(15, "sourcePath"),
                    new FieldKey(16, "presetId"),
                    new FieldKey(17, "sourceFingerprint"),
                    new FieldKey(18, "presetVersion"),
                    new FieldKey(19, "reflected")) });
            internal static readonly TransferItem<FunctionRecord> Item =
                (ReadWriter rw, ref FunctionRecord value) => rw.Value(ref value, Schema);
            public override void Transfer(ReadWriter rw)
            {
                while (rw.Next())
                {
                    switch (rw.FieldID)
                    {
                        case 0: rw.Field(ref Value.id, "id"); break;
                        case 1: rw.Field(ref Value.name, "name"); break;
                        case 2: rw.Field(ref Value.menuPath, "menuPath"); break;
                        case 3: rw.Field(ref Value.inline, "inline"); break;
                        case 4: rw.Field(ref Value.fullSource, "fullSource"); break;
                        case 5: rw.Field(ref Value.entryPoint, "entryPoint"); break;
                        case 6: rw.Field(ref Value.returnType, "returnType"); break;
                        case 7: rw.Field(ref Value.returnName, "returnName"); break;
                        case 8: OwnerStorage.Enum(rw, ref Value.returnValueType); break;
                        case 9: rw.Items(ref portsRecords, FunctionPortRecord.Item); break;
                        case 10: rw.Items(ref draftPortsRecords, FunctionPortRecord.Item); break;
                        case 11: rw.Field(ref Value.hasDraftPorts, "hasDraftPorts"); break;
                        case 12: rw.Field(ref bodyBlock, "bodyBlock"); break;
                        case 13: rw.Field(ref draftBlock, "draftBlock"); break;
                        case 14: rw.Field(ref Value.sourceId, "sourceId"); break;
                        case 15: rw.Field(ref Value.sourcePath, "sourcePath"); break;
                        case 16: rw.Field(ref Value.presetId, "presetId"); break;
                        case 17: rw.Field(ref Value.sourceFingerprint, "sourceFingerprint"); break;
                        case 18: rw.Field(ref Value.presetVersion, "presetVersion"); break;
                        case 19: rw.Field(ref Value.reflected, "reflected"); break;
                        default: rw.EndWrite(); break;
                    }
                }
            }
        }

        internal sealed class SourceRecord : StorageObject
        {
            internal ShaderGraphSource Value;
            internal SourceRecord(ShaderGraphSource value) { Value = value; }
            static ShaderGraphSource CreateV1() => new ShaderGraphSource
            {
                id = default,
                code = default,
                includes = default
            };
            internal string codeBlock;
            internal IncludeRecord[] includesRecords = Array.Empty<IncludeRecord>();
            internal static readonly RecordSchema<SourceRecord> Schema = new RecordSchema<SourceRecord>(
                "whimtex.graph-source", _ => new SourceRecord(CreateV1()), new[] { new RecordLayout(1, 1,
                    new FieldKey(0, "id"),
                    new FieldKey(1, "codeBlock"),
                    new FieldKey(2, "includes")) });
            internal static readonly TransferItem<SourceRecord> Item =
                (ReadWriter rw, ref SourceRecord value) => rw.Value(ref value, Schema);
            public override void Transfer(ReadWriter rw)
            {
                while (rw.Next())
                {
                    switch (rw.FieldID)
                    {
                        case 0: rw.Field(ref Value.id, "id"); break;
                        case 1: rw.Field(ref codeBlock, "codeBlock"); break;
                        case 2: rw.Items(ref includesRecords, IncludeRecord.Item); break;
                        default: rw.EndWrite(); break;
                    }
                }
            }
        }

        internal sealed class IncludeRecord : StorageObject
        {
            internal ShaderGraphInclude Value;
            internal IncludeRecord(ShaderGraphInclude value) { Value = value; }
            static ShaderGraphInclude CreateV1() => new ShaderGraphInclude
            {
                requested = default,
                sourceId = default
            };
            internal static readonly RecordSchema<IncludeRecord> Schema = new RecordSchema<IncludeRecord>(
                "whimtex.graph-include", _ => new IncludeRecord(CreateV1()), new[] { new RecordLayout(1, 1,
                    new FieldKey(0, "requested"),
                    new FieldKey(1, "sourceId")) });
            internal static readonly TransferItem<IncludeRecord> Item =
                (ReadWriter rw, ref IncludeRecord value) => rw.Value(ref value, Schema);
            public override void Transfer(ReadWriter rw)
            {
                while (rw.Next())
                {
                    switch (rw.FieldID)
                    {
                        case 0: rw.Field(ref Value.requested, "requested"); break;
                        case 1: rw.Field(ref Value.sourceId, "sourceId"); break;
                        default: rw.EndWrite(); break;
                    }
                }
            }
        }

        internal sealed class SubGraphRecord : StorageObject
        {
            internal ShaderGraphSubGraph Value;
            internal SubGraphRecord(ShaderGraphSubGraph value) { Value = value; }
            static ShaderGraphSubGraph CreateV1() => new ShaderGraphSubGraph
            {
                id = null,
                name = "Sub Graph",
                inputs = default,
                outputs = default,
                nodes = default,
                edges = default,
                notes = default,
                groups = default
            };
            internal InterfaceRecord[] inputsRecords = Array.Empty<InterfaceRecord>();
            internal InterfaceRecord[] outputsRecords = Array.Empty<InterfaceRecord>();
            internal NodeRecord[] nodesRecords = Array.Empty<NodeRecord>();
            internal EdgeRecord[] edgesRecords = Array.Empty<EdgeRecord>();
            internal NoteRecord[] notesRecords = Array.Empty<NoteRecord>();
            internal GroupRecord[] groupsRecords = Array.Empty<GroupRecord>();
            internal static readonly RecordSchema<SubGraphRecord> Schema = new RecordSchema<SubGraphRecord>(
                "whimtex.graph-subgraph", _ => new SubGraphRecord(CreateV1()), new[] { new RecordLayout(1, 1,
                    new FieldKey(0, "id"),
                    new FieldKey(1, "name"),
                    new FieldKey(2, "inputs"),
                    new FieldKey(3, "outputs"),
                    new FieldKey(4, "nodes"),
                    new FieldKey(5, "edges"),
                    new FieldKey(6, "notes"),
                    new FieldKey(7, "groups")) });
            internal static readonly TransferItem<SubGraphRecord> Item =
                (ReadWriter rw, ref SubGraphRecord value) => rw.Value(ref value, Schema);
            public override void Transfer(ReadWriter rw)
            {
                while (rw.Next())
                {
                    switch (rw.FieldID)
                    {
                        case 0: rw.Field(ref Value.id, "id"); break;
                        case 1: rw.Field(ref Value.name, "name"); break;
                        case 2: rw.Items(ref inputsRecords, InterfaceRecord.Item); break;
                        case 3: rw.Items(ref outputsRecords, InterfaceRecord.Item); break;
                        case 4: rw.Items(ref nodesRecords, NodeRecord.Item); break;
                        case 5: rw.Items(ref edgesRecords, EdgeRecord.Item); break;
                        case 6: rw.Items(ref notesRecords, NoteRecord.Item); break;
                        case 7: rw.Items(ref groupsRecords, GroupRecord.Item); break;
                        default: rw.EndWrite(); break;
                    }
                }
            }
        }

    }
}
