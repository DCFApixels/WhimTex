using StorageApi = DCFApixels.WhimTex.Storage.Storage;
using System;
using DCFApixels.WhimTex.Storage;
using UnityEngine;

namespace DCFApixels.WhimTex
{
    public sealed partial class WhimTexGradient
    {
        internal sealed class StorageRecord : ITransferable, IStorageExtensible
        {
            public ExtensionData Extensions { get; set; }
            internal WhimTexGradient Value;
            internal StorageRecord(WhimTexGradient value) { Value = value; }
            internal static WhimTexGradient CreatePatternV1()
            {
                var value = CreateWhiteToBlackV1();
                value.colorMode = WhimTexGradientColorMode.Linear;
                return value;
            }
            internal static WhimTexGradient CreateWhiteToBlackV1()
            {
                var value = CreateV1();
                value.colors = new[] { new ColorStop(Color.white, 0), new ColorStop(Color.black, 1) };
                return value;
            }
            internal static WhimTexGradient CreateV1() => new WhimTexGradient
            {
                colors = new[] { new ColorStop(Color.black, 0), new ColorStop(Color.white, 1) },
                alphas = new[] { new AlphaStop(1, 0), new AlphaStop(1, 1) },
                colorMode = WhimTexGradientColorMode.Perceptual, interpolation = WhimTexGradientInterpolation.Balanced,
                huePath = WhimTexGradientHuePath.Shortest, chromaCorrection = 0, wrapMode = WhimTexGradientWrapMode.Clamp,
                colorSpace = ColorSpace.Gamma, smoothness = 1, customKeys = null, customCurveFormat = 0,
                customColorMode = WhimTexGradientColorMode.Perceptual, customApproximationError = 0
            };
            internal static void TransferValue(ReadWriter rw, ref WhimTexGradient value, string name = null)
            {
                if (name != null && rw.PrepareCustomField(name)) return;
                var record = rw.IsReading || value == null ? null : new StorageRecord(value);
                rw.Value(ref record, Schema);
                if (rw.IsReading) value = record?.Value;
            }
            public void Transfer(ReadWriter rw)
            {
                rw.Record("whimtex.color-ramp", "recordVersion");
                rw.DefineVersion(1, 1);
                while (rw.Next())
                    switch (rw.FieldID)
                    {
                        case 0: ColorRecord.TransferArray(rw, ref Value.colors, "colors"); break;
                        case 1: AlphaRecord.TransferArray(rw, ref Value.alphas, "alphas"); break;
                        case 2: OwnerStorage.Enum(rw, ref Value.colorMode, "colorMode"); break;
                        case 3: OwnerStorage.Enum(rw, ref Value.interpolation, "interpolation"); break;
                        case 4: OwnerStorage.Enum(rw, ref Value.huePath, "huePath"); break;
                        case 5: OwnerStorage.Field(rw, ref Value.chromaCorrection, "chromaCorrection"); break;
                        case 6: OwnerStorage.Enum(rw, ref Value.wrapMode, "wrapMode"); break;
                        case 7: OwnerStorage.Enum(rw, ref Value.colorSpace, "colorSpace"); break;
                        case 8: OwnerStorage.Field(rw, ref Value.smoothness, "smoothness"); break;
                        case 9: KeyRecord.TransferArray(rw, ref Value.customKeys, "customKeys"); break;
                        case 10: rw.Field(ref Value.customCurveFormat, "customCurveFormat"); break;
                        case 11: OwnerStorage.Enum(rw, ref Value.customColorMode, "customColorMode"); break;
                        case 12: OwnerStorage.Field(rw, ref Value.customApproximationError, "customApproximationError"); break;
                        default: rw.EndWrite(); break;
                    }
                if (rw.IsPreparing) return;
                if (Value.colors == null || Value.alphas == null)
                    throw new WhimTexDocumentException("Gradient stop arrays cannot be null.");
                if (rw.IsReading) Value.OnAfterDeserialize();
                WhimTexDocumentJson.ValidateGradientStorage(Value);
            }
            internal static readonly RecordSchema<StorageRecord> Schema =
                StorageApi.CreateSchema<StorageRecord>(_ => new StorageRecord(CreateV1()));
        }
        struct ColorRecord : ITransferable, IStorageExtensible
        {
            internal ColorStop Value;
            public ExtensionData Extensions { get; set; }
            static readonly TransferItem<ColorRecord> Item = (ReadWriter rw, ref ColorRecord value) => rw.Value(ref value, Schema);
            internal static void TransferArray(ReadWriter rw, ref ColorStop[] values, string name = null)
            {
                if (name != null && rw.PrepareCustomField(name)) return;
                ColorRecord[] records = null;
                if (!rw.IsReading && values != null)
                {
                    if (values.Length > 65536) throw new WhimTexDocumentException("Too many gradient keys.");
                    records = new ColorRecord[values.Length];
                    for (int i = 0; i < values.Length; i++) records[i].Value = values[i];
                }
                rw.Items(ref records, Item);
                if (rw.IsReading)
                {
                    if (records != null && records.Length > 65536) throw new WhimTexDocumentException("Too many gradient keys.");
                    values = records == null ? null : new ColorStop[records.Length];
                    if (records != null) for (int i = 0; i < records.Length; i++) values[i] = records[i].Value;
                }
            }
            public void Transfer(ReadWriter rw)
            {
                rw.Record("whimtex.ramp-colorrecord", "recordVersion");
                rw.DefineVersion(1, 1);
                while (rw.Next())
                    switch (rw.FieldID)
                    {
                        case 0: OwnerStorage.Field(rw, ref Value.color, "color"); break;
                        case 1: OwnerStorage.Field(rw, ref Value.time, "time"); break;
                        case 2: OwnerStorage.Field(rw, ref Value.midpoint, "midpoint"); break;
                        default: rw.EndWrite(); break;
                    }
            }
            static readonly RecordSchema<ColorRecord> Schema =
                StorageApi.CreateSchema<ColorRecord>(_ => default);
        }
        struct AlphaRecord : ITransferable, IStorageExtensible
        {
            internal AlphaStop Value;
            public ExtensionData Extensions { get; set; }
            static readonly TransferItem<AlphaRecord> Item = (ReadWriter rw, ref AlphaRecord value) => rw.Value(ref value, Schema);
            internal static void TransferArray(ReadWriter rw, ref AlphaStop[] values, string name = null)
            {
                if (name != null && rw.PrepareCustomField(name)) return;
                AlphaRecord[] records = null;
                if (!rw.IsReading && values != null)
                {
                    if (values.Length > 65536) throw new WhimTexDocumentException("Too many gradient keys.");
                    records = new AlphaRecord[values.Length];
                    for (int i = 0; i < values.Length; i++) records[i].Value = values[i];
                }
                rw.Items(ref records, Item);
                if (rw.IsReading)
                {
                    if (records != null && records.Length > 65536) throw new WhimTexDocumentException("Too many gradient keys.");
                    values = records == null ? null : new AlphaStop[records.Length];
                    if (records != null) for (int i = 0; i < records.Length; i++) values[i] = records[i].Value;
                }
            }
            public void Transfer(ReadWriter rw)
            {
                rw.Record("whimtex.ramp-alpharecord", "recordVersion");
                rw.DefineVersion(1, 1);
                while (rw.Next())
                    switch (rw.FieldID)
                    {
                        case 0: OwnerStorage.Field(rw, ref Value.alpha, "alpha"); break;
                        case 1: OwnerStorage.Field(rw, ref Value.time, "time"); break;
                        case 2: OwnerStorage.Field(rw, ref Value.midpoint, "midpoint"); break;
                        default: rw.EndWrite(); break;
                    }
            }
            static readonly RecordSchema<AlphaRecord> Schema =
                StorageApi.CreateSchema<AlphaRecord>(_ => default);
        }
        struct KeyRecord : ITransferable, IStorageExtensible
        {
            internal WhimTexGradientCurveKey Value;
            public ExtensionData Extensions { get; set; }
            static readonly TransferItem<KeyRecord> Item = (ReadWriter rw, ref KeyRecord value) => rw.Value(ref value, Schema);
            internal static void TransferArray(ReadWriter rw, ref WhimTexGradientCurveKey[] values, string name = null)
            {
                if (name != null && rw.PrepareCustomField(name)) return;
                KeyRecord[] records = null;
                if (!rw.IsReading && values != null)
                {
                    if (values.Length > 256) throw new WhimTexDocumentException("Too many gradient keys.");
                    records = new KeyRecord[values.Length];
                    for (int i = 0; i < values.Length; i++) records[i].Value = values[i];
                }
                rw.Items(ref records, Item);
                if (rw.IsReading)
                {
                    if (records != null && records.Length > 256) throw new WhimTexDocumentException("Too many gradient keys.");
                    values = records == null ? null : new WhimTexGradientCurveKey[records.Length];
                    if (records != null) for (int i = 0; i < records.Length; i++) values[i] = records[i].Value;
                }
            }
            public void Transfer(ReadWriter rw)
            {
                rw.Record("whimtex.ramp-keyrecord", "recordVersion");
                rw.DefineVersion(1, 1);
                while (rw.Next())
                    switch (rw.FieldID)
                    {
                        case 0: rw.Field(ref Value.id, "id"); break;
                        case 1: rw.Field(ref Value.channel, "channel"); break;
                        case 2: OwnerStorage.Field(rw, ref Value.time, "time"); break;
                        case 3: OwnerStorage.Field(rw, ref Value.value, "value"); break;
                        case 4: OwnerStorage.Field(rw, ref Value.inTangent, "inTangent"); break;
                        case 5: OwnerStorage.Field(rw, ref Value.outTangent, "outTangent"); break;
                        case 6: OwnerStorage.Field(rw, ref Value.inWeight, "inWeight"); break;
                        case 7: OwnerStorage.Field(rw, ref Value.outWeight, "outWeight"); break;
                        case 8: OwnerStorage.Enum(rw, ref Value.inMode, "inMode"); break;
                        case 9: OwnerStorage.Enum(rw, ref Value.outMode, "outMode"); break;
                        case 10: rw.Field(ref Value.broken, "broken"); break;
                        case 11: OwnerStorage.Enum(rw, ref Value.weightedMode, "weightedMode"); break;
                        default: rw.EndWrite(); break;
                    }
            }
            static readonly RecordSchema<KeyRecord> Schema =
                StorageApi.CreateSchema<KeyRecord>(_ => default);
        }
    }
}
