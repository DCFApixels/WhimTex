using StorageApi = DCFApixels.WhimTex.Storage.Storage;
using System;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using DCFApixels.WhimTex.Storage;
using WhimTex.Tests;
using static WhimTex.Tests.StorageContractTestAccess;

public static class AttributedTypeCacheTests
{
    // Reflection targets our own internal cache only; no Unity internal APIs.
    sealed class Cache
    {
        readonly ICache bridge;
        internal Cache()
        {
            var type = typeof(Storage).Assembly.GetType("DCFApixels.WhimTex.Storage.AttributedStorage", true).GetNestedType("ContractCache", BindingFlags.NonPublic);
            var value = Activator.CreateInstance(type, true);
            bridge = (ICache)Activator.CreateInstance(typeof(CacheBridge<>).MakeGenericType(ContractType), value, type);
        }
        internal bool TryGet(Type key, out object value) => bridge.TryGet(key, out value);
        internal object Get(Type key, Func<Type, object> factory) => bridge.Get(key, factory);
    }
    interface ICache
    {
        bool TryGet(Type key, out object value);
        object Get(Type key, Func<Type, object> factory);
    }
    // Typed delegates bind the private Contract signatures without changing production visibility.
    // This bridge is test plumbing, not the allocation/performance measurement path.
    sealed class CacheBridge<T> : ICache where T : class
    {
        delegate bool Find(Type key, out T value);
        readonly Find find;
        readonly Func<Type, Func<Type, T>, T> get;
        public CacheBridge(object value, Type type)
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            find = (Find)type.GetMethod("TryGetValue", flags).CreateDelegate(typeof(Find), value);
            get = (Func<Type, Func<Type, T>, T>)type.GetMethod("GetOrAdd", flags)
                .CreateDelegate(typeof(Func<Type, Func<Type, T>, T>), value);
        }
        public bool TryGet(Type key, out object value) { bool found = find(key, out var typed); value = typed; return found; }
        public object Get(Type key, Func<Type, object> factory) => get(key, item => (T)factory(item));
    }
    static readonly Type ContractType = typeof(Storage).Assembly.GetType("DCFApixels.WhimTex.Storage.AttributedStorage", true).GetNestedType("Contract", BindingFlags.NonPublic);
    static readonly Type ValueContractType = typeof(Storage).Assembly.GetType("DCFApixels.WhimTex.Storage.AttributedStorage", true).GetNestedType("Contract`1", BindingFlags.NonPublic).MakeGenericType(typeof(PayloadRecord));
    static readonly FieldInfo RecordField = ContractType.GetField("Record", BindingFlags.Instance | BindingFlags.NonPublic);
    static readonly FieldInfo TransferField = ValueContractType.GetField("Transfer", BindingFlags.Instance | BindingFlags.NonPublic);
    sealed class CollisionType : TypeDelegator
    {
        internal readonly string Token = Guid.NewGuid().ToString("N");
        internal CollisionType() : base(typeof(int)) { }
        public override int GetHashCode() => -1;
        public override bool Equals(object other) => ReferenceEquals(this, other);
        public override bool Equals(Type other) => ReferenceEquals(this, other);
    }
    [StorageRecord("test.type-cache.payload")]
    public sealed class PayloadRecord : IStorageExtensible
    {
        public ExtensionData Extensions { get; set; } [StorageField(0, "value")] public int Value = 421; }
    static string KeyText(Type key) => key is CollisionType collision ? collision.Token : key.FullName;
    static object Create(Type key)
    {
        var result = Activator.CreateInstance(ValueContractType);
        RecordField.SetValue(result, new StorageRecordAttribute(KeyText(key))
        { VersionKey = "fully initialized", Aliases = new[] { "421" } });
        return result;
    }
    static void CheckPayload(Type key, object value)
    {
        if (value == null || !ValueContractType.IsInstanceOfType(value)) throw new Exception("Missing or wrong contract.");
        var record = (StorageRecordAttribute)RecordField.GetValue(value);
        if (record == null || record.TypeId != KeyText(key) || record.VersionKey != "fully initialized"
            || record.Aliases.Length != 1 || record.Aliases[0] != "421" || TransferField.GetValue(value) == null)
            throw new Exception("Missing, wrong or partially published value.");
    }
    static void Join(Task task)
    { if (!task.Wait(10000)) throw new TimeoutException("Cache test worker did not finish."); }

    public static string Run() => TestContext.Run("Append-only attributed type cache publication and failure semantics", t =>
    {
        var cache = new Cache();
        var keys = new Type[160];
        for (int i = 0; i < keys.Length; i++) keys[i] = new CollisionType();
        t.True(!cache.TryGet(keys[0], out _), "empty lookup");
        int factories = 0;
        Func<Type, object> create = key => { Interlocked.Increment(ref factories); return Create(key); };
        for (int i = 0; i < 8; i++) CheckPayload(keys[i], cache.Get(keys[i], create));
        var workers = new Task[4];
        workers[0] = Task.Run(() => { for (int i = 8; i < keys.Length; i++) CheckPayload(keys[i], cache.Get(keys[i], create)); });
        for (int worker = 1; worker < workers.Length; worker++) workers[worker] = Task.Run(() =>
        {
            for (int pass = 0; pass < 512; pass++)
                for (int i = 0; i < 8; i++)
                { if (!cache.TryGet(keys[i], out var found)) throw new Exception("Published key disappeared during growth."); CheckPayload(keys[i], found); }
        });
        Join(Task.WhenAll(workers));
        t.Equal(keys.Length, factories, "one factory per colliding key across multiple resizes");
        for (int i = 0; i < keys.Length; i++)
        {
            t.True(cache.TryGet(keys[i], out var found), "retained key " + i);
            CheckPayload(keys[i], found);
            t.True(ReferenceEquals(found, cache.Get(keys[i], _ => throw new Exception("Unexpected factory"))), "same instance " + i);
        }
        t.True(!cache.TryGet(new CollisionType(), out _), "negative lookup after collisions and resize");
        t.True(cache.Get(typeof(string), _ => null) == null && cache.TryGet(typeof(string), out var empty) && empty == null, "stored null is present");
        ConcurrentCreation(t);
        ReaderDuringCreation(t);
        FailureAndRecovery(t);
        AttributeContracts(t);
    });

    static void ConcurrentCreation(TestContext t)
    {
        var cache = new Cache(); int calls = 0;
        var results = new object[8]; var workers = new Task[results.Length];
        using var start = new ManualResetEventSlim(false);
        Func<Type, object> factory = key => { Interlocked.Increment(ref calls); return Create(key); };
        for (int i = 0; i < workers.Length; i++)
        { int index = i; workers[i] = Task.Run(() => { start.Wait(); results[index] = cache.Get(typeof(long), factory); }); }
        start.Set(); Join(Task.WhenAll(workers));
        t.Equal(1, calls, "simultaneous first access builds once");
        foreach (var result in results) t.True(ReferenceEquals(results[0], result), "concurrent callers share result");
    }

    static void ReaderDuringCreation(TestContext t)
    {
        var cache = new Cache(); var existing = cache.Get(typeof(int), Create);
        using var entered = new ManualResetEventSlim(false);
        using var release = new ManualResetEventSlim(false);
        var writer = Task.Run(() => cache.Get(typeof(double), key =>
        { entered.Set(); if (!release.Wait(5000)) throw new TimeoutException("Writer release"); return Create(key); }));
        Task reader = null;
        try
        {
            t.True(entered.Wait(5000), "writer holds creation lock");
            reader = Task.Run(() =>
            {
                if (!ReferenceEquals(existing, cache.Get(typeof(int), _ => throw new Exception("unexpected")))) throw new Exception("Existing hit changed");
                if (cache.TryGet(typeof(double), out _)) throw new Exception("Unfinished factory was published");
            });
            t.True(reader.Wait(2000), "existing hit and missing lookup do not wait for writer");
        }
        finally { release.Set(); Join(writer); if (reader != null) Join(reader); }
        t.True(cache.TryGet(typeof(double), out var ready), "completed writer is visible"); CheckPayload(typeof(double), ready);
    }

    static void FailureAndRecovery(TestContext t)
    {
        var cache = new Cache(); var error = new InvalidOperationException("factory failure");
        try { cache.Get(typeof(int), _ => throw error); t.True(false, "expected failure"); }
        catch (InvalidOperationException actual) { t.True(ReferenceEquals(error, actual), "factory exception unchanged"); }
        t.True(!cache.TryGet(typeof(int), out _), "failed creation is not published");
        CheckPayload(typeof(int), cache.Get(typeof(int), Create));
        try { cache.Get(typeof(float), _ => cache.Get(typeof(float), Create)); t.True(false, "expected recursive failure"); }
        catch (InvalidOperationException actual) { t.True(actual.Message.Contains("Recursive"), "recursive miss rejected"); }
        CheckPayload(typeof(float), cache.Get(typeof(float), Create));
        t.True(true, "writer remains usable after failed and recursive creation");
    }

    [StorageRecord("test.type-cache.valid")]
    public sealed class Valid : IStorageExtensible
    {
        public ExtensionData Extensions { get; set; } [StorageField(0, "value")] public int Value = 42; }
    [StorageRecord("test.type-cache.bad")]
    public sealed class Invalid : IStorageExtensible
    {
        public ExtensionData Extensions { get; set; } [StorageField(0, "a")] public int A; [StorageField(0, "b")] public int B; }

    static void AttributeContracts(TestContext t)
    {
        var schemas = new RecordSchema<Valid>[8];
        Parallel.For(0, schemas.Length, i => schemas[i] = StorageApi.Schema<Valid>());
        foreach (var schema in schemas) t.True(ReferenceEquals(schemas[0], schema), "parallel attribute preparation shares schema");
        var registry = new StorageRegistry().Register(schemas[0]);
        Parallel.For(0, 8, i =>
        {
            var serializer = new StorageSerializer(registry); var value = new Valid { Value = i };
            using var stream = new MemoryStream(); serializer.WriteBinary(stream, ref value, schemas[0]); stream.Position = 0;
            if (serializer.ReadBinary(stream, schemas[0]).Value != i) throw new Exception("binary mismatch");
            using var json = new StringWriter(); serializer.WriteJson(json, ref value, schemas[0]);
            using var input = new StringReader(json.ToString());
            if (serializer.ReadJson(input, schemas[0]).Value != i) throw new Exception("JSON mismatch");
        });
        t.True(true, "parallel independent binary and JSON sessions");
        var errors = new Exception[8];
        Parallel.For(0, errors.Length, i => { try { StorageApi.Schema<Invalid>(); } catch (Exception e) { errors[i] = e; } });
        t.True(errors[0] is ArgumentException && errors[0].Message.Contains("Duplicate"), "original validation exception type/message");
        foreach (var error in errors) t.True(ReferenceEquals(errors[0], error), "failed contract caches original exception without Lazy");
        t.True(ReferenceEquals(schemas[0], StorageApi.Schema<Valid>()), "failure does not poison valid contracts");
    }

    sealed class ValueCache
    {
        internal readonly Func<Type, StorageFieldEncoding, bool, Func<Type, StorageFieldEncoding, bool, Delegate>, Delegate> Get;
        internal ValueCache()
        {
            var type = typeof(Storage).Assembly.GetType("DCFApixels.WhimTex.Storage.AttributedStorage", true).Assembly.GetType("DCFApixels.WhimTex.Storage.StorageValueTransfer")
                .GetNestedType("TransferCache", BindingFlags.NonPublic);
            var instance = Activator.CreateInstance(type, true);
            Get = (Func<Type, StorageFieldEncoding, bool, Func<Type, StorageFieldEncoding, bool, Delegate>, Delegate>)
                type.GetMethod("GetOrAdd", BindingFlags.Instance | BindingFlags.NonPublic).CreateDelegate(
                    typeof(Func<Type, StorageFieldEncoding, bool, Func<Type, StorageFieldEncoding, bool, Delegate>, Delegate>), instance);
        }
    }

    public static string Values() => TestContext.Run("Value handler publication, nested factories, modes and cached failures", t =>
    {
        var cache = new ValueCache();
        const StorageFieldEncoding normal = StorageFieldEncoding.Default;
        var keys = new Type[160];
        for (int i = 0; i < keys.Length; i++) keys[i] = new CollisionType();
        int calls = 0;
        Func<Type, StorageFieldEncoding, bool, Delegate> factory = (key, encoding, collection) =>
        { Interlocked.Increment(ref calls); return (Func<string>)(() => KeyText(key) + encoding + collection); };
        var first = cache.Get(keys[0], normal, false, factory);
        var workers = new Task[4];
        workers[0] = Task.Run(() => { for (int i = 1; i < keys.Length; i++) cache.Get(keys[i], normal, false, factory); });
        for (int i = 1; i < workers.Length; i++) workers[i] = Task.Run(() =>
        {
            for (int pass = 0; pass < 10000; pass++)
                if (!ReferenceEquals(first, cache.Get(keys[0], normal, false, factory))) throw new Exception("Published delegate changed");
        });
        Join(Task.WhenAll(workers));
        t.Equal(160, calls, "one creation per key through collisions and growth");
        for (int i = 0; i < keys.Length; i++)
            t.Equal(KeyText(keys[i]) + normal + false, ((Func<string>)cache.Get(keys[i], normal, false, factory))(), "retained handler " + i);
        foreach (StorageFieldEncoding encoding in Enum.GetValues(typeof(StorageFieldEncoding)))
            foreach (bool items in new[] { false, true })
                t.Equal(KeyText(keys[0]) + encoding + items, ((Func<string>)cache.Get(keys[0], encoding, items, factory))(), "independent mode");
        t.Equal(165, calls, "six modes of the same type do not alias");

        // Real collection factories request other keys while holding the reentrant writer lock.
        var nested = cache.Get(typeof(decimal), normal, false, (key, mode, items) =>
        {
            for (int i = 0; i < 80; i++) cache.Get(new CollisionType(), normal, false, factory);
            return cache.Get(typeof(long), normal, true, factory);
        });
        t.True(ReferenceEquals(nested, cache.Get(typeof(long), normal, true, factory)), "nested creation and resizing retain outer result");
        using var entered = new ManualResetEventSlim(false);
        using var release = new ManualResetEventSlim(false);
        int waitingCalls = 0;
        Func<Type, StorageFieldEncoding, bool, Delegate> slow = (key, mode, items) =>
        { Interlocked.Increment(ref waitingCalls); entered.Set(); if (!release.Wait(5000)) throw new TimeoutException(); return first; };
        var writer = Task.Run(() => cache.Get(typeof(double), normal, false, slow));
        Task<Delegate> same = null;
        Task reader = null;
        try
        {
            t.True(entered.Wait(5000), "factory entered");
            same = Task.Run(() => cache.Get(typeof(double), normal, false, slow));
            reader = Task.Run(() => { if (!ReferenceEquals(first, cache.Get(keys[0], normal, false, factory))) throw new Exception("Existing hit changed"); });
            t.True(reader.Wait(2000), "published lookup does not wait for writer");
        }
        finally { release.Set(); Join(writer); if (same != null) Join(same); if (reader != null) Join(reader); }
        t.Equal(1, waitingCalls, "concurrent first creation executes once");
        t.True(ReferenceEquals(first, writer.Result) && ReferenceEquals(first, same.Result), "only complete value published");

        var error = new InvalidOperationException("value factory failure"); int errors = 0;
        Func<Type, StorageFieldEncoding, bool, Delegate> fail = (key, mode, items) => { errors++; throw error; };
        for (int i = 0; i < 3; i++)
        {
            try { cache.Get(typeof(Guid), normal, false, fail); t.True(false, "expected failure"); }
            catch (InvalidOperationException actual) { t.True(ReferenceEquals(error, actual), "original failure cached"); }
        }
        t.Equal(1, errors, "failed preparation does not run again");
        Exception recursive = null;
        try { cache.Get(typeof(float), normal, false, (key, mode, items) => cache.Get(key, mode, items, factory)); }
        catch (InvalidOperationException actual) { recursive = actual; }
        t.True(recursive != null && recursive.Message.Contains("Recursive"), "same-key recursion diagnosed");
        try { cache.Get(typeof(float), normal, false, factory); t.True(false, "recursive error should stay cached"); }
        catch (InvalidOperationException actual) { t.True(ReferenceEquals(recursive, actual), "recursive failure cached"); }
        t.True(cache.Get(typeof(float), normal, true, factory) != null, "other mode remains usable after failure");
        t.True(cache.Get(typeof(string), normal, false, (_, __, ___) => null) == null, "cached null result");
        t.True(cache.Get(typeof(string), normal, false, (_, __, ___) => throw new Exception("must not rebuild")) == null, "null is distinct from missing");
    });
}
