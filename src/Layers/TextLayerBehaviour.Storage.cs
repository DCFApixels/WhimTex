using DCFApixels.WhimTex.Storage;
using UnityEngine;

namespace DCFApixels.WhimTex
{
    public sealed partial class TextLayerBehaviour
    {
        // The saved glyph mask and character paint remain encoded exactly as before.
        // Only their containing owner moves from JSON to explicit versioned fields.
        internal sealed class StorageRecord : LayerBehaviourRecord
        {
            internal TextLayerBehaviour Data;
            internal override LayerBehaviour Value => Data;
            internal StorageRecord(TextLayerBehaviour value) { Data = value; }
            static TextLayerBehaviour CreateV1() => new TextLayerBehaviour
            {
                text = "Text",
                fontFamily = "",
                fontStyle = FontStyle.Normal,
                casing = TextCasing.Normal,
                edgeMode = TextEdgeMode.HintedAA,
                fontSize = 64,
                maxFontSize = 256,
                spacing = default,
                characterHorizontalScale = 1,
                alignment = TextAnchor.MiddleCenter,
                layoutMode = TextLayoutMode.Point,
                layoutOffset = default,
                frameSize = new Vector2(256,128),
                wrapping = TextWrapping.Words,
                overflow = TextOverflowMode.None,
                justify = false,
                autoSize = false,
                color = Color.white,
                fillMode = VectorFillMode.Solid,
                gradientScope = TextGradientScope.Text,
                gradient = WhimTexGradient.StorageRecord.CreateV1(),
                gradientStart = Vector2.zero,
                gradientEnd = Vector2.right,
                gradientRepetitions = 1,
                fallbackPng = null,
                fallbackKey = null,
                fallbackFont = null,
                fallbackWidth = 0,
                fallbackHeight = 0,
                fallbackRect = default,
                fallbackPixelScale = 1,
                fallbackInkBounds = default,
                fallbackPaint = null,
                fallbackPaintKey = null,
                fallbackPaintWidth = 0,
                fallbackPaintHeight = 0
            };
            internal static readonly RecordSchema<StorageRecord> Schema = new RecordSchema<StorageRecord>(
                "whimtex.text", _ => new StorageRecord(CreateV1()), new[] { new RecordLayout(1, 1,
                    new FieldKey(0, "text"),
                    new FieldKey(1, "fontFamily"),
                    new FieldKey(2, "fontStyle"),
                    new FieldKey(3, "casing"),
                    new FieldKey(4, "edgeMode"),
                    new FieldKey(5, "fontSize"),
                    new FieldKey(6, "maxFontSize"),
                    new FieldKey(7, "spacing"),
                    new FieldKey(8, "characterHorizontalScale"),
                    new FieldKey(9, "alignment"),
                    new FieldKey(10, "layoutMode"),
                    new FieldKey(11, "layoutOffset"),
                    new FieldKey(12, "frameSize"),
                    new FieldKey(13, "wrapping"),
                    new FieldKey(14, "overflow"),
                    new FieldKey(15, "justify"),
                    new FieldKey(16, "autoSize"),
                    new FieldKey(17, "color"),
                    new FieldKey(18, "fillMode"),
                    new FieldKey(19, "gradientScope"),
                    new FieldKey(20, "gradient"),
                    new FieldKey(21, "gradientStart"),
                    new FieldKey(22, "gradientEnd"),
                    new FieldKey(23, "gradientRepetitions"),
                    new FieldKey(24, "fallbackPng"),
                    new FieldKey(25, "fallbackKey"),
                    new FieldKey(26, "fallbackFont"),
                    new FieldKey(27, "fallbackWidth"),
                    new FieldKey(28, "fallbackHeight"),
                    new FieldKey(29, "fallbackRect"),
                    new FieldKey(30, "fallbackPixelScale"),
                    new FieldKey(31, "fallbackInkBounds"),
                    new FieldKey(32, "fallbackPaint"),
                    new FieldKey(33, "fallbackPaintKey"),
                    new FieldKey(34, "fallbackPaintWidth"),
                    new FieldKey(35, "fallbackPaintHeight"),
                    new FieldKey(36, "recoveryId")) }, versionKey: "behaviourVersion");
            public override void Transfer(ReadWriter rw)
            {
                while (rw.Next()) switch (rw.FieldID)
                {
                    case 0: rw.Field(ref Data.text, "text"); break;
                    case 1: rw.Field(ref Data.fontFamily, "fontFamily"); break;
                    case 2: OwnerStorage.Enum(rw, ref Data.fontStyle); break;
                    case 3: OwnerStorage.Enum(rw, ref Data.casing); break;
                    case 4: OwnerStorage.Enum(rw, ref Data.edgeMode); break;
                    case 5: OwnerStorage.Field(rw, ref Data.fontSize); break;
                    case 6: OwnerStorage.Field(rw, ref Data.maxFontSize); break;
                    case 7: SpacingRecord.TransferValue(rw, ref Data.spacing); break;
                    case 8: OwnerStorage.Field(rw, ref Data.characterHorizontalScale); break;
                    case 9: OwnerStorage.Enum(rw, ref Data.alignment); break;
                    case 10: OwnerStorage.Enum(rw, ref Data.layoutMode); break;
                    case 11: OwnerStorage.Field(rw, ref Data.layoutOffset); break;
                    case 12: OwnerStorage.Field(rw, ref Data.frameSize); break;
                    case 13: OwnerStorage.Enum(rw, ref Data.wrapping); break;
                    case 14: OwnerStorage.Enum(rw, ref Data.overflow); break;
                    case 15: rw.Field(ref Data.justify, "justify"); break;
                    case 16: rw.Field(ref Data.autoSize, "autoSize"); break;
                    case 17: OwnerStorage.Field(rw, ref Data.color); break;
                    case 18: OwnerStorage.Enum(rw, ref Data.fillMode); break;
                    case 19: OwnerStorage.Enum(rw, ref Data.gradientScope); break;
                    case 20: WhimTexGradient.StorageRecord.TransferValue(rw, ref Data.gradient); break;
                    case 21: OwnerStorage.Field(rw, ref Data.gradientStart); break;
                    case 22: OwnerStorage.Field(rw, ref Data.gradientEnd); break;
                    case 23: OwnerStorage.Field(rw, ref Data.gradientRepetitions); break;
                    case 24: rw.Field(ref Data.fallbackPng, "fallbackPng"); break;
                    case 25: rw.Field(ref Data.fallbackKey, "fallbackKey"); break;
                    case 26: rw.Field(ref Data.fallbackFont, "fallbackFont"); break;
                    case 27: rw.Field(ref Data.fallbackWidth, "fallbackWidth"); break;
                    case 28: rw.Field(ref Data.fallbackHeight, "fallbackHeight"); break;
                    case 29: TransferRect(rw, ref Data.fallbackRect); break;
                    case 30: OwnerStorage.Field(rw, ref Data.fallbackPixelScale); break;
                    case 31: TransferRect(rw, ref Data.fallbackInkBounds); break;
                    case 32: rw.Field(ref Data.fallbackPaint, "fallbackPaint"); break;
                    case 33: rw.Field(ref Data.fallbackPaintKey, "fallbackPaintKey"); break;
                    case 34: rw.Field(ref Data.fallbackPaintWidth, "fallbackPaintWidth"); break;
                    case 35: rw.Field(ref Data.fallbackPaintHeight, "fallbackPaintHeight"); break;
                    case 36: Data.TransferRecoveryId(rw); break;
                    default: rw.EndWrite(); break;
                }
                Data.Validate();
            }
            static void TransferRect(ReadWriter rw, ref Rect value)
            {
                var components = new Vector4(value.x, value.y, value.width, value.height);
                OwnerStorage.Field(rw, ref components);
                if (rw.IsReading) value = new Rect(components.x, components.y, components.z, components.w);
            }
        }
        sealed class SpacingRecord : StorageObject
        {
            TextSpacing Value;
            static readonly RecordSchema<SpacingRecord> Schema = new RecordSchema<SpacingRecord>(
                "whimtex.text-spacing", _ => new SpacingRecord(), new[] { new RecordLayout(1, 1,
                    new FieldKey(0,"character"), new FieldKey(1,"word"), new FieldKey(2,"line"), new FieldKey(3,"paragraph")) });
            internal static void TransferValue(ReadWriter rw, ref TextSpacing value)
            {
                var record = rw.IsReading ? null : new SpacingRecord { Value = value };
                rw.Value(ref record, Schema);
                if (record == null) throw new WhimTexDocumentException("Text spacing cannot be null.");
                if (rw.IsReading) value = record.Value;
            }
            public override void Transfer(ReadWriter rw)
            {
                while (rw.Next()) switch (rw.FieldID)
                {
                    case 0: OwnerStorage.Field(rw,ref Value.character); break;
                    case 1: OwnerStorage.Field(rw,ref Value.word); break;
                    case 2: OwnerStorage.Field(rw,ref Value.line); break;
                    case 3: OwnerStorage.Field(rw,ref Value.paragraph); break;
                    default: rw.EndWrite(); break;
                }
                if (!Value.IsValid) throw new WhimTexDocumentException("Text spacing must be -1..10 em per field.");
            }
        }
    }
}
