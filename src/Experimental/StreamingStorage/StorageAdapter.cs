using System;

namespace DCFApixels.WhimTex.Storage
{
    internal interface IStorageValue<T>
    {
        void Field(ReadWriter rw, ref T value, bool json, bool indent);
    }

    /// <summary>An explicit contract for a type whose source is not owned by the caller.</summary>
    public abstract class StorageAdapter
    {
        public abstract Type ValueType { get; }
        internal abstract RecordSchema RecordSchema { get; }
        internal abstract object Read(ReadWriter rw, RecordHeader header);
        internal abstract void Write(ReadWriter rw, object value);
    }

    public abstract class StorageAdapter<T> : StorageAdapter, IStorageValue<T>
    {
        public sealed override Type ValueType => typeof(T);
        public RecordSchema<AdaptedValue<T>> Schema { get; }
        internal sealed override RecordSchema RecordSchema => Schema;

        protected StorageAdapter(string typeId, RecordLayout[] versions, string versionKey = "recordVersion")
        {
            Schema = new RecordSchema<AdaptedValue<T>>(typeId,
                version => new AdaptedValue<T>(this, Create(version)), versions,
                (in AdaptedValue<T> value, int version) => CanWrite(in value.Value, version),
                (ref AdaptedValue<T> value, int version) =>
                {
                    AfterRead(ref value.Value, version);
                    RequireValue(value.Value);
                }, versionKey) { Adapter = this };
        }

        /// <summary>Initialize defaults for the selected layout. Immutable values can be constructed in Transfer.</summary>
        public virtual T Create(int version) => default;
        public abstract void Transfer(ReadWriter rw, ref T value);
        public virtual void AfterRead(ref T value, int version) { }
        public virtual bool CanWrite(in T value, int version) => version == Schema.CurrentVersion;
        public AdaptedValue<T> Wrap(T value) => new AdaptedValue<T>(this, value);

        internal void RequireValue(T value)
        {
            if (value is null) Throw.Storage("A concrete adapted record cannot be null: " + Schema.TypeId);
            if (!typeof(T).IsValueType && value.GetType() != typeof(T))
                Throw.Storage("Derived adapted value requires Polymorphic encoding: " + typeof(T));
        }
        void IStorageValue<T>.Field(ReadWriter rw, ref T value, bool json, bool indent)
            => rw.AdaptedField(ref value, this, json, indent);
        internal sealed override object Read(ReadWriter rw, RecordHeader header) => rw.ReadAdapted(this, header);
        internal sealed override void Write(ReadWriter rw, object value)
        { var typed = (T)value; rw.WriteAdapted(ref typed, this, true); }
    }

    /// <summary>Root value and its retained extension data. Keep this container when editing and saving.</summary>
    public struct AdaptedValue<T> : ITransferable
    {
        public T Value;
        public ExtensionData Storage { get; set; }
        readonly StorageAdapter<T> adapter;
        internal AdaptedValue(StorageAdapter<T> adapter, T value)
        { this.adapter = adapter; Value = value; Storage = null; }
        public void Transfer(ReadWriter rw)
        {
            if (adapter == null) Throw.InvalidOperation("Create an adapted root with adapter.Wrap(value).");
            if (!rw.IsReading) adapter.RequireValue(Value);
            adapter.Transfer(rw, ref Value);
        }
    }
}
