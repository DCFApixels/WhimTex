using System.Collections.Generic;
using DCFApixels.WhimTex.Storage;
using UnityEngine;

namespace DCFApixels.WhimTex
{
    public sealed partial class VectorLayerBehaviour
    {
        internal sealed class StorageRecord : LayerBehaviourRecord
        {
            internal VectorLayerBehaviour Data;
            internal StorageRecord(VectorLayerBehaviour value) { Data = value; }
            internal override LayerBehaviour Value => Data;
            static VectorLayerBehaviour CreateV1() => new VectorLayerBehaviour
            {
                shapes = new List<VectorShape>(), referenceSize = new Vector2(256, 256),
                edgeMode = VectorEdgeMode.Antialiased, feather = 0,
                featherPosition = VectorFeatherPosition.Centered, brushDraft = null
            };
            internal static readonly RecordSchema<StorageRecord> Schema = new RecordSchema<StorageRecord>(
                "whimtex.vector", _ => new StorageRecord(CreateV1()), new[] { new RecordLayout(1, 1,
                    new FieldKey(0, "shapes"), new FieldKey(1, "referenceSize"), new FieldKey(2, "edgeMode"),
                    new FieldKey(3, "feather"), new FieldKey(4, "featherPosition"), new FieldKey(5, "brushDraft"),
                    new FieldKey(6, "recoveryId")) }, versionKey: "behaviourVersion");
            public override void Transfer(ReadWriter rw)
            {
                while (rw.Next()) switch (rw.FieldID)
                {
                    case 0: LayerDataStorage.List(rw, ref Data.shapes, LayerDataStorage.VectorShapeRecord.Item); break;
                    case 1: OwnerStorage.Field(rw, ref Data.referenceSize); break;
                    case 2: OwnerStorage.Enum(rw, ref Data.edgeMode); break;
                    case 3: OwnerStorage.Field(rw, ref Data.feather); break;
                    case 4: OwnerStorage.Enum(rw, ref Data.featherPosition); break;
                    case 5: VectorBrushDraft.StorageRecord.TransferValue(rw, ref Data.brushDraft); break;
                    case 6: Data.TransferRecoveryId(rw); break;
                    default: rw.EndWrite(); break;
                }
                WhimTexDocumentJson.ValidateVectorStorage(Data);
            }
        }
    }
}
