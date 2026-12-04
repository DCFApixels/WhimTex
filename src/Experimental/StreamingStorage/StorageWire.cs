using System;

namespace DCFApixels.WhimTex.Storage
{
    // Known values never pass through object, reflection or a token tree.
    internal abstract class StorageWire
    {
        internal RWStage Stage;
        internal readonly StorageLimits Limits;
        internal abstract StorageFormat Format { get; }
        protected StorageWire(StorageLimits limits) { Limits = limits; }
        // Error-only: positions are logical cursors, independent of caller stream seeking/prefetch.
        internal abstract string CapturePosition(Exception error);
        internal abstract void BeginFile();
        internal abstract void EndFile();
        internal abstract RecordHeader ReadHeader(RecordSchema expected = null);
        internal abstract void WriteHeader(RecordSchema schema, int version, int minimum, bool type, string typeReference = null);
        internal abstract bool NextField(out int id, out string name, out WireKind kind);
        internal abstract void WriteField(int id, string name, WireKind kind);
        internal abstract void EndRecord();
        internal abstract void Scalar(ref bool value);
        internal abstract void Scalar(ref int value);
        internal abstract void Scalar(ref uint value);
        internal abstract void Scalar(ref long value);
        internal abstract void Scalar(ref ulong value);
        internal abstract void Scalar(ref float value);
        internal abstract void Scalar(ref double value);
        internal abstract void Text(ref string value);
        internal abstract void Bytes(ref byte[] value);
        internal abstract void Raw(Span<byte> value, bool lengthPrefix);
        internal abstract void BeginExtended(uint layoutId, int byteCount);
        internal abstract void EndExtended();
        internal abstract void FloatValues(ref float[] value);
        internal abstract void IntValues(ref int[] value);
        internal abstract void BeginComponents(int count);
        internal abstract void EndComponents();
        internal virtual void Components(Span<float> values)
        {
            BeginComponents(values.Length);
            for (int i = 0; i < values.Length; i++) Scalar(ref values[i]);
            EndComponents();
        }
        internal virtual void Components(Span<int> values)
        {
            BeginComponents(values.Length);
            for (int i = 0; i < values.Length; i++) Scalar(ref values[i]);
            EndComponents();
        }
        internal abstract int BeginSequence(int count);
        internal abstract WireKind BeginItem(WireKind kind);
        internal abstract void EndSequence();
        internal abstract UnknownField Capture(int id, string name, WireKind kind, int depth, RecordHeader? header = null);
        internal abstract void Replay(UnknownField field, int depth);
        internal virtual bool Matches(WireKind actual, WireKind expected) => actual == expected;
        internal virtual void ReadNull() { }
        protected void Count(int count, int limit)
        { if (count < 0 || count > limit) Throw.Storage("Storage length exceeds limit."); }
    }
}
