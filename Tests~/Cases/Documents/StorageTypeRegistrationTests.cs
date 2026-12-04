using System;
using System.IO;
using System.Text;
using System.Collections.Generic;
using DCFApixels.WhimTex.Storage;
using WhimTex.Tests;
using StorageApi = DCFApixels.WhimTex.Storage.Storage;

public static class StorageTypeRegistrationTests
{
    public abstract class Effect { }
    public sealed class ManualEffect : Effect, ITransferable, IStorageExtensible
    {
        public int Radius = 4, Quality;
        public ExtensionData Extensions { get; set; }
        public void Transfer(ReadWriter rw)
        {
            rw.Record("types.manual"); rw.DefineVersion(1, Quality == 0); rw.DefineVersion(2);
            while (rw.Next()) switch (rw.FieldID)
            {
                case 0: rw.Field(ref Radius, "radius"); break;
                case 1: if (rw.Version >= 2) rw.Field(ref Quality, "quality"); break;
                default: rw.EndWrite(); break;
            }
        }
    }
    [StorageRecord("types.generic")]
    public sealed class GenericEffect<T> : Effect { [StorageField(0, "count")] public int Count; }
    [StorageRecord("types.leaf")]
    public sealed class Leaf { [StorageField(0, "amount")] public int Amount; }
    [StorageRecord("types.complex")]
    public sealed class ComplexEffect : Effect { [StorageField(0, "leaf")] public Leaf Leaf; }
    public class Root : ITransferable, IStorageExtensible
    {
        public Effect Item;
        public ExtensionData Extensions { get; set; }
        public virtual void Transfer(ReadWriter rw)
        {
            rw.Record("types.root");
            while (rw.Next()) switch (rw.FieldID)
            {
                case 0: rw.Field(ref Item, "item", StorageFieldEncoding.Polymorphic); break;
                default: rw.EndWrite(); break;
            }
        }
    }
    public sealed class KnownRoot : Root
    {
        public override void Transfer(ReadWriter rw)
        {
            rw.Record("types.root"); rw.KnownType<ManualEffect>(); rw.KnownType<ComplexEffect>(); rw.KnownType<CycleA>();
            while (rw.Next()) switch (rw.FieldID)
            {
                case 0: rw.Field(ref Item, "item", StorageFieldEncoding.Polymorphic); break;
                default: rw.EndWrite(); break;
            }
        }
    }
    public sealed class CycleA : ITransferable
    {
        public void Transfer(ReadWriter rw) { rw.Record("types.cycle-a"); rw.KnownType<CycleB>(); while (rw.Next()) rw.EndWrite(); }
    }
    public sealed class CycleB : ITransferable
    {
        public void Transfer(ReadWriter rw) { rw.Record("types.cycle-b"); rw.KnownType<CycleA>(); while (rw.Next()) rw.EndWrite(); }
    }
    public sealed class PolicyRoot : Root
    {
        public UnregisteredTypeHandling Policy;
        public override void Transfer(ReadWriter rw)
        {
            rw.Record("types.root"); rw.UnregisteredTypes(Policy);
            while (rw.Next()) switch (rw.FieldID)
            {
                case 0: rw.Field(ref Item, "item", StorageFieldEncoding.Polymorphic); break;
                default: rw.EndWrite(); break;
            }
        }
    }
    [StorageUnregisteredTypes(UnregisteredTypeHandling.Error)] public sealed class DeniedRoot : Root { }
    [StorageUnregisteredTypes(UnregisteredTypeHandling.AssemblyQualifiedName)] public sealed class AllowedRoot : Root { }
    [StorageRecord("types.plain")]
    public class PlainRoot { [StorageField(0, "item", Encoding = StorageFieldEncoding.Polymorphic)] public Effect Item; }
    [StorageRecord("types.plain"), StorageUnregisteredTypes(UnregisteredTypeHandling.AssemblyQualifiedName)]
    public sealed class AllowedPlain : PlainRoot { }
    [StorageRecord("types.plain"), StorageUnregisteredTypes(UnregisteredTypeHandling.Error)]
    public sealed class DeniedPlain : PlainRoot { }
    [StorageRecord("types.branch")]
    public class Branch<T>
    {
        [StorageField(0, "child")] public T Child;
        [StorageField(1, "json", Encoding = StorageFieldEncoding.Json)] public T Json;
        [StorageField(2, "list")] public List<T> List;
    }
    [StorageRecord("types.branch"), StorageUnregisteredTypes(UnregisteredTypeHandling.AssemblyQualifiedName)]
    public sealed class AllowedBranch<T> : Branch<T> { }
    [StorageRecord("types.branch"), StorageUnregisteredTypes(UnregisteredTypeHandling.Error)]
    public sealed class DeniedBranch<T> : Branch<T> { }
    [StorageRecord("types.poly-list")]
    public sealed class PolyList { [StorageField(0, "items", Encoding = StorageFieldEncoding.Polymorphic)] public List<Effect> Items; }
    public sealed class NestedKnown : Effect, ITransferable
    {
        public Effect Child;
        public void Transfer(ReadWriter rw)
        {
            rw.Record("types.nested-known"); rw.KnownType<ManualEffect>();
            while (rw.Next()) switch (rw.FieldID)
            {
                case 0: rw.Field(ref Child, "child", StorageFieldEncoding.Polymorphic); break;
                default: rw.EndWrite(); break;
            }
        }
    }
    public sealed class InvalidDeclarations : ITransferable
    {
        public int Mode;
        public void Transfer(ReadWriter rw)
        {
            if (Mode == 1) rw.KnownType<Leaf>();
            rw.Record(Mode == 10 ? "$clr:reserved" : "types.invalid");
            if (Mode == 2) { rw.KnownType<Leaf>(); rw.KnownType<Leaf>(); }
            if (Mode == 3) rw.KnownType<Effect>();
            if (Mode == 4) { rw.UnregisteredTypes(UnregisteredTypeHandling.Error); rw.UnregisteredTypes(UnregisteredTypeHandling.Error); }
            if (Mode == 5) rw.UnregisteredTypes((UnregisteredTypeHandling)99);
            if (Mode == 6) rw.UnregisteredTypes(rw.Version == 0 ? UnregisteredTypeHandling.Error : UnregisteredTypeHandling.Inherit);
            if (Mode == 7 && rw.Version != 0) rw.KnownType<Leaf>();
            if (Mode == 8 && rw.IsPreparing) rw.KnownType<Leaf>();
            if (Mode == 9) rw.Alias("$clr:reserved");
            while (rw.Next()) { if (Mode == 11) rw.UnregisteredTypes(UnregisteredTypeHandling.Error); rw.EndWrite(); }
        }
    }
    [StorageUnregisteredTypes(UnregisteredTypeHandling.Error)]
    public sealed class Conflict : ITransferable
    {
        public void Transfer(ReadWriter rw) { rw.Record("types.conflict"); rw.UnregisteredTypes(UnregisteredTypeHandling.AssemblyQualifiedName); while (rw.Next()) rw.EndWrite(); }
    }
    [StorageRecord("types.manual")]
    public sealed class DuplicateId { }
    public sealed class FactoryLeaf : Effect, ITransferable
    {
        public int Number;
        public FactoryLeaf(int number) { Number = number; }
        public void Transfer(ReadWriter rw) { rw.Record("types.factory"); while (rw.Next()) switch (rw.FieldID) { case 0: rw.Field(ref Number, "number"); break; default: rw.EndWrite(); break; } }
    }
    public sealed class FactoryRoot : ITransferable
    {
        public FactoryLeaf Item;
        public void Transfer(ReadWriter rw) { rw.Record("types.factory-root"); rw.KnownType<FactoryLeaf>(); while (rw.Next()) switch (rw.FieldID) { case 0: rw.Field(ref Item, "item"); break; default: rw.EndWrite(); break; } }
    }
    [StorageRecord("types.attack")]
    public sealed class Unrelated
    {
        public static int Created;
        public Unrelated() { Created++; }
    }
    [StorageRecord("types.root")]
    public sealed class ObjectRoot { [StorageField(0, "item", Encoding = StorageFieldEncoding.Polymorphic)] public object Item; }

    static StorageSerializer Session<T>(bool allow = false, UnknownDataHandling unknown = UnknownDataHandling.Error)
        => new StorageSerializer(new StorageRegistry().Register<T>(), unknownData: unknown,
            unregisteredTypes: allow ? UnregisteredTypeHandling.AssemblyQualifiedName : UnregisteredTypeHandling.Error);
    static byte[] Write<T>(StorageSerializer s, T value, bool json)
    {
        if (json) { using var output = new StringWriter(); s.WriteJson(output, ref value); return Encoding.UTF8.GetBytes(output.ToString()); }
        using var stream = new MemoryStream(); s.WriteBinary(stream, ref value); return stream.ToArray();
    }
    static T Read<T>(StorageSerializer s, byte[] data, bool json)
    {
        if (json) { using var input = new StringReader(Encoding.UTF8.GetString(data)); return s.ReadJson<T>(input); }
        using var stream = new MemoryStream(data); return s.ReadBinary<T>(stream);
    }
    static bool Contains(byte[] bytes, string text) => Encoding.UTF8.GetString(bytes).Contains(text);
    static void Same(TestContext t, byte[] a, byte[] b, string label) => t.Equal(Convert.ToBase64String(a), Convert.ToBase64String(b), label);
    static void Fails(TestContext t, Action action, string message)
    {
        Exception caught = null; try { action(); } catch (Exception e) { caught = e; }
        t.True(caught != null && caught.ToString().IndexOf(message, StringComparison.OrdinalIgnoreCase) >= 0, "Expected " + message + ": " + caught);
    }
    static byte[] Missing(byte[] data)
    {
        var a = Encoding.UTF8.GetBytes("ManualEffect"); var b = Encoding.UTF8.GetBytes("AbsentEffect"); var copy = (byte[])data.Clone();
        for (int i = 0; i <= copy.Length - a.Length; i++)
        {
            bool found = true; for (int j = 0; j < a.Length; j++) if (copy[i + j] != a[j]) { found = false; break; }
            if (found) Array.Copy(b, 0, copy, i, b.Length);
        }
        return copy;
    }
    public static string Run() => TestContext.Run("Known types and inherited runtime type references", t =>
    {
        var knownRegistry = new StorageRegistry().Register<KnownRoot>();
        _ = new StorageSerializer(knownRegistry);
        t.True(knownRegistry.Get<ManualEffect>() != null && knownRegistry.Get<ComplexEffect>() != null && knownRegistry.Get<Leaf>() != null, "KnownType follows concrete dependencies");
        t.True(knownRegistry.Get<CycleA>() != null && knownRegistry.Get<CycleB>() != null, "KnownType cycles terminate");
        _ = new StorageSerializer(knownRegistry); // Reuse a closed registry without repeated registration.
        var explicitKnown = new StorageRegistry().Register<ComplexEffect>().Register<KnownRoot>();
        _ = new StorageSerializer(explicitKnown);
        t.True(explicitKnown.Get<Leaf>() != null, "KnownType also traverses dependencies of an explicit registration");
        Fails(t, () => knownRegistry.Register<Root>(), "sealed");
        Fails(t, () => new StorageSerializer(new StorageRegistry().Register<DuplicateId>().Register<KnownRoot>()), "Duplicate");
        var factoryRegistry = new StorageRegistry().Register(StorageApi.CreateSchema<FactoryLeaf>(_ => new FactoryLeaf(12))).Register<FactoryRoot>();
        foreach (int mode in new[] { 1,2,3,4,5,6,7,9,10,11 })
            Fails(t, () => StorageApi.CreateSchema<InvalidDeclarations>(_ => new InvalidDeclarations { Mode = mode }), mode == 3 ? "concrete" : mode == 5 ? "handling" : mode == 9 ? "alias" : mode == 10 ? "identity" : mode >= 6 && mode <= 7 ? "declarations" : mode == 4 || mode == 11 ? "UnregisteredTypes" : "KnownType");
        Fails(t, () => StorageApi.Schema<Conflict>(), "Conflicting");
        Fails(t, () => new StorageSerializer(new StorageRegistry(), unregisteredTypes: UnregisteredTypeHandling.Inherit), "unregisteredTypes");
        Fails(t, () => StorageApi.CreateSerializer(unregisteredTypes: (UnregisteredTypeHandling)99), "unregisteredTypes");
        var empty = new StorageSerializer(new StorageRegistry());
        foreach (bool json in new[] { false, true })
        {
            var item = new ManualEffect { Radius = 17, Quality = 3 };
            var baseline = new StorageSerializer(new StorageRegistry().Register<Root>().Register<ManualEffect>());
            var known = new StorageSerializer(knownRegistry);
            var stable = Write(known, new KnownRoot { Item = item }, json);
            Same(t, Write(baseline, new Root { Item = item }, json), stable, "KnownType keeps exact stable bytes");
            t.True(!Contains(stable, "$clr:"), "Known registrations always use durable ID");
            t.Equal(3, ((ManualEffect)Read<KnownRoot>(known, stable, json).Item).Quality, "Version 2 fields");
            t.Equal(12, Read<FactoryRoot>(new StorageSerializer(factoryRegistry), Write(new StorageSerializer(factoryRegistry), new FactoryRoot { Item = new FactoryLeaf(12) }, json), json).Item.Number, "Explicit factories retained");
            var fallback = Write(Session<Root>(true), new Root { Item = item }, json);
            t.True(Contains(fallback, "$clr:") && Contains(fallback, typeof(ManualEffect).AssemblyQualifiedName), "Fallback identity marked explicitly");
            t.Equal(17, ((ManualEffect)Read<Root>(Session<Root>(true), fallback, json).Item).Radius, "Fresh reader resolves loaded CLR type");
            Fails(t, () => Write(Session<Root>(), new Root { Item = item }, json), "Unregistered type");
            Fails(t, () => Read<Root>(Session<Root>(), fallback, json), "Unregistered type");
            if (json)
            {
                string text = Encoding.UTF8.GetString(fallback), identity = "$clr:" + typeof(ManualEffect).AssemblyQualifiedName;
                Fails(t, () => Read<Root>(Session<Root>(true), Encoding.UTF8.GetBytes(text.Replace(identity, "$clr:")), true), "Empty AssemblyQualifiedName");
                Fails(t, () => Read<Root>(Session<Root>(true), Encoding.UTF8.GetBytes(text.Replace(identity, "$clr:" + new string('[', 65) + new string(']', 65))), true), "nesting limit");
                Fails(t, () => Read<Root>(Session<Root>(true), Encoding.UTF8.GetBytes(text.Replace(identity, "$clr:]")), true), "Invalid AssemblyQualifiedName");
            }
            t.True(Read<Root>(Session<Root>(), Write(Session<Root>(), new Root(), json), json).Item == null, "Null needs no registration");
            t.True(Read<Root>(Session<Root>(true), Write(Session<Root>(true), new Root { Item = new GenericEffect<int> { Count = 27 } }, json), json).Item is GenericEffect<int>, "Closed generic AQN resolves only loaded assemblies");
            var complex = Read<Root>(Session<Root>(true), Write(Session<Root>(true), new Root { Item = new ComplexEffect { Leaf = new Leaf { Amount = 29 } } }, json), json);
            t.Equal(29, ((ComplexEffect)complex.Item).Leaf.Amount, "Unregistered implementation's concrete dependencies");
            var nested = new Root { Item = new NestedKnown { Child = item } };
            var nestedBytes = Write(Session<Root>(true), nested, json);
            t.True(Contains(nestedBytes, "types.manual"), "KnownType inside fallback uses stable identity in its scope");
            t.Equal(17, ((ManualEffect)((NestedKnown)Read<Root>(Session<Root>(true), nestedBytes, json).Item).Child).Radius, "Fresh reader discovers scoped known types");
            var reuse = Session<Root>(true); Write(reuse, nested, json);
            Same(t, fallback, Write(reuse, new Root { Item = item }, json), "Scoped registrations cannot leak into another operation");
            var collision = new StorageSerializer(new StorageRegistry().Register<Root>().Register<DuplicateId>(), unregisteredTypes: UnregisteredTypeHandling.AssemblyQualifiedName);
            Fails(t, () => Write(collision, nested, json), "Duplicate");
            var auto = new StorageSerializer(new StorageRegistry(), unregisteredTypes: UnregisteredTypeHandling.AssemblyQualifiedName);
            var rootBytes = Write(auto, item, json);
            t.True(Contains(rootBytes, "$clr:"), "Unregistered root uses marked name");
            t.Equal(17, Read<ManualEffect>(auto, rootBytes, json).Radius, "Unregistered root roundtrip");
            Fails(t, () => Write(empty, item, json), "Unregistered type");
            var damaged = Missing(fallback); var old = Session<Root>(true);
            var preserved = Read<Root>(old, damaged, json);
            t.True(preserved.Item == null && preserved.Extensions.UnknownFieldCount == 1 && old.LastReadReport.Value.OpaqueTypes == 1, "Missing implementation stays opaque");
            Same(t, damaged, Write(old, preserved, json), "Unknown AQN and payload survive unchanged");
            var plainBytes = Missing(Write(Session<PlainRoot>(true), new PlainRoot { Item = item }, json));
            Fails(t, () => Read<PlainRoot>(Session<PlainRoot>(true), plainBytes, json), "IStorageExtensible");
            t.True(Read<PlainRoot>(Session<PlainRoot>(true, UnknownDataHandling.Ignore), plainBytes, json).Item == null, "Independent unknown Ignore policy");
            var hostile = Write(Session<ObjectRoot>(true), new ObjectRoot { Item = new Unrelated() }, json); Unrelated.Created = 0;
            Fails(t, () => Read<Root>(Session<Root>(true), hostile, json), "assignable");
            t.Equal(0, Unrelated.Created, "Assignability checked before factory execution");
            foreach (bool global in new[] { false, true })
            foreach (var local in new[] { UnregisteredTypeHandling.Inherit, UnregisteredTypeHandling.Error, UnregisteredTypeHandling.AssemblyQualifiedName })
            {
                var schema = StorageApi.CreateSchema<PolicyRoot>(_ => new PolicyRoot { Policy = local });
                var s = new StorageSerializer(new StorageRegistry().Register(schema), unregisteredTypes: global ? UnregisteredTypeHandling.AssemblyQualifiedName : UnregisteredTypeHandling.Error);
                bool allow = local == UnregisteredTypeHandling.AssemblyQualifiedName || local == UnregisteredTypeHandling.Inherit && global;
                if (allow) t.Equal(17, ((ManualEffect)Read<PolicyRoot>(s, Write(s, new PolicyRoot { Policy = local, Item = item }, json), json).Item).Radius, "Manual policy inheritance");
                else { Fails(t, () => Write(s, new PolicyRoot { Policy = local, Item = item }, json), "Unregistered type"); Fails(t, () => Read<PolicyRoot>(s, fallback, json), "Unregistered type"); }
            }
            t.True(Read<AllowedPlain>(Session<AllowedPlain>(), Write(Session<AllowedPlain>(), new AllowedPlain { Item = item }, json), json).Item is ManualEffect, "Attribute enables fallback");
            Fails(t, () => Write(Session<DeniedPlain>(true), new DeniedPlain { Item = item }, json), "Unregistered type");
            var inheritedRegistry = new StorageRegistry().Register<AllowedBranch<PlainRoot>>().Register<PlainRoot>();
            var branch = new AllowedBranch<PlainRoot> { Child = new PlainRoot { Item = item }, Json = new PlainRoot { Item = item }, List = new List<PlainRoot> { new PlainRoot { Item = item } } };
            var branchRead = Read<AllowedBranch<PlainRoot>>(new StorageSerializer(inheritedRegistry), Write(new StorageSerializer(inheritedRegistry), branch, json), json);
            t.True(branchRead.Child.Item is ManualEffect && branchRead.Json.Item is ManualEffect && branchRead.List[0].Item is ManualEffect, "Inheritance across fields, embedded JSON and collection items");
            var denyRegistry = new StorageRegistry().Register<AllowedBranch<DeniedPlain>>().Register<DeniedPlain>();
            Fails(t, () => Write(new StorageSerializer(denyRegistry), new AllowedBranch<DeniedPlain> { Child = new DeniedPlain { Item = item } }, json), "Unregistered type");
            var allowRegistry = new StorageRegistry().Register<DeniedBranch<AllowedPlain>>().Register<AllowedPlain>();
            t.True(Read<DeniedBranch<AllowedPlain>>(new StorageSerializer(allowRegistry), Write(new StorageSerializer(allowRegistry), new DeniedBranch<AllowedPlain> { Child = new AllowedPlain { Item = item } }, json), json).Child.Item is ManualEffect, "Nested allow overrides parent error");
            var many = new PolyList { Items = new List<Effect> { item, null, new GenericEffect<int> { Count = 8 } } };
            t.Equal(3, Read<PolyList>(Session<PolyList>(true), Write(Session<PolyList>(true), many, json), json).Items.Count, "Polymorphic collections");
            var changed = StorageApi.CreateSchema<InvalidDeclarations>(_ => new InvalidDeclarations { Mode = 8 });
            Fails(t, () => Write(new StorageSerializer(new StorageRegistry().Register(changed)), new InvalidDeclarations { Mode = 8 }, json), "Missing prepared");
        }
    });
}
