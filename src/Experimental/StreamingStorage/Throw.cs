using System;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Runtime.CompilerServices;

namespace DCFApixels.WhimTex.Storage
{
    // Keep exception construction outside the serializer's normal execution paths.
    internal static class Throw
    {
        [DoesNotReturn, MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Storage(string message) => throw new StorageException(message);

        [DoesNotReturn, MethodImpl(MethodImplOptions.NoInlining)]
        internal static T Storage<T>(string message) => throw new StorageException(message);

        [DoesNotReturn, MethodImpl(MethodImplOptions.NoInlining)]
        internal static void ArgumentNull(string parameterName) => throw new ArgumentNullException(parameterName);

        [DoesNotReturn, MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Argument(string message) => throw new ArgumentException(message);

        [DoesNotReturn, MethodImpl(MethodImplOptions.NoInlining)]
        internal static void ArgumentOutOfRange(string parameterName) => throw new ArgumentOutOfRangeException(parameterName);

        [DoesNotReturn, MethodImpl(MethodImplOptions.NoInlining)]
        internal static void InvalidOperation(string message) => throw new InvalidOperationException(message);

        [DoesNotReturn, MethodImpl(MethodImplOptions.NoInlining)]
        internal static void EndOfStream() => throw new EndOfStreamException();

        [DoesNotReturn, MethodImpl(MethodImplOptions.NoInlining)]
        internal static void EndOfStream(string message) => throw new EndOfStreamException(message);
    }
}
