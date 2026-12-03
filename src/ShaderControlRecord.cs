using System;
using System.Collections.Generic;
using DCFApixels.WhimTex.Storage;
using UnityEngine;

namespace DCFApixels.WhimTex
{
    internal sealed class ShaderControlRecord : StorageObject
    {
        internal ShaderParameterControl Value;
        ShaderControlRecord(ShaderParameterControl value) { Value = value; }
        static ShaderParameterControl CreateV1() => new ShaderParameterControl
        {
            tooltip = null,
            label = null,
            previewFunction = null,
            previewParameters = Array.Empty<string>(),
            headers = Array.Empty<string>(),
            helpBoxes = Array.Empty<string>(),
            hidden = false,
            seed = false,
            inGroup = false,
            groupId = 0,
            groupTitle = null,
            groupHeaderParameter = null,
            containers = Array.Empty<ShaderLayoutContainer>(),
            type = ShaderParameterType.Float,
            order = 0,
            hasMinimum = false,
            hasMaximum = false,
            softMinimum = false,
            softMaximum = false,
            cyclicRange = false,
            minimum = 0,
            maximum = 0,
            optionNames = Array.Empty<string>(),
            optionValues = Array.Empty<double>(),
            valueType = null,
            rgba = false,
            valueMinimum = 0,
            valueMaximum = 0,
            visibleIfParameter = null,
            visibleIfNotEqual = false,
            visibleIfValue = 0,
            enableIf = Array.Empty<ShaderEnableCondition>()
        };
        static readonly TransferItem<double> DoubleItem = (ReadWriter rw, ref double value) => OwnerStorage.Field(rw, ref value);
        static readonly TransferItem<ShaderControlRecord> Item = (ReadWriter rw, ref ShaderControlRecord value) => rw.Value(ref value, Schema);
        static readonly RecordSchema<ShaderControlRecord> Schema = new RecordSchema<ShaderControlRecord>(
            "whimtex.shader-control", _ => new ShaderControlRecord(CreateV1()), new[] { new RecordLayout(1, 1,
                new FieldKey(0, "tooltip"),
                new FieldKey(1, "label"),
                new FieldKey(2, "previewFunction"),
                new FieldKey(3, "previewParameters"),
                new FieldKey(4, "headers"),
                new FieldKey(5, "helpBoxes"),
                new FieldKey(6, "hidden"),
                new FieldKey(7, "seed"),
                new FieldKey(8, "inGroup"),
                new FieldKey(9, "groupId"),
                new FieldKey(10, "groupTitle"),
                new FieldKey(11, "groupHeaderParameter"),
                new FieldKey(12, "containers"),
                new FieldKey(13, "type"),
                new FieldKey(14, "order"),
                new FieldKey(15, "hasMinimum"),
                new FieldKey(16, "hasMaximum"),
                new FieldKey(17, "softMinimum"),
                new FieldKey(18, "softMaximum"),
                new FieldKey(19, "cyclicRange"),
                new FieldKey(20, "minimum"),
                new FieldKey(21, "maximum"),
                new FieldKey(22, "optionNames"),
                new FieldKey(23, "optionValues"),
                new FieldKey(24, "valueType"),
                new FieldKey(25, "rgba"),
                new FieldKey(26, "valueMinimum"),
                new FieldKey(27, "valueMaximum"),
                new FieldKey(28, "visibleIfParameter"),
                new FieldKey(29, "visibleIfNotEqual"),
                new FieldKey(30, "visibleIfValue"),
                new FieldKey(31, "enableIf")) });
        internal static void TransferList(ReadWriter rw, ref List<ShaderParameterControl> values)
        {
            ShaderControlRecord[] records = null;
            if (!rw.IsReading && values != null)
            {
                records = new ShaderControlRecord[values.Count];
                for(int i=0;i<records.Length;i++) records[i] = values[i] == null ? null : new ShaderControlRecord(values[i]);
            }
            rw.Items(ref records, Item);
            if (rw.IsReading)
            {
                values = records == null ? null : new List<ShaderParameterControl>(records.Length);
                if (records != null) foreach(var record in records) values.Add(record?.Value);
            }
        }
        public override void Transfer(ReadWriter rw)
        {
            while(rw.Next()) switch(rw.FieldID)
            {
                case 0: rw.Field(ref Value.tooltip, "tooltip"); break;
                case 1: rw.Field(ref Value.label, "label"); break;
                case 2: rw.Field(ref Value.previewFunction, "previewFunction"); break;
                case 3: rw.Field(ref Value.previewParameters, "previewParameters"); break;
                case 4: rw.Field(ref Value.headers, "headers"); break;
                case 5: rw.Field(ref Value.helpBoxes, "helpBoxes"); break;
                case 6: rw.Field(ref Value.hidden, "hidden"); break;
                case 7: rw.Field(ref Value.seed, "seed"); break;
                case 8: rw.Field(ref Value.inGroup, "inGroup"); break;
                case 9: rw.Field(ref Value.groupId, "groupId"); break;
                case 10: rw.Field(ref Value.groupTitle, "groupTitle"); break;
                case 11: rw.Field(ref Value.groupHeaderParameter, "groupHeaderParameter"); break;
                case 12: ContainerRecord.TransferValues(rw, ref Value.containers); break;
                case 13: OwnerStorage.Enum(rw, ref Value.type); break;
                case 14: rw.Field(ref Value.order, "order"); break;
                case 15: rw.Field(ref Value.hasMinimum, "hasMinimum"); break;
                case 16: rw.Field(ref Value.hasMaximum, "hasMaximum"); break;
                case 17: rw.Field(ref Value.softMinimum, "softMinimum"); break;
                case 18: rw.Field(ref Value.softMaximum, "softMaximum"); break;
                case 19: rw.Field(ref Value.cyclicRange, "cyclicRange"); break;
                case 20: OwnerStorage.Field(rw, ref Value.minimum); break;
                case 21: OwnerStorage.Field(rw, ref Value.maximum); break;
                case 22: rw.Field(ref Value.optionNames, "optionNames"); break;
                case 23: rw.Items(ref Value.optionValues, DoubleItem); break;
                case 24: rw.Field(ref Value.valueType, "valueType"); break;
                case 25: rw.Field(ref Value.rgba, "rgba"); break;
                case 26: OwnerStorage.Field(rw, ref Value.valueMinimum); break;
                case 27: OwnerStorage.Field(rw, ref Value.valueMaximum); break;
                case 28: rw.Field(ref Value.visibleIfParameter, "visibleIfParameter"); break;
                case 29: rw.Field(ref Value.visibleIfNotEqual, "visibleIfNotEqual"); break;
                case 30: OwnerStorage.Field(rw, ref Value.visibleIfValue); break;
                case 31: ConditionRecord.TransferValues(rw, ref Value.enableIf); break;
                default: rw.EndWrite(); break;
            }
        }
        struct ContainerRecord : ITransferable
        {
            internal ShaderLayoutContainer Value;
            public ExtensionData Storage { get; set; }
            static readonly RecordSchema<ContainerRecord> Schema = new RecordSchema<ContainerRecord>("whimtex.shader-layout-container", _ => default,
                new[] { new RecordLayout(1,1, new FieldKey(0, "kind"), new FieldKey(1, "id"), new FieldKey(2, "title"), new FieldKey(3, "headerParameter")) });
            static readonly TransferItem<ContainerRecord> Item = (ReadWriter rw, ref ContainerRecord record) => rw.Value(ref record, Schema);
            internal static void TransferValues(ReadWriter rw, ref ShaderLayoutContainer[] values)
            {
                ContainerRecord[] records = null;
                if(!rw.IsReading && values != null)
                {
                    records = new ContainerRecord[values.Length];
                    for(int i=0;i<records.Length;i++) records[i].Value=values[i];
                }
                rw.Items(ref records, Item);
                if(rw.IsReading)
                {
                    values=records==null ? null : new ShaderLayoutContainer[records.Length];
                    if(records!=null) for(int i=0;i<records.Length;i++) values[i]=records[i].Value;
                }
            }
            public void Transfer(ReadWriter rw)
            {
                while(rw.Next()) switch(rw.FieldID)
                {
                    case 0: OwnerStorage.Enum(rw, ref Value.kind); break;
                    case 1: rw.Field(ref Value.id, "id"); break;
                    case 2: rw.Field(ref Value.title, "title"); break;
                    case 3: rw.Field(ref Value.headerParameter, "headerParameter"); break;
                    default: rw.EndWrite(); break;
                }
            }
        }
        struct ConditionRecord : ITransferable
        {
            internal ShaderEnableCondition Value;
            public ExtensionData Storage { get; set; }
            static readonly RecordSchema<ConditionRecord> Schema = new RecordSchema<ConditionRecord>("whimtex.shader-enable-condition", _ => default,
                new[] { new RecordLayout(1,1, new FieldKey(0, "parameter"), new FieldKey(1, "notEqual"), new FieldKey(2, "value")) });
            static readonly TransferItem<ConditionRecord> Item = (ReadWriter rw, ref ConditionRecord record) => rw.Value(ref record, Schema);
            internal static void TransferValues(ReadWriter rw, ref ShaderEnableCondition[] values)
            {
                ConditionRecord[] records = null;
                if(!rw.IsReading && values != null)
                {
                    records = new ConditionRecord[values.Length];
                    for(int i=0;i<records.Length;i++) records[i].Value=values[i];
                }
                rw.Items(ref records, Item);
                if(rw.IsReading)
                {
                    values=records==null ? null : new ShaderEnableCondition[records.Length];
                    if(records!=null) for(int i=0;i<records.Length;i++) values[i]=records[i].Value;
                }
            }
            public void Transfer(ReadWriter rw)
            {
                while(rw.Next()) switch(rw.FieldID)
                {
                    case 0: rw.Field(ref Value.parameter, "parameter"); break;
                    case 1: rw.Field(ref Value.notEqual, "notEqual"); break;
                    case 2: OwnerStorage.Field(rw, ref Value.value); break;
                    default: rw.EndWrite(); break;
                }
            }
        }
    }
}
