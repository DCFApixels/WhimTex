using System;
using System.Collections.Generic;
using System.Linq.Expressions;

namespace DCFApixels.WhimTex.Storage
{
    public static partial class AttributedStorage
    {
        static RecordDependency[] DescribeDependencies(List<FieldDescription> fields)
        {
            var result = new List<RecordDependency>();
            foreach (var field in fields) Collect(field.Field.FieldType, field.Attribute.Encoding, field.Attribute, result);
            return result.ToArray();
        }
        static void Collect(Type type, StorageFieldEncoding encoding, StorageFieldAttribute field, List<RecordDependency> result)
        {
            if (StorageValueTransfer.IsCollection(type))
            {
                var args = type.IsArray ? new[] { type.GetElementType() } : type.GetGenericArguments();
                for (int i = 0; i < args.Length; i++) Collect(args[i], args.Length == 2 && i == 0 ? StorageFieldEncoding.Default : encoding, field, result);
                return;
            }
            if (!typeof(ITransferable).IsAssignableFrom(type) || encoding == StorageFieldEncoding.Polymorphic ||
                encoding == StorageFieldEncoding.Default && (type.IsAbstract || type.IsInterface)) return;
            result.Add(new RecordDependency(type, field.Id, field.Name));
        }
        static Expression TransferValue(ParameterExpression rw, Expression value, StorageFieldEncoding encoding)
            => StorageValueTransfer.Value(rw, value, encoding);
    }
}
