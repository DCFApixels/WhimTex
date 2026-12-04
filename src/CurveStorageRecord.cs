using StorageApi = DCFApixels.WhimTex.Storage.Storage;
using System;
using DCFApixels.WhimTex.Storage;
using UnityEngine;

namespace DCFApixels.WhimTex
{
    internal sealed class CurveStorageRecord : ITransferable, IStorageExtensible
    {
        public ExtensionData Extensions { get; set; }
        WrapMode before, after;
        Key[] keys = Array.Empty<Key>();
        static readonly TransferItem<Key> Item = (ReadWriter rw, ref Key key) => rw.Value(ref key, Key.Schema);

        internal static void TransferValue(ReadWriter rw, ref AnimationCurve value, string name = null)
        {
            if (name != null && rw.PrepareCustomField(name)) return;
            CurveStorageRecord record = null;
            if (!rw.IsReading && value != null)
            {
                if (value.length > 65536) throw new WhimTexDocumentException("Too many curve keys.");
                var frames = value.keys;
                record = new CurveStorageRecord { before = value.preWrapMode, after = value.postWrapMode, keys = new Key[frames.Length] };
                for (int i = 0; i < frames.Length; i++) record.keys[i] = new Key(frames[i]);
            }
            rw.Value(ref record, Schema);
            if (rw.IsReading)
            {
                if (record == null) { value = null; return; }
                var frames = new Keyframe[record.keys.Length];
                for (int i = 0; i < frames.Length; i++) frames[i] = record.keys[i].Restore();
                value = new AnimationCurve(frames) { preWrapMode = record.before, postWrapMode = record.after };
            }
        }
        public void Transfer(ReadWriter rw)
        {
            rw.Record("whimtex.curve", "recordVersion");
            rw.DefineVersion(1, 1);
            while (rw.Next())
                switch (rw.FieldID)
                {
                    case 0: OwnerStorage.Enum(rw, ref before, "preWrap"); break;
                    case 1: OwnerStorage.Enum(rw, ref after, "postWrap"); break;
                    case 2: rw.Items(ref keys, "keys", Item); break;
                    default: rw.EndWrite(); break;
                }
            if (rw.IsPreparing) return;
            if (keys == null || keys.Length > 65536) throw new WhimTexDocumentException("Invalid curve key array.");
        }
        struct Key : ITransferable, IStorageExtensible
        {
            float time, value, inTangent, outTangent, inWeight, outWeight;
            WeightedMode mode;
            public ExtensionData Extensions { get; set; }
            internal Key(Keyframe frame)
            {
                this = default;
                time = frame.time; value = frame.value; inTangent = frame.inTangent; outTangent = frame.outTangent;
                inWeight = frame.inWeight; outWeight = frame.outWeight; mode = frame.weightedMode;
            }
            internal Keyframe Restore() => new Keyframe(time, value, inTangent, outTangent, inWeight, outWeight) { weightedMode = mode };
            public void Transfer(ReadWriter rw)
            {
                rw.Record("whimtex.curve-key", "recordVersion");
                rw.DefineVersion(1, 1);
                while (rw.Next())
                    switch (rw.FieldID)
                    {
                        case 0: OwnerStorage.Field(rw, ref time, "time"); break;
                        case 1: OwnerStorage.Field(rw, ref value, "value"); break;
                        case 2: OwnerStorage.Tangent(rw, ref inTangent, "inTangent"); break;
                        case 3: OwnerStorage.Tangent(rw, ref outTangent, "outTangent"); break;
                        case 4: OwnerStorage.Field(rw, ref inWeight, "inWeight"); break;
                        case 5: OwnerStorage.Field(rw, ref outWeight, "outWeight"); break;
                        case 6: OwnerStorage.Enum(rw, ref mode, "weightedMode"); break;
                        default: rw.EndWrite(); break;
                    }
            }
            internal static readonly RecordSchema<Key> Schema =
                StorageApi.CreateSchema<Key>(_ => default);
        }
        static readonly RecordSchema<CurveStorageRecord> Schema =
            StorageApi.CreateSchema<CurveStorageRecord>(_ => new CurveStorageRecord());
    }
}
