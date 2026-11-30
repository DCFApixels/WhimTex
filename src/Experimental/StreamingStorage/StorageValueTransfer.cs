using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using System.Threading;
using Unity.Collections;

namespace DCFApixels.WhimTex.Storage
{
    // Shared by attributes and manual Items. Delegates never capture a registry or comparer.
    internal static class StorageValueTransfer
    {
        static readonly ConcurrentDictionary<(Type, StorageFieldEncoding, bool), Lazy<Delegate>> Cache =
            new ConcurrentDictionary<(Type, StorageFieldEncoding, bool), Lazy<Delegate>>();
        static readonly MethodInfo[] Methods = typeof(ReadWriter).GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        static readonly Dictionary<Type, MethodInfo> Values = Methods
            .Where(m => m.Name == nameof(ReadWriter.Field) && !m.IsGenericMethod && m.GetParameters().Length == 1)
            .ToDictionary(m => m.GetParameters()[0].ParameterType.GetElementType());

        internal static TransferItem<T> Get<T>(bool collection = false) => collection
            ? GetCached(ref TypedTransfer<T>.Collection, true)
            : GetCached(ref TypedTransfer<T>.Value, false);
        static TransferItem<T> GetCached<T>(ref TransferItem<T> slot, bool collection)
        {
            var cached = Volatile.Read(ref slot);
            if (cached != null) return cached;
            cached = (TransferItem<T>)Get(typeof(T), StorageFieldEncoding.Default, collection);
            Volatile.Write(ref slot, cached);
            return cached;
        }
        static class TypedTransfer<T>
        {
            // Cache the dispatch delegate, not a replaceable value/record registration.
            internal static TransferItem<T> Value, Collection;
        }
        static Delegate Get(Type type, StorageFieldEncoding encoding, bool collection = false) =>
            Cache.GetOrAdd((type, encoding, collection), key => new Lazy<Delegate>(() =>
            {
                // An open instance delegate has exactly (ReadWriter, ref T); no expression is needed.
                if (!key.Item3 && key.Item2 == StorageFieldEncoding.Default && Values.TryGetValue(key.Item1, out var method))
                    return method.CreateDelegate(typeof(TransferItem<>).MakeGenericType(key.Item1));
                var rw = Expression.Parameter(typeof(ReadWriter), "rw");
                var value = Expression.Parameter(key.Item1.MakeByRefType(), "value");
                var body = key.Item3 ? Collection(rw, value, key.Item2) : Value(rw, value, key.Item2);
                return Expression.Lambda(typeof(TransferItem<>).MakeGenericType(key.Item1), body, rw, value).Compile();
            })).Value;

        internal static bool IsCollection(Type type)
        {
            if (type.IsArray) return true;
            if (!type.IsGenericType) return false;
            var shape = type.GetGenericTypeDefinition();
            return shape == typeof(List<>) || shape == typeof(Dictionary<,>) || shape == typeof(HashSet<>) ||
                shape == typeof(Queue<>) || shape == typeof(Stack<>) || shape == typeof(NativeArray<>) || shape == typeof(NativeList<>);
        }
        internal static bool IsBuiltIn(Type type) => Values.ContainsKey(type) || type.IsEnum;

        internal static Expression Value(ParameterExpression rw, Expression value, StorageFieldEncoding encoding)
        {
            var type = value.Type;
            if (encoding == StorageFieldEncoding.Default && Values.TryGetValue(type, out var method)) return Expression.Call(rw, method, value);
            if (type.IsEnum && encoding == StorageFieldEncoding.Default)
            {
                var raw = Expression.Variable(Enum.GetUnderlyingType(type), "raw");
                return WithValueOverride(rw, value, Expression.Block(new[] { raw }, Expression.Assign(raw, Expression.Convert(value, raw.Type)), Value(rw, raw, encoding),
                    Expression.IfThen(Expression.Property(rw, nameof(ReadWriter.IsReading)), Expression.Assign(value, Expression.Convert(raw, type)))));
            }
            if (IsCollection(type))
            {
                var collection = Collection(rw, value, encoding);
                return encoding == StorageFieldEncoding.Default ? WithValueOverride(rw, value, collection) : collection;
            }
            if (type.IsPointer || type.IsByRef || type.ContainsGenericParameters || type == typeof(IntPtr) || type == typeof(UIntPtr))
                return Throw.Storage<Expression>("Unsupported storage value type: " + type);
            bool polymorphic = encoding == StorageFieldEncoding.Polymorphic || encoding == StorageFieldEncoding.Default && (type.IsAbstract || type.IsInterface);
            if (polymorphic && type.IsValueType || encoding == StorageFieldEncoding.Json && (type.IsAbstract || type.IsInterface))
                return Throw.Storage<Expression>("Invalid record encoding for " + type);
            string name = polymorphic ? nameof(ReadWriter.Polymorphic) : encoding == StorageFieldEncoding.Json ? nameof(ReadWriter.JsonField) : nameof(ReadWriter.Field);
            int count = encoding == StorageFieldEncoding.Json ? 2 : 1;
            var call = Methods.Single(m => m.Name == name && m.IsGenericMethodDefinition && m.GetParameters().Length == count).MakeGenericMethod(type);
            Expression body = count == 2 ? Expression.Call(rw, call, value, Expression.Constant(false)) : Expression.Call(rw, call, value);
            if (!type.IsValueType && !polymorphic)
                body = Expression.Block(Expression.Call(typeof(StorageValueTransfer).GetMethod(nameof(RequireConcreteType), BindingFlags.Static | BindingFlags.NonPublic)
                    .MakeGenericMethod(type), rw, value), body);
            return body;
        }

        static Expression WithValueOverride(ParameterExpression rw, Expression value, Expression fallback) =>
            Expression.IfThenElse(Expression.Call(typeof(Storage).GetMethod(nameof(Storage.TryTransfer), BindingFlags.Static | BindingFlags.NonPublic)
                .MakeGenericMethod(value.Type), rw, value), Expression.Empty(), fallback);

        static Expression Collection(ParameterExpression rw, Expression value, StorageFieldEncoding encoding)
        {
            var type = value.Type;
            if (!IsCollection(type)) return Throw.Storage<Expression>("Items requires a supported collection: " + type);
            if (type.IsArray && type.GetArrayRank() == 1 && type != type.GetElementType().MakeArrayType())
                return Throw.Storage<Expression>("Non-zero-based vector arrays are unsupported: " + type);
            if (type.IsArray && type.GetArrayRank() > 1)
                return Expression.Call(rw, Methods.Single(m => m.Name == "RectangularItems").MakeGenericMethod(type, type.GetElementType()),
                    value, Handler(type.GetElementType(), encoding));
            var args = type.IsArray ? new[] { type.GetElementType() } : type.GetGenericArguments();
            var definition = type.IsArray ? null : type.GetGenericTypeDefinition();
            var method = Methods.Single(m =>
            {
                if (m.Name != nameof(ReadWriter.Items) || !m.IsGenericMethodDefinition) return false;
                var p = m.GetParameters();
                if (p.Length < 2 || !p[1].ParameterType.IsGenericType || p[1].ParameterType.GetGenericTypeDefinition() != typeof(TransferItem<>)) return false;
                var shape = p[0].ParameterType.GetElementType();
                return type.IsArray ? shape.IsArray : shape.IsGenericType && shape.GetGenericTypeDefinition() == definition;
            }).MakeGenericMethod(args);
            var parameters = new List<Expression> { value };
            for (int i = 0; i < args.Length; i++) parameters.Add(Handler(args[i], args.Length == 2 && i == 0 ? StorageFieldEncoding.Default : encoding));
            var signature = method.GetParameters();
            for (int i = parameters.Count; i < signature.Length; i++)
                parameters.Add(Expression.Constant(signature[i].ParameterType == typeof(Allocator) ? (object)Allocator.Persistent : null, signature[i].ParameterType));
            return Expression.Call(rw, method, parameters);
        }
        static Expression Handler(Type type, StorageFieldEncoding encoding) => Expression.Constant(Get(type, encoding), typeof(TransferItem<>).MakeGenericType(type));
        static void RequireConcreteType<T>(ReadWriter rw, T value) where T : class
        {
            if (!rw.IsReading && value != null && value.GetType() != typeof(T)) Throw.Storage("Derived value requires Polymorphic encoding: " + typeof(T));
        }
    }
}
