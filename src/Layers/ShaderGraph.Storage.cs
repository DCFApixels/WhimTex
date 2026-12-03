using System;
using System.Collections.Generic;
using DCFApixels.WhimTex.Storage;
using UnityEngine;

namespace DCFApixels.WhimTex
{
    internal static partial class ShaderGraphStorage
    {
        static readonly TransferItem<ShaderParameter.StorageRecord> ParameterItem =
            (ReadWriter rw, ref ShaderParameter.StorageRecord value) => rw.Value(ref value, ShaderParameter.StorageRecord.Schema);
        static readonly TransferItem<Vector4> VectorItem = (ReadWriter rw, ref Vector4 value) => OwnerStorage.Field(rw, ref value);

        static void StringList(ReadWriter rw, ref List<string> values, string name = null)
        {
            if (name != null && rw.PrepareCustomField(name)) return;
            string[] items = rw.IsReading ? null : values?.ToArray();
            rw.Value(ref items);
            if (rw.IsReading) values = items == null ? null : new List<string>(items);
        }
        static void ConditionField(ReadWriter rw, ref ShaderEnableCondition value, string name = null)
        {
            if (name != null && rw.PrepareCustomField(name)) return;
            var record = rw.IsReading ? null : new ConditionRecord(value);
            rw.Value(ref record, ConditionRecord.Schema);
            if (record == null) throw new WhimTexDocumentException("A function-port condition cannot be null.");
            if (rw.IsReading) value = record.Value;
        }
        static R[] CaptureList<T, R>(List<T> values, Func<T, R> capture) where T : class where R : class
        {
            if (values == null) return null;
            var records = new R[values.Count];
            for (int i = 0; i < records.Length; i++) records[i] = values[i] == null ? null : capture(values[i]);
            return records;
        }
        static List<T> RestoreList<T, R>(R[] records, Func<R, T> restore) where T : class where R : class
        {
            if (records == null) return null;
            var values = new List<T>(records.Length);
            foreach (var record in records) values.Add(record == null ? null : restore(record));
            return values;
        }

        // These are storage-v1 defaults, not the defaults for newly created nodes.
        static void ApplyNodeDefaultsV1(ShaderGraphNode node, ulong present)
        {
            bool Missing(int id) => (present & (1UL << id)) == 0;
            if (Missing(11))
                node.option = node.kind switch
                {
                    ShaderGraphNodeKind.CausticsNoise or ShaderGraphNodeKind.Refract or ShaderGraphNodeKind.ColorMask or
                    ShaderGraphNodeKind.ReplaceColor or ShaderGraphNodeKind.PaletteQuantize or
                    ShaderGraphNodeKind.EulerToQuaternion or ShaderGraphNodeKind.QuaternionToEuler => 1,
                    ShaderGraphNodeKind.ChannelMask => 15,
                    ShaderGraphNodeKind.InvertColors => 7,
                    _ => 0
                };
            if (node.kind == ShaderGraphNodeKind.Fractal)
            {
                if (Missing(19)) node.fractal = ShaderGraphFractal.FBm;
                if (Missing(24)) node.noiseFiltering = true;
            }
            if (node.kind == ShaderGraphNodeKind.Caustics)
            {
                if (Missing(42)) node.bufferResolution = ShaderGraphBufferResolution.Custom;
                if (Missing(40)) node.wrap = ShaderGraphWrap.Repeat;
            }
        }

        internal sealed class CaptureContext
        {
            readonly Func<ShaderParameter, ShaderParameter.StorageRecord> parameter;
            readonly Func<string, string> code;
            internal CaptureContext(Func<ShaderParameter, ShaderParameter.StorageRecord> parameter, Func<string, string> code)
            { this.parameter = parameter; this.code = code; }
            ShaderParameter.StorageRecord Parameter(ShaderParameter value) => parameter(value);
            internal GraphRecord Graph(ShaderGraph value)
            {
                if (value == null) return null;
                return new GraphRecord(value)
                {
                    parametersRecords = CaptureList(value.parameters, Parameter),
                    parameterLayoutRecords = CaptureList(value.parameterLayout, Layout),
                    nodesRecords = CaptureList(value.nodes, Node), edgesRecords = CaptureList(value.edges, Edge),
                    functionsRecords = CaptureList(value.functions, Function), sourcesRecords = CaptureList(value.sources, Source),
                    notesRecords = CaptureList(value.notes, Note), groupsRecords = CaptureList(value.groups, Group),
                    subGraphsRecords = CaptureList(value.subGraphs, SubGraph)
                };
            }
            NodeRecord Node(ShaderGraphNode value) => new NodeRecord(value)
            {
                literalRecords = Parameter(value.literal), inputsRecords = CaptureList(value.inputs, Input),
                switchCasesRecords = CaptureList(value.switchCases, item => new SwitchCaseRecord(item)),
                dropdownOptionsRecords = CaptureList(value.dropdownOptions, item => new DropdownOptionRecord(item)),
                dropdownSelectionsRecords = CaptureList(value.dropdownSelections, item => new DropdownSelectionRecord(item))
            };
            InputRecord Input(ShaderGraphInput value) => new InputRecord(value) { resourceRecords = Parameter(value.resource) };
            static EdgeRecord Edge(ShaderGraphEdge value) => new EdgeRecord(value);
            static NoteRecord Note(ShaderGraphNote value) => new NoteRecord(value);
            static GroupRecord Group(ShaderGraphGroup value) => new GroupRecord(value);
            LayoutRecord Layout(ShaderGraphParameterItem value) => new LayoutRecord(value)
                { childrenRecords = CaptureList(value.children, Layout) };
            FunctionRecord Function(ShaderGraphFunction value) => new FunctionRecord(value)
            {
                portsRecords = CaptureList(value.ports, item => new FunctionPortRecord(item)),
                draftPortsRecords = CaptureList(value.draftPorts, item => new FunctionPortRecord(item)),
                bodyBlock = code(value.body), draftBlock = code(value.draft)
            };
            SourceRecord Source(ShaderGraphSource value) => new SourceRecord(value)
                { codeBlock = code(value.code), includesRecords = CaptureList(value.includes, item => new IncludeRecord(item)) };
            SubGraphRecord SubGraph(ShaderGraphSubGraph value) => new SubGraphRecord(value)
            {
                inputsRecords = CaptureList(value.inputs, item => new InterfaceRecord(item)),
                outputsRecords = CaptureList(value.outputs, item => new InterfaceRecord(item)),
                nodesRecords = CaptureList(value.nodes, Node), edgesRecords = CaptureList(value.edges, Edge),
                notesRecords = CaptureList(value.notes, Note), groupsRecords = CaptureList(value.groups, Group)
            };
        }

        internal sealed class RestoreContext
        {
            readonly Action<ShaderParameter.StorageRecord> texture;
            readonly Func<string, string> code;
            internal RestoreContext(Action<ShaderParameter.StorageRecord> texture, Func<string, string> code)
            { this.texture = texture; this.code = code; }
            ShaderParameter Parameter(ShaderParameter.StorageRecord record)
            {
                if (record == null) return null;
                texture(record); return record.Value;
            }
            internal ShaderGraph Graph(GraphRecord record)
            {
                if (record == null) return null;
                var value = record.Value;
                value.parameters = RestoreList(record.parametersRecords, Parameter);
                value.parameterLayout = RestoreList(record.parameterLayoutRecords, Layout);
                value.nodes = RestoreList(record.nodesRecords, Node); value.edges = RestoreList(record.edgesRecords, item => item.Value);
                value.functions = RestoreList(record.functionsRecords, Function); value.sources = RestoreList(record.sourcesRecords, Source);
                value.notes = RestoreList(record.notesRecords, item => item.Value); value.groups = RestoreList(record.groupsRecords, item => item.Value);
                value.subGraphs = RestoreList(record.subGraphsRecords, SubGraph);
                return value;
            }
            ShaderGraphNode Node(NodeRecord record)
            {
                record.Value.literal = Parameter(record.literalRecords);
                record.Value.inputs = RestoreList(record.inputsRecords, Input);
                record.Value.switchCases = RestoreList(record.switchCasesRecords, item => item.Value);
                record.Value.dropdownOptions = RestoreList(record.dropdownOptionsRecords, item => item.Value);
                record.Value.dropdownSelections = RestoreList(record.dropdownSelectionsRecords, item => item.Value);
                return record.Value;
            }
            ShaderGraphInput Input(InputRecord record)
            { record.Value.resource = Parameter(record.resourceRecords); return record.Value; }
            ShaderGraphParameterItem Layout(LayoutRecord record)
            { record.Value.children = RestoreList(record.childrenRecords, Layout); return record.Value; }
            ShaderGraphFunction Function(FunctionRecord record)
            {
                record.Value.ports = RestoreList(record.portsRecords, item => item.Value);
                record.Value.draftPorts = RestoreList(record.draftPortsRecords, item => item.Value);
                record.Value.body = code(record.bodyBlock); record.Value.draft = code(record.draftBlock);
                return record.Value;
            }
            ShaderGraphSource Source(SourceRecord record)
            {
                record.Value.code = code(record.codeBlock);
                record.Value.includes = RestoreList(record.includesRecords, item => item.Value);
                return record.Value;
            }
            ShaderGraphSubGraph SubGraph(SubGraphRecord record)
            {
                var value = record.Value;
                value.inputs = RestoreList(record.inputsRecords, item => item.Value);
                value.outputs = RestoreList(record.outputsRecords, item => item.Value);
                value.nodes = RestoreList(record.nodesRecords, Node); value.edges = RestoreList(record.edgesRecords, item => item.Value);
                value.notes = RestoreList(record.notesRecords, item => item.Value); value.groups = RestoreList(record.groupsRecords, item => item.Value);
                return value;
            }
        }
    }
}
