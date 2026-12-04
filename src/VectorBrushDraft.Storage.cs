using StorageApi = DCFApixels.WhimTex.Storage.Storage;
using System;
using DCFApixels.WhimTex.Storage;
using UnityEngine;

namespace DCFApixels.WhimTex
{
    public sealed partial class VectorBrushDraft
    {
        internal sealed class StorageRecord : ITransferable, IStorageExtensible
        {
            public ExtensionData Extensions { get; set; }
            internal VectorBrushDraft Data;
            StorageRecord(VectorBrushDraft value) { Data = value; }
            // Frozen layout defaults, independent of future tool defaults.
            static VectorBrushDraft CreateV1() => new VectorBrushDraft
            {
                width = 0, height = 0, coverage = null, tolerance = 1, expansion = 0,
                frame = new Rect(0, 0, 1, 1), shapeId = Guid.NewGuid().ToString("N")
            };
            internal static void TransferValue(ReadWriter rw, ref VectorBrushDraft value, string name = null)
            {
                if (name != null && rw.PrepareCustomField(name)) return;
                var record = rw.IsReading || value == null ? null : new StorageRecord(value);
                rw.Value(ref record, Schema);
                if (rw.IsReading) value = record?.Data;
            }
            public void Transfer(ReadWriter rw)
            {
                rw.Record("whimtex.vector-brush-draft", "recordVersion");
                rw.DefineVersion(1, 1);
                while (rw.Next()) switch (rw.FieldID)
                {
                    case 0: rw.Field(ref Data.width, "width"); break;
                    case 1: rw.Field(ref Data.height, "height"); break;
                    case 2: rw.Field(ref Data.coverage, "coverage"); break;
                    case 3: OwnerStorage.Field(rw, ref Data.tolerance, "tolerance"); break;
                    case 4: OwnerStorage.Field(rw, ref Data.expansion, "expansion"); break;
                    case 5:
                        var frame = new Vector4(Data.frame.x, Data.frame.y, Data.frame.width, Data.frame.height);
                        OwnerStorage.Field(rw, ref frame, "frame");
                        if (rw.IsReading) Data.frame = new Rect(frame.x, frame.y, frame.z, frame.w);
                        break;
                    case 6: rw.Field(ref Data.shapeId, "shapeId"); break;
                    default: rw.EndWrite(); break;
                }
                if (rw.IsPreparing) return;
                WhimTexDocumentJson.ValidateVectorStorage(Data);
            }
            static readonly RecordSchema<StorageRecord> Schema =
                StorageApi.CreateSchema<StorageRecord>(_ => new StorageRecord(CreateV1()));
        }
    }
}
