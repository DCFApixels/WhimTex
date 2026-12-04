using StorageApi = DCFApixels.WhimTex.Storage.Storage;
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
            public override void Transfer(ReadWriter rw)
            {
                rw.Record("whimtex.vector", "behaviourVersion");
                rw.DefineVersion(1, 1);
                while (rw.Next()) switch (rw.FieldID)
                {
                    case 0: LayerDataStorage.List(rw, ref Data.shapes, LayerDataStorage.VectorShapeRecord.Item, "shapes"); break;
                    case 1: OwnerStorage.Field(rw, ref Data.referenceSize, "referenceSize"); break;
                    case 2: OwnerStorage.Enum(rw, ref Data.edgeMode, "edgeMode"); break;
                    case 3: OwnerStorage.Field(rw, ref Data.feather, "feather"); break;
                    case 4: OwnerStorage.Enum(rw, ref Data.featherPosition, "featherPosition"); break;
                    case 5: VectorBrushDraft.StorageRecord.TransferValue(rw, ref Data.brushDraft, "brushDraft"); break;
                    case 6: Data.TransferRecoveryId(rw, "recoveryId"); break;
                    default: rw.EndWrite(); break;
                }
                if (rw.IsPreparing) return;
                WhimTexDocumentJson.ValidateVectorStorage(Data);
            }
            internal static readonly RecordSchema<StorageRecord> Schema =
                StorageApi.CreateSchema<StorageRecord>(_ => new StorageRecord(CreateV1()));
        }
    }
}
