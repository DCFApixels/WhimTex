using System;
using System.Collections.Generic;

namespace DCFApixels.WhimTex.Storage
{
    public sealed partial class ReadWriter
    {
        /// <summary>The same Sequence encoding as arrays, without an intermediate array copy.</summary>
        public void Items<T>(ref List<T> values, TransferItem<T> transfer)
        {
            if (transfer == null) Throw.ArgumentNull(nameof(transfer));
            if (Null(values == null)) { if (IsReading) values = null; return; }
            int checkpoint = nativeReads?.Count ?? 0;
            try
            {
                Begin(WireKind.Sequence);
                int count = wire.BeginSequence(IsReading ? 0 : values.Count);
                var result = IsReading ? new List<T>(count) : values;
                int version = Version;
                var numeric = NumericTransfer(transfer);
                for (int i = 0; i < count; i++)
                {
                    if (numeric != null)
                    {
                        T item = IsReading ? default : values[i];
                        TransferNumericElement(i, ref item, numeric);
                        if (IsReading) result.Add(item);
                        continue;
                    }
                    Push(null, version, 1, null, true);
                    try
                    {
                        Current.Index = i;
                        Current.Active = true;
                        if (IsReading) Current.Kind = wire.BeginItem(0);
                        T value = IsReading ? default : values[i];
                        transfer(this, ref value);
                        if (!Current.Consumed) Throw.Storage("Item delegate must transfer exactly one value.");
                        if (Current.Extensions != null && !CanDiscardUnknown()) Throw.Storage("Opaque polymorphic list items require a concrete wrapper record.");
                        if (IsReading) result.Add(value);
                    }
                    catch (Exception error) when (CaptureError(error)) { throw; }
                    finally { Pop(); }
                }
                wire.EndSequence();
                values = result;
            }
            catch { RollbackNativeReads(checkpoint); throw; }
        }
    }
}
