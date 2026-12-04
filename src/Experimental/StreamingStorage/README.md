# Experimental streaming storage

The module now backs the TIFF document/layer envelope through
[`WhimTexDocumentStorage`](../../WhimTexDocumentStorage.cs). Its assembly retains
`autoReferenced: false`; the main assembly has an explicit reference. Document
settings, comments, built-in layer owners and large collections use typed records.
Current records retain version migration mechanisms; retired pre-release files
are not supported and writes do not automatically fall back to JSON. Public authoring JSON, native Undo and presets retain their
existing contracts. See the
[migration report](../../../Context~/STORAGE_MIGRATION_REPORT.md) for scope and limits.
The module depends on portable managed C#,
Unity value types and the JSON reader/writer already available in the project.
The manual transfer path does not discover fields or generate code at runtime.
The optional attribute layer reflects contracts and compiles typed delegates once
per CLR type. Neither path stores CLR type names or uses a global cache of
serialized objects. Explicit `Raw` calls can copy unmanaged memory; ordinary
value fields keep their portable component representation.

Explicit exception throws are centralized in the internal `Throw` class. Its
methods use `NoInlining` to keep exception construction outside normal execution
paths, preserving exception types, messages and argument names.

The adjacent `csc.rsp` enables C# compiler optimizations (`-optimize+`) only for
the StreamingStorage assembly. Sources remain editable; Unity generates the DLL
under `Library/ScriptAssemblies`. The main assembly and the Editor's global code
optimization mode are unchanged. Debug symbols remain available, but optimized
locals and statement stepping may differ. This is not a global Editor Release
configuration or a guarantee of lower first-call latency; see the
[measurements](../../../Tests~/Cases/Documents/StreamingStorageMeasurements.md).

## One transfer contract, two encodings

### Transfer-defined records

`Storage.Schema<T>()` selects attributes or ITransferable and caches the contract. Supply a
public parameterless constructor, or use `Register(factory)` for fixed
constructor defaults. `Storage.Schema(factory)` caches that contract;
`CreateSchema(factory, afterRead: handler)` creates an independent prepared contract when needed.
Field calls require the frozen JSON name as well as the FieldID.

```csharp
public sealed class BlurSettings : ITransferable
{
    public float Radius = 5;
    public int Quality = 4;
    public void Transfer(ReadWriter rw)
    {
        rw.Record("example.blur", versionKey: "behaviourVersion");
        rw.DefineVersion(1, canWrite: Quality == 4);
        rw.DefineVersion(2);
        while (rw.Next()) switch (rw.FieldID)
        {
            case 0: rw.Field(ref Radius, name: "radius"); break;
            case 1: if (rw.Version >= 2) rw.Field(ref Quality, name: "quality"); break;
            default: rw.EndWrite(); break;
        }
        if (rw.IsReading && rw.Version == 1) Quality = 4;
    }
}
var registry = new StorageRegistry().Register<BlurSettings>();
var serializer = new StorageSerializer(registry);
var value = new BlurSettings();
serializer.WriteBinary(stream, ref value);
// ReadBinary<BlurSettings>(stream), ReadJson<T>(reader), WriteJson(writer, ref value).
```

Preparation executes Transfer on factory-owned instances: one declaration pass
(`Version == 0`), then one pass per supported version. Field transfers collect
metadata without changing values. `IsPreparing` is true, `IsReading` is false;
do not perform external actions or mutate data in that stage. Do not branch field
declarations on instance values. Named fields accept `StorageFieldEncoding.Json`
and `StorageFieldEncoding.Polymorphic`; default encoding resolves collections and abstract types.
JSON needs this preparation before it can map incoming names to FieldID.
Registration uses `Storage.Register` or `registry.Register`: a type/factory,
prepared schema, or record adapter. Global value handlers use
`Storage.Register<T>(layout, transfer, replace)`; RegisterEnum remains explicit.
`Schema(factory)` fixes one cached factory per type; a different factory is rejected.
`CreateSchema(factory, canWrite, afterRead)` is independent. Manual contracts declare
writable versions in Transfer; their canWrite callback is rejected. A type cannot
declare both StorageRecord and ITransferable. AttributedStorage/TransferStorage
are internal preparation backends. Field, Item, Items, JsonField and explicit-schema
IO remain distinct. Serializer construction and CreateSerializer each have one
signature: limits first, optional unknownData: Error last.

`RecordSchema<T>` is a prepared contract returned by Schema/CreateSchema; its
constructors and the FieldKey/RecordLayout tables are internal. Prepared schemas
remain valid arguments to registration, IO and field APIs.

Declare Record once, then `rw.Alias("former.id")` if needed, and increasing
versions before the first Next. Aliases are registered automatically; conflicting
IDs are rejected before IO. With no
DefineVersion calls the contract has version 1. Every write evaluates canWrite on
the actual instance and selects its first eligible version before writing the
record header, without a second traversal of fields. Preserved extensions may
retain their source version or reject an incompatible edit; canWrite cannot drop
unknown data. Structural migration belongs in Transfer after a successful read,
or in the existing afterRead callback. Factories initialize absent-field defaults.

`rw.DefineVersion(version, canWrite: true)` and `[StorageVersion(version)]` are
the only version declarations. A reader accepts only explicitly supported versions,
including the implicit version 1; gaps are not filled automatically. The existing
minimum-reader header slot is retained and written equal to version; WTRW 2 and
JSON envelope layouts do not change. There is no public reader-threshold parameter.
Compatible optional additions keep the version and a new permanent FieldID.
Changes of meaning/type/required structure require a new version. Changing a CLR
field name does not change its frozen JSON key or ID. No independent version is
required for CLR refactoring that leaves the storage contract unchanged.
Unknown-data Ignore never permits interpreting an unsupported record version.
An unsupported polymorphic record may be retained as opaque extension data without
constructing its value. `FutureRecords` reports such retained newer records.

### Required field names

Every public `Field` overload requires the frozen JSON key as its second argument:
`rw.Field(ref Radius, "radius")`. This also applies to explicit schemas, adapters
and `defaultValue`. The former unnamed overloads are removed; callers must be
updated, but stored WTRW 2 bytes and JSON field keys do not change. ID comes from
the current `Next` slot, not from the string. A mismatched/null name fails before
transferring a value, including one skipped by `defaultValue`.

Built-in typed overloads call the existing value paths directly, without the
generic handler delegate. Preparation records their keys without rediscovering
known value handlers; custom types retain handler/dependency validation.
Preparation/error handling stays outside the hot path.
Record declarations and name checks remain active; names are not silently ignored.
Automatic collections still use `Field(ref values, "values")`. Only a manual
`Items` element callback uses `rw.Item(ref element)`; this API rejects record
scopes. Value/layout adapters continue to use `Components` or `Raw`.

### Stable enum mappings

```csharp
public enum Mode
{
    [StorageEnumValue(0, "fast")] Fast = 100,
    [StorageEnumValue(1, "quality")] Quality = 200
}
// For an enum you cannot edit, or an explicit reflection-free enum mapping:
Storage.RegisterEnum(
    new EnumValue<ExternalMode>(ExternalMode.Fast, 0, "fast"),
    new EnumValue<ExternalMode>(ExternalMode.Quality, 1, "quality"));
```

Mapped binary values use the existing UInt64 wire kind; default JSON uses stable
keys. Use `[StorageEnum(Json = StorageEnumJson.Id)]` or
`Storage.RegisterEnum(StorageEnumJson.Id, flags: false, replace: false, values)`
to use numeric IDs in JSON. Mapping an existing numeric field can change its wire
kind/JSON representation: introduce it through the owner's version/migration,
not by reinterpreting an already published field. Unmapped enums retain the
underlying-number path. CLR names and numbers may change while mapped IDs/keys stay.

Every attributed member needs a mapping. Duplicate values, IDs and keys are
rejected. Flags map zero and individual bits, not composite aliases; combined
JSON keys are joined with `|`. Unknown IDs, keys and bits fail with a field path;
they are not silently converted to a default. Registration checks reversibility
of the finite mapping and is forbidden during active IO. Cached fields/collections
observe replacement registrations. Explicit enum mapping uses no enum reflection
or Expression compilation; attribute discovery runs once. Nullable and native/
managed collection elements use the same handlers.

Automatic collection dispatch binds prewritten generic methods once per closed
type. It does not scan all ReadWriter methods or compile a collection expression;
reflection resolves only the requested factory/value overload. Typed caches keep
that lookup out of repeated transfers. Attribute record bodies, enum conversions
and rectangular-array accessors still use cached expressions.

Binary sequences of bool, int, uint, long, ulong, float and double have a shorter
element path only for the exact built-in delegate with no registered override.
Tags, byte/depth/count limits and invalid-value checks remain unchanged. The
exception path reconstructs the item scope for full diagnostics. JSON and custom
delegates use ordinary scopes. Arrays/lists still publish the read result only
after successful completion; no user buffers or collection instances are reused.

The implementation has four responsibilities. `StorageSerializer` owns one IO
operation and its cleanup; `ReadWriter` owns record scopes, field traversal and
unknown-data merging; `RecordSchema`/`StorageRegistry` describe versions and type
factories; `BinaryStorageWire` and `JsonStorageWire` encode values. Domain objects
only implement `Transfer`. Binary buffers are refilled in one place and byte,
text and packed-array copies share one block-transfer path.

```csharp
sealed class BlurData : ITransferable
{
    public float Radius = 3;
    public void Transfer(ReadWriter rw)
    {
        rw.Record("example.blur", "behaviourVersion");
        rw.Alias("old.blur");
        while (rw.Next()) switch (rw.FieldID)
        {
            case 0: rw.Field(ref Radius, "radius", 3); break;
            default: rw.EndWrite(); break;
        }
    }
}
var serializer = new StorageSerializer(new StorageRegistry().Register<BlurData>());
var value = new BlurData { Radius = 5 };
serializer.WriteBinary(stream, ref value);
// WriteJson(textWriter, ref value, indent: true) uses the same contract.
// Reads return a new value only after validating the complete input.
```

`ITransferable` contains only `Transfer(ReadWriter)`. No serializer base class is
required. To retain unknown data, implement `IStorageExtensible` separately with
`public ExtensionData Extensions { get; set; }`, on either a class or a struct.
Without it, fully understood records work; unknown fields, opaque values or future
record metadata cause an explicit read error by default.
No extension object is created for fully understood input. Clone retained state
with `Storage?.Clone()` when making independently editable copies; immutable
encoded payloads may share storage.

For explicit lossy reads, construct `new StorageSerializer(registry,
unknownData: UnknownDataHandling.Ignore)` or `Storage.CreateSerializer(unknownData: UnknownDataHandling.Ignore)`.
`Error` is the default; existing constructor/factory overloads retain it.
`[StorageUnknownData(UnknownDataHandling.Ignore)]` sets a concrete class/struct's
policy (manual or attributed), or Transfer calls `rw.UnknownData(handling)` once
after Record and before Next. Records default to Inherit: use the parent's effective
policy, or the serializer setting at the root. Error and Ignore explicitly replace
that policy for the current subtree, until another record overrides it.
The Transfer declaration is prepared and checked like record/version declarations.
It may not depend on the selected version or values; conflicting attribute/Transfer
declarations fail preparation. Policy inheritance follows data nesting, not CLR bases:
the attribute is not inherited by derived types. Inherit is not a serializer setting.

IStorageExtensible always retains the current record's unknown data, without changing
the effective policy inherited by its descendants. Otherwise effective Ignore allows
discarding data. Nested records, collection elements and embedded JSON inherit the
same policy unless their own contracts override it. Unregistered polymorphic values become null, retaining
collection positions; null-key and other collection validity checks still apply.
Opaque items that must be preserved still require a concrete wrapper record.
LastReadReport includes discarded data. The validated capture path and all limits
remain active, including temporary unknown-data buffers; Ignore is not a fast unchecked
parser. Wrong types, corruption and mandatory incompatible versions are not suppressed.

`FieldID` is permanent **inside its record**, not a global field identifier.
Names, declaration order and transfer case order in C# can change. Keep IDs,
JSON key literals, wire layouts, defaults and meanings stable within a version.
Do not use `nameof` for persistent keys. Never reuse retired IDs for another
meaning in a compatible version.

Reading `Next()` visits actual fields in input order. Unknown IDs do not end the
record: `EndWrite()` is a read-mode no-op. The following `Next()` preserves any
unconsumed value and continues. Writing `Next()` visits slots 0, 1, 2, … until
`EndWrite()`. Leave an explicit `case retiredId: break;` for a retired slot before
the final case. Arbitrarily sparse IDs are valid on the wire, but this API's
writer enumeration is intended for compact IDs and is bounded by `MaxFields`.
The schema maps IDs to JSON keys; it does not automatically write runtime fields.

`rw.Field(ref radius, "radius", defaultValue: 4f)` omits an equal value when writing
and assigns 4 when the field is absent during reading, even if its initializer is 3.
Present values win; malformed values and explicit null are not treated as absence.
This overload exists for float, int and bool. Floats compare exact bits, including
signed zero and NaN payloads. Without this argument, an absent field keeps its
factory/initializer value. Keep each declared default fixed within its layout version.

After stored fields, `Next()` visits absent fields that declare `defaultValue` in
the prepared contract. Their calls assign defaults before `Next()` returns false,
so migration code after the loop and AfterRead see the restored values. Complete
the loop and keep these declarations consistent in Prepare/Read/Write; skipping
a pending default fails. This applies to nested records, collections and adapters.
Named callers must replace `omitIfEqual:` with `defaultValue:`. Writing and the
binary/JSON layout remain unchanged; reading absent defaulted fields now assigns
the declared default instead of relying on a matching initializer.

Concrete nested classes/structs use `rw.Field(ref value, "value", schema)` or a registered
schema with `rw.Field(ref value, "value")`. `rw.Field(ref abstractValue, "value", StorageFieldEncoding.Polymorphic)` writes a
registered stable type ID; a reader uses the registered factory and verifies
assignability before invoking the same transfer contract. Null is a separate tag.
Aliases are read-only; registered types are saved with their canonical ID.
Registries reject duplicate/ambiguous identities and are frozen when a StorageSerializer is constructed.

### Known implementations and optional CLR-name fallback

Declare `rw.KnownType<BlurEffect>()` after Record and before Next. Serializer construction registers
the declared implementations and follows their concrete dependencies and further
KnownType declarations. Repeated declarations are rejected; cyclic type graphs
are supported. Existing explicit schemas/factories/adapters take precedence.
The declarations are checked against preparation during IO, without registering
anything in the shared registry while a stream is active.

The default `UnregisteredTypeHandling.Error` requires registration. Enable fallback
with `Storage.CreateSerializer(unregisteredTypes: UnregisteredTypeHandling.AssemblyQualifiedName)`
or the same optional argument of StorageSerializer. Local overrides use
`rw.UnregisteredTypes(UnregisteredTypeHandling.Error)` or
`[StorageUnregisteredTypes(UnregisteredTypeHandling.Error)]`. Inherit is the default
for a contract; Error/AssemblyQualifiedName are the root serializer choices.
The rule follows records, collection elements and embedded JSON; an inner rule
can override it. Transfer and attribute rules on the same type must agree.

Registered implementations always retain their durable ID. An unregistered
polymorphic implementation uses `$clr:` plus AssemblyQualifiedName in the existing
type string. These are distinct identities; durable IDs and aliases cannot start
with `$clr:`. WTRW 2 framing, tags and registered-record bytes do not change.
Concrete nested fields can be handled from their declared types under the enabled
policy; their ordinary headers still omit the type string. Missing concrete
dependencies of explicitly registered records still fail serializer construction: declare/register
them, or declare a KnownType whose dependencies include them.

An unregistered generic root requires enabling fallback on the serializer itself;
its attributes/Transfer cannot grant permission before the root is prepared.
With that permission, WriteBinary/WriteJson and ReadBinary<T>/ReadJson<T> can
prepare the root automatically. The overloads accepting an explicit schema still
write its durable root identity.

Reading names only resolves already-loaded assemblies. It checks assignability
before preparing the contract or invoking its factory. The resolved type must be
a supported concrete non-Unity record; attributes and Transfer still define its
fields, defaults and migrations. Types needing custom factories/adapters should
be registered explicitly. Successful resolutions are cached in the serializer;
missing assemblies/types are not cached. No assembly scan of all record types or
automatic assembly loading is performed.

An unresolved allowed name in a polymorphic field follows the independent unknown
data rules: preserve through IStorageExtensible, reject, or ignore. Preserved opaque
bytes can be copied without resolving/executing their type, even when fallback is
disabled on the writer. The format cannot translate them between Binary and JSON.
AQN includes CLR and assembly identity: renames or assembly-version changes can
make such data unresolved. Use KnownType/stable IDs for durable files.


The StorageSerializer constructor validates concrete nested dependencies of registered attribute-generated
schemas, including collection elements, embedded JSON and historical layouts.
Missing registrations identify the owner, frozen field key and FieldID before any
stream is written. A failed seal leaves the registry editable. Recursive type
relationships are allowed; no factories or transfers execute during validation.
Polymorphic slots need not have a registered implementation in an older reader.
Transfer-defined fields collect the same concrete dependencies during preparation.
An explicit converter owns its representation and its internal validation;
`Field(ref value, name, converter)` does not execute converter IO during preparation.
Named `Items(ref arrayOrList, name, item)` retains explicit element callbacks.

Transfer failures carry the complete available record/field/index path in
`exception.Data["StoragePath"]`; `StorageException.Message` also displays it.
The original exception instance, type and stack are preserved, including IO,
checked-conversion and caller exceptions. Header failures identify the enclosing
record when the field itself has not been decoded yet. Paths are constructed only
on failure from existing scope frames; successful transfers do not allocate path
strings or per-field diagnostic objects.

After a backend is attached, `Data` also contains `StorageFormat` (the enum),
`StoragePosition` (readable text) and format-specific coordinates:

- `StorageByteOffset` (`long`): zero-based logical Binary cursor relative to the
  start of this operation, including the file header. It does not use `Stream.Position`
  and works with prefetched, fragmented and non-seekable streams. It marks detection,
  not necessarily the first malformed byte. Buffered writes report the logical cursor,
  not how many bytes an external stream persisted before throwing.
- `StorageLine` / `StorageColumn` (`int`): JSON reader token position, or the last
  character successfully submitted to the caller's writer. Lines start at 1; column
  0 means before the first character on a line (the reader may report 0/0 before input).
  Columns count UTF-16 code units, not UTF-8 bytes. CRLF counts as one newline.

For `JsonField`, coordinates refer to the embedded JSON document and the path still
identifies the outer field. Header and trailing-data errors follow the same rule.
`StorageException.Message` includes position before the existing path suffix;
other exception messages are unchanged. Reusing an exception replaces old coordinates.
Preparation/attachment errors have no fabricated stream position. Diagnostics add no
success-path allocation; JSON output tracks coordinates in its existing limit wrapper.

`rw.Items(ref array, cachedItemDelegate)` transfers each element once. It supports
null/empty arrays, primitive values, concrete records and known polymorphic values.
For **forward-compatible polymorphic arrays**, use concrete entry records with a
polymorphic field. Then each entry owns its opaque data, even when entries are
reordered. An unrecognized bare polymorphic element is rejected rather than lost.
The existing `Field` overloads for float, int and string arrays remain unchanged.
`rw.Items(ref list, cachedItemDelegate)` uses the same Sequence wire encoding for
`List<T>`, without copying through an array. Reference-identity graphs are not inferred.

### Automatic collection handlers

`rw.Items(ref values)` selects and caches a typed handler for arrays, `List<T>`,
`Dictionary<TKey,TValue>`, `HashSet<T>`, `Queue<T>`, `Stack<T>`, `NativeArray<T>` and
`NativeList<T>`. It also handles zero-based rectangular arrays of arbitrary CLR
rank, jagged arrays and nested combinations. Elements can be supported primitives,
enums or registered records. Attribute fields use the same resolver; serializer construction
checks concrete record dependencies through keys, values and nested collections.
Existing overloads with explicit `TransferItem<T>` delegates are still available.

```csharp
Dictionary<string, float> weights;
HashSet<int> selected;
Queue<Vector3> pending;
Stack<int> history;
float[,] heights;
NativeArray<float> samples;
NativeList<Vector3> points;

// Each call belongs to a different field in the record's Transfer switch.
rw.Items(ref weights);
rw.Items(ref selected);
rw.Items(ref pending);
rw.Items(ref history);
rw.Items(ref heights);
rw.Items(ref samples, Allocator.Persistent);
rw.Items(ref points, Allocator.Persistent);

// Optional explicit comparer; no comparer object is stored in the file.
rw.Items(ref weights, StringComparer.OrdinalIgnoreCase);
```

| Collection | Binary structure / JSON sequence structure |
| --- | --- |
| Dictionary | Sequence of two-item Sequences: key, then value |
| HashSet | Sequence in enumeration order; ordering is not canonicalized |
| Queue | Sequence in dequeue order |
| Stack | Sequence in pop order; reading restores that same order |
| NativeArray / NativeList | Sequence of typed elements, without a managed staging array |
| Rectangular array | Two-item Sequence: packed int dimensions, then flat element Sequence; last axis varies fastest |

These use existing wire kinds, counts, safety budgets and item diagnostic scopes;
there is no new binary header or version. JSON uses the existing
`{"$count":N,"$items":[...]}` sequence representation, including dictionary pairs.
Dictionary keys therefore need not be strings. No collection stores its CLR type,
comparer or allocator. `Items` explicitly selects a Sequence; existing packed
`Field(ref int[], name)`, `Field(ref float[], name)`, `Field(ref byte[], name)` and corresponding
attribute encodings keep their original bytes. Null and empty remain distinct.
Rectangular shape/rank/product/flat-count mismatches and nonzero lower bounds fail;
shape and element counts are checked before creating the result array.

On read, dictionary/set comparer selection is: explicit argument, otherwise the
initialized target's comparer, otherwise `EqualityComparer<T>.Default`. Duplicate
keys/elements under that comparer fail instead of silently discarding data. Null
dictionary keys fail; null set elements follow the set's normal behavior. Keep the
comparer choice in the record contract/factory. A different choice can make an old
file's keys collide. Managed collection fields are replaced only after the whole
collection has been read successfully.

Native elements must be unmanaged and have a supported typed handler. Automatic
and attribute reads allocate with `Allocator.Persistent`; explicit Items overloads
also accept Temp and TempJob. A direct native read target must be uncreated, even
when the incoming value is null: the reader never silently disposes or replaces an
existing allocation. Dispose owned memory explicitly before replacing such a
field. Successful reads transfer ownership to the caller, who must Dispose the
returned containers (also inside nested collections). Allocated empty containers
remain distinct from uncreated containers.

New native allocations are tracked until the entire outer read succeeds. Failed
collections, records, migrations, embedded JSON and trailing-data validation roll
them back. Tracking uses one boxed IDisposable per container, never per element.
Successful completion clears the list without disposing the caller's allocations;
failure disposes only allocations owned by the current read. There is no typed
slot pool or native-specific cache. Built-in numeric native items select their
fast path once per container; custom handlers and JSON retain item validation.

A failed read must not expose/use its partial objects. Factories should leave
native fields uncreated, including native values inside managed collections;
replacing a managed collection does not dispose its previous elements. Transfer
callbacks/migrations must not publish or independently dispose allocations still
owned by the ongoing read transaction.

Nullable keys and adapters use a direct generic null check: ordinary structs
short-circuit, nullable values call Equals(null) without boxing, and references
use the ordinary null test. No reflected checking delegate or nullable cache is
created. Struct adapter snapshots retain their existing object dispatch. See the [measurements and audit](../../../Tests~/Cases/Documents/StorageNativeMeasurements.md).

## External adapters

`StorageAdapter<T>` describes a concrete type that cannot implement `ITransferable`
or receive field attributes. The adapter uses the same `Transfer`, record layouts,
wire kinds, limits, error paths and version-selection rules as manual records.
Registration is explicit, either on a `StorageRegistry` or through the shared
`Storage.Register` API described below.

```csharp
sealed class BoundsAdapter : StorageAdapter<UnityEngine.Bounds>
{
    public override void Transfer(ReadWriter rw, ref UnityEngine.Bounds value)
    {
        rw.Record("example.bounds");
        var center = value.center;
        var size = value.size;
        while (rw.Next()) switch (rw.FieldID)
        {
            case 0: rw.Field(ref center, "center"); break;
            case 1: rw.Field(ref size, "size"); break;
            default: rw.EndWrite(); break;
        }
        if (rw.IsReading) value = new UnityEngine.Bounds(center, size);
    }
}

var adapter = new BoundsAdapter();
var registry = new StorageRegistry().Register(adapter);
var serializer = new StorageSerializer(registry);
var root = adapter.Wrap(bounds);
serializer.WriteBinary(stream, ref root);
```

Registration prepares the adapter after its derived constructor has completed,
never by calling virtual Transfer from the base constructor. The no-argument
base constructor needs no field/version table. Use DefineVersion in Transfer for
lossless version selection. The explicit-layout constructor remains available.

For a root, `ReadBinary<AdaptedValue<T>>(stream)` returns a container with
`Value` and `Storage`. Keep that container when editing and resaving. The wrapper
adds no wire record or tag. A default-initialized wrapper cannot be written; use
`adapter.Wrap(value)` or the returned read result.

Inside a record, ordinary `rw.Field(ref value, "value")`, `rw.JsonField(ref value, "value")`, automatic
`rw.Items(ref collection)` and `[StorageField]` resolve the registered adapter.
The explicit `rw.Field(ref value, "value", adapter)` overload also exists. Supported nested,
rectangular, dictionary, set, queue, stack and native collections share this path.
Do not override primitive or collection encodings with adapters, or register an
adapter for an `ITransferable` or attributed record type. Use one contract for each concrete CLR type.

An immutable class can start as null from `Create(version)` and be constructed
at the end of `Transfer`. A non-null record must produce a non-null concrete value;
null fields keep the existing Null encoding. `Create(version)` supplies defaults;
`AfterRead(ref value, version)` performs structural migrations. Transfer-defined
adapters select versions through `rw.DefineVersion(version, canWrite)`. Stable
IDs, explicit aliases and minimum-reader versions work as for ordinary schemas.
Polymorphic external base/interface fields resolve only registered concrete types.
Unknown polymorphic collection elements still require a wrapper record, just as
for manual records.

Unknown fields of a directly adapted member are retained in its owning record's
`ExtensionData`. Copy that state with `Clone()` when making an independent owner.
For raw collection elements the state is positional; known encoded values guard
against detectable moves/changes, and omission fails instead of discarding data.
Do not use this positional state to edit/reorder elements indistinguishable to
an older contract. Use `List<AdaptedValue<T>>` when elements must carry their own
unknown fields through edits or reordering. This also works for root values.
`DiscardField(id)` / `DiscardField(name)` explicitly discard retained adapter
states for the corresponding owner field. Unknown payloads cannot change encoding.
No global object-identity cache is used; understood fields need no extension state.

Adapters and factories must be reusable and must not publish partially read data.
Mutating shared external objects during a read is the adapter author's responsibility;
construct a fresh value and assign it after validation. Unity asset references need
an application-owned resolver and ownership rules; generic adapters do not serialize
Unity engine objects or create assets automatically. Registration/sealing validates
attribute dependencies; dependencies hidden inside handwritten Transfer code are
checked when that code transfers them.

## Attribute contracts

Attribute-driven classes and structs need no base class, interface or handwritten
`Transfer`. Only explicitly marked **fields** are stored, including
private inherited fields. Properties and unmarked fields are excluded.

```csharp
[StorageRecord("example.settings", VersionKey = "behaviourVersion")]
sealed class Settings
{
    [StorageField(0, "strength")] public float Strength = 1;
    [StorageField(1, "tint")] private Color tint = Color.white;
    [StorageField(2, "weights")] public List<float> Weights;
}

var registry = new StorageRegistry().Register<Settings>();
var serializer = new StorageSerializer(registry);
var schema = registry.Get<Settings>();
var settings = new Settings();
serializer.WriteBinary(stream, ref settings, schema);
// The same schema also works with WriteJson, ReadBinary and ReadJson.
```

`Storage.Schema<T>()` returns the cached default schema.
The shared attribute-contract cache is an append-only type-key table adapted from
[MessagePack for C#](https://github.com/MessagePack-CSharp/MessagePack-CSharp).
Its private `ContractCache` stores `Contract` directly, avoiding a separate generic
table's first-use preparation in Mono. It still holds contracts for all record
types; `Contract<T>` and the typed static slots retain their existing roles.
Reads do not lock; first construction and publication use an exclusive writer lock.
It does not allocate `Lazy<Contract>` wrappers. Validation failures retain their
original exception in a separate failure-only cache. Generic callers retain their
typed static cache; schema/factory laziness is unchanged.
Each contract prepares its validated schema definition once, before compiling
transfers: strict UTF-8 type ID bytes and a private sorted layout array are reused
by default and custom schemas. Factories, minimum-version selection and read hooks
remain separate for each schema. Internal schema construction still validates
and copies layout arrays; public schema constructors are not exposed.
See the package's `ThirdPartyNotices.md` for the pinned revision and MIT license.

Built-in value handlers allocate metadata only for requested types; checking whether
a type is supported does not construct the full built-in handler map. Collection
and record handlers use a separate concrete append-only cache keyed by type,
encoding and `Field`/`Items` mode. Completed reads do not lock; construction is
serialized and may resolve other keys recursively. Re-entering the same unfinished
key fails explicitly. Successful delegates and original failures are retained;
there are no `ConcurrentDictionary` or `Lazy<Delegate>` wrappers on this path.
Typed static slots continue to serve repeated generic calls.

User layout/handler tables are allocated after the first successful registration
probe. Binary and JSON probes, conflict checks and active-stream exclusion remain
mandatory. Ordinary binary IO allocates its auxiliary text buffer only when needed;
a buffered type ID is compared or decoded directly from the primary buffer.
Fragmented input, aliases, strict UTF-8, byte limits and opaque capture retain their
existing validation and fallback behavior.

`CreateSchema<T>(factory, canWrite, afterRead)` creates a schema with the existing
explicit factory, minimum-lossless-version and migration delegates. The same
callbacks are passed through `Register(Storage.CreateSchema<T>(...))`. Registries do not
scan assemblies, implicitly register dependencies or instantiate types named by
input. Register nested types and permitted polymorphic implementations explicitly.
`StorageRecord.Aliases` accepts the same read-only stable aliases as manual schemas.

The registry invokes the prepared typed attribute handler directly, including for
structs and classes with an application-defined base. `IStorageExtensible` is
optional and follows the same unknown-data rules as manual records. The attribute transfer implementation is internal.
Fields declared as `object`, an interface or an abstract type default to registered
polymorphic values; input never instantiates an arbitrary CLR type.

The default layout is version 1. To evolve a contract, declare
each supported version explicitly:

```csharp
[StorageRecord("example.versioned")]
[StorageVersion(1)]
[StorageVersion(2)]
sealed class Versioned : IStorageExtensible
{
    public ExtensionData Extensions { get; set; }
    [StorageField(0, "value")] public float Value;
    [StorageField(2, "detail", SinceVersion = 2)] public float Detail = 1;
    [StorageCanWriteVersion]
    bool CanWrite(int version) => version >= 2 || Detail == 1;
    [StorageAfterRead]
    void Loaded(int version)
    {
        if (version == 1) Detail = 1;
        if (!float.IsFinite(Detail)) throw new InvalidOperationException("Invalid detail");
    }
}

var registry = new StorageRegistry().Register<Versioned>();
```

Lifecycle methods are discovered once with the field contract and bound to typed
callbacks. They may be private and work on structs by reference. Each hook has
one instance method with a single int version argument; wrong signatures and
ambiguous inherited hooks fail during preparation. Explicit registration callbacks
still override the corresponding attributed hook.

`SinceVersion`/`UntilVersion` control layout membership and transfer together.
Gaps/retired IDs do not terminate the writer. JSON keys and numeric IDs must be
unique across the entire hierarchy, even for disjoint version intervals. Keep
IDs and literal keys fixed when renaming/reordering CLR fields. Compact IDs are
recommended because the ordinary cursor visits slots and retains `MaxFields`.
Without a CanWrite hook or registration callback, writing selects the newest declared layout. The owner still
certifies downgrade safety and supplies migrations for structural/semantic changes;
attributes cannot infer those decisions or detect a changed historical meaning.
To change a field's wire type, keep its old reader field and allocate another ID,
or use a manual transfer for that contract. Constructor/factory defaults must stay
appropriate for each version; no default-valued fields are implicitly omitted.

Supported values are the ordinary `Field` primitives and Unity/numeric vector,
color, quaternion, matrix, decimal and GUID types; enums use their exact underlying
integer type. Packed byte/int/float arrays retain their existing encoding. Other
arrays, jagged/rectangular arrays and all collections listed above use Sequence
with cached typed item delegates. Unsupported types fail when building the contract.

Concrete nested records use `Field`; abstract/interface records select polymorphism automatically.
Set `Encoding = StorageFieldEncoding.Polymorphic` for a concrete base field that
may hold derived values. Otherwise a derived value is rejected rather than sliced.
`Encoding = StorageFieldEncoding.Json` selects the explicit `JsonField` API for a
concrete record. On collections, an explicit encoding applies to their elements
(dictionary values); dictionary keys retain their default typed encoding.
Unknown bare polymorphic collection items still require a concrete wrapper record
with a polymorphic field; this preserves ownership of unknown data when reordering.

Contract creation rejects missing type IDs, duplicate IDs/keys/versions, invalid
version intervals, static/readonly/nonserialized fields, Unity objects and unsupported
encodings. Constructors run normally; types without a parameterless constructor
require an explicit factory. Unknown fields and future headers remain in `Storage`;
read reports, byte/depth/item limits and migrations use the unchanged core.

Reflection and expression compilation occur once per type. Repeated transfers use
typed by-reference delegates, not reflected field access, boxed scalar values or
`DynamicInvoke`. This optional implementation needs a runtime that supports
expression compilation; Unity Editor/Mono is tested. It is **not** an ahead-of-time
source generator, and IL2CPP/trimming support is not claimed. The manual transfer
path remains available and pays no attribute-model startup cost. Existing document
records have not been automatically converted to attributes.

On 2026-11-30, Test6.6 passed the fourteen-case `streaming-attributes` profile
(2,069 assertions, including 86 attribute-specific assertions). The separate
diagnostic used public calibrated profiler counters: a fresh three-field contract
took 1.8041 ms / approximately 29 KB; the first write after preparation took
0.0622 ms. Over 10,000 warm operations, attribute/manual writes took approximately
1.4/1.3 microseconds with zero allocations, and reads 1.7/1.6 microseconds with
40 B per new class instance on either path. These are small-record measurements
in an already loaded module, not a domain-cold benchmark or a full-document claim.
See the [test evidence](../../../Tests~/RUNNING_TESTS.md#attribute-storage).

## Explicit JSON fields in a binary record

Use `JsonField` inside the same `Transfer` to encode a selected nested record as
JSON while the surrounding document continues in binary:

```csharp
while (rw.Next())
{
    switch (rw.FieldID)
    {
        case 0: rw.Field(ref count, "count"); break;
        case 1: rw.JsonField(ref settings, "settings", Settings.Schema); break;
        case 2: rw.Field(ref enabled, "enabled"); break;
        default: rw.EndWrite(); break;
    }
}
```

`Settings` uses its prepared attribute contract. A registered schema
can be inferred with `rw.JsonField(ref settings, "settings")`. Pass `indent: true` when needed.
Read and write use the same call. In an `Items` callback, use
`rw.Item(ref value, StorageFieldEncoding.Json)`. Both paths support concrete
classes, structs and polymorphic fields inside the record.

The binary layout is the existing **String** kind: UTF-8 byte length followed by
the complete normal serializer JSON envelope (`$storage`, `$root`, type and version
metadata). A null class uses **Null**; structs reject it. There is no new wire tag,
encoding version, CLR type metadata or implicit fallback. In an outer JSON document,
this field is likewise a JSON **string containing JSON**, rather than an inline object.
Old consumers can preserve/skip it as an ordinary unknown string field.

The implementation temporarily switches the wire backend within the existing cursor.
It does not re-enter the busy `StorageSerializer`, allocate a second binary buffer,
or write directly around the outer stream's buffering. Following binary fields
continue normally. Both encodings retain shared scope depth, unknown-data accounting,
read reports, schema checks, version selection and completion migrations.

JSON is temporarily buffered in managed text so the binary string length is known;
this is an explicit format tradeoff, not a zero-allocation binary path. Construction
is bounded by the smaller of `MaxBytes` and `MaxStringBytes` in characters; the final
string also must fit `MaxStringBytes` UTF-8 bytes, and the outer stream retains its
whole-file byte budget. Existing fields and ordinary binary operations are unchanged.
To change an existing binary record field to JSON, allocate a new FieldID or declare
a new layout/migration; sharing the C# type does not make the two wire kinds compatible.

## JSON v1

```json
{
  "$storage": 1,
  "$root": {
    "$type": "example.blur",
    "behaviourVersion": 1,
    "$minimumReaderVersion": 1,
    "$fields": { "radius": 5.0 }
  }
}
```

Record metadata precedes `$fields`; metadata members themselves may reorder.
Field members may appear in any order. Concrete nested records omit `$type`;
polymorphic records and the root include it. A schema chooses its version key:
`documentVersion`, `layerVersion`, `behaviourVersion`, or another frozen key.
The generic module imposes no `fxVersion`.

Arrays use `{ "$count": N, "$items": [...] }` to allocate the destination once
without buffering the array. Vectors are component arrays; byte blobs are base64.
Non-finite floats and negative zero use `f32:XXXXXXXX` / `f64:XXXXXXXXXXXXXXXX`
bit strings, preserving NaN payloads and signed zero. Other numbers are ordinary
JSON numbers. Integers reject fractional values and overflow.

Known values stream through `JsonTextReader/Writer`. There is no document DOM.
Only unknown values are copied into bounded JSON strings; duplicate properties
inside those values are checked too. Formatting/whitespace are not preserved.
`MaxBytes` bounds UTF-16 character count for JSON and physical bytes for binary;
separate string/unknown limits count UTF-8 bytes. JSON prioritizes clarity and
correctness over allocations; it still uses the same transfer and version rules.

## Value layouts and shared registrations

`StorageLayout` describes a representation, not a CLR type. `StorageLayouts.Float4`
has permanent ID 13 and four float32 components. Color, Vector4, Quaternion and
System.Numerics.Vector4 already use it without color-space or normalization changes.
A third-party type can use the same ID and exact bytes:

```csharp
Storage.Register<MyVector4>(StorageLayouts.Float4,
    (ReadWriter rw, ref MyVector4 v) => rw.Components(ref v.X, ref v.Y, ref v.Z, ref v.W));
```

The same handler is selected by `Field`, attributed fields and collection elements.
An enum override also applies to attributed fields and enum collections. Explicit
`Items` still requests sequence semantics. Use `Scalar`, `Components`, `Text`,
`Blob` or `Raw` inside a value handler, not nested `Field` calls. Exactly one complete
payload must be transferred. Manual and attributed records keep their record contract;
versioned structures and polymorphism belong to records/external record adapters.

For an application-owned representation, allocate a permanent numeric ID >= 32:

```csharp
var float5 = StorageLayout.Float32Components(70001, 5);
var customInt = new StorageLayout(70002, StorageLayouts.Int32);
var raw16 = StorageLayout.Raw(70003, 16);
```

IDs are not registration-order indices and must not be generated from runtime
hash codes. Multiple CLR types may share one ID only with an identical descriptor.
An ID remains reserved even after removing a handler. A conflicting description
is rejected before publication. The first implementation supports fixed float32
or int32 component sequences, fixed raw blocks and aliases of fixed built-in layouts.
It does not add a file-level schema table or arbitrary user wire parsers.

Registration runs real binary and JSON test streams against an independent layout
writer. Fourteen deterministic samples include asymmetric components, signed zero,
non-finite float bits and raw patterns. Decode/re-encode must preserve the bytes;
JSON must match the representation and reproduce the binary payload. A failing
candidate is never published. These finite probes detect structural and sampled
conversion errors; they cannot prove semantics for every value or detect two
mutually inverse component permutations. The adapter author still defines X/Y/Z/W
meaning and must test it. Probe allocations occur at registration, not per field.

`Storage.Register(..., replace: true)` can replace built-in handling;
`UnregisterValueAdapter<T>()` restores the default. Registration, replacement and
removal are allowed only when no read/write operation or probe is active.
The restriction covers both binary and JSON sessions, including explicit registries.
Existing idle serializers observe the next registration. Value selection uses a
static generic cache; registered record selection uses a cached type slot and array.

Ordinary operations acquire and release an atomic admission counter instead of
locking the registration gate twice. Registration reserves an exclusive state;
concurrent IO waits until candidate verification finishes. Private binary/JSON
probes run under that reservation and are excluded from the internal active-stream counter. Public
IO reentered by a registration callback is rejected to avoid waiting on itself.
Exceptions release admission; a rejected candidate leaves the former handler intact.
The shared registry is sealed under the gate only when it has new registrations.
`TryTransfer<T>` requests aggressive inlining without duplicating its cache check
in every field overload. These changes preserve the API and WTRW 2 bytes.

Generic manual record fields bypass automatic value-handler discovery for
`ITransferable` types. Typed attribute contracts and automatic `Items<T>` keep
their completed dispatch delegates in generic caches; attribute schema preparation
uses the shared contract cache. Default built-in value delegates bind
directly to existing `Field` overloads, without compiling an expression.
Collection orchestration, enum conversion and full attribute contracts retain
their generated transfers. Cached dispatch still consults current registrations;
replacement/unregistration does not leave captured old value handlers behind.
Failed contract construction keeps the existing diagnostic and exception path.

`Storage.Register(schema)`, `Storage.Register(adapter)` and
`Storage.CreateSerializer()` provide a shared, extensible registry. Existing
`StorageRegistry` constructors/sealing APIs remain available for source compatibility.
Optional Mathematics support needs only a typed adapter in code that already
references that package. The core has no Mathematics dependency, assembly scan or
type-name lookup. Without Mathematics, the Float4 bytes can still be read as Color
or Vector4.

`rw.Raw(ref unmanagedValue)` copies exact in-memory bytes. `rw.Raw(Span<byte>)`
transfers an exact-sized buffer. Binary uses Bytes (or a registered fixed raw layout);
JSON uses Base64, preserving all bits. Failed raw reads leave the destination
unchanged. Padding, byte order and runtime struct layout are the caller's contract:
use Components for portable vectors. Raw memory does not establish semantic type
compatibility and should not expose uninitialized padding.

## Binary v2 wire contract

The file starts with the five bytes `57 54 52 57 02` (hex, `WTRW` + encoding v2),
then one root record. Trailing bytes and truncated files are rejected. Streams
need not support `Seek`, `Position` or `Length`; short reads are handled.
Encoding v1 is deliberately rejected; no legacy decoder is retained. Record
versions/migration hooks and the JSON `$storage: 1` envelope are independent.

Record header:

```text
UTF8 type-ID byte count : unsigned varint
type-ID bytes          : absent for concrete nested records
record version         : unsigned varint, >= 1
minimum reader version : unsigned varint, >= 1 and <= record version
field tag + payload    : repeated
0                      : matching end-of-record tag
```

Field tag is unsigned varint `((FieldID + 1) << 5) | wireKind`. Zero terminates the
current record; it cannot be confused with field zero. IDs 0–2 normally take one
byte; later IDs expand without changing the file version. Varints reject overflow
and noncanonical encodings. Root/polymorphic type IDs are stable strings; concrete
nested records rely on their field schema, avoiding repeated type-name storage.

| Kind | ID | Payload |
| --- | ---: | --- |
| Null | 1 | No bytes |
| Bool | 2 | One byte, 0 or 1 |
| Int32 / UInt32 | 3 / 4 | Four bytes |
| Int64 / UInt64 | 5 / 6 | Eight bytes |
| Float32 / Float64 | 7 / 8 | IEEE bits, four/eight bytes |
| String | 9 | UTF-8 byte count varint, bytes |
| Bytes | 10 | Byte count varint, bytes |
| Float2 / Float3 / Float4 | 11 / 12 / 13 | 8 / 12 / 16 bytes |
| Int2 / Int3 | 14 / 15 | 8 / 12 bytes |
| Matrix4 | 16 | 16 float32 values, row-major |
| Decimal | 17 | Four Int32 words from `decimal.GetBits` |
| Record | 18 | Header, fields, matching zero terminator |
| Sequence | 19 | Count varint, then kind byte + payload per element |
| Float32Array / Int32Array | 20 / 21 | Count varint, packed fixed-width values without per-element tags |
| Extended layout | 31 | Layout ID varint (>= 32), byte count varint, payload |

All ordinary fixed-width values are explicitly little-endian. Only explicit Raw
calls use caller-owned memory representation. Byte/short/char values currently use
UInt32/Int32 with checked narrowing. A GUID uses a 16-byte blob in `ToByteArray`
order. Unity and System.Numerics Vector2/3/4, Quaternion, Color, Color32,
Vector2Int/3Int and Unity Matrix4x4 have explicit overloads. Color/Quaternion/Vector4
share Float4 storage without normalization or color-space transforms; Color32 is
a separate packed UInt32 layout. A schema must not infer semantic compatibility
merely because two unrelated types happen to have the same byte length.

Unknown **field IDs** are skippable because the wire kind is known. Extended layout
IDs are uint varints, so registration is not restricted to 255 types. Their bounded
payload length allows unknown fields to be retained without a registered handler.
Known extended reads verify both ID and exact length. JSON represents them as
`{"$layout":70001,"$value":[1,2,3,4]}`. Reserved kinds 22-30 remain invalid;
adding a genuinely new wire kind would require a new encoding version.
Fixed-width values do not have redundant lengths. Strings/blobs have lengths;
records end with a marker. Skipping an unknown record therefore scans its tags,
not a constant-time seek. Preservation retains its encoded payload.

## Migration and compatibility analysis

| Requirement | Coverage / responsibility |
| --- | --- |
| New reader opens old layout | Register old layouts, initialize their defaults, interpret in `Transfer`, optionally finish with `afterRead(ref value, version)`. |
| Strong structural change | Owner reads the old structure into local temporary values and constructs current data. Tests cover tree → flat IDs/parent IDs and scalar radius → two axes. |
| Smallest compatible save | Owner supplies `CanWriteVersion(in value, version)`; the first registered lossless candidate wins. `Transfer` writes that version's actual shape. Without a predicate, write the current version. |
| Old reader opens optional new fields | New layout declares an appropriate minimum reader version; older reader uses its latest known layout and retains unknown data. |
| Unknown future fields survive edits | Raw binary or JSON values live in the owning record's `Storage`; known edits merge with them on save. Saved version/minimum remain intact. |
| New required data | Raise minimum reader version. Unsupported concrete/root records fail. An unsupported polymorphic value can be retained opaque without being instantiated. |
| Unknown subtype or missing plugin | Parent retains the complete value, exposes null plus an opaque-data report. Known fields remain editable. Assigning a known subtype replaces it; clearing it requires explicit `DiscardField`. |
| Rename CLR type / field | Durable registry ID, field ID and frozen JSON key remain unchanged. |
| Independent FX instances | Every occurrence has its own factory invocation; there is no object-reference interning. Immutable shader text/resource deduplication belongs to a future container. |
| Safe cross-format conversion | Fully understood values convert through the same owner. With unknown fields, conversion is refused: numeric IDs alone do not recover unknown JSON names, and arbitrary JSON does not recover wire types. |
| Detect incomplete interpretation | `LastReadReport` aggregates unknown fields, future versions and opaque types across the whole successful read. It is cleared on read failure. |
| Corrupt/untrusted input | Depth/count/byte/unknown limits, duplicate checks, type checks, checked numeric reads, explicit terminators, no arbitrary CLR activation. |

`rw.Version` is the **known layout used to interpret fields**. `rw.StoredVersion`
is the original file version. They differ for an old reader of optional future
data. This avoids sending an unknown version into an older migration branch.

The serializer cannot prove `CanWriteVersion` is semantically lossless. Tests for
each owner must verify old-write → new-read equality, including disabled/inactive
values. A renamed JSON key, changed default or altered field meaning requires an
explicit version/reader policy, even if bytes still parse. Application-level
references, resource retention, unique owner IDs and pixel equivalence likewise
need domain checks. The module does not mark a partially understood document safe
to render, bake or destructively simplify.

Preserved fields remain attached to their saved version. An edit requiring a
newer layout is refused while those fields are present. To perform such a
migration, a reader must understand and migrate them, retain an explicit old
envelope, or obtain authorization to discard them. This prevents moving opaque
data into a different schema accidentally. A bare old shipping reader cannot
read this new encoding simply because its documentVersion is 1.

## Performance and ownership

The binary serializer is a reusable session with a 16 KiB IO buffer, 1 KiB UTF-8
scratch buffer and reusable scope array. Primitive/vector fields use typed ref
calls, direct fixed-width operations, compact lookup arrays and a 64-bit duplicate
mask. There are no per-field objects, boxing or DOM entries on the known binary
path. Bigger field IDs use a lazily allocated set. UTF-8 type IDs are cached in
schemas for writing. A known binary root matches those UTF-8 bytes directly,
avoiding a new type-ID string on each read. Aliases and polymorphic identities
still decode normally. Concrete nested records do not repeat their type identity.
Float/int arrays use bounded block copies: one field tag and count for the whole
array, without delegates, scopes or type tags for individual elements. Small
vectors, Color, Quaternion and matrices transfer components in one group using
stack storage and explicit fixed-width words for up to 16 components; they do not
initialize the generic block/cast path on first use. Larger numeric arrays retain
bounded Span block transfer. Component order is explicit, including row-major matrix order;
no Unity struct is implicitly dumped from memory. The binary encoding remains little-endian,
with scalar conversion on hosts whose native order differs.

Strings up to 16 KiB of UTF-8 encode/decode directly in the IO buffer; fragmented
input is gathered there before decoding. Larger strings retain the previous
temporary-buffer path. Strict UTF-8 validation, byte/item limits, duplicate checks
and unknown-field retention are unchanged. JSON keeps its component arrays and
value validation through the shared wire contract.

Buffered one/two-byte tags and counts have direct paths; longer varints and buffer
boundaries share one byte-wise loop with canonical/overflow checks. All strings
use the same UTF-8 byte-count/length/payload sequence, without a separate short
string prefix-patching path.
Unknown-field retention reconstructs the consumed prefix without creating a
second serializer/buffer pair, then copies raw payload in bounded chunks while
the reader continues validating nested tags, counts and limits. Retained bytes
are still independently owned; allocation grows only as input actually arrives.
Unknown strings validate strict UTF-8 incrementally across buffer boundaries;
unknown decimals validate their flags. Retained fields remember their immutable
read limits and parent depth. Replaying under tighter limits or at greater depth
validates the payload again; ordinary same-limit saves copy it directly. JSON
merging resolves retained names against the current layout so a newly understood
and explicitly written field replaces the retained value instead of duplicating it.

Known binary strings, blobs and arrays check their minimum byte requirements
before allocating the destination. JSON writing checks metadata names and base64
length against its string limit. On failure it does not auto-complete an unfinished
document or continue writing closing tokens during disposal.

Record wrappers share nongeneric scope bookkeeping. JSON name lookup, large-ID
duplicate sets, future-version handling and unknown-field replay are separate
helpers, keeping these branches out of the first ordinary binary write. Validation
still runs for every applicable input. Dense layouts use a name array instead of
also retaining a numeric dictionary; sparse layouts use a dictionary. JSON lookup
tables are pre-sized, a single version needs no sorting, and registrations without
aliases need no temporary alias set. The serialized contract is unchanged.

Reading necessarily allocates new class instances, strings, blobs and destination
arrays. Decimal/Guid convenience overloads also allocate small bit arrays. The
first session allocates its buffers and the first CLR execution pays JIT costs;
warm-up is not required for correctness or for avoiding per-field allocation.
The benchmark measures the first session/write and first session/read separately,
then checks allocation events on repeated numeric structs and packed arrays.
Its public Unity counters are calibrated with two known allocations; a managed
thread counter returning a constant zero is not accepted as evidence.
This is not yet a whole-document saving
benchmark and does not imply existing WhimTex IO became faster.

A session rejects overlapping and reentrant operations. Separate
sessions can share a sealed registry. Factories/migrations must themselves be
thread-safe if used concurrently. The module never closes the caller's stream.
Read constructs a fresh value and returns it only after checking the complete
input; factories and migration callbacks should not publish partial values.
Write is streaming and may leave a partial destination on failure. File callers
must use their own temporary-file/atomic-replace transaction. No application
file is opened or replaced by this module.

## Verification

Registered test profile: `streaming-storage`. Separate diagnostic:
`streaming-storage-benchmark`. Sources are in
`Tests~/Cases/Documents/StreamingStorageTests.cs` and
`Tests~/Cases/Documents/StreamingStorageBlockTests.cs`, plus
`Tests~/Cases/Documents/StreamingStorageReliabilityTests.cs`; reports belong under project
`Temp/WhimTex`. Run through the existing test runner and the explicitly selected
Test6.6 Editor. Tests use synthetic data only; they do not access user documents.

The fixtures include a manually specified little-endian binary golden, a fixed
old JSON hierarchy, non-seekable streams, every truncated prefix of a valid file,
roundtrips, arbitrary float bits, null/default/empty, aliases, unknown subtype
retention, independent instances, optional extensions and required-version refusal.
After the binary optimizations on 2026-11-28, Unity compilation and all seven groups
passed (1,626 assertions). The added tests use independent binary encoders for
packed arrays and every component layout, buffer-boundary UTF-8 cases, fragmented
non-seekable input, truncation, limits and recovery. They also cover every varint
width, exact invalid-varint diagnostics, short-string thresholds and opaque data
across IO boundaries. Benchmark runs passed 65,552 numerical/allocation assertions.
See the
[measurements and scope](../../../Tests~/Cases/Documents/StreamingStorageMeasurements.md).
The benchmark's first-use run followed a domain reload and preceded functional
tests. It excludes disk IO, Pipeline overhead and schema construction. Byte
counts are editor-wide deltas within synchronous intervals; allocation event
counts are collected only on the main thread.

The 2026-11-29 reliability/simplification pass compiled and passed all eight
groups (1,838 assertions) plus 65,552 benchmark assertions. It covers retained
UTF-8/decimal validation, tighter limits, deeper relocation, schema errors,
JSON replacement by name, deep scope growth and recovery from failed output
and migration callbacks. The measurement report records the speed/complexity
tradeoff; this refactor is not claimed as another performance optimization.

The explicit JSON-field addition on 2026-11-30 passed all 11 streaming groups
(1,983 assertions, including 145 new mixed-encoding assertions) in Test6.6.
The final focused run also verified reuse after nested failures and null rejection
for value records. Ordinary binary wire oracles, malformed input, compatibility,
fast paths and reliability remained green. No document fields were switched to JSON.
