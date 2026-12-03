using System;
using System.Linq.Expressions;

namespace DCFApixels.WhimTex.Storage
{
    public sealed partial class ReadWriter
    {
        // Shape: Sequence(2) { packed int[] dimensions, Sequence(elements in row-major order) }.
        // The last index varies fastest. Keep zero-length dimensions, including trailing ones.
        internal void RectangularItems<TArray, T>(ref TArray values, TransferItem<T> transfer) where TArray : class
        {
            if (Null(values == null)) { if (IsReading) values = null; return; }
            int checkpoint = nativeReads?.Count ?? 0;
            try
            {
                var source = (Array)(object)values;
                int rank = RectangularAccess<TArray, T>.Rank;
                int[] dimensions = IsReading ? null : new int[rank];
                if (!IsReading)
                    for (int i = 0; i < rank; i++)
                    {
                        if (source.GetLowerBound(i) != 0) Throw.Storage("Non-zero array lower bounds are unsupported.");
                        dimensions[i] = source.GetLength(i);
                    }
                Begin(WireKind.Sequence);
                if (wire.BeginSequence(2) != 2) Throw.Storage("Rectangular array requires dimensions and elements.");
                TransferElement(0, ref dimensions, DimensionItem);
                if (dimensions == null || dimensions.Length != rank) Throw.Storage("Wrong rectangular array rank.");
                long total = 1;
                foreach (int length in dimensions)
                {
                    if (length < 0 || length > wire.Limits.MaxItems) Throw.Storage("Array dimension exceeds limit.");
                    total = checked(total * length);
                }
                if (total > wire.Limits.MaxItems) Throw.Storage("Rectangular array element count exceeds limit.");
                var payload = new RectangularPayload<TArray, T> { Values = values, Dimensions = dimensions, Count = (int)total, Transfer = transfer };
                TransferElement(1, ref payload, RectangularPayload<TArray, T>.Item);
                wire.EndSequence(); values = payload.Values;
            }
            catch { RollbackNativeReads(checkpoint); throw; }
        }
        static readonly TransferItem<int[]> DimensionItem = (ReadWriter rw, ref int[] value) => rw.Value(ref value);

        struct RectangularPayload<TArray, T> where TArray : class
        {
            internal TArray Values;
            internal int[] Dimensions;
            internal int Count;
            internal TransferItem<T> Transfer;
            internal static readonly TransferItem<RectangularPayload<TArray, T>> Item = (ReadWriter rw, ref RectangularPayload<TArray, T> payload) =>
            {
                rw.Begin(WireKind.Sequence);
                if (rw.wire.BeginSequence(payload.Count) != payload.Count) Throw.Storage("Array dimensions and element count disagree.");
                var result = rw.IsReading ? RectangularAccess<TArray, T>.Create(payload.Dimensions) : payload.Values;
                var index = new int[payload.Dimensions.Length];
                for (int i = 0; i < payload.Count; i++)
                {
                    T value = rw.IsReading ? default : RectangularAccess<TArray, T>.Get(result, index);
                    rw.TransferElement(i, ref value, payload.Transfer);
                    if (rw.IsReading) RectangularAccess<TArray, T>.Set(result, index, value);
                    for (int axis = index.Length - 1; axis >= 0; axis--)
                    { if (++index[axis] < payload.Dimensions[axis]) break; index[axis] = 0; }
                }
                rw.wire.EndSequence(); payload.Values = result;
            };
        }

        static class RectangularAccess<TArray, T> where TArray : class
        {
            internal static readonly int Rank = typeof(TArray).GetArrayRank();
            internal static readonly Func<int[], TArray> Create;
            internal static readonly Func<TArray, int[], T> Get;
            internal static readonly Action<TArray, int[], T> Set;
            static RectangularAccess()
            {
                var array = Expression.Parameter(typeof(TArray));
                var indices = Expression.Parameter(typeof(int[]));
                var value = Expression.Parameter(typeof(T));
                var axes = new Expression[Rank];
                for (int i = 0; i < Rank; i++) axes[i] = Expression.ArrayIndex(indices, Expression.Constant(i));
                var element = Expression.ArrayAccess(array, axes);
                Create = Expression.Lambda<Func<int[], TArray>>(Expression.NewArrayBounds(typeof(T), axes), indices).Compile();
                Get = Expression.Lambda<Func<TArray, int[], T>>(element, array, indices).Compile();
                Set = Expression.Lambda<Action<TArray, int[], T>>(Expression.Assign(element, value), array, indices, value).Compile();
            }
        }
    }
}
