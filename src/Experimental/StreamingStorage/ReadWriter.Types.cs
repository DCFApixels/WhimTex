using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace DCFApixels.WhimTex.Storage
{
    public sealed partial class ReadWriter
    {
        // Only the opt-in runtime path uses these session-owned caches; no global registry mutation.
        Dictionary<object, RecordSchema> runtimeTypes;
        Dictionary<RecordSchema, StorageRegistry> knownScopes;

        /// <summary>Declare a concrete polymorphic implementation before Next. Seal follows its dependencies.</summary>
        public void KnownType<T>()
        {
            if (preparation != null)
            {
                if (preparation.TypeId == null || preparation.Visited || preparation.KnownTypes.Contains(typeof(T)))
                    Throw.Storage("Declare each KnownType once after Record and before Next.");
                RuntimeTypeReference.Validate(typeof(T)); preparation.KnownTypes.Add(typeof(T)); return;
            }
            ref var frame = ref Current;
            if (!frame.RecordDeclared || frame.Id >= 0 || frame.DefinedKnownTypes >= frame.Schema.KnownTypes.Length ||
                frame.Schema.KnownTypes[frame.DefinedKnownTypes] != typeof(T))
                Throw.Storage("KnownType differs from the prepared contract.");
            frame.DefinedKnownTypes++;
        }

        /// <summary>Descendants inherit this policy unless their own contract overrides it.</summary>
        public void UnregisteredTypes(UnregisteredTypeHandling handling)
        {
            if ((uint)handling > (uint)UnregisteredTypeHandling.Inherit) Throw.ArgumentOutOfRange(nameof(handling));
            if (preparation != null)
            {
                if (preparation.TypeId == null || preparation.Visited || preparation.UnregisteredTypesDeclared)
                    Throw.Storage("Declare UnregisteredTypes once after Record and before Next.");
                preparation.UnregisteredTypes = handling; preparation.UnregisteredTypesDeclared = true; return;
            }
            ref var frame = ref Current;
            if (!frame.RecordDeclared || frame.Active || frame.Finished || frame.UnregisteredTypesDeclared ||
                !frame.Schema.UnregisteredTypesDeclared || frame.Schema.UnregisteredTypesPolicy != handling)
                Throw.Storage("UnregisteredTypes differs from the prepared contract.");
            frame.UnregisteredTypesDeclared = true;
        }

        bool AllowsUnregistered(RecordSchema schema = null)
        {
            if (schema != null && schema.UnregisteredTypesPolicy != UnregisteredTypeHandling.Inherit)
                return schema.UnregisteredTypesPolicy == UnregisteredTypeHandling.AssemblyQualifiedName;
            return depth == 0 ? defaultAllowUnregisteredTypes : Current.AllowUnregisteredTypes;
        }
        void RequireUnregistered()
        { if (!AllowsUnregistered()) Throw.Storage("Unregistered type: register it, declare KnownType, or enable AssemblyQualifiedName."); }

        internal RecordSchema<T> RootSchema<T>(out bool runtimeType)
        {
            runtimeType = !registry.TryValue<T>(out var registered);
            if (!runtimeType) return StorageRegistry.RequireRecord(registered);
            // An unregistered root has no containing contract to grant permission.
            // Refuse before running its factory or Transfer when fallback is disabled.
            if (!defaultAllowUnregisteredTypes) Throw.Storage("Unregistered type: " + typeof(T));
            var schema = Storage.Schema<T>();
            bool allowed = schema.UnregisteredTypesPolicy == UnregisteredTypeHandling.AssemblyQualifiedName ||
                schema.UnregisteredTypesPolicy == UnregisteredTypeHandling.Inherit && defaultAllowUnregisteredTypes;
            if (!allowed) Throw.Storage("Unregistered type: " + typeof(T));
            return schema;
        }
        IStorageValue<T> ResolveValue<T>()
        {
            if (registry.TryValue<T>(out var value)) return value;
            for (int i = depth - 1; i >= 0; i--)
                if (frames[i].KnownScope != null && frames[i].KnownScope.TryValue<T>(out value)) return value;
            RequireUnregistered(); return Storage.Schema<T>();
        }
        RecordSchema ResolveRegistered(Type type)
        {
            var schema = registry.FindValue(type);
            for (int i = depth - 1; schema == null && i >= 0; i--) schema = frames[i].KnownScope?.FindValue(type);
            return schema;
        }
        RecordSchema ResolveStable(string id)
        {
            var schema = registry.Resolve(id);
            for (int i = depth - 1; schema == null && i >= 0; i--) schema = frames[i].KnownScope?.Resolve(id);
            return schema;
        }
        StorageRegistry KnownScope(RecordSchema owner)
        {
            if (knownScopes != null && knownScopes.TryGetValue(owner, out var scope)) { scope.ValidateParent(); return scope; }
            scope = new StorageRegistry(registry);
            scope.AddKnownTypes(new List<RecordSchema> { owner }); scope.Seal();
            (knownScopes ??= new Dictionary<RecordSchema, StorageRegistry>()).Add(owner, scope); return scope;
        }
        RecordSchema RuntimeSchema(Type type)
        {
            if (runtimeTypes != null && runtimeTypes.TryGetValue(type, out var schema)) return schema;
            schema = RuntimeTypeReference.Prepare(type);
            (runtimeTypes ??= new Dictionary<object, RecordSchema>()).Add(type, schema);
            runtimeTypes[ClrName(schema)] = schema;
            return schema;
        }
        internal string ClrName(RecordSchema schema)
            => schema.ClrTypeId ?? (schema.ClrTypeId = RuntimeTypeReference.Prefix + schema.RuntimeType.AssemblyQualifiedName);
        RecordSchema ResolveClr(string id, Type expected)
        {
            RequireUnregistered();
            RecordSchema schema = null;
            if (runtimeTypes != null) runtimeTypes.TryGetValue(id, out schema);
            var type = schema?.RuntimeType ?? RuntimeTypeReference.Resolve(id, wire.Limits.MaxDepth);
            if (type == null) return null; // Do not cache missing types: another assembly can be loaded later.
            if (!expected.IsAssignableFrom(type)) Throw.Storage("CLR record type is not assignable to " + expected);
            return ResolveRegistered(type) ?? schema ?? RuntimeSchema(type);
        }
    }

    internal static class RuntimeTypeReference
    {
        internal const string Prefix = "$clr:";
        internal static bool IsClr(string id) => id != null && id.StartsWith(Prefix, StringComparison.Ordinal);
        internal static void Validate(Type type)
        {
            if (type.IsAbstract || type.IsInterface || type.ContainsGenericParameters || type.IsPointer || type.IsByRef ||
                typeof(UnityEngine.Object).IsAssignableFrom(type)) Throw.Argument("A concrete non-Unity record type is required: " + type);
        }
        static RecordSchema PrepareType<T>() => Storage.Schema<T>();
        static class Preparation
        {
            internal static readonly MethodInfo Method = typeof(RuntimeTypeReference).GetMethod(nameof(PrepareType), BindingFlags.NonPublic | BindingFlags.Static);
        }
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static RecordSchema Prepare(Type type)
        {
            Validate(type);
            // Reflection is limited to first discovery; subsequent IO uses the ordinary typed contract.
            var prepare = (Func<RecordSchema>)Preparation.Method.MakeGenericMethod(type).CreateDelegate(typeof(Func<RecordSchema>));
            return prepare();
        }
        internal static Type Resolve(string id, int maxDepth)
        {
            if (id.Length == Prefix.Length) Throw.Storage("Empty AssemblyQualifiedName reference.");
            int nesting = 0;
            foreach (char c in id)
            {
                if (c == '[' && ++nesting > maxDepth) Throw.Storage("CLR type nesting limit exceeded.");
                if (c == ']' && --nesting < 0) Throw.Storage("Invalid AssemblyQualifiedName reference.");
            }
            if (nesting != 0) Throw.Storage("Invalid AssemblyQualifiedName reference.");
            return Type.GetType(id.Substring(Prefix.Length), FindAssembly, FindType, false);
        }
        static Assembly FindAssembly(AssemblyName name)
        {
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
                if (assembly.FullName == name.FullName) return assembly;
            return null;
        }
        static Type FindType(Assembly assembly, string name, bool ignoreCase)
            => assembly?.GetType(name, false, ignoreCase);
    }
}
