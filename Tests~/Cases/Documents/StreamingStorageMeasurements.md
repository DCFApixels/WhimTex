# Streaming storage verification and measurements

## Automatic schemas for adapters and document records — 2026-12-03

All 84 handwritten WhimTex record field tables now come from Transfer. Factories
retain their frozen defaults, numeric converters retain their wire kinds, and
each record keeps its existing version and forward-reader policy. RecordSchema
remains cached runtime metadata; the explicit API stays available. External
adapters prepare after construction. Attribute records can declare version-choice
and after-read hooks on their owner. Generic registration and root IO no longer
require a separate schema argument. A cold document initialization cycle was
resolved by isolating recursive layer item delegates from registry initialization.

Preparation does not allocate IO frame arrays or cross-version maps for a single
layout. Names, aliases, versions and dependencies still receive early validation.
The preparation body runs on factory-owned instances and must be side-effect-free.

Unity 6000.7.0a6, Mono, Release modules via public AssemblyBuilder. Before is the
manual named schema at d091cef7; after is the automatic contract with an equivalent
direct factory. Fixture: float, int and Vector4, identical binary/JSON values.
Twelve fresh modules per revision give three cold samples for each direction,
with timings and GC.Alloc captured separately. Cold means first use of a fresh
module in an already running Editor; compilation/loading/reflection invocation
are outside the timers. JIT and preparation are inside. Three samples and shared
Editor/host activity limit precision; these are not cold-process guarantees.

| Measurement | Before write | After write | Before read | After read |
| --- | ---: | ---: | ---: | ---: |
| First preparation | 2.089 ms | 8.432 ms | 2.000 ms | 6.968 ms |
| Preparation + session + first IO | 11.579 ms | 15.991 ms | 10.773 ms | 13.477 ms |
| Reused-session IO | 2.114 us | 2.166 us | 2.326 us | 2.430 us |
| Managed bytes through first IO | 25,193 | 29,183 | 25,457 | 29,507 |
| Managed bytes per warm operation | 0 | 0 | 48 | 48 |

The warm comparison uses 360 alternating batches, 10,000 operations each, including
a third control with the default generic factory; 60 samples per path/direction.
With direct factories, the median differences are +2.5% write and +4.4% read.
The initial +25% read result confounded automatic preparation with a different
factory: generic new T() emits Activator.CreateInstance<T>() in this Editor.
The final generic-factory control reads in 2.830 us (+21.6% over manual), while
WhimTex records use direct factories. No repeated schema preparation occurs in IO.

Automatic discovery costs more on the first call than constructing a handwritten
table. Removing preparation frame arrays and one-layout maps reduced its managed
allocations from 9,708 to 6,860 bytes (123 to 111 events); it did not eliminate the
one-time discovery/JIT cost. GC.Alloc measures event counts. Byte totals use the
GC Allocated In Frame counter, calibrated against a 1 MiB managed allocation;
GC.Alloc sample.Value is a marker duration, not a byte count.

Three frozen production documents compare owners/settings/comments, raster
resources and Shader Graph. Warm full-model timings include restoration and
resource work, not just serializer IO; they were taken in separate before/after
series and should not be read as isolated causal speedups:

| Fixture | Write before / after | Read before / after | Write bytes before / after | Read bytes before / after |
| --- | ---: | ---: | ---: | ---: |
| Owners | 2.66 / 2.49 ms | 7.60 / 5.72 ms | 293,976 / 293,976 | 836,081 / 836,081 |
| Raster | 6.87 / 4.69 ms | 69.11 / 61.79 ms | 91,304 / 91,304 | 2,249,596 / 2,249,596 |
| Graph | 7.97 / 10.68 ms | 29.67 / 32.94 ms | 706,348 / 706,348 | 4,475,010 / 4,474,458 |

Evidence: Temp/WhimTex/AutomaticSchemas/final-auto-summary.json and
final-auto-warm-balanced.json; documents-before-allocations.json and
documents-after-allocations.json. Do not use the earlier documents-before.json
field named bytes, which summed marker durations. Frozen records, JSON and raw
resource blocks matched exactly (32 assertions); the original SHA256 manifest
was preserved. The final preparation-only allocation change does not alter the
warm document path.

Final validation: production compilation; streaming-layouts 39 scenarios / 5,130
assertions; nine document cases / 179 assertions including Undo/Redo, copy,
save/reopen, resources and collections over 65,536; standalone 41 / 5,128 including
three examples. Runner unit tests: 3,455 checks. The four new API cases cover
factories, aliases, converters, immutable adapters, private/inherited/struct hooks,
version selection, unknown fields and invalid declarations before IO.

## Required Field names and direct typed Transfer — 2026-12-03

All public Field calls now require the persistent JSON name as their second
argument. The unnamed overloads are intentionally removed; this is a source API
change requested by the user. Explicit schemas, record versions, WTRW 2 bytes and
JSON keys remain unchanged. Manual collection callbacks use scoped Item.

Built-in fields call their existing typed handler directly. Their preparation
records keys without automatic handler discovery or dependency collection;
built-in values have no record dependencies. Generic fields retain early type
validation. Current field names/layouts are reused, and explicit JSON/polymorphic
handlers have per-T caches. No runtime code generation or generic specialization
matrix was introduced. Registered overrides still apply.

Unity 6000.7.0a6, Mono. Before = WhimTex 25ec6549; after = this change.
Fixture: float, int, Vector4, identical frozen binary payload and JSON output.
48 fresh optimized assemblies via public AssemblyBuilder: three samples per
revision/API/direction, separately with GC.Alloc disabled and enabled. Cold means
first module use in an already running Editor, not an Editor/process cold start.
No preparation or IO of each fresh module precedes its measured phases.
Cold times include JIT and have only three samples; background Editor activity
and other host activity are not isolated, so treat small differences cautiously.

Warm control: 24 independently loaded modules, 20 shuffled rounds each, 10,000
operations per batch (480 samples), GC.Alloc disabled. Values below are medians.
This compares the same prepared, named Transfer path before and after.

| Measurement | Before write | After write | Before read | After read |
| --- | ---: | ---: | ---: | ---: |
| First contract preparation | 8.934 ms | 6.571 ms | 9.051 ms | 7.125 ms |
| Preparation + session + first IO | 14.386 ms | 12.101 ms | 15.172 ms | 14.416 ms |
| Reused-session IO | 1.963 µs | 1.946 µs | 2.400 µs | 2.301 µs |
| GC.Alloc events through first IO | 701 | 188 | 705 | 198 |
| GC.Alloc events / 10,000 warm IO | 0 | 0 | 10000 | 10000 |

The warm write difference is noise-sized; the read improvement is about 4%.
The earlier 19–32% gap is not eliminated. In this run the old explicit-schema,
unnamed baseline takes 1.641/1.837 µs (write/read), and the new explicit-schema,
named path takes 1.729/1.997 µs. Comparing the two current named APIs, prepared
Transfer still costs about 13%/15% more than the explicit schema. Record/version
declarations and per-field name checks are retained. Do not compare percentages
from different APIs as though they were the same benchmark.

GC numbers are current-thread allocation event counts, not bytes. Warm writing
allocates zero objects; reading creates one result class per operation. Cold
events drop from 701/705 to 188/198 because built-in preparation no longer creates
the automatic handler/reflection machinery. These savings depend on field types;
arbitrary generic records or collections still need their handlers prepared.

An intermediate candidate and a private branch-order probe were measured under
Temp/WhimTex/NamedFields. The probe was slower and was not adopted. The final
numbers above come only from Temp/WhimTex/NamedFieldsFinal; they do not mix
intermediate implementations. Each binary result matched the pre-change oracle.

Validation: module streaming-layouts 35 scenarios / 4937 assertions; seven
document scenarios / 164 assertions (current typed owners, TIFF save/reopen,
copy, Undo/Redo, unknown fields/resources and shader texture assets); separate
WhimSerialize 37 scenarios / 4935 assertions, including three examples.
Runner contracts: 3439 assertions; catalog indexes are current. One document
run was stopped by the runner when README changed and was repeated successfully
on a fixed snapshot. No user documents or project assets were retained by tests.

Evidence outside source control: Temp/WhimTex/test-runs/named-fields-layouts-final.json,
named-fields-documents-complete.json; Temp/WhimSerialize/verification-result.json;
Temp/WhimTex/NamedFieldsFinal/{bench-jobs.json,named-*.json,warm-all.json,summary.json}.
The standalone copy is synchronized; its source-snapshot manifest records the
source revision and the exported file hashes.


## Transfer-defined contracts and stable enums — 2026-12-03

Contracts can now be declared in Transfer (Record/DefineVersion/named Field),
prepared once on factory-owned instances and cached. Existing explicit schemas
remain supported. Version selection uses the live instance before its header is
written; no second full data traversal is added. Strict one-number version
declarations and stable enum mappings are opt-in. Mapped enums use existing
UInt64 wire values and stable JSON keys/IDs; previously numeric enum contracts
need an owner migration if this changes their stored representation.

### Functional verification

Unity 6000.7.0a6: all **35 streaming-layouts scenarios / 4,873 assertions** pass.
The new transfer/enum cases contribute 164 assertions. Six integration scenarios
pass 136 assertions: current records and TIFF reopen, copy, Undo/Redo, unknown
fields/resources/graph nodes and texture assets. AssetStorageRecord uses the new
manual declaration as the production trial; no bulk owner conversion was made.
Separate WhimSerialize verification passes **37 scenarios / 4,871 assertions**,
including three documentation examples. This does not test NUnit discovery or
Player/IL2CPP. All document fixtures are temporary and owned by these tests.

Reflection comparison retains all 298 previous public type/member signatures
(39 additions). Exact Binary and JSON of the benchmark value match in all 60
fresh modules. Existing wire oracles, corruption/limit checks, layout registration,
adapters, concurrency, migrations and unknown-field regressions pass. WTRW 2 and
its MinimumReader header slot are unchanged; the new strict API fills that slot
from the chosen version. Legacy two-number overloads keep their prior behavior.

Receipts: `Temp/WhimTex/test-runs/transfer-layouts-final.json`,
`transfer-documents.json`, `Temp/WhimSerialize/transfer-verification-result.json`.
Module review fingerprint: `b241cac826c3d0d8b8c0131c90ad0c1c804695bb1c47f9b5f370611d6f882b83`.

### Method and limits

Before: the source snapshot at b82b26f16863f9b620b1cc7a9d528a555738fe03.
After: the uncommitted implementation described above. Public Unity AssemblyBuilder
builds independent Release modules; JIT optimization metadata is checked.
The editor process is already running: these are **cold modules, not cold Editor
launches**. No serializer preparation or IO precedes the first measured operation.
Read-first modules consume a fixed baseline byte specimen without a preliminary
write. The fixture contains float, int and Vector4 in one class record.

There are three fresh modules per revision/path/read-or-write/counter setting:
60 in total. Pair order reverses in the middle repeat. Preparation, registry/session
construction and first IO are measured separately; total is summed per sample
before taking its median. Input creation, Pipeline, compilation, assembly load and
disk IO are excluded. GC.Alloc is measured separately on the current thread and
counts allocation **events**, not bytes. Each module then performs 10,000 repeated
operations; a further 120 samples alternate warmed variants in both orders.

This adds functionality; it is not a general speedup. Three cold samples have
noticeable scheduling/JIT variation. Use the ranges and separate counter timings,
not just the fastest sample. No whole-document throughput claim follows from this
small fixture. The initial exploratory series used 1,000 warm operations and an
earlier Next/Stage implementation; it is excluded from the final tables below.

### Cold timings, GC.Alloc disabled

Milliseconds; medians. Read and write each start from a separate fresh module.

| Revision/path | First IO | Prepare | Construct | First operation | Total | Total samples |
| --- | --- | ---: | ---: | ---: | ---: | --- |
| before / manual | write | 2.060 | 2.512 | 4.108 | 8.184 | 8.184, 9.857, 7.763 |
| after / manual | write | 1.804 | 2.775 | 4.242 | 8.821 | 12.359, 7.969, 8.821 |
| before / attributes | write | 11.133 | 2.039 | 4.612 | 17.493 | 21.568, 14.668, 17.493 |
| after / attributes | write | 9.881 | 1.784 | 3.731 | 15.396 | 24.087, 15.396, 14.492 |
| after / defined | write | 11.107 | 1.635 | 3.658 | 18.059 | 19.107, 14.325, 18.059 |
| before / manual | read | 2.058 | 2.844 | 4.572 | 9.745 | 11.189, 9.745, 8.776 |
| after / manual | read | 2.427 | 3.040 | 6.134 | 11.845 | 12.410, 11.845, 9.084 |
| before / attributes | read | 11.863 | 3.275 | 4.943 | 21.749 | 21.909, 19.603, 21.749 |
| after / attributes | read | 12.213 | 2.606 | 4.373 | 19.192 | 23.627, 15.663, 19.192 |
| after / defined | read | 9.186 | 1.789 | 4.571 | 16.151 | 16.151, 14.456, 19.244 |

`manual` is the original explicit RecordSchema path; `attributes` is the original
attribute path; `defined` is the new prepared Transfer path. Preparing a defined
contract is materially more expensive than constructing an explicit schema.
Its allocation count is substantially lower than attribute preparation; cold
latency is not consistently faster in this series.

### GC.Alloc enabled

| Revision/path | First IO | Prepare events | Total events | Total ms | Warm events / 10,000 operations |
| --- | --- | ---: | ---: | ---: | ---: |
| before / manual | write | 39 | 123 | 10.149 | 0 |
| after / manual | write | 39 | 124 | 11.173 | 0 |
| before / attributes | write | 1199 | 1283 | 21.321 | 0 |
| after / attributes | write | 1226 | 1311 | 19.700 | 0 |
| after / defined | write | 620 | 701 | 12.918 | 0 |
| before / manual | read | 39 | 134 | 8.105 | 10000 |
| after / manual | read | 39 | 134 | 9.381 | 10000 |
| before / attributes | read | 1199 | 1294 | 18.399 | 10000 |
| after / attributes | read | 1226 | 1321 | 18.085 | 10000 |
| after / defined | read | 620 | 705 | 16.250 | 10000 |

Repeated binary writes allocate no managed objects in this fixture. Each read
allocates its new result class; none of the paths adds another warm allocation.
These counts do not assert allocation-free composite Flags JSON output, which
constructs a combined key string. Mapped enum numeric hot paths are covered by
functional collection checks; they are not a separate throughput benchmark here.

### Warm control

The first 60-module series suggested slower explicit writes. A balanced control
reuses the final modules, alternates forward/reverse order, and measures twelve
10,000-operation samples per variant without GC.Alloc. That repeat does not
confirm the initial explicit-write slowdown. Some other medians differ modestly
within overlapping ranges; this does not establish equivalence for every workload.
The new named-field path pays runtime contract/name and handler dispatch checks.

Microseconds per operation:

| Revision/path | Operation | Median | Min–max |
| --- | --- | ---: | ---: |
| before / manual | write | 1.685 | 1.510–2.504 |
| after / manual | write | 1.669 | 1.561–2.770 |
| before / attributes | write | 1.621 | 1.520–2.385 |
| after / attributes | write | 1.774 | 1.517–2.538 |
| after / defined | write | 1.994 | 1.811–2.967 |
| before / manual | read | 1.739 | 1.638–2.689 |
| after / manual | read | 1.823 | 1.704–2.082 |
| before / attributes | read | 1.791 | 1.698–3.077 |
| after / attributes | read | 1.776 | 1.720–3.527 |
| after / defined | read | 2.401 | 2.244–3.942 |

Raw evidence and diagnostic source are under `Temp/WhimTex/TransferContracts`:
`final-bench.json`, `warm-control.json`, `BenchFixture.cs.txt`, `SingleBench.cs`,
`WarmBench.cs` and `api-removed.txt` (empty). Baseline sources are in `before`.
The generated namespace copies are disposable measurement fixtures, not a
production code-generation dependency. No user assets or editor settings changed.

## Collection delegate layer — 2026-12-01

`StorageValueTransfer.CollectionValue` previously wrapped a collection-transfer
delegate in another delegate/closure for the live override check. Each of the
nine existing collection factories now puts that check and the Items call in
one closure. There are no per-element-type implementations, generated production
sources, API changes or wire-format changes. Overrides are still looked up at
transfer time, so registration, replacement and removal after caching remain
visible. Explicit Items and non-default element encodings bypass collection-level
overrides as before. Item adapters and all underlying validation stay in place.

### Method

Before is the captured source snapshot at
`cd61d6035e4af413bbe9c3daf2fffef9030e1e56`; after differs only in
`StorageValueTransfer.cs`. The ordinary Editor compilation completed without
errors. Paired measurements use public Editor AssemblyBuilder and fresh Release
copies of all 26 module sources, with JIT optimization metadata verified. Unity
6000.7.0a6 / Mono; Editor global optimization is Debug. Module bodies have no
inserted timing scopes. CLI, compilation, assembly load and disk IO are outside
timed intervals. The construction phase includes creating the input record and
MemoryStream, registering/sealing the registry and creating the serializer.
Read timings include the same small result checks in both versions.
This measures cold module preparation and
IO in an already-running Editor, not Editor startup or a WhimTex document save.

Two workloads use the same float/int/ulong, List<Vector4> and
Dictionary<string,List<int>> values: an attributed record and a manual record
calling explicit Items. Each has eight groups of four fresh modules:
before/off, after/off, before/GC.Alloc, after/GC.Alloc; order is balanced.
Four groups write first and four read frozen input without a previous write.
All 64 module variants reproduce the retained binary exactly, restore expected
values and match JSON and public API signatures. No serializer warm-up preceded
the preparation/construction/first-IO sequence; only harness code was warmed.

GC.Alloc uses a current-thread recorder calibrated with two allocations. It is
absent from off variants. Numbers below are allocation **events, not bytes**;
the runtime did not expose usable per-event byte sizes through this recorder.
No GC collection occurred in any cold interval. One short warm-read batch in
the attributed before/on series collected; it was retained in the raw results.

### Cold results

Medians in milliseconds. Prepare/construction n=8 per variant; first write/read
n=4 independently. Totals sum prepare + construction + first IO for each sample
before taking the median, rather than adding separate phase medians.

| Attributed collections | Recorder off: before → after | Recorder on: before → after | Allocation events: before → after |
| --- | ---: | ---: | ---: |
| Prepare contract | 87.854 → 87.210 | 90.487 → 88.038 | 1,613 → 1,604 |
| Construct fixture, registry and serializer | 21.130 → 20.506 | 21.397 → 21.402 | 64 → 64 |
| First write alone | 143.269 → 122.428 | 143.869 → 126.285 | 84 → 84 |
| First read alone | 136.413 → 116.944 | 141.993 → 116.775 | 106 → 106 |
| Total through first write | 255.137 → 229.726 | 257.014 → 243.178 | 1,761 → 1,752 |
| Total through first read | 244.360 → 227.389 | 252.316 → 224.354 | 1,783 → 1,774 |

Recorder-off totals improve by 10.0% for write and 6.9% for read. After wins all
four paired totals in each direction, both with and without the recorder.
This is primarily a reduction in first IO cost; the small preparation-time
difference does not establish a separate speedup. Attributed total-write ranges
without the recorder are 241.454–269.012 before and 225.262–253.968 after;
total-read ranges are 241.167–252.443 and 218.584–243.210. The before/on write
outlier of 352.078 ms is retained; no sample was dropped.

| Manual explicit Items | Recorder off: before → after | Recorder on: before → after | Allocation events: before → after |
| --- | ---: | ---: | ---: |
| Prepare manual schema | 20.059 → 20.592 | 20.233 → 20.157 | 42 → 42 |
| Construct fixture, registry and serializer | 20.497 → 21.583 | 21.272 → 21.009 | 67 → 67 |
| First write alone | 162.469 → 142.146 | 161.707 → 143.032 | 646 → 639 |
| First read alone | 161.915 → 146.686 | 162.894 → 143.320 | 668 → 661 |
| Total through first write | 202.453 → 183.487 | 206.496 → 184.044 | 755 → 748 |
| Total through first read | 203.034 → 190.768 | 202.901 → 184.498 | 777 → 770 |

Explicit Items totals improve by 9.4%/6.0% without the recorder, also winning all
four pairs in each direction. Its handler discovery happens during first IO,
not manual schema preparation. This record also contains a nested List handler;
the result is not a measurement of an isolated primitive-array Items call.

### Repeated IO and verification

Short 1,000-operation batches were noisy, so a separate control used two fresh
before/after pairs per workload, warmed them, then alternated 12 groups of
10,000-operation batches without GC.Alloc. All samples are retained. Medians in
microseconds per operation (24 batches per cell):

| Workload | Write before → after | Read before → after |
| --- | ---: | ---: |
| Attributed collections | 5.961 → 5.926 | 7.004 → 7.502 |
| Explicit Items | 5.749 → 5.567 | 8.179 → 7.174 |

Warm speed is not a demonstrated benefit of this change. Attributed reads are
slower by the aggregate median in this control; ranges overlap substantially
(6.235–10.886 before, 6.381–12.433 after), and after wins only 10/24 read pairs.
The median paired difference is +0.165 microseconds; excluding pairs containing
GC leaves that difference unchanged. Explicit Items reads trend the other way.
These results do not support promising a universal warm speedup or zero warm
regression. Allocation counts are unchanged: zero objects per warm write and
ten per restored collection record in both versions.

The `streaming-layouts` profile passes all **33 scenarios / 4,709 assertions**.
The new 160-assertion case covers all nine collection shapes, exactly-once cached
overrides, replacement/removal and explicit Items/JSON/polymorphic bypass rules.
Existing checks cover malformed/truncated input, limits, native ownership,
indexed errors, migration, unknown fields, binary oracles and concurrency.
No Unity assets or user documents were changed.

Raw before snapshot/hashes, paired source preparation, 16 cold TSVs, two warm
TSVs, Release metadata and aggregate JSON are in
`Temp/WhimTex/CollectionLayer/`. Test receipt:
`Temp/WhimTex/test-runs/collection-layer-layouts.json`.

## Cold-call attribution, GC.Alloc on/off — 2026-12-01

Diagnostic-only follow-up on `cd61d6035e4af413bbe9c3daf2fffef9030e1e56`.
Production sources, public API, binary/JSON format and architecture were not
modified. Source generation and manually expanded generic implementations were
not introduced. All instrumented copies and raw results are under project
`Temp/WhimTex`; no user document or Unity asset was modified.

### Method and limits

Unity 6000.7.0a6 / Mono, public Editor AssemblyBuilder, fresh Release assemblies
with checked `IsJITOptimizerDisabled == false`. Editor global optimization is
Debug; module IL optimization metadata is Release. Compilation, assembly loading,
CLI overhead and disk IO are excluded. The Editor and framework are already
running: these are cold serializer-module measurements, **not** a fresh Editor
process or complete WhimTex document-save benchmark.

Three workloads, eight independent groups each, four fresh module copies/group:
pristine without/with GC.Alloc, instrumented without/with GC.Alloc. Order is
balanced. Half write first; half read retained input bytes without a prior write.
Only benchmark infrastructure is warmed before measurement. Warm IO follows
all cold measurements. The scalar record has float/int/ulong fields. The
collection record adds two Vector4s and a Dictionary<string,List<int>> containing
one three-item list and one null value. The manual control has the same three
scalar fields and a hand-written Transfer/schema. Production WhimTex records use
manual Transfer, so attributed preparation must not be presented as their cost.

GC.Alloc uses a current-thread ProfilerRecorder, calibrated with two allocations,
and reports **events, not bytes**. It is absent during the corresponding off
variant. Profiler.enabled is false throughout the main suite. GC collection
counts remain unchanged in every timed interval, including warm IO.

### Pristine module results

Medians, milliseconds. Preparation/construction n=8; independent first-write
and first-read n=4 each. Totals are summed per sample before taking the median.

| Workload / phase | GC.Alloc off | GC.Alloc on | Allocation events (on) |
| --- | ---: | ---: | ---: |
| Attributed scalars: preparation | 65.8395 | 64.6210 | 1,208 |
| Attributed scalars: construction | 20.5583 | 20.3262 | 56 |
| Attributed scalars: first write | 38.3192 | 40.0028 | 31 |
| Attributed scalars: first read | 38.4890 | 39.1266 | 42 |
| Attributed scalars: total through first write | 124.2642 | 125.2044 | 1,295 |
| Attributed scalars: total through first read | 125.4431 | 124.2982 | 1,306 |
| Nested collections: preparation | 89.7974 | 90.3252 | 1,613 |
| Nested collections: construction | 20.7521 | 20.1262 | 64 |
| Nested collections: first write | 146.1472 | 149.3910 | 84 |
| Nested collections: first read | 133.1684 | 132.5003 | 106 |
| Nested collections: total through first write | 266.2990 | 271.9293 | 1,761 |
| Nested collections: total through first read | 237.3233 | 239.3443 | 1,783 |
| Manual scalars: preparation | 19.1341 | 19.2425 | 40 |
| Manual scalars: construction | 20.6470 | 20.6554 | 58 |
| Manual scalars: first write | 38.6420 | 38.3461 | 31 |
| Manual scalars: first read | 38.5413 | 38.4303 | 42 |
| Manual scalars: total through first write | 78.6410 | 78.0876 | 129 |
| Manual scalars: total through first read | 77.6337 | 78.8252 | 140 |

Ranges overlap; the sign of the on/off difference changes across phases. These
samples do not establish a precise recorder overhead percentage. They do show
that disabling this recorder does not remove the large cold delay. Warm pristine
scalar write/read medians are approximately 1.56/1.80 microseconds without the
recorder; collection write/read are 5.18/6.40 microseconds. Warm writes allocate
zero managed objects; reads allocate one object for scalars, ten for collections.

### Where time goes

Stopwatch scopes were inserted only into temporary copies. Scopes include the
first-entry cost of called methods but cannot include their own method's JIT
before entry. Nested durations are not additive. Instrumentation changes the
compiled code: use these as approximate attribution, not exact percentages of
the pristine totals. In particular, instrumented collection write totals are
about 246 ms versus 266 ms pristine in this suite; detailed timings must not be
reported as an optimization of production.

No-GC scope medians:

| Scope | Scalars, ms | Collections, ms |
| --- | ---: | ---: |
| Field reflection + field validation | 1.70 | 1.70 |
| Layout creation + layout validation | 1.27 | 1.28 |
| Transfer expression tree, excluding nested handler preparation | 1.65 | 3.14 |
| Transfer Expression.Compile | 1.04 | 1.20 |
| Factory Expression.Compile | 0.40 | 0.39 |
| Handler reflection/binding | — | 0.50 |
| Handler factories, excluding nested factory scopes | — | 18.54 |
| Registry construction/registration/sealing | 18.86 | 19.25 |
| StorageSerializer constructor itself | 0.80 | 0.89 |
| First write: consumer Transfer, including first-entry costs | 1.62 | 99.04 |
| First read: consumer Transfer, including first-entry costs | 1.01 | 95.80 |

Expression building/compilation creates many managed objects (scalar transfer
tree 749 events, Compile 162; factory tree 43, Compile 69 in the counted trace),
but it is not the dominant wall-time component. Moving validation to first IO
would weaken early errors without solving the large delays.

### Separate runtime-entry diagnostic

The public Mono.JIT recorder is discoverable but returned no samples in this
synchronous harness, even in a separate trial with Profiler.enabled temporarily
enabled and restored in finally. No JIT duration is inferred from those zeros.
Those two profiler trials are excluded from the main numbers.

Instead, a separate set of fresh copies measures
`MethodHandle.GetFunctionPointer()` on closed methods before invoking them.
Pointers are never called or persisted. Reflection/binding is timed separately
from the pointer request. This isolates runtime preparation of the entry point
(JIT and associated runtime work); it does not distinguish every native loader,
generic-instantiation and JIT component. This is **not a warm-up optimization**:
its time must remain in the full first-use budget.

Four additional groups/workload, two write-first and two read-first, with both
pristine and instrumented controls. Scalar pointer-request medians:

| Closed method | Runtime entry preparation, ms |
| --- | ---: |
| AttributedStorage.Schema<T> | 18.76 |
| StorageRegistry.Register<T> | 17.91 |
| StorageSerializer.WriteBinary<T> | 17.78 |
| ReadWriter.WriteRecord<T> | 17.84 |
| StorageSerializer.ReadBinary<T> | 18.06 |
| ReadWriter.ReadRecord<T> | 18.05 |

In the pristine entry diagnostic, write-body time changes from 37.85 to 3.93 ms
and read-body time from 38.86 to 3.64 ms after separately paying for those entry
points. The cost is moved into preparation, not eliminated. The original
Schema<T> is only 11 IL bytes and Register<T> 26: a large generic body alone is
not an adequate explanation, and simply shortening those wrappers is not a
demonstrated remedy.

Collection diagnostics additionally prepare the actual handler delegates and
delegates captured by their closures. The first CollectionValue wrapper costs
about 18–23 ms; subsequent reference-type instantiations of that wrapper are
about 0.003–0.005 ms. The DictionaryTransfer closure costs about 19.45 ms. Simple
ListTransfer closures and primitive Field delegates cost tenths of a millisecond.
Preparing these and the root entry points reduces the *remaining* pristine IO
body from about 152 to 72–74 ms; their separate preparation still has to be paid.

A standalone tiny Release control, with no serializer, measures generic method
entry, interface-constrained generic entry and a generic constructor at
0.025–0.082 ms. Thus these measurements do not justify declaring all generics
inherently slow or expanding every type by hand.

### Next experiments, not implemented

1. Remove redundant collection delegate/closure layers while retaining one
   implementation per collection shape, the existing generic API, adapter
   override semantics and null/limit checks. CollectionValue wrapping another
   transfer is the most concrete local candidate. Validate both cold total and
   warm throughput; removing a layer is not proof that all its current runtime
   preparation disappears.
2. Inspect the runtime dependency chain reached by RecordSchema<T>, its typed
   handler interface and the root IO entry points. Test selective inlining
   boundaries/cold-branch separation rather than blanket AggressiveInlining.
   Preserve one generic implementation and shared non-generic mechanics; no
   per-type copies. The exact causal native cost and attainable gain remain
   unproven, so a radical speedup is not promised.
3. Reduce expression-construction and reflected-binding allocations only after
   these larger costs. In these small records, the measured Compile calls total
   about 1.4–1.6 ms; replacing them alone cannot recover tens of milliseconds.
   Existing early validation and unknown-field/migration behavior must remain.

All 96 main variants and 32 entry-diagnostic variants restore expected values
and reproduce retained binary bytes exactly. Additional profiler/control trials
are kept separate. No general regression suite was rerun because production
code did not change. Raw evidence: `cold-breakdown-*.tsv`, `cold-breakdown-*.json`,
`ColdEntry/`, `ColdJit/`, `ColdMicro.*.dll.txt`, source hashes and preparation
scripts in `Temp/WhimTex`.

## Lazy value metadata and buffers — 2026-12-01

Built-in support checks no longer build 32 handler objects and a dictionary.
Metadata/delegates are created only for requested types. Non-built-in handlers
use a private concrete append-only cache keyed by Type, encoding and Field/Items
mode, replacing ConcurrentDictionary/Lazy entries. Completed reads do not lock;
construction is serialized, distinct nested keys are allowed, same-key recursion
is rejected, and failures retain their original exception. Generic typed slots
remain. User registration maps are created after successful binary/JSON probes.
The binary auxiliary text buffer is lazy; contiguous type IDs are compared or
strictly decoded directly from the primary buffer. API, WTRW 2, JSON and early
validation are unchanged.

Baseline `85ceb82260d422496538932a54176b77b9b296cf` was captured before edits in
`Temp/WhimTex/value-startup-before.json`. Only StorageValueTransfer.cs, Storage.cs
and BinaryStorageWire.cs differ in the paired module sources. Eight fresh pairs
exercise a three-scalar attributed class; another eight exercise the same class
plus List<Vector4> and Dictionary<string,List<int>>. Four control pairs additionally
start with an explicit custom Float4 adapter registration, including its mandatory
binary/JSON probes. Candidate and baseline run first equally often.

Public Unity AssemblyBuilder creates fresh Release module assemblies with checked
optimization metadata and a Debug harness. Unity 6000.7.0a6 Editor/Mono is already
running: serializer module statics/JIT are fresh, framework/Editor code is shared.
There is no serializer warm-up before preparation or first IO. Half of the pairs
write first; half read baseline bytes with no prior write. Construction is measured
separately. Registration control pairs perform no artificial warm-up, but their
mandatory probes naturally execute IO before the first public operation.
Compilation/loading, CLI overhead and disk throughput are excluded.

Medians in ms; totals are summed within each sample before taking the median:

| Workload / phase | Fresh pairs | Before | After | Change |
| --- | ---: | ---: | ---: | ---: |
| Scalars: first preparation | 8 | 68.0527 | 68.3187 | +0.39% |
| Scalars: construction | 8 | 21.6129 | 20.7375 | -4.05% |
| Scalars: first write | 4 | 40.6818 | 39.6870 | -2.45% |
| Scalars: independent first read | 4 | 42.4997 | 42.2814 | -0.51% |
| Scalars: total through first write | 4 | 135.5686 | 132.1486 | -2.52% |
| Scalars: total through first read | 4 | 131.2780 | 131.7789 | +0.38% |
| Nested collections: first preparation | 8 | 91.9857 | 89.5148 | -2.69% |
| Nested collections: construction | 8 | 20.6501 | 20.5219 | -0.62% |
| Nested collections: first write | 4 | 134.9623 | 132.1332 | -2.10% |
| Nested collections: independent first read | 4 | 143.6974 | 142.7625 | -0.65% |
| Nested collections: total through first write | 4 | 240.8293 | 247.7677 | +2.88% |
| Nested collections: total through first read | 4 | 256.9620 | 254.4914 | -0.96% |

**No consistent cold-start speedup is established.** Scalar preparation improves
in 5/8 pairs, scalar totals in 3/4 write-first and 2/4 read-first pairs. Collection
preparation improves in 5/8 pairs; both collection totals improve in 2/4 pairs.
Ranges overlap. The collection write-first total median is worse by 2.88%; its
candidate preparation in pair 1 takes 118.2058 ms versus 85.2249 ms baseline.
This sample is retained, not discarded. Reduced work and allocations should not
be presented as a demonstrated reduction in first-call latency.

Calibrated current-thread GC.Alloc **event counts**, not byte sizes:

| Workload / phase | Before | After |
| --- | ---: | ---: |
| Scalars: preparation | 1294 | 1210 |
| Scalars: construction | 76 | 75 |
| Scalars: first write | 34 | 31 |
| Scalars: independent first read | 46 | 42 |
| Scalars: total through first write | 1404 | 1316 |
| Scalars: total through first read | 1416 | 1327 |
| Nested collections: preparation | 1705 | 1615 |
| Nested collections: construction | 84 | 83 |
| Nested collections: first write | 87 | 84 |
| Nested collections: independent first read | 110 | 106 |
| Nested collections: total through first write | 1876 | 1782 |
| Nested collections: total through first read | 1899 | 1804 |

First-use framework differences are retained in raw data but not credited to the
optimization: scalar baseline pair 0 has 1,458 preparation and 80 construction
events; its later fresh pairs have 1,294 / 76. The first collection baseline has
1,717 preparation events, later ones 1,705. All candidate scalar preparations
have 1,210 events and collection preparations 1,615. The Editor's GC.Alloc samples
do not provide usable per-thread byte sizes, so no total byte savings are claimed.
The auxiliary buffer's 1,024-byte payload is no longer allocated by an ordinary
binary session that does not need it.

The registration control includes the work deferred to real registration:
registration median 70.9906 → 67.3882 ms, events 1,851 → 1,759. Subsequent preparation
has 1,297 → 1,304 events (some work moves to that stage); complete totals still
decrease from 3,201 → 3,115 events through first write and 3,202 → 3,116 through
first read. Including registration, time is 139.2725 → 136.6428 ms through write
(1/2 pairs faster) and 142.7005 → 138.4712 ms through read (2/2). Four control
pairs do not establish a general registration speedup. No probe/check was removed.

Warm measurements follow the cold measurements, never precede them. Each main
workload has 72 alternating warm pairs. Cached lookup and writes retain zero
managed allocations. Scalar reads allocate one returned instance; collection
reads allocate ten objects per result, unchanged. Scalar read median improves
22.3227 → 20.3544 ms per 10,000 reads (53/72 pairs faster); collection reads
7.2072 → 7.0530 ms per 1,000 (46/72). Other warm medians differ by less than 2%.
All 20 pairs verify identical exported API signatures, exact binary/JSON and
restored values. Source manifests match final production C#.

Unity production compilation passes. The streaming-layouts profile passes
**32 scenarios / 4,549 assertions**: 182 new handler-cache assertions cover
collisions, growth, six modes, nested preparation with resize, concurrent first
construction and existing reads, cached failures and same-key recursion. Fifteen
additional binary-header checks cover aliases, invalid UTF-8, fragmented input,
1KiB/16KiB boundaries and byte budgets. Existing early-diagnostic, migrations,
unknown-field, collection ownership, override and registration-race checks pass.
No assets, documents or project settings were changed.

Evidence under Temp/WhimTex: test-runs/value-startup-1.json,
value-startup-summary.json, value-startup-sources.json, value-collections-sources.json,
value-{startup,collections}-timing-{0..7}.txt, value-registration-timing-{0..3}.txt,
the matching paired-result files, prepare-value-startup.py,
prepare-value-registration.py, and summarize-value-startup.py.

## Single schema preparation — 2026-12-01

Attributed contracts retain one validated `RecordSchema.Definition` instead of
constructing and discarding a temporary `RecordSchema<T>`. The non-generic readonly
struct holds the stable identity, strict UTF-8 bytes and a private sorted layout
array. Default and custom schemas reuse these values; their factories, version
selectors and migration callbacks remain independent. Validation still completes
before transfer delegate compilation. Public constructors retain validation and
copy caller-owned layout arrays.

Baseline: WhimTex `895a29bf5d9447841f282d4b4194b299fad2509d`, captured before edits
in `Temp/WhimTex/schema-preparation-before.json`. The paired source manifest is
`schema-preparation-sources.json`; only AttributedStorage.cs and StorageContract.cs
differ. Eight fresh module pairs use the same three-field attributed record and
public Unity AssemblyBuilder, Release modules with checked optimization metadata,
and a Debug harness. Each implementation runs first four times. No serializer
warm-up precedes preparation or the first IO. This is Unity 6000.7.0a6 Editor/Mono
in an already running process: module statics and module JIT work are cold, shared
framework/Editor code is not reset. These are in-memory serializer measurements,
not cold Editor startup, document persistence or disk throughput.

Pairs 0–3 write first. Pairs 4–7 read first from the exact bytes saved by the
baseline in pair 0; neither module has written before its cold reader measurement.
Session/fixture construction is measured separately to expose any deferred work.
Totals below sum preparation, session/fixture construction and first IO per sample,
then take the median. Assembly compilation/loading and CLI latency are excluded.

| Operation | Fresh pairs | Before median, ms | After median, ms |
| --- | ---: | ---: | ---: |
| First schema preparation | 8 | 87.8110 | 70.8655 |
| Session/fixture construction | 8 | 20.9175 | 21.6668 |
| First binary write after preparation | 4 | 41.0048 | 41.1108 |
| First binary read after preparation, no prior write | 4 | 39.9894 | 41.4594 |
| Total through first write | 4 | 160.3357 | 133.2031 |
| Total through first read | 4 | 147.7629 | 129.4833 |

Preparation improves in **8/8 pairs**: ratio of medians **-19.30%**, median paired
change -20.96%. Ranges are 82.7938–107.6242 ms before and 65.4407–82.4266 ms after.
Total time improves in all four write-first and all four read-first pairs; ratios
of medians are -16.92% and -12.37%. The median paired changes are -12.27% and
-10.14%, respectively. IO itself is not established as faster: first-write ranges
overlap (37.4745–47.1897 / 37.9428–45.4455 ms), as do cold-read ranges
(38.4660–41.7075 / 39.3970–44.7345 ms). The reader median is slightly higher; four
pairs do not establish a regression in the unchanged transfer path.

Calibrated current-thread `GC.Alloc` event counts:

| Phase | Before | After |
| --- | ---: | ---: |
| Preparation, seven subsequent fresh pairs | 1,302 | 1,294 |
| Session/fixture, seven subsequent fresh pairs | 76 | 76 |
| Cold write | 34 | 34 |
| Independent cold read | 46 | 46 |
| Warm lookup / write | 0 | 0 |
| Warm read | 1 returned instance | 1 returned instance |

The first baseline sample has 1,466 preparation events, 80 construction events and
22 read-after-write events, versus the later baseline values 1,302 / 76 / 21. It is
included in all timing medians; the additional first-process-use events are not
credited to this optimization. All eight candidate preparations have 1,294 events.
These counts are allocations, not byte sizes: this Editor does not provide usable
per-thread byte sizes through these GC.Alloc samples. No exact byte reduction is
claimed.

After cold measurements, 72 alternating warm pairs retain zero-allocation cached
lookup and writes. Medians are 44.7128 → 44.8647 ms per million lookups,
16.7125 → 16.8653 ms per 10,000 writes and 21.7552 → 21.5345 ms per 10,000 reads.
Ranges overlap; these are not throughput improvements. Each pair verifies matching
exported API signatures, identical binary/JSON and restored values.

Production compilation passes. `streaming-layouts` passes **31 scenarios / 4,352
assertions**, including 36 new checks for early schema errors before invalid
transfer compilation, retained exception identity, unsorted versions, independent
custom callbacks, lazy default factories, strict UTF-8 identity validation and
caller-array ownership. Existing migration, unknown-field, malformed-input,
collection, concurrency and adapter tests also pass.

Evidence under `Temp/WhimTex`: `test-runs/schema-preparation-1.json`,
`schema-preparation-timing-{0..7}.txt`, `schema-preparation-paired-result-{0..7}.txt`,
`schema-preparation-summary.json`, `prepare-schema-preparation.py`,
`SchemaPreparationPairedEditorCheck.cs`, and `SchemaPreparationPairedCheck.cs`.
No assets, scenes, user documents or project settings were changed.

## Contract cache specialization — 2026-12-01

The production cache is now the private `AttributedStorage.ContractCache`, in
`AttributedStorage.ContractCache.cs`. Keys remain `Type`, values are `Contract`.
Only the table's generic parameter is removed; typed contracts, factory/error
behavior, growth and immutable acquire/release publication are unchanged. There
are no object-valued entries or casts on the table's lookup path.

The baseline is the exact generic-cache working-tree snapshot before this change,
retained with hashes in `Temp/WhimTex/contract-cache-before-snapshot.json`, rather
than the earlier ConcurrentDictionary commit. The final-source manifest is
`contract-cache-final-sources.json`. Both complete module snapshots and the same
three-field attributed fixture are compiled through public Unity AssemblyBuilder
in Release, with verified optimization metadata. The shared harness is Debug.
No project setting, asset or user document is changed.

Four fresh assembly pairs alternate preparation order (each implementation first
twice), without a serializer warm-up before preparation. Each pair then measures
nine alternating warm pairs per operation. This remains an already running Unity
6000.7.0a6 Editor/Mono, not a cold Editor process or document IO benchmark.

| Operation | Calls/sample | Generic cache median, ms | ContractCache median, ms | Median paired change | Faster pairs |
| --- | ---: | ---: | ---: | ---: | ---: |
| First schema preparation | 1 | 97.2494 | 82.6881 | -16.87% | 4/4 |
| Cached contract lookup | 1,000,000 | 44.6311 | 42.8386 | -3.35% | 23/36 |
| Binary write | 10,000 | 15.3642 | 15.1378 | -0.50% | 20/36 |
| Binary read | 10,000 | 18.3591 | 18.8739 | -0.30% | 22/36 |

Preparation ranges do not overlap: 94.6717–109.5912 ms before versus
78.2405–90.4276 ms after. The ratio of preparation medians improves by **14.97%**;
it is distinct from the median of paired percentage changes. Lookup's previous
gain is retained; the small additional improvement is less important than cold
preparation. Warm read/write ranges overlap and are not evidence of a general IO
speedup or regression. A median ratio can differ in sign from the median paired
change because samples have different baseline durations.

Calibrated current-thread `GC.Alloc` events are unchanged:

- Preparation: **1,302 → 1,302** events in every fresh sample.
- First write after preparation: 34 → 34; first read after write: 21 → 21.
- Warm cached lookup and binary write: **0 → 0** events.
- Warm binary read: one returned class instance per operation in both versions.

First write medians are 36.6859 → 37.5108 ms; first read 2.2627 → 2.1895 ms,
with overlapping ranges and mixed pair directions. First read follows first write
and is not an independently cold reader. Allocation events are not byte sizes.

All four runs verify matching exported API signatures, identical binary/JSON and
restored values. The unchanged source files also retain their before-snapshot
hashes. The production Unity compilation succeeds. The complete `streaming-layouts`
profile passes **31 scenarios / 4,316 assertions**, including the adapted 359-check
cache test: forced collisions, growth, concurrent creation, blocked writer with
non-blocking readers, failed/recursive factories, retained validation exceptions
and parallel independent serialization. The test bridge binds the private
Contract signatures only in test code; it is not used by the performance harness.

Authoritative receipt: `Temp/WhimTex/test-runs/contract-cache-final-2.json`. The first
profile attempt stopped after eight passing cases because the module README was
edited during the run; the complete second pass used fixed inputs. Measurement
evidence: `contract-cache-final-timing-{0,1,2,3}.txt`,
`contract-cache-final-paired-result-{0,1,2,3}.txt`,
`contract-cache-final-summary.json`, `prepare-contract-cache-final.py`,
`ContractCachePairedEditorCheck.cs` and `ContractCachePairedCheck.cs` under
`Temp/WhimTex`. Historical sections below describe earlier experiments, not the
current production cache.

## Attribute type cache — 2026-12-01

Only the shared `AttributedStorage` contract cache changes: an adapted
`ThreadsafeTypeKeyHashTable<Contract>` replaces `ConcurrentDictionary<Type,
Lazy<Contract>>`. Generic typed slots, factory/schema `Lazy` instances, reflection,
expression compilation and the separate value-transfer cache remain unchanged.
Readers acquire the published table/head and traverse immutable chains. A writer
constructs once under a lock; validation failures retain the original exception
in a failure-only dictionary. No binary, JSON or public API change.

Baseline is commit `1f148ece690f529b8d7adaa4a8fe0a566c7a3f57`. Both complete module
copies and identical three-field attributed fixtures were compiled with public
Unity AssemblyBuilder, `CodeOptimization.Release`. Assembly metadata confirms
optimization enabled for both. The common measurement harness is Debug; no
project setting was changed. Reflection binds the module's own private lookup
once outside measurements; no Unity internal API is used.

Final samples are runs 6, 7 and 8: fresh isolated assemblies for each run, nine
alternating before/after pairs for each warm operation. This is an already running
Unity 6000.7.0a6 Editor/Mono, **not a cold Editor process**. Preparation includes the
first call into a fresh module and schema creation, without a serializer warm-up.
First read follows first write and is not an independently cold reader.

| Operation | Iterations per sample | Before median, ms | After median, ms | Median paired change | Faster pairs |
| --- | ---: | ---: | ---: | ---: | ---: |
| Cached dynamic contract lookup | 1,000,000 | 64.0882 | 44.0626 | -31.78% | 27/27 |
| Binary write, three-field class | 10,000 | 16.6299 | 16.0495 | -0.82% | 15/27 |
| Binary read, three-field class | 10,000 | 20.0984 | 18.9336 | -3.44% | 21/27 |

The isolated lookup improves consistently. The write change is within run
variation; it is not evidence of a general serialization speedup. Read has a small
observed improvement. These are synthetic records, not document save/open timings.

Fresh-module schema preparation regresses: median **81.4250 → 96.8148 ms**;
before range 77.0032–82.6413, after 94.6701–98.3641, all three pairs slower.
First write after setup is 37.6546 → 37.9145 ms; first read 2.0796 → 2.0448 ms,
both with overlapping ranges. Diagnostic-only runs 3 and 5 locate most extra
preparation time before entering the new cache constructor/body; attribute
inspection and transfer-expression compilation remain comparable. This does not
isolate JIT cost from all runtime type-initialization costs. Moving the failure and
growth helpers out of line did not remove the first-use regression. The change is
retained as the requested cache experiment, not presented as a cold-start win.

Calibrated `GC.Alloc` events on the measurement thread:

- Initial schema preparation: **1,343 → 1,302 events** in each final run.
- First write: 34 → 34; first read: 21 → 21.
- Warm lookup and binary write: **0 → 0** events.
- Warm binary read: **1 → 1** event per operation, the returned class instance.

These are allocation event counts, not byte sizes. All pairs check identical
binary/JSON and correct restored field values. Temporary source snapshots, hashes,
driver and reports are under `Temp/WhimTex`: `type-cache-benchmark-sources.json`,
`type-cache-timing-{6,7,8}.txt`, `type-cache-paired-result-{6,7,8}.txt`,
`type-cache-paired-pipeline-{6,7,8}.json` and `type-cache-final-summary.json`.
Earlier runs 0–2 are the initial implementation; 3/5 contain instrumentation and
4 is an intermediate check. They are excluded from the final aggregate.

### First-use regression investigation — 2026-12-01

The extra cost follows the runtime's first activation of the new generic cache,
not the table's search or writer-lock work. Diagnostic timestamps in run 9 split
the new cache initialization into 18.5262 ms before constructor entry, 0.2079 ms
for the first entry-array allocation, and 0.0041 ms for the lock object. The
locked path before invoking the factory takes 0.0056 ms. Contract construction,
attribute inspection and expression compilation remain comparable to baseline.

A small independent Release assembly reproduces roughly 18–19 ms before entering
constructors involving additional generic entry types; ordinary classes and
simple generic classes take roughly 0.1–0.3 ms in the same Editor. No assembly
resolution event occurs. This localizes the issue to first-use generic runtime
preparation; it does **not** distinguish Mono's JIT time from generic metadata/type
initialization, or establish a universal cost for generic classes.

Two controls failed to solve the issue: moving entries to a non-generic class
merely moved the delay to first insertion (run 11), and adding `where TValue :
class` retained it (run 13). A third control specializes the entire unchanged
table algorithm for `Contract`: no type parameter, typed entries, no object casts,
the same lock, publication barriers, immutable chains and capacity policy. This
prototype exists **only in Temp**, not in production sources.

Three fresh-assembly trials compare all three implementations with a rotating
preparation order. Every implementation runs first once; no serializer warm-up
precedes preparation. All module copies are Release in the same running
Editor/Mono. The lookup column contains 18 samples of one million warm lookups.

| Cache | First preparation median, ms (range) | Preparation GC.Alloc events | Cached lookup median, ms |
| --- | ---: | ---: | ---: |
| Original ConcurrentDictionary + Lazy | 83.7922 (77.0897–87.2436) | 1,343 | 61.9313 |
| Current generic type-key table | 100.3044 (96.8770–125.7302) | 1,302 | 44.2799 |
| Concrete Contract-table prototype | 81.5205 (77.8100–91.1112) | 1,302 | 43.4157 |

All three current-generic preparations are slower than their baseline and concrete
controls. The concrete prototype is back within the baseline range while keeping
the lookup improvement; the small difference between the two new tables' warm
lookup medians is not a claimed speedup. All lookups allocate zero events. Each
trial verifies identical binary/JSON and restored values. These are synthetic
fresh-module tests, not cold Editor startup or document IO measurements. Full
cache concurrency/failure regressions must be rerun if the concrete prototype is
adopted; this investigation changes no production code or public API.

Evidence/reproduction in `Temp/WhimTex`: `type-cache-cold-trio-{0,1,2}.txt`,
`type-cache-cold-trio-summary.json` (source hashes and all samples),
`prepare-type-cache-cold-trio.py`, `TypeCacheColdTrio.cs`,
`TypeCacheColdTrioEditorCheck.cs`, `prototype-type-cache-specialized.py` and
`cache-ctor-fields-pipeline.json`. Earlier diagnostic runs 9–13 are controls and
are excluded from the three-way aggregate. The original timing fixture remains
available in `TypeCachePairedCheck.uninstrumented.txt`.

## Collection dispatch and contiguous components — 2026-12-01

Three changes in the existing optimized module: targeted, lazy binding of built-in
Field overloads and prewritten generic collection handlers; a binary numeric item
path without a per-element record frame; one buffer/budget check for an available
small component block or 64-bit scalar. Public API, WTRW 2 and JSON are unchanged.

The runtime no longer scans all ReadWriter methods or uses LINQ to select collection
handlers. Collection factories do not compile expressions. Reflection remains once
per requested overload/closed factory, and cached expressions remain for attributed
record bodies, enum conversions and rectangular-array accessors. Override/delegate
identity and binary encoding gate the numeric shortcut; error paths reconstruct
the full element location, including nested collection indices.

### Paired repeated calls

Test6.6, Unity 6000.7.0a6 Editor/Mono. The public Editor AssemblyBuilder compiled
the saved pre-change module and final module into isolated namespaces, both with
CodeOptimization.Release and verified optimization metadata. The shared fixture
assembly remained Debug. Each case warms 1,000 write/read pairs before nine pairs
per operation, alternating implementation and read/write order. Timings exclude
compiler, Pipeline, file IO and fixture construction. Both implementations must
produce identical binary bytes and JSON before timing.

| Case / operation | Calls per batch | Before median ms | After median ms | Median paired change | Faster pairs |
| --- | ---: | ---: | ---: | ---: | ---: |
| scalars.write | 50,000 | 98.640 | 94.747 | -3.6% | 6/9 |
| scalars.read | 50,000 | 114.047 | 106.634 | -6.0% | 7/9 |
| numbers.write | 50,000 | 122.829 | 102.515 | -16.5% | 9/9 |
| numbers.read | 50,000 | 146.668 | 138.142 | -7.3% | 9/9 |
| list4.write | 5,000 | 11.568 | 7.664 | -32.2% | 8/9 |
| list4.read | 5,000 | 15.015 | 10.390 | -28.6% | 8/9 |
| list4096.write | 128 | 134.342 | 32.956 | -74.5% | 9/9 |
| list4096.read | 128 | 148.426 | 42.544 | -68.7% | 9/9 |
| array4096.write | 128 | 142.451 | 33.039 | -77.4% | 9/9 |
| array4096.read | 128 | 174.225 | 49.568 | -74.8% | 9/9 |

`numbers` contains float, int, ulong, Color, Vector3Int and Matrix4x4. Lists contain
4 or 4,096 floats; the sequence array contains 4,096 ints. These are generic Items
sequences, not the already packed float[]/int[] Field representation. Small scalar
differences have mixed pair signs and should not be advertised as a broad gain.

The calibrated thread-local GC.Alloc recorder observed zero warm write events and
zero scalar/numeric-record read events. List reads still allocate the returned list
and its backing array (two events); array reads allocate one result array. No caller
collection reuse was introduced. Ordinary packed-array diagnostics also passed.

### First-use cost and allocations

Three full script recompilations/domain resets before and three after. The unchanged
benchmark refuses a surviving domain marker and measures manual nested records,
then a four-float list, then a two-field attributed struct. Each phase records setup,
constructor, first write and first read after writing. Later phases share earlier
initialization. This is not independent cold-reader latency or whole-document IO.

| Phase | Before median [min, max] ms | After median [min, max] ms |
| --- | ---: | ---: |
| Manual first write | 5.223 [5.095, 5.513] | 3.490 [3.300, 3.494] |
| Collection first write | 38.680 [38.214, 44.572] | 41.821 [38.193, 41.846] |
| Attributed setup | 23.686 [20.399, 29.124] | 21.915 [19.849, 27.113] |
| Sum of all measured first-use phases | 77.023 [72.905, 90.186] | 75.473 [71.957, 75.705] |

Collection first-write means were 40.489
and 40.620 ms. Ranges overlap;
there is no established first-call speedup. Manual setup/transfer also shifted even
though its path was essentially unchanged, showing the limits of separate series.

| Current-thread allocation events | Before | After |
| --- | ---: | ---: |
| Collection first write | 869 | 481 |
| Attributed setup | 698 | 991–992 |
| All first-use phases | 1792 | 1697–1698 |

Part of reflection metadata preparation now occurs when the attributed struct
requests its second value overload. The complete workload saves about 5% of
allocation events, rather than the 45% reduction of the collection phase alone.
Editor-wide byte deltas are recorded in raw reports but are not exact per-thread
allocation sizes. First read follows first write and is not claimed as cold read.

An intermediate eager table of typed delegates regressed collection first write
to 52–54 ms despite fewer allocations. It was replaced by lazy binding before
the final comparison. Its measurements are retained separately, not mixed into
the final result. No warm-up was added to production.

### Verification

The final `streaming-layouts` run passed **30 scenarios / 3,957 assertions**.
The new case contributes 587 assertions: an independent little-endian oracle,
201 buffer-edge positions, fragmented streams, exact floating-point bits, 65,537
elements, type/bool/truncation/budget/depth failures, delegate validation, cached
override replacement/removal and reuse after errors. Existing migrations,
unknown-field/adapter preservation, JSON, native ownership, concurrency and
collection contracts all passed. All nine before/after binary and JSON snapshots
from the three domain-reset series also match.

Final receipt: `Temp/WhimTex/test-runs/collection-final.json`. Paired results and
compiler metadata: `Temp/WhimTex/StreamingStorage/collection-paired.txt` and
`Temp/WhimTex/collection-paired-pipeline.json`. Cold/warm raw reports:
`Temp/WhimTex/StreamingStorage/optimize-collection-before-*` and
`optimize-collection-lazy-*`; `optimize-collection-after-*` is the rejected eager
candidate. Summary: `collection-final-summary.json`. Production source was fixed
through each series. No scenes, assets or user documents were changed.

## Per-assembly compiler optimization — 2026-11-30

Result: retain the local `src/Experimental/StreamingStorage/csc.rsp` with
`-optimize+`. The controlled paired comparison reduced warm numeric transfer time
by about 15–19%. A first-call improvement is not established. No serializer C#
implementation, public API, WTRW 2 encoding or JSON representation changed.
The main WhimTex assembly and global Editor optimization mode remain Debug.
This change was not exported to the standalone repository.

### Confirmed compilation scope

Test6.6, Unity 6000.7.0a6 Editor/Mono. The generated serializer response file adds
`-optimize+` after the Editor's default `/optimize-`; the main assembly does not.
The loaded serializer changes DebuggableAttribute from DisableOptimizations to
IgnoreSymbolStoreSequencePoints only. Its public Float32 Field method's IL changes
accordingly, and the generated DLL shrinks from 118,784 to 110,592 bytes. The main
assembly retains DisableOptimizations. These are compiler/metadata observations,
not native JIT disassembly or proof of inlining a particular method.

Sources remain editable and the generated assemblies remain in Library. Debug
symbols are retained. This local compiler option is not the global Editor Release
setting. Initial reapplication of the response file returned `up_to_date` while
the loaded metadata was still unoptimized; the final configuration therefore uses
a confirmed normal Editor compilation with CleanBuildCache and a loaded-assembly
metadata check. No external project build tool was used.

### Production assembly: before / optimized / restored control

Three domain reloads per configuration, unchanged dispatch-performance and hot-path
scenarios. The cold scenario rejects a surviving domain marker. Each warm result
below is the median of per-reload batch medians: five batches for dispatch fixtures,
seven for the mixed numeric and packed fixtures. Calibration, compilation, CLI,
file IO and JSON snapshot creation are outside timing. Cold records execute in
manual, collection, attributed order; the later fixtures share earlier initialization.
First read follows first write and is not an independently cold reader measurement.

| Metric | Before median [range], ms | Optimized median [range], ms | Restored control median [range], ms |
| --- | ---: | ---: | ---: |
| Manual first write | 4.121 [4.087, 4.532] | 5.628 [4.626, 5.827] | 5.941 [5.155, 6.597] |
| Manual first read after write | 2.178 [1.958, 2.412] | 2.834 [2.149, 2.898] | 3.563 [2.865, 3.615] |
| Manual setup + constructor + first write/read | 9.785 [9.588, 10.055] | 13.176 [10.321, 13.274] | 14.260 [12.886, 14.356] |
| Collection first write | 32.650 [31.776, 34.085] | 38.803 [34.152, 39.255] | 40.992 [38.268, 47.153] |
| Attributed schema setup | 22.983 [22.646, 23.221] | 26.785 [24.056, 31.953] | 29.357 [26.829, 57.114] |
| Sum of measured first-use phases | 68.469 [67.093, 69.057] | 78.956 [74.036, 87.647] | 91.427 [86.675, 112.371] |
| Mixed numeric writes, 50,000 | 119.968 [118.447, 128.616] | 131.615 [124.390, 137.484] | 157.915 [155.242, 163.328] |
| Mixed numeric reads, 50,000 | 165.706 [157.072, 168.897] | 164.740 [146.289, 171.415] | 216.576 [213.605, 217.418] |
| Packed 16 KiB writes, 1,000 | 1.925 [1.864, 2.007] | 2.058 [1.794, 2.218] | 2.359 [2.125, 3.097] |
| Packed 16 KiB reads, 1,000 | 4.901 [4.070, 7.677] | 29.919 [5.370, 33.491] | 5.211 [4.942, 25.548] |

The restored original also became slower. Raw between-reload timings therefore
cannot attribute the apparent slowdown to this compiler option. Packed reads are
particularly noisy and allocate an array per operation; no packed-throughput
improvement is claimed. These results do not establish a cold-start regression or
speedup and motivated a separate paired warm comparison.

### Paired warm comparison

Two copies of the same current module sources, differing only in namespace, are
compiled into separate temporary assemblies with public Unity AssemblyBuilder:
CodeOptimization.Debug and CodeOptimization.Release. A third, common Debug assembly
contains both identical fixture/loop implementations and the measuring harness.
Thus optimizing a test loop or its user Transfer method does not account for the
difference. Metadata checks require the expected optimization flags on all three
assemblies. The global Editor remains Debug. All compilations run sequentially.

Each fixture warms both implementations with 1,000 writes and reads. Nine pairs
alternate implementation and read/write order. Each side performs 50,000 complete
binary operations through reused serializers and pre-sized MemoryStreams. Scalar
records contain Bool, Int32, UInt32, Int64, UInt64, Float32 and Float64. Mixed records
contain Float32, Int32, UInt64, Color, Vector3Int and Matrix4x4. Binary bytes and JSON
text must match exactly before timing; the calibrated thread-local allocation
recorder must report zero events for every measured numeric batch.

| Operation, 50,000 transfers | Debug median, ms | Optimized median, ms | Median paired time change | Faster pairs |
| --- | ---: | ---: | ---: | ---: |
| Scalar write | 124.801 | 100.882 | -18.9% | 9/9 |
| Scalar read | 132.440 | 113.243 | -16.0% | 9/9 |
| Mixed write | 131.214 | 112.235 | -14.7% | 9/9 |
| Mixed read | 178.778 | 149.157 | -16.1% | 9/9 |

Percentages are medians of the paired ratios, not ratios of the two medians.
These are synthetic module-throughput measurements, not full document save/load,
an Editor process launch, global Release mode or a Player build. The isolated
compiler API emits a deprecation warning; it is used only by the temporary test
driver and is not introduced into production code.

### Allocation and correctness checks

All nine production-series binary/JSON snapshots match exactly. Warm numeric
operations allocate nothing on the measured thread; list reads still allocate
two managed objects and packed reads one result array per operation. Measured
first-use phases report 1,792 allocation events before, 1,791–1,792 optimized,
and 1,791–1,792 in the restored control. This does not establish an allocation
reduction. The byte counter is Editor-wide; exact thread-local byte totals are
not claimed. All serializer `.cs` hashes match their pre-experiment values.

The optimized production candidate passed all 29 streaming-layouts scenarios,
3,370 assertions. This covers binary/JSON roundtrips, invalid input, layouts,
collections, external adapters, migrations, unknown fields, registration and
concurrency. The final optimized state passed the same 29 scenarios / 3,370
assertions after its last compilation, and the loaded-assembly check confirmed
optimized storage with unchanged Debug main/global settings. Documentation source
validation (94 pages) and whitespace checks passed.

Evidence under project Temp/WhimTex: optimize-before/after/final-info.json,
optimize-before/after.rsp, optimize-source-hashes.json and optimize-paired-pipeline.json.
StreamingStorage contains optimize-before/after/control-cold/hot/wire-1..3.txt,
optimize-summary.json, optimize-paired.txt and optimize-paired-summary.json.
Scenario receipts are under test-runs, including optimize-candidate-regressions.json
and optimize-final-regressions.json. Temporary harnesses and compiler drivers stay
outside package sources and assets.

## Enum routing experiment — 2026-11-30

Result: rejected for the current Editor workload. The three runtime files were
restored byte-for-byte to their pre-experiment contents. Public API, WTRW 2,
JSON, validation, registrations and migration/extension behavior are unchanged.
No runtime change from this experiment was exported to the standalone repository.

The candidate replaced the seven virtual scalar overloads (Bool, Int32, UInt32,
Int64, UInt64, Float32, Float64) with a shared switch over a readonly StorageFormat.
The base constructor derived that enum from the actual sealed backend class,
never from file data. Each branch used the public
UnsafeUtility.As<StorageWire, BinaryStorageWire/JsonStorageWire>(ref reference)
and called a nonvirtual ScalarDirect method. Numeric payload algorithms and their
checks were unchanged. Existing calls inside a concrete backend went directly
to its implementation. The format getter also became a readonly field.

Test6.6 uses Unity 6000.7.0a6 Editor/Mono with CodeOptimization.Debug. Public
metadata reports AggressiveInlining on UnsafeUtility.As; this is not evidence
that any particular call was actually inlined. No native JIT disassembly or CPU
cache-miss counters were collected. Editor optimization settings were not changed.

### Separate reload series

Three original and three candidate runs used the unchanged dispatch-performance
and hot-path diagnostics. Every cold run followed a confirmed assembly reload;
the diagnostic rejects a surviving AppDomain marker. First-use fixtures run in
manual nested record, collection, attributed record order and therefore share
initialization. CLI, compilation, disk IO and JSON snapshots are outside timings.

| Metric | Original median [range], ms | Candidate median [range], ms |
| --- | ---: | ---: |
| Manual first write | 4.866 [3.587, 5.259] | 4.722 [3.753, 4.808] |
| Sum of measured first-use phases | 71.334 [67.669, 82.429] | 67.865 [60.233, 70.192] |
| Mixed numeric writes, 50,000 | 127.338 [112.515, 159.354] | 121.831 [111.190, 121.867] |
| Mixed numeric reads, 50,000 | 163.293 [158.143, 163.313] | 168.893 [153.286, 169.518] |

Ranges overlap and throughput varied substantially between reloads, including
the packed-array control whose payload path was unchanged. These series do not
establish a speedup. First-use allocation events were 1,792 before and 1,794–1,795
after. Repeated numeric operations remained allocation-free; packed-array reads
still allocate exactly one destination array. All three fixtures produced identical
binary bytes and JSON text before/after across all six runs.

### Paired comparison in one Editor session

To reduce between-session noise, both complete implementations were compiled into
one isolated temporary assembly with different namespaces using the public Editor
AssemblyBuilder. The original used the saved pre-experiment files; all other
module sources and benchmark fixtures were identical. Each fixture warms up with
1,000 writes and reads. Nine pairs alternate implementation order and read/write
order, measuring 50,000 full serialization operations per side. Both sides use
reused serializers, pre-sized MemoryStreams and the same data and schemas.
Allocation recording is calibrated; every repeated numeric batch had zero events.
Binary and JSON outputs were compared exactly before timing.

Scalars contains all seven scalar kinds. Mixed contains float, int, ulong, Color,
Vector3Int and Matrix4x4, matching the existing hot-path diagnostic. Values below
are median batch times; paired percentage is the median of the nine individual
after/before ratios, which can differ from the ratio of the two medians.

| Variant | Operation | Original, ms | Candidate, ms | Paired change |
| --- | --- | ---: | ---: | ---: |
| Shared switch | Scalar write | 91.170 | 100.622 | +8.0% |
| Shared switch | Scalar read | 106.585 | 111.194 | +1.4% |
| Shared switch | Mixed write | 109.984 | 113.366 | +4.4% |
| Shared switch | Mixed read | 145.909 | 152.485 | +8.2% |
| Also force inline on binary scalar methods | Scalar write | 100.448 | 106.677 | +5.4% |
| Also force inline on binary scalar methods | Scalar read | 113.433 | 119.433 | +4.7% |
| Also force inline on binary scalar methods | Mixed write | 114.561 | 120.170 | +7.2% |
| Also force inline on binary scalar methods | Mixed read | 158.308 | 161.181 | +8.2% |
| Switch directly in seven Field overloads | Scalar write | 102.784 | 111.763 | +9.4% |
| Switch directly in seven Field overloads | Scalar read | 123.043 | 119.954 | +1.4% |
| Switch directly in seven Field overloads | Mixed write | 115.684 | 116.969 | -1.2% |
| Switch directly in seven Field overloads | Mixed read | 154.627 | 149.460 | -3.3% |

The call-site variant improved mixed reads in eight of nine pairs, but scalar
writes regressed in eight of nine. Additional AggressiveInlining did not rescue
the shared-switch variant. The extra dispatch/cast/call chain is a possible
explanation, not a measured native-code diagnosis. This result does not establish
behavior in Release, IL2CPP or a different JIT. Removing a virtual call alone is
not sufficient evidence of an optimization, so the production implementation
keeps its prior virtual scalar dispatch.

Evidence under project Temp/WhimTex/StreamingStorage: enum-before/after-cold-1..3.txt,
enum-before/after-hot-1..3.txt, enum-summary.json, enum-before/after-wire-1..3.txt,
enum-paired-initial.txt, enum-paired-inline.txt and enum-paired-callsite.txt.
The isolated comparison generator and saved original/candidate files are under
Temp/WhimTex; normal scenario receipts are under Temp/WhimTex/test-runs.
After restoring the original runtime files, normal Unity compilation and all
29 streaming-layouts scenarios passed (3,370 assertions, enum-restored-final.json).
The production fingerprint matches the pre-experiment implementation. Documentation
source validation and whitespace checks passed. The changelog receives no completed
optimization entry because this experiment was reverted.

## Typed dispatch and first-use preparation — 2026-11-30

Three changes: manual ITransferable record fields skip automatic value discovery;
typed attribute/Items dispatch caches completed handlers; simple built-in handlers
bind open instance delegates to existing Field methods instead of compiling expressions.
Complex collection/enum/attribute transfers still use generated expressions.
Runtime-type attribute-object dispatch still uses its dictionary.

Test6.6, Unity 6000.7.0a6 Editor/Mono. Three separate script recompilations/reloads
before and three after; the benchmark rejects a surviving AppDomain marker.
An initial reload-only request left that marker alive and its rejected run is
excluded. Successful baseline runs are dispatch-before-2/3/4.json, corresponding
to raw dispatch-before-1/2/3.txt. After runs/raw files are dispatch-after-1/2/3.
The compiled diagnostic and timed fixture data were identical on both revisions.

Each run measures manual nested structs, List<float> with four items, then a
two-field attributed struct in that order. Later fixtures share initialization
paid by earlier fixtures. Each phase includes schema/registry setup, constructor,
first binary write and first read after that write. It is not an independent
cold-read benchmark. Caller streams, CLI, test compilation, JSON snapshot capture
and file IO are outside the timed intervals. Between first-use phases, each
fixture performs its warm batches. The total below is the sum of the measured
first-use intervals, not elapsed Editor startup or whole-document IO.

| First-use metric | Before median [range], ms | After median [range], ms |
| --- | ---: | ---: |
| Manual nested first write | 5.655 [5.304, 5.906] | 3.860 [3.656, 6.408] |
| Manual setup + constructor + write + read | 10.788 [10.187, 11.271] | 9.035 [8.568, 14.171] |
| Collection setup + constructor + write + read | 27.764 [25.460, 29.422] | 30.795 [29.274, 31.734] |
| Attributed setup + constructor + write + read | 22.454 [20.335, 29.504] | 21.537 [19.887, 30.388] |
| Sum of all measured first-use phases | 60.404 [56.584, 70.196] | 66.503 [57.730, 71.156] |

Manual initialization no longer builds the automatic-handler method table. When
collections follow, they now pay for that table. Thus the manual first-write
improvement cannot be applied to the entire workload. Aggregate cold latency did
not reliably improve: ranges overlap and the final median is higher. No claim
of a general cold-start speedup is supported by these samples.

First-use allocation events across all three phases fell from 1,909 to 1,791–1,792.
Manual first-write events fell from 575 to 39, while collection first-write events
rose from 447 to 869 due to deferred automatic discovery. Recorded aggregate bytes
were 159,178 before and 152,729–152,777 after. Events use calibrated GC.Alloc on the
current thread; bytes are editor-wide counters during synchronous slices, so the
event counts are the stronger attribution evidence.

After 200 write/read pairs per fixture, each run measures five batches alternating
read/write order. Table values are the median of the three per-run batch medians:

| Repeated operation | Before, ms/batch | After, ms/batch |
| --- | ---: | ---: |
| Manual write, 20,000 | 37.821 | 33.099 |
| Manual read, 20,000 | 43.600 | 42.736 |
| Collection write, 5,000 | 13.017 | 11.064 |
| Collection read, 5,000 | 15.408 | 13.325 |
| Attributed write, 20,000 | 27.697 | 25.463 |
| Attributed read, 20,000 | 32.065 | 32.358 |

Repeated writes improved about 12.5%, 15.0% and 8.1% in these fixtures. Their per-run
median ranges do not overlap; this is workload-specific, not a universal guarantee.
Read ranges overlap. Numeric writes/reads and collection writes remain allocation
free; reading List<float> allocates its result list and backing array, two events
per operation, on both revisions. No result reuse or ownership change was introduced.

All 29 streaming-layouts regression scenarios passed (dispatch-final.json), including
32 built-in generic/direct overload pairs, nulls, binary/JSON roundtrips and handler
replacement after caches are populated. Before/after binary bytes and JSON text
of all three performance fixtures match exactly (dispatch-wire-before.txt and
dispatch-wire-current.txt). Existing malformed input, migrations, unknown fields,
concurrent registration and native ownership tests remain green. API and WTRW 2
are unchanged. The standalone copy separately passed 31 scenarios / 3,368 assertions.
Raw data and dispatch-summary.json are under Temp/WhimTex/StreamingStorage.

## Inlining and atomic admission — 2026-11-30

Test6.6, Unity 6000.7.0a6 Editor/Mono. Three successive source revisions:
the WTRW 2 implementation before these optimizations, `TryTransfer<T>` with
AggressiveInlining only, then the same attribute plus atomic admission instead
of two registration locks per operation. The third, cold-initialization proposal
is deferred in [T06](../../../Context~/Backlog/STREAMING_STORAGE_FIRST_CALL.md).

Each revision compiled through Unity, then ran `streaming-hot-path`: 1,000 warmup
write/read pairs, seven measured batches with alternating read/write order,
reused sessions and pre-sized memory streams. Numbers has six fields and a
138-byte payload; packed data is a 4,096-float array (16 KiB). No disk IO, CLI,
test-source compilation, schema construction or registration probes are timed.
These are repeated-call results, not first-call measurements.

| Operation and batch size | Before: median [min, max], ms | Inline only | Inline + atomic |
| --- | ---: | ---: | ---: |
| Numbers write, 50,000 | 122.95 [111.91, 137.28] | 118.35 [114.88, 138.47] | 119.92 [118.05, 128.52] |
| Numbers read, 50,000 | 169.83 [155.34, 194.29] | 164.38 [154.58, 168.51] | 165.21 [158.47, 193.42] |
| Packed write, 1,000 | 2.11 [1.90, 2.93] | 2.39 [2.12, 2.96] | 2.83 [2.05, 3.14] |
| Packed read, 1,000 | 28.45 [3.45, 40.75] | 30.34 [3.97, 34.98] | 5.19 [4.01, 42.55] |

Numeric medians improved about 2.5–2.7% overall, but the ranges overlap. These
sequential runs do not establish a stable gain or isolate an atomic-counter gain
from the inline-only result. Packed reads show large GC variation; the smaller
final median is not evidence of a several-fold deserialization speedup. Packed
write intervals also overlap. Cold costs and whole-document timings remain untested
by this diagnostic.

The calibrated, current-thread `GC.Alloc` recorder reports zero events for numeric
reads/writes and packed writes, and exactly one destination-array allocation per
packed read, on all three revisions. The event recorder does not measure bytes.
Roundtrips and expected allocation counts are assertions, not informational output.

All 28 `streaming-layouts` scenarios passed after the final Unity compilation.
The concurrency regression covers IO waiting during successful/failed registration,
parallel binary/JSON operations with racing registrations, callback reentrancy,
failed streams and balanced operation counts. Reports and raw timing batches:
`Temp/WhimTex/test-runs/hot-before.json`, `hot-inline.json`, `hot-atomic.json`,
`hot-concurrency.json`, `hot-final.json`, and
`Temp/WhimTex/StreamingStorage/hot-before.txt`, `hot-inline.txt`, `hot-atomic.txt`.

## StorageLayout and encoding 2 — 2026-11-30

Test6.6, Unity 6000.7.0a6 Editor/Mono. Each first-use measurement followed a public
script-domain reload (the prior AppDomain marker was absent). No serializer warmup
preceded either numeric fixture. The 138-byte payload and six fields stayed equal;
only the encoding marker changed. These are individual cold samples, not a confidence
interval or whole-document saving benchmark.

| Phase | Before | After |
| --- | ---: | ---: |
| Schema and registry | 1.7552 ms | 2.5813 ms |
| First session | 0.5417 ms | 0.7264 ms |
| First write | 3.6410 ms | 5.2826 ms |
| First read after write | 2.1069 ms | 2.2475 ms |
| Median 20,000 reused writes, five batches | 43.3242 ms | 51.1709 ms |
| Median 20,000 reused reads, five batches | 56.4111 ms | 62.6733 ms |
| Reused numeric allocation events | 0 | 0 |
| One reused session's retained buffers/objects | 18,704 B | 18,720 B |

First-write managed events rose from 24 to 34 (reported bytes 1,906 to 2,418).
The extensible lookup and global active-operation guard have a measurable cost;
this change is not claimed as a speed optimization. Warm batch variance is visible
in the raw files. Byte counters are editor-wide; thread-local allocation events
are the evidence for zero allocations in the repeated numeric loop. First calls
still allocate/JIT. The optional user-adapter registration probe is additional setup
work and is not included in the table: no value adapter is registered by this fixture.

All 27 `streaming-layouts` scenarios passed, including original malformed-input,
migration/unknown-data, collection and external-adapter checks. New tests cover
extended IDs through uint.MaxValue, failed registration rollback, active stream
guards, raw read failure atomicity, enum overrides and optional Mathematics Float4
interchange with Unity Color/Vector4 and System.Numerics.Vector4.

Evidence: `Temp/WhimTex/test-runs/layouts-final.json`, `layouts-before.json`,
`layouts-after.json`; raw numbers in
`Temp/WhimTex/StreamingStorage/layouts-before.txt` and `layouts-after.txt`.
Earlier sections below describe their own historical code snapshots.

## Reliability and simplification — 2026-11-29

The audit kept Binary v1, JSON v1, the public transfer contract and migration
rules. The module remains isolated from document IO. Seven added reliability
cases failed against the original implementation before the fixes:

- Unknown binary strings and decimals were retained without validating UTF-8
  or decimal flags. Validation now also handles fragmented Unicode symbols.
- A newly understood JSON name could be emitted twice when an older reader's
  retained field still had numeric ID -1.
- Known strings/blobs/arrays could allocate from a declared length before
  checking the remaining binary byte budget.
- Binary type IDs bypassed the write-side string limit.
- Replaying retained payloads bypassed stricter write limits. Captured limits
  and depth now determine whether a fresh validation is needed. Relocation to
  deeper scopes is covered for both encodings.
- Invalid schema inputs lacked early diagnostics; a null layout could survive
  schema construction. Registration remains atomic on invalid aliases.

Additional fixes make JSON writers enforce metadata/base64 string limits and
disable automatic completion during disposal after a transfer or IO exception.
The original exception is preserved and the session remains reusable.

Removed the duplicate byte-array copy loop, duplicate buffer-refill code,
separate long-varint implementation, short-string prefix patching, unused frame
schema reference/counter work and trivial record wrappers. The binary backend
is 55 physical lines shorter; all production C# changes total 142 added / 164
removed, **22 fewer lines including the additional validation**. Shared block
IO, cached schemas, small numeric transfers and zero-allocation known structs
remain. The README describes the four responsibilities without adding new layers.

### Verification

Final Test6.6 compilation succeeded. All eight regression groups passed with
1,838 assertions, including 110 new reliability assertions. Coverage includes
independent wire oracles, old/new layouts, unknown subtypes, stricter limits,
16-level scope growth, cycles bounded by the depth limit, output/migration
exceptions, every truncated prefix of a small binary record and session reuse.
The broad benchmark passed 65,552 further numerical/allocation assertions.
No user documents, assets or settings were changed.

The first version of the new UTF-8 validation used Decoder.GetCharCount, which
does not advance decoding state across chunks. The existing compatibility test
caught this; the final implementation uses GetChars with bounded stack storage.

### Performance tradeoff

Same Unity 6000.7.0a6 / Ryzen 9 8945HX, synthetic 138-byte numeric record. Saved
original source was temporarily restored for a control, followed by restoration
and compilation of the exact final source. Each cold numbers run followed a
domain reload before any serializer call. Measurements exclude compilation,
CLI, assembly loading, disk IO and schema/session construction unless stated.

| Numeric phase | Original control | Final |
| --- | ---: | ---: |
| First WriteBinary, ms | 2.654 | 3.566 |
| Constructor + first write, ms | 3.175 | 4.300 |
| First read after that write, ms (partly warm) | 1.776 | 1.910 |
| Five batches of 20,000 writes: median (range), ms | 34.938 (34.902–45.608) | 37.606 (37.163–70.540) |
| Five batches of 20,000 reads: median (range), ms | 50.483 (50.285–55.829) | 55.326 (52.192–99.166) |
| Reused numeric write/read allocation events | 0 / 0 | 0 / 0 |
| Subsequent session allocation, bytes / events | 18,480 / 7 | 18,416 / 7 |
| First write allocation, bytes / events | 1,490 / 20 | 1,658 / 23 |

The medians cost about 0.13 microseconds/write and 0.24 microseconds/read
(8%/10%). This is a reliability/clarity change, not a speed improvement. First
call is a single final/control pair; the final run also has slower schema and
constructor phases, so the entire difference cannot be attributed to the edits.
An earlier intermediate build measured 3.178 ms for its first write; it is not
used as the final result. No independent cold-read comparison was repeated here.

Broad benchmark timings also varied substantially, including unchanged paths.
Original/control numeric writes were 59.922/39.000 ms; final-source runs were
70.836/67.024 ms. Packed float reads varied 18.698/1.608 ms in the original and
16.788/1.238 ms in the final source. Do not infer throughput gains from selected
samples. Short-string specialization was deliberately removed; the final short
ASCII/Unicode write medians were 26.698/46.677 ms per 20,000 versus the control's
18.065/20.735 ms. Their read times also changed (25.555/30.210 to 34.926/54.521),
so the measurements do not isolate the cost of that removed write-only branch.

Known-path allocation counts are unchanged: no numeric/write allocations, one
destination per packed-array/string read. A retained unknown field now costs
8 additional bytes for validation provenance on this runtime (32-field test:
1,562,100 to 1,587,700 bytes per 100 reads, unchanged 13,400 events). Unknown
UTF-8 additionally needs a stateful decoder; stricter-limit/deeper replay pays
for revalidation, while ordinary replay does not. Counter bytes are Editor-wide;
event counts are main-thread only, and background-only byte deltas are not
attributed to serialization.

Receipts: `Temp/WhimTex/test-runs/storage-reliability-before.json`,
`storage-reliability-final.json`, `storage-reliability-control-cold.json`,
`storage-reliability-cold-final.json`, `storage-reliability-benchmark-before.json`,
`storage-reliability-control-benchmark.json`, `storage-reliability-benchmark-after.json`
and `storage-reliability-benchmark-final.json`. Raw reports:
`Temp/WhimTex/StreamingStorage/reliability-{benchmark-before,control-benchmark,benchmark-after,benchmark-final,control-cold,cold-final}.txt`.

## Cold binary path optimization — 2026-11-29

Implemented the three candidates from the audit below. Binary v1, JSON v1,
public API, version selection, validation and opaque-data ownership are unchanged.
Native storage remains deferred. This module is still isolated from document IO.

- `ReadWriter` separates normal traversal from JSON name handling, large-ID sets,
  unknown replay and future-version bookkeeping. Generic record wrappers share
  nongeneric scope work. All applicable checks still execute.
- Up to 16 numeric components use explicit little-endian words, avoiding the
  generic Span/cast helpers on first vector use. Larger arrays retain block IO.
- Dense layouts retain one numeric lookup array, not an additional dictionary;
  required dictionaries are pre-sized. Single-layout schemas skip sorting;
  registrations without aliases skip the temporary alias-validation set.

### Method and first call

Same Test6.6 Editor, Unity 6000.7.0a6, Ryzen 9 8945HX. A numeric record is 138
bytes (float, int, ulong, Color, Vector3Int, Matrix4x4). Each cold scenario runs
after its own normal domain reload, before any serializer operation. Loading the
isolated assembly does not call the serializer. Only the measurement helpers are
calibrated. `streaming-storage-cold-read` builds input with an independent
BinaryWriter oracle, so its first read is not warmed by a module write.

There are two before/three after cold-write runs and two before/two after
cold-read runs. The original three production files were saved before editing,
temporarily restored for the second control, then the exact tested optimized
files were restored and recompiled. This checks timing drift as well as the
initial before/after pair. No Profiler settings or user assets were changed.
Times exclude CLI, compilation, assembly loading and disk IO. Domain-cold is not
a measurement of starting a new Editor process or saving a complete document.

| Phase | Before median (range), ms | After median (range), ms |
| --- | ---: | ---: |
| First WriteBinary, constructor excluded | 3.630 (3.401–3.859) | 2.638 (2.442–3.179) |
| Constructor + first write | 4.040 (3.817–4.263) | 3.335 (2.914–3.763) |
| Schema/registry + constructor + first write | 5.548 (5.378–5.717) | 4.930 (4.200–5.136) |
| First ReadBinary with no preceding write, constructor excluded | 4.885 (4.730–5.040) | 3.385 (3.213–3.557) |
| Constructor + first read | 5.291 (5.139–5.444) | 3.873 (3.701–4.046) |
| Schema/registry + constructor + first read | 6.859 (6.714–7.004) | 5.150 (5.031–5.269) |

The IO call itself is about 27%/31% faster for cold writing/reading; including
schema and session setup gives about 11%/25%. This is a small sample and a result
for this record/runtime, not a general latency guarantee. The first constructor
remained variable (before 0.403–0.416 ms, after 0.471–0.697 ms); its allocation
size is unchanged. First Color handling dropped from 0.744–0.872 ms to
0.231–0.304 ms; first Next dropped from 0.405–0.498 to 0.186–0.315 ms.

The first read **after a write** is a different measurement: 1.347–1.364 ms before,
1.389–1.860 ms after. Reading now initializes its separate helpers at that point
instead of paying for more read machinery in the first write. Do not advertise
an improvement for this partial-warm phase. The independent cold-read comparison
above includes the complete read path. The public Mono.JIT recorder still gives
no samples in this capture state; this is inferred first-execution cost, not a
direct JIT-duration measurement.

### Repeated calls and managed memory

Final control/optimized diagnostics each alternate five batches of 20,000 writes
and reads. Medians and full ranges (no removed outliers):

| Operation | Before | After |
| --- | ---: | ---: |
| 20,000 writes | 42.124 ms (41.166–44.431) | 35.807 ms (34.335–41.056) |
| 20,000 reads | 56.968 ms (56.304–61.332) | 53.536 ms (51.661–54.696) |
| Write per record, median | 2.106 microseconds | 1.790 microseconds |
| Read per record, median | 2.848 microseconds | 2.677 microseconds |
| Main-thread allocation events in each numeric batch | 0 | 0 |

The separate broad benchmark's single 20,000-write batch was 42.530 → 46.325 ms;
this disagrees with the repeated series, which is why the series was added.
Bulk arrays, strings and opaque payloads retain the same allocation counts. Their
timings fluctuate with destination allocation/GC; no broad speedup is claimed.
For example 100 packed-float reads varied 11.155 → 14.352 ms, while packed-int
reads were 10.727 → 6.905 ms. Their block-copy implementation is retained.

| Managed allocation phase | Before bytes / events | After bytes / events |
| --- | ---: | ---: |
| First schema + registry | 4,170 / 72 | 2,948 / 54 |
| First constructor | 19,017 / 18 | 19,017 / 18 |
| First WriteBinary alone | 2,522 / 31 | 1,490 / 20 |
| First ReadBinary alone, no prior write | 3,028 / 43 | 2,188 / 32 |
| Additional schema + registry, per instance | 2,592 / 43 | 1,748 / 32 |
| Additional serializer, per instance | 18,480 / 7 | 18,480 / 7 |

Allocation bytes use an Editor-wide counter; event counts are restricted to the
measuring thread. Some reused batches include 9,558 background bytes but zero
main-thread events; those bytes are not attributed to serialization. Required
result arrays, strings and unknown data still allocate; numeric transfers of
known structs with reused sessions have zero main-thread events. No native
allocations, pooling warmup or hidden startup work were added to production.

### Verification and evidence

All seven regression groups pass: 1,728 assertions (including 102 new checks).
New cases cover ID 63/64 and 4095/4096, gaps/out-of-order declarations, duplicate
IDs/names, aliases without partial registration, frozen input arrays, minimum
version selection and a rejecting single-version predicate. Numeric arrays at
15/16/17 elements check the small/block boundary against independent bytes,
including 1–3-byte non-seekable streams. Existing corruption, strict UTF-8,
truncation, byte/depth/count limits, migrations, unknown preservation and JSON
tests remain enabled. The broad benchmark passes another 65,552 assertions.
One initial added test used a helper that did not catch InvalidOperationException;
its expected sealed-registry exception is now checked explicitly.

Raw files in `Temp/WhimTex/StreamingStorage/`:
`cold-opt-before-numbers.txt`, `cold-opt-before-numbers-2.txt`,
`cold-opt-after-numbers-{1,2,3}.txt`, `cold-opt-before-read.txt`,
`cold-opt-before-read-2.txt`, `cold-opt-after-read-{1,2}.txt`,
`cold-opt-{before,after}-benchmark-warm.txt`.
Corresponding JSON receipts are in `Temp/WhimTex/test-runs/cold-opt-*.json`;
complete regression receipt: `cold-opt-regressions-fixed.json`.

## First-call attribution and native memory audit — 2026-11-29

The preceding research stage left production storage unchanged. Added four diagnostic
scenarios in `StreamingStorageColdStartTests.cs`: `streaming-storage-cold-numbers`,
`streaming-storage-cold-scalar`, `streaming-storage-cold-empty` and
`streaming-storage-cold-buffers`. Each runs alone after a normal domain reload.
Three numeric-record runs, one scalar run, one empty run and two buffer runs
passed. Only measurement helpers are calibrated; no storage operation precedes
the first write. Synthetic schemas and data do not access documents or assets.

The same 138-byte numeric layout as the earlier benchmark has six fields. Its
transfer callback additionally timestamps field boundaries. Median and range of
the three independent first-use runs:

| Phase | Median | Range | Managed bytes / events |
| --- | ---: | ---: | ---: |
| Construct schema and registry (previously excluded) | 1.561 ms | 1.522–2.290 ms | 4,170 / 72 |
| First serializer constructor | 0.444 ms | 0.412–0.551 ms | 19,017 / 18 |
| First WriteBinary after that constructor | 3.528 ms | 3.354–5.206 ms | 2,522 / 31 |
| Constructor + first write in the same run | 3.940 ms | 3.798–5.757 ms | 21,539 / 49 |
| Next serializer constructor | 0.0047 ms | 0.0045–0.0059 ms | 18,480 / 7 |
| First read after write, constructor excluded | 1.346 ms | 1.313–1.947 ms | 1,058 / 17 |

The third cold run was slower across schema, constructor, fields and reading;
it is retained, not discarded as an outlier. Reused writes in all runs were
2.05–2.09 microseconds per record with no managed allocations, measured as a
20,000-operation batch. The single next write was 0.0080–0.0114 ms and includes
instrumentation overhead; it is not the steady-state throughput figure.

The first `Next` inside the transfer callback took 0.430–0.496 ms. First Float4
components (Color) took 0.685–1.240 ms; first Int3 components took 0.320–0.548 ms.
The latter already follow warmed field/tag handling within that first record.
Matrix components then reuse the float block path (0.138–0.429 ms). The independent
empty-record and single-float first writes took 2.327 and 2.140 ms respectively,
excluding their constructors. These are single runs with different closed generic
record types, so their difference is not interpreted as a negative field cost.

This points to first-execution/JIT/type-initialization cost, not the amount of
payload copied. It does **not** measure JIT time directly. Unity exposes a
`Mono.JIT` recorder handle, but it produced no samples in this Editor's current
capture state. No Profiler setting was changed. Raw `jitEvents=0/jitMs=0` columns
are unavailable attribution, not zero compilation. Unity documents first-call
JIT separately in its [marker reference](https://docs.unity.com/en-us/engine/6000.7/manual/analysis/profiler/markers).

### Managed versus native scratch buffers

Compared exactly the current 16 KiB + 1 KiB byte-buffer payload with two
`NativeArray<byte>` buffers using `Allocator.Persistent`. Native leak detection
remained Enabled; all native allocations were disposed in `finally`/`using`.
Editor startup may already use NativeArray internals, so this is first use in the
post-reload test, not a guarantee of wholly cold native infrastructure.

| Two-buffer operation | Time | Managed allocation |
| --- | ---: | ---: |
| First managed allocation | 0.0033–0.0034 ms | 17,472 B / 2 events |
| First native allocation, cleared | 0.0704–0.0785 ms | 0 B / 0 events |
| First native disposal, separately timed | 0.0645–0.0702 ms | 0 B / 0 events |
| 1,000 managed allocations | 23.19–34.30 ms | approximately 17.47 MB / 2,000 events |
| 1,000 native allocations + disposal, cleared | 0.724–0.807 ms | 0 B / 0 events |
| 1,000 native allocations + disposal, uninitialized | 0.590–0.892 ms | 0 B / 0 events |

Native payload is still 17,408 bytes per pair; zero managed allocation does not
mean zero memory. Repeated managed creation includes allocator/GC pressure and
one run's background byte noise; native creation includes disposal. This compares
buffer lifetimes only, not complete serializers or file IO. Reused existing
serializer sessions already have zero allocation for known numeric transfers.
For the current cold call, the managed buffer allocation itself is only about
0.003 ms and cannot explain a multi-millisecond delay.

Public runtime method inspection confirmed that this Unity `FileStream` inherits
`Stream.Read(Span<byte>)` and `Stream.Write(ReadOnlySpan<byte>)`. Reading their BCL
IL showed `ArrayPool<byte>.Shared.Rent`, the byte-array virtual IO call, `CopyTo`
and `Return`. `MemoryStream` overrides those Span methods. A native scratch buffer
passed through the inherited FileStream adapter therefore still requires a
managed staging array and copy; a pool miss can allocate on first use. No Unity
internal APIs were inspected. Merely changing the scratch-buffer storage does
not create end-to-end native IO.

### Candidates proposed by that audit (implemented in the section above)

1. Reduce the first-executed code in `Next`, `Begin` and generic record wrappers.
   Keep JSON reading, opaque replay and version-extension handling in dedicated
   helpers; keep all guards and compatible-version selection. Share nongeneric
   bookkeeping where possible. This targets the common empty/scalar overhead
   and repeated JIT of large closed generic wrappers. Measure before adopting:
   smaller methods can also introduce extra calls on the repeated path.
2. Give 2–16-component values a small dedicated binary path; keep bounded
   `MemoryMarshal`/Span block transfer for bulk arrays. First Color/Int3 calls
   currently reach generic block helpers and their framework dependencies.
   Their measured cost is a candidate region, not a promised saving.
3. Simplify schema setup for dense field IDs and a single layout: avoid retaining
   both the numeric dictionary and dense array, pre-size required lookup tables,
   and avoid sorting a one-element version array. JSON names, duplicate checks,
   sparse IDs and version selection must keep the same contract. This addresses
   additional real first-use setup that prior serializer timers excluded.

For memory, native storage is most useful as an **optional direct buffer/payload
API** with explicit ownership, allowing large arrays to remain native from input
through output. Keep the existing Stream/managed-value API. The current frame
stack contains schema, extension and string references, so it cannot simply
become `NativeArray<Frame>`. Strings and requested managed result arrays still
allocate. Opaque values can use a native owned store only with an explicit
copy/disposal lifetime for independent record owners. These changes are more
involved than replacing the scratch arrays. Long-lived session buffers require
Persistent or a caller-owned suitable allocator; Temp is only for synchronous
scope-local work, not retained data. See Unity's
[allocator lifetimes](https://docs.unity.com/en-us/engine/6000.7/manual/analysis/performance-memory/collections/allocation/allocator-overview).

Reports: `Temp/WhimTex/test-runs/storage-cold-{numbers-1,numbers-2,numbers-3,scalar-1,empty-1,buffers-1,buffers-2}.json`;
raw phase tables: `Temp/WhimTex/StreamingStorage/cold-phases-*.txt`.

## Tags, opaque fields and short strings — 2026-11-28

This update builds on the block-transfer implementation below. It adds buffered
canonical-varint paths, retains unknown data without constructing another binary
wire and its buffers for every field, and encodes short UTF-8 strings once before
backfilling their one-byte length. The file format, public contract, JSON path and
validation rules are unchanged. No dependency or hardware-specific path was added.

Same Editor/CPU and measurement boundaries as below. Two before runs and three
after runs use identical workloads. Unknown-field and string rows show the range
of five-batch medians across runs, normalized to one operation. Numeric-record
rows use one 20,000-operation batch per run. These are in-memory serialization
tests, not document saving or filesystem timings.

| Workload | Before | After |
| --- | ---: | ---: |
| Numeric record, write | 2.17–2.21 µs | 2.11–2.20 µs |
| Numeric record, read | 3.02–3.06 µs | 2.88–3.19 µs |
| 13-character ASCII string, write | 1.026–1.057 µs | 0.918–0.984 µs |
| Short mixed Unicode string, write | 1.314–1.345 µs | 1.106–1.134 µs |
| 32 unknown fields, 376-byte file, read and retain | 0.327–0.359 ms | 0.0455–0.0522 ms |
| One unknown 128 KiB blob, read and retain | 4.855–4.930 ms | 0.229–0.361 ms |

Unknown-field workloads improve about 6–8× and 13–22× respectively. This does not
mean an ordinary known record or an entire document improves by those factors.
Numeric records have no demonstrated overall speedup. Short-string writing is
consistently faster, while read times overlap: ASCII 1.37–1.46 → 1.38–1.61 µs,
Unicode 1.63–1.73 → 1.61–1.65 µs. Larger arrays and strings keep their previous
paths; their read timings remain sensitive to destination allocation/GC.

| Managed allocation per reused-session operation | Before | After |
| --- | ---: | ---: |
| Numeric record, read or write | 0 B / 0 events | 0 B / 0 events |
| Short string write | 0 B / 0 events | 0 B / 0 events |
| Short ASCII / Unicode string read | 48 / 42 B, one string | 48 / 42 B, one string |
| 32 unknown fields | 577,285 B / 230 events | 15,621 B / 134 events |
| Unknown 128 KiB blob | approximately 673.4 kB / 20 events | approximately 639.3 kB / 12 events |

For 32 small unknown fields, allocation falls by 97.3%. Large unknown payloads
still require owned retention storage, MemoryStream growth and a final array;
this change removes the extra wire buffers, not those ownership costs. Its byte
reduction is only about 5%. Before large-blob byte samples contain approximately
10 kB of editor background allocation per 100 operations, so that row is rounded.
Other occasional editor-wide byte deltas without main-thread events are not
attributed to serialization. All numeric zero-allocation checks passed.

First use follows a normal domain reload with no serialization call beforehand.
Timers include a new session and JIT/static work reached by that operation, but
exclude schema construction, test compilation, CLI, disk IO and Editor startup.
Read follows write in the same domain. There is one before cold-domain run and
two after cold-domain runs:

| First numeric-record operation | Before | After |
| --- | ---: | ---: |
| New session + write | 4.1856 ms / 21,539 B / 49 events | 3.6161–4.5062 ms / 21,539 B / 49 events |
| New session + read | 1.3756 ms / 19,650 B / 26 events | 1.3844–1.7610 ms / 19,538 B / 24 events |

There is no demonstrated cold-start speedup; the final first-read sample is
0.3854 ms slower. These few samples cannot establish a startup latency guarantee.
The additional per-workload first reads use fresh sessions after the common
runtime is warm: 32 unknown fields 1.05–1.48 → 0.61–1.86 ms and approximately
596 → 35 kB; unknown 128 KiB blob 5.24–7.63 → 0.050–0.077 ms and 691,796 →
657,796 B. Those figures are not independent cold-domain tests.

Unity compilation and all seven regression groups passed: **1,626 assertions**.
The original six groups contribute 1,241 checks; the new group contributes 385.
Coverage includes byte-for-byte golden output, every varint width, noncanonical
and overflowing varints with exact diagnostics, buffer boundaries, 1–5 byte
non-seekable reads, invalid UTF-8/surrogates, opaque nested syntax, duplicate IDs,
depth/count/byte/unknown-data limits, truncation and session recovery. Benchmark
runs passed **65,552 assertions**. No user document or asset was modified.

Evidence under project `Temp/WhimTex`:

- `test-runs/storage-tags-before-cold.json`, `storage-tags-before-repeat.json`
- `test-runs/storage-tags-after-cold.json`, `storage-tags-after-repeat.json`, `storage-tags-after-final-cold.json`
- `test-runs/storage-tags-regressions.json`, `storage-tags-fast-final.json`
- `StreamingStorage/tags-before-cold.txt`, `tags-before-repeat.txt`
- `StreamingStorage/tags-after-cold.txt`, `tags-after-repeat.txt`, `tags-after-final-cold.txt`

The full profile ran before the last test-only strengthening; the final new-group
run adds exact diagnostic/accounting assertions. Production source was identical
throughout those runs. This module is still isolated from current document IO.

## Block-transfer update — 2026-11-28

Implemented bounded block transfer for packed float/int arrays, grouped components
for vectors/Color/Quaternion/matrices, and direct UTF-8 IO for strings up to the
16 KiB buffer size. No encoding/version change and no new package dependency.
Matrix order remains explicitly row-major. Bigger strings keep the prior path.
There is no hardware intrinsic or unsafe struct memory dump.

The before measurement includes the existing non-inlined `Throw` helpers. Before
and after use the same workloads, counters and timing boundaries. Each array/string
result below is the range of the run medians (five batches per run), normalized to
one operation. There were two before runs and three after runs. The small-record
test uses one batch of 20,000 operations per run. These are synchronous MemoryStream
measurements in the Editor, not end-to-end file or document saving timings.

| Workload | Before write | After write | Before read | After read |
| --- | ---: | ---: | ---: | ---: |
| Numeric record, 138 bytes | 2.13–2.31 µs | 2.26–2.37 µs | 3.17–3.33 µs | 3.13–3.36 µs |
| 32,768 floats, 128 KiB payload | 0.404–0.408 ms | 0.0066–0.0118 ms | 0.527–0.543 ms | 0.016–0.160 ms |
| 32,768 ints, 128 KiB payload | 0.394–0.418 ms | 0.0069–0.0082 ms | 0.422–0.426 ms | 0.015–0.101 ms |
| ASCII string, 128 bytes | 1.31–1.39 µs | 1.19–1.22 µs | 1.66–3.46 µs | 1.58–1.62 µs |
| Mixed Unicode string, 7,168 UTF-8 bytes | 36.1–49.5 µs | 33.8–35.7 µs | 44.5–57.7 µs | 42.9–52.7 µs |

Array writes improve substantially in all runs. Array reads still allocate the
destination array; GC timing varies widely, so the fastest read is not presented
as a general speedup. Small records have no demonstrated overall improvement;
JSON read times overlap (53.7–57.8 ms before and 47.4–68.5 ms after per 1,000 reads).
This change is primarily a large-payload optimization, not a blanket reduction
in latency for every record.

Allocation bytes per operation, from clean counter samples:

| Workload | Before write → after | Before read → after |
| --- | ---: | ---: |
| Numeric record | 0 → 0 B | 0 → 0 B |
| Packed float/int array | 0 → 0 B | 131,104 → 131,104 B, one destination array |
| ASCII string | 0 → 0 B | 278 → 278 B, one string |
| 7,168-byte Unicode string | 7,200 → 0 B | 14,390 → 7,190 B, two allocations → one |

Some editor-wide byte deltas included 192 or 9,558 B of background allocations
without corresponding main-thread events. They are retained in the raw reports,
not attributed to the serializer. Other repetitions confirmed the expected zero
or exact destination-object sizes. No managed thread counter was used.

First use follows an explicit normal domain reload; it includes creating the
session and JIT/static initialization reached by that call, but excludes schema
construction, test compilation and Editor startup. The first read follows the
first write in that domain, matching the before protocol. One before cold run
and two after cold runs were recorded:

| First operation on the numeric record | Before | After |
| --- | ---: | ---: |
| New session + first write | 4.2034 ms / 21,389 B / 47 events | 4.4333–4.6924 ms / 21,539 B / 49 events |
| New session + first read | 1.9627 ms / 19,650 B / 26 events | 1.4693–1.7088 ms / 19,650 B / 26 events |

First write is 0.23–0.49 ms slower in these samples and has two additional small
runtime allocations. It has not been optimized away or disguised as a warm call.
First-use timings are few samples, not a statistical startup guarantee. Additional
per-payload `firstWrite`/`firstRead` values in the reports use fresh sessions after
the common runtime is already warm; they are not independent cold-domain tests.

Unity compilation passed. All six regression groups passed, **1,241 assertions**:
the existing 857 plus 384 block/layout boundary checks. These include independent
little-endian encoding, every affected vector overload and JSON parity, exact NaN
payload and signed-zero bits, non-symmetric row-major matrices, 1–3 byte reads,
strings around 1 KiB and 16 KiB, unknown-field preservation, truncation, malformed
UTF-8/surrogates, limits and recovery. The benchmark passed 65,548 assertions.
The big-endian scalar fallback is retained but was not executed on this host.

Evidence under project `Temp/WhimTex`:

- `test-runs/storage-blocks-before-cold.json`, `storage-blocks-before-repeat.json`
- `test-runs/storage-blocks-after-initial.json`, `storage-blocks-after-repeat.json`, `storage-blocks-after-final-cold.json`
- `test-runs/storage-blocks-regressions-final.json`
- `StreamingStorage/blocks-before-cold.txt`, `blocks-before-repeat.txt`
- `StreamingStorage/blocks-after-initial.txt`, `blocks-after-repeat.txt`, `blocks-after-final-cold.txt`

The first four text reports label the long-string workload `text6144`; this was
a label error, corrected to `text7168` in the final run. The actual input was
unchanged in all runs: 512 repetitions of five Cyrillic letters and one emoji,
7,168 UTF-8 bytes, 7,189 bytes including the record envelope.

## Original baseline

Measured 2026-11-28 in the connected Test6.6 Editor, Unity 6000.7.0a6,
AMD Ryzen 9 8945HX. The module remains isolated: no document/preset/Undo code
references its assembly. User documents, assets and settings were not edited.

## Correctness

Unity's normal recompile completed without compiler errors after adding the
missing `System.Collections.Generic` import. All five `streaming-storage` groups
passed, including after the allocation optimization:

| Group | Assertions |
| --- | ---: |
| Roundtrip, primitives, special float bits, null/default/empty, non-seekable IO | 397 |
| Unknown fields, future optional records, opaque subtypes, independent owners | 71 |
| Scalar → two axes, old tree → flat ID/parent list, minimum lossless versions | 23 |
| Every truncated prefix, duplicate data, invalid lengths, limits and recovery | 323 |
| Frozen wire bytes, Color/Vector4 layout, aliases, mismatched type IDs | 12 |
| **Total** | **826** |

The final expanded benchmark passed 65,545 assertions, including every component
of the packed and generic arrays, counter calibration and allocation-event checks.

No whole-document storage, resource-container, TIFF, user Undo or rendering
integration is implied by these synthetic-record tests.

## Measurement scope

The first-use run immediately followed a domain reload, with no serialization
calls between reload and benchmark. Its timers include construction of a fresh
serializer/session and the first operation. Contract registration, test input
construction and MemoryStream capacity allocation happen before the timers.
Library JIT/static initialization reached by serialization is included; Editor
startup, test-source compilation, CLI roundtrips and disk IO are excluded.

The small record contains a float, signed integer, unsigned 64-bit integer, HDR
Color, Vector3Int and Matrix4x4, with a 138-byte encoded payload. Repeated results
come from batches of 20,000 operations. Two additional runs check variability,
but their new-session times are **not** cold-domain measurements.

| Small numeric record | Time per operation | Managed allocation |
| --- | ---: | ---: |
| First write, new session after reload | 2.8925 ms | 18,909 B / 16 events |
| First read, another new session after reload | 1.9274 ms | 18,528 B / 8 events |
| Reused-session write | 2.12–2.40 µs | 0 B / 0 events |
| Reused-session read | 3.32–3.37 µs | 0 B / 0 events |

Cold-write and cold-read are sequential in the same fresh domain; shared code
already reached by the write can be warm for the read. They are not two separate
Editor launches. A fresh session in the repeated, already warm domain allocated
18,480 B in both directions: its reusable buffers and cursor state.

## Packed arrays

Each case uses 32,768 float values (128 KiB of component data), 100 operations
per batch, five batches, alternating packed/generic order. Reported values are
medians. Each deserialization creates its destination array; writing reuses a
pre-sized caller-owned stream. Packed and generic outputs are both compared
component-by-component against the same inputs.

| Path | Write per array | Read per array | Encoded size |
| --- | ---: | ---: | ---: |
| Packed float array | 0.397–0.413 ms | 0.425–0.641 ms | 131,097 B |
| Generic item delegate and kind tag per element | 6.30–6.58 ms | 6.87–7.48 ms | 163,865 B |

For this workload, packed writes are about 16× faster, reads about 12–16× faster.
Packed writing allocates 0 B. Packed reading allocates exactly one 131,104-byte
destination array per operation, with no objects per element. These ratios are
against the module's generic item path, not the current WhimTex document serializer
or another library. Large-record latency and filesystem throughput need separate
tests once an actual document integration exists.

## Allocation measurement and correction

`GC.GetAllocatedBytesForCurrentThread()` returned a constant zero in this Editor,
including for newly created arrays. The first report using it is invalid as an
allocation result and was not used above.

The benchmark now calibrates two supported public Unity recorders against
4,096-byte and 8,192-byte arrays: **12,352 B, two allocation events**. It records
main-thread allocation events with `GC.Alloc` and byte deltas with the live
`GC Allocated In Frame` counter. The measured calls are synchronous, entirely
inside one frame. Buffer overflow and negative/frame-reset deltas fail the test.
`GC.Alloc` sample values are timings, not bytes; the benchmark uses only their
event count. The [CurrentValue API](https://docs.unity.com/en-us/engine/6000.0/script-reference/unity/profiling/profilerrecorder/currentvalue)
provides the immediate counter value used for byte deltas.

Byte counts are editor-wide and can include simultaneous background allocations;
event counts are restricted to the measuring thread. The tested zero-allocation
paths had both zero byte deltas and zero events. Positive counts reproduced the
expected session/array sizes; they should not be generalized to unrelated code.

The corrected baseline exposed one avoidable root type-ID string per numeric
read: 920,000 B and 20,000 events for 20,000 reads (46 B each). Binary headers now
compare known IDs with the schema's cached UTF-8 bytes and reuse the canonical
string. This preserves the file contract and leaves aliases/unknown IDs on the
normal decoder path. Repeated numeric reads dropped to zero allocations. Before
and after batches took 74.18 ms and 66.32–67.43 ms respectively; the allocation
removal is confirmed, while this small timing difference is not a broad throughput
claim.

## Reproduction and artifacts

Use the existing reviewed test runner with an explicit Test6.6 project path.
Run `streaming-storage-benchmark` with `--allow-effects temp-files` first after a
domain reload, then `streaming-storage`. The isolated assembly can be loaded with
the public `Assembly.Load("DCFApixels.WhimTex.StreamingStorage")` before dynamic
test compilation; this does not invoke serialization.

Generated evidence is under project `Temp/WhimTex`, outside source control:

- `test-runs/streaming-storage-final-regressions.json`
- `test-runs/streaming-storage-benchmark-final-cold.json`
- `test-runs/streaming-storage-benchmark-repeat.json`
- `test-runs/streaming-storage-benchmark-array-parity.json`
- `StreamingStorage/benchmark-final-cold.txt`
- `StreamingStorage/benchmark-final-repeat.txt`
- `StreamingStorage/benchmark-final-array-parity.txt`
- `StreamingStorage/benchmark-before-type-cache.txt`

The initial preflight failure and Safe Mode are resolved. The previous claim
that runtime verification was pending is superseded by these results.
