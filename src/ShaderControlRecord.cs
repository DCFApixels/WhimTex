using StorageApi = DCFApixels.WhimTex.Storage.Storage;
using System;
using System.Collections.Generic;
using DCFApixels.WhimTex.Storage;
using UnityEngine;

namespace DCFApixels.WhimTex
{
    internal sealed class ShaderControlRecord : ITransferable, IStorageExtensible
    {
        public ExtensionData Extensions { get; set; }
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
        internal static void TransferList(ReadWriter rw, ref List<ShaderParameterControl> values, string name = null)
        {
            if (name != null && rw.PrepareCustomField(name)) return;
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
        public void Transfer(ReadWriter rw)
        {
            rw.Record("whimtex.shader-control", "recordVersion");
            rw.DefineVersion(1, 1);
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
                case 12: ContainerRecord.TransferValues(rw, ref Value.containers, "containers"); break;
                case 13: OwnerStorage.Enum(rw, ref Value.type, "type"); break;
                case 14: rw.Field(ref Value.order, "order"); break;
                case 15: rw.Field(ref Value.hasMinimum, "hasMinimum"); break;
                case 16: rw.Field(ref Value.hasMaximum, "hasMaximum"); break;
                case 17: rw.Field(ref Value.softMinimum, "softMinimum"); break;
                case 18: rw.Field(ref Value.softMaximum, "softMaximum"); break;
                case 19: rw.Field(ref Value.cyclicRange, "cyclicRange"); break;
                case 20: OwnerStorage.Field(rw, ref Value.minimum, "minimum"); break;
                case 21: OwnerStorage.Field(rw, ref Value.maximum, "maximum"); break;
                case 22: rw.Field(ref Value.optionNames, "optionNames"); break;
                case 23: rw.Items(ref Value.optionValues, "optionValues", DoubleItem); break;
                case 24: rw.Field(ref Value.valueType, "valueType"); break;
                case 25: rw.Field(ref Value.rgba, "rgba"); break;
                case 26: OwnerStorage.Field(rw, ref Value.valueMinimum, "valueMinimum"); break;
                case 27: OwnerStorage.Field(rw, ref Value.valueMaximum, "valueMaximum"); break;
                case 28: rw.Field(ref Value.visibleIfParameter, "visibleIfParameter"); break;
                case 29: rw.Field(ref Value.visibleIfNotEqual, "visibleIfNotEqual"); break;
                case 30: OwnerStorage.Field(rw, ref Value.visibleIfValue, "visibleIfValue"); break;
                case 31: ConditionRecord.TransferValues(rw, ref Value.enableIf, "enableIf"); break;
                default: rw.EndWrite(); break;
            }
        }
        struct ContainerRecord : ITransferable, IStorageExtensible
        {
            internal ShaderLayoutContainer Value;
            public ExtensionData Extensions { get; set; }
            static readonly TransferItem<ContainerRecord> Item = (ReadWriter rw, ref ContainerRecord record) => rw.Value(ref record, Schema);
            internal static void TransferValues(ReadWriter rw, ref ShaderLayoutContainer[] values, string name = null)
            {
                if (name != null && rw.PrepareCustomField(name)) return;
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
                rw.Record("whimtex.shader-layout-container", "recordVersion");
                rw.DefineVersion(1, 1);
                while(rw.Next()) switch(rw.FieldID)
                {
                    case 0: OwnerStorage.Enum(rw, ref Value.kind, "kind"); break;
                    case 1: rw.Field(ref Value.id, "id"); break;
                    case 2: rw.Field(ref Value.title, "title"); break;
                    case 3: rw.Field(ref Value.headerParameter, "headerParameter"); break;
                    default: rw.EndWrite(); break;
                }
            }
            static readonly RecordSchema<ContainerRecord> Schema =
                StorageApi.CreateSchema<ContainerRecord>(_ => default);
        }
        struct ConditionRecord : ITransferable, IStorageExtensible
        {
            internal ShaderEnableCondition Value;
            public ExtensionData Extensions { get; set; }
            static readonly TransferItem<ConditionRecord> Item = (ReadWriter rw, ref ConditionRecord record) => rw.Value(ref record, Schema);
            internal static void TransferValues(ReadWriter rw, ref ShaderEnableCondition[] values, string name = null)
            {
                if (name != null && rw.PrepareCustomField(name)) return;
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
                rw.Record("whimtex.shader-enable-condition", "recordVersion");
                rw.DefineVersion(1, 1);
                while(rw.Next()) switch(rw.FieldID)
                {
                    case 0: rw.Field(ref Value.parameter, "parameter"); break;
                    case 1: rw.Field(ref Value.notEqual, "notEqual"); break;
                    case 2: OwnerStorage.Field(rw, ref Value.value, "value"); break;
                    default: rw.EndWrite(); break;
                }
            }
            static readonly RecordSchema<ConditionRecord> Schema =
                StorageApi.CreateSchema<ConditionRecord>(_ => default);
        }
        static readonly RecordSchema<ShaderControlRecord> Schema =
            StorageApi.CreateSchema<ShaderControlRecord>(_ => new ShaderControlRecord(CreateV1()));
    }
}
