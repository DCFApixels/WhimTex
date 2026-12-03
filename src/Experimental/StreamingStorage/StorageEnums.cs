using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using Unity.Collections.LowLevel.Unsafe;

namespace DCFApixels.WhimTex.Storage
{
    public enum StorageEnumJson { Key, Id }
    [AttributeUsage(AttributeTargets.Field)]
    public sealed class StorageEnumValueAttribute : Attribute
    {
        public ulong Id { get; }
        public string Key { get; }
        public StorageEnumValueAttribute(ulong id, string key) { Id = id; Key = key; }
    }
    [AttributeUsage(AttributeTargets.Enum)]
    public sealed class StorageEnumAttribute : Attribute
    {
        public StorageEnumJson Json { get; set; } = StorageEnumJson.Key;
    }
    public readonly struct EnumValue<T> where T : struct, Enum
    {
        public T Value { get; }
        public ulong Id { get; }
        public string Key { get; }
        public EnumValue(T value, ulong id, string key) { Value = value; Id = id; Key = key; }
    }
    internal static class EnumCache<T>
    {
        internal static TransferItem<T> Transfer;
    }
    public static partial class Storage
    {
        static Dictionary<Type, Delegate> enumTransfers;
        public static void RegisterEnum<T>(params EnumValue<T>[] values) where T : struct, Enum
            => RegisterEnum(StorageEnumJson.Key, false, false, values);
        public static void RegisterEnum<T>(StorageEnumJson json, bool flags, bool replace, params EnumValue<T>[] values) where T : struct, Enum
        {
            // No reflection or expression compilation in explicit enum preparation.
            var map = new StorageEnumMap<T>(values, json, flags);
            lock (Gate)
            {
                BeginRegistration();
                try
                {
                    if (!replace && EnumState<T>.Map != null) Throw.Argument("Enum mapping already exists. Use replace: true explicitly.");
                    EnumState<T>.Map = map;
                    EnumCache<T>.Transfer = EnumState<T>.Dispatch;
                    (enumTransfers ?? (enumTransfers = new Dictionary<Type, Delegate>()))[typeof(T)] = EnumState<T>.Dispatch;
                }
                finally { EndRegistration(); }
            }
        }
        internal static Delegate RegisteredEnum(Type type)
        { lock (Gate) return enumTransfers != null && enumTransfers.TryGetValue(type, out var transfer) ? transfer : null; }
    }
    internal static class EnumState<T> where T : struct, Enum
    {
        internal static StorageEnumMap<T> Map;
        internal static readonly TransferItem<T> Dispatch = Transfer;
        internal static TransferItem<T> Fallback;
        static void Transfer(ReadWriter rw, ref T value)
        {
            if (Storage.TryTransfer(rw, ref value)) return;
            var map = Volatile.Read(ref Map);
            if (map != null) map.Field(rw, ref value);
            else Fallback(rw, ref value);
        }
        internal static bool PrepareAttributes()
        {
            if (Map != null) return true;
            var values = new List<EnumValue<T>>();
            var fields = typeof(T).GetFields(BindingFlags.Public | BindingFlags.Static);
            foreach (var field in fields)
            {
                var attr = field.GetCustomAttribute<StorageEnumValueAttribute>(false);
                if (attr != null) values.Add(new EnumValue<T>((T)field.GetValue(null), attr.Id, attr.Key));
            }
            var settings = typeof(T).GetCustomAttribute<StorageEnumAttribute>(false);
            if (values.Count == 0 && settings == null) return false;
            if (values.Count != fields.Length) Throw.Argument("Every mapped enum member needs StorageEnumValue: " + typeof(T));
            var candidate = new StorageEnumMap<T>(values.ToArray(), settings?.Json ?? StorageEnumJson.Key, typeof(T).IsDefined(typeof(FlagsAttribute), false));
            Interlocked.CompareExchange(ref Map, candidate, null);
            return true;
        }
    }
    internal sealed class StorageEnumMap<T> where T : struct, Enum
    {
        readonly EnumValue<T>[] entries;
        readonly Dictionary<T, int> values;
        readonly Dictionary<ulong, int> ids;
        readonly Dictionary<string, int> keys;
        readonly StorageEnumJson json;
        readonly bool flags;
        readonly ulong rawMask, idMask;
        internal StorageEnumMap(EnumValue<T>[] entries, StorageEnumJson json, bool flags)
        {
            if (entries == null) Throw.ArgumentNull(nameof(entries));
            if (entries.Length == 0 || json < StorageEnumJson.Key || json > StorageEnumJson.Id) Throw.Argument("Invalid enum mapping.");
            this.entries = (EnumValue<T>[])entries.Clone(); this.json = json; this.flags = flags;
            values = new Dictionary<T, int>(); ids = new Dictionary<ulong, int>(); keys = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = 0; i < entries.Length; i++)
            {
                var item = entries[i];
                if (string.IsNullOrEmpty(item.Key) || item.Key.IndexOf('|') >= 0 || values.ContainsKey(item.Value) || ids.ContainsKey(item.Id) || keys.ContainsKey(item.Key))
                    Throw.Argument("Duplicate or invalid enum value, stable ID or key: " + typeof(T));
                ulong raw = Bits(item.Value);
                if (flags && (raw == 0 != (item.Id == 0) || raw != 0 && ((raw & (raw - 1)) != 0 || (item.Id & (item.Id - 1)) != 0)))
                    Throw.Argument("Flags mappings must declare zero or individual bits, not composite aliases.");
                rawMask |= raw; idMask |= item.Id;
                values.Add(item.Value, i); ids.Add(item.Id, i); keys.Add(item.Key, i);
            }
            // Exercise both directions on the finite domain, including flag combinations.
            foreach (var entry in entries)
                if (!EqualityComparer<T>.Default.Equals(Decode(Encode(entry.Value)), entry.Value)) Throw.Argument("Enum mapping is not reversible.");
            if (flags && !EqualityComparer<T>.Default.Equals(Decode(Encode(FromBits(rawMask))), FromBits(rawMask))) Throw.Argument("Flags mapping is not reversible.");
        }
        internal void Field(ReadWriter rw, ref T value)
        {
            if (rw.Format == StorageFormat.Json && json == StorageEnumJson.Key)
            {
                string key = rw.IsReading ? null : Key(Encode(value));
                rw.Value(ref key);
                if (rw.IsReading) value = Decode(ParseKey(key));
            }
            else
            {
                ulong id = rw.IsReading ? 0 : Encode(value);
                rw.Value(ref id);
                if (rw.IsReading) value = Decode(id);
            }
        }
        ulong Encode(T value)
        {
            if (values.TryGetValue(value, out int i)) return entries[i].Id;
            ulong raw = Bits(value), result = 0;
            if (!flags || (raw & ~rawMask) != 0) return Throw.Storage<ulong>("Unmapped enum value: " + typeof(T));
            foreach (var entry in entries) if ((raw & Bits(entry.Value)) != 0) result |= entry.Id;
            return result;
        }
        T Decode(ulong id)
        {
            if (ids.TryGetValue(id, out int i)) return entries[i].Value;
            if (!flags || (id & ~idMask) != 0) return Throw.Storage<T>("Unknown enum ID/bits: " + id + " for " + typeof(T));
            ulong raw = 0;
            foreach (var entry in entries) if ((id & entry.Id) != 0) raw |= Bits(entry.Value);
            return FromBits(raw);
        }
        string Key(ulong id)
        {
            if (ids.TryGetValue(id, out int index)) return entries[index].Key;
            if (id == 0) return "";
            var text = new System.Text.StringBuilder();
            foreach (var entry in entries)
                if ((id & entry.Id) != 0) { if (text.Length != 0) text.Append('|'); text.Append(entry.Key); }
            return text.ToString();
        }
        ulong ParseKey(string key)
        {
            if (key != null && keys.TryGetValue(key, out int index)) return entries[index].Id;
            if (key == null || !flags) return Throw.Storage<ulong>("Unknown enum key for " + typeof(T) + ": " + key);
            if (key.Length == 0) return 0;
            ulong result = 0;
            foreach (var part in key.Split('|'))
            {
                if (!keys.TryGetValue(part, out index) || entries[index].Id == 0 || (result & entries[index].Id) != 0)
                    return Throw.Storage<ulong>("Unknown or duplicate flag key: " + part);
                result |= entries[index].Id;
            }
            return result;
        }
        static ulong Bits(T value)
        {
            switch (UnsafeUtility.SizeOf<T>())
            {
                case 1: return UnsafeUtility.As<T, byte>(ref value);
                case 2: return UnsafeUtility.As<T, ushort>(ref value);
                case 4: return UnsafeUtility.As<T, uint>(ref value);
                case 8: return UnsafeUtility.As<T, ulong>(ref value);
                default: return Throw.Storage<ulong>("Invalid enum size.");
            }
        }
        static T FromBits(ulong bits)
        {
            T value = default;
            switch (UnsafeUtility.SizeOf<T>())
            {
                case 1: UnsafeUtility.As<T, byte>(ref value) = (byte)bits; break;
                case 2: UnsafeUtility.As<T, ushort>(ref value) = (ushort)bits; break;
                case 4: UnsafeUtility.As<T, uint>(ref value) = (uint)bits; break;
                case 8: UnsafeUtility.As<T, ulong>(ref value) = bits; break;
                default: Throw.Storage("Invalid enum size."); break;
            }
            return value;
        }
    }
}
