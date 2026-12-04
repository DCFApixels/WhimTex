using StorageApi = DCFApixels.WhimTex.Storage.Storage;
using System;
using System.Collections.Generic;
using DCFApixels.WhimTex.Storage;
using UnityEngine;

namespace DCFApixels.WhimTex
{
    internal sealed class ShaderTransformRecord : ITransferable, IStorageExtensible
    {
        public ExtensionData Extensions { get; set; }
        ShaderTransform Value;
        internal static void TransferValue(ReadWriter rw, ref ShaderTransform value, string name = null)
        {
            if (name != null && rw.PrepareCustomField(name)) return;
            var record = rw.IsReading ? null : new ShaderTransformRecord { Value = value };
            rw.Value(ref record,Schema);
            if(record==null) throw new WhimTexDocumentException("Shader transform cannot be null.");
            if(rw.IsReading) value=record.Value;
        }
        public void Transfer(ReadWriter rw)
        {
            rw.Record("whimtex.shader-transform", "recordVersion");
            rw.DefineVersion(1, 1);
            while(rw.Next()) switch(rw.FieldID)
            {
                case 0: OwnerStorage.Field(rw, ref Value.position.x, "position_x"); break;
                case 1: OwnerStorage.Field(rw, ref Value.position.y, "position_y"); break;
                case 2: OwnerStorage.Field(rw, ref Value.size.x, "size_x"); break;
                case 3: OwnerStorage.Field(rw, ref Value.size.y, "size_y"); break;
                case 4: OwnerStorage.Field(rw, ref Value.rotation, "rotation"); break;
                case 5: OwnerStorage.Enum(rw, ref Value.storage, "storage"); break;
                case 6: OwnerStorage.Field(rw, ref Value.matrix.m00, "matrix_m00"); break;
                case 7: OwnerStorage.Field(rw, ref Value.matrix.m01, "matrix_m01"); break;
                case 8: OwnerStorage.Field(rw, ref Value.matrix.m02, "matrix_m02"); break;
                case 9: OwnerStorage.Field(rw, ref Value.matrix.m10, "matrix_m10"); break;
                case 10: OwnerStorage.Field(rw, ref Value.matrix.m11, "matrix_m11"); break;
                case 11: OwnerStorage.Field(rw, ref Value.matrix.m12, "matrix_m12"); break;
                case 12: OwnerStorage.Field(rw, ref Value.matrix.m20, "matrix_m20"); break;
                case 13: OwnerStorage.Field(rw, ref Value.matrix.m21, "matrix_m21"); break;
                case 14: OwnerStorage.Field(rw, ref Value.matrix.m22, "matrix_m22"); break;
                default: rw.EndWrite(); break;
            }
        }
        static readonly RecordSchema<ShaderTransformRecord> Schema =
            StorageApi.CreateSchema<ShaderTransformRecord>(_ => new ShaderTransformRecord());
    }
}
