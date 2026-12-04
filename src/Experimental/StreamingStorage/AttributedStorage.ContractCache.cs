// Copyright (c) All contributors. All rights reserved.
// Adapted from MessagePack for C#, revision c633b45a2274c7a047a9e6664d039cd34607bd5a.
// MIT license and upstream attribution: ThirdPartyNotices.md, MessagePack for C#.
using System;
using System.Runtime.CompilerServices;
using System.Threading;

namespace DCFApixels.WhimTex.Storage
{
    internal static partial class AttributedStorage
    {
        // Concrete contracts avoid first-use preparation of a separate generic cache in Mono.
        // Append-only type cache. Readers never lock; a writer publishes complete immutable entries.
        // Unlike the upstream tail insertion, immutable chains let readers traverse Next without fences.
        sealed class ContractCache
        {
            Entry[] buckets = new Entry[8];
            readonly object writerLock = new object();
            int count;
            bool creating;

            sealed class Entry
            {
                internal readonly Type Key;
                internal readonly Contract Value;
                internal readonly int Hash;
                internal readonly Entry Next;
                internal Entry(Type key, Contract value, int hash, Entry next)
                { Key = key; Value = value; Hash = hash; Next = next; }
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            internal bool TryGetValue(Type key, out Contract value)
            {
                var table = Volatile.Read(ref buckets);
                for (var entry = Volatile.Read(ref table[key.GetHashCode() & (table.Length - 1)]);
                    entry != null; entry = entry.Next)
                    if (entry.Key == key) { value = entry.Value; return true; }
                value = default;
                return false;
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            internal Contract GetOrAdd(Type key, Func<Type, Contract> factory)
                => TryGetValue(key, out var value) ? value : Add(key, factory);

            [MethodImpl(MethodImplOptions.NoInlining)]
            Contract Add(Type key, Func<Type, Contract> factory)
            {
                lock (writerLock)
                {
                    if (TryGetValue(key, out var value)) return value;
                    // Our contract builder has no user callbacks. Reject recursive misses instead of
                    // publishing a partial value or recursing until stack overflow. Existing hits are safe.
                    if (creating) Throw.InvalidOperation("Recursive type-cache factory.");
                    creating = true;
                    try { value = factory(key); }
                    finally { creating = false; }

                    var table = buckets;
                    if (count >= table.Length - (table.Length >> 2))
                    {
                        var expanded = Expand(table);
                        int hash = key.GetHashCode(), slot = hash & (expanded.Length - 1);
                        expanded[slot] = new Entry(key, value, hash, expanded[slot]);
                        Volatile.Write(ref buckets, expanded);
                    }
                    else
                    {
                        int hash = key.GetHashCode(), slot = hash & (table.Length - 1);
                        Volatile.Write(ref table[slot], new Entry(key, value, hash, table[slot]));
                    }
                    count++;
                    return value;
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            static Entry[] Expand(Entry[] table)
            {
                var expanded = new Entry[checked(table.Length * 2)];
                foreach (var head in table)
                    for (var entry = head; entry != null; entry = entry.Next)
                    {
                        int index = entry.Hash & (expanded.Length - 1);
                        expanded[index] = new Entry(entry.Key, entry.Value, entry.Hash, expanded[index]);
                    }
                return expanded;
            }
        }
    }
}
