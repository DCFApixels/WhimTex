using System;
using System.Collections.Generic;
using DCFApixels.WhimTex.Storage;
using UnityEngine;

namespace DCFApixels.WhimTex
{
    internal sealed class ShaderTransformRecord : StorageObject
    {
        ShaderTransform Value;
        static readonly RecordSchema<ShaderTransformRecord> Schema = new RecordSchema<ShaderTransformRecord>(
            "whimtex.shader-transform", _ => new ShaderTransformRecord(), new[] { new RecordLayout(1,1,
                new FieldKey(0, "position_x"),
                new FieldKey(1, "position_y"),
                new FieldKey(2, "size_x"),
                new FieldKey(3, "size_y"),
                new FieldKey(4, "rotation"),
                new FieldKey(5, "storage"),
                new FieldKey(6, "matrix_m00"),
                new FieldKey(7, "matrix_m01"),
                new FieldKey(8, "matrix_m02"),
                new FieldKey(9, "matrix_m10"),
                new FieldKey(10, "matrix_m11"),
                new FieldKey(11, "matrix_m12"),
                new FieldKey(12, "matrix_m20"),
                new FieldKey(13, "matrix_m21"),
                new FieldKey(14, "matrix_m22")) });
        internal static void TransferValue(ReadWriter rw, ref ShaderTransform value)
        {
            var record = rw.IsReading ? null : new ShaderTransformRecord { Value = value };
            rw.Field(ref record,Schema);
            if(record==null) throw new WhimTexDocumentException("Shader transform cannot be null.");
            if(rw.IsReading) value=record.Value;
        }
        public override void Transfer(ReadWriter rw)
        {
            while(rw.Next()) switch(rw.FieldID)
            {
                case 0: OwnerStorage.Field(rw, ref Value.position.x); break;
                case 1: OwnerStorage.Field(rw, ref Value.position.y); break;
                case 2: OwnerStorage.Field(rw, ref Value.size.x); break;
                case 3: OwnerStorage.Field(rw, ref Value.size.y); break;
                case 4: OwnerStorage.Field(rw, ref Value.rotation); break;
                case 5: OwnerStorage.Enum(rw, ref Value.storage); break;
                case 6: OwnerStorage.Field(rw, ref Value.matrix.m00); break;
                case 7: OwnerStorage.Field(rw, ref Value.matrix.m01); break;
                case 8: OwnerStorage.Field(rw, ref Value.matrix.m02); break;
                case 9: OwnerStorage.Field(rw, ref Value.matrix.m10); break;
                case 10: OwnerStorage.Field(rw, ref Value.matrix.m11); break;
                case 11: OwnerStorage.Field(rw, ref Value.matrix.m12); break;
                case 12: OwnerStorage.Field(rw, ref Value.matrix.m20); break;
                case 13: OwnerStorage.Field(rw, ref Value.matrix.m21); break;
                case 14: OwnerStorage.Field(rw, ref Value.matrix.m22); break;
                default: rw.EndWrite(); break;
            }
        }
    }
}
