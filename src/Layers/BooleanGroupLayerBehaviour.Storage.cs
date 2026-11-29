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
            internal static readonly RecordSchema<StorageRecord> Schema = new RecordSchema<StorageRecord>(
                "whimtex.booleangroup", _ => new StorageRecord(CreateV1()), new[] { new RecordLayout(1,1,
                    new FieldKey(0,"style"),
                    new FieldKey(1,"referenceSize"),
                    new FieldKey(2,"edgeMode"),
                    new FieldKey(3,"appearance"),
                    new FieldKey(4,"recoveryId")) }, versionKey: "behaviourVersion");
            public override void Transfer(ReadWriter rw)
            {
                while (rw.Next()) switch (rw.FieldID)
                {
                    case 0: LayerDataStorage.VectorShapeRecord.TransferValue(rw, ref Data.style); break;
                    case 1: OwnerStorage.Field(rw, ref Data.referenceSize); break;
                    case 2: OwnerStorage.Enum(rw, ref Data.edgeMode); break;
                    case 3: OwnerStorage.Enum(rw, ref Data.appearance); break;
                    case 4: Data.TransferRecoveryId(rw); break;
                    default: rw.EndWrite(); break;
                }
                WhimTexDocumentJson.ValidateVectorStorage(Data);
            }
        }
    }
}
