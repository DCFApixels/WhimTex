using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq.Expressions;
using System.Reflection;
using System.Threading;
using Unity.Collections;

namespace DCFApixels.WhimTex.Storage
{
    // Resolve only the requested Field/factory on first use. No method scans or compiled collection expressions.
    internal static class StorageValueTransfer
    {
        static readonly ConcurrentDictionary<(Type, StorageFieldEncoding, bool), Lazy<Delegate>> Cache =
            new ConcurrentDictionary<(Type, StorageFieldEncoding, bool), Lazy<Delegate>>();

        sealed class BuiltIn
        {
            readonly Type type;
            MethodInfo method;
            Delegate transfer;
            internal BuiltIn(Type type) { this.type = type; }
            internal MethodInfo Method => method ?? (method = typeof(ReadWriter).GetMethod(nameof(ReadWriter.Field), new[] { type.MakeByRefType() }));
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
        static class BuiltIns
        {
            internal static readonly Dictionary<Type, BuiltIn> Values = Create();
            static Dictionary<Type, BuiltIn> Create()
            {
                var result = new Dictionary<Type, BuiltIn>(32);
                result.Add(typeof(bool), new BuiltIn(typeof(bool)));
                result.Add(typeof(int), new BuiltIn(typeof(int)));
                result.Add(typeof(uint), new BuiltIn(typeof(uint)));
                result.Add(typeof(long), new BuiltIn(typeof(long)));
                result.Add(typeof(ulong), new BuiltIn(typeof(ulong)));
                result.Add(typeof(float), new BuiltIn(typeof(float)));
                result.Add(typeof(double), new BuiltIn(typeof(double)));
                result.Add(typeof(byte), new BuiltIn(typeof(byte)));
                result.Add(typeof(sbyte), new BuiltIn(typeof(sbyte)));
                result.Add(typeof(short), new BuiltIn(typeof(short)));
                result.Add(typeof(ushort), new BuiltIn(typeof(ushort)));
                result.Add(typeof(char), new BuiltIn(typeof(char)));
                result.Add(typeof(string), new BuiltIn(typeof(string)));
                result.Add(typeof(byte[]), new BuiltIn(typeof(byte[])));
                result.Add(typeof(float[]), new BuiltIn(typeof(float[])));
                result.Add(typeof(int[]), new BuiltIn(typeof(int[])));
                result.Add(typeof(string[]), new BuiltIn(typeof(string[])));
                result.Add(typeof(UnityEngine.Vector2), new BuiltIn(typeof(UnityEngine.Vector2)));
                result.Add(typeof(UnityEngine.Vector3), new BuiltIn(typeof(UnityEngine.Vector3)));
                result.Add(typeof(UnityEngine.Vector4), new BuiltIn(typeof(UnityEngine.Vector4)));
                result.Add(typeof(UnityEngine.Color), new BuiltIn(typeof(UnityEngine.Color)));
                result.Add(typeof(UnityEngine.Quaternion), new BuiltIn(typeof(UnityEngine.Quaternion)));
                result.Add(typeof(UnityEngine.Color32), new BuiltIn(typeof(UnityEngine.Color32)));
                result.Add(typeof(UnityEngine.Vector2Int), new BuiltIn(typeof(UnityEngine.Vector2Int)));
                result.Add(typeof(UnityEngine.Vector3Int), new BuiltIn(typeof(UnityEngine.Vector3Int)));
                result.Add(typeof(System.Numerics.Vector2), new BuiltIn(typeof(System.Numerics.Vector2)));
                result.Add(typeof(System.Numerics.Vector3), new BuiltIn(typeof(System.Numerics.Vector3)));
                result.Add(typeof(System.Numerics.Vector4), new BuiltIn(typeof(System.Numerics.Vector4)));
                result.Add(typeof(System.Numerics.Quaternion), new BuiltIn(typeof(System.Numerics.Quaternion)));
                result.Add(typeof(UnityEngine.Matrix4x4), new BuiltIn(typeof(UnityEngine.Matrix4x4)));
                result.Add(typeof(decimal), new BuiltIn(typeof(decimal)));
                result.Add(typeof(Guid), new BuiltIn(typeof(Guid)));
                return result;
            }
        }
        internal static TransferItem<T> Get<T>(bool collection = false) => collection
            ? GetCached(ref TypedTransfer<T>.Collection, true) : GetCached(ref TypedTransfer<T>.Value, false);
        static TransferItem<T> GetCached<T>(ref TransferItem<T> slot, bool collection)
        {
            var cached = Volatile.Read(ref slot);
            if (cached != null) return cached;
            cached = (TransferItem<T>)Get(typeof(T), StorageFieldEncoding.Default, collection);
            Volatile.Write(ref slot, cached);
            return cached;
        }
        static class TypedTransfer<T> { internal static TransferItem<T> Value, Collection; }
        static Delegate Get(Type type, StorageFieldEncoding encoding, bool collection = false)
        {
            if (!collection && encoding == StorageFieldEncoding.Default && BuiltIns.Values.TryGetValue(type, out var builtin)) return builtin.Transfer;
            return Cache.GetOrAdd((type, encoding, collection), key => new Lazy<Delegate>(() => Create(key.Item1, key.Item2, key.Item3))).Value;
        }
        static Delegate Create(Type type, StorageFieldEncoding encoding, bool collection)
        {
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
                var rw = Expression.Parameter(typeof(ReadWriter), "rw");
                var value = Expression.Parameter(type.MakeByRefType(), "value");
                var raw = Expression.Variable(Enum.GetUnderlyingType(type), "raw");
                var body = WithValueOverride(rw, value, Expression.Block(new[] { raw }, Expression.Assign(raw, Expression.Convert(value, raw.Type)), Value(rw, raw, encoding),
                    Expression.IfThen(Expression.Property(rw, nameof(ReadWriter.IsReading)), Expression.Assign(value, Expression.Convert(raw, type)))));
                return Expression.Lambda(typeof(TransferItem<>).MakeGenericType(type), body, rw, value).Compile();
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
        static Delegate CollectionValue<T>(TransferItem<T> transfer, StorageFieldEncoding encoding, bool collection)
        {
            if (collection || encoding != StorageFieldEncoding.Default) return transfer;
            return (TransferItem<T>)((ReadWriter rw, ref T value) => { if (!Storage.TryTransfer(rw, ref value)) transfer(rw, ref value); });
        }
        static Delegate ArrayTransfer<T>(StorageFieldEncoding encoding, bool collection)
        {
            var item = Element<T>(encoding);
            return CollectionValue<T[]>((ReadWriter rw, ref T[] value) => rw.Items(ref value, item), encoding, collection);
        }
        static Delegate ListTransfer<T>(StorageFieldEncoding encoding, bool collection)
        {
            var item = Element<T>(encoding);
            return CollectionValue<List<T>>((ReadWriter rw, ref List<T> value) => rw.Items(ref value, item), encoding, collection);
        }
        static Delegate SetTransfer<T>(StorageFieldEncoding encoding, bool collection)
        {
            var item = Element<T>(encoding);
            return CollectionValue<HashSet<T>>((ReadWriter rw, ref HashSet<T> value) => rw.Items(ref value, item), encoding, collection);
        }
        static Delegate QueueTransfer<T>(StorageFieldEncoding encoding, bool collection)
        {
            var item = Element<T>(encoding);
            return CollectionValue<Queue<T>>((ReadWriter rw, ref Queue<T> value) => rw.Items(ref value, item), encoding, collection);
        }
        static Delegate StackTransfer<T>(StorageFieldEncoding encoding, bool collection)
        {
            var item = Element<T>(encoding);
            return CollectionValue<Stack<T>>((ReadWriter rw, ref Stack<T> value) => rw.Items(ref value, item), encoding, collection);
        }
        static Delegate NativeArrayTransfer<T>(StorageFieldEncoding encoding, bool collection) where T : unmanaged
        {
            var item = Element<T>(encoding);
            return CollectionValue<NativeArray<T>>((ReadWriter rw, ref NativeArray<T> value) => rw.Items(ref value, item), encoding, collection);
        }
        static Delegate NativeListTransfer<T>(StorageFieldEncoding encoding, bool collection) where T : unmanaged
        {
            var item = Element<T>(encoding);
            return CollectionValue<NativeList<T>>((ReadWriter rw, ref NativeList<T> value) => rw.Items(ref value, item), encoding, collection);
        }
        static Delegate DictionaryTransfer<TKey, TValue>(StorageFieldEncoding encoding, bool collection)
        {
            var key = Element<TKey>(StorageFieldEncoding.Default); var item = Element<TValue>(encoding);
            return CollectionValue<Dictionary<TKey, TValue>>((ReadWriter rw, ref Dictionary<TKey, TValue> value) => rw.Items(ref value, key, item), encoding, collection);
        }
        static Delegate RectangularTransfer<TArray, T>(StorageFieldEncoding encoding, bool collection) where TArray : class
        {
            var item = Element<T>(encoding);
            return CollectionValue<TArray>((ReadWriter rw, ref TArray value) => rw.RectangularItems(ref value, item), encoding, collection);
        }
        static Delegate RecordTransfer<T>(StorageFieldEncoding encoding, bool collection)
        {
            if (encoding == StorageFieldEncoding.Json)
                return (TransferItem<T>)((ReadWriter rw, ref T value) => { RequireConcreteType(rw, value); rw.JsonField(ref value); });
            return (TransferItem<T>)((ReadWriter rw, ref T value) => { RequireConcreteType(rw, value); rw.Field(ref value); });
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
        internal static bool IsBuiltIn(Type type) => BuiltIns.Values.ContainsKey(type) || type.IsEnum;
        internal static Expression Value(ParameterExpression rw, Expression value, StorageFieldEncoding encoding)
        {
            if (encoding == StorageFieldEncoding.Default && BuiltIns.Values.TryGetValue(value.Type, out var builtin))
                return Expression.Call(rw, builtin.Method, value);
            return Expression.Invoke(Expression.Constant(Get(value.Type, encoding)), rw, value);
        }
        static Expression WithValueOverride(ParameterExpression rw, Expression value, Expression fallback) =>
            Expression.IfThenElse(Expression.Call(typeof(Storage).GetMethod(nameof(Storage.TryTransfer), BindingFlags.Static | BindingFlags.NonPublic)
                .MakeGenericMethod(value.Type), rw, value), Expression.Empty(), fallback);
    }
}
