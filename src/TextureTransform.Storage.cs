using StorageApi = DCFApixels.WhimTex.Storage.Storage;
using System;
using System.Collections.Generic;
using DCFApixels.WhimTex.Storage;
using UnityEngine;

namespace DCFApixels.WhimTex
{
    public partial struct TextureTransform
    {
        internal sealed class StorageRecord : ITransferable, IStorageExtensible
        {
            public ExtensionData Extensions { get; set; }
            internal TextureTransform Value;
            internal static void TransferValue(ReadWriter rw, ref TextureTransform value, string name = null)
            {
                if (name != null && rw.PrepareCustomField(name)) return;
                var record = rw.IsReading ? null : new StorageRecord { Value = value };
                rw.Value(ref record, Schema);
                if (record == null) throw new WhimTexDocumentException("Layer transform cannot be null.");
                if (rw.IsReading) value = record.Value;
            }
            public void Transfer(ReadWriter rw)
            {
                rw.Record("whimtex.transform2d", "recordVersion");
                rw.DefineVersion(1, 1);
                while (rw.Next())
                    switch (rw.FieldID)
                    {
                        case 0: OwnerStorage.Field(rw, ref Value.pivot.x, "pivot_x"); break;
                        case 1: OwnerStorage.Field(rw, ref Value.pivot.y, "pivot_y"); break;
                        case 2: OwnerStorage.Field(rw, ref Value.position.x, "position_x"); break;
                        case 3: OwnerStorage.Field(rw, ref Value.position.y, "position_y"); break;
                        case 4: OwnerStorage.Field(rw, ref Value.scale.x, "scale_x"); break;
                        case 5: OwnerStorage.Field(rw, ref Value.scale.y, "scale_y"); break;
                        case 6: OwnerStorage.Field(rw, ref Value.rotation, "rotation"); break;
                        case 7: OwnerStorage.Enum(rw, ref Value.storage, "storage"); break;
                        case 8: OwnerStorage.Field(rw, ref Value.matrix.m00, "matrix_m00"); break;
                        case 9: OwnerStorage.Field(rw, ref Value.matrix.m01, "matrix_m01"); break;
                        case 10: OwnerStorage.Field(rw, ref Value.matrix.m02, "matrix_m02"); break;
                        case 11: OwnerStorage.Field(rw, ref Value.matrix.m10, "matrix_m10"); break;
                        case 12: OwnerStorage.Field(rw, ref Value.matrix.m11, "matrix_m11"); break;
                        case 13: OwnerStorage.Field(rw, ref Value.matrix.m12, "matrix_m12"); break;
                        case 14: OwnerStorage.Field(rw, ref Value.matrix.m20, "matrix_m20"); break;
                        case 15: OwnerStorage.Field(rw, ref Value.matrix.m21, "matrix_m21"); break;
                        case 16: OwnerStorage.Field(rw, ref Value.matrix.m22, "matrix_m22"); break;
                        case 17: OwnerStorage.Enum(rw, ref Value.tiling, "tiling"); break;
                        default: rw.EndWrite(); break;
                    }
            }
            internal static readonly RecordSchema<StorageRecord> Schema =
                StorageApi.CreateSchema<StorageRecord>(_ => new StorageRecord { Value = new TextureTransform
                    { pivot = new Double2(.5, .5), scale = new Double2(1, 1), tiling = TransformTilingMode.Source } });
        }
    }
}
