using System;
using System.Buffers;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace DCFApixels.WhimTex.Storage
{
    public sealed partial class ReadWriter
    {
        /// <summary>Resolves a typed handler once; supports nested collections and registered records.</summary>
        public void Items<TCollection>(ref TCollection values) => StorageValueTransfer.Get<TCollection>(true)(this, ref values);

        // Only the exact built-in numeric handler can omit the general item frame.
        // Overrides, caller delegates and JSON retain the ordinary path.
        sealed class NumericItem<T>
        {
            internal static readonly NumericItem<T> Default = Create();
            internal readonly WireKind Kind;
            internal readonly TransferItem<T> Field, Payload;
            internal NumericItem(WireKind kind, TransferItem<T> payload)
            { Kind = kind; Field = StorageValueTransfer.Get<T>(); Payload = payload; }
            static NumericItem<T> Create()
            {
                if (typeof(T) == typeof(bool)) return (NumericItem<T>)(object)new NumericItem<bool>(WireKind.Bool, (ReadWriter rw, ref bool value) => rw.wire.Scalar(ref value));
                if (typeof(T) == typeof(int)) return (NumericItem<T>)(object)new NumericItem<int>(WireKind.Int32, (ReadWriter rw, ref int value) => rw.wire.Scalar(ref value));
                if (typeof(T) == typeof(uint)) return (NumericItem<T>)(object)new NumericItem<uint>(WireKind.UInt32, (ReadWriter rw, ref uint value) => rw.wire.Scalar(ref value));
                if (typeof(T) == typeof(long)) return (NumericItem<T>)(object)new NumericItem<long>(WireKind.Int64, (ReadWriter rw, ref long value) => rw.wire.Scalar(ref value));
                if (typeof(T) == typeof(ulong)) return (NumericItem<T>)(object)new NumericItem<ulong>(WireKind.UInt64, (ReadWriter rw, ref ulong value) => rw.wire.Scalar(ref value));
                if (typeof(T) == typeof(float)) return (NumericItem<T>)(object)new NumericItem<float>(WireKind.Float32, (ReadWriter rw, ref float value) => rw.wire.Scalar(ref value));
                if (typeof(T) == typeof(double)) return (NumericItem<T>)(object)new NumericItem<double>(WireKind.Float64, (ReadWriter rw, ref double value) => rw.wire.Scalar(ref value));
                return null;
            }
        }
        NumericItem<T> NumericTransfer<T>(TransferItem<T> transfer)
        {
            var item = NumericItem<T>.Default;
            return item != null && ReferenceEquals(transfer, item.Field) && ValueCache<T>.Handler == null && wire.Format == StorageFormat.Binary ? item : null;
        }
        void TransferNumericElement<T>(int index, ref T value, NumericItem<T> item)
        {
            // Match Push's nesting check even though a successful scalar needs no frame.
            if (depth >= wire.Limits.MaxDepth) Throw.Storage("Storage nesting limit exceeded.");
            try
            {
                if (IsReading)
                {
                    if (!wire.Matches(wire.BeginItem(0), item.Kind)) Throw.Storage("Wrong wire type for field -1");
                }
                else wire.BeginItem(item.Kind);
                item.Payload(this, ref value);
            }
            catch (Exception error) when (CaptureItemError(error, index)) { throw; }
        }
        [MethodImpl(MethodImplOptions.NoInlining)]
        bool CaptureItemError(Exception error, int index)
        {
            Push(null, Version, 1, null, true);
            try { Current.Index = index; return CaptureError(error); }
            finally { Pop(); }
        }

        void TransferElement<T>(int index, ref T value, TransferItem<T> transfer)
        {
            var numeric = NumericTransfer(transfer);
            if (numeric != null) { TransferNumericElement(index, ref value, numeric); return; }
            Push(null, Version, 1, null, true);
            try
            {
                Current.Index = index; Current.Active = true;
                if (IsReading) Current.Kind = wire.BeginItem(0);
                transfer(this, ref value);
                if (!Current.Consumed) Throw.Storage("Item delegate must transfer exactly one value.");
                if (Current.Extensions != null && !CanDiscardUnknown()) Throw.Storage("Opaque collection items require a concrete wrapper record.");
            }
            catch (Exception error) when (CaptureError(error)) { throw; }
            finally { Pop(); }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        void RejectItem(int index, string message)
        {
            Push(null, Version, 1, null, true);
            try { Current.Index = index; Throw.Storage(message); }
            catch (Exception error) when (CaptureError(error)) { throw; }
            finally { Pop(); }
        }

        public void Items<TKey, TValue>(ref Dictionary<TKey, TValue> values, IEqualityComparer<TKey> comparer)
            => Items(ref values, StorageValueTransfer.Get<TKey>(), StorageValueTransfer.Get<TValue>(), comparer);

        public void Items<TKey, TValue>(ref Dictionary<TKey, TValue> values, TransferItem<TKey> keyTransfer,
            TransferItem<TValue> valueTransfer, IEqualityComparer<TKey> comparer = null)
        {
            if (keyTransfer == null || valueTransfer == null) Throw.ArgumentNull("transfer");
            if (Null(values == null)) { if (IsReading) values = null; return; }
            int checkpoint = nativeReads?.Count ?? 0;
            try
            {
                Begin(WireKind.Sequence);
                int count = wire.BeginSequence(IsReading ? 0 : values.Count);
                var entry = new DictionaryEntry<TKey, TValue> { KeyTransfer = keyTransfer, ValueTransfer = valueTransfer };
                if (IsReading)
                {
                    bool nullableKey = default(TKey) is null && typeof(TKey).IsValueType;
                    var result = new Dictionary<TKey, TValue>(count, comparer ?? values?.Comparer ?? EqualityComparer<TKey>.Default);
                    for (int i = 0; i < count; i++)
                    {
                        entry.Key = default; entry.Value = default;
                        TransferElement(i, ref entry, DictionaryEntry<TKey, TValue>.Transfer);
                        // The outer guard also lets Mono eliminate boxing for nonnullable struct keys.
                        if (default(TKey) is null && (nullableKey ? entry.Key.Equals(null) : entry.Key is null))
                            RejectItem(i, "Null dictionary key.");
                        if (!result.TryAdd(entry.Key, entry.Value)) RejectItem(i, "Duplicate dictionary key under the target comparer.");
                    }
                    wire.EndSequence(); values = result;
                }
                else
                {
                    int i = 0;
                    foreach (var pair in values)
                    {
                        entry.Key = pair.Key; entry.Value = pair.Value;
                        TransferElement(i++, ref entry, DictionaryEntry<TKey, TValue>.Transfer);
                    }
                    wire.EndSequence();
                }
            }
            catch { RollbackNativeReads(checkpoint); throw; }
        }

        struct DictionaryEntry<TKey, TValue>
        {
            internal TKey Key;
            internal TValue Value;
            internal TransferItem<TKey> KeyTransfer;
            internal TransferItem<TValue> ValueTransfer;
            // A pair is a two-item Sequence; no new wire kind or comparer metadata.
            internal static readonly TransferItem<DictionaryEntry<TKey, TValue>> Transfer = (ReadWriter rw, ref DictionaryEntry<TKey, TValue> pair) =>
            {
                rw.Begin(WireKind.Sequence);
                if (rw.wire.BeginSequence(2) != 2) Throw.Storage("Dictionary entry must contain exactly a key and a value.");
                rw.TransferElement(0, ref pair.Key, pair.KeyTransfer);
                rw.TransferElement(1, ref pair.Value, pair.ValueTransfer);
                rw.wire.EndSequence();
            };
        }

        public void Items<T>(ref HashSet<T> values, IEqualityComparer<T> comparer)
            => Items(ref values, StorageValueTransfer.Get<T>(), comparer);

        public void Items<T>(ref HashSet<T> values, TransferItem<T> transfer, IEqualityComparer<T> comparer = null)
        {
            if (transfer == null) Throw.ArgumentNull(nameof(transfer));
            if (Null(values == null)) { if (IsReading) values = null; return; }
            int checkpoint = nativeReads?.Count ?? 0;
            try
            {
                Begin(WireKind.Sequence);
                int count = wire.BeginSequence(IsReading ? 0 : values.Count);
                if (IsReading)
                {
                    var result = new HashSet<T>(count, comparer ?? values?.Comparer ?? EqualityComparer<T>.Default);
                    for (int i = 0; i < count; i++)
                    {
                        T value = default; TransferElement(i, ref value, transfer);
                        if (!result.Add(value)) RejectItem(i, "Duplicate set element under the target comparer.");
                    }
                    wire.EndSequence(); values = result;
                }
                else
                {
                    int i = 0;
                    foreach (var item in values) { T value = item; TransferElement(i++, ref value, transfer); }
                    wire.EndSequence();
                }
            }
            catch { RollbackNativeReads(checkpoint); throw; }
        }

        public void Items<T>(ref Queue<T> values, TransferItem<T> transfer)
        {
            if (transfer == null) Throw.ArgumentNull(nameof(transfer));
            if (Null(values == null)) { if (IsReading) values = null; return; }
            int checkpoint = nativeReads?.Count ?? 0;
            try
            {
                Begin(WireKind.Sequence);
                int count = wire.BeginSequence(IsReading ? 0 : values.Count);
                if (IsReading)
                {
                    var result = new Queue<T>(count);
                    for (int i = 0; i < count; i++) { T value = default; TransferElement(i, ref value, transfer); result.Enqueue(value); }
                    wire.EndSequence(); values = result;
                }
                else
                {
                    int i = 0;
                    foreach (var item in values) { T value = item; TransferElement(i++, ref value, transfer); }
                    wire.EndSequence();
                }
            }
            catch { RollbackNativeReads(checkpoint); throw; }
        }

        public void Items<T>(ref Stack<T> values, TransferItem<T> transfer)
        {
            if (transfer == null) Throw.ArgumentNull(nameof(transfer));
            if (Null(values == null)) { if (IsReading) values = null; return; }
            int checkpoint = nativeReads?.Count ?? 0;
            try
            {
                Begin(WireKind.Sequence);
                int count = wire.BeginSequence(IsReading ? 0 : values.Count);
                if (IsReading)
                {
                    // Stored in Pop order. Reverse the read values without mutating the caller's stack.
                    var buffer = ArrayPool<T>.Shared.Rent(count);
                    try
                    {
                        for (int i = 0; i < count; i++) { buffer[i] = default; TransferElement(i, ref buffer[i], transfer); }
                        wire.EndSequence();
                        var result = new Stack<T>(count);
                        for (int i = count - 1; i >= 0; i--) result.Push(buffer[i]);
                        values = result;
                    }
                    finally { ArrayPool<T>.Shared.Return(buffer, true); }
                }
                else
                {
                    int i = 0;
                    foreach (var item in values) { T value = item; TransferElement(i++, ref value, transfer); }
                    wire.EndSequence();
                }
            }
            catch { RollbackNativeReads(checkpoint); throw; }
        }
    }
}
