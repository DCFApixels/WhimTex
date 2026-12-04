using System;
using System.Collections.Generic;
using System.Linq.Expressions;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using System.Threading;

namespace DCFApixels.WhimTex.Storage
{
    /// <summary>Attribute contracts compiled once to typed transfers over the ordinary ReadWriter.</summary>
    internal static partial class AttributedStorage
    {
        static readonly ContractCache Contracts = new ContractCache();
        static readonly Func<Type, Contract> BuildContract = Build;
        // Accessed only by Build, under the table's writer lock. No failure map on successful lookups.
        static Dictionary<Type, ExceptionDispatchInfo> failedContracts;

        public static RecordSchema<T> Schema<T>(RecordFactory<T> factory = null) => Get<T>().Schema(factory);

        /// <summary>Explicit factories and migration hooks retain the normal RecordSchema semantics.</summary>
        public static RecordSchema<T> CreateSchema<T>(RecordFactory<T> factory = null,
            CanWriteVersion<T> canWrite = null, CompleteRead<T> afterRead = null)
            => Get<T>().CreateSchema(factory, canWrite, afterRead);

        /// <summary>Invoke the prepared attribute field transfer explicitly.</summary>
        internal static void Transfer<T>(ReadWriter rw, ref T value)
        {
            if (rw == null) Throw.ArgumentNull(nameof(rw));
            Get<T>().Transfer(rw, ref value);
        }

        static Contract<T> Get<T>()
        {
            var cached = Volatile.Read(ref TypedContract<T>.Value);
            if (cached != null) return cached;
            cached = (Contract<T>)Get(typeof(T));
            Volatile.Write(ref TypedContract<T>.Value, cached);
            return cached;
        }
        static class TypedContract<T>
        {
            // Publish only completed contracts. Failed construction keeps its original exception type.
            internal static Contract<T> Value;
        }
        static Contract Get(Type type) => Contracts.GetOrAdd(type, BuildContract);

        static Contract Build(Type type)
        {
            if (failedContracts != null) ThrowCachedFailure(type);
            try
            {
                if (type.IsAbstract || type.ContainsGenericParameters || typeof(UnityEngine.Object).IsAssignableFrom(type))
                    Throw.Argument("Attribute records must be concrete non-Unity types: " + type);
                return (Contract)Activator.CreateInstance(typeof(Contract<>).MakeGenericType(type));
            }
            catch (Exception error) { return RememberFailure(type, error); }
        }
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void ThrowCachedFailure(Type type)
        { if (failedContracts.TryGetValue(type, out var failure)) failure.Throw(); }
        [MethodImpl(MethodImplOptions.NoInlining)]
        static Contract RememberFailure(Type type, Exception error)
        {
            if (error is TargetInvocationException invocation && invocation.InnerException != null) error = invocation.InnerException;
            var saved = ExceptionDispatchInfo.Capture(error);
            if (failedContracts == null) failedContracts = new Dictionary<Type, ExceptionDispatchInfo>();
            failedContracts.Add(type, saved);
            saved.Throw(); return null;
        }

        abstract class Contract
        {
            internal StorageRecordAttribute Record;
        }

        sealed class Contract<T> : Contract
        {
            internal readonly TransferItem<T> Transfer;
            readonly RecordSchema.Definition definition;
            readonly RecordDependency[] dependencies;
            readonly CanWriteVersion<T> canWriteVersion;
            readonly CompleteRead<T> completeRead;
            readonly UnknownDataHandling unknownData;
            readonly UnregisteredTypeHandling unregisteredTypes;
            readonly Lazy<RecordFactory<T>> factory;
            RecordSchema<T> schema;
            internal RecordSchema<T> Schema(RecordFactory<T> create)
            {
                create ??= factory.Value;
                var cached = Volatile.Read(ref schema);
                if (cached == null) lock (this)
                {
                    cached = schema;
                    if (cached == null) { cached = CreateSchema(create, null, null); Volatile.Write(ref schema, cached); }
                }
                if (!cached.Factory.Equals(create)) Throw.InvalidOperation("A cached attribute contract already uses a different factory. Use CreateSchema for an independent contract.");
                return cached;
            }
            public Contract()
            {
                var type = typeof(T);
                Record = type.GetCustomAttribute<StorageRecordAttribute>(false);
                if (Record == null) Throw.Argument("Missing StorageRecord on " + type);
                if (Record.Aliases == null) Throw.ArgumentNull(nameof(Record.Aliases));
                unknownData = type.GetCustomAttribute<StorageUnknownDataAttribute>(false)?.Handling ?? UnknownDataHandling.Inherit;
                unregisteredTypes = type.GetCustomAttribute<StorageUnregisteredTypesAttribute>(false)?.Handling ?? UnregisteredTypeHandling.Inherit;
                var fields = DescribeFields(type);
                var versions = new List<StorageVersionAttribute>(type.GetCustomAttributes<StorageVersionAttribute>(false));
                if (versions.Count == 0) versions.Add(new StorageVersionAttribute(1, 1));
                var layouts = new RecordLayout[versions.Count];
                for (int i = 0; i < versions.Count; i++)
                {
                    var keys = new List<FieldKey>();
                    foreach (var field in fields)
                        if (field.InVersion(versions[i].Version)) keys.Add(new FieldKey(field.Attribute.Id, field.Attribute.Name));
                    layouts[i] = new RecordLayout(versions[i].Version, versions[i].MinimumReaderVersion, keys.ToArray()) { StrictVersion = versions[i].StrictVersion };
                }
                foreach (var field in fields)
                    if (!versions.Exists(version => field.InVersion(version.Version)))
                        Throw.Argument("Field is absent from every declared layout: " + field.Field);
                // Validate and retain the complete definition before compiling any delegates.
                definition = new RecordSchema.Definition(Record.TypeId, Record.VersionKey, layouts);
                Lifecycle<T>(out canWriteVersion, out completeRead);
                Transfer = CompileTransfer<T>(fields);
                dependencies = DescribeDependencies(fields);
                factory = new Lazy<RecordFactory<T>>(CreateFactory<T>);
            }
            internal RecordSchema<T> CreateSchema(RecordFactory<T> create, CanWriteVersion<T> canWrite, CompleteRead<T> afterRead)
                => new RecordSchema<T>(definition, create ?? factory.Value, canWrite ?? canWriteVersion, afterRead ?? completeRead, Transfer)
                    { Dependencies = dependencies, UnknownDataPolicy = unknownData, UnregisteredTypesPolicy = unregisteredTypes, Aliases = Record.Aliases };
        }

        sealed class FieldDescription
        {
            internal FieldInfo Field;
            internal StorageFieldAttribute Attribute;
            internal bool InVersion(int version) => version >= Attribute.SinceVersion && version <= Attribute.UntilVersion;
        }

        static List<FieldDescription> DescribeFields(Type type)
        {
            var fields = new List<FieldDescription>();
            var ids = new HashSet<int>();
            var names = new HashSet<string>(StringComparer.Ordinal);
            for (var owner = type; owner != null; owner = owner.BaseType)
                foreach (var field in owner.GetFields(BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic))
                {
                    var attribute = field.GetCustomAttribute<StorageFieldAttribute>(false);
                    if (attribute == null) continue;
                    _ = new FieldKey(attribute.Id, attribute.Name);
                    if (!ids.Add(attribute.Id) || !names.Add(attribute.Name)) Throw.Argument("Duplicate storage field ID/key in " + type);
                    if (field.IsStatic || field.IsInitOnly || field.IsLiteral || field.IsNotSerialized)
                        Throw.Argument("StorageField requires a mutable instance field: " + field);
                    if (attribute.SinceVersion < 1 || attribute.UntilVersion < attribute.SinceVersion)
                        Throw.Argument("Invalid field version interval: " + field);
                    if (attribute.Encoding < StorageFieldEncoding.Default || attribute.Encoding > StorageFieldEncoding.Json)
                        Throw.Argument("Invalid field encoding: " + field);
                    fields.Add(new FieldDescription { Field = field, Attribute = attribute });
                }
            fields.Sort((a, b) => a.Attribute.Id.CompareTo(b.Attribute.Id));
            return fields;
        }

        static RecordFactory<T> CreateFactory<T>()
        {
            var type = typeof(T);
            var version = Expression.Parameter(typeof(int), "version");
            NewExpression create;
            if (type.IsValueType) create = Expression.New(type);
            else
            {
                var constructor = type.GetConstructor(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null);
                if (constructor == null) return Throw.Storage<RecordFactory<T>>("Supply an explicit factory for " + type);
                create = Expression.New(constructor);
            }
            return Expression.Lambda<RecordFactory<T>>(create, version).Compile();
        }

        static TransferItem<T> CompileTransfer<T>(List<FieldDescription> fields)
        {
            var rw = Expression.Parameter(typeof(ReadWriter), "rw");
            var value = Expression.Parameter(typeof(T).MakeByRefType(), "value");
            var cases = new List<SwitchCase>();
            foreach (var field in fields)
            {
                var attribute = field.Attribute;
                Expression body = StorageValueTransfer.Value(rw, Expression.Field(value, field.Field), attribute.Encoding);
                if (attribute.SinceVersion != 1 || attribute.UntilVersion != int.MaxValue)
                    body = Expression.IfThen(Expression.AndAlso(
                        Expression.GreaterThanOrEqual(Expression.Property(rw, nameof(ReadWriter.Version)), Expression.Constant(attribute.SinceVersion)),
                        Expression.LessThanOrEqual(Expression.Property(rw, nameof(ReadWriter.Version)), Expression.Constant(attribute.UntilVersion))), body);
                cases.Add(Expression.SwitchCase(body, Expression.Constant(attribute.Id)));
            }
            int max = fields.Count == 0 ? -1 : fields[fields.Count - 1].Attribute.Id;
            // Gaps are valid IDs reserved for removed fields; EndWrite must not stop at the first gap.
            var otherwise = Expression.IfThen(Expression.GreaterThan(Expression.Property(rw, nameof(ReadWriter.FieldID)), Expression.Constant(max)),
                Expression.Call(rw, nameof(ReadWriter.EndWrite), Type.EmptyTypes));
            var end = Expression.Label("end");
            var loop = Expression.Loop(Expression.IfThenElse(Expression.Call(rw, nameof(ReadWriter.Next), Type.EmptyTypes),
                Expression.Switch(Expression.Property(rw, nameof(ReadWriter.FieldID)), otherwise, cases.ToArray()), Expression.Break(end)), end);
            return Expression.Lambda<TransferItem<T>>(loop, rw, value).Compile();
        }
    }
}
