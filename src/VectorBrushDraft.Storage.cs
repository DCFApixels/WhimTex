using System;
using DCFApixels.WhimTex.Storage;
using UnityEngine;

namespace DCFApixels.WhimTex
{
    public sealed partial class VectorBrushDraft
    {
        internal sealed class StorageRecord : StorageObject
        {
            internal VectorBrushDraft Data;
            StorageRecord(VectorBrushDraft value) { Data = value; }
            // Frozen layout defaults, independent of future tool defaults.
            static VectorBrushDraft CreateV1() => new VectorBrushDraft
            {
                width = 0, height = 0, coverage = null, tolerance = 1, expansion = 0,
                frame = new Rect(0, 0, 1, 1), shapeId = Guid.NewGuid().ToString("N")
            };
            static readonly RecordSchema<StorageRecord> Schema = new RecordSchema<StorageRecord>(
                "whimtex.vector-brush-draft", _ => new StorageRecord(CreateV1()), new[] { new RecordLayout(1, 1,
                    new FieldKey(0, "width"), new FieldKey(1, "height"), new FieldKey(2, "coverage"),
                    new FieldKey(3, "tolerance"), new FieldKey(4, "expansion"), new FieldKey(5, "frame"),
                    new FieldKey(6, "shapeId")) });
            internal static void TransferValue(ReadWriter rw, ref VectorBrushDraft value)
            {
                var record = rw.IsReading || value == null ? null : new StorageRecord(value);
                rw.Value(ref record, Schema);
                if (rw.IsReading) value = record?.Data;
            }
            public override void Transfer(ReadWriter rw)
            {
                while (rw.Next()) switch (rw.FieldID)
                {
                    case 0: rw.Field(ref Data.width, "width"); break;
                    case 1: rw.Field(ref Data.height, "height"); break;
                    case 2: rw.Field(ref Data.coverage, "coverage"); break;
                    case 3: OwnerStorage.Field(rw, ref Data.tolerance); break;
                    case 4: OwnerStorage.Field(rw, ref Data.expansion); break;
                    case 5:
                        var frame = new Vector4(Data.frame.x, Data.frame.y, Data.frame.width, Data.frame.height);
                        OwnerStorage.Field(rw, ref frame);
                        if (rw.IsReading) Data.frame = new Rect(frame.x, frame.y, frame.z, frame.w);
                        break;
                    case 6: rw.Field(ref Data.shapeId, "shapeId"); break;
                    default: rw.EndWrite(); break;
                }
                WhimTexDocumentJson.ValidateVectorStorage(Data);
            }
        }
    }
}
