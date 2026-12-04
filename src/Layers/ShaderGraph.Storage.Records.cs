using StorageApi = DCFApixels.WhimTex.Storage.Storage;
using System;
using System.Collections.Generic;
using DCFApixels.WhimTex.Storage;
using UnityEngine;

namespace DCFApixels.WhimTex
{
    // Explicit current layouts. Never infer FieldIDs or defaults from runtime reflection.
    internal static partial class ShaderGraphStorage
    {
        internal sealed class GraphRecord : ITransferable, IStorageExtensible
        {
            public ExtensionData Extensions { get; set; }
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
            internal static readonly TransferItem<GraphRecord> Item =
                (ReadWriter rw, ref GraphRecord value) => rw.Value(ref value, Schema);
            public void Transfer(ReadWriter rw)
            {
                rw.Record("whimtex.graph", "recordVersion");
                rw.DefineVersion(1, 1);
                while (rw.Next())
                {
                    switch (rw.FieldID)
                    {
                        case 0: rw.Field(ref Value.version, "version"); break;
                        case 1: rw.Items(ref parametersRecords, "parameters", ParameterItem); break;
                        case 2: rw.Items(ref parameterLayoutRecords, "parameterLayout", LayoutRecord.Item); break;
                        case 3: rw.Items(ref nodesRecords, "nodes", NodeRecord.Item); break;
                        case 4: rw.Items(ref edgesRecords, "edges", EdgeRecord.Item); break;
                        case 5: rw.Items(ref functionsRecords, "functions", FunctionRecord.Item); break;
                        case 6: rw.Items(ref sourcesRecords, "sources", SourceRecord.Item); break;
                        case 7: rw.Items(ref notesRecords, "notes", NoteRecord.Item); break;
                        case 8: rw.Items(ref groupsRecords, "groups", GroupRecord.Item); break;
                        case 9: rw.Items(ref subGraphsRecords, "subGraphs", SubGraphRecord.Item); break;
                        default: rw.EndWrite(); break;
                    }
                }
            }
            internal static readonly RecordSchema<GraphRecord> Schema =
                StorageApi.CreateSchema<GraphRecord>(_ => new GraphRecord(CreateV1()));
        }

        internal sealed class NodeRecord : ITransferable, IStorageExtensible
        {
            public ExtensionData Extensions { get; set; }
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

            internal static readonly TransferItem<NodeRecord> Item =
                (ReadWriter rw, ref NodeRecord value) => rw.Value(ref value, Schema);
            public void Transfer(ReadWriter rw)
            {
                rw.Record("whimtex.graph-node", "recordVersion");
                rw.DefineVersion(3, 3);
                ulong present = 0;
                while (rw.Next())
                {
                    if ((uint)rw.FieldID < 64) present |= 1UL << rw.FieldID;
                    switch (rw.FieldID)
                    {
                        case 0: rw.Field(ref Value.id, "id"); break;
                        case 1: OwnerStorage.Enum(rw, ref Value.kind, "kind"); break;
                        case 2: OwnerStorage.Field(rw, ref Value.position, "position"); break;
                        case 3: OwnerStorage.Enum(rw, ref Value.valueType, "valueType"); break;
                        case 4: rw.Field(ref literalRecords, "literal", ShaderParameter.StorageRecord.Schema); break;
                        case 5: rw.Items(ref Value.matrixRows, "matrixRows", VectorItem); break;
                        case 6: OwnerStorage.Enum(rw, ref Value.constant, "constant"); break;
                        case 7: rw.Field(ref Value.swizzle, "swizzle"); break;
                        case 8: rw.Field(ref Value.expression, "expression"); break;
                        case 9: rw.Field(ref Value.loopPartnerId, "loopPartnerId"); break;
                        case 10: rw.Field(ref Value.parameterId, "parameterId"); break;
                        case 11: rw.Field(ref Value.option, "option"); break;
                        case 12: OwnerStorage.Enum(rw, ref Value.filterQuality, "filterQuality"); break;
                        case 13: rw.Field(ref Value.floorPredicate, "floorPredicate"); break;
                        case 14: rw.Field(ref Value.adaptiveSharpen, "adaptiveSharpen"); break;
                        case 15: rw.Field(ref Value.kuwaharaHighPrecision, "kuwaharaHighPrecision"); break;
                        case 16: rw.Field(ref Value.paletteKeys, "paletteKeys"); break;
                        case 17: rw.Field(ref Value.rangeLuminance, "rangeLuminance"); break;
                        case 18: rw.Items(ref switchCasesRecords, "switchCases", SwitchCaseRecord.Item); break;
                        case 19: OwnerStorage.Enum(rw, ref Value.fractal, "fractal"); break;
                        case 20: OwnerStorage.Enum(rw, ref Value.noiseDimensions, "noiseDimensions"); break;
                        case 21: OwnerStorage.Enum(rw, ref Value.noiseDistribution, "noiseDistribution"); break;
                        case 22: OwnerStorage.Enum(rw, ref Value.noiseMetric, "noiseMetric"); break;
                        case 23: OwnerStorage.Enum(rw, ref Value.noiseOutput, "noiseOutput"); break;
                        case 24: rw.Field(ref Value.noiseFiltering, "noiseFiltering"); break;
                        case 25: rw.Field(ref Value.noisePeriodic, "noisePeriodic"); break;
                        case 26: rw.Field(ref Value.scatterPeriodic, "scatterPeriodic"); break;
                        case 27: rw.Field(ref Value.halftoneFixedShape, "halftoneFixedShape"); break;
                        case 28: rw.Field(ref Value.halftoneInverted, "halftoneInverted"); break;
                        case 29: rw.Field(ref Value.noiseInverted, "noiseInverted"); break;
                        case 30: rw.Field(ref Value.causticsWhiteBalance, "causticsWhiteBalance"); break;
                        case 31: OwnerStorage.Enum(rw, ref Value.inputAngleUnit, "inputAngleUnit"); break;
                        case 32: OwnerStorage.Enum(rw, ref Value.outputAngleUnit, "outputAngleUnit"); break;
                        case 33: OwnerStorage.Enum(rw, ref Value.rotationOrder, "rotationOrder"); break;
                        case 34: OwnerStorage.Enum(rw, ref Value.inputColorSpace, "inputColorSpace"); break;
                        case 35: OwnerStorage.Enum(rw, ref Value.outputColorSpace, "outputColorSpace"); break;
                        case 36: OwnerStorage.Enum(rw, ref Value.channel, "channel"); break;
                        case 37: OwnerStorage.Enum(rw, ref Value.derivative, "derivative"); break;
                        case 38: OwnerStorage.Enum(rw, ref Value.heightSource, "heightSource"); break;
                        case 39: rw.Field(ref Value.hdr, "hdr"); break;
                        case 40: OwnerStorage.Enum(rw, ref Value.wrap, "wrap"); break;
                        case 41: OwnerStorage.Enum(rw, ref Value.filter, "filter"); break;
                        case 42: OwnerStorage.Enum(rw, ref Value.bufferResolution, "bufferResolution"); break;
                        case 43: rw.Field(ref Value.bufferSize, "bufferSize"); break;
                        case 44: rw.Items(ref inputsRecords, "inputs", InputRecord.Item); break;
                        case 45: rw.Field(ref Value.functionId, "functionId"); break;
                        case 46: rw.Field(ref Value.subGraphId, "subGraphId"); break;
                        case 47: OwnerStorage.Field(rw, ref Value.codeSize, "codeSize"); break;
                        case 48: rw.Field(ref Value.codeExpanded, "codeExpanded"); break;
                        case 49: rw.Field(ref Value.previewExpanded, "previewExpanded"); break;
                        case 50: rw.Field(ref Value.previewHeight, "previewHeight"); break;
                        case 51: rw.Field(ref Value.previewOutput, "previewOutput"); break;
                        case 52: rw.Field(ref Value.userColor, "userColor"); break;
                        case 53: rw.Field(ref Value.dropdownName, "dropdownName"); break;
                        case 54: rw.Field(ref Value.dropdownDefault, "dropdownDefault"); break;
                        case 55: rw.Items(ref dropdownOptionsRecords, "dropdownOptions", DropdownOptionRecord.Item); break;
                        case 56: rw.Items(ref dropdownSelectionsRecords, "dropdownSelections", DropdownSelectionRecord.Item); break;
                        case 57: rw.Field(ref Value.portsCollapsed, "portsCollapsed"); break;
                        default: rw.EndWrite(); break;
                    }
                }
                if (rw.IsPreparing) return;
                if (rw.IsReading) ApplyNodeDefaultsV1(Value, present);
            }
            internal static readonly RecordSchema<NodeRecord> Schema =
                StorageApi.CreateSchema<NodeRecord>(_ => new NodeRecord(CreateV1()));
        }

        internal sealed class DropdownOptionRecord : ITransferable, IStorageExtensible
        {
            public ExtensionData Extensions { get; set; }
            internal readonly ShaderGraphDropdownOption Value;
            internal DropdownOptionRecord(ShaderGraphDropdownOption value) { Value = value; }
            internal static readonly TransferItem<DropdownOptionRecord> Item = (ReadWriter rw, ref DropdownOptionRecord value) => rw.Value(ref value, Schema);
            public void Transfer(ReadWriter rw)
            {
                rw.Record("whimtex.graph-dropdown-option", "recordVersion");
                rw.DefineVersion(1, 1);
                while (rw.Next()) switch (rw.FieldID)
                {
                    case 0: rw.Field(ref Value.id, "id"); break;
                    case 1: rw.Field(ref Value.name, "name"); break;
                    default: rw.EndWrite(); break;
                }
            }
            static readonly RecordSchema<DropdownOptionRecord> Schema =
                StorageApi.CreateSchema<DropdownOptionRecord>(_ => new DropdownOptionRecord(new() { id = null, name = null }));
        }

        internal sealed class DropdownSelectionRecord : ITransferable, IStorageExtensible
        {
            public ExtensionData Extensions { get; set; }
            internal readonly ShaderGraphDropdownSelection Value;
            internal DropdownSelectionRecord(ShaderGraphDropdownSelection value) { Value = value; }
            internal static readonly TransferItem<DropdownSelectionRecord> Item = (ReadWriter rw, ref DropdownSelectionRecord value) => rw.Value(ref value, Schema);
            public void Transfer(ReadWriter rw)
            {
                rw.Record("whimtex.graph-dropdown-selection", "recordVersion");
                rw.DefineVersion(1, 1);
                while (rw.Next()) switch (rw.FieldID)
                {
                    case 0: rw.Field(ref Value.nodeId, "nodeId"); break;
                    case 1: rw.Field(ref Value.optionId, "optionId"); break;
                    default: rw.EndWrite(); break;
                }
            }
            static readonly RecordSchema<DropdownSelectionRecord> Schema =
                StorageApi.CreateSchema<DropdownSelectionRecord>(_ => new DropdownSelectionRecord(new()));
        }

        internal sealed class InputRecord : ITransferable, IStorageExtensible
        {
            public ExtensionData Extensions { get; set; }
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
            internal static readonly TransferItem<InputRecord> Item =
                (ReadWriter rw, ref InputRecord value) => rw.Value(ref value, Schema);
            public void Transfer(ReadWriter rw)
            {
                rw.Record("whimtex.graph-input", "recordVersion");
                rw.DefineVersion(1, 1);
                while (rw.Next())
                {
                    switch (rw.FieldID)
                    {
                        case 0: rw.Field(ref Value.port, "port"); break;
                        case 1: OwnerStorage.Enum(rw, ref Value.type, "type"); break;
                        case 2: OwnerStorage.Field(rw, ref Value.value, "value"); break;
                        case 3: OwnerStorage.Enum(rw, ref Value.source, "source"); break;
                        case 4: rw.Field(ref resourceRecords, "resource", ShaderParameter.StorageRecord.Schema); break;
                        default: rw.EndWrite(); break;
                    }
                }
            }
            internal static readonly RecordSchema<InputRecord> Schema =
                StorageApi.CreateSchema<InputRecord>(_ => new InputRecord(CreateV1()));
        }

        internal sealed class EdgeRecord : ITransferable, IStorageExtensible
        {
            public ExtensionData Extensions { get; set; }
            internal ShaderGraphEdge Value;
            internal EdgeRecord(ShaderGraphEdge value) { Value = value; }
            static ShaderGraphEdge CreateV1() => new ShaderGraphEdge
            {
                outputPort = "Out",
                outputNode = default,
                inputNode = default,
                inputPort = default
            };
            internal static readonly TransferItem<EdgeRecord> Item =
                (ReadWriter rw, ref EdgeRecord value) => rw.Value(ref value, Schema);
            public void Transfer(ReadWriter rw)
            {
                rw.Record("whimtex.graph-edge", "recordVersion");
                rw.DefineVersion(1, 1);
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
            internal static readonly RecordSchema<EdgeRecord> Schema =
                StorageApi.CreateSchema<EdgeRecord>(_ => new EdgeRecord(CreateV1()));
        }

        internal sealed class NoteRecord : ITransferable, IStorageExtensible
        {
            public ExtensionData Extensions { get; set; }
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
            internal static readonly TransferItem<NoteRecord> Item =
                (ReadWriter rw, ref NoteRecord value) => rw.Value(ref value, Schema);
            public void Transfer(ReadWriter rw)
            {
                rw.Record("whimtex.graph-note", "recordVersion");
                rw.DefineVersion(1, 1);
                while (rw.Next())
                {
                    switch (rw.FieldID)
                    {
                        case 0: rw.Field(ref Value.id, "id"); break;
                        case 1: rw.Field(ref Value.title, "title"); break;
                        case 2: rw.Field(ref Value.contents, "contents"); break;
                        case 3: OwnerStorage.Field(rw, ref Value.position, "position"); break;
                        case 4: OwnerStorage.Field(rw, ref Value.size, "size"); break;
                        case 5: rw.Field(ref Value.theme, "theme"); break;
                        case 6: rw.Field(ref Value.fontSize, "fontSize"); break;
                        case 7: OwnerStorage.Field(rw, ref Value.hueShift, "hueShift"); break;
                        default: rw.EndWrite(); break;
                    }
                }
            }
            internal static readonly RecordSchema<NoteRecord> Schema =
                StorageApi.CreateSchema<NoteRecord>(_ => new NoteRecord(CreateV1()));
        }

        internal sealed class GroupRecord : ITransferable, IStorageExtensible
        {
            public ExtensionData Extensions { get; set; }
            internal ShaderGraphGroup Value;
            internal GroupRecord(ShaderGraphGroup value) { Value = value; }
            static ShaderGraphGroup CreateV1() => new ShaderGraphGroup
            {
                id = null,
                title = "Group",
                position = default,
                elements = new List<string>()
            };
            internal static readonly TransferItem<GroupRecord> Item =
                (ReadWriter rw, ref GroupRecord value) => rw.Value(ref value, Schema);
            public void Transfer(ReadWriter rw)
            {
                rw.Record("whimtex.graph-group", "recordVersion");
                rw.DefineVersion(1, 1);
                while (rw.Next())
                {
                    switch (rw.FieldID)
                    {
                        case 0: rw.Field(ref Value.id, "id"); break;
                        case 1: rw.Field(ref Value.title, "title"); break;
                        case 2: OwnerStorage.Field(rw, ref Value.position, "position"); break;
                        case 3: StringList(rw, ref Value.elements, "elements"); break;
                        default: rw.EndWrite(); break;
                    }
                }
            }
            internal static readonly RecordSchema<GroupRecord> Schema =
                StorageApi.CreateSchema<GroupRecord>(_ => new GroupRecord(CreateV1()));
        }

        internal sealed class LayoutRecord : ITransferable, IStorageExtensible
        {
            public ExtensionData Extensions { get; set; }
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
            internal static readonly TransferItem<LayoutRecord> Item =
                (ReadWriter rw, ref LayoutRecord value) => rw.Value(ref value, Schema);
            public void Transfer(ReadWriter rw)
            {
                rw.Record("whimtex.graph-parameter-layout", "recordVersion");
                rw.DefineVersion(1, 1);
                while (rw.Next())
                {
                    switch (rw.FieldID)
                    {
                        case 0: rw.Field(ref Value.id, "id"); break;
                        case 1: rw.Field(ref Value.parameterId, "parameterId"); break;
                        case 2: OwnerStorage.Enum(rw, ref Value.kind, "kind"); break;
                        case 3: rw.Field(ref Value.containerId, "containerId"); break;
                        case 4: rw.Field(ref Value.title, "title"); break;
                        case 5: rw.Field(ref Value.hideTitle, "hideTitle"); break;
                        case 6: rw.Field(ref Value.headerParameterId, "headerParameterId"); break;
                        case 7: rw.Items(ref childrenRecords, "children", LayoutRecord.Item); break;
                        default: rw.EndWrite(); break;
                    }
                }
            }
            internal static readonly RecordSchema<LayoutRecord> Schema =
                StorageApi.CreateSchema<LayoutRecord>(_ => new LayoutRecord(CreateV1()));
        }

        internal sealed class SwitchCaseRecord : ITransferable, IStorageExtensible
        {
            public ExtensionData Extensions { get; set; }
            internal ShaderGraphSwitchCase Value;
            internal SwitchCaseRecord(ShaderGraphSwitchCase value) { Value = value; }
            static ShaderGraphSwitchCase CreateV1() => new ShaderGraphSwitchCase
            {
                port = null,
                comparison = ShaderGraphComparison.Equal,
                threshold = default
            };
            internal static readonly TransferItem<SwitchCaseRecord> Item =
                (ReadWriter rw, ref SwitchCaseRecord value) => rw.Value(ref value, Schema);
            public void Transfer(ReadWriter rw)
            {
                rw.Record("whimtex.graph-switch-case", "recordVersion");
                rw.DefineVersion(1, 1);
                while (rw.Next())
                {
                    switch (rw.FieldID)
                    {
                        case 0: rw.Field(ref Value.port, "port"); break;
                        case 1: OwnerStorage.Enum(rw, ref Value.comparison, "comparison"); break;
                        case 2: OwnerStorage.Field(rw, ref Value.threshold, "threshold"); break;
                        default: rw.EndWrite(); break;
                    }
                }
            }
            internal static readonly RecordSchema<SwitchCaseRecord> Schema =
                StorageApi.CreateSchema<SwitchCaseRecord>(_ => new SwitchCaseRecord(CreateV1()));
        }

        internal sealed class InterfaceRecord : ITransferable, IStorageExtensible
        {
            public ExtensionData Extensions { get; set; }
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
            internal static readonly TransferItem<InterfaceRecord> Item =
                (ReadWriter rw, ref InterfaceRecord value) => rw.Value(ref value, Schema);
            public void Transfer(ReadWriter rw)
            {
                rw.Record("whimtex.graph-interface", "recordVersion");
                rw.DefineVersion(1, 1);
                while (rw.Next())
                {
                    switch (rw.FieldID)
                    {
                        case 0: rw.Field(ref Value.id, "id"); break;
                        case 1: rw.Field(ref Value.name, "name"); break;
                        case 2: OwnerStorage.Enum(rw, ref Value.type, "type"); break;
                        case 3: OwnerStorage.Field(rw, ref Value.value, "value"); break;
                        case 4: rw.Field(ref Value.uvDefault, "uvDefault"); break;
                        default: rw.EndWrite(); break;
                    }
                }
            }
            internal static readonly RecordSchema<InterfaceRecord> Schema =
                StorageApi.CreateSchema<InterfaceRecord>(_ => new InterfaceRecord(CreateV1()));
        }

        internal sealed class FunctionPortRecord : ITransferable, IStorageExtensible
        {
            public ExtensionData Extensions { get; set; }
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
            internal static readonly TransferItem<FunctionPortRecord> Item =
                (ReadWriter rw, ref FunctionPortRecord value) => rw.Value(ref value, Schema);
            public void Transfer(ReadWriter rw)
            {
                rw.Record("whimtex.graph-function-port", "recordVersion");
                rw.DefineVersion(1, 1);
                while (rw.Next())
                {
                    switch (rw.FieldID)
                    {
                        case 0: rw.Field(ref Value.name, "name"); break;
                        case 1: rw.Field(ref Value.label, "label"); break;
                        case 2: OwnerStorage.Enum(rw, ref Value.type, "type"); break;
                        case 3: OwnerStorage.Enum(rw, ref Value.direction, "direction"); break;
                        case 4: OwnerStorage.Field(rw, ref Value.value, "value"); break;
                        case 5: rw.Field(ref Value.uvDefault, "uvDefault"); break;
                        case 6: rw.Field(ref Value.option, "option"); break;
                        case 7: ConditionField(rw, ref Value.visibleIf, "visibleIf"); break;
                        case 8: rw.Field(ref Value.hasRange, "hasRange"); break;
                        case 9: OwnerStorage.Field(rw, ref Value.minimum, "minimum"); break;
                        case 10: OwnerStorage.Field(rw, ref Value.maximum, "maximum"); break;
                        default: rw.EndWrite(); break;
                    }
                }
            }
            internal static readonly RecordSchema<FunctionPortRecord> Schema =
                StorageApi.CreateSchema<FunctionPortRecord>(_ => new FunctionPortRecord(CreateV1()));
        }

        internal sealed class ConditionRecord : ITransferable, IStorageExtensible
        {
            public ExtensionData Extensions { get; set; }
            internal ShaderEnableCondition Value;
            internal ConditionRecord(ShaderEnableCondition value) { Value = value; }
            static ShaderEnableCondition CreateV1() => new ShaderEnableCondition
            {
                parameter = default,
                notEqual = default,
                value = default
            };
            internal static readonly TransferItem<ConditionRecord> Item =
                (ReadWriter rw, ref ConditionRecord value) => rw.Value(ref value, Schema);
            public void Transfer(ReadWriter rw)
            {
                rw.Record("whimtex.graph-enable-condition", "recordVersion");
                rw.DefineVersion(1, 1);
                while (rw.Next())
                {
                    switch (rw.FieldID)
                    {
                        case 0: rw.Field(ref Value.parameter, "parameter"); break;
                        case 1: rw.Field(ref Value.notEqual, "notEqual"); break;
                        case 2: OwnerStorage.Field(rw, ref Value.value, "value"); break;
                        default: rw.EndWrite(); break;
                    }
                }
            }
            internal static readonly RecordSchema<ConditionRecord> Schema =
                StorageApi.CreateSchema<ConditionRecord>(_ => new ConditionRecord(CreateV1()));
        }

        internal sealed class FunctionRecord : ITransferable, IStorageExtensible
        {
            public ExtensionData Extensions { get; set; }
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
            internal static readonly TransferItem<FunctionRecord> Item =
                (ReadWriter rw, ref FunctionRecord value) => rw.Value(ref value, Schema);
            public void Transfer(ReadWriter rw)
            {
                rw.Record("whimtex.graph-function", "recordVersion");
                rw.DefineVersion(1, 1);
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
                        case 8: OwnerStorage.Enum(rw, ref Value.returnValueType, "returnValueType"); break;
                        case 9: rw.Items(ref portsRecords, "ports", FunctionPortRecord.Item); break;
                        case 10: rw.Items(ref draftPortsRecords, "draftPorts", FunctionPortRecord.Item); break;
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
            internal static readonly RecordSchema<FunctionRecord> Schema =
                StorageApi.CreateSchema<FunctionRecord>(_ => new FunctionRecord(CreateV1()));
        }

        internal sealed class SourceRecord : ITransferable, IStorageExtensible
        {
            public ExtensionData Extensions { get; set; }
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
            internal static readonly TransferItem<SourceRecord> Item =
                (ReadWriter rw, ref SourceRecord value) => rw.Value(ref value, Schema);
            public void Transfer(ReadWriter rw)
            {
                rw.Record("whimtex.graph-source", "recordVersion");
                rw.DefineVersion(1, 1);
                while (rw.Next())
                {
                    switch (rw.FieldID)
                    {
                        case 0: rw.Field(ref Value.id, "id"); break;
                        case 1: rw.Field(ref codeBlock, "codeBlock"); break;
                        case 2: rw.Items(ref includesRecords, "includes", IncludeRecord.Item); break;
                        default: rw.EndWrite(); break;
                    }
                }
            }
            internal static readonly RecordSchema<SourceRecord> Schema =
                StorageApi.CreateSchema<SourceRecord>(_ => new SourceRecord(CreateV1()));
        }

        internal sealed class IncludeRecord : ITransferable, IStorageExtensible
        {
            public ExtensionData Extensions { get; set; }
            internal ShaderGraphInclude Value;
            internal IncludeRecord(ShaderGraphInclude value) { Value = value; }
            static ShaderGraphInclude CreateV1() => new ShaderGraphInclude
            {
                requested = default,
                sourceId = default
            };
            internal static readonly TransferItem<IncludeRecord> Item =
                (ReadWriter rw, ref IncludeRecord value) => rw.Value(ref value, Schema);
            public void Transfer(ReadWriter rw)
            {
                rw.Record("whimtex.graph-include", "recordVersion");
                rw.DefineVersion(1, 1);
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
            internal static readonly RecordSchema<IncludeRecord> Schema =
                StorageApi.CreateSchema<IncludeRecord>(_ => new IncludeRecord(CreateV1()));
        }

        internal sealed class SubGraphRecord : ITransferable, IStorageExtensible
        {
            public ExtensionData Extensions { get; set; }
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
            internal static readonly TransferItem<SubGraphRecord> Item =
                (ReadWriter rw, ref SubGraphRecord value) => rw.Value(ref value, Schema);
            public void Transfer(ReadWriter rw)
            {
                rw.Record("whimtex.graph-subgraph", "recordVersion");
                rw.DefineVersion(1, 1);
                while (rw.Next())
                {
                    switch (rw.FieldID)
                    {
                        case 0: rw.Field(ref Value.id, "id"); break;
                        case 1: rw.Field(ref Value.name, "name"); break;
                        case 2: rw.Items(ref inputsRecords, "inputs", InterfaceRecord.Item); break;
                        case 3: rw.Items(ref outputsRecords, "outputs", InterfaceRecord.Item); break;
                        case 4: rw.Items(ref nodesRecords, "nodes", NodeRecord.Item); break;
                        case 5: rw.Items(ref edgesRecords, "edges", EdgeRecord.Item); break;
                        case 6: rw.Items(ref notesRecords, "notes", NoteRecord.Item); break;
                        case 7: rw.Items(ref groupsRecords, "groups", GroupRecord.Item); break;
                        default: rw.EndWrite(); break;
                    }
                }
            }
            internal static readonly RecordSchema<SubGraphRecord> Schema =
                StorageApi.CreateSchema<SubGraphRecord>(_ => new SubGraphRecord(CreateV1()));
        }

    }
}
