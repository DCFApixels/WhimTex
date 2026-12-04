using StorageApi = DCFApixels.WhimTex.Storage.Storage;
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
            public override void Transfer(ReadWriter rw)
            {
                rw.Record("whimtex.text", "behaviourVersion");
                rw.DefineVersion(1, 1);
                while (rw.Next()) switch (rw.FieldID)
                {
                    case 0: rw.Field(ref Data.text, "text"); break;
                    case 1: rw.Field(ref Data.fontFamily, "fontFamily"); break;
                    case 2: OwnerStorage.Enum(rw, ref Data.fontStyle, "fontStyle"); break;
                    case 3: OwnerStorage.Enum(rw, ref Data.casing, "casing"); break;
                    case 4: OwnerStorage.Enum(rw, ref Data.edgeMode, "edgeMode"); break;
                    case 5: OwnerStorage.Field(rw, ref Data.fontSize, "fontSize"); break;
                    case 6: OwnerStorage.Field(rw, ref Data.maxFontSize, "maxFontSize"); break;
                    case 7: SpacingRecord.TransferValue(rw, ref Data.spacing, "spacing"); break;
                    case 8: OwnerStorage.Field(rw, ref Data.characterHorizontalScale, "characterHorizontalScale"); break;
                    case 9: OwnerStorage.Enum(rw, ref Data.alignment, "alignment"); break;
                    case 10: OwnerStorage.Enum(rw, ref Data.layoutMode, "layoutMode"); break;
                    case 11: OwnerStorage.Field(rw, ref Data.layoutOffset, "layoutOffset"); break;
                    case 12: OwnerStorage.Field(rw, ref Data.frameSize, "frameSize"); break;
                    case 13: OwnerStorage.Enum(rw, ref Data.wrapping, "wrapping"); break;
                    case 14: OwnerStorage.Enum(rw, ref Data.overflow, "overflow"); break;
                    case 15: rw.Field(ref Data.justify, "justify"); break;
                    case 16: rw.Field(ref Data.autoSize, "autoSize"); break;
                    case 17: OwnerStorage.Field(rw, ref Data.color, "color"); break;
                    case 18: OwnerStorage.Enum(rw, ref Data.fillMode, "fillMode"); break;
                    case 19: OwnerStorage.Enum(rw, ref Data.gradientScope, "gradientScope"); break;
                    case 20: WhimTexGradient.StorageRecord.TransferValue(rw, ref Data.gradient, "gradient"); break;
                    case 21: OwnerStorage.Field(rw, ref Data.gradientStart, "gradientStart"); break;
                    case 22: OwnerStorage.Field(rw, ref Data.gradientEnd, "gradientEnd"); break;
                    case 23: OwnerStorage.Field(rw, ref Data.gradientRepetitions, "gradientRepetitions"); break;
                    case 24: rw.Field(ref Data.fallbackPng, "fallbackPng"); break;
                    case 25: rw.Field(ref Data.fallbackKey, "fallbackKey"); break;
                    case 26: rw.Field(ref Data.fallbackFont, "fallbackFont"); break;
                    case 27: rw.Field(ref Data.fallbackWidth, "fallbackWidth"); break;
                    case 28: rw.Field(ref Data.fallbackHeight, "fallbackHeight"); break;
                    case 29: TransferRect(rw, ref Data.fallbackRect, "fallbackRect"); break;
                    case 30: OwnerStorage.Field(rw, ref Data.fallbackPixelScale, "fallbackPixelScale"); break;
                    case 31: TransferRect(rw, ref Data.fallbackInkBounds, "fallbackInkBounds"); break;
                    case 32: rw.Field(ref Data.fallbackPaint, "fallbackPaint"); break;
                    case 33: rw.Field(ref Data.fallbackPaintKey, "fallbackPaintKey"); break;
                    case 34: rw.Field(ref Data.fallbackPaintWidth, "fallbackPaintWidth"); break;
                    case 35: rw.Field(ref Data.fallbackPaintHeight, "fallbackPaintHeight"); break;
                    case 36: Data.TransferRecoveryId(rw, "recoveryId"); break;
                    default: rw.EndWrite(); break;
                }
                if (rw.IsPreparing) return;
                Data.Validate();
            }
            static void TransferRect(ReadWriter rw, ref Rect value, string name = null)
            {
                if (name != null && rw.PrepareCustomField(name)) return;
                var components = new Vector4(value.x, value.y, value.width, value.height);
                OwnerStorage.Field(rw, ref components);
                if (rw.IsReading) value = new Rect(components.x, components.y, components.z, components.w);
            }
            internal static readonly RecordSchema<StorageRecord> Schema =
                StorageApi.CreateSchema<StorageRecord>(_ => new StorageRecord(CreateV1()));
        }
        sealed class SpacingRecord : ITransferable, IStorageExtensible
        {
            public ExtensionData Extensions { get; set; }
            TextSpacing Value;
            internal static void TransferValue(ReadWriter rw, ref TextSpacing value, string name = null)
            {
                if (name != null && rw.PrepareCustomField(name)) return;
                var record = rw.IsReading ? null : new SpacingRecord { Value = value };
                rw.Value(ref record, Schema);
                if (record == null) throw new WhimTexDocumentException("Text spacing cannot be null.");
                if (rw.IsReading) value = record.Value;
            }
            public void Transfer(ReadWriter rw)
            {
                rw.Record("whimtex.text-spacing", "recordVersion");
                rw.DefineVersion(1, 1);
                while (rw.Next()) switch (rw.FieldID)
                {
                    case 0: OwnerStorage.Field(rw, ref Value.character, "character"); break;
                    case 1: OwnerStorage.Field(rw, ref Value.word, "word"); break;
                    case 2: OwnerStorage.Field(rw, ref Value.line, "line"); break;
                    case 3: OwnerStorage.Field(rw, ref Value.paragraph, "paragraph"); break;
                    default: rw.EndWrite(); break;
                }
                if (rw.IsPreparing) return;
                if (!Value.IsValid) throw new WhimTexDocumentException("Text spacing must be -1..10 em per field.");
            }
            static readonly RecordSchema<SpacingRecord> Schema =
                StorageApi.CreateSchema<SpacingRecord>(_ => new SpacingRecord());
        }
    }
}
