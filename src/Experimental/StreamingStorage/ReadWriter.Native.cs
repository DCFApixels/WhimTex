using System;
using System.Collections.Generic;
using Unity.Collections;

namespace DCFApixels.WhimTex.Storage
{
    public sealed partial class ReadWriter
    {
        List<IDisposable> nativeReads;
        // A lease per native container, never per element. Retain allocations until the whole read succeeds.
        internal void CompleteNativeReads() => nativeReads?.Clear();
        void RollbackNativeReads(int checkpoint)
        {
            if (nativeReads == null) return;
            for (int i = nativeReads.Count - 1; i >= checkpoint; i--)
            {
                try { nativeReads[i].Dispose(); }
                catch { /* Preserve the original read error and still release the remaining containers. */ }
                nativeReads.RemoveAt(i);
            }
        }
        void TrackNative<T>(T value) where T : struct, IDisposable
        {
            if (nativeReads == null) nativeReads = new List<IDisposable>();
            nativeReads.Add(value);
        }
        static void CheckNativeTarget(bool reading, bool created, Allocator allocator)
        {
            if (!reading) return;
            if (created) Throw.Storage("Native read target must be uncreated. Dispose owned memory before replacing it.");
            if (allocator != Allocator.Temp && allocator != Allocator.TempJob && allocator != Allocator.Persistent)
                Throw.Argument("Native reads require Temp, TempJob or Persistent allocation.");
        }
        public void Items<T>(ref NativeArray<T> values, Allocator allocator) where T : unmanaged
            => Items(ref values, StorageValueTransfer.Get<T>(), allocator);

        public void Items<T>(ref NativeArray<T> values, TransferItem<T> transfer, Allocator allocator = Allocator.Persistent) where T : unmanaged
        {
            if (transfer == null) Throw.ArgumentNull(nameof(transfer));
            CheckNativeTarget(IsReading, values.IsCreated, allocator);
            if (Null(!values.IsCreated)) { if (IsReading) values = default; return; }
            int checkpoint = nativeReads?.Count ?? 0;
            try
            {
                Begin(WireKind.Sequence);
                int count = wire.BeginSequence(IsReading ? 0 : values.Length);
                var numeric = count > 0 ? NumericTransfer(transfer) : null;
                if (IsReading)
                {
                    var result = new NativeArray<T>(count, allocator, NativeArrayOptions.UninitializedMemory);
                    bool tracked = false;
                    try
                    {
                        for (int i = 0; i < count; i++)
                        {
                            T value = default;
                            if (numeric != null) TransferNumericElement(i, ref value, numeric);
                            else TransferElement(i, ref value, transfer);
                            result[i] = value;
                        }
                        wire.EndSequence(); TrackNative(result); tracked = true; values = result;
                    }
                    finally { if (!tracked) result.Dispose(); }
                }
                else
                {
                    for (int i = 0; i < count; i++)
                    {
                        T value = values[i];
                        if (numeric != null) TransferNumericElement(i, ref value, numeric);
                        else TransferElement(i, ref value, transfer);
                    }
                    wire.EndSequence();
                }
            }
            catch { RollbackNativeReads(checkpoint); throw; }
        }

        public void Items<T>(ref NativeList<T> values, Allocator allocator) where T : unmanaged
            => Items(ref values, StorageValueTransfer.Get<T>(), allocator);

        public void Items<T>(ref NativeList<T> values, TransferItem<T> transfer, Allocator allocator = Allocator.Persistent) where T : unmanaged
        {
            if (transfer == null) Throw.ArgumentNull(nameof(transfer));
            CheckNativeTarget(IsReading, values.IsCreated, allocator);
            if (Null(!values.IsCreated)) { if (IsReading) values = default; return; }
            int checkpoint = nativeReads?.Count ?? 0;
            try
            {
                Begin(WireKind.Sequence);
                int count = wire.BeginSequence(IsReading ? 0 : values.Length);
                var numeric = count > 0 ? NumericTransfer(transfer) : null;
                if (IsReading)
                {
                    var result = new NativeList<T>(count, allocator);
                    bool tracked = false;
                    try
                    {
                        for (int i = 0; i < count; i++)
                        {
                            T value = default;
                            if (numeric != null) TransferNumericElement(i, ref value, numeric);
                            else TransferElement(i, ref value, transfer);
                            result.Add(value);
                        }
                        wire.EndSequence(); TrackNative(result); tracked = true; values = result;
                    }
                    finally { if (!tracked) result.Dispose(); }
                }
                else
                {
                    for (int i = 0; i < count; i++)
                    {
                        T value = values[i];
                        if (numeric != null) TransferNumericElement(i, ref value, numeric);
                        else TransferElement(i, ref value, transfer);
                    }
                    wire.EndSequence();
                }
            }
            catch { RollbackNativeReads(checkpoint); throw; }
        }
    }
}
