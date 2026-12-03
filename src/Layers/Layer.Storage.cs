using System;
using System.Collections.Generic;
using DCFApixels.WhimTex.Storage;
using UnityEngine;

namespace DCFApixels.WhimTex
{
    public sealed partial class Layer
    {
        internal sealed class StorageRecord : StorageObject
        {
            internal Layer Value;
            internal StorageRecord(Layer value) { Value = value; }
            internal Layer Restore(string stableId, string name, bool active, bool clipping, LayerBehaviour generator,
                List<ShaderFX> effects, List<Layer> descendants)
            {
                Value.id = stableId; Value.layerName = name; Value.enabled = active; Value.clippingMask = clipping;
                Value.behaviour = generator; Value.fx = effects; Value.children = descendants;
                if (Value.GeneratesGroupContent && Value.compositing != GroupCompositing.Isolated)
                    throw new WhimTexDocumentException("A vector group requires Isolated compositing.");
                Value.ValidateSourceCanvasSize();
                return Value;
            }
            static Layer CreateV1() => new Layer
            {
                opacity = 1, blendMode = BlendMode.Normal, colorRange = LayerColorRange.Standard, blendRange = LayerBlendRange.Standard,
                channelMapping = default, transform = new TextureTransform
                    { pivot = new Double2(.5, .5), scale = new Double2(1, 1), tiling = TransformTilingMode.Source }, booleanOperation = default,
                sourceCanvasSize = Vector2Int.zero, sourcePixelScale = 0, sourceCanvasScale = Vector2.one,
                filterMode = LayerFilterMode.Source, behaviourId = null, group = false, compositing = default, groupFxInLayerSpace = false
            };
            internal static readonly RecordSchema<StorageRecord> Schema = new RecordSchema<StorageRecord>(
                "whimtex.layer-settings", _ => new StorageRecord(CreateV1()), new[] { new RecordLayout(1, 1,
                    new FieldKey(0, "opacity"),
                    new FieldKey(1, "blendMode"),
                    new FieldKey(2, "colorRange"),
                    new FieldKey(3, "blendRange"),
                    new FieldKey(4, "channelMapping"),
                    new FieldKey(5, "transform"),
                    new FieldKey(6, "booleanOperation"),
                    new FieldKey(7, "sourceCanvasSize"),
                    new FieldKey(8, "sourcePixelScale"),
                    new FieldKey(9, "sourceCanvasScale"),
                    new FieldKey(10, "filterMode"),
                    new FieldKey(11, "behaviourId"),
                    new FieldKey(12, "group"),
                    new FieldKey(13, "compositing"),
                    new FieldKey(14, "groupFxInLayerSpace")) });
            public override void Transfer(ReadWriter rw)
            {
                while (rw.Next())
                    switch (rw.FieldID)
                    {
                        case 0: OwnerStorage.Field(rw, ref Value.opacity); break;
                        case 1: OwnerStorage.Enum(rw, ref Value.blendMode); break;
                        case 2: OwnerStorage.Enum(rw, ref Value.colorRange); break;
                        case 3: OwnerStorage.Enum(rw, ref Value.blendRange); break;
                        case 4: Value.channelMapping.TransferStorage(rw); break;
                        case 5: TextureTransform.StorageRecord.TransferValue(rw, ref Value.transform); break;
                        case 6: OwnerStorage.Enum(rw, ref Value.booleanOperation); break;
                        case 7: rw.Field(ref Value.sourceCanvasSize, "sourceCanvasSize"); break;
                        case 8: OwnerStorage.Field(rw, ref Value.sourcePixelScale); break;
                        case 9: OwnerStorage.Field(rw, ref Value.sourceCanvasScale); break;
                        case 10: OwnerStorage.Enum(rw, ref Value.filterMode); break;
                        case 11: rw.Field(ref Value.behaviourId, "behaviourId"); break;
                        case 12: rw.Field(ref Value.group, "group"); break;
                        case 13: OwnerStorage.Enum(rw, ref Value.compositing); break;
                        case 14: rw.Field(ref Value.groupFxInLayerSpace, "groupFxInLayerSpace"); break;
                        default: rw.EndWrite(); break;
                    }
            }
        }
    }
}
