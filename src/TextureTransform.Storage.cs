using System;
using System.Collections.Generic;
using DCFApixels.WhimTex.Storage;
using UnityEngine;

namespace DCFApixels.WhimTex
{
    public partial struct TextureTransform
    {
        internal sealed class StorageRecord : StorageObject
        {
            internal TextureTransform Value;
            internal static readonly RecordSchema<StorageRecord> Schema = new RecordSchema<StorageRecord>(
                "whimtex.transform2d", _ => new StorageRecord { Value = new TextureTransform
                    { pivot = new Double2(.5, .5), scale = new Double2(1, 1), tiling = TransformTilingMode.Source } },
                new[] { new RecordLayout(1, 1,
                    new FieldKey(0, "pivot_x"),
                    new FieldKey(1, "pivot_y"),
                    new FieldKey(2, "position_x"),
                    new FieldKey(3, "position_y"),
                    new FieldKey(4, "scale_x"),
                    new FieldKey(5, "scale_y"),
                    new FieldKey(6, "rotation"),
                    new FieldKey(7, "storage"),
                    new FieldKey(8, "matrix_m00"),
                    new FieldKey(9, "matrix_m01"),
                    new FieldKey(10, "matrix_m02"),
                    new FieldKey(11, "matrix_m10"),
                    new FieldKey(12, "matrix_m11"),
                    new FieldKey(13, "matrix_m12"),
                    new FieldKey(14, "matrix_m20"),
                    new FieldKey(15, "matrix_m21"),
                    new FieldKey(16, "matrix_m22"),
                    new FieldKey(17, "tiling")) });
            internal static void TransferValue(ReadWriter rw, ref TextureTransform value)
            {
                var record = rw.IsReading ? null : new StorageRecord { Value = value };
                rw.Value(ref record, Schema);
                if (record == null) throw new WhimTexDocumentException("Layer transform cannot be null.");
                if (rw.IsReading) value = record.Value;
            }
            public override void Transfer(ReadWriter rw)
            {
                while (rw.Next())
                    switch (rw.FieldID)
                    {
                        case 0: OwnerStorage.Field(rw, ref Value.pivot.x); break;
                        case 1: OwnerStorage.Field(rw, ref Value.pivot.y); break;
                        case 2: OwnerStorage.Field(rw, ref Value.position.x); break;
                        case 3: OwnerStorage.Field(rw, ref Value.position.y); break;
                        case 4: OwnerStorage.Field(rw, ref Value.scale.x); break;
                        case 5: OwnerStorage.Field(rw, ref Value.scale.y); break;
                        case 6: OwnerStorage.Field(rw, ref Value.rotation); break;
                        case 7: OwnerStorage.Enum(rw, ref Value.storage); break;
                        case 8: OwnerStorage.Field(rw, ref Value.matrix.m00); break;
                        case 9: OwnerStorage.Field(rw, ref Value.matrix.m01); break;
                        case 10: OwnerStorage.Field(rw, ref Value.matrix.m02); break;
                        case 11: OwnerStorage.Field(rw, ref Value.matrix.m10); break;
                        case 12: OwnerStorage.Field(rw, ref Value.matrix.m11); break;
                        case 13: OwnerStorage.Field(rw, ref Value.matrix.m12); break;
                        case 14: OwnerStorage.Field(rw, ref Value.matrix.m20); break;
                        case 15: OwnerStorage.Field(rw, ref Value.matrix.m21); break;
                        case 16: OwnerStorage.Field(rw, ref Value.matrix.m22); break;
                        case 17: OwnerStorage.Enum(rw, ref Value.tiling); break;
                        default: rw.EndWrite(); break;
                    }
            }
        }
    }
}
