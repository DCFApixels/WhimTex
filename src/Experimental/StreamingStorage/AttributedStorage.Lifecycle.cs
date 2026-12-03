using System;
using System.Linq.Expressions;
using System.Reflection;

namespace DCFApixels.WhimTex.Storage
{
    public static partial class AttributedStorage
    {
        // Discover once with the fields. IO only invokes the cached typed callback.
        static void Lifecycle<T>(out CanWriteVersion<T> canWrite, out CompleteRead<T> completed) where T : ITransferable
        {
            MethodInfo writer = null, reader = null;
            for (var type = typeof(T); type != null && type != typeof(object); type = type.BaseType)
            {
                foreach (var method in type.GetMethods(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                {
                    bool writes = method.IsDefined(typeof(StorageCanWriteVersionAttribute), false);
                    bool reads = method.IsDefined(typeof(StorageAfterReadAttribute), false);
                    if (!writes && !reads) continue;
                    var parameters = method.GetParameters();
                    if (writes && reads || method.IsStatic || method.IsGenericMethodDefinition || method.IsAbstract ||
                        parameters.Length != 1 || parameters[0].ParameterType != typeof(int) ||
                        method.ReturnType != (writes ? typeof(bool) : typeof(void)))
                        Throw.Argument("Invalid storage lifecycle method: " + typeof(T).FullName + "." + method.Name);
                    if (writes)
                    {
                        if (writer != null) Throw.Argument("Duplicate StorageCanWriteVersion method on " + typeof(T));
                        writer = method;
                    }
                    else
                    {
                        if (reader != null) Throw.Argument("Duplicate StorageAfterRead method on " + typeof(T));
                        reader = method;
                    }
                }
            }
            canWrite = writer == null ? null : CompileLifecycle<T, CanWriteVersion<T>>(writer);
            completed = reader == null ? null : CompileLifecycle<T, CompleteRead<T>>(reader);
        }
        static TDelegate CompileLifecycle<T, TDelegate>(MethodInfo method) where TDelegate : Delegate
        {
            var value = Expression.Parameter(typeof(T).MakeByRefType(), "value");
            var version = Expression.Parameter(typeof(int), "version");
            return Expression.Lambda<TDelegate>(Expression.Call(value, method, version), value, version).Compile();
        }
    }
}
