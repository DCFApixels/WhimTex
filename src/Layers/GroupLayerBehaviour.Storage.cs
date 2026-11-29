using System;
using System.Collections.Generic;
using DCFApixels.WhimTex.Storage;
using UnityEngine;

namespace DCFApixels.WhimTex
{
    public sealed partial class GroupLayerBehaviour
    {
        internal sealed class StorageRecord : LayerBehaviourRecord
        {
            internal GroupLayerBehaviour Data;
            internal StorageRecord(GroupLayerBehaviour value) { Data = value; }
            internal override LayerBehaviour Value => Data;
            internal static GroupLayerBehaviour CreateV1() => new GroupLayerBehaviour();
            internal static readonly RecordSchema<StorageRecord> Schema = new RecordSchema<StorageRecord>(
                "whimtex.group", _ => new StorageRecord(CreateV1()), new[] { new RecordLayout(1,1,
                    new FieldKey(0,"recoveryId")) }, versionKey: "behaviourVersion");
            public override void Transfer(ReadWriter rw)
            {
                while (rw.Next()) switch (rw.FieldID)
                {
                    case 0: Data.TransferRecoveryId(rw); break;
                    default: rw.EndWrite(); break;
                }
            }
        }
    }
}
