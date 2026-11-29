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
            internal string TextureJson = "null";
            internal string TextureArrayJson = "null";
            internal string Texture3DJson = "null";
            internal bool TypedTextures;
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
            static readonly TransferItem<long> LongItem = (ReadWriter rw, ref long value) => rw.Field(ref value);
            static readonly FieldKey[] Version1Fields =
            {
                new FieldKey(0, "id"),
                new FieldKey(1, "name"),
                new FieldKey(2, "type"),
                new FieldKey(3, "valueType"),
                new FieldKey(4, "integerValues"),
                new FieldKey(5, "floatValue"),
                new FieldKey(6, "colorValue"),
                new FieldKey(7, "vectorValue"),
                new FieldKey(8, "texture"),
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
                new FieldKey(22, "controls")
            };
            static readonly FieldKey[] Version2Fields = new List<FieldKey>(Version1Fields) { new FieldKey(23, "textureArray") }.ToArray();
            static FieldKey[] TypedFields()
            {
                var fields = new List<FieldKey>(Version1Fields);
                fields.RemoveAt(8); // Retired JSON slot; its ID and wire kind remain reserved.
                fields.Add(new FieldKey(25, "textureReference"));
                fields.Add(new FieldKey(26, "textureArrayReference"));
                fields.Add(new FieldKey(27, "texture3DReference"));
                return fields.ToArray();
            }
            internal static readonly RecordSchema<StorageRecord> Schema = new RecordSchema<StorageRecord>(
                "whimtex.shader-parameter", version => new StorageRecord(CreateV1()) { TypedTextures = version >= 4 },
                new[] { new RecordLayout(1, 1, Version1Fields),
                    new RecordLayout(2, 2, Version2Fields),
                    new RecordLayout(3, 3, new List<FieldKey>(Version2Fields) { new FieldKey(24, "texture3D") }.ToArray()),
                    new RecordLayout(4, 4, TypedFields()) },
                canWrite: (in StorageRecord value, int version) =>
                    (version >= 4 ? value.TypedTextures : !value.TypedTextures || value.Texture == null && value.TextureArray == null && value.Texture3D == null) &&
                    (version >= 2 || value.Value.type != ShaderParameterType.Texture2DArray && value.TextureArrayJson == "null") &&
                    (version >= 3 || value.Value.type != ShaderParameterType.Texture3D && value.Texture3DJson == "null"));
            public override void Transfer(ReadWriter rw)
            {
                while (rw.Next()) switch (rw.FieldID)
                {
                    case 0: rw.Field(ref Value.id); break;
                    case 1: rw.Field(ref Value.name); break;
                    case 2: OwnerStorage.Enum(rw, ref Value.type); break;
                    case 3: rw.Field(ref Value.valueType); break;
                    case 4: rw.Items(ref Value.integerValues, LongItem); break;
                    case 5: OwnerStorage.Field(rw, ref Value.floatValue); break;
                    case 6: OwnerStorage.Field(rw, ref Value.colorValue); break;
                    case 7: OwnerStorage.Field(rw, ref Value.vectorValue); break;
                    case 8: if (rw.Version < 4) rw.Field(ref TextureJson); break;
                    case 9: OwnerStorage.Enum(rw, ref Value.textureSource); break;
                    case 10: rw.Field(ref Value.textureLayerId); break;
                    case 11: WhimTexGradient.StorageRecord.TransferValue(rw, ref Value.gradientValue); break;
                    case 12: CurveStorageRecord.TransferValue(rw, ref Value.curveValue); break;
                    case 13: ShaderTransformRecord.TransferValue(rw, ref Value.transformValue); break;
                    case 14: rw.Field(ref Value.hasMinimum); break;
                    case 15: rw.Field(ref Value.hasMaximum); break;
                    case 16: rw.Field(ref Value.softMinimum); break;
                    case 17: rw.Field(ref Value.softMaximum); break;
                    case 18: rw.Field(ref Value.cyclicRange); break;
                    case 19: rw.Field(ref Value.pixelUnits); break;
                    case 20: OwnerStorage.Field(rw, ref Value.minimum); break;
                    case 21: OwnerStorage.Field(rw, ref Value.maximum); break;
                    case 22: ShaderControlRecord.TransferList(rw, ref Value.controls); break;
                    case 23: if (rw.Version < 2) rw.EndWrite(); else if (rw.Version < 4) rw.Field(ref TextureArrayJson); break;
                    case 24: if (rw.Version < 3) rw.EndWrite(); else if (rw.Version < 4) rw.Field(ref Texture3DJson); break;
                    case 25: if (rw.Version >= 4) rw.Field(ref Texture, TextureStorageRecord.Schema); else rw.EndWrite(); break;
                    case 26: if (rw.Version >= 4) rw.Field(ref TextureArray, AssetStorageRecord.Schema); else rw.EndWrite(); break;
                    case 27: if (rw.Version >= 4) rw.Field(ref Texture3D, AssetStorageRecord.Schema); else rw.EndWrite(); break;
                    default: rw.EndWrite(); break;
                }
            }
        }
    }
}
