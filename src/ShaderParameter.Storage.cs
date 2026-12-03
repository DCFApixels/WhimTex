using System;
using System.Collections.Generic;
using DCFApixels.WhimTex.Storage;
using UnityEngine;

namespace DCFApixels.WhimTex
{
    public sealed partial class ShaderParameter
    {
        internal sealed class StorageRecord : StorageObject
        {
            internal ShaderParameter Value;
            internal TextureStorageRecord Texture;
            internal AssetStorageRecord TextureArray, Texture3D;
            internal StorageRecord(ShaderParameter value) { Value = value; }
            internal static ShaderParameter CreateV1() => new ShaderParameter
            {
                id = null, name = "_Amount", type = ShaderParameterType.Float, valueType = null,
                integerValues = new long[4], floatValue = 1, colorValue = Color.white, vectorValue = default,
                textureValue = null, textureSource = ShaderTextureSource.Texture, textureLayerId = null,
                gradientValue = null, curveValue = null,
                transformValue = new ShaderTransform { position = new Double2(.5,.5), size = new Double2(1,1) },
                hasMinimum = false, hasMaximum = false, softMinimum = false, softMaximum = false,
                cyclicRange = false, pixelUnits = false, minimum = 0, maximum = 0, controls = new List<ShaderParameterControl>()
            };
            static readonly TransferItem<long> LongItem = (ReadWriter rw, ref long value) => rw.Value(ref value);
            static readonly FieldKey[] Fields =
            {
                new FieldKey(0, "id"),
                new FieldKey(1, "name"),
                new FieldKey(2, "type"),
                new FieldKey(3, "valueType"),
                new FieldKey(4, "integerValues"),
                new FieldKey(5, "floatValue"),
                new FieldKey(6, "colorValue"),
                new FieldKey(7, "vectorValue"),
                new FieldKey(9, "textureSource"),
                new FieldKey(10, "textureLayerId"),
                new FieldKey(11, "gradientValue"),
                new FieldKey(12, "curveValue"),
                new FieldKey(13, "transformValue"),
                new FieldKey(14, "hasMinimum"),
                new FieldKey(15, "hasMaximum"),
                new FieldKey(16, "softMinimum"),
                new FieldKey(17, "softMaximum"),
                new FieldKey(18, "cyclicRange"),
                new FieldKey(19, "pixelUnits"),
                new FieldKey(20, "minimum"),
                new FieldKey(21, "maximum"),
                new FieldKey(22, "controls"),
                new FieldKey(25, "textureReference"), new FieldKey(26, "textureArrayReference"), new FieldKey(27, "texture3DReference")
            };
            internal static readonly RecordSchema<StorageRecord> Schema = new RecordSchema<StorageRecord>(
                "whimtex.shader-parameter", _ => new StorageRecord(CreateV1()),
                new[] { new RecordLayout(4, 4, Fields) });
            public override void Transfer(ReadWriter rw)
            {
                while (rw.Next()) switch (rw.FieldID)
                {
                    case 0: rw.Field(ref Value.id, "id"); break;
                    case 1: rw.Field(ref Value.name, "name"); break;
                    case 2: OwnerStorage.Enum(rw, ref Value.type); break;
                    case 3: rw.Field(ref Value.valueType, "valueType"); break;
                    case 4: rw.Items(ref Value.integerValues, LongItem); break;
                    case 5: OwnerStorage.Field(rw, ref Value.floatValue); break;
                    case 6: OwnerStorage.Field(rw, ref Value.colorValue); break;
                    case 7: OwnerStorage.Field(rw, ref Value.vectorValue); break;
                    case 8: break;
                    case 9: OwnerStorage.Enum(rw, ref Value.textureSource); break;
                    case 10: rw.Field(ref Value.textureLayerId, "textureLayerId"); break;
                    case 11: WhimTexGradient.StorageRecord.TransferValue(rw, ref Value.gradientValue); break;
                    case 12: CurveStorageRecord.TransferValue(rw, ref Value.curveValue); break;
                    case 13: ShaderTransformRecord.TransferValue(rw, ref Value.transformValue); break;
                    case 14: rw.Field(ref Value.hasMinimum, "hasMinimum"); break;
                    case 15: rw.Field(ref Value.hasMaximum, "hasMaximum"); break;
                    case 16: rw.Field(ref Value.softMinimum, "softMinimum"); break;
                    case 17: rw.Field(ref Value.softMaximum, "softMaximum"); break;
                    case 18: rw.Field(ref Value.cyclicRange, "cyclicRange"); break;
                    case 19: rw.Field(ref Value.pixelUnits, "pixelUnits"); break;
                    case 20: OwnerStorage.Field(rw, ref Value.minimum); break;
                    case 21: OwnerStorage.Field(rw, ref Value.maximum); break;
                    case 22: ShaderControlRecord.TransferList(rw, ref Value.controls); break;
                    case 23: break;
                    case 24: break;
                    case 25: rw.Field(ref Texture, "textureReference", TextureStorageRecord.Schema); break;
                    case 26: rw.Field(ref TextureArray, "textureArrayReference", AssetStorageRecord.Schema); break;
                    case 27: rw.Field(ref Texture3D, "texture3DReference", AssetStorageRecord.Schema); break;
                    default: rw.EndWrite(); break;
                }
            }
        }
    }
}
