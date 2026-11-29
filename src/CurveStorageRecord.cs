using System;
using DCFApixels.WhimTex.Storage;
using UnityEngine;

namespace DCFApixels.WhimTex
{
    internal sealed class CurveStorageRecord : StorageObject
    {
        WrapMode before, after;
        Key[] keys = Array.Empty<Key>();
        static readonly RecordSchema<CurveStorageRecord> Schema = new RecordSchema<CurveStorageRecord>(
            "whimtex.curve", _ => new CurveStorageRecord(), new[] { new RecordLayout(1, 1,
                new FieldKey(0, "preWrap"), new FieldKey(1, "postWrap"), new FieldKey(2, "keys")) });
        static readonly TransferItem<Key> Item = (ReadWriter rw, ref Key key) => rw.Field(ref key, Key.Schema);

        internal static void TransferValue(ReadWriter rw, ref AnimationCurve value)
        {
            CurveStorageRecord record = null;
            if (!rw.IsReading && value != null)
            {
                if (value.length > 65536) throw new WhimTexDocumentException("Too many curve keys.");
                var frames = value.keys;
                record = new CurveStorageRecord { before = value.preWrapMode, after = value.postWrapMode, keys = new Key[frames.Length] };
                for (int i = 0; i < frames.Length; i++) record.keys[i] = new Key(frames[i]);
            }
            rw.Field(ref record, Schema);
            if (rw.IsReading)
            {
                if (record == null) { value = null; return; }
                var frames = new Keyframe[record.keys.Length];
                for (int i = 0; i < frames.Length; i++) frames[i] = record.keys[i].Restore();
                value = new AnimationCurve(frames) { preWrapMode = record.before, postWrapMode = record.after };
            }
        }
        public override void Transfer(ReadWriter rw)
        {
            while (rw.Next())
                switch (rw.FieldID)
                {
                    case 0: OwnerStorage.Enum(rw, ref before); break;
                    case 1: OwnerStorage.Enum(rw, ref after); break;
                    case 2: rw.Items(ref keys, Item); break;
                    default: rw.EndWrite(); break;
                }
            if (keys == null || keys.Length > 65536) throw new WhimTexDocumentException("Invalid curve key array.");
        }
        struct Key : ITransferable
        {
            float time, value, inTangent, outTangent, inWeight, outWeight;
            WeightedMode mode;
            public ExtensionData Storage { get; set; }
            internal Key(Keyframe frame)
            {
                this = default;
                time = frame.time; value = frame.value; inTangent = frame.inTangent; outTangent = frame.outTangent;
                inWeight = frame.inWeight; outWeight = frame.outWeight; mode = frame.weightedMode;
            }
            internal Keyframe Restore() => new Keyframe(time, value, inTangent, outTangent, inWeight, outWeight) { weightedMode = mode };
            internal static readonly RecordSchema<Key> Schema = new RecordSchema<Key>("whimtex.curve-key", _ => default,
                new[] { new RecordLayout(1, 1, new FieldKey(0, "time"), new FieldKey(1, "value"),
                    new FieldKey(2, "inTangent"), new FieldKey(3, "outTangent"), new FieldKey(4, "inWeight"),
                    new FieldKey(5, "outWeight"), new FieldKey(6, "weightedMode")) });
            public void Transfer(ReadWriter rw)
            {
                while (rw.Next())
                    switch (rw.FieldID)
                    {
                        case 0: OwnerStorage.Field(rw, ref time); break;
                        case 1: OwnerStorage.Field(rw, ref value); break;
                        case 2: OwnerStorage.Tangent(rw, ref inTangent); break;
                        case 3: OwnerStorage.Tangent(rw, ref outTangent); break;
                        case 4: OwnerStorage.Field(rw, ref inWeight); break;
                        case 5: OwnerStorage.Field(rw, ref outWeight); break;
                        case 6: OwnerStorage.Enum(rw, ref mode); break;
                        default: rw.EndWrite(); break;
                    }
            }
        }
    }
}
