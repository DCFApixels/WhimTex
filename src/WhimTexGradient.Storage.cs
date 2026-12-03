using System;
using DCFApixels.WhimTex.Storage;
using UnityEngine;

namespace DCFApixels.WhimTex
{
    public sealed partial class WhimTexGradient
    {
        internal sealed class StorageRecord : StorageObject
        {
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
            internal static readonly RecordSchema<StorageRecord> Schema = new RecordSchema<StorageRecord>(
                "whimtex.color-ramp", _ => new StorageRecord(CreateV1()), new[] { new RecordLayout(1, 1,
                    new FieldKey(0, "colors"),
                    new FieldKey(1, "alphas"),
                    new FieldKey(2, "colorMode"),
                    new FieldKey(3, "interpolation"),
                    new FieldKey(4, "huePath"),
                    new FieldKey(5, "chromaCorrection"),
                    new FieldKey(6, "wrapMode"),
                    new FieldKey(7, "colorSpace"),
                    new FieldKey(8, "smoothness"),
                    new FieldKey(9, "customKeys"),
                    new FieldKey(10, "customCurveFormat"),
                    new FieldKey(11, "customColorMode"),
                    new FieldKey(12, "customApproximationError")) });
            internal static void TransferValue(ReadWriter rw, ref WhimTexGradient value)
            {
                var record = rw.IsReading || value == null ? null : new StorageRecord(value);
                rw.Value(ref record, Schema);
                if (rw.IsReading) value = record?.Value;
            }
            public override void Transfer(ReadWriter rw)
            {
                while (rw.Next())
                    switch (rw.FieldID)
                    {
                        case 0: ColorRecord.TransferArray(rw, ref Value.colors); break;
                        case 1: AlphaRecord.TransferArray(rw, ref Value.alphas); break;
                        case 2: OwnerStorage.Enum(rw, ref Value.colorMode); break;
                        case 3: OwnerStorage.Enum(rw, ref Value.interpolation); break;
                        case 4: OwnerStorage.Enum(rw, ref Value.huePath); break;
                        case 5: OwnerStorage.Field(rw, ref Value.chromaCorrection); break;
                        case 6: OwnerStorage.Enum(rw, ref Value.wrapMode); break;
                        case 7: OwnerStorage.Enum(rw, ref Value.colorSpace); break;
                        case 8: OwnerStorage.Field(rw, ref Value.smoothness); break;
                        case 9: KeyRecord.TransferArray(rw, ref Value.customKeys); break;
                        case 10: rw.Field(ref Value.customCurveFormat, "customCurveFormat"); break;
                        case 11: OwnerStorage.Enum(rw, ref Value.customColorMode); break;
                        case 12: OwnerStorage.Field(rw, ref Value.customApproximationError); break;
                        default: rw.EndWrite(); break;
                    }
                if (Value.colors == null || Value.alphas == null)
                    throw new WhimTexDocumentException("Gradient stop arrays cannot be null.");
                if (rw.IsReading) Value.OnAfterDeserialize();
                WhimTexDocumentJson.ValidateGradientStorage(Value);
            }
        }
        struct ColorRecord : ITransferable
        {
            internal ColorStop Value;
            public ExtensionData Storage { get; set; }
            static readonly RecordSchema<ColorRecord> Schema = new RecordSchema<ColorRecord>(
                "whimtex.ramp-colorrecord", _ => default, new[] { new RecordLayout(1, 1,
                new FieldKey(0, "color"),
                new FieldKey(1, "time"),
                new FieldKey(2, "midpoint")) });
            static readonly TransferItem<ColorRecord> Item = (ReadWriter rw, ref ColorRecord value) => rw.Value(ref value, Schema);
            internal static void TransferArray(ReadWriter rw, ref ColorStop[] values)
            {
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
                while (rw.Next())
                    switch (rw.FieldID)
                    {
                        case 0: OwnerStorage.Field(rw, ref Value.color); break;
                        case 1: OwnerStorage.Field(rw, ref Value.time); break;
                        case 2: OwnerStorage.Field(rw, ref Value.midpoint); break;
                        default: rw.EndWrite(); break;
                    }
            }
        }
        struct AlphaRecord : ITransferable
        {
            internal AlphaStop Value;
            public ExtensionData Storage { get; set; }
            static readonly RecordSchema<AlphaRecord> Schema = new RecordSchema<AlphaRecord>(
                "whimtex.ramp-alpharecord", _ => default, new[] { new RecordLayout(1, 1,
                new FieldKey(0, "alpha"),
                new FieldKey(1, "time"),
                new FieldKey(2, "midpoint")) });
            static readonly TransferItem<AlphaRecord> Item = (ReadWriter rw, ref AlphaRecord value) => rw.Value(ref value, Schema);
            internal static void TransferArray(ReadWriter rw, ref AlphaStop[] values)
            {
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
                while (rw.Next())
                    switch (rw.FieldID)
                    {
                        case 0: OwnerStorage.Field(rw, ref Value.alpha); break;
                        case 1: OwnerStorage.Field(rw, ref Value.time); break;
                        case 2: OwnerStorage.Field(rw, ref Value.midpoint); break;
                        default: rw.EndWrite(); break;
                    }
            }
        }
        struct KeyRecord : ITransferable
        {
            internal WhimTexGradientCurveKey Value;
            public ExtensionData Storage { get; set; }
            static readonly RecordSchema<KeyRecord> Schema = new RecordSchema<KeyRecord>(
                "whimtex.ramp-keyrecord", _ => default, new[] { new RecordLayout(1, 1,
                new FieldKey(0, "id"),
                new FieldKey(1, "channel"),
                new FieldKey(2, "time"),
                new FieldKey(3, "value"),
                new FieldKey(4, "inTangent"),
                new FieldKey(5, "outTangent"),
                new FieldKey(6, "inWeight"),
                new FieldKey(7, "outWeight"),
                new FieldKey(8, "inMode"),
                new FieldKey(9, "outMode"),
                new FieldKey(10, "broken"),
                new FieldKey(11, "weightedMode")) });
            static readonly TransferItem<KeyRecord> Item = (ReadWriter rw, ref KeyRecord value) => rw.Value(ref value, Schema);
            internal static void TransferArray(ReadWriter rw, ref WhimTexGradientCurveKey[] values)
            {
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
                while (rw.Next())
                    switch (rw.FieldID)
                    {
                        case 0: rw.Field(ref Value.id, "id"); break;
                        case 1: rw.Field(ref Value.channel, "channel"); break;
                        case 2: OwnerStorage.Field(rw, ref Value.time); break;
                        case 3: OwnerStorage.Field(rw, ref Value.value); break;
                        case 4: OwnerStorage.Field(rw, ref Value.inTangent); break;
                        case 5: OwnerStorage.Field(rw, ref Value.outTangent); break;
                        case 6: OwnerStorage.Field(rw, ref Value.inWeight); break;
                        case 7: OwnerStorage.Field(rw, ref Value.outWeight); break;
                        case 8: OwnerStorage.Enum(rw, ref Value.inMode); break;
                        case 9: OwnerStorage.Enum(rw, ref Value.outMode); break;
                        case 10: rw.Field(ref Value.broken, "broken"); break;
                        case 11: OwnerStorage.Enum(rw, ref Value.weightedMode); break;
                        default: rw.EndWrite(); break;
                    }
            }
        }
    }
}
