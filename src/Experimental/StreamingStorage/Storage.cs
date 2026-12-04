using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;

namespace DCFApixels.WhimTex.Storage
{
    /// <summary>Process-wide, extensible value registrations. Mutation requires no active serialization.</summary>
    public static partial class Storage
    {
        static readonly object Gate = new object();
        // Allocated only after a user registration has passed both format probes, under Gate.
        static Dictionary<uint, StorageLayout> Layouts;
        static Dictionary<Type, object> Values;
        // >= 0: public IO count; -1: exclusive registration (private probes do not enter the count).
        static int active;
        static bool validating;
        static StorageRegistry shared;
        internal static int ActiveStreams => Math.Max(0, Volatile.Read(ref active));

        public static RecordSchema<T> Schema<T>(RecordFactory<T> factory = null)
            => Preparation<T>.Run(factory, null, null, true);
        public static RecordSchema<T> CreateSchema<T>(RecordFactory<T> factory = null, CanWriteVersion<T> canWrite = null, CompleteRead<T> afterRead = null)
            => Preparation<T>.Run(factory, canWrite, afterRead, false);
        delegate RecordSchema<T> PrepareSchema<T>(RecordFactory<T> factory, CanWriteVersion<T> canWrite, CompleteRead<T> afterRead, bool cached);
        static class Preparation<T>
        {
            internal static readonly PrepareSchema<T> Run = typeof(ITransferable).IsAssignableFrom(typeof(T))
                ? (PrepareSchema<T>)typeof(TransferStorage).GetMethod(nameof(TransferStorage.PrepareContract), System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)
                    .MakeGenericMethod(typeof(T)).CreateDelegate(typeof(PrepareSchema<T>))
                : PrepareAttributed<T>;
        }
        static RecordSchema<T> PrepareAttributed<T>(RecordFactory<T> factory, CanWriteVersion<T> canWrite, CompleteRead<T> afterRead, bool cached)
            => cached ? AttributedStorage.Schema(factory) : AttributedStorage.CreateSchema(factory, canWrite, afterRead);
        public static void Register<T>(RecordSchema<T> schema, params string[] aliases)
        { lock (Gate) { BeginRegistration(); try { Shared.RegisterShared(schema, aliases); } finally { EndRegistration(); } } }
        public static void Register<T>(RecordFactory<T> factory = null) => Register(Schema(factory));
        public static void Register<T>(StorageAdapter<T> adapter, params string[] aliases)
        { lock (Gate) { BeginRegistration(); try { Shared.RegisterSharedAdapter(adapter, aliases); } finally { EndRegistration(); } } }
        public static StorageSerializer CreateSerializer(StorageLimits limits = null, UnknownDataHandling unknownData = UnknownDataHandling.Error, UnregisteredTypeHandling unregisteredTypes = UnregisteredTypeHandling.Error)
        { lock (Gate) { return new StorageSerializer(Shared, limits, unknownData, unregisteredTypes); } }
        static StorageRegistry Shared => shared ?? (shared = new StorageRegistry(true));

        public static void Register<T>(StorageLayout layout, TransferItem<T> transfer, bool replace = false)
        {
            if (layout == null) Throw.ArgumentNull(nameof(layout));
            if (transfer == null) Throw.ArgumentNull(nameof(transfer));
            var type = typeof(T);
            if (type.IsAbstract || type.IsInterface || type.ContainsGenericParameters || typeof(ITransferable).IsAssignableFrom(type) || type.IsDefined(typeof(StorageRecordAttribute), false))
                Throw.Argument("Value adapters require a concrete value type or class; Attributed and manual records keep their record contract.");
            lock (Gate)
            {
                BeginRegistration();
                try
                {
                    var known = layout.Id < 32 ? StorageLayouts.BuiltIn(layout.Id) :
                        Layouts != null && Layouts.TryGetValue(layout.Id, out var found) ? found : null;
                    if (known != null && !known.SameDescription(layout)) Throw.Argument("Conflicting StorageLayout ID: " + layout.Id);
                    if (!replace && (ValueCache<T>.Handler != null || StorageValueTransfer.IsBuiltIn(typeof(T))))
                        Throw.Argument("Value handler already exists. Use replace: true explicitly.");
                    var candidate = new StorageValueHandler<T>(known ?? layout, transfer);
                    validating = true;
                    try { StorageLayoutProbe.Verify(candidate); }
                    finally { validating = false; }
                    // The complete candidate is published only after binary AND JSON verification.
                    (Layouts ?? (Layouts = new Dictionary<uint, StorageLayout>()))[layout.Id] = candidate.Layout;
                    (Values ?? (Values = new Dictionary<Type, object>()))[typeof(T)] = candidate;
                    ValueCache<T>.Handler = candidate;
                }
                finally { EndRegistration(); }
            }
        }

        /// <summary>Remove an override; built-in Field overloads resume their normal implementation.</summary>
        public static bool UnregisterValueAdapter<T>()
        {
            lock (Gate)
            {
                BeginRegistration();
                try
                {
                    if (Values == null || !Values.Remove(typeof(T))) return false;
                    ValueCache<T>.Handler = null;
                    return true;
                }
                finally { EndRegistration(); }
            }
        }
        static void BeginRegistration()
        {
            if (Interlocked.CompareExchange(ref active, -1, 0) != 0)
                Throw.InvalidOperation("Storage registration cannot change while a stream or registration probe is active.");
        }
        static void EndRegistration() => Volatile.Write(ref active, 0);
        internal static bool HasValue(Type type) { lock (Gate) return Values != null && Values.ContainsKey(type); }
        internal static void Enter(StorageRegistry registry)
        {
            while (true)
            {
                int count = Volatile.Read(ref active);
                if (count < 0) { WaitForRegistration(); continue; }
                if (count == int.MaxValue) Throw.InvalidOperation("Too many active storage operations.");
                if (Interlocked.CompareExchange(ref active, count + 1, count) == count) break;
            }
            // Only the first operation after extending a shared registry may need this lock.
            if (registry.IsShared && !registry.IsSealed)
            {
                try { lock (Gate) registry.Seal(); }
                catch { Exit(); throw; }
            }
        }
        static void WaitForRegistration()
        {
            lock (Gate)
                // Monitor is reentrant: a callback on the registration thread must fail, not wait on itself.
                if (Volatile.Read(ref active) < 0)
                    Throw.InvalidOperation("Public storage IO cannot start from a registration probe callback.");
        }
        internal static void RequireRegistrationProbe()
        {
            if (!Monitor.IsEntered(Gate) || !validating || Volatile.Read(ref active) != -1)
                Throw.InvalidOperation("Internal layout probes require exclusive registration access.");
        }
        internal static void Exit() => Interlocked.Decrement(ref active);
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static bool TryTransfer<T>(ReadWriter rw, ref T value)
        {
            var handler = ValueCache<T>.Handler;
            if (handler == null) return false;
            rw.TransferValue(ref value, handler);
            return true;
        }
    }

    internal static class ValueCache<T>
    {
        // No type lookup, delegate creation or negative dictionary lookup on the value path.
        internal static StorageValueHandler<T> Handler;
    }
    internal static class GenericValueDefault<T>
    {
        internal static readonly TransferItem<T> Transfer =
            typeof(ITransferable).IsAssignableFrom(typeof(T)) ? null :
            StorageValueTransfer.IsBuiltIn(typeof(T)) || StorageValueTransfer.IsCollection(typeof(T)) || Nullable.GetUnderlyingType(typeof(T)) != null ? StorageValueTransfer.Get<T>() : null;
    }
    internal sealed class StorageValueHandler<T>
    {
        internal readonly StorageLayout Layout;
        internal readonly TransferItem<T> Transfer;
        internal StorageValueHandler(StorageLayout layout, TransferItem<T> transfer) { Layout = layout; Transfer = transfer; }
        StorageAdapter<T> jsonAdapter;
        internal StorageAdapter<T> JsonAdapter => System.Threading.Volatile.Read(ref jsonAdapter) ??
            System.Threading.LazyInitializer.EnsureInitialized(ref jsonAdapter, () => new JsonValueAdapter(this));
        sealed class JsonValueAdapter : StorageAdapter<T>
        {
            readonly StorageValueHandler<T> handler;
            readonly string typeId;
            internal JsonValueAdapter(StorageValueHandler<T> handler) { this.handler = handler; typeId = "storage.value." + handler.Layout.Id; }
            public override void Transfer(ReadWriter rw, ref T value)
            {
                rw.Record(typeId); rw.DefineVersion(1, 1);
                while (rw.Next()) switch (rw.FieldID)
                {
                    case 0: if (!rw.PrepareCustomField("value")) rw.TransferValue(ref value, handler); break;
                    default: rw.EndWrite(); break;
                }
            }
        }
    }

    internal static class StorageTypeSlots
    {
        static readonly Dictionary<Type, int> Slots = new Dictionary<Type, int>();
        internal static int Get(Type type)
        {
            lock (Slots)
            {
                if (!Slots.TryGetValue(type, out int slot)) Slots.Add(type, slot = Slots.Count);
                return slot;
            }
        }
    }
    internal static class StorageTypeSlot<T>
    {
        internal static readonly int Id = StorageTypeSlots.Get(typeof(T));
    }
}
