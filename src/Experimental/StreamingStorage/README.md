# Experimental streaming storage

The module now backs the TIFF document/layer envelope through
[`WhimTexDocumentStorage`](../../WhimTexDocumentStorage.cs). Its assembly retains
`autoReferenced: false`; the main assembly has an explicit reference. Document
settings, comments and supported layer owners use typed records; oversized
legacy collections retain a validated JSON bridge. Public authoring JSON, native
Undo and presets retain their existing contracts. See the
[migration report](../../../Context~/STORAGE_MIGRATION_REPORT.md) for scope and limits.
The module depends on portable managed C#,
Unity value types and the JSON reader/writer already available in the project.
It does not use reflection to discover fields, CLR type names in files, native
memory dumps, unsafe code, global object caches or runtime code generation.

Explicit exception throws are centralized in the internal `Throw` class. Its
methods use `NoInlining` to keep exception construction outside normal execution
paths, preserving exception types, messages and argument names.

## One transfer contract, two encodings

The implementation has four responsibilities. `StorageSerializer` owns one IO
operation and its cleanup; `ReadWriter` owns record scopes, field traversal and
unknown-data merging; `RecordSchema`/`StorageRegistry` describe versions and type
factories; `BinaryStorageWire` and `JsonStorageWire` encode values. Domain objects
only implement `Transfer`. Binary buffers are refilled in one place and byte,
text and packed-array copies share one block-transfer path.

```csharp
sealed class BlurData : StorageObject
{
    const int RadiusId = 0;
    public float Radius = 3;

    public override void Transfer(ReadWriter rw)
    {
        while (rw.Next())
        {
            switch (rw.FieldID)
            {
                case RadiusId: rw.Field(ref Radius, 3); break;
                default: rw.EndWrite(); break;
            }
        }
    }

    internal static readonly RecordSchema<BlurData> Schema = new RecordSchema<BlurData>(
        "example.blur", version => new BlurData(),
        new[] { new RecordLayout(1, 1, new FieldKey(RadiusId, "radius")) },
        versionKey: "behaviourVersion");
}

var registry = new StorageRegistry().Register(BlurData.Schema, "old.blur").Seal();
var serializer = new StorageSerializer(registry);
var value = new BlurData { Radius = 5 };
serializer.WriteBinary(stream, ref value, BlurData.Schema);
// Or serializer.WriteJson(textWriter, ref value, BlurData.Schema, indent: true).
// ReadBinary/ReadJson return a new value, only after validating the complete input.
```

`ITransferable` has `Transfer(ReadWriter)` and a nullable `ExtensionData Storage`
property. `StorageObject` supplies that property for classes. A struct implements
it directly. No extension object is created when the record is fully understood.
The property is essential for retaining data belonging to newer readers after
editing, copying and saving a record. Clone it with `Storage?.Clone()` when making
independently editable copies; its immutable encoded payloads may share storage.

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

Factory defaults are applied before reading. Missing fields retain those defaults;
explicit null remains distinct from absence and from empty strings/arrays. The
optional-default overloads omit equal values only during writing. The owner must
keep those defaults fixed for the corresponding layout version.

Concrete nested classes/structs use `rw.Field(ref value, schema)` or a registered
schema with `rw.Field(ref value)`. `rw.Polymorphic(ref abstractValue)` writes a
registered stable type ID; a reader uses the registered factory and verifies
assignability before invoking the same transfer contract. Null is a separate tag.
Aliases are read-only; known types are saved with their canonical ID. Registries
are explicitly populated and sealed, with duplicate/ambiguous registration refused.
No input can name or instantiate an arbitrary CLR type.

`rw.Items(ref array, cachedItemDelegate)` transfers each element once. It supports
null/empty arrays, primitive values, concrete records and known polymorphic values.
For **forward-compatible polymorphic arrays**, use concrete entry records with a
polymorphic field. Then each entry owns its opaque data, even when entries are
reordered. An unrecognized bare polymorphic element is rejected rather than lost.
The module provides convenience overloads for float, int and string arrays.
Lists/dictionaries can use caller-owned explicit entry records; no reflection-based
collection adapters or reference-identity graphs are hidden in the module.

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

## Binary v1 wire contract

The file starts with the five bytes `57 54 52 57 01` (hex, `WTRW` + encoding v1),
then one root record. Trailing bytes and truncated files are rejected. Streams
need not support `Seek`, `Position` or `Length`; short reads are handled.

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

All fixed-width values are explicitly little-endian. There are no managed layout,
padding or platform-endianness assumptions. Byte/short/char values currently use
UInt32/Int32 with checked narrowing. A GUID uses a 16-byte blob in `ToByteArray`
order. Unity and System.Numerics Vector2/3/4, Quaternion, Color, Color32,
Vector2Int/3Int and Unity Matrix4x4 have explicit overloads. Color/Quaternion/Vector4
share Float4 storage without normalization or color-space transforms; Color32 is
a separate packed UInt32 layout. A schema must not infer semantic compatibility
merely because two unrelated types happen to have the same byte length.

Unknown **field IDs** are skippable because the wire kind is known. A genuinely
new wire kind is a change to the encoding contract and is rejected by a v1 reader.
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
no Unity struct is dumped from memory. The binary encoding remains little-endian,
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
