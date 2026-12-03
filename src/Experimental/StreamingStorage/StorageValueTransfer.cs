using System;
using System.Collections.Generic;
using System.Linq.Expressions;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using System.Threading;
using Unity.Collections;

namespace DCFApixels.WhimTex.Storage
{
    // Resolve only the requested Field/factory on first use. No method scans or compiled collection expressions.
    internal static class StorageValueTransfer
    {
        // Ordinary scalar preparation does not initialize the collection/record cache.
        static class Handlers
        {
            internal static readonly TransferCache Cache = new TransferCache();
            internal static readonly Func<Type, StorageFieldEncoding, bool, Delegate> Factory = Create;
        }

        sealed class BuiltIn
        {
            readonly Type type;
            MethodInfo method;
            Delegate transfer;
            internal BuiltIn(Type type) { this.type = type; }
            internal MethodInfo Method => method ?? (method = typeof(ReadWriter).GetMethod(nameof(ReadWriter.Value), BindingFlags.Instance | BindingFlags.NonPublic, null, new[] { type.MakeByRefType() }, null));
            internal Delegate Transfer
            {
                get
                {
                    var cached = Volatile.Read(ref transfer);
                    if (cached != null) return cached;
                    cached = Method.CreateDelegate(typeof(TransferItem<>).MakeGenericType(type));
                    return Interlocked.CompareExchange(ref transfer, cached, null) ?? cached;
                }
            }
        }
        static int BuiltInIndex(Type type)
        {
            if (type == typeof(bool)) return 0;
            if (type == typeof(int)) return 1;
            if (type == typeof(uint)) return 2;
            if (type == typeof(long)) return 3;
            if (type == typeof(ulong)) return 4;
            if (type == typeof(float)) return 5;
            if (type == typeof(double)) return 6;
            if (type == typeof(byte)) return 7;
            if (type == typeof(sbyte)) return 8;
            if (type == typeof(short)) return 9;
            if (type == typeof(ushort)) return 10;
            if (type == typeof(char)) return 11;
            if (type == typeof(string)) return 12;
            if (type == typeof(byte[])) return 13;
            if (type == typeof(float[])) return 14;
            if (type == typeof(int[])) return 15;
            if (type == typeof(string[])) return 16;
            if (type == typeof(UnityEngine.Vector2)) return 17;
            if (type == typeof(UnityEngine.Vector3)) return 18;
            if (type == typeof(UnityEngine.Vector4)) return 19;
            if (type == typeof(UnityEngine.Color)) return 20;
            if (type == typeof(UnityEngine.Quaternion)) return 21;
            if (type == typeof(UnityEngine.Color32)) return 22;
            if (type == typeof(UnityEngine.Vector2Int)) return 23;
            if (type == typeof(UnityEngine.Vector3Int)) return 24;
            if (type == typeof(System.Numerics.Vector2)) return 25;
            if (type == typeof(System.Numerics.Vector3)) return 26;
            if (type == typeof(System.Numerics.Vector4)) return 27;
            if (type == typeof(System.Numerics.Quaternion)) return 28;
            if (type == typeof(UnityEngine.Matrix4x4)) return 29;
            if (type == typeof(decimal)) return 30;
            if (type == typeof(Guid)) return 31;
            return -1;
        }
        static class BuiltIns
        {
            static readonly BuiltIn[] Values = new BuiltIn[32];
            internal static BuiltIn Get(Type type, int index)
            {
                var cached = Volatile.Read(ref Values[index]);
                if (cached != null) return cached;
                return Interlocked.CompareExchange(ref Values[index], new BuiltIn(type), null) ?? Values[index];
            }
        }
        internal static TransferItem<T> Get<T>(bool collection = false) => collection
            ? GetCached(ref TypedTransfer<T>.Collection, true) : GetCached(ref TypedTransfer<T>.Value, false);
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static TransferItem<T> Get<T>(StorageFieldEncoding encoding)
        {
            switch (encoding)
            {
                case StorageFieldEncoding.Default: return Get<T>();
                case StorageFieldEncoding.Json: return GetEncoded(ref TypedTransfer<T>.Json, encoding);
                case StorageFieldEncoding.Polymorphic: return GetEncoded(ref TypedTransfer<T>.Polymorphic, encoding);
                default: return Throw.Storage<TransferItem<T>>("Invalid storage field encoding.");
            }
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static TransferItem<T> GetEncoded<T>(ref TransferItem<T> slot, StorageFieldEncoding encoding)
        {
            var cached = Volatile.Read(ref slot);
            return cached ?? PrepareEncoded(ref slot, encoding);
        }
        [MethodImpl(MethodImplOptions.NoInlining)]
        static TransferItem<T> PrepareEncoded<T>(ref TransferItem<T> slot, StorageFieldEncoding encoding)
        {
            var cached = (TransferItem<T>)Get(typeof(T), encoding);
            Volatile.Write(ref slot, cached);
            return cached;
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static TransferItem<T> GetCached<T>(ref TransferItem<T> slot, bool collection)
        {
            var cached = Volatile.Read(ref slot);
            if (cached != null) return cached;
            cached = (TransferItem<T>)Get(typeof(T), StorageFieldEncoding.Default, collection);
            Volatile.Write(ref slot, cached);
            return cached;
        }
        static class TypedTransfer<T> { internal static TransferItem<T> Value, Collection, Json, Polymorphic; }
        static Delegate Get(Type type, StorageFieldEncoding encoding, bool collection = false)
        {
            if (!collection && encoding == StorageFieldEncoding.Default)
            {
                int index = BuiltInIndex(type);
                if (index >= 0) return BuiltIns.Get(type, index).Transfer;
            }
            return Handlers.Cache.GetOrAdd(type, encoding, collection, Handlers.Factory);
        }
        // Append-only publication follows ContractCache (MessagePack MIT attribution in ThirdPartyNotices.md).
        // Entries are private during construction and never changed after publication. Completed reads do not lock.
        sealed class TransferCache
        {
            Entry[] buckets = new Entry[8];
            readonly object writerLock = new object();
            Entry creating;
            int count;

            sealed class Entry
            {
                internal readonly Type Type;
                internal readonly StorageFieldEncoding Encoding;
                internal readonly bool Collection;
                internal readonly int Hash;
                internal Delegate Value;
                internal ExceptionDispatchInfo Error;
                internal Entry Next;
                internal Entry(Type type, StorageFieldEncoding encoding, bool collection, int hash)
                { Type = type; Encoding = encoding; Collection = collection; Hash = hash; }
                internal bool Matches(Type type, StorageFieldEncoding encoding, bool collection)
                    => Type == type && Encoding == encoding && Collection == collection;
                internal Delegate Result => Error == null ? Value : ThrowFailure(Error);
            }

            static int Hash(Type type, StorageFieldEncoding encoding, bool collection)
                => unchecked((type.GetHashCode() * 397) ^ ((int)encoding * 2 + (collection ? 1 : 0)));
            Entry Find(Type type, StorageFieldEncoding encoding, bool collection, int hash)
            {
                var table = Volatile.Read(ref buckets);
                for (var entry = Volatile.Read(ref table[hash & (table.Length - 1)]); entry != null; entry = entry.Next)
                    if (entry.Hash == hash && entry.Matches(type, encoding, collection)) return entry;
                return null;
            }
            internal Delegate GetOrAdd(Type type, StorageFieldEncoding encoding, bool collection,
                Func<Type, StorageFieldEncoding, bool, Delegate> factory)
            {
                int hash = Hash(type, encoding, collection);
                var entry = Find(type, encoding, collection, hash);
                return entry != null ? entry.Result : Add(type, encoding, collection, hash, factory);
            }
            [MethodImpl(MethodImplOptions.NoInlining)]
            Delegate Add(Type type, StorageFieldEncoding encoding, bool collection, int hash,
                Func<Type, StorageFieldEncoding, bool, Delegate> factory)
            {
                lock (writerLock)
                {
                    var entry = Find(type, encoding, collection, hash);
                    if (entry != null) return entry.Result;
                    // A collection legitimately resolves other keys recursively. Only its own unfinished key is invalid.
                    for (var pending = creating; pending != null; pending = pending.Next)
                        if (pending.Matches(type, encoding, collection)) Throw.InvalidOperation("Recursive value-transfer factory.");
                    entry = new Entry(type, encoding, collection, hash) { Next = creating };
                    creating = entry;
                    try { entry.Value = factory(type, encoding, collection); }
                    catch (Exception error) { entry.Error = ExceptionDispatchInfo.Capture(error); }
                    finally { creating = entry.Next; }

                    // Nested factories may have resized the table. Re-read it before linking this completed entry.
                    var table = buckets;
                    bool expand = count >= table.Length - (table.Length >> 2);
                    if (expand) table = Expand(table);
                    int slot = hash & (table.Length - 1);
                    entry.Next = table[slot];
                    if (expand) { table[slot] = entry; Volatile.Write(ref buckets, table); }
                    else Volatile.Write(ref table[slot], entry);
                    count++;
                    return entry.Result;
                }
            }
            [MethodImpl(MethodImplOptions.NoInlining)]
            static Delegate ThrowFailure(ExceptionDispatchInfo error) { error.Throw(); return null; }
            [MethodImpl(MethodImplOptions.NoInlining)]
            static Entry[] Expand(Entry[] table)
            {
                var expanded = new Entry[checked(table.Length * 2)];
                foreach (var head in table)
                    for (var entry = head; entry != null; entry = entry.Next)
                    {
                        int slot = entry.Hash & (expanded.Length - 1);
                        expanded[slot] = new Entry(entry.Type, entry.Encoding, entry.Collection, entry.Hash)
                        { Value = entry.Value, Error = entry.Error, Next = expanded[slot] };
                    }
                return expanded;
            }
        }
        static Delegate Create(Type type, StorageFieldEncoding encoding, bool collection)
        {
            var nullable = Nullable.GetUnderlyingType(type);
            if (nullable != null && !collection && encoding == StorageFieldEncoding.Default)
                return Bind(nameof(NullableTransfer), new[] { nullable }, encoding, false);
            if (collection && !IsCollection(type)) return Throw.Storage<Delegate>("Items requires a supported collection: " + type);
            if (IsCollection(type))
            {
                if (type.IsArray)
                {
                    var element = type.GetElementType();
                    if (type.GetArrayRank() > 1) return Bind(nameof(RectangularTransfer), new[] { type, element }, encoding, collection);
                    if (type != element.MakeArrayType()) return Throw.Storage<Delegate>("Non-zero-based vector arrays are unsupported: " + type);
                    return Bind(nameof(ArrayTransfer), new[] { element }, encoding, collection);
                }
                return Bind(Factories.Collections[type.GetGenericTypeDefinition()], type.GetGenericArguments(), encoding, collection);
            }
            if (type.IsEnum && encoding == StorageFieldEncoding.Default)
            {
                return Storage.RegisteredEnum(type) ?? Bind(nameof(EnumTransfer), new[] { type }, encoding, false);
            }
            if (type.IsPointer || type.IsByRef || type.ContainsGenericParameters || type == typeof(IntPtr) || type == typeof(UIntPtr))
                return Throw.Storage<Delegate>("Unsupported storage value type: " + type);
            bool polymorphic = encoding == StorageFieldEncoding.Polymorphic || encoding == StorageFieldEncoding.Default && (type.IsAbstract || type.IsInterface);
            if (polymorphic && type.IsValueType || encoding == StorageFieldEncoding.Json && (type.IsAbstract || type.IsInterface))
                return Throw.Storage<Delegate>("Invalid record encoding for " + type);
            return Bind(polymorphic ? nameof(PolymorphicTransfer) : nameof(RecordTransfer), new[] { type }, encoding, false);
        }
        static Delegate Bind(string factory, Type[] arguments, StorageFieldEncoding encoding, bool collection) =>
            ((Func<StorageFieldEncoding, bool, Delegate>)typeof(StorageValueTransfer).GetMethod(factory, BindingFlags.NonPublic | BindingFlags.Static).MakeGenericMethod(arguments)
                .CreateDelegate(typeof(Func<StorageFieldEncoding, bool, Delegate>)))(encoding, collection);
        static Delegate NullableTransfer<T>(StorageFieldEncoding encoding, bool collection) where T : struct
            => (TransferItem<T?>)((ReadWriter rw, ref T? value) => rw.NullableField(ref value));
        static Delegate EnumTransfer<T>(StorageFieldEncoding encoding, bool collection) where T : struct, Enum
        {
            if (!EnumState<T>.PrepareAttributes())
            {
                var type = typeof(T);
                var rw = Expression.Parameter(typeof(ReadWriter), "rw");
                var value = Expression.Parameter(type.MakeByRefType(), "value");
                var raw = Expression.Variable(Enum.GetUnderlyingType(type), "raw");
                var body = Expression.Block(new[] { raw }, Expression.Assign(raw, Expression.Convert(value, raw.Type)), Value(rw, raw, encoding),
                    Expression.IfThen(Expression.Property(rw, nameof(ReadWriter.IsReading)), Expression.Assign(value, Expression.Convert(raw, type))));
                EnumState<T>.Fallback = Expression.Lambda<TransferItem<T>>(body, rw, value).Compile();
            }
            return EnumState<T>.Dispatch;
        }
        static class Factories
        {
            internal static readonly Dictionary<Type, string> Collections = new Dictionary<Type, string> {
                { typeof(List<>), nameof(ListTransfer) }, { typeof(Dictionary<,>), nameof(DictionaryTransfer) },
                { typeof(HashSet<>), nameof(SetTransfer) }, { typeof(Queue<>), nameof(QueueTransfer) },
                { typeof(Stack<>), nameof(StackTransfer) }, { typeof(NativeArray<>), nameof(NativeArrayTransfer) },
                { typeof(NativeList<>), nameof(NativeListTransfer) }
            };
        }
        static TransferItem<T> Element<T>(StorageFieldEncoding encoding) => (TransferItem<T>)Get(typeof(T), encoding);
        // Keep the live override check in the same closure as the collection transfer.
        // Explicit Items and non-default element encodings bypass collection-level overrides.
        static Delegate ArrayTransfer<T>(StorageFieldEncoding encoding, bool collection)
        {
            var item = Element<T>(encoding);
            bool checkOverride = !collection && encoding == StorageFieldEncoding.Default;
            return (TransferItem<T[]>)((ReadWriter rw, ref T[] value) =>
            { if (!checkOverride || !Storage.TryTransfer(rw, ref value)) rw.Items(ref value, item); });
        }
        static Delegate ListTransfer<T>(StorageFieldEncoding encoding, bool collection)
        {
            var item = Element<T>(encoding);
            bool checkOverride = !collection && encoding == StorageFieldEncoding.Default;
            return (TransferItem<List<T>>)((ReadWriter rw, ref List<T> value) =>
            { if (!checkOverride || !Storage.TryTransfer(rw, ref value)) rw.Items(ref value, item); });
        }
        static Delegate SetTransfer<T>(StorageFieldEncoding encoding, bool collection)
        {
            var item = Element<T>(encoding);
            bool checkOverride = !collection && encoding == StorageFieldEncoding.Default;
            return (TransferItem<HashSet<T>>)((ReadWriter rw, ref HashSet<T> value) =>
            { if (!checkOverride || !Storage.TryTransfer(rw, ref value)) rw.Items(ref value, item); });
        }
        static Delegate QueueTransfer<T>(StorageFieldEncoding encoding, bool collection)
        {
            var item = Element<T>(encoding);
            bool checkOverride = !collection && encoding == StorageFieldEncoding.Default;
            return (TransferItem<Queue<T>>)((ReadWriter rw, ref Queue<T> value) =>
            { if (!checkOverride || !Storage.TryTransfer(rw, ref value)) rw.Items(ref value, item); });
        }
        static Delegate StackTransfer<T>(StorageFieldEncoding encoding, bool collection)
        {
            var item = Element<T>(encoding);
            bool checkOverride = !collection && encoding == StorageFieldEncoding.Default;
            return (TransferItem<Stack<T>>)((ReadWriter rw, ref Stack<T> value) =>
            { if (!checkOverride || !Storage.TryTransfer(rw, ref value)) rw.Items(ref value, item); });
        }
        static Delegate NativeArrayTransfer<T>(StorageFieldEncoding encoding, bool collection) where T : unmanaged
        {
            var item = Element<T>(encoding);
            bool checkOverride = !collection && encoding == StorageFieldEncoding.Default;
            return (TransferItem<NativeArray<T>>)((ReadWriter rw, ref NativeArray<T> value) =>
            { if (!checkOverride || !Storage.TryTransfer(rw, ref value)) rw.Items(ref value, item); });
        }
        static Delegate NativeListTransfer<T>(StorageFieldEncoding encoding, bool collection) where T : unmanaged
        {
            var item = Element<T>(encoding);
            bool checkOverride = !collection && encoding == StorageFieldEncoding.Default;
            return (TransferItem<NativeList<T>>)((ReadWriter rw, ref NativeList<T> value) =>
            { if (!checkOverride || !Storage.TryTransfer(rw, ref value)) rw.Items(ref value, item); });
        }
        static Delegate DictionaryTransfer<TKey, TValue>(StorageFieldEncoding encoding, bool collection)
        {
            var key = Element<TKey>(StorageFieldEncoding.Default); var item = Element<TValue>(encoding);
            bool checkOverride = !collection && encoding == StorageFieldEncoding.Default;
            return (TransferItem<Dictionary<TKey, TValue>>)((ReadWriter rw, ref Dictionary<TKey, TValue> value) =>
            { if (!checkOverride || !Storage.TryTransfer(rw, ref value)) rw.Items(ref value, key, item); });
        }
        static Delegate RectangularTransfer<TArray, T>(StorageFieldEncoding encoding, bool collection) where TArray : class
        {
            var item = Element<T>(encoding);
            bool checkOverride = !collection && encoding == StorageFieldEncoding.Default;
            return (TransferItem<TArray>)((ReadWriter rw, ref TArray value) =>
            { if (!checkOverride || !Storage.TryTransfer(rw, ref value)) rw.RectangularItems(ref value, item); });
        }
        static Delegate RecordTransfer<T>(StorageFieldEncoding encoding, bool collection)
        {
            if (encoding == StorageFieldEncoding.Json)
                return (TransferItem<T>)((ReadWriter rw, ref T value) => { RequireConcreteType(rw, value); rw.JsonField(ref value); });
            return (TransferItem<T>)((ReadWriter rw, ref T value) => { RequireConcreteType(rw, value); rw.Value(ref value); });
        }
        static Delegate PolymorphicTransfer<T>(StorageFieldEncoding encoding, bool collection) where T : class =>
            (TransferItem<T>)((ReadWriter rw, ref T value) => rw.Polymorphic(ref value));
        static void RequireConcreteType<T>(ReadWriter rw, T value)
        { if (!typeof(T).IsValueType && !rw.IsReading && value != null && value.GetType() != typeof(T)) Throw.Storage("Derived value requires Polymorphic encoding: " + typeof(T)); }
        internal static bool IsCollection(Type type)
        {
            if (type.IsArray) return true;
            if (!type.IsGenericType) return false;
            var shape = type.GetGenericTypeDefinition();
            return shape == typeof(List<>) || shape == typeof(Dictionary<,>) || shape == typeof(HashSet<>) ||
                shape == typeof(Queue<>) || shape == typeof(Stack<>) || shape == typeof(NativeArray<>) || shape == typeof(NativeList<>);
        }
        internal static bool IsBuiltIn(Type type) => BuiltInIndex(type) >= 0 || type.IsEnum;
        internal static Expression Value(ParameterExpression rw, Expression value, StorageFieldEncoding encoding)
        {
            if (encoding == StorageFieldEncoding.Default)
            {
                int index = BuiltInIndex(value.Type);
                if (index >= 0) return Expression.Call(rw, BuiltIns.Get(value.Type, index).Method, value);
            }
            return Expression.Invoke(Expression.Constant(Get(value.Type, encoding)), rw, value);
        }
        static Expression WithValueOverride(ParameterExpression rw, Expression value, Expression fallback) =>
            Expression.IfThenElse(Expression.Call(typeof(Storage).GetMethod(nameof(Storage.TryTransfer), BindingFlags.Static | BindingFlags.NonPublic)
                .MakeGenericMethod(value.Type), rw, value), Expression.Empty(), fallback);
    }
}
