using StorageApi = DCFApixels.WhimTex.Storage.Storage;
using System;
using System.Collections.Generic;
using DCFApixels.WhimTex.Storage;
using UnityEngine;

namespace DCFApixels.WhimTex
{
    public sealed partial class BooleanGroupLayerBehaviour
    {
        internal sealed class StorageRecord : LayerBehaviourRecord
        {
            internal BooleanGroupLayerBehaviour Data;
            internal StorageRecord(BooleanGroupLayerBehaviour value) { Data = value; }
            internal override LayerBehaviour Value => Data;
            internal static BooleanGroupLayerBehaviour CreateV1() => new BooleanGroupLayerBehaviour
            {
                style = LayerDataStorage.VectorShapeRecord.CreateBooleanV1(),
                referenceSize = Vector2.one * 256,
                edgeMode = default,
                appearance = default
            };
            public override void Transfer(ReadWriter rw)
            {
                rw.Record("whimtex.booleangroup", "behaviourVersion");
                rw.DefineVersion(1, 1);
                while (rw.Next()) switch (rw.FieldID)
                {
                    case 0: LayerDataStorage.VectorShapeRecord.TransferValue(rw, ref Data.style, "style"); break;
                    case 1: OwnerStorage.Field(rw, ref Data.referenceSize, "referenceSize"); break;
                    case 2: OwnerStorage.Enum(rw, ref Data.edgeMode, "edgeMode"); break;
                    case 3: OwnerStorage.Enum(rw, ref Data.appearance, "appearance"); break;
                    case 4: Data.TransferRecoveryId(rw, "recoveryId"); break;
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
