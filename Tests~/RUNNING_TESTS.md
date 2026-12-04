# Running WhimTex tests

## defaultValue on absent fields — 2026-12-04

Unity 6000.7.0a6 passed **49 scenarios / 71,110 assertions**: 48 in the full
streaming-layouts run and the updated Transfer scenario in a focused rerun.
The initial failure was in the new hand-authored JSON fixture (missing file/root
metadata), corrected without changing the reader or retained wire oracles.
Isolated WhimSerialize passed **52 / 71,122**, including separate runtime/consumer
compilation, NUnit dispatcher, examples and README snippets.

Checks cover float/int/bool defaults overriding different initializers, ordinary
absent fields, present values, sparse IDs, JSON ordering, signed zero/NaN defaults,
version-specific defaults before inline migrations and completion callbacks,
nested/collection/embedded JSON records, adapters, unknown fields, malformed input
and incorrect Transfer skips. An independent explicit-omission writer produces
identical bytes. Existing migrations, binary oracles and reliability tests pass.
No Player build or new performance measurement was performed.

Reports: `Temp/WhimTex/test-runs/default-value-1.json`,
`Temp/WhimTex/test-runs/default-value-focused-2.json` and
`Temp/WhimSerialize/Isolation/report-70f0789c44524b779dfd97a2418071fb.json`.
This behavior supersedes the omission-only argument rename below.

## omitIfEqual argument — 2026-12-04

Renamed only the float/int/bool Field parameter from defaultValue to omitIfEqual;
normalized runtime diff is exactly that identifier replacement, with no line growth.
An existing named-field test now calls omitIfEqual explicitly. Unity 6000.7.0a6
passed four selected scenarios / 1,101 assertions (Transfer definitions, roundtrip,
wire layouts and malformed inputs); isolated WhimSerialize passed 52 / 71,037.
Behavior and binary/JSON encoding are unchanged; no performance claim is made.
Reports: `Temp/WhimTex/test-runs/omit-if-equal.json` and
`Temp/WhimSerialize/Isolation/report-b00510d1b6084fd2b43612d9eadcf439.json`.

## Unified storage versions — 2026-12-04

Unity 6000.7.0a6 / Editor Mono: **49 streaming scenarios / 71,025 assertions**
passed in one final profile. The standalone library passed **52 / 71,037** with
separate runtime/consumer AssemblyBuilder compilations, NUnit dispatcher, three
examples, six README snippets and negative dependency controls.

Implicit v1, explicit Transfer versions, attributes and external adapters now share
exact version lookup. Checks cover unsupported future versions and gaps (v1/v3
must reject v2), including legacy 2/1 headers and Ignore policy; normal v1 bytes
match across all declaration paths. Same-version optional fields survive edits,
cloning and new-old-new roundtrips. Unsupported polymorphic versions remain opaque
and are restored by a reader that supports them. Existing lossless version selection,
structural migrations, binary oracles, corruption/IO limits and native cleanup pass.

The first profile passed 48/49: a new assertion incorrectly required retained
unknown fields to keep their ordering relative to known fields. The final check
compares the fully restored canonical encoding instead, without weakening value
or version preservation. No production fix was needed for this ordering.

The document follow-up passed eight scenarios: registry, upgrades, exports, JSON,
minimum version selection, comments and two large-collection cases. It used no
asset-creating scenarios. The asset-based preservation scenario was updated to
reject relabeling a concrete document as an unsupported version; it was not run.
No player/AOT build or new performance measurement was performed.
Runtime C# lines: **5,136 → 5,112** (tests and documentation excluded).

Reports: `Temp/WhimTex/test-runs/version-rules-final.json`,
`Temp/WhimTex/test-runs/version-rules-documents.json`, and
`Temp/WhimSerialize/Isolation/report-c130e499eb7346e7abed603359204cd2.json`.

## Storage API cleanup — 2026-12-04

Unity 6000.7.0a6 / Editor Mono passed all **49 streaming-layouts scenarios /
70,877 assertions**. Registry closure is automatic at serializer construction;
public JSON fields require names, and extension owners expose Extensions.
Coverage includes early missing-dependency failures and retry, reuse of closed
registries, adapted-root diagnostics before IO, explicit named JSON schemas,
independent wire oracles, migrations, unknown fields and native rollback.

The separate WhimSerialize runtime and consumers passed **52 scenarios /
70,889 assertions**, including its NUnit dispatcher, three examples and six literal
README snippets. No Player build or UPM installation. Runtime C# line count changed
from 5,137 to 5,136 in the source module; tests and documentation are excluded.
No performance measurements were made for this cleanup.
Seven WhimTex integration cases passed **1,692 assertions** across
`storage-cleanup-documents.json` (the six passing cases) and
`storage-cleanup-comments-current.json` (the corrected comments case).
They cover document versions/JSON, 65,537-element nested and brush collections,
comments/attachments, editable copies and TIFF roundtrips in memory. The comments
test no longer expects the retired tagged reader: it corrupts current-format
payloads and verifies strict rejection of unknown fields. No Unity assets created;
this set does not claim native Undo/Redo or disk save/reopen coverage.

Reports: `Temp/WhimTex/test-runs/storage-cleanup-final.json` and
`Temp/WhimSerialize/Isolation/report-33b3355ae4e542ff8bd7b3314bd38436.json`.

## Collection preparation simplification

On 2026-12-03 Unity 6000.7.0a6 passed all **48 `streaming-layouts` scenarios /
70,499 assertions** after consolidating collection recognition and factory
selection and removing unused preparation helpers. The existing cache
concurrency/failure tests remain unchanged. Report:
`Temp/WhimTex/test-runs/storage-simplification-final-2.json`.
[Measurements](Cases/Documents/StorageSimplificationMeasurements.md) record
seven fewer C# lines and five fewer preparation allocations; timing is noisy
and does not establish a speed improvement. API and WTRW 2 are unchanged.

## Native ownership and boxing

On 2026-12-03 Unity 6000.7.0a6 passed **48 `streaming-layouts` scenarios /
70,499 assertions**. New cases cover alternating native types, independent
returned allocations, more than 64 tracked containers, rollback after trailing
data, live/custom handlers, nullable adapter null rejection and dictionary-key
error paths. Reused nullable-adapter sessions require zero managed allocation
events; ordinary dictionary keys must not introduce boxing. Native ownership
allows one tracking allocation per container, never per element.

Report: `Temp/WhimTex/test-runs/storage-direct-checks-final.json`.
The [boxing audit and before/after measurements](Cases/Documents/StorageNativeMeasurements.md)
supersede the rejected typed ownership pool and describe the retained direct
checks, remaining boxing and noisy paired Release-source timings.
API and binary format are unchanged.

## Storage error positions

On 2026-12-03 Unity 6000.7.0a6 passed **45 `streaming-layouts` scenarios /
70,173 assertions** after adding Binary/JSON error coordinates. The two new
`StoragePositionTests` entries contribute 252 assertions: fragmented non-seekable
input, truncation inside scalars/text/large blocks, nonzero caller stream origin,
JSON syntax and output failures, exception reuse, and embedded JSON header/field/
trailing-data failures. Original exception instances and paths remain intact.
Two existing exact-message checks now include the position suffix too.

Reports: `Temp/WhimTex/test-runs/storage-positions-final.json` and
`storage-positions-hot-path.json`. The separate hot-path test passes zero allocation
events for reused numeric Binary IO and exactly one result-array allocation for
packed-array reads. A calibrated `GC.Alloc` probe before/after found unchanged
events per operation: Binary read/write 0, JSON write 16 and read 20. JSON uses
its existing allocations; this is not a claim of allocation-free JSON.
`GC.Alloc.Value` is a duration, not a byte count; early probe byte labels were
discarded. The final live `GC Allocated In Frame` probe measured 0 B Binary,
1,036 B JSON write and 3,164 B JSON read per operation; no before/after byte claim
is made from the invalid early labels. The byte counter is editor-wide.
API signatures, Binary/JSON output, migration and unknown-data rules are unchanged.

## Standalone serializer isolation

On 2026-12-03 the separate WhimSerialize package passed **42 scenarios / 5,142
assertions** before and after an Editor script reload in Test6.6. The previous
verification DLL was confirmed unloaded. Runtime and consumers compile into
separate Release assemblies with explicit reference allowlists; five negative
controls reject WhimTex, Mathematics, UnityEditor, NUnit and internal API access.
The actual package NUnit entry runs its 38 cases; three examples and all six
literal README C# snippets also execute. Package metadata and documentation checks pass.

This uncovered two missing cases in the standalone NUnit dispatcher (Transfer
definitions and enum mapping), which are fixed in that repository. The old merged
check called these cases directly and missed the routing error. Runtime code,
API, binary format, project settings and assets are unchanged.

Final reports: `Temp/WhimSerialize/Isolation/report-380d60c663e04e1fa35f56b5d2346c62.json`
and `report-03a02ea1054b40fe917ab144707e06e3.json`. Unity 6000.7.0a6 / Editor Mono,
Collections 6.7.0, Newtonsoft package 3.2.2. This does not verify UPM installation,
actual asmdef import, Test Runner UI discovery, minimum dependency versions or AOT.
The newer four randomized WhimTex cases below remain a separate verification set.

## Randomized storage reliability

On 2026-12-03 Unity 6000.7.0a6 passed all **43 `streaming-layouts` scenarios /
69,921 assertions**. Receipt: `Temp/WhimTex/test-runs/randomized-full.json`.
The four new `streaming-randomized` cases contribute 64,791 assertions:

- `roundtrips`: 64 fixed seeds in Binary and JSON, bounded recursive trees with
  manual/attribute contracts, null/empty collections, Unicode, component blocks,
  nullable values, embedded JSON and structural v1/v2 migrations. Independent
  model comparisons verify the oldest lossless version. New → old → new preserves
  unknown fields while the old owner edits an ID and reorders child records.
- `mutations`: 512 edits per encoding: truncation, bit flip, deletion and insertion.
  Counts, depth and byte budgets bound malformed input. Valid mutations are allowed
  and must stabilize after reserialization; rejected input must report an input
  error, clear the read report and leave the session usable. Every attempt is
  followed by a valid read and comparison against the original model.
- `faults`: 40 positions across each of binary read/write and JSON read/write,
  including the 16 KiB binary buffer boundary. Checks retain the original injected
  exception, stop IO after failure, keep caller streams open and reuse the session.
- `native`: 12 seeds in both encodings, with three nested records and six native
  allocations. Three owner-callback failure positions and trailing-root corruption
  exercise rollback; every attempt is followed by a successful read. Public atomic
  safety handles verify disposal without reading freed memory. Positive/negative
  controls require enabled safety checks, and test cleanup releases surviving
  allocations if a regression fails an assertion.

The fixed xorshift seed is `0x51a7e123`; failures include seed, encoding and operation
index. Re-run the reported scenario with the same source to reproduce it. Review
and run `--profile streaming-randomized` with the normal runner and explicit project
path. The focused run takes about three seconds including Pipeline test compilation
on the checked Editor; this is not a serializer performance benchmark.

All inputs are synthetic and bounded. No production source, asset, document, setting,
public API or binary encoding changed. These checks found no new implementation
failure. They are a deterministic regression corpus, not exhaustive fuzzing, a
security certification, an allocation-exhaustion test or a file-system transaction
test. JSON mutations enter through TextReader; strict binary UTF-8 and independent
wire goldens remain covered by the existing block/reliability cases.

## Automatic schemas for adapters and WhimTex records

On 2026-12-03 Unity 6000.7.0a6 passed the final `streaming-layouts` profile:
**39 scenarios / 5,130 assertions**, including four new automatic-schema cases.
Nine document cases passed **179 assertions**: native save/reopen, copy,
Undo/Redo, unknown fields/resources, textures and nested/brush collections over
65,536 elements. Receipts: `Temp/WhimTex/test-runs/automatic-schemas-final.json`
and `automatic-schemas-final-integration.json`. The frozen before/after document
comparison passed another 32 checks for exact record bytes, JSON and resources.

The separate WhimSerialize copy passed **41 scenarios / 5,128 assertions**,
including three examples, through public Unity AssemblyBuilder in Release.
No Player build or package installation. Runner tests passed 3,455 assertions;
catalog indexes are current. Production compilation passed.

The one-time automatic discovery is more expensive than a handwritten table.
Warm allocations are unchanged; an equal-factory comparison avoids confusing
schema cost with generic object construction. See the
[measurements and methodology](Cases/Documents/StreamingStorageMeasurements.md#automatic-schemas-for-adapters-and-document-records--2026-12-03).

## Transfer-defined contracts and stable enums

On 2026-12-03 Unity 6000.7.0a6 passed all 35 `streaming-layouts` scenarios
(4,873 assertions), including the new two-case `streaming-transfer` profile.
The six current-storage/preservation/texture-asset integration cases passed
136 assertions: migrations, native document reopen, copy, Undo/Redo and unknown
fields with resources. Receipts: `Temp/WhimTex/test-runs/transfer-layouts-final.json`
and `transfer-documents.json`. Only owned temporary fixtures were used.

The separate WhimSerialize copy passed 37 scenarios / 4,871 assertions using
the public Unity AssemblyBuilder; no package installation or Player build.
See [measurements and limits](Cases/Documents/StreamingStorageMeasurements.md#transfer-defined-contracts-and-stable-enums--2026-12-03).

## Collection delegate layer

On 2026-12-01, Unity 6000.7.0a6 passed `streaming-layouts`: **33 scenarios /
4,709 assertions**. Receipt: `Temp/WhimTex/test-runs/collection-layer-layouts.json`.
Ordinary compilation passes. The new 160-assertion override case covers all nine
collection shapes; existing corruption, limits, migration, unknown-data and
concurrency checks remain. No assets or user documents are touched.

Sixteen paired groups use fresh Release modules before and after the change,
with GC.Alloc separately off/on. Full cold attributed collection write/read
medians decrease by about 10%/7% without the recorder, with nine fewer allocation
events during preparation. Public API signatures and exact binary/JSON output
match. See [measurements and limits](Cases/Documents/StreamingStorageMeasurements.md#collection-delegate-layer--2026-12-01).

## Lazy value metadata and buffers

On 2026-12-01, Unity 6000.7.0a6 passed `streaming-layouts`: **32 scenarios /
4,549 assertions**. Receipt: `Temp/WhimTex/test-runs/value-startup-1.json`.
Ordinary compilation passes. New checks cover concurrent handler publication,
nested preparation, separate encoding/Items modes, failure caching and binary
header fast-path validation. No assets or user documents are touched.

Twenty fresh module pairs compare scalar, nested-collection and custom-registration
paths. API signatures and binary/JSON outputs match. Allocations through first IO
decrease by 5–6%; cold latency has no consistent improvement. See the
[complete measurements](Cases/Documents/StreamingStorageMeasurements.md#lazy-value-metadata-and-buffers--2026-12-01)
for all phases, distributions and the distinction between cold modules and a cold
Editor process.

## Attribute type cache

On 2026-12-01, Unity 6000.7.0a6 passed the final `streaming-layouts` profile:
31 scenarios / 4,316 assertions, including 359 cache-publication checks.
Receipt: `Temp/WhimTex/test-runs/contract-cache-final-2.json`. Ordinary compilation also
completed without errors. The scenarios create no assets or user documents.

Four fresh paired module loads and 36 warm pairs compare the preceding generic
table with the private ContractCache in equally optimized assemblies. Preparation
improves from 97.25 to 82.69 ms by median, with no added allocations; fast lookup is
retained. See the complete
[measurement report](Cases/Documents/StreamingStorageMeasurements.md#contract-cache-specialization--2026-12-01)
for scope, distributions and limitations. These are module checks, not a full
document save/open or cold Editor benchmark.


## Collection and component fast paths

On 2026-12-01, Unity 6000.7.0a6 passed all 30 `streaming-layouts` scenarios,
3,957 assertions. `streaming-storage-collection-fast-path` contributes 587
checks for exact binary numeric sequences, independent component-block oracles,
buffer boundaries, fragmented reads, malformed items, full indexed diagnostics,
custom delegates and overrides after caching. Existing migration/unknown-field,
JSON, native collection ownership and registration checks remain in the profile.
Receipt: `Temp/WhimTex/test-runs/collection-final.json`.

The [measurement report](Cases/Documents/StreamingStorageMeasurements.md) separates
paired warm gains from unchanged first-call time and reduced allocation events.
The module keeps the same API and encoding; these are synthetic module checks,
not a production document save/open or Player benchmark.

## External adapters

On 2026-11-30, Unity 6000.7.0a6 passed all 23 `streaming-adapters` scenarios,
2,460 assertions. Report: `Temp/WhimTex/test-runs/adapters-all-1.json`.
The three new scenarios contribute 80 assertions: immutable structs/classes,
Unity Bounds, manual/attribute fields, all supported collection shapes, native
ownership, exact manual binary/JSON equivalence, aliases, minimum versions,
migrations, error paths, opaque subtypes and new-old-new extension preservation.
Explicit wrappers retain item extensions through reordering and edits. Raw
collections preserve positional state and reject detectable ambiguous changes.
No assets, scenes or user documents were created or changed by these scenarios.

## Current document storage

Use the `current-storage` profile for typed document records, TIFF save/reopen,
independent copies, native Undo/Redo, missing texture references, large collections,
unknown-field/resource preservation and generic serializer migrations. The profile
includes StreamingStorage binary/JSON, attribute, collection and diagnostic checks.

The pre-release tagged/JSON reader and intermediate application layouts are retired.
Their transition scenarios are removed from the catalog; frozen originals are not
regenerated. `current-storage-rejection` authenticates an old input and verifies
rejection without modifying the file. Earlier PASS reports are historical evidence.

Review the selected sources, then use the normal runner with `--profile current-storage`
and the explicit project path. File tests own isolated temporary assets and clean up
in `finally`; they never convert user documents.

## Collection handlers

On 2026-11-30, Unity 6000.7.0a6 passed `streaming-collections`: 20 scenarios and
2,380 assertions. Receipt: `Temp/WhimTex/test-runs/collections-full-2.json`.
The four new scenarios contribute 147 assertions:

- Automatic manual/attribute handlers, nested collections and concrete record
  dependencies; dictionary/set initialized, explicit and default comparers;
  duplicate rejection, null/empty and queue/stack extraction order.
- Wire equality against handwritten constructions using the pre-existing array
  APIs, for binary and JSON; no comparer, allocator or CLR-name metadata.
- 2D/3D/4D arrays, zero-length dimensions, row-major values, malformed shape/count,
  nonzero lower bounds and item budgets; a 65,537-element sequence roundtrip.
- Native allocated/uncreated/empty states, explicit allocator selection, occupied
  target rejection, nested/attributed native values and disposal after late field,
  end-of-file, truncation, migration, duplicate-insertion and embedded-JSON failures.
- Unknown fields in collection records and existing cross-encoding protection;
  no partial managed target replacement on a failed collection read.

The existing binary golden, diagnostics, migration, compatibility, malformed-input
and mixed-JSON scenarios passed unchanged in behavior. No scenes, assets or user
documents were created or edited by this profile. The feature remains a module API;
this run does not claim to migrate production document fields to new collections.

`collections-performance-final.json` passes the separate six-check small-record
diagnostic: zero thread-local allocation events for warm binary writes and one
returned-class allocation per read, for both manual and attributed transfers.
Observed auto/manual write was 0.0016/0.0015 ms, read 0.0027/0.0022 ms per operation.
These are single warm observations, not a controlled comparison of collection
throughput or an Editor cold start. Native reads intentionally track one managed
lease per allocated container; the zero-allocation write check concerns the
existing small numeric record, not every collection shape.

The first two diagnostic attempts exposed a measurement problem: the frame-wide
byte counter included an extra 9,558 bytes in different phases. Assertions now
use calibrated `GC.Alloc` events with `CollectOnlyOnCurrentThread`; frame bytes
are still reported as diagnostic totals, with their scope stated. This Editor
reports zero sample Value for individual GC.Alloc events, so those events cannot
provide exact per-thread byte sizes. No thresholds were relaxed in the functional
tests or the thread-local allocation checks.

## Contract diagnostics

On 2026-11-30, Unity 6000.7.0a6 passed all 16 distinct `streaming-diagnostics`
scenarios / 2,233 assertions. Final evidence is the passing scenarios in
`Temp/WhimTex/test-runs/contract-paths-full-2.json` plus
`contract-paths-remaining.json`, which supersedes the old exact-message assertion
in the fast-path case. Both exact-message helpers now check the original message
and the complete diagnostic suffix, without relaxing type or data validation.

The two focused cases add 101 checks: missing concrete dependencies through nested
collections/JSON/historical layouts, repair after failed Seal, recursive types,
polymorphic slots with no known implementation, no factory execution during Seal;
nested array/list paths, duplicate keys, truncation, overflow, caller exception
identity, repeated use of the same exception, embedded JSON, polymorphic records,
factory failures, root failures and serializer reuse. Existing binary goldens,
migrations, unknown-field retention and malformed-input checks remain active.

`contract-paths-before.json` and `contract-paths-performance-after.json` each pass
the separate four-check diagnostic with calibrated public allocation counters.
For 10,000 warm transfers of the same small attributed record:

| Operation | Before | After | Allocated before / after |
| --- | --- | --- | --- |
| Binary write | 0.0014 ms/op | 0.0015 ms/op | 0 / 0 B/op |
| Binary read | 0.0018 ms/op | 0.0018 ms/op | 40 / 40 B/op |

The read allocation is the returned class instance. First observed type preparation
was 42.46 / 43.32 ms, about 58,933 / 59,243 B; the first write after preparation
was 12.33 / 14.96 ms, 1,658 B in each run. These are single observations, not a
controlled cold-start distribution or evidence of a speedup. Preparation metadata
is cached; diagnostic paths and exception Data are allocated only on failures.
These tests use synthetic records, not a full document benchmark or a Player build.

## Catalog index maintenance

After adding or moving a scenario, run `node Tests~/scripts/sync-test-catalog.mjs --write`.
The default mode and `--check` are read-only and exit nonzero when indexes are stale.
This command does not launch tests, Unity, builds or asset changes.

Derived profiles are `regressions`, `source-guards`, `runner`, `diagnostics`, `verify`,
`node` and profiles for each Cases folder (`compatibility-files` for Compatibility).
They follow scenario declaration order. Folder profiles exclude diagnostics; `verify`
excludes diagnostics; `node` contains only Node scenarios without Unity or declared effects.
Each scenario also gets its folder group while keeping its other tags. Curated profiles,
including `core`, `ci-docs` and storage workflows, retain their explicit selections/order.

`framework` independently checks index membership/order against scenario metadata and
tests repair idempotence, preserved invocation metadata and unchanged curated profiles.
Run `framework,editor-readiness-protocol,reload-transport-b,reload-transport-d` for the
read-only Node runner checks. The broader `runner` profile also contains live Editor
scenarios and requires their prerequisites and effect permissions; listing them is not
proof that they ran.

On 2026-11-29, all four Node runner scenarios passed 10,521 assertions after index
repair, including the two previously failing catalog checks. Receipt:
`Temp/WhimTex/test-runs/catalog-runner-fixed.json`. Unity was not invoked for this
metadata-only change; reload tests use mocks and do not claim a real domain reload.

## Large collections

`large-collections-contracts`, `large-collections-boundaries`, `large-collections-file`,
`large-collections-nested` and `large-collections-brush` cover current typed chunks:
65,535 / 65,536 / 65,537 elements, null/empty distinctions, element ordering,
malformed partitions, semantic limits and save/reopen after native Undo/Redo.
All collection sizes use the current chunked layout; no JSON fallback is supported.

## Experimental streaming storage

The 2026-11-29 reliability/simplification audit passed all eight groups, 1,838
assertions. `streaming-storage-reliability` adds 110 checks for malformed unknown
UTF-8/decimal values, byte budgets before allocation, retained-name replacement,
tighter replay limits, relocated opaque values, scope growth/cycles, schema
validation, migration and output exceptions, and session reuse. Seven initial
cases failed against the original code before fixes. The new JSON tests also
cover base64 string limits and failure cleanup without auto-completing output.
Evidence: `Temp/WhimTex/test-runs/storage-reliability-final.json`. The final
benchmark passed 65,552 further assertions; the
[measurement report](Cases/Documents/StreamingStorageMeasurements.md) records the
performance cost and timing variability instead of claiming a speedup.

On 2026-11-28 the isolated module compiled successfully in Test6.6 (6000.7.0a6).
All five `streaming-storage` groups passed, including binary root aliases and
same-length mismatched type IDs, with 826 assertions. The final expanded benchmark
passed 65545 assertions, including packed/generic array parity, zero-allocation
numeric reads/writes and exactly one destination-array allocation per packed read.
See [method, results and limits](Cases/Documents/StreamingStorageMeasurements.md).

The subsequent `Throw` refactor also compiled successfully and passed all five
groups with 857 assertions. Added cases preserve exception types, messages and
argument names for invalid calls, binary input and JSON input. All 95 explicit
throw sites now call the module's shared non-inlined helpers. Evidence:
`Temp/WhimTex/test-runs/streaming-storage-throw-regressions.json`.

The subsequent block-transfer optimization passed all six groups with 1,241
assertions. `streaming-storage-blocks` independently checks wire bytes, every
changed vector/Color/Quaternion layout, row-major matrices, 16 KiB boundaries,
fragmented streams, strict UTF-8, truncation, limits and recovery. Evidence:
`Temp/WhimTex/test-runs/storage-blocks-regressions-final.json`.
The benchmark now also covers packed int arrays and short/long UTF-8 strings.
Its per-payload first-session measurements occur after the shared runtime is warm;
only the initial numeric-record pair after a domain reload represents first use.

The tag/opaque-field/short-string update passed all seven groups with 1,626
assertions. `streaming-storage-fastpaths` adds 385 checks for canonical 1–5 byte
varints, exact invalid-varint diagnostics, fragmented IO, short UTF-8 thresholds,
unknown-data preservation, byte/depth/count limits and recovery. Evidence:
`Temp/WhimTex/test-runs/storage-tags-regressions.json` plus the strengthened
`storage-tags-fast-final.json`. All use the same final production fingerprint.
The expanded benchmark passed 65,552 assertions and now measures short ASCII,
short Unicode, 32 unknown fields and one 128 KiB unknown blob. The latest report
separates the large opaque-data gains from unchanged small-record/first-use costs.

Run `streaming-storage-benchmark` before any serialization calls following a
domain reload to measure first use. Use `--allow-effects temp-files`; it writes
only under `Temp/WhimTex/StreamingStorage`. Repeated runs characterize warm calls,
not another cold domain. These module timings do not measure the production
document adapter or its transitional JSON owner bodies.

For first-call attribution, select one of `streaming-storage-cold-numbers`,
`streaming-storage-cold-scalar`, `streaming-storage-cold-empty` or
`streaming-storage-cold-buffers` after a separate normal domain reload. Do not
combine them into one cold profile. They split schema/session/first IO costs and
compare owned managed/native buffers, without changing production storage or
Profiler settings. All four scenarios passed on 2026-11-29. The registered
`Mono.JIT` marker returned no samples; its zero columns do not measure JIT cost.
See the same measurement report for first-use ranges and native IO limitations.

The first-use optimization passed all seven groups with 1,728 assertions on
2026-11-29. Added dense/sparse layout boundaries, alias-registration atomicity,
immutable version lists, single-version rejection predicates and 15/16/17-element
wire checks. Evidence: `Temp/WhimTex/test-runs/cold-opt-regressions-fixed.json`.
The expanded benchmark passed another 65,552 assertions. Its invocation in this
comparison follows the cold-read diagnostic, so its first-session rows describe
a warm runtime; they must not be reported as cold calls.

Use `streaming-storage-cold-read` for a genuinely first read: its bytes come from
an independent BinaryWriter oracle, with no module write preceding it. Numbers
now measures five repeated read/write batches after the first-call phases.
Both scenarios require their own domain reload and `--allow-effects temp-files`.
Only instrumentation is calibrated. Allocation bytes cover the whole Editor;
zero main-thread allocation events remain the check for the reused numeric path.
Native buffer implementation is deferred; the buffer diagnostic is prior research.

The initial Safe Mode was caused by a missing generic-collection import in the
new module, now fixed. The initial managed-thread allocation counter returned
zero even for deliberate allocations; those allocation results were rejected.
The final benchmark calibrates public Unity allocation recorders before measuring.

## FX identity and explicit shader storage

On 2026-11-21, all eight `fx-identity-v1` groups passed in Test6.6
(Unity 6000.7.0a6), with 3031 assertions. Coverage includes shared and forward FX
references, invalid IDs, stable selectors and parameter addresses, independent
copies, preset parameter/layout remapping, copy-on-write, two native Undo/Redo
cycles, and ordinary JSON/TIFF save/reopen/resave. Active Code and Graph FX retain
their pixels after copying and reopening within 1e-5 per RGBA component.

Raw codec/copy cases compare authored nulls and different Draft/Working values.
Native Undo and file cases initialize native serialization before their baseline;
the TIFF case also renders once to apply current values to Working. Every stored
field is then compared, including inactive programs and disabled/shared effects.
No user document or user Undo records were changed. Temporary assets were removed.

The JSON/TIFF `document-versioning-v1` regression entries passed again (1104
assertions), as did all 11 `ci-docs` contracts. Receipts are in project
`Temp/WhimTex/test-runs/fx-identity-v1-verified.json`,
`document-fx-v1-final-baseline.json` and `2026-11-21T11-51-16.312Z-95528.json`.
This is targeted coverage, not a run of the entire historical test catalog.

## Document format v1

On 2026-11-21, all five `document-versioning-v1` entries passed in Test6.6
(Unity 6000.7.0a6), with 1315 assertions. Registry aliases, ordered migrations,
minimum lossless exports, malformed versions, optional IDs and every JSON write
mode are covered. Native TIFF checks include nested groups, Graph and inactive
Code, shared disabled FX, comments, exact Drawing RGBA, deferred decoding,
resave before pixel access and independent editable copies. Composite pixels
match before/after reopen within 1e-5. Only owned temporary documents were used.

All 11 `ci-docs` contracts passed; the document schema and 47 bundled recipes were
updated to v1. This is a targeted format check, not a run of the entire historical
test catalog. Earlier document fixtures require an explicit contract update.

## Cellular axis jitter

On 2026-11-18, all 16 `shader-axis-jitter` groups passed in Test6.6: 139 GPU cases
and 382132 assertions. Cellular 1D/2D/3D and Triangle Voronoi cover both distributions,
axis masks, connected scalar/vector inputs, zero-axis anchoring during Evolution,
positive/negative whole-period translations, Filtering, geometry outputs, sampled
Fractal and JSON. All 72 pre-change scalar reference images authenticate against
their SHA-256 manifest. Maximum native/SVM difference is 1.20e-7; maximum difference
from the scalar reference is 5.97e-8. Shader warnings/errors are rejected.

`shader-axis-jitter-ui` passed 13 checks for actual port types, hidden component
retention and dimension Undo/Redo. Owned windows/documents were closed and caller
render state was restored. No user document was modified. Cold imported SVM variants
were prepared separately; 3D preparation took 149 seconds and Triangle preparation
72 seconds, so these are result checks rather than cold-compilation performance claims.
Numerical suites use short 60-second groups after preparation. The summary and
individual runner receipts are under project `Temp/WhimTex/CellularAxisJitter` and
`Temp/WhimTex/test-runs`.

## Color-field Hue dragging

On 2026-11-18, `color-field-hue-drag` passed 774 checks in Test6.6, covering
HSV/HDR/signed RGB, unchanged alpha, achromatic values, native field dimensions
on a narrow panel, one-step Undo/Redo, Escape, disabled/mixed fields, capture and
detach cleanup. Actual parameter-group and Shader Graph port labels also passed;
the graph gesture preserves node position, branch selection and wire state.
Public UI Toolkit events drive the gestures in owned windows/documents. Native OS
pointer dispatch is not automated. `color-picker-fields-v2` passed its nine
existing opening, HDR, cancellation and source-lifecycle checks. Receipts:
`Temp/WhimTex/test-runs/color-hue-drag-valid-graph.json` and
`Temp/WhimTex/test-runs/color-hue-picker-regression.json`.

## Reroute replacement

On 2026-11-18, `shader-node-replacement-reroute` passed 615 checks in Test6.6.
The suite verifies active main-port declarations across built-in modes, Color
and numeric fan-out, control-first layouts, sampler secondary outputs, open
Reroutes, Boolean/matrix paths, custom functions, Sub Graph interface IDs,
downstream Reroute type checks, function pruning and one-step Undo/Redo.
The existing replacement model and UI cases also passed. All documents/windows
were owned by the tests. Receipts are in project
`Temp/WhimTex/test-runs/reroute-replacement-03.json` and
`Temp/WhimTex/test-runs/reroute-replacement-regressions.json`.

## Complete node catalog atlas

On 2026-11-17 the final Lerp, Inverse Lerp and Remap diagrams brought the shared
atlas to 207 entries. The bake verified vertical mirroring for Inverse Lerp and
preserved all 204 other tiles, including gutters. Unity displayed all three at
32×32 in Nodes and Create Node. Narrow layout and Compact/Thumbnails switching
passed. Browsing did not add executable cache entries.

## Input catalog symbols and coordinates

On 2026-11-17, Test6.6 added Constant/Value symbol tiles and rebaked UV/Canvas
Position. All 175 unaffected tiles retain identical pixels. The 179-entry atlas
stays 544×1564. All four thumbnails display at 32×32 in Nodes and Create Node;
narrow layout and Compact/Thumbnails switching passed without increasing the
executable cache (3 entries). Reports and captures: `Temp/WhimTex/CatalogInputs/`.

## Clipped sine catalog examples

On 2026-11-17, Test6.6 rebaked Clamp and Saturate from the same sine input.
The 256 native HLSL samples match the reference formulas within 4.48e-7.
At 32×32 all 16 tested plateau-edge pixels retain a clear green stroke.
Both catalogs, narrow layout and Compact/Thumbnails switching passed; the
executable cache stayed at three entries. All other 175 atlas tiles are unchanged.
The report and labeled sheet are in project `Temp/WhimTex/CatalogClamp/`.

## Shader Graph arrangement

On 2026-11-17, `shader-graph-arrangement` passed 16 checks in Test6.6: Shader
and FX authoring, new and fixed coordinates, Sub Graph scope, document roundtrip,
real context menu, node and field separation, note clearance and Undo/Redo.
An additional detached copy of the 37-node editing fixture was submitted to the
agent edit path with all 37 positions omitted. Measured UI footprints did not
overlap. All 42 wires appeared, main and intermediate shader sources were equal,
and the native compile counter did not change. The fixture's Hue input was adapted
to current units only in Temp. The report is `Temp/WhimTex/test-runs/shader-graph-arrangement-final.json`.

## NaN and infinity catalog symbols

On 2026-11-17 the Is NaN and Is Infinite symbol tiles passed the atlas checks.
The 177-entry atlas preserves all previous 175 tiles. Both symbols display at
32×32 in Nodes and Create Node. Narrow layout and Compact/Thumbnails switching
passed, with no new entries in the executable cache. The report and labeled
sheet are in project `Temp/WhimTex/CatalogSymbols/`.

## Rounded Star and Shape mode order

On 2026-11-18, `shader-utility-nodes` passed 57 GPU cases and 203985 checks in
Test6.6. Rounded Star covers Out and signed Distance, zero/default/full and clamped
rounding, two and 64 tips, extreme inner radii, collinear corners, rotation and
nonuniform Size. Distance agrees with independently tessellated circular fillets
within 0.0003 UV units. Maximum HLSL/SVM difference is 1.90e-5; compiler warnings
and errors are rejected. Current JSON/native roundtrips retain mode identities.
`shader-utility-ui` passed 24 checks, including adjacent rounded variants, the
Roundness/InnerRadius ports and mode Undo/Redo. Owned windows/documents were closed;
the user graph was not changed. Reports and captures are under project `Temp/WhimTex`.

## Circle diagrams for logic nodes

On 2026-11-17 the And, Or, Not, All and Any recipes matched their approved
prototype tiles pixel for pixel, including the three-circle All and Any diagrams.
The 175-entry atlas retains the preceding 170 tiles. All five display at 32×32
in Nodes and Create Node. Narrow layout and Compact/Thumbnails switching passed.
The executable cache stayed at six entries while browsing. Reports and the
labeled sheet are in project `Temp/WhimTex/CatalogLogic/`.

## Catalog coordinate, vector, logic and math examples

On 2026-11-17, Test6.6 baked 38 native examples into the 170-entry atlas.
All 132 preceding tiles and their gutters remain pixel-identical. The 19 curve
profiles match their reference formulas within 2.01e-5 at 256 samples. Tangent
agrees within 5.16e-7 in the visible range and the curve breaks at its pole.
All 38 display at 32×32 in Nodes and Create Node, including the narrow panel
and Compact/Thumbnails check. The executable cache stayed at 46 entries.
Seven separate HLSL prototypes were checked in temporary catalog windows.
The atlas used for that comparison was temporary. The bake report and labeled
sheets are in project
`Temp/WhimTex/CatalogComplete/`.

## Catalog alpha, color conversion, trigonometry and rays

On 2026-11-17, Test6.6 baked seven new catalog examples and preserved the
previous 125 tiles pixel for pixel. The sine, cosine and inverse soft sign
profiles match their reference formulas within 2.99e-7 at 256 samples.
The reflected and refracted rays pass through their expected positions.
All seven appear at 32×32 in Nodes and Create Node. The narrow Nodes panel
and Compact/Thumbnails switching passed. The executable-cache count stayed
8 → 8 while browsing. Captures and verification are in project
`Temp/WhimTex/CatalogRays/`.

## Catalog drag presentation

On 2026-11-17, `shader-palette-drag` passed 658 checks in Test6.6: 211 catalog
candidates leave the graph, registered ports, preview queue and code-caret cache
unchanged until placement. Public UI Toolkit drag events verify movement and drop
alignment at 0.4x/1x/2x zoom, Escape, invalid drop, one-node insertion, Undo/Redo,
stale payload and window rebuild cleanup. The shared node UI was visually checked
with `capture_editor_element`. The native OS drag-start gesture is not automated
by this test; it uses the existing StartDrag path and injects UI Toolkit events.
No user document was changed. Receipt: `Temp/WhimTex/palette-drag-final.json`;
image: `Temp/WhimTex/palette-drag-preview.png`. Final compilation has no new
WhimTex warnings; the unrelated duplicate Localization-provider warning remains.

## Catalog math, derivative and alpha thumbnails

On 2026-11-17, twelve native catalog recipes passed the bake and UI checks in
Test6.6. The five curves agree with their reference formulas at 256 samples
within 1.79e-7. The 125-entry atlas preserves the previous 113 tiles and gutters
pixel for pixel. All twelve appear at 32×32 in Nodes and Create Node. A narrow
Nodes panel and Compact/Thumbnails switching passed. The executable-cache count
stayed 12 → 12 while browsing. The captures and labeled sheet are in project
`Temp/WhimTex/CatalogEffects/`.

## Shader Graph angle units

On 2026-11-17, `shader-angle-units` passed in Unity 6000.7.0a6: 115 GPU cases,
including 113 HLSL/SVM comparisons and two native Scatter fallback cases. Maximum
HLSL/SVM difference was zero; maximum independent numeric error was 9.54e-7.
The suite covers all nine conversions across Float–Float4, connected values,
negative/multiple turns, fingerprints and JSON, Polar roundtrip, Twirl falloff,
Hue/full/empty/wrapped Hue Range, cyclic Noise Sine Wave, randomized Tile UV,
Scatter Rotation/connected Rotation Map, three axis-rotation units, and retained
Gradient Factor degrees in all modes. The existing math-mode regression also passes.
An owned temporary window verifies From/To, axis Unit, visible unclipped unit labels,
Undo/Redo and persistence. No user graph or asset is modified.

The final run restores caller render state and flushes/separates owned Undo records;
no new console warning/error was emitted. Earlier test-harness failures are not the
final verdict. Receipt: project `Temp/WhimTex/test-runs/angle-units-final.json`.
The generated JSON schema, source-documentation checks and all 11 `ci-docs` cases
also passed. Node thumbnail recipes preserve their prior angles/density using the
new units; existing user values are not migrated.

## Range and discontinuous catalog curves

On 2026-11-17, Range Mask, Step, Sawtooth Wave, Square Wave, Absolute and Saturate
passed targeted native-HLSL baking checks. Their 256-sample profiles match the
reference formulas exactly except Range Mask (maximum error 1.20e-7). Four existing
tiles gained overlays and two entries were added; the remaining 107 tiles, including
the four previous curve thumbnails, are pixel-identical. The 113-entry atlas is
544x1020; final curve pixels have matching extruded gutters. Discontinuities use
vertical jump markers rather than interpolated ramps.

Owned-window checks passed for all six in Nodes and Create Node, a 190px panel,
and Compact/Thumbnails switching. Executable-cache count stayed 7 → 7 while browsing.
User graphs/documents were untouched. These are targeted bake/UI diagnostics,
not a registered test suite. Receipts, catalog captures and the labeled contact
sheet are in project `Temp/WhimTex/CatalogCurveBatch/`: `verification.txt`,
`ui-verification.txt`, `nodes-*.png`, `create-node-*.png` and `new-thumbnails.png`.

## Curve overlays in catalog thumbnails

On 2026-11-17, Sample Curve, Power, Smoothstep and Triangle Wave were rebaked
through actual HLSL and the permanent curve-overlay helpers. All four were finite,
nonconstant and opaque; atlas gutters match the final edge pixels. The other 107
tiles and all UV rectangles remained identical. The atlas remains 544x952.
Smoothstep's 256 HLSL samples match its remapped cubic within 1.37e-7 and have
exactly eight samples on each plateau, equivalent to one pixel per edge at 32px.

Owned-window checks and captures passed for all four in Nodes and Create Node,
190px panel width and Compact/Thumbnails switching. Executable-cache count stayed
5 → 5 during browsing. User documents were untouched. These are targeted bake/UI
diagnostics, not a registered test suite. Receipts and the labeled contact sheet
are in project `Temp/WhimTex/CatalogCurveApply/`: `verification.txt`,
`ui-verification.txt`, `nodes-*.png`, `create-node-*.png` and `new-thumbnails.png`.

## Wave, shape and sampling thumbnails

On 2026-11-17, eight actual HLSL examples passed finite/nonconstant pixel checks:
Noise Sine Wave, Sawtooth Wave, Square Wave, Triangle Wave, Sphere Mask, Combine
Distance, Sample Gradient and Sample Curve. The 111-entry 544x952 atlas preserves
all 103 previous tiles and padding pixel-for-pixel. Owned-window checks passed for
all eight in Nodes and Create Node, a narrow panel, and Compact/Thumbnails switching.
Executable-cache count stayed at 1 after the final import and while browsing.

Visual inspection found a stale-image defect in reused Nodes rows: UV properties
were correct but the rendered image still belonged to an earlier row. Explicitly
invalidating the image repaint when texture/UV changes fixed the reproduced case;
the second run's captures show the correct masks and curve after changing searches.
This is a targeted bake/UI diagnostic, not a new registered test suite. User graphs
and documents were untouched. Receipts: project `Temp/WhimTex/CatalogWaves/`, with
`verification.txt`, `ui-verification.txt`, before/after Nodes captures and the sheet
`new-thumbnails.png`.

## Pattern and math catalog thumbnails

On 2026-11-17, eight native HLSL examples passed finite/nonconstant pixel checks:
Fractal, Scatter, Range Mask, Step, Smoothstep, One Minus, Power and Blackbody.
The incremental atlas update preserved all 95 existing tiles pixel-for-pixel,
including their extruded padding. The resulting atlas has 103 entries at 544x884.
An owned-window UI diagnostic verified every new 32x32 image in Nodes and Create
Node, a narrow Nodes panel, and switching Compact/Thumbnails. Browsing retained
the executable-cache count at 9; no graph or user document was edited.
Receipts and captures: project `Temp/WhimTex/CatalogPatterns/verification.txt`,
`ui-verification.txt`, `nodes-*.png`, `create-node-*.png` and `new-thumbnails.png`.
These are targeted bake/UI diagnostics, not an additional registered test suite.

## Catalog row heights and category folding

On 2026-11-17, `search-dropdown-uitk` passed 5499 checks in Unity 6000.7.0a6.
It covers mixed 35px/compact rows, exact content height before visiting offscreen
entries, top/bottom scrolling, mode changes, search/clear, empty results, resizing,
keyboard navigation, category return and a bounded pool of visible row elements.
Folding checks collapse and reopen every root category, repeat nested folding three
times through the native toggle callback, retain nested expansion, check row gaps
and overlaps, and keep filtered foldouts separate from ordinary expansion state.
The popup's reopening, focus, selection and owned-window cleanup checks also pass.
Hierarchy indentation is compared with an actual native TreeView; expanded Nodes
were visually checked in both display modes, along with the mixed-row popup.

The independent geometry audit reproduced an expanded Nodes extent of 5667 instead
of 6889px, and a mixed Create Node extent of 1840 instead of 2200px. After the fix,
both equal the sums of their row heights immediately and remain exact after scrolling.
Receipt: project `Temp/WhimTex/test-runs/catalog-heights-02.json`; geometry logs and
owned-window captures: `Temp/WhimTex/CatalogHeightAudit/` and `Temp/WhimTex/dropdown-check/`.
The Editor console contained no errors after the run. User documents were not changed.

## Filter Quality

On 2026-11-17, `shader-filter-quality` passed in Unity 6000.7.0a6:
48 GPU cases and integration/UI checks (476914 checks total). Both Standard and
High cover Blur, ordinary Sharpen, Dilate and Erode at zero, subpixel, fractional,
negative and large Radius, including a connected control. Polynomial variance,
sinusoid response and independent extrema checks retain signed HDR and independent
RGBA. Eight explicit Buffer cases verify native producers with SVM continuation;
their HLSL/SVM difference was zero. Ordinary unbuffered filters keep native fallback.
The owned UI check covers all four dropdowns, label bounds, Standard defaults,
High selection, Adaptive hide/restore and current JSON persistence. High Blur also
passes composition, both group modes, hidden Layer input, clipping, thumbnails,
raster export and caller render-state checks. Shader diagnostics were clean.
Receipt: project `Temp/WhimTex/test-runs/filter-quality-verified.json`.

## Automatic filter sampling density

On 2026-11-17, after removing Minimum Kernel, the existing
`shader-color-values-filters-native`, `shader-color-values-varying` and
`shader-image-filters-adaptive-sharpen` suites passed in Unity 6000.7.0a6:
32 GPU cases / 262851 checks. Native filtering preserves signed HDR and independent
RGBA; the varying-field oracle error was at most 5.96e-8. Adaptive Sharpen's
HLSL/SVM difference was at most 1.87e-9. Ordinary filters retain native fallback.
Compilation and tested shader diagnostics were clean. No user graph was modified.
Receipt: project `Temp/WhimTex/test-runs/automatic-filter-density.json`.

## Frozen input buffer reuse

Follow-up on 2026-11-17: `frozen-lifecycle-8k`, `frozen-inputs-cross-surface`,
`frozen-inputs-reuse`, four `paint-undo-reuse-exact-*` and `drawing-gpu-undo-budget`
passed after limiting idle snapshots to one surface (8 cases / 37184 checks).
Four real 8K HDR layers in two owned documents retain 576 instead of 2304 MiB
of idle snapshots; closing both destroys all owned surface/input resources.
Native Undo/Redo, masks, protected signed HDR, concurrent active leases and the
memory cap passed. Selection/window clicks and long-session physical VRAM were
not measured. See [lifecycle audit and receipts](Cases/Painting/FrozenInputLifecycle.md).

On 2026-11-17, `frozen-inputs-reuse`, `tiled-paint-readiness-core`,
`drawing-gpu-undo-budget` and all four `paint-undo-reuse-8k` cases passed after
snapshot allocation reuse (32756 checks). They cover full-byte small input copies,
changed contents, format/size and filtering, sRGB, signed HDR/hidden RGB, Cancel,
Commit, resource loss, caller lifetime, allocation failure, cap eviction and exact
8K Brush/Pencil Undo/Redo inside/outside Transform. The unchanged benchmark fixture
ran eight before and eight after cases (14144 checks per phase); compared stamp
probe bytes agree in every mode/location. Readbacks stay bounded to real 1x1 probes.
See [timings and retained-memory tradeoff](Cases/Painting/FrozenPaintInputsReuse.md).
Receipts: project `Temp/WhimTex/test-runs/frozen-reuse-{before,after,edges,regressions}.json`.

## Frozen paint inputs on 8K

`frozen-inputs-8k` and `frozen-inputs-breakdown` are opt-in diagnostics, not optimizations.
They passed nine scenarios / 14003 checks on 2026-11-17, Unity 6000.7.0a6 / D3D12.
The matrix measures 2048/4096 px first stamps inside/outside Transform with a soft R8
mask, R/A writes protecting G/B, both, and neither. Sixteen samples per mode/path
compare uninterrupted production painting with separately fenced production capture.
Every sample yields to Editor update; readbacks originate only from actual 1x1 probes.
The original direct-8K-readback pilot caused a driver allocation failure and is excluded.
No production code, user document or Undo history is changed. See the
[timings, memory, method and limits](Cases/Painting/FrozenPaintInputsBenchmark.md).

## Connected uniform Median Radius

On 2026-11-17, Unity 6000.7.0a6 / Direct3D12 / RTX 5060, `shader-median-uniform`
passed 352547 checks: Value, Float/Int/pixel-unit parameters, math with Reroute,
Time, changing radius across 0/2/3 without rebuilding, varying UV and opaque-code
fallback, unchanged/source-only cache reuse, and scalar-readback sharing between
native and hybrid SVM consumers. On the signed HDR RGBA fixture (including hidden
RGB and alpha outside 0..1), CPU-sort and HLSL/SVM maximum errors were both zero.
The uniform proof is intentionally conservative; it does not inspect user HLSL.

The final shared-runtime regression run also passed `shader-median-dense` (184372),
`shader-median-tiles` (1060926), `shader-median-integration` (81935),
`shader-image-filters-median` (114942) and `shader-kuwahara-tables` (262196 checks).
The integration graph uses connected Radius and checks composition, both group modes,
hidden Layer input, clipping, thumbnails, raster export and render-state restoration.
Partial-tile selection stays exact; the documented final bilinear read difference
on the non-power-of-two HDR fixture remains unchanged.

The initial before-code benchmark used a connected Value and measured source edits
at 1.936 / 3.044 / 10.793 / 42.401 ms for radii 4/8/16/32. The final diagnostic pairs
the preserved direct fallback with uniform preparation in one session, using the
same 256x256 random RGBAFloat source. Three warm-ups and seven measured renders per
path include CPU submission, all preparation, and GPU completion via a one-pixel
readback. Source-only edits invalidate the input stamp outside the timer. Radius
edits use unique fractions with alternating integer radii r/r+1, so neither scalar
nor final-image cache hits can substitute for the timed recomputation. Both retain
the same full square sample areas. Medians in milliseconds:

| Radius | Direct: source edit | Uniform: source edit | Direct: radius edit | Uniform: radius edit |
| --- | ---: | ---: | ---: | ---: |
| 4 | 1.220 | 1.346 | 1.194 | 1.249 |
| 8 | 2.892 | 1.448 | 3.279 | 1.612 |
| 16 | 10.782 | 2.900 | 11.031 | 3.318 |
| 32 | 42.628 | 7.662 | 44.540 | 8.703 |

Small radii do not have a demonstrated speedup; a changed uniform expression has
one synchronous 1x1 GPU readback, cached and shared within the document. Preparation
is still restricted to ordinary root UV/scope, and opaque or pixel-varying Radius
keeps exact direct evaluation. No additional scratch-memory allowance was introduced.
These are render timings, not shader-compilation or full Editor interaction timings;
other devices and the no-compute prepared fallback were not exercised here.

Receipts: project `Temp/WhimTex/test-runs/median-uniform-before.json`,
`median-uniform-02.json`, and `median-uniform-regressions.json`. The first uniform
comparison omitted the normal SVM value-snapshot update; its corrected rerun passed.
The first paired benchmark detected a cached initial radius rather than real work;
unique fractional edits fixed the fixture and the final run asserts recomputation.

## Full-area Median

On 2026-11-17 in Unity 6000.7.0a6 / Direct3D12 / RTX 5060, the full-square
Median passed `shader-median-dense` (110644 checks), `shader-median-integration`
(81935), `shader-image-filters-median` (114942) and the shared-preparation regression
`shader-kuwahara-tables` (262196). The Median cases cover negative/HDR RGBA,
independent channels including transparent RGB, all five numeric input types, radius
rounding/zero, dynamic Radius fallback, cache reuse/invalidation and SVM continuation.
Integration covers composition, both group modes, hidden Layer input, clipping,
thumbnails, raster export and caller render-state restoration. All fixtures are owned
transient objects; user documents and project assets are unchanged.

`shader-median-tiles` additionally passed 1060926 checks on 257x257, including
one-pixel partial tiles and both sides of the 128/256 boundaries. Exact prepared
medians match the independent CPU sort without error; HLSL/SVM difference is zero.
The final bilinear texture read differs from the exact texel by at most 0.00479126
on this HDR fixture (values up to 1000), due to floating-point UV roundoff at this
non-power-of-two size. Tests inspect the prepared texture separately, preserving
the strict selection oracle rather than hiding it behind display tolerance.

Timing compares full-area direct evaluation with the prepared sorted-column path,
not the former sparse nine-sample filter, which performs a different operation.
Both paths use the same random RGBAFloat source and include every sample. Timings
include CPU submission and GPU completion via a one-pixel readback, after one
warm-up and with five measured renders. Source stamps change outside the timer;
the test asserts real recomputation rather than cached-image reads. Two runs at
256x256 gave these medians in milliseconds:

| Radius | Direct full area | Prepared columns |
| --- | ---: | ---: |
| 4 | 1.31 / 1.94 | 1.41 / 4.58 |
| 8 | 2.98 / 3.21 | 2.01 / 2.28 |
| 16 | 10.68 / 10.79 | 3.79 / 3.89 |
| 32 | 41.89 / 42.31 | 7.53 / 7.79 |

Large-radius speedups are about 1.4-1.5x, 2.8x and 5.4-5.6x at 8/16/32.
Radius 4 has no demonstrated gain and more variable preparation overhead. These
are not cold shader-compilation timings or guarantees for another GPU/graph.
Sorted scratch storage is bounded to 32 MiB and only active components are processed;
source/result textures are separate. Pixel-varying/opaque Radius, connected UV and
sampled scopes keep exact direct evaluation; uniform Radius is covered above. The no-compute prepared-image fallback is implemented but
was not exercised on separate hardware; direct HLSL selection was exercised.

Receipts: project `Temp/WhimTex/test-runs/median-09.json`, the successful benchmark
entry in `median-10.json`, and `median-11.json`. The initial partial-tile assertion
in `median-10.json` used an absolute tolerance for the bilinear display read; the
follow-up separates exact selection from sampling and also checks SVM parity.

## Brush composite compiler diagnostics

On 2026-11-17 in Unity 6000.7.0a6 / Direct3D12, removing only the explicit
`[branch]` hint on `CompositePendingBrush`'s dirty-rectangle early return eliminated
the potentially-uninitialized-value warnings in `Commit`, `CommitTracked` and raster
Blend: three diagnostics before, zero after. Conditions and pixel arithmetic are unchanged.

An authenticated pre-change capture and the changed shader produced identical Half
bytes in all 510 cases (170 per backend, 1,007,760 bytes). The matrix covers every
blend mode, Standard/HDR, Stroke/Stamp, pressure opacity, channel masks, hidden RGB,
eraser, selection wrapping/mapping and dirty bounds on a non-power-of-two target.
Output SHA-256: `5bfc23fd30e5c612d14f3b787f2570a514daa0148e1c8ff9c0409a087d56ac27`.
This verifies the active graphics backend; other backends were not exercised.

All 11 follow-up scenarios passed: `brush-buffered-stroke-v1`,
`brush-buffered-compute-v1`, `brush-buffered-raster-v1`, the four `paint-undo-reuse-8k`
cases (2048/4096 inside/outside Transform), `drawing-native-undo-conversion`,
`drawing-native-undo-tracking`, `paint-undo-reuse-conversion` and
`tiled-drawing-history-new-layer`. They cover frozen rendered references, composition,
groups/Target, clipping, thumbnails/export, render-state restoration and exact history.

Receipts in project `Temp/WhimTex/test-runs`: `brush-composite-warning-before-r2.json`,
`brush-composite-warning-after.json` and `brush-composite-warning-regressions.json`.
Raw baseline, source copy and manifests are in `Temp/WhimTex/brush-composite-warning`.
The diagnostic entries are intentionally separate: run ID `brush-composite-warning-before`
before a source change, then `brush-composite-warning-after` after importing the change.
Capture refuses to overwrite its baseline; comparison authenticates the fixture,
dependencies and pixels. Do not regenerate a baseline with the candidate to claim parity.

## Static node catalog thumbnails

On 2026-11-17 in Unity 6000.7.0a6, `search-dropdown-uitk` and
`search-dropdown-popup-render` passed 70 checks; `shader-node-create-uitk` and
`shader-node-connected-uitk` passed separately. Coverage includes virtualized keyboard
navigation, saved category scroll, search, disabled entries, popup lifecycle, mode
changes while open, shared atlas use, icon fallback, unchanged executable-cache count,
node creation/connection and Undo/Redo. One combined run could not open the creation popup; both creation cases passed
in an isolated run. The cause of that intermittent open failure was not established at the time. Earlier failures
caught restoring scroll before the collection layout completed; the fix waits until
that layout pass has finished.

Receipts: project `Temp/WhimTex/test-runs/2026-11-16T22-26-19.513Z-147740.json`
(popup checks pass, creation check fails) and
`2026-11-16T22-27-43.398Z-190436.json` (both creation checks pass).
Owned temporary views were inspected at 282 and 190 logical pixels wide. No user
document was changed. All 24 baked examples have finite, nonconstant output.

A 210-entry search at 282×600, 15 alternating whitespace queries, measured median
synchronous CPU preparation at 20.52 ms before and 1.35 ms in Thumbnails / 1.55 ms in
Compact after. The old popup created 210 row elements; the new popup realized 16 / 29.
These are CPU construction timings, not end-to-end input-to-display latency or shader
compilation benchmarks. Browsing in both modes left executable-cache entries at 1/1.
Raw captures and timing notes remain in project `Temp/WhimTex/CatalogThumbnails`.
The shared 544×204 RGBA atlas is 96,569 bytes on disk, with no mipmaps or readable copy.

The follow-up Compact regression reproduced a fixed-height virtualization mismatch:
after changing 38 to 22, existing TreeView wrappers retained their actual 38px height.
The initial mode tests only checked the configured height and missed this live-switch
failure. Rebuilding wrappers only when the row size changes fixes both catalogs.
The expanded `search-dropdown-uitk` and `search-dropdown-popup-render` passed 311 checks,
including actual wrapper heights, all 14 root categories, repeated mode changes with
expanded/search-filtered rows, retained selection and popup scrolling. The actual
palette was also rendered before/after at 470px wide and tested at 282px wide.
Receipt: project `Temp/WhimTex/test-runs/2026-11-16T22-39-51.468Z-72896.json`;
before/after captures and height readings: `Temp/WhimTex/CatalogSwitch`.

The subsequent mixed-height catalog change passed `search-dropdown-uitk` (394 checks)
and `search-dropdown-popup-render` (5). Icon/category rows measure 22px in Nodes and
20px in the popup; thumbnail rows measure 35px around unchanged 32px images. Coverage
includes an 80-entry alternating image/icon list, scrolling to distant entries,
returning to a category with the same visible item and within-row offset, mode changes,
search, selection, virtualization and unchanged executable-cache count. Variable-height
scroll restoration is checked by the visible anchor, since the native controller
estimates the extent of unrealized rows. Receipt: project
`Temp/WhimTex/test-runs/2026-11-16T23-03-13.688Z-34752.json`.
Rendered examples: `Temp/WhimTex/dropdown-check/mixed-thumbnails.png` and
`Temp/WhimTex/CatalogSwitch/mixed-heights-filtered.png`.

The Create Node follow-up on 2026-11-17 reproduced two silent opening failures in
the shared popup: an existing menu was only closed, and requests within 50 ms of
closing any menu were discarded. The same four-request native-window probe changed
from one successful opening and three rejected requests to four attached popups.
The fix replaces the previous popup and removes the global cooldown; it does not
add a retry or delay. Probe output: project
`Logs/WhimTexCatalogStaging/popup-open/before.json` and `after.json`.

Expanded checks cover repeated same-tick reopening after Close, Escape, focus loss
and context invalidation, switching owners, retiring callbacks, creation/connection
without duplicate nodes and native Undo/Redo. `search-dropdown-uitk` passed 479 checks,
actual popup rendering 5, creation 19, connected creation 20, replacement model 41
and replacement UI 268. The replacement UI test was updated for nested Math
categories and deferred virtualized row creation; rendered highlighting remains
covered by the shared popup tests. Receipts:
`Temp/WhimTex/test-runs/2026-11-17T04-02-46.758Z-34308.json` (five passing cases,
then the stale synchronous row assertion fails) and
`Temp/WhimTex/test-runs/2026-11-17T04-03-59.990Z-123472.json` (creation, connected
creation and updated replacement UI all pass). Owned windows were closed and the
Editor returned ready; user documents were unchanged.


The catalog-art follow-up on 2026-11-17 compared 68 rendered candidates, then updated
the 17 existing noise examples with catalog-only framing and fixed display levels.
The other seven tiles are pixel-identical; all 24 remain opaque and nonconstant, with
unchanged manifest rectangles, 544x204 atlas size and node creation defaults. The PNG
is 75,824 bytes. Recipes and levels are recorded in
`src/Editor/NodeThumbnails/README.md`.

Actual Nodes and Create Node views were inspected at 32x32 image size, including
Nodes at 282px and 190px panel widths and switching Compact/Thumbnails. Browsing
left shader-executable cache entries at 13/13. `search-dropdown-uitk` and
`search-dropdown-popup-render` passed; receipt:
`Temp/WhimTex/test-runs/2026-11-17T04-37-21.361Z-132760.json`.
Before/after captures and candidate/atlas checks remain in project
`Temp/WhimTex/CatalogArt`. This verifies static catalog presentation, not a frame-time
benchmark. Related gradient-noise families still share a visual character.

The filter/UV catalog follow-up on 2026-11-17 adds 38 examples: all 16 Filter
and 21 UV nodes plus Sample Texture as the unchanged common reference. The baker
evaluates their real HLSL programs and intermediate passes sequentially. The 24
existing tiles are pixel-identical when matched by kind; all 62 tiles are opaque
and nonconstant. The atlas is now 544x544, PNG 245,774 bytes, with the same
uncompressed/no-mipmap/no-readable-copy import policy.

Actual Nodes, Create Node / Filter, UV and UV/Distortion were inspected, including
282px and 190px Nodes widths, scrolling, and Compact/Thumbnails switching.
All visible images use the shared atlas at 32x32. The UI probe excludes retained
offscreen virtualized rows from geometry assertions and checks them after scrolling.
Browsing leaves the shader-executable cache at 48/48. `search-dropdown-uitk` and
`search-dropdown-popup-render` pass in
`Temp/WhimTex/test-runs/2026-11-17T05-00-33.557Z-59132.json`.
The contact sheet, actual UI captures and tile-preservation check are in project
`Temp/WhimTex/CatalogFilters`. User documents and creation defaults are unchanged.

The approved second reference composition was adopted on 2026-11-17: 38 Filter,
UV and Sample Texture examples were replaced; the other 24 tiles, manifest and
import settings remain unchanged. The installed atlas matches the approved PNG,
and the production color/auxiliary-height generators match its source pixels.
All 38 production recipes construct and release both temporary references.
Actual Nodes and Create Node / Filter, UV and UV/Distortion passed at 32x32,
including 282px/190px Nodes widths, scrolling and Compact/Thumbnails switching.
Browsing leaves shader-executable entries at 48/48; no console errors were captured.
The 544x544 PNG is 249,037 bytes. Captures and checks are in project
`Temp/WhimTex/CatalogAdopted2`.

The Color table follow-up on 2026-11-17 adds 20 actual HLSL examples. The nine
previously reviewed operations are pixel-identical to their prototype; all 62
existing tiles remain unchanged after atlas repacking. The resulting 82-entry
atlas is 544x748, PNG 321,998 bytes, with unchanged import settings. All new
examples are finite, nonconstant and opaque; the baker releases the table source.
Actual Nodes and Create Node / Color/Adjustments, Mapping and Selection passed
at 32x32, including 282px/190px Nodes widths and Compact/Thumbnails switching.
Browsing leaves shader-executable entries at 41/41; the final console-error check
is empty. Captures and pixel checks are in `Temp/WhimTex/CatalogColors`.

The Height/Normal relief follow-up on 2026-11-17 adds 13 actual HLSL examples,
covering every current node in those two categories. Seven reviewed examples match
their prototype pixel-for-pixel; all 82 existing tiles remain unchanged. The atlas
now contains 95 entries at 544x816, PNG 359,249 bytes, with unchanged import settings.
The finite/nonconstant checks and release of both relief references passed.
Nodes passed at 282px/190px widths, including Compact/Thumbnails and scrolling.
Actual Create Node category pages and Compact passed; Normal Curvature was also
checked through search. Repeated popup capture lost OS focus and closed the window,
so fresh popups were used for those checks; no successful bottom-scroll popup capture
is claimed. Browsing retained 14/14 shader-executable entries and the final console
error list was empty. Captures and render checks: `Temp/WhimTex/CatalogRelief`.

## Anisotropic Kuwahara

On 2026-11-17 in Unity 6000.7.0a6, the new `shader-kuwahara-anisotropic`,
`shader-kuwahara-anisotropic-benchmark` and `shader-kuwahara-anisotropic-integration`
passed. Classic was rechecked with `shader-kuwahara-tables` and
`shader-image-filters-kuwahara`; its dense and eight existing small-radius cases passed.

The anisotropic oracle independently integrates eight polynomial sectors in double
precision, including the Gaussian-smoothed structure tensor. The 48x48 regression
passed 74485 checks: maximum CPU difference 1.22189522e-6, prepared/procedural difference
2.592802e-6, and HLSL/SVM difference zero. It covers zero Radius, different Sharpness,
Uniformity and Eccentricity, RGBA and scalar inputs, cache invalidation, JSON storage,
connected UV, and a For loop whose Radius changes with the iteration index. The initial
run exposed statement ordering in generated HLSL for a connected UV; the generator now
emits connected inputs before constructing its own statements.

The 384x384 benchmark checks both sides of 256-pixel tile boundaries against the oracle
(maximum difference 4.708767e-6) and native/SVM parity. Integration also passed composition,
both group modes, hidden Layer input, clipping, thumbnails, export and caller render-state
restoration. Tests own their transient documents and textures; no user document is edited.

Timing uses five measured renders after one warm-up, changes the source update stamp
outside the timed region, asserts real prepared-image recomputation, and waits for GPU
completion with a one-pixel readback. These are CPU submission plus GPU completion times,
not isolated GPU timestamps, cached reads or cold compilation measurements. Parameters
are Sharpness=1, Uniformity=4 and Eccentricity=1. Final-run medians in milliseconds:

| Radius | Classic | Anisotropic HLSL | Anisotropic SVM hybrid |
| --- | ---: | ---: | ---: |
| 4 | 2.380 | 3.964 | 3.446 |
| 8 | 3.256 | 6.581 | 3.926 |
| 16 | 1.400 | 10.129 | 9.884 |
| 32 | 1.394 | 34.481 | 34.830 |

Small-radius overhead varied between runs: the preceding matrix measured 1.493/4.066/3.950
ms at Radius 8. Radius 16 remained around 9.5–10.2 ms for the anisotropic native path;
Radius 32 around 33.4–34.9 ms. Do not interpret small HLSL/SVM differences as a speedup:
both execute the same filter preparation, and SVM consumes its image. Anisotropic cost
grows with the elliptical sampling area; Classic SAT has a different cost profile and
produces a different artistic result.

Current-device testing covers compute preparation. The no-compute prepared-tensor fallback
and devices without CopyTexture were not exercised on separate hardware. Native procedural
evaluation was exercised with connected UV and inside For.

Receipts in project `Temp/WhimTex/test-runs`: `kuwahara-anisotropic-03.json`,
`kuwahara-anisotropic-bench-03.json`, and `kuwahara-anisotropic-regressions-01.json`.
The generated comparison at `Temp/WhimTex/anisotropic-work/comparison.png` shows the source,
Classic and Anisotropic from left to right, with Radius 16.

## Kuwahara summed-area tables

On 2026-11-17 in Unity 6000.7.0a6, `shader-kuwahara-tables`,
`shader-kuwahara-benchmark`, `shader-kuwahara-integration` and the existing
`shader-image-filters-kuwahara` passed. The direct CPU oracle covers whole quadrants,
negative/HDR RGBA, radii 0/2/6/13, boundaries, same-runtime Radius invalidation,
threshold fingerprints, current JSON storage and direct/Fractal fallback. The 64x64
case passed 262196 checks: maximum CPU difference 1.80602074e-5 and HLSL/SVM difference
2.38418579e-7. Eight existing small-radius cases retained exact results. Integration
passed composition, both group modes, hidden Layer input, clipping, thumbnails, raster
export and caller render-state restoration.

The 384x384 benchmark uses four output tiles and checks both sides of tile boundaries
against an independent CPU oracle (maximum difference 0.000110030174). Five timed
renders follow one warm-up per case. Source update stamps change outside the timer,
output-cache misses are asserted, and timing includes GPU completion through a one-pixel
readback. These are full render waits, not GPU timestamps or cold shader-compilation times.
Second-run medians in ms:

| Radius | Tables | High Precision direct |
| --- | ---: | ---: |
| 8 | 3.847 | 2.085 |
| 16 | 2.791 | 3.029 |
| 32 | 2.959 | 5.962 |
| 64 | 5.108 | 19.273 |

Preparation overhead dominates at small radii. The first matrix measured 3.810/6.568 ms
at radius 32; do not interpret sub-millisecond differences as stable GPU gains.
The old fixed 36-point filter is not the baseline: this compares the same dense
neighborhood through SAT versus prepared direct evaluation. Float accumulation can
change the winning quadrant near variance ties; High Precision uses centered,
compensated moments. Raster preparation and procedural fallback differ off the document
pixel grid as documented in ShaderLayer.md. No user document or asset was changed.
Receipts under project `Temp/WhimTex/test-runs`: `kuwahara-tables-04.json`,
`kuwahara-more-01.json`, and `kuwahara-benchmark-02.json`. Earlier receipts caught an
unsupported helper parameter syntax, an integer-division warning and a direct-accumulation
precision issue; all were corrected before the passing runs.


## Empty Drawing initialization

The paired follow-up passed 840 checks across 24 short invocations. It corrected the
old timing fixture's missing includePending flag: first-result readback now verifies a
visible pending pixel. Sixteen pairs at each brush size did not reproduce the 81 px
slowdown; a further sixteen synchronized-boundary 4096 pairs removed the apparent
20 ms gap (45.74 → 45.47 ms). Ordinary 4096 fences still show broad variation; compare
paired differences and the complete creation/result path, not separate five-sample medians.
See [follow-up methodology and limits](Cases/Painting/DrawingInitializationBenchmark.md#paired-first-stroke-follow-up--2026-11-17).
Profiles: `drawing-first-stroke-paired` and `drawing-first-stroke-settled`.

On 2026-11-17 in Unity 6000.7.0a6, `drawing-initialization-edges` passed 45 checks
and `drawing-initialization-8k` passed 330 checks. Six before/after rendered-region
hashes match exactly. The edge fixture verifies that the new implementation is loaded:
blank initialization must have no full working RT and must supply exact CPU/GPU zeros.
It also covers Standard/HDR encoding, a frozen non-square source frame, hidden RGB
and preservation of a pending premultiplied HDR surface.

`drawing-init-final-regressions.json` passed another 6806 checks: the four
`paint-undo-reuse-8k` scenarios, `drawing-native-undo` and
`tiled-drawing-history-new-layer`. The creation and lazy first-result improvement
does not imply faster painting on an already-created source. See the
[comparison, raw samples and receipt paths](Cases/Painting/DrawingInitializationBenchmark.md).

## Partial GPU restoration on pixel Undo

`drawing-gpu-undo-edges` checks retained snapshot immutability, masked signed HDR,
original-base fallback, repeated keys in grouped Undo, branching, missing/lost GPU
resources, and atomic import/removal failure at the GPU allocation cap.
`drawing-gpu-undo-regression` covers queued transfers, native creation/conversion,
retouch bridges, source ownership and rendering consumers. Together they passed
16 scenarios / 863 checks in `Temp/WhimTex/test-runs/gpu-undo-regression.json` on
2026-11-17, Unity 6000.7.0a6 / D3D12.

`drawing-gpu-undo-before` / `drawing-gpu-undo-after` run identical isolated 8K
fixtures with 2048/4096 px Brush, a ramp selection mask and signed HDR, inside/outside
Transform. Each uses a project-volume journal, one warm-up pair and three measured
native Undo/Redo pairs. Full CPU and GPU Half hashes are checked outside timing;
the after cases additionally require untouched GPU slots to remain in place.
The before profile only labels results: it does not switch or restore production
code. Capture it on the actual reviewed baseline and retain its source hashes;
never regenerate an old reference using the modified implementation.
The diagnostics use a 300-second per-case budget because exhaustive synchronous
tile readbacks cost much more than the operation being timed.
The final after matrix passed four scenarios / 10896 checks; the existing
`paint-undo-reuse-8k` profile also passed four Brush/Pencil scenarios / 6576 checks
in `Temp/WhimTex/test-runs/gpu-undo-after.json` and `gpu-undo-pencil-8k.json`.
See the [before/after timing, memory cost and limitations](Cases/Painting/DrawingGpuUndoBenchmark.md).

## Sparse paint Undo version reuse

`paint-undo-reuse` and `paint-undo-reuse-8k` passed on 2026-11-17 in Unity 6000.7.0a6:
74 focused checks and 6576 full 8K checks for 2048/4096 px Brush/Pencil, masks, signed HDR
and exact Undo/Redo inside/outside Transform. The native HDR-to-8-bit conversion failure
found during that work was fixed in a separate follow-up. The complete
`paint-undo-reuse-existing` profile now passes (six scenarios, 315 checks).

`drawing-native-undo` covers the follow-up: dense and sparse sources, three native Undo/Redo
cycles, exact CPU/GPU/rendered bytes, signed/HDR and hidden RGB, clean preview preservation,
and queued/completed paint readbacks across two documents without unnecessary source uploads.
It passed 213 checks in `Temp/WhimTex/test-runs/hdr-native-undo-final-focused-r2.json`.
The reuse, 8K and existing-history profiles were rerun against the final fix in
`Temp/WhimTex/test-runs/hdr-native-undo-final-regressions.json`.

`paint-undo-reuse-benchmark` uses an isolated journal on the project volume and the paced
production cycle. It retains the 2-page readback scheduler and original memory budgets.
Two baseline and three optimized matrices passed; GPU readback halves, disk records stay
independent and unchanged in size. Large finite stamp sequences commit faster; sustained
4096 px spam still has backpressure and a longer final drain. See the
[comparison, caveats and receipt paths](Cases/Painting/PaintUndoReuseBenchmark.md).

## Signed XYZ normals

`--profile shader-signed-normals` covers the unified normal contract. On 2026-11-17,
Unity 6000.7.0a6 passed all six scenarios across the receipts below: 39 GPU cases
(37 pure SVM and 2 hybrid Global Lighting), plus model/discovery/storage and render integration.
Maximum HLSL/SVM difference was `4.47034836e-8`; maximum error against independent expectations
was `5.96046448e-8`. The GPU cases include neutral/negative normals, both blend modes,
Strength, raw distortion, explicit Encode/Decode/Unpack, all height derivative stencils,
Value/Texture height sources, Flip X/Y and Local/Global lighting.

Integration checks passed composite, both group modes, hidden Layer input, clipping,
thumbnail and raster export with caller render state restored. Signed X survives the
floating-point render; its negative values display black in the thumbnail without packing.
Factory/discovery defaults and current JSON roundtrip passed; removed encoding input gets
an explicit unknown-field diagnostic. The editing workload is revision 2 with updated
input provenance, unchanged nodes/edges, and no regenerated pixel reference.

Receipts under `Temp/WhimTex/test-runs/`: `signed-normals-01.json` (18 + 4 GPU cases;
initial lighting factory assertion caught and fixed), `signed-normals-chains-02.json`
(11 GPU cases), `signed-normals-integration-01.json` (6 texture GPU cases; obsolete thumbnail
red-channel variation assertion), `signed-normals-integration-02.json` (integration pass),
and `signed-normals-model-02.json` (model pass). The model test uses the explicitly named
JSON assembly to avoid the duplicate JSON type exposed by the project's localization package.
All documents and render resources were owned/transient. No user documents or Unity assets
were edited, and no mouse automation was used.

## Editor connection preflight

The runner probes `editor_status` by explicit project path, independently of the
discovery-only `unity status` result. It retries read-only probes up to four times,
with 1/2/4-second delays and bounded request/process timeouts. Reload/import,
connection gaps and authentication errors remain distinct in `report.preflight`.
Wrong-project replies, Play Mode and modal-dialog blocks stop immediately. No
mutation, test entry or compilation trigger is automatically retried by this step.
An exhausted preflight does not prove that the Editor is closed or hung.

On 2026-11-16, `--profile editor-readiness` passed 7 mocked protocol cases / 95
assertions. A separate live read-only probe of Test6.6 returned ready on its first
attempt. The mocked recovery cases do not claim to reproduce an actual editor hang
or token rotation. Receipt:
`Temp/WhimTex/test-runs/2026-11-16T12-36-12.859Z-84692.json`.

## Color values and explicit alpha operations

`--profile shader-color-values` validates the [Color value contract](../Documentation~/ShaderLayer.md#color-value-contract).
On 2026-11-17 in Unity 6000.7.0a6, all six scenarios passed: 85 GPU cases (64 pure SVM,
21 native fallback) plus composite/group/Layer input/clipping/thumbnail/raster-export integration.
Maximum HLSL/SVM difference was 1.1920929e-7. Cases cover col padding versus numeric padding,
Float4 outputs, signed/HDR/zero/tiny alpha, explicit Premultiply/Unpremultiply, hidden RGB,
neutral Multiply/Reroute insertion and varying-field averaging/edges. Unsupported replay
nodes retain native fallback; the suite does not claim new SVM support for them.

Seven existing filter/Channel scenarios also passed. Median's independent CPU oracle was
updated from alpha-weighted sorting to direct component sorting to match the requested new
contract; no frozen image reference was regenerated. Existing image-filter batches now use
their structured RunChecked entry, so assertion failures report a domain failure.
The first regression run's Median assertion completed its finally cleanup and returned through
Pipeline, but its unwrapped entry was conservatively classified as a timeout by the runner.
The owned test lock was released only after verifying the completed error and idle Editor;
the corrected scenario and remaining scenarios then passed.

Receipts: `Temp/WhimTex/test-runs/color-values-01.json`, `color-values-regressions-01.json`
(two passed cases and the obsolete Median oracle failure), and `color-values-regressions-02.json`.
All documents/textures were transient and owned; user documents and project assets were untouched.

## Sample Input channels

`--profile shader-sample-input-channels` passed on 2026-11-16 in Unity 6000.7.0a6.
All 17 GPU cases used pure SVM and matched native HLSL and independent expected
pixels exactly: RGBA/R/G/B/A, Point/Bilinear, signed HDR, alpha and transparent
None. Multi-output Sample Input and Sample Texture each use one SVM image sample.
Port labels/types, JSON roundtrips and shader diagnostics passed. The integration
scenario passed canvas, both group modes, hidden Layer input, clipping, thumbnails
and raster export using owned temporary documents/textures. Render state was restored.
Receipt: `Temp/WhimTex/test-runs/2026-11-16T07-02-44.558Z-194404.json`.

## Soft Sign

`--profile shader-quaternion` covers Euler/Quaternion conversions in all six
extrinsic rotation orders and three angle units, including near-gimbal cases.
Independent axis-angle composition checks native HLSL and SVM; additional cases
cover raw multiplication, vector rotation, scaled and zero quaternions, inverse,
shortest-path and extrapolated Slerp, JSON, dropdowns and owned UI Undo/Redo.

`--profile shader-soft-sign` validates Soft Sign and Inverse Soft Sign in the
native HLSL and pure SVM paths. On 2026-11-16, Unity 6000.7.0a6 passed all 26 GPU
cases: defaults, Float–Float4/Color widths, negative and large inputs, values near
the inverse domain limits, unclamped out-of-domain arithmetic, UV variation and
connected inverse composition. JSON roundtrips and shader diagnostics passed.
Maximum HLSL/SVM difference was 0; maximum error against independent numeric
expectations was 9.536743e-7. The separate integration scenario passed canvas,
both group modes, hidden Layer input, clipping, thumbnail and raster export checks.
Only owned transient documents/textures were used, with render state restored.
Receipt: `Temp/WhimTex/test-runs/2026-11-16T06-44-19.214Z-194404.json`.

## Tiled Drawing integration

The [retired sequential Raster experiment](Cases/Painting/SequentialRasterBenchmark.md)
preserves the comparison of Pressure Opacity, Stamp Multiply and their combination on 8K with
2048/4096px brushes inside/outside Transform. The opt-in diagnostic profiles
`sequential-raster-capture` and `sequential-raster-verify` store immutable full-tile
Half hashes, input timings and memory samples in project Temp. Capture refuses an
existing baseline; use a new run ID for a new comparison. These cases require an
idle Editor with no existing paint history and at least 4 GiB free on the project
volume. Their temporary journal is isolated from the user's history directory.

The paired mesh/shared submesh optimization was fully reverted on 2026-11-17;
the earlier Undo improvements and the behavioral tests remain. The following
receipts describe the experiment before rollback, not a new verification run.
The complete 13-case before/after matrix passed, together with
142 native Raster checks, 460432 buffered brush checks and 64 consumer/view checks.
The report separates CPU submission, completed-output waits and noisy heavy-case
repeats; unchanged sampled texture budgets are not a process-wide peak-memory claim.
Receipts: `Temp/WhimTex/test-runs/sequential-capture-frozen.json`,
`sequential-verify-8k.json`, `sequential-smoke-after.json`, and
`sequential-regressions.json`.

After rollback, compilation and 9 scenarios passed: native Raster, buffered brush,
consumers/view, the small partial-edge oracle and 8K combined pressure/Stamp Multiply
at 2048/4096px inside/outside Transform, including exact native Undo/Redo.
The three renderer sources match the authenticated pre-experiment snapshot;
3301 other package files and 40 retained evidence files remained unchanged.
Receipts: `Temp/WhimTex/test-runs/sequential-rollback-regressions.json` and
`sequential-rollback-8k.json`.

The [retired two/four-page experiment](Cases/Painting/PaintReadbackBenchmark.md)
preserves its 40 timed comparisons and original test receipts. Production reverted
to the previous two-page FIFO scheduler on 2026-11-17; its experimental API,
fixtures and profiles are removed. Earlier Undo commit improvements remain.
The ordinary `tiled-drawing-8k` profile also retains exact 4096px inside/outside
history cases, with no scheduler override.
After rollback, compilation and 14 Undo/8K cases passed 7075 assertions. Receipts:
`Temp/WhimTex/test-runs/readback-rollback-undo.json` and `readback-rollback-8k.json`.

For the subsequent Undo commit optimization, see the
[before/after measurements and fault checks](Cases/Painting/PaintUndoCommitBenchmark.md).
It reports ordinary commit improvements, retained heavy-case regressions and
2056 passing assertions, including exact 8K history inside and outside the Transform.

`--profile tiled-drawing-integration` checks the production Drawing adapters: native
Brush/Pencil payloads, source/viewport rendering, CPU and image consumers, native
history, storage conversions and persistence. `--profile tiled-drawing-8k` adds the
heavy 8K stroke/history, streamed TIFF and performance scenarios. These create owned
temporary documents/textures and history records, never a user window/document.

Validation on 2026-11-16 uses Unity 6000.7.0a6, Direct3D12 and an RTX 5060. Completed
checks include the native Raster suite (111), filtered/off-frame view (12), disposable
tip previews (6), actual composition/group/Target/clipping/thumbnail/export and CPU
source/live-image consumers (52), new-source history (17), existing-source
history/branching (31), storage conversion (14), and the Fill bridge with exact
untouched pixels and Undo/Redo (26). The full production
buffered-stroke suite passed 460,432 assertions against its retained blend/mask/HDR
oracles. The 8K history suite passed 748 assertions over three 2048px strokes,
including a full-size selection mask and exact signed-tile Undo/Redo. The additional
matched inside-frame 8K history comparison passed 809 assertions for Raster and
12 for the retained dense renderer. The complete canvas/viewport suite passed 621
assertions; the independent filtered-view suite passed 12 after the final fixes.

Point sampling uses the existing `ShaderFXRegionalTests` contract: only samples
within 1/1024 source pixel of a texel boundary may match either exact adjacent texel.
Color tolerances are unchanged. The transformed case needed two adjacent matches
among 196,608 pixels (764 boundary candidates); the furthest accepted tie was
0.000043384 source pixel from the boundary. The untransformed case needed none;
the largest remaining visible-channel error was 0.000147939. The production renderer
retains its original full-screen triangle. Receipts: `viewport-acceptance-cli.json`,
`view-acceptance-cli.json` and `viewport-point-boundaries.txt` under
`Temp/WhimTex/tiled-drawing-integration`.

Final consumer and native-stamp reruns also passed (52 and 111 assertions), recorded
in `consumer-acceptance-cli.json` and `native-acceptance-cli.json` in that directory.

Native persistence/ownership/JSON omission and repaint passed 53 assertions. The
streamed native 8K TIFF roundtrip passed 14 assertions in 11.0 seconds, including
comparison of every bit of the 512 MiB original Half image and both signed HDR tile
records. The owned test TIFF was removed. Independent production-backend readiness
passed 35 cases / 456 checks, including allocation/record failures, retained resource
lifetimes, full-size 8K masks and shader/runtime diagnostics.

Latency characterization is complete and includes regressions; Raster is not a
universal speedup. The matched **actual Drawing/history comparison** uses the same
inside-frame geometry and three ordered 2048px strokes on an 8K source. These are
individual measured operations, not medians. Initializing the original source took
**795.47 → 780.90 ms** (`current → Raster`); both retain the original 512 MiB CPU
Half texture. Per-operation times in milliseconds:

| Operation | First paint submission | EndStroke | Explicit readback and journal drain |
| --- | ---: | ---: | ---: |
| Brush 2048, first stroke | 43.41 → 25.01 | 50.80 → 89.50 | 470.32 → 422.89 |
| Brush 2048, second stroke | 0.861 → 1.218 | 26.64 → 32.30 | 124.36 → 165.80 |
| Pencil 2048 with selection | 1.780 → 3.776 | 31.08 → 25.53 | 143.07 → 92.64 |

The first-paint column measures the native painting call, without the explicit GPU
completion fence used in the backend microbenchmark below. EndStroke includes the
actual commit, storage allocation and native history recording. The last column
explicitly drains readback and journal writes; it is outside ordinary asynchronous
drawing but relevant to immediate Undo/save/CPU consumers. The first Raster Brush
commit and the second Brush operation regress in this run; masked Pencil commit and
drain improve, while its first paint is slower. A second stroke is not a general
steady-state guarantee: affected tiles, retained data and journal pressure differ.
Receipts: `history-current-8k-timings.json` and `history-raster-inside-8k-timings.json`
under `Temp/WhimTex/tiled-drawing-integration`.

The final **fresh-source microbenchmarks** use the production native adapter, with
three alternating measured repeats and no explicit `Prepare`. Medians in milliseconds
(`current → Raster`):

| Brush / spacing | First batch completed | All drawing completed | Fitted preview | GPU commit | Owned texture payload MiB |
| --- | ---: | ---: | ---: | ---: | ---: |
| Pencil 1 px / 0.05 | 0.58 → 1.67 | 11.38 → 17.71 | 0.89 → 0.89 | 2.12 → 1.02 | 544 → 40 |
| Brush 81 px / 0.05 | 0.64 → 1.72 | 4.77 → 7.20 | 1.14 → 1.15 | 2.40 → 1.37 | 544 → 40 |
| Brush 2048 px / 0.005 | 1.21 → 3.73 | 43.42 → 49.05 | 3.75 → 3.82 | 3.72 → 2.81 | 664 → 160 |
| Brush 2048 px / 0.05 | 1.18 → 3.99 | 13.09 → 15.50 | 3.81 → 3.53 | 3.49 → 2.82 | 664 → 160 |
| Brush 4096 px / 0.005 | 7.53 → 10.57 | 91.67 → 100.47 | 8.12 → 9.02 | 6.26 → 6.92 | 832 → 328 |
| Brush 4096 px / 0.05 | 8.45 → 11.00 | 33.61 → 34.91 | 7.85 → 8.06 | 5.86 → 6.20 | 832 → 328 |

Every affected-region comparison passed: **117,174,029 pixels / 468,696,116 channels,
zero bit differences**. The first batch contains one dab in this fixture; each complete
stroke has ten input batches (5,418 Pencil dabs, 1,094 at 81 px, 434/46 at 2048 px,
218/25 at 4096 px). Drawing includes the first-batch completion wait. Preview and
commit each have their own GPU completion wait.

Fresh Raster sources allocate their own pool during drawing; the old global pool
can retain pages across fixtures. Dense-source creation is outside first-result/draw
timing and is reported separately: 17.88–30.72 ms for current versus 1.70–13.96 ms
for Raster. These final measurements retain a fresh-source drawing regression,
especially for Pencil and small brushes. Cached bounds/slot lookup reduce measured
CPU bookkeeping, but do **not** establish that this regression is fixed.

Earlier **reused-source** samples, taken before the final bounds-bookkeeping cleanup,
are kept separately for context. They use one warmup stroke on the same source/pool,
then restore empty contents between samples outside timing; no explicit `Prepare`:

| Brush / spacing | First batch completed | All drawing completed | Fitted preview | GPU commit | Owned texture payload MiB |
| --- | ---: | ---: | ---: | ---: | ---: |
| 81 px / 0.05 | 0.53 → 1.64 | 5.56 → 7.44 | 1.29 → 0.90 | 2.13 → 0.62 | 544 → 40 |
| 2048 px / 0.005 | 1.31 → 1.30 | 42.80 → 45.61 | 3.67 → 3.14 | 3.92 → 2.64 | 664 → 160 |
| 4096 px / 0.05 | 7.35 → 2.19 | 32.13 → 21.97 | 7.77 → 6.46 | 6.40 → 6.29 | 832 → 328 |
| 4096 px / 0.005 | 8.81 → 2.31 | 91.19 → 90.52 | 7.91 → 7.27 | 6.32 → 5.94 | 832 → 328 |

The older reused-source comparisons also matched exactly. Empty restored pools are
not a prediction for every subsequent editor stroke: retained pixels/history and
idle-page trimming change allocation pressure. Do not combine their faster first
results with the final fresh-source table or label them as final timings.

The two microbenchmark tables measure backend/adapter work, **not end-to-end editor frame time**.
Pre-spaced stamp records are built outside timing; the actual native material/mesh
builder and sparse submission are included. UI, FX, original CPU texture and disk/native
Undo history are outside this timing/memory scope. Preview is a separate 1024×1024
bilinear fitted Float output. Texture payload includes its common 16 MiB target and
owned source/pending/frozen-mask pages; it excludes driver allocations, native mesh,
managed arrays, history and the old global idle pool. It is not physical VRAM.

Final receipts: `Temp/WhimTex/tiled-drawing-integration/native-raster-final-cli.json`,
`native-adapter-final-summary.json`, `performance-final-clean-*-cli.json`, and
`performance-{diameter}-{spacing}.json`. Older same-pool results have the `-reused`
suffix. The earlier standalone preparation benchmark in
`Staging~/TiledPaint/VALIDATION.md` uses a simpler precomputed adapter and cannot replace
these production-native results.

### Frame-paced lifecycle and hidden-tile occupancy

`paint-undo-commit` selects focused journal and pixel-history regression checks;
`paint-undo-commit-8k` keeps the full 8K HDR/mask/signed-tile Undo and TIFF cases separate.
`paint-undo-disk-contract` uses only local disk instances in its GUID Temp directory,
without replacing the global journal. It checks duplicate reservations, fallback
Complete and known-size CompleteWritten (including zero bytes), Delete idempotence,
reopen, foreign/traversal path refusal, and actual metadata-write
failure by replacing an owned temporary file path with a directory. Failed Reserve
must roll back fully or retain a conservatively charged marker; failed Complete must
preserve payload and a retryable reservation. `paint-history-quota-release` and
`tiled-drawing-quota-release` cover the retained dense adapter and production Raster
respectively. They inject a charge-file failure after a real masked HDR stroke reserves capacity: successful
pixel writers must remain replayable, retain no native payload, recover their quota
through maintenance and accept the next stroke with exact Undo/Redo. Raster checks
signed tile storage and GPU output; dense checks its original Half/stored planes.
Source registration
is not a runtime PASS.

`tiled-drawing-cycle-audit` is an opt-in diagnostic profile, separate from regression
and routine verification. Use `tiled-drawing-cycle-smoke` for the 2K preflight,
`tiled-drawing-cycle-8k` for actual Drawing cycles, or `tiled-drawing-occupancy` for
backend isolation. Exact configuration JSON is part of each catalog invocation.

`TiledDrawingCycleBenchmark.Start(runId, config)` creates an owned transient document
and drives Prepare/Begin/Paint/End plus RenderCanvasViewport through Editor updates.
`Poll(runId)` reports progress; `Cancel(runId)` stops the owned job. The catalog covers
repeated 81px dabs, long 2048px strokes, translated off-frame drawing, and immediate
Undo with a full-size mask. Normal runs do not drain history between strokes.
The Editor must remain idle: no user painting, other Undo actions or concurrent
GPU/history diagnostics. No user window or document is driven.
Preflight refuses retained live paint history, including Redo-only records; it never
clears another document's history to make room. It also rejects insufficient history-
drive space before creating its document: 4 GiB for 8K or 768 MiB for the 2K smoke case.
Before an 8K matrix, leave at least 4 GiB free on the actual PaintUndo history volume
and room for reports under project Temp. These can be different drives.
Unused shared Undo quota must also cover the requested strokes; free disk space alone
does not prevent quota-driven history retirement. The live-history guard protects
other documents; the diagnostic's own steps can still be retired. Allow several
GiB of RAM/graphics headroom: the original CPU Half source alone is 512 MiB, readable
tile backing and readback add to that, and the GPU pool can reach its 2 GiB cap besides
the original source, mask and viewport. Run one case at a time. These are stress tests,
not the backend-only 40–328 MiB measurements in the earlier table.

Reports separate initial source setup, CPU submission, viewport rendering, EndStroke,
asynchronously observed GPU completion, final history drain and Undo/Redo. Completion
is sampled through a 1×1 output read before EndStroke; it includes callback cadence
and does not measure commit completion or screen presentation. Memory counters are
sampled after each frame, so reported peaks need not capture every transient maximum.
The first interval includes the deliberate initial setup pause. Reflection and
measurement overhead remain part of this diagnostic; it is not a UI FPS benchmark.
An optional profiler capture is a separate instrumented run.

`TiledDrawingOccupancyBenchmark.Run(repeats, viewportSize, maxHiddenTiles)` keeps one
visible tile and a fixed 32px raster batch while adding 0/64/256/1024 off-frame tiles.
The two registered scenarios use 512² and 1024² output with seven repeats. They check
visible HDR/negative values and exact output identity, then separate CPU submission
from GPU completion for Begin/Append/Commit, snapshots, restore and Point/Bilinear
views. This excludes native brush generation, original CPU storage and disk history.
Each occupancy owns its source and snapshots; only one case is alive at a time.

JSON reports and bounded previews remain under `Temp/WhimTex/raster-cycle-audit`.
See the [lifecycle audit](Cases/Painting/TiledDrawingCycleBenchmark.md) for the measured
cases, findings and limits; the raw files retain per-case configuration and status.
These diagnostics characterize lifecycle costs; passing their correctness checks
does not establish a performance improvement or replace the integration suites above.

The low-disk samples `cycle3-long-dense2048-outside.json` and
`cycle3-long-dense4096-outside.json` must remain separate from normal timing results.
The former recorded a 9,558.919 ms second EndStroke as free space on the history drive
fell from about 2.13 GB to 0.91 GB; the following 4096px case failed reservation with
the explicit 512 MiB free-space-reserve diagnostic. Source inspection shows that
[`PaintHistoryStore.Begin`](../src/Layers/DrawingPixelHistory.cs) can synchronously
drain readback/writes, retry reservation and retire old history; retirement can also
compact checkpoints. This is a main-thread stall risk under quota/disk pressure.
Those samples do not isolate how much of the pause belongs to each step, and a
successful correctness result does not make the multi-second pause acceptable.
This audit records the issue; it does not change the production retention algorithm.

### Detached backend diagnostics

`tiled-paint-readiness` retains independent backend failure/ownership checks. Its
core, dimensions and native scenarios cover retained snapshots, atomic failures,
pending preview, off-frame UV, masks/HDR/channels, 1×1 through 8K source dimensions,
real Brush/Pencil shader batches and compute/raster commit equivalence. It now uses
the production backend and shader assets; no shader imports or temporary project
assets are needed. It remains an opt-in diagnostic outside quick/regressions/verify.
The builder `Tests~/scripts/build-tiled-paint-readiness.ps1` only writes a `run_script`
input under `Temp/WhimTex/tiled-paint-readiness`; Unity performs compilation/execution.

`tiled-paint-comparison` uses the retained dense oracle with a simple-tip test adapter
and production Raster storage. The builder writes its source bundle and input hashes,
including production backend/shader sources. It does not replace the actual Drawing
integration tests above. Both diagnostics use package-owned sources and restore their
owned resources; neither opens a user window or document. Review them with
`node Tests~/scripts/run-tests.mjs --profile tiled-paint-readiness --review` or
`node Tests~/scripts/run-tests.mjs --profile tiled-paint-comparison --review`.

`shader-executable-queue-recovery` reproduces the cancelled-pass state observed in a
live graph: two submitted entries without owners, uncompiled passes, and an idle native
compiler. Owned transient native/borrowed-variant entries verify busy/live-owner guards,
slot release, shader ownership and successful compilation/rendering of the next request.
The cancellation state is injected into package-owned bookkeeping; the following shader
is compiled and rendered normally. On 2026-11-16 (Asia/Shanghai), all 10 checks passed in
Test6.6. The inspected open graph then had 13/13 node images and a completed final preview,
with zero pending requests. No document, preference or project asset was changed.

`shader-scalar-channels` checks shared height/mask Channel selection before numeric
narrowing, including Texture and Value sources, scalar passthrough, Float2/3 padding,
all five channels, Range Mask Components/Luminance with both falloffs, and unchanged
ordinary numeric casts. Shared sampled branches with different channels must stay
independent. The consumer cases compare automatic selection with explicit Split or
Luminance nodes. On 2026-11-16 (Asia/Shanghai), all 82 GPU cases passed in Test6.6:
76 native HLSL/SVM comparisons and six native-only Slope Blur/Scatter fallback checks.
Maximum HLSL/SVM pixel difference was 8.95e-8; maximum independent expectation error
was 5.97e-7. These are tested-backend results. AO fixtures use short source branches to
stay within the existing SVM budget; executor limits and fallback support are unchanged.
The height-source UI suite passed 130 checks, including Channel in both Source modes,
Range Mask output typing, JSON, invalidation and Undo/Redo. The controls integration
passed composite, both group modes, hidden Layer input, clipping, thumbnail and export
checks with a color-to-Luminance mask. User documents and project assets were unchanged.

`shader-graph-parameter-layout-reliability` extends the parameter layout checks with
synthetic UI drop events between Group/Foldout/Tab containers, return to the root,
whole-group moves and Tab reordering. Shader-layer and embedded-FX targets each run
18 deterministic moves followed by full Undo and Redo sequences. Independent graph
copies verify the same metadata, control hierarchy, labels and values in Inspector,
Shader layer and FX. The test saves a real TIFF in an owned GUID-scoped asset folder,
closes the document model, reopens it, checks empty groups/hidden titles/values, and
repeats Save/reopen after a layout-only edit with Undo/Redo. The temporary TIFF and
owned windows are removed; user documents, preferences and focus are preserved.
On 2026-11-16 (Asia/Shanghai), all 202 checks passed in Test6.6. The existing layout
suite also passed 91 checks, including 282px/230px captures. No production-code defect
was reproduced in these scenarios. This covers document reopening in the running
Editor, not restarting the Editor process or physical mouse-driven drag initiation.

`shader-truchet-feather` checks Arcs/Lines with centered Feather and signed Distance,
including connected Feather, negative Feather, zero Width, both outputs together,
JSON persistence and replay inside Supersample/Fractal. Independent CPU geometry
checks the field and soft coverage; baseline cases retain pixel antialiasing at Feather=0.
On 2026-11-15, all 41 GPU cases and the composite/group/Layer input/clipping/thumbnail/export
integration passed in Test6.6, with clean shader diagnostics. Maximum HLSL/SVM difference
was 1.79e-7. No user documents or project assets were modified.

`shader-image-controls` checks Palette Quantize's Samples/Gradient Keys selector,
Make Tileable's BlendWidth and Truchet's pixel-footprint antialiasing. It covers all 64
allowed color positions, closely spaced keys, Linear/Gamma storage, Fixed and Custom
gradients, signed/HDR colors, ignored alpha stops, preserved source alpha, and key edits
using the same native/SVM executables. Sample Gradient is compared against the unchanged
ordinary LUT path. Inactive Colors connections survive JSON roundtrips.
Tileable checks include zero/narrow/full blend widths, corners, repeated UV and premultiplied
alpha. Truchet checks include independent quad-derivative coverage bounds, transformed UV,
Supersample and Fractal. The dedicated integration wires Truchet through a narrow tileable
blend into gradient-key quantization, then checks composite, both group modes, hidden Layer
input, clipping, thumbnails and export. Hardware quad derivative sharing is allowed within
independent coverage bounds; native/SVM pixels are still compared directly.
On 2026-11-15, all 57 GPU cases and both integration scenarios passed in Test6.6 with clean
shader diagnostics. Maximum native/SVM difference was 1.79e-7. Compilation and the 94-page
documentation check passed. No user documents or project assets were modified. These
results cover the tested graphics backend, not cross-device exactness.

`shader-graph-parameter-removal` checks conversion of every declared parameter kind to
independent Value nodes, including disconnected and Sub Graph references, effective
numeric values, pixel units, gradient/curve ownership, stable IDs/wires, JSON, Value UI
replacement and single-step Undo/Redo for Shader layers and FX. The mutation following
confirmation is invoked directly; the native confirmation dialog is not automated.
It uses owned transient objects and restores the panel preference and focus.
On 2026-11-15, all 556 checks passed in Test6.6. This covers graph generation and
effective numeric bindings; it is not a GPU pixel-comparison benchmark.

`shader-graph-parameter-layout` checks compact declaration blocks, Group/Foldout/Tabs/Tab
validation and ID-based edits, deep native serialization, JSON/program roundtrips,
generated metadata without executable HLSL changes, and shared Inspector/layer/FX layout.
It exercises UI drops of parameters and whole groups, Undo/Redo, block reuse, and actual
node clipboard ancestry/header remapping in an owned temporary graph window. Captures
at 282px and 230px are written under project `Temp/WhimTex/ParameterLayout`.
On 2026-11-15, all 64 checks passed in Test6.6; the common container test passed 89
checks and the existing panel/Inspector test passed 669. Compilation and documentation
contracts also passed. User documents and project assets were not edited.
The title-visibility extension passed 91 checks on the same date: Group/Tabs eye controls,
hidden-text retention, required Foldout/Tab headings, linked-header restrictions, HLSL
equivalence, API/JSON/clipboard, shared Inspector/Shader/FX views, Undo and 282/230px layouts.

`shader-color-comparison` checks the shared Linear/Perceptual/Chroma distances for
Color Mask and Replace Color, plus Linear/Perceptual palette selection. Its 39 GPU
cases compare native HLSL with pure SVM and independent double-precision expected
values: ramp masks, replacement RGB/alpha, both replacement outputs, identical mask
selection, zero/negative ranges and fuzziness, and signed/HDR inputs. Current JSON
roundtrips preserve the selected modes and ports. A separate integration scenario
checks defaults, glossary labels, the Float Mask type, composite, both group modes,
hidden Layer input, clipping, thumbnails, raster export and render-state restoration.
All objects are owned transient objects; user documents/assets remain unchanged.
On 2026-11-15 all cases passed in Test6.6. Maximum native/SVM pixel difference was
1.19e-7; the largest difference from the independent expectation was 2.39e-7.
These are results on the tested graphics backend, not a cross-device exactness guarantee.

`shader-height-source-retention` checks Texture/Value switching for Height to Normal,
Height to Distortion and both Parallax nodes. It retains linked and inline sources,
checks their defaults and current JSON roundtrips, verifies identical generated HLSL
and SVM instructions with or without inactive data, and exercises actual Source controls,
inactive port/wire visibility and Undo/Redo in an owned transient window. The test reads
an existing package texture, restores panel preferences and does not edit user documents
or assets. Instruction/source equality checks do not run a GPU pixel comparison.

`shader-image-filters` checks Height Curvature, Height to AO, Height Shadow, Palette
Quantize, Supersample and Make Tileable. The six GPU batches compare native HLSL and
pure SVM, reject compiler warnings, and check independent flat/ramp/quadratic/wall
expectations, numeric widths, alpha weighting, nested derivatives/Fractal, filtered
Gabor, Clamp/Repeat textures and current JSON roundtrips. The integration case covers
composite, both group modes, hidden Layer input, clipping, thumbnails, raster export
and render-state restoration. All objects are owned transient objects; user documents
and project assets are unchanged.
On 2026-11-15, 45 GPU cases and the integration case passed in Test6.6. Maximum
native/SVM pixel difference was 4.77e-7. This is a tested-device result, not a promise
of bit-identical results on all graphics backends.

`shader-image-filters-extended` adds Flow Warp, Median, Kuwahara, Normal Curvature,
Truchet, Adaptive Sharpen and both Palette Quantize distances. Its 52 GPU cases
compare native HLSL with pure SVM, including independent midpoint integration,
CPU-sorted premultiplied median pixels, constant/step/normal expectations, a Truchet
hardware derivative, nested Kuwahara/Median, alpha and JSON settings roundtrips.
On 2026-11-15 all 52 passed in Test6.6 with zero native/SVM pixel difference; the
largest difference from an independent CPU expectation was 3.58e-7. The 45 earlier
GPU cases were rerun after the shared-kernel changes and passed (maximum native/SVM
difference 4.77e-7). The integration chain Flow Warp -> Truchet -> Median -> Palette
Quantize passed composite, both group modes, hidden Layer input, clipping, thumbnail,
raster export and render-state restoration. These are tested-device results.

`shader-parallax` covers both UV displacement nodes with analytic intersections,
Texture/Value inputs, every built-in noise family, sampled gradients/curves, nested
Fractal/Blur/Buffer and Custom Function fallback. Separate safety cases feed runtime
NaN/Infinity into each input, test overflowing displacement and connected Steps.
Checks reject compiler warnings and compare native/SVM pixels, using owned transient
objects only. The catalog splits source families into five-case batches so each
scenario stays within the 50-second GPU budget even with cold executor variants.

`shader-parallax-adaptive` checks the displacement-dependent coarse count and refinement
frame state with analytic ramps and Shard heights, including zero/signed/large rays and
explicit 64 Steps. `shader-parallax-integration` covers composite, both group modes,
hidden Layer input, clipping, thumbnails, raster export and render-state restoration.
On 2026-11-15 the 10 adaptive, 53 main and 30 safety GPU cases passed, followed by the
integration case. Maximum native/SVM difference across these GPU cases was 2.39e-7.

The opt-in diagnostic `shader-parallax-adaptive-benchmark` requires external frozen
inputs under project `Temp/WhimTex/PomStudy` (see its catalog prerequisites). It substitutes
each algorithm into the same prepared shader, renders both displaced UV and the final
graph, and compares UV against a 1024-step / 12-refinement reference. Never recreate its
`before` input from the modified implementation. Results and images remain under Temp.
The captured 512×512 Shard → POM → Shard graph used Steps 6, ViewDirection (0,.5,1),
Amplitude -.26 and scale 8. Adaptation raised the coarse count to 9 and reduced refinements
from 3 to 2. Average UV error fell from .1297 to .0678 pixels; pixels over one pixel of
error fell from .4341% to .2293%. The worst silhouette misses remain: this is not an exact
intersection solver for arbitrary high-frequency sources.
On RTX 5060 / D3D12, two runs of 21 rotating batches × 12 draws measured .705–.716 ms
before, .828–.864 ms with adaptation alone, and .753–.774 ms with redistribution.
These include CPU submission and a 1×1 GPU-completion readback, not isolated GPU timestamps,
compilation time or Editor latency. Full-size readbacks were outside timed sections.
Production SVM and the selected candidate matched exactly for both UV and final pixels
on the captured graph; this is not a cross-device guarantee.

`shader-graph-panels` opens an owned transient graph window and dispatches UI Toolkit
pointer gestures for detaching, merging, resizing, edge anchoring and Escape cancellation.
It checks vertical/horizontal section ratios after viewport resize, content/canvas identity, preference
roundtrip and UI recreation, and captures the owned window under Temp/WhimTex/GraphPanels.
Nested layout checks build two tabs above Inspector, two columns above a full-width
Inspector, move tabs between sections, detach a subgroup and cancel a detachment.
Six temporarily registered panels exercise arbitrary-length horizontal/vertical groups,
reordering, size weights, serialization and recovery from cyclic preference links.
Default-layout checks cover the full-height left host, Parameters/Inspector above Nodes,
the active Parameters tab and the 38/62 split after window resizing.
Inspector checks compare the actual Layer Settings controls at 360/280/230px widths,
with a narrower graph-only label column and single-row vector components. They cover
value edits, Undo/Redo, editable linked-preset values, detach/merge and UI recreation.
It restores the previous layout preference and closes only its own window/document.

Panel retention checks also verify that only the moved tab detaches, unrelated hosts,
tab stacks, scrolling and local field values survive, preview overlays block docking,
each completed drag commits once, Escape does not persist an intermediate layout,
and disposal flushes a pending selection without subsequent delayed writes.
Tab-order checks send pointer gestures in both directions and insert a detached tab
at the beginning, middle and end of a stack. They verify model/content/header order,
the ghost tab and faint full-row highlight, retained tab instances, Escape, detaching
after starting a reorder, and saved order after UI recreation. Checks also cover
neighbor spacing, pointer tracking inside a slot, stationary-pointer stability,
incoming floating-panel visibility and restoration of all temporary styles.
A drag-preview capture is saved under
Temp/WhimTex/GraphPanels/tab-insertion.png.
On 2026-11-15 all 669 assertions passed in Test6.6 after the panel refactor and live tab ordering.

`shader-graph-panel-benchmark` isolates production panel UI from shader work in an owned
utility window: three panels with 48 native Vector3 fields each and 300 background cards.
It sends select/detach/dock/move/resize gestures, warms up twice, then records twelve rounds
under `Temp/WhimTex/GraphPanels`. CPU time measures input dispatch; repaint time ends at
the next public ImmediateModeElement repaint, not presentation on the monitor or shader
readiness. Reports also count content detachments and saves observed during each sample.
Deferred saves may occur outside a sample; exact single-commit behavior is asserted by
the regression case. Allocation readings may be zero on runtimes without a working
per-thread counter and are not used to claim an allocation reduction.
Two before/after runs of the panel refactor, before adding live tab reordering, on Unity
6000.7.0a6 measured median detach dispatch of 37.18–39.82 ms
before and 25.90–26.60 ms after; docking fell from 20.98–22.47 ms to 10.14–10.28 ms.
Median time to repaint fell from 70.57–75.13 ms to 43.63–45.64 ms for detaching, and from
63.48–64.18 ms to 38.12–41.84 ms for docking. Selection changed from 34.20–35.14 ms to
30.36–32.18 ms. Movement/resize repaint differences overlap normal Editor scheduling
variation. These are synthetic workspace results, not timings for a user's whole graph.

`shader-graph-reload-v1` retains three owned graph windows across a real script
reload, covering HLSL/SVM Shader layers and Graph FX. It checks document/view
identity, complete graph snapshots, exact output pixels, node previews, SVM
resumption and continued editing. It uses transient documents and the shared
GUID-owned reload protocol. No project assets are created.

`shader-math-modes` compares HLSL and SVM against independent numeric expectations for
all Log bases and numeric widths, signed Modulo, both rotation units, refraction
below/above the critical angle and clamped IOR inputs. It also checks simultaneous
Refracted/Intensity outputs, defaults and JSON roundtrip using owned in-memory objects.

`caustics-dispersion` profile checks both noise algorithms with Periodic/Filtering,
zero/negative dispersion and values above one, RGB HLSL/SVM agreement and independent scalar evaluation.
Its projection case checks six-band Caustics refraction, neutral white at zero/vanishing
depth and refraction, HDR resolve, periodic output sampling, simultaneous
Value/Color hybrid boundaries and JSON roundtrip. Additional cases cover RGB Fractal,
composite, groups, hidden Layer input, clipping, thumbnails, export and render-state
restoration. It uses only owned in-memory graphs and textures.

`shader-diagnostic-lifetime` exercises invalid-to-valid rewiring, collapsed previews,
superseded preparation, HLSL/SVM transitions, operation messages, Undo snapshots and
restoration of working programs for Shader layers and FX. It owns a detached view and
in-memory document; it does not change user windows or documents.
`caustics-compiler-diagnostics` compiles both periodic Caustics algorithms with and
without Filtering/Fractal and rejects compiler warnings as well as errors.

`shader-pass-diagnostics` compiles an owned graph with three Buffer passes and checks
unique summaries, retained pass records, severity/location distinctions, native Foldout
contents and expansion state, agent JSON and serialized compilation state. No user graph,
window or asset is changed.

`curve-sampling-range` compares Sample Curve native/SVM output and the HLSL curve helper
against Unity AnimationCurve evaluation. It covers negative/extended/tiny key-time spans,
signed/HDR outputs, weighted curves, empty/single-key curves, all pre/post Wrap pairs,
cache reuse and the separately normalized SDF/FillPattern LUT contract. It uses owned
in-memory objects and a 1×1 GPU readback, with no window or asset changes.

`shader-preview-queue` checks shared native/SVM scheduling, keyword-order independent
variant reuse, final-preview priority, live demand, cancellation and material lifetime.
It uses owned in-memory shaders and verifies that duplicate consumers submit one pass
per variant and that the combined queue stays within two active jobs.

`shader-hybrid-checks` compares multi-output SVM lighting preparation with HLSL,
including HDR/alpha, transformed and tiled rendering, and forced executor failure
with native recovery. It also checks inline fallback for sampled lighting, nested
filtered Fractal input and bidirectional executor changes for Periodic and Value/Gradient.

`shader-buffer-reuse` checks per-pass invalidation, independent and nested buffers,
lighting-only edits, unused time, native/SVM Buffer image sharing and separate lighting backend identities, binding carriers without
new GPU compilation, external RenderTexture writes and cached/cold pixel parity.
It uses owned in-memory documents and the existing hybrid preview harness.

`shader-svm-parameters` and `shader-svm-subgraphs` compare numeric/Color casts (including
float1–3 alpha rules and float4 register reuse), int/uint vectors, pixel
units, nested calls, instance defaults, Fractal and explicit Buffer continuations
with HLSL. `shader-svm-parameter-window` and `shader-svm-fx-parameter-window` check
actual SVM cards, parameter edits, output changes and editing inside a Sub Graph.
These use owned documents and the existing numerical/window harness.

`shader-svm-image-checks`, `shader-svm-texture-height-checks`, `shader-svm-input-checks`
and `shader-svm-fx-image-checks` compare texture sampling, height derivatives, layer/FX
inputs and cropped texture views with native HLSL. `shader-svm-image-window` and
`shader-svm-fx-image-window` verify actual SVM cards, texture rebinding, output switches
and collapse/reopen. Fixtures use owned in-memory HDR textures and documents.

`shader-svm-grain`, `shader-svm-spots`, `shader-svm-triangle` and the three
`shader-svm-warp-*` cases compare remaining noise dimensions, outputs, periodicity,
filtering and Fractal against native HLSL. `shader-svm-edge-transform` covers Sobel
numeric/Color alpha behavior, sampled UVs and inline/parameter transform matrices.
`shader-svm-remaining-window` checks actual rendered cards, output changes and reopening.
These share the numerical/UI harness below and create only owned temporary documents.

`shader-svm-noise-checks` compares basis/Flow noise previews against native HLSL in
1D/2D/3D: every output, Periodic/Filtering, Fractal, animated Phase and sampled
derivatives. `shader-svm-noise-detail` covers Gabor, Cellular and Shard with the same
dimension/output matrix. `shader-svm-noise-window` checks actual rendered SVM cards,
dimension/output/Phase edits and collapse/reopen in an owned graph window. These
are numerical/UI checks, not cold-compilation benchmarks; first executor compilation
can exhaust a run's aggregate timeout. Follow runner recovery before retrying.

The opt-in [Shader editing playground](Fixtures/ShaderGraphEditing/README.md) freezes
a real 37-node graph and measures edit-to-final-shader compilation readiness, including
required Buffer programs. `shader-editing-model` checks reproducible edits;
`shader-editing-smoke` and `shader-editing-sequence` exercise an owned Graph window.
The 2–3 second target excludes rendering and completion of other node previews.

`gradient-bezier-v1` checks Custom curves against native weighted AnimationCurve samples,
independent/linked handles, interval constraints, shape-preserving insertion, reversal,
Fixed conversion, HDR/alpha, allocation-free evaluation, native/JSON/API roundtrips and
owned Undo/Redo. Small GPU fixtures check LUT/thumbnail invalidation, composition, groups,
Target input, clipping and export. No windows, user documents, clipboard or assets are changed.

Start with the [test map](README.md): `Cases/` is organized by subsystem, `Framework/`
contains shared support, and `Fixtures/` contains required inputs. The explicit
`scripts/test-catalog.json` owns IDs, invocation metadata and limited profiles; directory
contents are not automatically discovered as runnable tests.

Tests are self-contained in the package: they do not require a Legacy archive, migration
maps, Git objects or the old project's `output` directory. Frozen reference inputs and
their provenance are in [Fixtures/Oracles](Fixtures/Oracles/README.md).
Ordinary cases use ephemeral test assemblies. Opt-in native-fixture/Player workflows
temporarily install GUID-owned native scripts under the authorized test subtree.
Explicit human permission covers test-only internal bindings for eyedropper, dock/tab,
profiler, and ReadScreenPixel on test-created windows. It does not authorize other internals.

## Height preview playground

`node-preview-persistence` checks Image/Height and output selection through document/clipboard
JSON, the tagged TIFF model, Unity Undo snapshots and fresh detached views, including nested
Sub Graph nodes, temporary missing outputs and unchanged compilation/render fingerprints.

The `node-height-preview` profile checks Image/Height on 32 visible Shader Graph nodes
in both native and SVM modes, with an 8K document, independent settings, HDR, output
switching, queue bounds, idle reuse and GPU resource release. It reuses completed node
images rather than requesting full-size inputs. See [node checks and measured costs](Cases/FX/ShaderGraphHeightPreviewTests.md).
The cases use owned utility windows and require `temp-files,windows,user-state`.

The production `height-preview` profile checks textured Image/Height switching,
HDR/alpha, signed heights, thin depth ridges, channel independence, group/clipping,
pixel-local/spatial FX and Target input parity. Its owned-window case checks native
toolbar controls at 200/300/400 px, settings and resource release. The painting cases
compare real masked Half strokes with Image/Height updates at 512 and 8K, including
64/2048 px brushes, and verify that Height leaves the canvas stroke cache intact.
See [production checks and timing limits](Cases/Rendering/HeightPreviewTests.md).
These use in-memory documents, `temp-files`, and `windows,user-state` for the UI case;
they neither modify user documents nor install test assets.

The opt-in `height-preview-playground` profile compares procedural and indexed GPU grids
with serial and parallel Floating Horizon, without changing production previews.
See [methodology and limits](Cases/Rendering/HeightPreviewBenchmark.md). Select
`height-preview-smoke` first, or individual `height-preview-{512-128,512-256,8k-128,8k-256,8k-512}`
cases. These import GUID-owned diagnostic shaders, create transient render targets,
and remove their assets afterwards (`assets,temp-files`). No windows or user documents
are touched. Reports and rendered PNGs remain in `Temp/WhimTex/height-preview`.

## Area lights and Spot Cookie

`light-handle-geometry` compares the displayed Spot boundary with independent cone/range
coverage in 140 combinations of height, tilt, angle, zoom and rotated 8K views. It checks
closed outer contours and clipped softness endpoints. `light-handle-rendering` captures
all four icons in fill/outline at canvas and list sizes, plus six real manipulator views.
Repeated states after pan/zoom/rotation must be pixel-identical; captures remain under
`Temp/WhimTex/light-handle-render`. It opens only an owned utility window using public
Unity APIs. The case reproduced unstable overlapping strokes before the icon/handle
silhouettes were replaced with filled contours.

`area-cookie-lighting` checks Rectangle/Disk integration against an independent dense
surface integral, tilted and reversed emitters, HDR/specular, Normal Lighting, Bevel and
Global graph lighting. It checks native 8K regions, cache invalidation, Cookie projection
and rotation, RGB/alpha/HDR, multiple images, atlas reuse/release, JSON/TIFF asset references
and owned Undo/Redo. No user document or asset is changed.
`document-lighting-api-v1` checks the new settings and invalid requests;
`light-selection` opens an owned temporary window for size handles, including an edge-on
source, and existing group movement/deletion. It also checks Directional field/handle
emission coordinates, conversion into the shader source direction, Z-hemisphere retention
and single-step Undo/Redo. Opening Lights, including an empty list, enables canvas editing;
closing it or opening another drawer restores the previous base tool. No OS input or Computer Use is involved.

`area-cookie-performance` is opt-in. It authenticates a frozen ordinary-lighting HLSL
reference from commit `51ef815` by SHA-256, checks exact pixel equality and disabled rare
feature paths, then measures seven warmed samples in forward/reverse order. It uses one
8K Half target and a separate 1×1 completion readback, never a full-size CPU readback.
These are submission-plus-completion times, not isolated GPU timestamps or editor FPS.
The small target for regional measurements represents a native 1024×768 viewport of 8K.

On 2026-11-06, Unity 6000.7.0a6 / D3D12 / RTX 5060 passed these cases and the existing
`document-lighting-v1` and `spot-lighting` regressions. Ordinary 8K lighting medians were
2.20/2.28 ms before and 2.30/2.23 ms after, with exact pixel parity; the regional ordinary
path measured 0.18/0.17 ms. Regional Rectangle/Disk measured 1.07/1.04 ms, Cookie 0.21 ms
and Area+Cookie 1.06 ms. This does not establish equivalent timing on other devices or
convergence for arbitrarily narrow Area highlights. Reports stay under
`Temp/WhimTex/test-runs`; raw timing samples are in `Temp/WhimTex/area-cookie/performance.json`.

## Point and Directional light direction

`point-light-direction` renders an asymmetric convex height field through Normal Map
and the Normal Lighting FX. Off-center Point lights and Directional lights from both
front and back are checked against independent CPU surface-to-source vectors, including
diffuse/specular, Gamma/Linear normal encoding, HDR radiance and full/regional parity.
Global Directional is also compared with the same Local direction for transparent,
mixed and filled surface output, with and without specular.
A separate native 96×80 region within an 8K canvas
checks canvas-space positioning without allocating a complete 8K target.
The flat-plane specular fixture uses an independent closed-form half-angle equation,
checks the highlight peak directly under an off-center source, zero front-side response
to a source behind the plane, and roughness 0, 0.25 and 1.
The fixture owns all data and does not open windows, edit documents or use Undo.
On 2026-11-06 all checks passed in Unity 6000.7.0a6. This does not reproduce a
particular user document or prove the behavior of every normal-source configuration.

## Code area search

`shader-code-search` opens owned editable/read-only code areas and sends public UI Toolkit
keyboard events. It checks local Ctrl/Cmd+F, literal/Unicode matching, navigation/wrapping,
query event isolation, code Undo/Redo, focus and selection on Escape, silent model changes,
reattachment, scrolling, native toolbar metrics and a 240-point layout. Search overlays the
code without resizing its viewport. It verifies actual code selection while the query keeps
focus and the bold active number. Pixel checks cover the selected current result without
duplicate search tint and the more transparent other matches, including both scroll axes
in a 6,000-match fixture with 2,000 matches in one line. Captures stay in `Temp/WhimTex/code-search`.
The bundled-font checks verify local Regular/Bold sources, equal native caret advances
for Latin/Cyrillic characters, readonly code parity and unchanged fonts in ordinary fields
and the search toolbar.

On 2026-11-05 the Cascadia Mono search case passed 133 assertions in Unity 6000.7.0a6.
Line/gutter and code editing/reference cases passed 598 and 691 assertions respectively;
the actual glyph syntax-coloring case also passed with the bundled fonts.
These are rendering/behavior checks, not a whole-Editor frame-rate benchmark. Earlier
Editors' text-measurement fallback and another OS/display scale were not exercised.

## Shader node replacement

`shader-node-replacement-model` checks exact name/type port transfer, dynamic vector widths,
fan-out, mismatches, inline resources, Sub Graph pin remapping and nested replacement,
stale targets, parameter/library-function replacements in an FX host and one-step native
Undo/Redo. Library source is staged in memory; no HLSL asset is written.
`shader-node-replacement-ui` opens an owned temporary Graph window and invokes its context
menu/provider through APIs, checking the full category hierarchy, catalog completeness,
direct nested opening, current-node highlighting and the replacement callback.
`shader-node-create-uitk` and `shader-node-connected-uitk` check actual picker callbacks for
creation and port-connected creation, including one-step Undo/Redo. User documents and
clipboard are not changed.

`search-dropdown-uitk` mounts the actual popup view in an owned utility window to test
rendering, narrow layout, the active native theme, search, keyboard events, navigation,
250 ms slide/reversal, selection and scroll restoration. This keeps background focus
changes from dismissing the view during assertions. Real popup callbacks separately
check closing and invalidation. `search-dropdown-popup-render` captures the actual popup
in its own window; this case needs the Editor in the foreground. Assertions about native
attachment run during rendering, before an external focus change can dismiss the popup.
Captures stay under `Temp/WhimTex/dropdown-check`. No Computer Use or OS input is used.

On 2026-11-05, all six cases passed in Unity 6000.7.0a6: 310 assertions in total.
The early background-window capture attempts timed out or lost attachment after rendering;
those reports remain failures, followed by successful foreground capture and owned cleanup.
The current dark theme was visually checked; another OS or display scale was not exercised.

## Color and gradient binding lifecycle

`picker-parameter-rebind`, `picker-graph-first-edit`, `picker-graph-nested-edit` and
`picker-gradient-reattach` use temporary Editor windows and actual field/picker callbacks.
They check equivalent FX parameter-list replacement, first implicit graph inputs,
compilation notifications inside subgraphs, temporary reattachment and permanent removal.
Changed declarations must still rebuild their controls. These cases require permission
for temporary windows; they do not synthesize mouse/keyboard input or edit user documents.

On 2026-11-05 all four passed before and after a real native script reload in Test6.6.
The reload protocol exceeded its 45-second operation deadline during compilation;
the original report remains a timeout failure. Subsequent read-only verification confirmed
one request, the persisted reload marker, release of the old domain and no compiler errors.
The existing fixture's End (five assertions) and Cleanup then passed, followed by all four
binding cases. This does not promise that already-open transient pickers survive a domain
reload: they intentionally close; these checks cover renewed editing afterwards.

## Cellular noise checks

`cellular-noise-graph` checks unified graph generation, small GPU renders, exact auxiliary
geometry, current JSON round trips, removed-option diagnostics and the agent catalog.
It uses detached documents and no visible windows or input automation.

`noise-smoothing-playground` compares the unified API with independent prototype kernels
and `Cases/FX/CellularNoiseReference.hlsl`, a test-only pre-unification implementation.
The reference records its source hash; symbol prefixes isolate it from production code.
Do not regenerate it from the current implementation. It preserves hard-output and
Euclidean cell-blend comparisons, rather than supporting old document formats.

Prepare a request from the project root with:
`node Packages/com.dcfapixels.whimtex/Tests~/Cases/FX/NoiseSmoothingPlayground.mjs unified-2d`
Then review and run the diagnostic through the standard runner with `temp-files`.
Use separate `unified-1d`, `unified-2d`, `unified-3d` batches to keep first-time shader
compilation inside the diagnostic deadline. `unified-periodic` adds FixedRadius,
Evolution, filtering and fractal checks. `unified-8k` compares warmed full-size draws
with the same constant zero period/offset/footprint and no fractal in every variant;
Jitter, Evolution, Seed and Smoothness remain uniforms. It measures unified zero as
well as 0.5 Smoothness. Runtime domain/fractal controls inhibit shader specialization
and must not be compared with a prototype compiled for a constant domain.
The earlier `smoke`, `matrix`, `extras` and `8k-*` phases retain the prototype experiment.

All resources are transient and owned. Cancellation, reload and deadline release them.
Reports and bounded preview images go to project `Temp/WhimTex/noise-smoothing`.
Timing excludes shader compilation/allocation but includes submission and GPU completion
through a separate 1x1 target, not isolated GPU timestamps or interactive FPS. 3D renders
are slices of a 3D field. Smoothness is not perceptually calibrated across metrics.

On 2026-11-05, the 1D/2D/3D matrix, periodic batch and detached graph case passed.
The zero-strength images matched the frozen implementation within `2e-5` (exactly
in the ordinary 8K batch). The graph case covered JSON and auxiliary geometry too.
Unity 6000.7.0a6 / D3D12 / RTX 5060 full 8192² medians, five measured draws per case:

| Field / Output | Previous hard | Unified, 0 | Unified, 0.5 |
| --- | ---: | ---: | ---: |
| 2D Cell Value | 8.44 ms | 8.77 ms | 28.38 ms |
| 2D F2 | 7.77 ms | 7.78 ms | 23.15 ms |
| 2D Distance to Edge | 37.47 ms | 41.22 ms | 46.40 ms |
| 3D Cell Value | 28.02 ms | 27.54 ms | 188.44 ms |
| 3D F2 | 27.31 ms | 26.93 ms | 139.12 ms |
| 3D Distance to Edge | 375.57 ms | 405.96 ms | 442.53 ms |

The extra uniform smoothing branch has a measurable cost for Edge even at zero.
These are complete image draws, not regional preview or interaction timings.
The first combined 261-variant run exceeded its shader-compilation deadline; the
three dimension batches completed separately. No runtime correctness pass is
claimed for that cancelled combined run.


## Inspect and select

`comment-selection-v1` checks rectangle selection with 8K coordinate mapping, rotation, filters,
visible stacks and additive state; cancellation, keyboard scope and document/tool switches;
group movement preview/cancel and one-step Undo/Redo; batch deletion with exact reply/mask
Undo/Redo, adjacent parameter history and draft isolation.
It uses an unshown owned window and detached UI, never shows a confirmation dialog or sends native
input. Visible pointer routing, marquee rendering and modal interaction remain manual checks.

`canvas-overlays` checks shared document/UV/view coordinates against an independent oracle,
including 8K, pan, zoom, rotation and outside-canvas anchors. A detached visual tree checks
overlay ordering, reentrant refresh, document-size notifications and the subscription methods
used by attach/detach, without showing a window or sending native input. The profile also runs
the lighting API/detached-panel case. Actual panel attachment, rasterized appearance and pointer
gestures are not covered by these tests.

`shader-fx-preview-ui-v1` checks native field/slider layout and standalone preview proportions in one owned temporary window. Square, portrait, landscape and panoramic canvases exercise panel resizing, the 128-pixel height cap, available-width fitting, bounded GPU targets, shader reuse and detach cleanup. Small-canvas and resize cases also verify Point/Bilinear transitions, native output dimensions and sharp checker pixels after noninteger magnification. `shader-fx-preview-resolution-v1` separately checks native and reduced inspector inputs, a 768×64 pixel checker and restoration of caller render state. It does not edit user documents or simulate mouse/keyboard input.

`shader-fx-mask-local-v1` checks the built-in Mask's pinned locality, removal of Transform and warning-free compilation. It renders channel/Profile/Invert/Apply To/Opacity combinations with HDR and separately checks grayscale inspector preview output. Shared input checks cover Texture/Self/None/Layer and different resolutions. It uses small owned float textures and detached models without windows or user documents.

`builtin-fx-inspector-v1` checks the eight adjusted preset declarations, their warning-free compilation, detached inspector availability, open Bevel sections and preservation of HDR RGB when an unused alpha component is removed. `builtin-fx-inspector-comparison` is a separate opt-in diagnostic: it needs the original eight HLSL files captured in `Temp/WhimTex/fx-inspector-before-20261030` before these edits. It compares unchanged executable HLSL and exact RGBA output across 56 small HDR/alpha/mode cases. Missing baseline files are a prerequisite failure; never recreate them from edited sources. Neither case opens windows or edits user documents.

`shader-fx-header-v1` compares FX and section header geometry and checks parent/Code independence in one owned temporary window. It sends right-button pointer-down/up events over the Group header and Foldout arrow/title/checkbox, verifies that Unity requests the populated menu exactly once, and checks access while collapsed. A callback records and clears the menu before any popup opens. Separate population checks cover body exclusion and shared Paste/Reset with Undo while preserving expansion; a capture-only menu manager prevents popup windows. The package parameter clipboard snapshot is isolated without writing the system clipboard.

`shader-fx-stack-clipboard-v1` checks list snapshots, count-aware menus, insertion after a row and at the end, disabled FX, HDR/alpha parameters, same/cross-document layer links, independent repeated pastes and one-step Undo/Redo with an adjacent parameter edit. It temporarily isolates the package clipboard fields and calls the production snapshot builder without writing to the OS clipboard. No windows are opened; only owned document/effect Undo entries are cleared.

`external-file-layer-v1` checks PNG/JPEG/TGA/BMP/EXR/TIFF sources in an owned OS temporary directory
outside the project. It covers signed HDR, hidden RGB, alpha/orientation, composition parity, shared
cache reuse/release, changed/missing/repaired files, rejected inputs, JSON/native-model roundtrips and
owned Undo/Redo. It imports no assets, opens no windows and deletes its exact fixtures on completion.
Native OS drag gestures and file-picker interaction remain manual checks.

`color-history-limit-v1` checks the 256-color default, oldest-entry eviction, recency, reduced limits, exact HDR/alpha, per-document isolation, Undo/Redo and native-model/JSON roundtrips. It restores its user preference and opens no windows.

`quick-selection-quality` compares analytical native contours with flat/weak/textured images,
one/two-pixel branches, HDR holes, an 8K weak-edge object, a thin 8K frame and a one-pixel HDR
branch on 8K. It records false positives/negatives, IoU, complete CPU/worker times, request
counts and estimated live solver arrays. The deliberately crossed HDR-hole hint is reported
separately: hard foreground painted over a hole is not an expected background pixel.
`quick-selection-refinement` checks hard/soft unary hints, last-stroke overwrite, neutral erasure,
fractional baseline preservation, repeated canvases and min-cut energy against exhaustive label
enumeration on small cyclic graphs. A forced small graph budget exercises converged block sweeps.
`quick-selection-8k` also verifies GPU source coordinates and partial R8 uploads.
Progressive coverage measures the first CPU snapshot and the first tool-visible contour,
checks a held-brush pause, prevents preview starvation under queued input, interrupts an
in-flight solve, and verifies exact 8K HDR Add/Subtract/Add boundaries. Preview data must
never enter the native consumer mask. CPU timings exclude GPU/editor scheduling.
Contour checks exercise dense rings/components, odd dimensions, intermediate tile publication
and 8K. Display boundaries must stay connected across tile seams within the segment budget;
native mask bytes remain unchanged.
It also drives the real tool in an owned, detached window object; no window is shown and no
user input is automated. Large new strokes must enter an unfinished traversal, and Stop/reset
must retain/discard the correct marker masks. Worker and main-thread timings go to
`Temp/WhimTex/quick-selection/<runId>.json`. The scenario declares `temp-files,windows`.
`area-selection-paint-v2` exercises both Texture2D and GPU R8 masks with Brush, Pencil and Eraser.

`shader-fx-preset-groups-v1` checks quoted preset metadata alongside parameter containers,
header discovery/cache invalidation, export, built-in layout parsing and alphabetical
dropdown blocks with submenus, duplicates, errors and empty groups. It opens no windows.

`shader-fx-icons-v1` checks parent-directory/GUID/inline references, shared textures, SVG/PNG
rendering, missing-icon fallback, portable preset/clipboard/JSON/TIFF model payloads, header
order and cached picker preparation. It creates no windows and does not simulate input.
It retains a small rendered icon sheet at `Temp/WhimTex/fx-icons-preview.png`.

`shader-fx-catalog-performance-v2` prepares native menus without showing them. It reports first/repeated
menu preparation, main-thread path capture and worker completion; native popup drawing is outside this
measurement. It checks cold/no-session readiness, reload snapshot reuse, import/save invalidation,
background header-only discovery and user file edits/moves/deletions using only an owned Temp folder.
No FX/shader objects, assets, document changes or UI input are needed.

`shader-fx-diagnostics` also checks compile/inspection locality parity, reason codes and source
locations, include line mapping, pending drafts, failed Apply/recovery, disabled FX, serialized
applied snapshots and revision stability. It uses only owned transient effects and documents.

`tool-preferences-v1` uses unshown owned windows and an injected GUID-isolated EditorPrefs
store. It checks close/recreate and cold reads, exact snapshots of all 26 tool-options sections, gradient/HDR
and alpha data, GUID/local-ID brush restoration, queued writes, repeated nested multi-window
edits, stale close, session reset, size/keyboard routing, missing-font identity and malformed
sections, plus missing external preset/cache fallback without creating or deleting files.
No user preferences/documents, assets, selection, clipboard or focus are changed.
It deletes only its exact GUID preference keys. Native control dispatch and a complete
Editor-process restart are separate checks, not actions performed by this case.

`shader-fx-workflow-512` is the small preflight for `shader-fx-workflow-8k`.
Both open one owned temporary window with actual FX preview elements, without mouse
or keyboard automation. Two cycles compare hidden/visible previews, pan/zoom, and
masked low-opacity HDR strokes (2048px at 8K). Owned preview schedules are paused
and the actual update method is ticked with the normal 100ms gate so its work is
included in stage timings. This checks rendering/lifetime, not native input or UI FPS.
Reports under `Temp/WhimTex/fx-workflow/<runId>/report.json` retain per-update timing,
preview captures, brush-buffer dimensions and effect-cache usage. Driver memory is
Editor-wide. Strokes are cancelled; commit/Undo is outside this scenario. Performance
observations require reading the report even when pixel, cache-budget and cleanup
assertions pass. Inspector updates must preserve the canvas brush buffer; their own
brush cache must stay within 512² ARGBFloat and be released with the stroke.
`shader-fx-regional-v1` additionally compares complete inspector images against native
source texels across HDR/standard colors, low alpha, masks, blending, rotation and
repeat/mirror fallbacks, with both active and idle strokes. Incremental updates and
forced rebuilds must agree; pending canvas damage must survive inspector capture.
Point samples within 1/1024 source pixel of a texel boundary may select either exact
adjacent texel because GPU quad interpolation and CPU double precision differ.

`shader-processor-regional-v1` checks full/crop parity for local processors, transform
fallbacks, processor chains, HDR/alpha, opacity/mapping/blending, pass-through and isolated
groups, external-backdrop cache changes, cycles, clipping, Target, processor texture inputs,
spatial texture dependencies, thumbnails, export and caller render state.
`shader-processor-regional-8k` measures uncached updates on detached 8K documents with
flat input and active 2048px masked HDR strokes. Capture the conservative full path first;
the regional run requires its separately captured 32×32 samples under
`Temp/WhimTex/regional-processor`. Reports distinguish full/regional planning. Only a
separate 1×1 GPU completion read is timed; the first two of twelve updates are warm-up. This
measures render/paint submission plus GPU completion, not UI frame rate or stroke finalization.

`shader-fx-regional-v1` compares regional FX with full renders for Self, external Texture,
disabled Layer, spatial dependency branches, mixed FX chains, groups and clipping.
It checks complete 512px inspector inputs, arbitrary preview reads outside the canvas
crop, processor backdrop dimensions and graphics-state restoration. It opens no windows.
`shader-fx-regional-8k` is an opt-in diagnostic comparing mathematically equivalent
local/spatial signatures, native 1024×768 views and reduced whole-canvas views. It also
measures active 1024px masked low-opacity HDR strokes. Four bounded updates per case
include one warm-up; timed GPU completion reads only a separate 1×1 texture. Pixel
comparisons read at most 32×32. Reported texture sizes are per allocation, not total VRAM.
The report is `Temp/WhimTex/regional-fx/benchmark.txt`. These cases do not drive the user's
UI, finish strokes or change Undo history. Live inspector interaction remains a manual check.

`unified-lighting-v2` also compares Bevel Emboss with a direct-read control across 180
Self/Texture, point/bilinear/trilinear, channel, output and depth combinations. HDR colors,
alpha, curved profiles and automatic mip sampling must retain exact rendered RGBA.

`normal-specular-v1` checks the catalog-linked Normal Lighting preset against an independent
CPU diffuse/specular oracle with Gamma and Linear encoding, original disabled behavior,
all output modes, transparent/partial/filled coverage, HDR, tint alpha, Roughness endpoints,
Flip Y and frontal/opposite/degenerate directions. Owned documents cover group/Target input,
clipping, thumbnails, group export, external disabled-layer normals and JSON render parity.
It retains a small actual-render preview under GUID-owned `Temp/WhimTex/normal-specular`.
No user windows/documents or project settings are changed. Native pointer interaction and
every graphics backend are not covered.

`gradient-debug-curves-v1` creates an unshown gradient editor and checks graph/code presence
against the active target's `WHIMTEX_DEEP_DEBUG` symbol. With the symbol enabled it checks
RGBA button presence and visibility callbacks, unpremultiplied signed/HDR values, exposure independence, reused
sampling buffers, interpolation updates, Fixed discontinuities and wrap endpoints. It never
shows or focuses a window, changes a user document, or toggles project defines. Actual on-screen
appearance and native pointer dispatch remain manual checks. Run once without the symbol and again with it for both branches.

`height-to-distortion-v1` compiles the catalog preset and compares GPU output against an
independent CPU derivative/bilinear oracle: all three filters, five channels, three edge
modes, fractional radii and a differently sized Clamp texture. It checks exact flat/zero
neutral maps, signed/large unclamped vectors, affine packing, axis/sign controls and
Displacement Map parity. Owned documents cover Self/external disabled-layer inputs,
groups, Target, clipping, thumbnails, group export and JSON. A small actual-render preview
is retained in a GUID folder under `Temp/WhimTex/height-to-distortion`. No user windows or
documents are changed. Float arithmetic checks are stricter than existing Half-stage
rounding tolerances. Point filtering, mipmapped imports and every graphics backend are
not covered by this case.

`shader-fx-code-lines-v1` requires Unity 6000.7+. An owned window checks actual gutter draw
submissions against public native cursor baselines, font matching, fixed horizontal position,
fractional vertical scrolling, a 1102-line file, blank/trailing CRLF lines, native Enter,
Undo/Redo, silent field updates and code focus. It also checks actual current-row fill/tint
submissions, background ordering behind native selection, caret-only and focus changes,
single-line selections in both directions, hidden decorations for multiline selections,
native bold-number baseline alignment and row alignment/width under scrolling. It does not capture the user's screen or
validate every font/skin visually; the ordinary code-reference case checks editing behavior.

`shader-fx-code-syntax-v1` requires Unity 6000.7+. It checks lexical categories, malformed
comments/quotes, CRLF and cache reuse, then observes actual generated glyph RGB, positions,
UVs and alpha through the public callback. An owned window checks UTF-16 offsets after a
surrogate pair, caret and reversed selection preservation. Code is not compiled. The
scrolling check exposes previously uncolored tail glyphs without changing their source.
The ordinary code-reference case separately checks editing and Undo/Redo with highlighting installed.

Opt-in `shader-fx-code-typing-v1` measures real textEdition KeyDown selection replacement
in an owned 640x480 field: 100/1000 lines, 8 warmups + 32 samples, repeated reverse order.
It types near the start of the source and compares the same native generator with the callback disabled/enabled, preserving user
captures and baselines. Input dispatch includes draft/Undo handlers; callback time includes
tokenization. Neither is the full deferred UI Toolkit layout/render time or GPU time.
Retain a pre-change run before implementation; raw arrays and generator/callback counts are
GUID-scoped under `Temp/WhimTex/code-typing`. A PASS means the workload ran and changed exact
source/caret, not that it met a performance threshold. No physical input or user document edits.

`shader-fx-code-reference-v1` checks Shader Inputs double-click callbacks through public
UI Toolkit pointer/link/click events in an owned bound inspector: caret/selection insertion,
signature-only replacement, argument-name preservation, focus, disabled/read-only guards
and owned Undo/Redo. Two native down/up cycles exercise rich-text hit testing and Unity's
ClickEvent detector with mouse-up click counts fixed at one. Native hover checks fragment
highlighting, hand-cursor class, unchanged text, no rebuild within one link and tooltip
suppression. It does not compile edited snippets, change user documents or inject physical
input. Manual interaction, the displayed OS cursor and every skin remain separate checks.
The same owned inspector checks four-space Tab stops, selected-line indentation and Shift+Tab
outdent, forward/reversed selections, excluded trailing lines, existing tabs, CRLF, empty and
read-only input, focus and single-step Undo/Redo. The default ApplyFX body uses the same indent.
Keyboard events target the public textEdition element, not the retargeted field wrapper.
Enter/KeypadEnter and `}` cases cover carried/nested indentation, existing brace pairs,
matching openers, comments/quoted text and escapes, tabs/CRLF, replaced selections, AltGr,
read-only input and Undo/Redo. A physical down + translated CR/LF + key-up sequence must
insert only one newline; repeated key-downs and standalone newline characters remain usable.

`shader-fx-code-info-v1` checks the compiled Pixel Local row above the code area, changed drafts,
failed/recovered compilation, disabled FX and Compile button naming on unattached controls.
It checks the sectioned/bulleted Shader Inputs reference and rich-text identifiers, not on-screen geometry
or every skin. The case owns its transient document, shaders and serialized object; it does not
open a window or change a user document. One deliberate malformed signature produces a diagnostic.

`shader-fx-pixel-local-v1` checks all three ApplyFX signatures, immutable PinnedUV values and helper/include
arguments, deliberate arithmetic/write/cast/signature failures, primary SampleInput/SampleTexture reads,
including pinned `_MainTex` helper reads versus direct sampling bypasses and texture-size metadata,
Texture/Self/None/Layer masks, unequal source resolutions, active-chain queries, pending/failed Apply,
native/JSON/preset restoration, preview compilation and bypass warnings. It also compiles all built-in FX,
checks their pixel-local classification and compares migrated presets against their original spatial forms.
It uses detached documents and
owned float textures without persistent assets or user windows. Deliberate negative cases emit compiler errors.
The case verifies authoring/render behavior, not a sandbox against intentionally obscured HLSL.

`shader-fx-texture-view-v1` compares independent full/cropped main and mask inputs at different
resolutions, with point/bilinear filtering and fractional sample phases. It covers signed HDR,
alpha, logical 8192×8192 coordinates using a small Half texture, complete-input size metadata,
texture copies/returns/helper arguments, typed inspector previews and rejected view mutation.
Explicit-LOD checks cover independent mappings, actual and fractional mip levels, Half/HDR,
alpha, spatial classification and conservative macro/bypass handling.
It adds no persistent assets or user windows; deliberate invalid HLSL emits diagnostics.

The `freeform-gradient` profile checks point interpolation against an independent CPU oracle,
signed HDR and alpha, shared-material point-count changes, thumbnails, group/Target rendering,
export, current TIFF/JSON roundtrips and Undo/Redo. Its temporary owned window exercises point
creation, dragging, influence, Escape, property fields and transformed parents through public
UI Toolkit events. The included viewport case compares full and cropped rendering, including
Freeform. These cases do not manipulate user documents or physical mouse/keyboard input.

`profiler-gpu-result-v1` checks supported actual threading modes, positive/zero/negative/multiple-invocation
timestamps, Graphics Jobs confidence tagging, open/ended readback invalidation, immutable completion and guarded production readback sites.
It uses managed synthetic slots without native
recorders and never replaces the retained user capture. `profiler-fx-v1` separately checks live delivery,
render parity and pending/stop/reload behavior with owned documents and a temporary window.
Its parity readback uses AsyncGPUReadback so it does not invalidate the measured render intervals;
the production encoded-copy path still exercises ReadPixels and must report invalidation explicitly.
`profiler-analysis-v1` also checks unconfirmed numeric aggregation/comparison, compact agent warnings and
recorded threading metadata through baseline/reload snapshots. `profiler-comparison-ui-v1` checks yellow
GPU-only numeric backgrounds, compact values, recycled row cleanup and historical capture/baseline warnings.
These synthetic confidence checks do not validate timestamp accuracy with active Graphics Jobs.

`hsv-master-timing-v1` and the opt-in `profiler-gpu-audit-*-v1` diagnostics compare two catalog-linked
Hue & Saturation instances at 512/1024/2048, active and neutral. One forces the full range path with
an enabled empty interval; the other disables every Range and uses the Master fast path.
The outputs must match. Older HSV timing reports/retained fixtures describe the former math,
not the current weighted-gray Saturation and Lightness implementation.
They alternate 16 AB/BA pairs after two warmups, using 64 independent same-input ARGBFloat blits
per interval. CPU preparation uses 128 warmed direct-delegate calls. Native intervals divided
by 64 are batch-normalized elapsed device times, not isolated shader instructions or FPS.
The audit keeps fresh single-use reference recorders alongside the ordinary bounded pool:
`split` brackets immediate blits; `single` puts reference boundaries and blits in one diagnostic
command buffer; `same` renders exactly the same HSV material under both labels; `repaint` submits
from an owned window Repaint instead of Editor update. None changes the production renderer.
Each audit owns 216 reference marker identities until script reload and disposes their recorders.
Raw profiler exports and timing arrays are retained under GUID-owned `Temp/WhimTex/hsv-master-timing`
folders. Reports are never overwritten. The retained capture, user documents and focus are preserved.
An audit PASS means the diagnostic completed, not that all native timestamps are trustworthy.
Keep invalid results in the report. For comparisons retain only complete pairs whose two native
intervals are positive/single-invocation and agree with their independent references within 5%;
this is a diagnostic cross-check, not a production timing floor or proof against shared driver errors.
Repeated positive timestamp anomalies still require independent GPU-level verification.

The bounded `profiler-gpu-probe-*` diagnostics add drained-queue wall timing (submission plus completion
wait/readback, not pure GPU time), format/size sweeps, 0/1/8/64/128-pass scaling and never-reset reference
recorders. `sync` isolates no readback, pooled-only ReadPixels, AsyncGPUReadback completion, pre-only,
post-only and single-buffer readback. Their raw ReadPixels calls intentionally bypass the production
guard to reproduce native counter failure; an audit PASS does not certify those timestamps. They own
180–252 fresh reference identities depending on profile; recorders are disposed, identities last until reload.
The legacy Recorder control uses the same Unity backend and is not an independent hardware clock.
Normal timing refuses unsupported actual Graphics Jobs modes rather than treating delivered counters as valid.
These diagnostics never change project settings or restart the Editor.

`shader-fx-group-menu` checks group and tab Copy/Paste/Reset, nested/hidden/disabled
values, linked tab checkboxes, destination bounds/identity, clipboard rejection and
owned Undo/Redo on transient documents and unattached controls. `shader-fx-containers-v1`
also checks tab-checkbox geometry, native keyboard independence, export and JSON layout.
Neither fixture simulates physical mouse input. Shared metadata cases reject missing,
repeated, conditional, misplaced and non-bool tab header bindings in Unity and Node.

`fx-enableif` checks availability metadata and strict condition nesting, independent
visibility, disabled parameter rows/headers/previews, inherited blocking, preset/native/JSON
roundtrips, the real Selective HSV preset and external-validator parity. The dedicated case
uses transient models and unattached controls; it does not verify manual pointer input or
on-screen dimming. Existing rendered FX tests verify unchanged color processing separately.

`fx-containers` checks Group/Foldout/Tabs/Tab metadata and malformed nesting, optional
tab headings, inline and standalone previews, preset export and independently owned
layout arrays. Its bounded utility window checks content-width tab headers, native
keyboard submission, independent linked checkboxes and restored session presentation.
It leaves user documents/assets untouched and clears only the owned FX Undo/session keys.
Manual pointer interaction, every skin and script-reload continuity remain separate checks.

`fx-preparation-regression` checks direct parameter/list/name/type/ID edits, applied fallbacks,
duplicate priority, mutable gradient/curve/projective data, nested texture leases, Self ownership,
render-sized None inputs, current context dimensions and owned Undo/Redo. It uses only detached
objects, clears Undo only on its own FX and does not edit user documents or assets.
The opt-in `fx-preparation-before` and `fx-preparation-after` diagnostics run the same four warmed
CPU workloads (8/64 scalars, 32 mixed parameters, 12 Self textures), each with 11 timing batches.
They save retained float pixels and primitive timing arrays under `Temp/WhimTex/fx-preparation`;
existing reports are never overwritten. After requires the genuine pre-change `before-v2.json`
and compares seven float renders bit-for-bit, including Self/None/Layer/Texture input modes.
Stage medians/p95 are microseconds per call, not GPU execution, total render latency or FPS.
Allocation counting is separate and includes the reflection harness at material/input boundaries;
it must not be presented as exact production allocation counts. Fingerprints use direct delegates.
Compilation/JIT warm-up and output readback are outside timing. Existing profiler captures are retained.

`fx-empty-input-timing` is an opt-in diagnostic for the empty texture-input path only.
It compares a frozen pre-change implementation with the current production method,
using both typed delegates and the original reflective harness. It alternates 32 pairs
of 2048 calls for 0/8/64 nontexture parameters with an active 32px RT, writes GUID-owned
primitive arrays under `Temp/WhimTex/fx-preparation` and never edits production or assets.
Frozen nonempty dependencies reject execution; this is not a full old-renderer oracle.
Repeat separate runs to assess timing variability; no GPU or FPS claims follow from it.

`hlsl-only-fx-v1` checks the typed HLSL stack, HLSL-only catalog/clipboard signatures,
removal of Reference controls, group/clipping/Target/preview/export consumers, JSON/native
roundtrips and explicit rejection of external FX references before asset resolution.
It uses detached documents and in-memory payloads; no Unity assets, files, user windows or
clipboard content are changed. Render-consumer comparisons use primary-color endpoints,
not a general HDR/export color-space equivalence oracle.

`shader-fx-preview-v1` checks standalone/inline metadata, exact optional value types and
UV-first ordering, explicit positional @param bindings (including forward/hidden references,
all mapped value types, local diagnostics, native/portable/preset roundtrips and program sharing),
candidate/uniform separation, all 20 Hue & Saturation preview shader entries,
independent pixel expectations for every Saturation/Lightness track and the shared float Hue LUT with negative/repeated hue sampling.
It uses transient objects and writes a small generated image under Temp/WhimTex/fx-preview.
`shader-fx-preview-ui-v1` owns a temporary utility window, checks rendered hard/soft Slider
backgrounds, fixed track/triangle dimensions, matching track endpoints and numeric columns
at wide/narrow widths and with long values, shared program/binding reuse,
unchanged redraw suppression and compact right-side fallbacks, then closes it and restores focus.
These bounded tests do not verify manual dragging, complex live group/Target inputs, every
resource-valued signature, script-reload continuity or every graphics backend.

`shader-fx-preview-updates-v1` pauses all periodic preview schedules, submits 32 notified edits
and checks the next actual Editor update: one redraw per surface and one shared parameter rebind.
It mixes implicit and explicitly bound callbacks, and also checks same-update suppression, latest uniform pixels, event-driven Undo/Redo, unchanged
notification suppression, resumed polling for an unnotified edit and detaching a queued surface.
The fixture owns its utility window and FX, clears Undo only for that FX and restores focus.
These are scheduling/correctness checks, not a system-load benchmark or a measured millisecond latency guarantee.

`shader-fx-interval-v1` checks bounded float2 parsing and invalid defaults, API bounds/order,
preset export, native MinMaxSlider/Vector2Field selection, synchronized endpoint fields,
owned Undo/Redo, wide/narrow track/triangle geometry and actual float2 values in GPU previews.
It also checks public panel picking across both half-handles at each limit and full/empty ranges,
rejecting ancestor clipping or numeric-field overlap at wide and narrow widths.
It owns a temporary utility window and transient FX; cleanup restores focus and clears Undo
only for that FX. It does not claim manual pointer-drag or every backend coverage.

`shader-fx-cyclic-range-v1` checks percent-range flags, preserved wrapped order, full/empty
semantics, scalar numeric repetition, preset/native roundtrips, embedded previews, paired
numeric fields, synthetic public pointer dragging across both edges and whole-range moves,
zero/full-width stops at the original opposite endpoint (no global min/max reset), wrapped numeric
and marker positions, anchored-full preset/reapply/native roundtrips, immediate reversal after large overshoots, Escape cancellation,
and visibility/picking of both handles at full-range endpoints,
keyboard movement, owned Undo/Redo, one-turn Selective HSV preview colors and wide/narrow layout.
It owns a utility window and transient FX. It does not simulate physical mouse input or claim
all input-device/backend coverage. Ordinary scalar track/numeric widths remain unchanged;
range tracks remove the extra left/right inset rather than widening other controls.
The `fx-cyclic-range` profile combines this case with ordinary intervals, scalar preview layout
and Selective HSV rendering/persistence.

`canvas-viewport` compares regional composition with crops of complete renders for raster/HDR,
idle and active masked Drawing, Text, Shape (including Step), all gradient types, Noise, UV fill,
Vector, Boolean and transformed clipping groups. It checks full-frame isolation, zoom planning,
per-FX full-input prefixes/regional suffixes and a native-detail 64px text render with HSV on an owned 8K document. The PNG is saved under
`Temp/WhimTex/viewport`. GPU filtering tolerances are explicit; procedural edges compare visible
premultiplied values, raster cases also compare hidden straight RGB.

`canvas-viewport-8k` runs the ordinary 81px and 2048px brush curve at fit zoom and native zoom in
owned temporary windows. It requires window permission. Per-frame canvas dimensions accompany
CPU/GPU timings; the legacy 512px request is not the actual viewport size. Native-zoom cases also
check pan/rotation alignment, avoiding redundant requests and full-frame fallbacks after timing.
On 2026-10-18 D3D12, the test window used 512² at fit and 576² at native zoom, not 8192².
CPU median paint submission remained about 0.25–0.53 ms and preview submission changed from
1.18–1.28 ms to 1.28–1.38 ms; these are stage times, not presented FPS. Intermittent Editor/Pipeline
gaps and GPU interval variability remain in both controls. At this earlier stage, Half source/preview surfaces and sparse
stroke pages retained their previous sizes. This does not verify every backend or the excluded FX path.
The separate `canvas-viewport-8k-large` profile repeats the native-zoom cases in a 1600×1000 window.
Its 2026-10-18 visible render was 1216×960: median CPU paint submission was 0.47/0.29 ms for
81/2048px brushes and preview submission was 1.09/1.22 ms (p95 1.57/1.75 ms). These results
show no sustained slowdown in this workload; isolated Editor/GPU waits remain possible.

The subsequent regional brush-cache implementation was checked on the same 8K workload:

| View / brush | Brush cache before → after | CPU preview p50 before → after | GPU layer generation p50 before → after |
| --- | --- | --- | --- |
| Fit 512² / 81 px | 512 → 4 MiB | 1.282 → 1.229 ms | 0.071 → 0.035 ms |
| Fit 512² / 2048 px | 512 → 4 MiB | 1.367 → 1.197 ms | 0.244 → 0.053 ms |
| Native 1216×960 / 81 px | 512 → 17.81 MiB | 1.094 → 1.229 ms | 0.091 → 0.082 ms |
| Native 1216×960 / 2048 px | 512 → 17.81 MiB | 1.226 → 1.189 ms | 0.196 → 0.098 ms |

The smaller native window used a 576², 5.06 MiB cache. Six 8K traces passed; CPU stamp
submission medians stayed 0.26–0.51 ms. The 81px large-window CPU render increased by 0.135 ms
in this sample, while GPU generation decreased. These single-run comparisons do not establish
noise-free speedups or presented FPS; Editor/Pipeline gaps remain. Memory above is the cache's
logical payload: Unity's temporary pool may retain released textures, and the 512 MiB Half paint
source, stored pixels, stroke atlas and Undo are excluded. FX/full-input consumers keep the old path.

`canvas-viewport` additionally compares the regional brush output against independently CPU-filtered
full native texels on a non-power-of-two 1031×773 source crossing atlas pages. It covers signed HDR,
low alpha, soft masks, multiply/stamp blending, erasure, channel locks, Point/Bilinear filtering and
transforms. Dirty-cache updates match forced rebuilds exactly. Raw full-render comparisons remain
for ordinary cases; transformed extreme-HDR sampling uses the independent oracle to avoid treating
hardware interpolation-weight quantization as a seam. Half/output rounding tolerances are explicit.

`text-character-conversion-v1` checks independent glyph paint frames, original source immutability,
API conversion, shared FX/transform identity, owned Undo/Redo, JSON/native roundtrips, clipping,
empty/single-glyph groups, Boolean operand preservation and atomic layer-limit failure.
It uses detached models and owned transient FX, with a before/after preview under Temp/WhimTex.

The opt-in [codec and spill-policy comparison](Cases/Painting/CodecComparison.md) captures real
brush history blocks and compares lossless compression and bounded background history eviction.
It requires explicit native-library and temporary-asset approval; it never changes production painting.

`text-gradients` checks Text/Character coordinate oracles for every fill type and edge mode,
unchanged opaque coverage, paint-only cache reuse, the canvas-handle coordinate adapter,
API/JSON/native persistence, owned Undo/Redo, group/Target/thumbnail/export consumers and
missing-font paint snapshots. It also runs the shared figure-fill shader regressions.
The font catalog is temporarily isolated and restored; no user windows or assets are edited.

`source-tiling` checks intrinsic Source policies, explicit-mode priority and JSON roundtrips,
Reset defaults, File's independent U/V wraps, procedural Unbounded equivalence and Vector
cache-wrap/rebuild independence. It also runs geometric Clip, Feather, Shape/Vector parity
and persistence regressions. Models are detached; the current user document is not edited.

`brush-preview-cache` compares incremental live conversion against full-source conversion on
non-square, non-power-of-two images across disjoint dabs and partial edge tiles. It covers
nearly transparent paint, HDR, soft/mutable selection, stamp blending, erasure, channel locks,
wrapping, parameter changes, provisional reset and commit/cancel ownership. The existing
`brush-compute-correctness` profile also exercises the cached preview across all blend modes,
analytic checks, a frozen shader reference and document consumers, with compute and raster commits.

`brush-live-512-81-ui-current`, `brush-live-8192-81-ui-current` and
`brush-live-8192-2048-ui-current` diagnose movement **during** an ordinary stroke.
They own one detached document and temporary WhimTex window, submit all 360 points of a
near-full-canvas curve in order, and use a 60 Hz input target / 30 Hz canvas-update ceiling.
The explicit brush snapshot is hardness 0, spacing 0.225, flow/opacity 1, no pressure;
it does not read or overwrite saved brush preferences. Other controls use hardness 0.65,
spacing 0.15 and flow 0.35. Half storage and production commit-compute support are unchanged.
No stroke finalization, Undo extraction or full-size readback occurs inside the measured region.
The final proof image reads only a 512px preview after timing. Every window is closed on cleanup;
running an owned window still requires the user's permission where computer-control restrictions apply.

Controls include `brush-live-8192-81-full` (simple preview window), `-ui-stamps` (input/stamps
without preview updates), `-ui-direct` (direct document rendering), `-ui-raw` (direct segment input),
`-ui-convert` (persistent conversion target), `-ui-copy` (plain copy instead of preview assembly),
`-ui-unprofiled`, `-ui-warm` (15-second opening warm-up), `-ui-hidden`, `-ui-clear`, and `-ui-nouav`
(only the owned zero-filled control surface omits UAV support). These are diagnostic isolations,
not alternative production algorithms or visual-equivalence tests. `brush-live-state`
only reads open-document/brush metadata. Reports, raw captures and bounded PNGs live under
`Temp/WhimTex/brush-live-trace`; an existing stopped WhimTex capture is saved before replacement.

`brush-live-8192-81-ui-native` additionally uses documented native Editor profiler APIs, preserves
an existing stopped native capture, and restores CPU-recording settings. It records bounded
main/render-thread samples of at least 1 ms; this selection is not a complete call tree, and
inclusive entries overlap. Native capture changes overhead, so compare with the unprofiled control.
GPU samples are continuously drained per-Unity-frame totals with invocation counts; do not interpret
them as pure shader execution, sum nested intervals, or equate update cadence with presented FPS.
Editor idle throttling and Pipeline poll/compile pauses are included in raw intervals. In the
2026-10-17 D3D12 run, native samples identified roughly 98 ms `Application.Idle` periods and
264–540 ms Pipeline dispatch pauses; neither measures brush computation. Only native frame data
was used to classify those waits: optional raw native-marker recorder arrays can contain unavailable
or invalid cross-thread samples. The 8K display path and `WaitForLastPresentation` remain distinct
from the cheap CPU stamp path. Backend/driver causes of variable large-texture intervals are not
resolved by these tests. An in-stroke diagnostic PASS means the owned workload and cleanup completed,
not that frame-rate targets were achieved or a performance regression was fixed.

`brush-live-512-81-ui-post` and `brush-live-8192-81-ui-post` extend that fixture with
production finalization of the first stroke, then start a second after 100 ms. The second
stroke is cancelled after timing. `-ui-post-wait` waits for the first history transfer/writer
to finish before starting the second; it is a diagnostic control, not a production throttle.
The 8K `-ui-post-native` / `-ui-post-wait-native` variants retain public native CPU frames
of at least 8 ms through both strokes. `-ui-post-wait-noempty-native` additionally disposes
only the fixture's empty-layer detector before timing; user documents retain normal detection.
All post-stroke controls clear Undo only on their owned objects and drain their transfers before
destroying them. They require the same window permission and exclude any active user stroke.

Reports include transfer/staging/write queues, ordered frame timestamps, process CPU totals,
GC counts, and completed page worker timings. Working set is null when the runtime cannot report
it; allocated graphics bytes are not physical VRAM residency. Encoding time includes stream writes,
not just compression; overlapping workers must not be summed into elapsed UI latency.
On 2026-10-17, the 8K/81px curve touched 346 blocks: 435 MiB of GPU readback, 519 MiB of raw
history and about 28 MiB of files. Measured commit return was 619–842 ms, including nine staging
capacity waits. Native data identified a 230 ms readback-resource allocation during the second
stroke. Waiting for history alone did not eliminate the delay: the fixture performed five
full-resolution empty-layer checks, with 153–180 ms forced readback waits and a 1187 ms
presentation wait near second-stroke start. The single no-detector control reduced the observed
history tail from 3.82 s to 1.24 s and had no >20 ms presentation wait in the first 30 inputs of
the second stroke. These describe the diagnostic baseline before block alpha coverage.

After block alpha coverage and persistent stroke deferral were implemented, the same wait-history
control performed no full empty-content renders or forced readback waits: one map initialization
took 1.85 ms of measured GPU time. History tail was 1.14 s versus the earlier 3.82 s; commit return
was 613 ms. A separate immediate-second-stroke run started with 13 pending pages after 129 ms,
returned from commit in 684 ms and finished history 1.53 s later. No presentation wait above 20 ms
was observed in its first 30 second-stroke inputs. Both PNG previews were byte-identical to the
baseline. The wait-history run still had presentation waits up to 380 ms, and Pipeline polling/idle
pauses remain separate. These are individual 2026-10-17 RTX 5060/D3D12 observations, not a claim
that all 8K stalls or all backends are fixed.

`brush-alpha-coverage` compares each block flag and Empty/Present answer with independently rendered
full-resolution alpha on an odd 513 × 257 image. It covers separated occupied blocks, erasing the
last block, zero/soft selection, cancellation, clear/source replacement, Half cutoff boundaries,
non-finite alpha cleanup, repeated near-transparent strokes and storage-only dirty notifications.
`brush-buffered-compute-v1` initializes tracking before its blend/mask/HDR/reference comparisons;
the raster variant retains the unsupported-surface path. `layer-content-state-v1` additionally
checks reuse of exact FX output and rejection of reduced previews. `alpha-presence-v1` checks
asynchronous completion while idle, cancellation and resource ownership. The detector submits
pending GPU work through public `GL.Flush` without waiting for completion.

`paint-undo-disk-lifecycle` uses a GUID Temp store and separate session envelopes to check shared
limits, concurrent reservations, reload reopening, foreign-owner protection and scoped cleanup.
An owned headless Node child is terminated to verify cleanup after a real process exit; the user
Editor is never terminated. Unknown envelopes and reused process IDs are tested separately.
`paint-undo-retention` uses an isolated store and owned 513px SDR/HDR documents to check count
pruning, precise checkpoints, low-flow masked strokes, stale cursor rejection and new Undo after
forced clear. A foreign reservation fills the quota to prove rejection before any Half mutation.
Both restore the original store and metadata; no user settings or history are cleared.
They require `temp-files,user-state` and belong to the `paint-tile-history` profile.

`paint-undo-boundary` interleaves owned parameter changes and masked HDR strokes, including a
native group containing both. It verifies each Undo/Redo across the retained boundary without
empty pixel steps or skipped parameters, forced clear, and exact Half reconstruction/Undo while
a background checkpoint is being prepared.
`paint-undo-maintenance-8k` owns an isolated 8K document and store, makes 51 strokes (the first four
span the canvas perimeter), and lowers the count limit from 50 to 5. It records total completion
time separately from the longest main-thread maintenance call and its slowest measured stage;
`(GC)` marks a collection during that call. Reports belong to `Temp/WhimTex/paint-undo-maintenance`.
This is a synchronous diagnostic harness yielding between maintenance calls, not an interactive
frame-rate benchmark. Neither case opens a window or changes the user's document/settings.

The 2026-10-17 pre-change diagnostic measured 4,198 ms of blocking maintenance after stroke 51 and
40,363 ms for 50 → 5. Its CLI timed out, but the completed measurements and owned-fixture cleanup
were independently verified; it is timing evidence, not a runner PASS. After page-sized worker
compaction, incremental disk accounting and reuse of decode buffers/loaded paths, two final diagnostic
runs passed with longest main-thread calls of 14.3–15.1 ms at stroke 51 and 25.0–29.4 ms for 50 → 5.
Total background completion was 1.03–1.09 s / 8.66–8.73 s; writing the new limit took 6.57–6.85 ms. These are individual runs on
Unity 6000.7.0a6, RTX 5060, D3D12, not guaranteed maxima. Intermediate variants still incurred
150–285 ms collection-related spikes; that prompted buffer/path reuse before final checks.
The boundary, retention, disk lifecycle, small exact-history and 8K HDR perimeter suites passed;
the separate reload pair also passed after a confirmed native assembly reload (event observed and
old AppDomain marker gone). This does not claim Editor-process restart or other-platform coverage.

The `paint-undo-continuation` diagnostic profile checks drawing while count-limit cleanup is
already running: a small preflight, then paired 8K controls/cleanup with 81px and 2048px brushes.
It seeds 51 strokes across real Editor updates (four perimeter strokes), starts a checkpoint
worker, then draws strokes 52–55 along a near-full-canvas curve, rendering all 24 inputs per
stroke. A 50 ms inter-stroke target deliberately overlaps pending history transfers. The
control changes only its fixture's count-group identity after stroke 50; the pixel revision
chain, global limits and user settings remain unchanged. The shared transfer update callback
is temporarily timed and restored, and only this fixture's history files are removed on exit.
No window, user document or input device is controlled. Keep the Editor otherwise idle.

Reports under `Temp/WhimTex/paint-undo-continuation` separate preparation, painting, rendering,
1×1 GPU completion waits, transfer/maintenance updates and commit capacity waits. These are
per-input work measurements, not presented FPS. Raw intervals include Editor idle and Pipeline
poll compilation; polling is limited to once per five seconds to reduce that interference.
Main-thread housekeeping totals between inputs can include multiple update calls; the separate
maximum reports one call. Actual worker overlap is asserted. Three Undo/Redo operations verify
revision order and exact Half bytes in a bounded probe on the last stroke, with a check that
Undo really changes that probe. This does not verify every pixel of the 8K image.

On 2026-10-18, Unity 6000.7.0a6 / RTX 5060 / D3D12 completed the small case and paired 8K runs
in both orders. Movement medians were 5.8–6.1 ms for 81px and 6.7–6.9 ms for 2048px; paired
p95 values were 10.5–11.9 ms and 12.8–13.4 ms respectively. No sustained movement regression
from cleanup was observed, including the inputs that actually overlapped its worker. However,
the first measured input after starting cleanup waited about 48–53 ms for GPU completion versus
24–27 ms in the control. Later starts varied in both branches; this experiment does not resolve
the initial wait or prove all startup stalls absent. Preparation itself stayed below 0.3 ms.
The broad stroke still spent 435–636 ms in commit, also without cleanup. A repeat counted the
same 29/31/33/34 staging-capacity waits in both branches while queuing 830/860/900/935 MiB;
the bounded staging queue was near its 256 MiB cap. That commit backpressure is separate from
old-history compaction. Production drawing/retention code was not changed by this diagnostic.

The subsequent `paint-undo-startup-*` diagnostics isolate the first-input difference.
They use the same detached textured 8K fixture and 81px brush. `control` starts immediately;
`idle` defers the first measured input for at least 2.6 seconds without retention; `cleanup`
starts a real checkpoint worker; `cleanup-wait` waits for that worker before drawing.
The `*-pool` controls hold two initialized, matching Half temporary textures through priming
and release them immediately before the ordinary brush code borrows its targets. This adds
1 GiB of held 8K targets during test setup, not a production memory-policy change.
The `*-fenced` controls split completion before input, after the first dab, and after preview;
extra fences change scheduling, so compare the stages rather than treating them as normal FPS.

On 2026-10-18 / the same RTX 5060 and D3D12, observed first-input completion waits were:

| Condition | Wait (ms) |
| --- | ---: |
| Immediate control | 22.8 |
| Cleanup worker started after priming | 50.5 |
| No cleanup, 2.69 s idle | 57.5 |
| Cleanup worker already finished | 48.8 |
| Cleanup, two prepared targets retained | 12.0 |
| No cleanup, 2.85 s idle, two prepared targets retained | 11.1 |

With split fences, waiting before the first dab was only 0.24/0.30 ms; waiting after the dab
was 0.60/19.87 ms (control/cleanup), and waiting after the preview was 25.91/27.62 ms.
Main-thread submission remained below 0.4 ms per paint/render stage. This localizes the
additional startup cost to preparation/first use of the full-size stroke target, with an
additional first-preview cost in both paths. The idle and retained-target controls show that
an active checkpoint worker is not necessary to reproduce the large wait. Unity's temporary
pool may discard unused targets after a few frames ([GetTemporary contract](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/RenderTexture.GetTemporary.html)).
Reallocation/initialization is the supported explanation; the test does not distinguish native
allocation, residency and clear execution inside the graphics driver. It does not prove zero
worker contention in every workload. Holding a gigabyte indefinitely is not the proposed fix.

All six final controls passed their 96 rendered inputs, three Undo/Redo revisions and exact
Half probe. The retained-target first wait also repeated at 11.9 ms in an earlier run whose
final drain timed out; that earlier run alone is not a correctness PASS. Two initial 512px
preflights stalled before measurements because detached asynchronous graphics commands did
not progress without a repaint. Setup and final drain now use a 1×1 completion fence while
still yielding between Editor updates; the measured input path is unchanged. The small
preflight and original control/cleanup passed after the setup fix. Reports remain under
`Temp/WhimTex/test-runs` and `paint-undo-continuation`; no production rendering code changed.
Sparse storage/pool candidates and precision constraints are recorded in
[F15.14](../Context~/Backlog/BRUSH_IMPROVEMENTS.md#sparse-paint-storage).

An earlier, discarded single-call synchronous probe crashed the Editor during the 8K control:
the D3D12 log reported failure to allocate an 8 MiB readback buffer (`8007000e`). Accumulation
of native resources without real frame boundaries was suspected, not proven as the complete
driver cause. The replacement above yields between inputs/strokes, limits process-memory
growth and duration, and persists phase progress. Do not restore the dense synchronous probe.

`paint-tile-history-small` uses detached documents to check sparse coverage, queued low-flow strokes,
exact Half/storage Undo/Redo, disk-only restoration, mixed native/model Undo, history branching,
surface reconstruction, non-power-of-two edge blocks and unchanged hidden RGB. It checks the same
sync boundary as Save and a TIFF container roundtrip in Temp, without importing an asset.
Coverage tracking is enabled; Undo/Redo must restore the correct Empty/Present answer as well.
`paint-tile-history-8k-small`, `paint-tile-history-8k-large`, `paint-tile-history-8k-frame` and
`paint-tile-history-8k-frame-hdr` each own one 8K document. They check fractional selection and
opacity, HDR where applicable, precise bounded Undo/Redo probes, and report transferred bytes and
wall timings under `Temp/WhimTex/paint-tile-history`. Run large cases separately. The only full-size
upload is fixture initialization; subsequent uploads/readbacks are bounded pages or tiles.
The HDR perimeter case passed again with tracked alpha coverage, fractional selection and exact
Half Undo/Redo; the ring still touched 124 of 1024 blocks.
The perimeter cases also clear their own history and verify exact Half reconstruction from the
remaining checkpoint, using only bounded probes on the 8K surface.
These cases require `temp-files,user-state` for their owned files and Undo objects; no windows/input.

`paint-tile-history-raw` adds full-image exact SDR/HDR checks on detailed 513px sources, including
1×1 edge blocks and corruption rejection before any pixel restoration. The paired explicit
`paint-tile-history-async-prepare` / `paint-tile-history-async-verify` checks Editor-update completion
without an explicit drain across three wide HDR strokes. Run prepare and verify as separate commands,
allowing several seconds of Editor updates between them; a single update no longer drains all pages.
`paint-tile-history-queued` checks six
overlapping 1536px strokes in SDR/HDR: the first three complete without CPU extraction or capacity
waits, the queued revisions stay within the shared staging budget, and immediate Undo/Redo restores
every complete Half/storage revision exactly, including masks, eraser and tiny flow.
`paint-tile-history-8k-textured` owns an opaque noise source to expose
compression cost hidden by blank-canvas benchmarks. `paint-history-codecs` compares the available
portable compression streams on bounded synthetic buffers. Large cases preserve a previous stopped
profiler capture to Temp before recording their own detailed phase profiles; an active capture is rejected.

The reload fixture includes a cleared-history checkpoint followed by a new stroke, checking both
the shared session path and exact Half/Undo/Redo after real assembly reload. A `recompile` reply of
`up_to_date` is not a reload: require an actual compilation/reload event before verification.

The two explicit `paint-tile-history-reload-prepare` / `paint-tile-history-reload-verify` entries
bracket an actual normal Unity script recompile. Preparation intentionally leaves one unique owned
document; verification checks exact stored/Half pixels and Undo/Redo, then cleans it up. Do not
perform other edits between them. The verify entry refuses Undo if the current group changed.
On 2026-10-17 these checks and the compute/raster suites passed on Unity 6000.7.0a6, RTX 5060,
D3D12, Linear. Other backends, asynchronous-readback-unavailable devices, disk-full behavior and
Editor-process restart are not verified by these runs; restart does not preserve the Undo session.

At 8K, the 32px perimeter uses 124/1024 blocks (12.1% of source pixels); a local 32px stroke uses
4 blocks, and the tested 2048px brush uses 100. Readback includes before/after Half plus straight
storage, not just the final 8-bit pixels: 5/155/125 MiB respectively, or 186 MiB for the HDR frame.
The 2026-10-17 phase-profiled optimization run measured stroke submission plus forced drain:
Standard frame 883 → 497 ms, HDR frame 1222 → 607 ms, and the 2048px brush 1054 → 774 ms.
Undo changed 1016 → 277 ms, 1362 → 422 ms and 927 → 254 ms respectively. These are individual
diagnostic runs on the hardware above, not steady-state medians or interactive frame latency.
GPU/GC/queue variance remains: earlier optimized runs measured 476/533/614 ms for the same
three completion scenarios. Local small-stroke values from the earlier pass are not remeasured here.

On the detailed 8K source, always compressing pages still took 4616 ms for submission plus drain;
adaptive raw storage reduced this to 396 ms, with Undo 707 → 175 ms. That comparison isolates the
adaptive storage change after the other optimizations. The raw journal used 150 MiB for 100 blocks;
the empty-source broad stroke used 7.3 MiB and the two perimeter journals 0.50/0.60 MiB. Stage
profiles identify readback waits, CPU extraction/patching, write backpressure, validation, decode,
and bounded texture uploads separately. They measure main-thread wall time, including queued GPU
work; they are not GPU timestamp measurements. Those measurements predate deferred staging.
Integrity-failure checks, exact stored/Half restoration, both compute and raster suites passed.

The subsequent deferred-staging run measured return from a stroke separately from forced drain:
2048px SDR brush 640 → 12 ms; HDR perimeter 505 → 40 ms. Both queued all their pages without CPU
extraction or capacity waits (125/186 MiB owned GPU staging). Immediate forced drains still took
1023/907 ms, so this improves responsiveness, not total transfer throughput. These remain individual
diagnostic runs, not interactive FPS or guaranteed worst-case bounds. A single-block page now uses
256×256 instead of 1024×256; exact tests cover one-, two- and three-column pages. Full completion
can still block on queue capacity, GPU pressure, fallback reads, Undo, saving or resource release.

`drawing-readback-format-accuracy` compares the retained Half-staging readback with
matching storage staging: alpha/color ramps, a float conversion reference, signed HDR,
and 240 low-flow masked strokes/erasures. It checks exact working-surface preservation,
production/diagnostic agreement, at most one 8-bit storage step of difference, and GPU state.
`drawing-readback-format-512` is a bounded paired timing smoke. The separate
`drawing-readback-format-8192`, `drawing-readback-half-8192` and
`drawing-readback-format-hdr-8192` perform **one** transfer/upload per Editor command,
with detached fixtures and unique reports in `Temp/WhimTex/drawing-readback-format`.
Allow Editor updates between large samples. Never batch repeated full-size `Apply` calls
in one synchronous command: the first 8K series on D3D12 retained 4 GiB in the frame's
release queue and failed allocating another 256 MiB upload scratch resource. That series
is invalid; the revised one-transfer entries avoid that test-only accumulation.
All these cases require `temp-files`, and never access user documents, Undo or windows.
On 2026-10-17, Unity 6000.7.0a6 / RTX 5060 / D3D12 / Linear completed the revised
cases: three independent 8K standard samples per path gave median ReadPixels wall
latency 723.17 → 209.68 ms (ranges 667.76–734.27 / 183.37–337.98 ms). These include
queued GPU work and fresh fixture preparation dependencies; they are not interactive
latency guarantees. The 743-check accuracy case kept every working Half surface
bit-identical; stored Standard bytes differed by at most one code value, including
alpha crossing 0↔1/255. HDR bytes were exact. Compute/raster regressions passed
857784 / 857783 checks. Other backends and Gamma color space remain unverified.

`brush-buffered-stroke-v1` checks the immutable paint source, soft selection applied once,
all 29 blend modes in Stamp/Stroke with Standard/HDR, independent blend arithmetic,
Flow/Opacity/pressure, erasing, cancellation/commit, 8-bit and signed HDR storage,
projective/wrapped canvas-space masks and caller GPU state. Full-image reference comparisons cover
dirty regions, tiled commit seams, non-square partial tiles and the portable shader-copy fallback.
It owns only transient GPU/model
fixtures. `brush-dynamics-v2`, `brush-hlsl-v2` and `brush-write-protection` add pressure curves,
tip variants, first-stamp correction, group/Target/clipping/thumbnail/export and channel locks.
These brush cases do not open windows, drive input or restore window focus.

The separate opt-in `brush-pipeline-benchmark-smoke` and
`brush-pipeline-benchmark` profiles compare the previous conditional-buffer route
with the current unified route at 512 through 8192 pixels, including large brushes,
selection, opacity, blend modes, pressure, channel locks and HDR. Read the
[baseline provenance and measurement limits](Framework/Painting/BrushBaseline/README.md)
before interpreting the output. They require `temp-files`, own only detached GPU
fixtures, and write unique raw timing/memory reports under project
`Temp/WhimTex/brush-pipeline-benchmark`.

The initial 2026-10-17 check, before region optimization, used RTX 5060 / D3D12 / Unity 6000.7.0a6 / Linear.
The corrected diagnostic passed eight smoke cases, two full 20-case series and
four separate 8K repeats. At 4K with a 2048-pixel brush, the second series gave
these whole-stroke medians (16 preview updates, milliseconds): Normal 5.78 → 7.75,
fractional selection 6.06 → 11.02, HDR 5.92 → 9.49, Opacity 8.95 → 8.04,
pressure 9.92 → 8.76, Stamp blend 11.00 → 9.98. This is not a universal speedup.
One full-size RGBAHalf buffer costs 128 MiB at 4K and 512 MiB at 8K: the simple
path adds one while the former buffered path removes one during the stroke;
the commit scratch means peak savings depend on the mode.

8K Opacity/Stroke blend consistently improved to about 25/27 ms from 38/40 ms,
while HDR changed from about 20 to 31 ms. Normal was unstable across series:
an isolated repeat gave about 19.5 → 24.3 ms, but full runs showed new-path spikes
up to 929 ms. The role of resource reuse/residency is not established; neither
those spikes nor a universal warm-speed claim should be hidden in an average.
Interactive frame pacing, other GPUs/backends and full-document FX/Undo/storage
were not benchmarked. The initial full-size-source ReadPixels diagnostic caused
a native readback allocation failure; it was replaced with a real 1x1 readback RT,
and its earlier reports are excluded. See the baseline README for the incident
and the remaining limits.

The subsequent region implementation limits commit scratch to 1024×1024 RGBAHalf (8 MiB)
and copies compact padded stamp backdrops. `brush-region-benchmark-smoke` and
`brush-region-benchmark` compare full assembly with this path; both sides share the current
stamp renderer. See [reference provenance and methodology](Framework/Painting/BrushFullAssembly/README.md).
`brush-isolated-smoke` checks 512-pixel canvases; `brush-isolated-current` selects separate
8K invocations. Prefer individual IDs after the smoke test. These use synchronous calls,
two warmups and nine timed strokes, without async carriers or Editor-frame delays.

The resumed 2026-10-17 synchronous series passed all eight smoke modes, eight 4K/2048
cases, nine 8K cases (256/2048 brushes), two full-assembly reference cases and three
current-path repeats. Current 8K/2048 medians were 23.74–29.12 ms per 16-update stroke;
the largest sample was 55.64 ms in an HDR repeat. In the same Editor session, full assembly
gave Normal 118.08 ms (max 805.58) and Stamp 109.70 ms (max 960.30); current repeats after
those reference runs gave 23.48 ms (max 24.04) and 27.99 ms (max 30.96). Commit diagnostics
fell from about 97–105 ms to 1.7 ms for those two cases. Phase barriers change timing;
these values are not interactive frame rates or a universal speed ratio.

Commit scratch at 8K fell from 512 to at most 8 MiB. For this fixed 2048-pixel stamp,
backdrop capacity is conservatively 36.125 MiB instead of 512 MiB. Full-size source/stroke
and preview memory remain; neither figure is total physical VRAM. Full-assembly stalls
were reproduced while the current path completed without them, but exact driver residency
causality remains unmeasured. Earlier async timeouts are excluded from this accepted series;
their ownership was recovered before the restart and synchronous checks. Correctness and
source/scalar tests passed, cleanup completed, and the runner lock was released. Raw captures
and the accepted manifest are under project `Temp/WhimTex/brush-pipeline-benchmark`.

The compute-commit trial (2026-10-17) adds `brush-compute-correctness`: forced compute
and actual non-UAV raster fallback run the same suite, including all 16 write masks at
zero/tiny alpha, full-image non-square bounds, group/Target/clipping, thumbnails,
PNG roundtrip and EXR encoding. Final checks passed 857784 / 857783 assertions respectively.
The final shader compiled without new diagnostics. No windows or user documents are used.

Opt-in `brush-compute-512-128`, `brush-compute-4096-2048`, `brush-compute-8192-2048`
and the `*-256` profiles compare **current tiled raster versus compute final commit**.
They require `temp-files`; the 8K cases require at least 7000 MB reported graphics memory.
Use the small profile first. Both paths share current accumulation and preview code; two
warmups precede nine alternating whole-stroke pairs and nine separately fenced phase pairs.
The fixture retains one extra idle control surface for allocation-free A/B switching.
Completion uses a real 1×1 readback target, never a full-size staging readback.

On RTX 5060 / D3D12 / Linear, final Normal commit medians were 0.803 → 0.595 ms at
4K/2048 and 1.826 → 1.230 ms at 8K/2048. Whole 16-update strokes changed
7.620 → 7.409 and 22.650 → 22.060 ms respectively. Final 8K selection repeat:
2.101 → 1.365 ms commit, 26.077 → 25.292 ms whole stroke. Committed probes matched
exactly; the full correctness suite separately compares pixels with half-precision tolerances.
Compute removes up to 8 MiB of commit scratch. Full-size source/stroke and sequential-stamp
backdrops remain; their memory is not eliminated by compute.

Keep the outliers: an earlier 8K/256 compute run reached 258.332 ms, with a separate
phase sample spending 195.30 ms in drawing and 0.605 ms in commit. One 8K selection
raster series reached 228.411 ms. Subsequent repeats completed normally, but do not
establish the scheduling/residency cause or universally smooth input. Raw captures and
`compute-commit-report-2026-10-17.md` under project `Temp/WhimTex/brush-pipeline-benchmark`
retain all runs. Other GPUs/backends, actual unsupported hardware, Gamma mode and
interactive input latency remain unmeasured; unsupported-path behavior is tested with
non-UAV surfaces on the current device.

### Brush spike diagnosis

`brush-trace-smoke` and opt-in `brush-trace-8k` run 32 detached strokes per case.
Every setup, update, preview and commit records main-thread submission separately
from the completion wait, with GC collection counts and monotonic timestamps.
These are wall times, not GPU timestamps. Fenced traces serialize every stage;
streamed traces fence only stroke boundaries. Neither is interactive frame pacing.
The `brush-trace-control-*` cases isolate readback, preview, mesh updates and source
bindings; their output is a diagnostic control, not a pixel-equivalence reference.
`brush-trace-warm-*` retains two consecutive 32-stroke traces on the same resources.
Only the paired controls retain an extra idle source surface.

`brush-native-markers-start` / `brush-native-markers-stop` bracket a separately
selected trace with supported public CPU recorders. They leave `Profiler.enabled`
unchanged, refuse an existing Unity CPU capture, and release their own recorders
on Stop or after a 90-second deadline. Native summaries aggregate per frame;
trace deltas use available current-frame counters. Missing markers are not evidence
of zero work. No OS tracing or native plug-in is used by these cases.

The 2026-10-17 investigation on RTX 5060 / D3D12 reproduced 12–31 ms completion
waits after stamp submission, whose main-thread work was around 0.1 ms. They also
occurred without preview and with a different completion mechanism. Dropping the
extra A/B surface did not remove them. A fixed-mesh control and source-binding
controls motivated removing the unused full-size source binding from ordinary
stamp accumulation. Subsequent small-brush repeats were smoother, but this does
not prove that binding caused every previous outlier. Large-brush selection still
showed a first-series outlier; consecutive repeats on the same resources did not.
One separate 8–10 ms main-thread outlier coincided with GC in the diagnostic
session; it must not be attributed to the shader.

Public native markers distinguish cold texture creation/upload/scratch reservation
from the measured warm strokes. They do not establish the driver scheduling or
residency cause of the remaining intermittent waits. The historical 195–258 ms
events were not reproduced by these traces; their exact cause remains open.
Compute remains enabled. Both compute and raster correctness suites passed after
the binding change (857784 / 857783 checks). See the local
`Temp/WhimTex/brush-pipeline-benchmark/spike-investigation-2026-10-17.md` for raw
captures, instrumentation limitations and the unresolved native GPU diagnosis.

`vector-tools-brush-lines-v1` checks Circle/Square/Diamond cursor selection,
Shift axis locking at two canvas rotations/zooms, modifier transitions, endpoint
connection, per-stroke mask ownership and Undo/Redo. It owns a transient window
and requires `windows,user-state`. `vector-brush-v1` also compares tip coverage
against analytic shapes and sparse/dense tapered strokes, without a window.

`vector-tools-brush-editing-v1` checks repeated LMB additions, RMB holes/full erase,
Enter, toolbar/Properties Finish Editing and Edit Mask, selection changes, cancellation,
immutable source snapshots and native Undo/Redo. It captures its owned window under
`Temp/WhimTex/vector-mask-editing.png` and requires `windows,user-state,temp-files`.
`vector-brush-v1` additionally checks mask growth without resampling, bounded storage,
all three eraser tips and non-accumulating AA coverage across repeated samples.

The 2026-10-17 resumed check passed `vector-brush-v1`, `vector-tools-brush-editing-v1`,
`vector-tools-brush-lines-v1`, `vector-tools-brush-v1` and `vector-tools-cancel-v1`
in Unity 6000.7.0a6; owned cleanup completed. The empty-window fixture sets its
viewport directly before the first stroke because navigation commands require a
rendered image. This run does not establish tip/cursor agreement on manually
scaled or projectively deformed mask figures.

A later cursor regression check reproduced a hidden overlay despite a true cursor
visibility flag. `vector-tools-brush-v1` now checks the displayed overlay after canvas
refresh and during drawing; `vector-tools-brush-editing-v1` additionally compares
owned-window pixels with the cursor hidden, hovering, drawing and erasing. The drawing
comparison retains the identical held-stroke preview, so its fill cannot count as the
cursor. Both updated cases passed on 2026-10-17 in Unity 6000.7.0a6, including owned
cleanup, after the shared-overlay visibility fix. They use `windows,user-state,temp-files`;
captures under `Temp/WhimTex/vector-cursor-*.png` are bounded to the owned 1280x820
window, not the user's document texture. The earlier five-case pass predates these pixel
assertions. No test runner lock remains.

### Vector prototype

The `vector-feather` profile checks Inside/Outside/Centered coverage against an
independent edge profile, tiny widths, holes, dashed strokes, CPU/GPU parity,
transforms, frame rebasing, clipping, Target input, thumbnails and export-sized
rendering. It also checks native Undo/Redo, API patches and JSON/TIFF persistence.
It uses detached documents; declared effects are `temp-files,user-state` for a
comparison PNG and an owned Undo group. No user windows or assets are modified.

`vector-clipper-reuse-v1` compares scoped reuse with fresh Clipper instances,
including exact contour order/seams, mixed operations and fill rules, retained
outputs, nested scopes, reentrant isolation, workload exceptions and scope exit.
It owns detached polygon data and does not retain engines between builds.

`vector-prepared-geometry-v1` compares direct prepared contours with the original
normalized-anchor route, including float round trips, duplicate points, contour
seams, original input limits, snapshot ownership and warmed geometry replacement.
Extreme-coordinate cancellation retains the original flattening path and is
checked against both scalar and Jobs preparation.
`vector-prepared-fill-v1`, `vector-prepared-stroke-v1` and
`vector-prepared-dashes-v1` each cover 96 exact CPU/coverage comparisons and eight
GPU pixel comparisons. Cases include holes, fractional and negative coordinates,
degenerate contours, ordered figures, AA/Step, clipping, projective/reflected
transforms and every stroke position/join/cap combination. All four cases passed
on 2026-10-16; the five new regression IDs are included in the `vector` profile.

`vector-prepared-before-v1` / `vector-prepared-after-v1` measure the scoped-engine
and direct Boolean-contour changes. They use the same six cold fixtures and frozen
RGBAFloat references as below, writing immutable `prepared-before` / `prepared-after`
reports under `Temp/WhimTex/vector-clipper-v1`. Nine fresh uncached samples exclude
two engine warmups; compile/JIT time is not part of the cold geometry metric.

Measured 2026-10-16 in the same Editor, completed median milliseconds including
GPU readback (all six exact pixel deltas were zero):

| Fixture | Before | After |
| --- | ---: | ---: |
| Vector 512 | 74.15 | 72.89 |
| Boolean 4, styled/dashed outline, 512 | 196.40 | 190.52 |
| Boolean 16, fill, 512 | 188.54 | 158.23 |
| Vector 1024 | 113.49 | 119.80 |
| Boolean 4, styled/dashed outline, 1024 | 291.78 | 294.88 |
| Boolean 16, fill, 1024 | 253.83 | 228.96 |

The 16-operand cases improved about 10–16%; the small differences in the other
cases are inconclusive in this capture and must not be advertised as a universal
speedup. Resolver call counts remain 4/17/62; no additional Union passes were
removed. Separate phase measurements show input preparation for the 16-operand
cases dropping from 11.97/11.11 to 4.30/5.95 ms. Phase medians come from separate
renders and must not be summed as an exact decomposition of whole-render medians.

`vector-clipper-paired-1-v1` through `vector-clipper-paired-4-v1` investigate timing
variation without editing production code. Each independent block alternates AB/BA
renders of new Vector documents: 16 pairs at 1024 and eight at 512, plus separate
phase samples. The control uses the wrapper's existing reentrant-isolation path to
create a fresh Clipper per operation; it is not a historical binary, and current
validation/final Clear remain enabled. The direct Boolean-contour path is unused.
All temporary scope state is restored synchronously; profiler capture and user
documents are untouched. Raw samples, GC collection deltas and CPU/readback times
are retained in unique `Temp/WhimTex/diagnostics/vector-clipper-paired-<GUID>` folders.

The 2026-10-16 repeat produced 64 samples per mode at 1024: fresh-engine/scoped
medians were 122.77/117.97 ms completed and 104.78/99.09 ms CPU submission. Scoped
completed medians by block were 117.44, 117.64, 119.93 and 117.36 ms, versus fresh
117.87, 126.08, 116.56 and 126.49 ms. At 512, 32 samples per mode gave 77.81/75.51 ms.
No consistent slowdown was observed; the broad tails preclude a universal speedup
claim. The earlier 1024 CPU submission medians were already 103.12/102.76 ms:
the apparent +5.6% was in the GPU-completed metric, not an observed CPU regression.
All 32 frozen-reference pixel comparisons were exact. The initial diagnostic
attempt lost its nested sample array during serialization and is excluded from
these statistics; subsequent runs preserve all samples with managed serialization.

`vector-union-fill-v1`, `vector-union-stroke-v1` and `vector-union-dashes-v1`
separately compare rendered pixels against the original two-pass normalization:
48 fill and 216 cases for each stroke mode. Inputs cover holes, shared edges,
point touches, duplicate contours, self-intersections, acute stars and random
contours, plus compound inputs with mixed fill rules. Stroke variants cover all
positions, joins and caps, three widths, AA/Step, relative/absolute and odd dash
patterns with negative offset. The retained touching-partition counterexample
must have identical fill but differing centered stroke/dash pixels when Union is
blindly skipped. An isolated counter asserts that the exact fixed-point fast path
actually skips one Clipper call. Owned previews go to
`Temp/WhimTex/vector-union-appearance`; no user document or capture is changed.

`vector-union-before-v1` and `vector-union-after-v1` repeat the six cold fixtures
below as `union-before` / `union-after`, with the Burst budget guard already in
both versions. Original RGBAFloat references are reused read-only; timings are
new immutable reports. Vector-only fixtures are controls: their path is unchanged,
so their timing variation must not be attributed to the Boolean optimization.

`vector-clipper-regions-v1` retains the previous Boolean-normalization sequence as
an independent oracle over unchanged Clipper2. It compares exact oriented vertices
up to seam rotation and path ordering on 1,200 cases, including touching/self-crossing
contours, all four Boolean operations and mixed fill rules. It retains a counterexample
to skipping normalization of prior Clipper results. `vector-clipper-budgets-v1`
compares exact visit counts and rejections to the old active-list sweep, including both sides of
the four-million-visit limit. Both use test-owned geometry; the production budget
check uses short-lived native arrays and an integer-only Burst job.

`vector-clipper-before-v1`, `vector-clipper-before-timings-v1` and
`vector-clipper-after-v1` are opt-in diagnostics under
`Temp/WhimTex/vector-clipper-v1`. Before phases require the original wrapper and must
never be used to regenerate goldens after optimization. The first capture retained
whole-render timings and pixels; `before-timings` adds complete structured phase
data without replacing those captures. The after entry writes `after-burst` reports
(`after` and `after-final` retain intermediate managed candidates)
and compares to the frozen RGBAFloat pixels
exactly. Each phase uses the same six fixtures as the cold benchmark: nine fresh
uncached documents after two engine warmups. Three additional fresh renders measure
the stage breakdown separately, excluding timing-sink overhead from whole-render
medians. Counts must agree across those three renders. Parent timings are inclusive.
The scoped sink and instrumentation suppression preserve user profiler captures;
no open document, permanent asset or profiler baseline is replaced.

`vector-preparation-flatten-v1` compares Jobs/Burst cubic subdivision against an
independent scalar reference: exact points and order, seams, tolerances, degenerate
curves and repeated execution. `vector-preparation-coverage-aa-v1` and
`vector-preparation-coverage-step-v1` compare masks to scalar scan conversion,
including holes, narrow features, all joins/caps/positions, dashes, transforms,
clipping and overlapping translucent figures. Fill/stroke coverage is exact;
intersection reconstruction and GPU paint allow only their stated floating-point
rounding tolerances. These cases use owned transient data and restore render state.
`vector-preparation-coverage-budgets-v1` checks pre-dispatch work limits, accounting
for previous figures, fractional edge spans and crop bounds. Oversized synthetic
inputs cannot reach dispatch; exact-limit positives use only six pixels.

`vector-cold-benchmark-v1` is an opt-in diagnostic. It requires the six frozen
pre-change RGBAFloat references in `Temp/WhimTex/vector-cold-jobs-v1` and enabled
Burst. It never regenerates those references during comparison, and refuses to
overwrite `after-final` reports. Each of nine measured samples creates a fresh
document, so geometry, Boolean results and coverage start uncached. Two engine
warmups are excluded; this does not measure script/Burst compilation. It records
CPU submission separately from completion including GPU readback, not UI FPS.
Cases cover 512/1024 curved Vector, four-operand Boolean with a styled outline,
and sixteen-operand Boolean fill. Exact raw-pixel differences are reported against
the pre-change captures; inspect the retained PNGs as well.

`vector-paint-cache-v1` checks retained coverage across fill/stroke paint edits,
geometry invalidation, Boolean-result reuse, translucent overlap and recovery after
the owned paint RenderTexture loses storage. It uses transient objects and checks
colors against an independent CPU calculation, without changing the open document.
`vector-paint-benchmark-v1` is an opt-in diagnostic requiring the frozen pre-change
reference in `Temp/WhimTex/vector-paint-benchmark-v2`; it does not create a baseline
from the current renderer. Timings distinguish CPU submission from completion with
GPU readback and are not whole-editor interaction FPS.

`vector` selects geometry, native rasterization/FX/Target integration, mask-brush
rebuilds, JSON/native-TIFF persistence, Shape conversion and 94 Shape/Vector pixel
comparisons, including shared styled outlines. `shape-strokes-v1` also checks relative
dashes, Feather, transform width, clipping/Target, thumbnails and export.
It uses owned transient data only. `vector-tools` selects nine functional
UI scenarios: figure/node transforms, Pen, Brush, cancellation/capture loss, stale
layer removal, window focus loss, Position/Join/Cap icon controls and dash editing. It needs `--allow-effects windows,user-state`;
all gestures run in owned utility windows and restore preferences/focus afterward.
Native Undo/Redo is exercised; no user document is used. These are functional checks,
not pixel-perfect UI goldens or a restart/reload acceptance test.
`boolean-group-mode-v1` checks the five group Mode icon buttons, Combine appearance selection, uniform/mixed state,
empty groups, native Undo/Redo, repeated clicks and unchanged nested operations.
It requires `windows,user-state,temp-files` and captures the owned window to
`Temp/WhimTex/boolean-group-mode.png` for visual inspection.
`vector-stroke-style-v1` checks all nine icon buttons, selected-state synchronization,
Undo/Redo, repeated-choice no-op, disabled Stroke and retained brush source.
The separate `vector-stroke-style-preview-v1` also requires `temp-files` and writes
the actual owned inspector to `Temp/WhimTex/vector-stroke-style-preview.png` for visual review.
`vector-dashes-v1` checks text/pair/preset synchronization, odd cycles, Enter/blur/Escape,
invalid input, Undo/Redo, cap/width/offset preview updates and disabled Stroke.
`vector-dashes-preview-v1` requires `temp-files` and captures the controls and preset
gallery to `Temp/WhimTex/vector-dashes-editor.png` and `vector-dashes-presets.png`.
These are actual UI captures for inspection, not pixel-golden comparisons.
`shape-stroke-ui-v1` requires `windows,user-state,temp-files` and checks the same
shared controls on Shape, native Undo/Redo and preserved Feather/Transform settings.
Its actual inspector/canvas capture is `Temp/WhimTex/shape-strokes-editor.png`.
`stroke-seams-v1` requires `temp-files`: it checks 1,080 round capsules and 621
round joins for artificial interior boundaries, not just covered area. The shared
Shape/Vector star preview is written to `Temp/WhimTex/stroke-seams.png`.
`stroke-alignment-v1` requires `temp-files`: it checks full round dots/caps for both
offset sides, three widths, two dash lengths and all joins, plus holes/reversed winding,
collapsed insets, split narrow necks and unchanged open paths. Its actual render is
`Temp/WhimTex/stroke-alignment.png`: top Inside, bottom Outside; each pair is Shape
then Vector, with dots on the left and round-ended dashes on the right. The parity
matrix includes 24 offset-dot/dash comparisons on rectangles and stars.

The separate `vector-render-preview-v1` diagnostic requires `--allow-effects temp-files`
and writes actual composition pixels to project `Temp/WhimTex/vector-render-preview.png`.
Inspect that image; the existence of the PNG alone is not a visual-quality verdict.
`vector-brush-preview-v1` uses the same effects and renders two cubic fits of the
same saved mask, with control handles, to `Temp/WhimTex/vector-brush-curves-preview.png`.
Left: 0.25 reference-pixel tolerance; right: 4. `vector-brush-v1` checks smooth
closed joins, cubic density, reversible precision, unchanged mask bytes, holes and
narrow features. `vector-tools-brush-v1` also checks precision Undo/Redo through Properties.
`document-json-schema-v2` covers the additive frozen Vector defaults and source-mask
metadata. Schema validation does not decode/validate mask byte counts; native
`vector-persistence-v1` checks those rejection paths.

### Runner selection

`document-lighting` runs the owned-document Directional/Point scenario: local lighting baseline,
multiple HDR sources, disabled sources and per-document material isolation, regional cache changes,
native regions within an 8K canvas, Global Normal Lighting/Bevel, Shader Graph inputs,
group/Target/clipping/thumbnail paths, JSON/TIFF roundtrips and Undo/Redo. The API case checks
validation, revisions, IDs, native field bindings and the drag guard on an unshown owned window.
It does not cover native pointer interaction or visible panel layout. The profile requires
`temp-files,user-state`; it does not show a window or manipulate the user's document.
Measurements and a small owned TIFF remain under `Temp/WhimTex/lighting-*`.

`figure-gradient-canvas-v1` exercises shared handles on all four Shape/Vector/Boolean Group palette gradient fills:
anchor movement under parent transforms, unchanged figure transforms, angular range/Ctrl,
palette keys, Undo/Escape and Boolean appearance gating. It requires
`windows,user-state,temp-files`; actual Shape/Vector/Boolean Group canvas previews remain in a GUID diagnostic directory.
It also checks every Boolean mode and Combine Group/Layers handle availability, preserving child geometry and appearance.
`figure-fills-v1` checks CPU/GPU angular repetitions and palette wrapping;
`figure-fill-persistence-v1` checks repetitions in JSON, API, conversion, native payload and TIFF.

`gradient-angular-canvas-v1` checks split endpoint colors, both opening directions,
closing, rotation/translation, color keys/midpoints, Undo/Redo, Escape, mirrored hit testing
and JSON roundtrips in an owned window. It requires `windows,user-state,temp-files` and
retains closed/open canvas captures under `Temp/WhimTex/diagnostics/<GUID>/`.

From the package root:

```sh
node Tests~/scripts/run-tests.mjs --list
node Tests~/scripts/run-tests.mjs --review --profile core
```

Read selected sources and declared dependencies in full. Copy the current fingerprint, then run:

```sh
node Tests~/scripts/run-tests.mjs --run --profile core --reviewed "<fingerprint>" --project-path "<project-root>"
```

Choose **one** selector. None expands into unrelated scenarios or runs inferred dependencies:

| Selector | Scope |
| --- | --- |
| `--id canonical-reader-v2` | One scenario |
| `--ids canonical-reader-v2,display-channels-v2` | Exact list, in this order |
| `--group rendering` | Scenarios with this explicit group |
| `--profile quick` | Reviewed named subset |
| `--profile node` | Independent read-only Node tests; no Unity |
| `--profile documents` | Document/import cases and source guards, diagnostics excluded |
| `--profile regressions` | Only regression scenarios |
| `--profile source-guards` | Only source/contract guards |
| `--profile verify` | All non-diagnostic scenarios, including runner infrastructure |
| `--all` | Every **catalogued** scenario, including diagnostics and permissioned workflows |

`quick` checks the runner, 0.12.5 files and all registered references without Unity. `core` has two Unity regressions
and the frozen-file Node regression. `compatibility` is a small subset, **not** the full file
roundtrip suite. `async-protocol` checks Start/Poll/Cleanup using owned SessionState keys, not UI
scheduling.
Feature profiles such as `documents`, `layers`, `fx` and `painting` exclude diagnostics;
`diagnostics` selects them explicitly. The independent `runner-live-v2` tests actual Editor
verdicts and cleanup. Diagnostics are not silently counted as passing regressions.

Gradient reload is one paired lifecycle: select `--id whimtex-gradient-reload-v2` to execute
Begin → native Trigger → ReloadPoll → End → Cleanup with the same GUID. The two remaining
standalone `whimtex-gradient-reload-begin-v2` / `-end-v2` entries are historical helper mappings,
not independently runnable coverage: generic cleanup destroys Begin's fixture, and selecting
both entries does not insert a real reload. Use the complete paired workflow for coverage.

`comment-editing-v1` checks local draft transitions and reload snapshots, content conflicts
independent of author colors, atomic message edits, exact-link and text queries, feedback
revisions with mask replies, retained row ordering and connector contact geometry around
rounded card corners. It uses an owned in-memory document
and detached UI elements, without windows, input, focus changes or global Undo.

The `comments` profile checks optional TIFF comment storage and canvas geometry in memory,
then exercises the Comment tool in an owned temporary window. `comment-author-v1` uses injected
organization/email providers to check organization priority, email fallback, persistence, retries, manual overrides and the settings
field without changing the Unity account. It also checks deterministic hue, unchanged HSV saturation/value,
custom colors, profile ownership across nickname changes and manual overrides. It isolates and restores
author, profile and color preferences. The UI case checks post/reply authors, retained authorship during
edits, automatic draft/posted colors, manual colors and reset controls. Review all declared sources
and allow `assets,windows,user-state,temp-files` for the whole profile (the file case owns its GUID TIFF fixture). It tests only its own Undo records, restores tool
preferences and focus, and writes UI previews to `Temp/WhimTex/comment-tool-preview.png`,
`comment-list-preview.png` and `comment-list-narrow-preview.png` in the same directory.
The UI case also covers shared Open/Resolved/All filters and full-message search, preserved per-thread drafts,
permanent numbering, reply deletion/Undo, edited timestamps, floating card move/resize/connector geometry,
simultaneous cards with independent drafts/attachments/actions, focus stacking, per-card close/Escape,
outside-click disposal of untouched new drafts while retaining configured drafts and published discussions,
Close All in the list header with filtered cards, retained reply/new/edit drafts, masks, empty slots and manual color,
automatic placement after closing via the card, Escape or Close All while retaining the chosen size,
filter/tool restoration and individual connectors (`Temp/WhimTex/comment-multiple-preview.png`),
the shared comments drawer, colored row stripes, resolved rows,
virtualization, scrolling, short-window layout, attachment editing and drops, read-only posted references,
and asset/layer ping without selection changes. Attachment UI captures use Temp/WhimTex/comment-attachments-preview.png.
The Comment UI case polls every 5 seconds to reduce Pipeline compilation overhead.
Day separators cover same-day messages, a local-midnight boundary, later edits and repeated refreshes without document changes; the card render is saved to `Temp/WhimTex/comment-days-preview.png`.
Ping phase checks pause only the owned window's scheduled animation and advance its production
update with explicit elapsed times. Each phase is checked after UI layout/style updates: scale,
hold, outer border, stacking, fade and cleanup, including a frame delayed beyond the lifetime.
A separate ping uses the live scheduler and must finish automatically. No short wall-clock phase
needs to coincide with a test continuation; production animation timing is unchanged.
Selection-mask coverage includes lossless TIFF/JSON/Undo roundtrips, soft edges and holes,
crop/expand/scale/orientation, malformed inputs and decoded-pixel budgets. Agent cases check
selection/PNG/reference attachments, exact mask export, strict completion, unchanged working
selection and stale-mask guards. UI cases check attach, preview, Use, draft-only replacement,
cancellation and texture cleanup; the rendered card/overlay is saved to `Temp/WhimTex/comment-mask-preview.png`.
Show on Canvas and list double-click checks cover preserved zoom/rotation/drafts, marker highlighting,
off-canvas anchors and keeping the card clear of the marker beside a full-height list.
`comment-workflow-v1` checks combined context exports, independent application coverage, expansion
and feather, exact preservation of source pixels outside coverage, detached review images,
separate-mask/fork guards and serialized recovery conflicts/cancellation/corrupt data.
It also reproduces a completed masked edit followed by a reply with layer, asset, review-mask and
copied-mask attachments: feedbackRevision must survive refresh, Undo/Redo, retry and JSON roundtrip.
Editing the reply's mask or explicitly changing status must still invalidate feedback. Thread-wide
Unity managed-reference tables must not leak excluded agent masks into this revision.
`comment-navigation-v1` covers participant/date/sort controls, invalid ranges, zoom/overlap clustering,
native chooser selection, API query boundaries and temporary link navigation through excluding filters.
It also checks text/author substrings and full case-sensitive link search in the UI and API, surrounding
whitespace, rejected partial/altered/normalized/other-document links, retained filters and unchanged data.
Marker gestures cover closed-card dragging without opening, returning to the drag origin, click jitter,
Undo/Redo and preservation of an already open card and its draft.
Status choices cover capture on the initiating field and press/drag/release through the source window's mouse event path, ordinary
two-click selection, release outside options, Escape and keyboard submit; each selection commits once.
Its render is `Temp/WhimTex/comment-navigation-preview.png`.
`comment-file-v1` creates a GUID-owned TIFF fixture and exercises Headless preview/context/complete,
all attachment kinds, exact mask export, file dry-run and guarded write, reply provenance and feedback
revision after save/reopen, stale request rejection, Headless cancel/commit and persistent link navigation
after asset rename. It removes its own assets/window and restores tool preferences; user files are untouched.
The separately selected `agent-reload-v1` performs one real native script reload, then resumes the
same reservation with retained masks and completes it. It also cancels an interrupted edit lock and verifies
that multiple open cards, their focused discussion, independent drafts, an unposted message edit,
attached mask, empty attachment slot and separate floating layouts survive the real reload.
It requires an idle Editor with no borrowed pending/recoverable operations; all fixture windows,
documents and textures are transient. It never saves user documents. Use the same
`windows,user-state,temp-files` effects; do not run it concurrently with compilation or other tests.

`comment-agent-v1` checks unsaved discussion inspection, context PNGs/crops, guarded replies
and status changes, atomic batch Undo and changed/deleted feedback during reservation/fork/lock
workflows. It also checks attachment aliases/assets, idempotent work/request retries and conflicts,
receipt Undo/Redo, agent progress during generation and completed-work recovery without transient jobs.
Creation checks include required fields, text limits, attachments, returned IDs, dry-run, atomic rejection,
Undo/Redo and receipt replay. Color changes preserve feedback guards while full revisions stay strict.
The comments model case covers every InProgress / AwaitingReview / Resolved transition and TIFF/JSON
roundtrips, invalid combinations and replies preserving status. UI checks cover review badges, the global
badge surviving filters, reading without document changes, status filters and Undo/Redo. The review-state
render is saved to `Temp/WhimTex/comment-review-preview.png`; the tool badge has a transparent clearance.
The status picker is opened through its UI event and a choice is submitted from its panel overlay.
Choices use vector icons with hover names. The initiating field retains pointer capture for a held gesture;
desktop focus loss cancels it. Card/list icons appear in the review render.
Agent checks cover exact status strings, dry-run isolation, invalid/conflicting inputs, feedback revisions
and a result reply with its status in one Undo group.
It owns a temporary window and Drawing texture, writes previews under `Temp/WhimTex/Agent`,
and does not create or change Unity assets. Saved-path and Headless storage use the shared model/API
paths; this case targets the unsaved Assistant workflow.

## Compile and validate entry points

Use the same reviewed selector and explicit project for these separate actions:

```sh
node Tests~/scripts/run-tests.mjs --compile --profile documents --reviewed "<fingerprint>" --project-path "<project-root>"
node Tests~/scripts/run-tests.mjs --check-entries --id psd-writer-v2 --reviewed "<fingerprint-for-this-id>" --project-path "<project-root>"
```

`--compile` uses Unity's `run_script dry_run`: the assembly is not loaded and no assertions
run. Node uses syntax checking. `--check-entries` loads reviewed C# into an ephemeral assembly
and reflects only its own test types: public/static entries, unique method names (private
overloads also matter to Pipeline), and argument counts for every lifecycle phase. It invokes
no scenario body. Reports distinguish `compiled`, `entry-validated`, and executed `passed`.
Entry validation requires a C#-only selector; subsystem profiles containing Node reload
orchestrators must be narrowed with `--id` / `--ids`. Review each chosen selector separately.

## Common API

Cases return one structured result: `status`, nonnegative `checks`, `message`, `failures`;
Node can also include named `cases` and comparison `facts`. Statuses are `running`, `passed`,
`failed`, `skipped`, `cancelled`. Passed results cannot include failures. SKIP/cancellation
never count as an all-green run. Empty cases and Node case lists fail.

- C#: one static `Run` calls `TestContext.Run`; use `True`, `Equal`, `Near`. The body owns
  explicit using/finally cleanup. A cleanup exception prevents a passed verdict.
- Node: register named cases in `TestContext`, use its `assert`, finish once. Cases execute
  serially. stdout contains exactly one `WHIMTEX_TEST_RESULT <JSON>` marker; exit must agree.
- Async C#: explicit `Start`, `Poll`, optional `Cancel`, and `Cleanup`; pass a per-run GUID
  instead of sharing generic state keys. Running is not success. Cancellation must actually
  stop and drain owned work/finally before acknowledgement. UI batches use test-owned
  carriers/BCL bridges; Poll never relies on statics in a freshly compiled assembly.

Pipeline compiles one ephemeral input file. The runner concatenates the selected case and
explicit support sources under project `Temp/WhimTex/test-runs/`, with source line mappings
and hashes in the report. Global imports are deduplicated before types; source line mappings
remain intact. Ordinary cases do not install a production test bridge. Asset tests declare
their imports. Actual reload tests defer one supported
`CompilationPipeline.RequestScriptCompilation()` until after Trigger acknowledgement,
poll Editor status without running C# while compiling, then require the persisted real
before-reload marker and loss of the old AppDomain callback. A CLI `up_to_date` response
or rebuilding the UI alone is never accepted as domain-reload evidence.

All scenarios require the structured protocol, including cleanup. Text PASS/FAIL strings,
bare JSON success and exit codes cannot replace assertion results. Executable sources must
belong to Cases/Framework (except the explicitly declared current PSD writer); path aliases
cannot turn input data or scripts into executable test sources.

## Safety and results

Unity requires explicit `--project-path`; only an idle matching Editor is accepted. No tool
starts another Editor, installs dependencies or compiles via dotnet/MSBuild. A Player build
runs only through the explicitly selected `player-release-workflow-v2` after separate human
authorization. Selecting a profile or acknowledging effects is not build permission.
Read-only Node profiles also work in a standalone repository checkout, e.g. CI.

The runner checks reviewed source fingerprints between scenarios; no archival checks are
part of listing, reviewing or running current tests.
Reports separate transport, API, compile/execute, assertion, protocol, timeout and cleanup
failures. By default the first non-pass stops the profile; remaining scenarios are `notRun`.
Explicit `--keep-going` collects known failures, but still stops after uncertain execution,
cancellation or cleanup. Failed bodies and failed cleanup are recorded separately.
Only that selected set can be reported green. Production hashes cover package `src/`, not
every external project dependency or user action; coordinate Editor use separately.

Runs are serial under `Temp/WhimTex/test-runs/runner.lock`. Ambiguous Unity timeouts retain
the lock: killing the CLI does not stop Editor work. Cancel has a separate wait budget;
even successful cancellation/cleanup does not erase earlier uncertainty. Inspect completion
before removing the exact lock or retrying. The lock does not block other tools or the user.

An inner lifecycle may report `recoveryRequired:true` when its own journal or cleanup is
unresolved. This retains uncertainty and the outer lock even if the result is malformed or
contradictorily says `passed`. The dispatcher does not then replay generic Cancel/Cleanup:
inspect and recover the exact owned lifecycle first. A completed cleanup never hides the
original assertion failure.
If another beforeAssemblyReload subscriber throws, the native reload can finish without our
before-event marker. Verify still fails. Cleanup may release the owned fixture only after the
old AppDomain marker has disappeared and the Editor is idle; it never fabricates a passing marker.

`--allow-effects windows,user-state` acknowledges declared effects; it grants no permission.
Asset mutation/import/deletion still needs user authority. Review receipts include invocation, selected/support sources,
declared dependencies and dispatcher helpers, not a guarantee of sufficient coverage.

Node child-process restrictions (`spawn EPERM`) require the normal execution permission;
do not introduce OS-specific bypasses. Direct framework tests can run without children.

## Documentation CI

Documentation CI runs `node Tests~/scripts/ci-docs.mjs`: the existing eleven read-only Node
checks through independent `ci-docs`, with a programmatic receipt for the checked-in CI profile.
It rejects Unity and effectful metadata; it is not an interactive permission bypass.

Exit codes: 0 selected set passed; 1 run/preflight failed; 2 invalid invocation/catalog/receipt
or lock acquisition. PowerShell automation should forward `$LASTEXITCODE`.

## Optional prerequisites

`image-clipboard` selects only `image-clipboard-write-v1` and
`image-clipboard-native-v1`. The first checks DIBV5 encoding and internal HDR paste
placement without accessing the OS clipboard. The native case checks Windows
PNG/DIBV5 publication, selection alpha, HDR snapshot priority, merged copy and
replacement-image invalidation using owned transient documents and windows.
After source review, use `--allow-effects windows,user-state` for this profile.

Native checks return SKIP before mutation unless every original clipboard format
can be captured safely: at most 64 supported memory formats and 4 MiB total.
Unsupported handles, OLE data and concurrent changes prevent the run. Cleanup
verifies every restored format and byte; a subsequent external clipboard change
is left untouched. If `recoveryRequired` is true, retain the loaded fixture's
in-memory capture and resolve its owned recovery before another native run.

`fault-release-workflow-v2` owns installation, native reload verification, Faults/Deferred
assertions, removal and another verified native reload. Its generated postprocessor can
trigger only within its exact GUID folder. Its explicit `native-fixture` workflow has a
bounded 180-second lifecycle budget; ordinary scenarios remain limited to 60 seconds.
Installing/removing this fixture requires human asset authority. On uncertain completion,
retain the lock and fixture, inspect the exact recorded GUID, and never replay a mutation.

The HLSL grammar Node test uses an already installed TextMate/Oniguruma runtime specified by
`WHIMTEX_VSCODE_APP` (the installation's `resources/app` directory). No dependency is installed
automatically; an unavailable runtime is a non-green prerequisite skip. The optional PSD
reader source accepts an explicit preinstalled reader module and generated fixture path.
Select `--id psd-reader-roundtrip-v2` with `--allow-effects temp-files` and an explicit
matching project. Set `WHIMTEX_PSD_READER` to the installed module's absolute entry path;
the workflow creates its own GUID PSD through the native Editor before decoding it.
Installation remains a separate permissioned operation; the runner never installs a decoder itself.
Player validation remains a separately authorized workflow; never infer build permission.
The workflow targets the current supported Standalone platform without switching project
settings, builds only its owned scene to Temp/WhimTex, executes the built Player and verifies
runtime pixels, packed contents, saved document/meta preservation and native helper removal.

## Reference inputs and diagnostics

`text-outlines` covers original font curves and editable Text operands in Boolean Groups.
`text-outlines-v1` compares nine layouts with the native unhinted raster, including
SmallCaps, horizontal scaling, Frame/Clip/Ellipsis, justification and Auto Size.
`text-boolean-v1` checks all five operations, nested/reflected transforms, pixel scale,
editing, JSON render parity, Target, thumbnails and export. Its PNG stays in
`Temp/WhimTex/text-outlines`. `font-outlines-v1` compares TTF/composite, TTC and CFF
curve bounds with the public native font engine and rejects unsupported sources.
Its OFL fixtures and provenance are in `Fixtures/Fonts`; they are not installed or
imported. Missing installed TTC coverage returns SKIP.
`text-outline-persistence-v1` checks public API dry-run, atomic conversion failure,
layer-shell/FitFrame preservation, TIFF payload/carrier roundtrips in memory and
pure-model Unity serialization snapshots without transient FX references. The snapshot
check is not a live Undo/Redo test or an Editor restart; public EditorJsonUtility
snapshots are not an oracle for transient Unity object references. FX data/identity
are checked through the API and native TIFF cases. These cases leave user documents,
assets and the Undo stack alone.

`text-outline-undo-v1` separately exercises native Undo/Redo through the actual
conversion button, Properties fields and inline text editing. It requires
`--allow-effects windows,user-state`: six owned utility-window fixtures cover
Point, Frame/Clip/Ellipsis and nested Combine/Union/Subtract. Each of 21 edits
gets two Undo/Redo cycles, checking complete layout/curves, fitted transforms,
parent transforms/style, live native FX identity/data and RGBA restoration
(maximum channel error 1e-5). The 2026-10-16 run passed 1858 assertions and cleanup.
It is not a full Editor restart or a manual usability assessment. No user document
or saved asset is edited; only owned Undo records are cleared afterward.

`text-font-atlas` checks large native bitmap atlases against independently loaded
system-font glyphs, including a nonzero face in a TTC collection with distinct glyph
metrics. It prefers Arial and a monospaced/proportional collection when available.
A readable TTF is required, and missing TTC coverage returns SKIP. The result
retains the resolved faces and coverage facts. The case restores the initial public
FontEngine face and releases only owned resources. `text-edge-modes` also rejects
font-face load warnings across all three edge modes and large-font styles.

`--id reference-fixtures` authenticates all 255 registered files, their dimensions/layouts
and reference-reader safety contracts without Unity. `ReviewedOracle` authenticates bytes
again before native use. The reference paths are relative to package Fixtures, not absolute
machine paths. Missing or altered files are errors; no automatic generation or substitution.
Source PNG/live inputs are not algorithm output goldens. Never regenerate pre-change
snapshots with the current renderer to obtain a pass. Diagnostics, compilation, entry
validation and old reports do not prove current regression or visual equivalence.

`color-picker-eyedropper-native-inspection-v2` is an opt-in15-second diagnostic. The public
`InspectNativeSession(runId)` getter is repeatable between serial lifecycle calls; raw Poll
responses retain fresh-assembly observations. Do not inspect in parallel with another Unity
CLI invocation. Joined Cancel/Cleanup closes only this test's picker and releases its GUID.
Fixture/capture success is not a native sampling-duration or image-golden verdict.

Seamless Release `Status` is an explicit SKIP/redirect: actual synchronous Stress outcomes and
timings live in the selected Stress raw receipt after cleanup, not the old shared SessionState.
Historical Capture must never regenerate pre-change references with the current renderer.
Original tests and completed migration evidence remain only in Git history; recovery
references are in the [test map](README.md#история).

## Generated artifacts

`profiler-allocations-v1` checks per-stage main-thread allocation counts and nested self
counts, excludes an owned worker from stage counts while including its bytes in the
Editor-wide total, crosses real Editor frames, and verifies overflow/recovery and frozen
stopped totals. It joins its worker, disposes recorders and restores the stopped user
capture. Allow `user-state`; no assets or user documents are changed.

`profiler-diagnostics-v1` checks texture/native-cache ownership, duplicate release, actual runtime
GC-counter availability, suppression, observed source-property changes and dependent cache misses,
bounded cause explanations, filters and memory/cause snapshot roundtrips. It owns transient objects
and preserves the user's stopped capture/baseline. Allow `user-state`.

`profiler-diagnostics-ui-v1` uses an owned attached window to check unavailable/zero memory values,
cause evidence/limits, benchmark controls and progress, serialization/restore, selection/filter/scroll
preservation and repeated CreateGUI. It restores focus and preserves capture/session tokens.
Allow `windows,user-state`. This is a functional UI test, not a screenshot comparison.

`profiler-gpu-coverage-v1` checks instrumented non-FX boundary placement and on/off rendering parity;
it does not wait for native timestamp delivery. Allow `user-state`. Actual delayed native GPU
delivery for composition, layer generation, transforms and encoded copies is checked by `profiler-fx-v1`.

`profiler-benchmark-statistics-v1` checks deterministic median, interpolated p95, population deviation,
invalid samples and bounds. `profiler-benchmark-v1` additionally performs small real snapshot renders,
checks cold/warm ownership, frozen readable/unreadable textures and pending Drawing pixels, default
null brush references, unchanged source state/capture, cancel/timeout/failure/reload cleanup and
time-dependent FX rejection. Allow `user-state`. It invokes the reload callback, not a real reload;
its small render timings are functional evidence, not performance-comparison measurements.

`profiler-analysis-v1` checks baseline/current identity, immutable snapshots, workload versus mean
cost, null/zero/partial GPU and inclusive/self allocation deltas, integer precision, filters and paging, bounded agent summaries, cache/reason counts
and baseline persistence through the save/restore functions. It uses deterministic synthetic spans,
isolates and restores the user's capture, baseline and SessionState token, and deletes only its own
Temp snapshot. Allow `temp-files,user-state`. This tests the reload path but does not trigger a native
domain reload; it does not benchmark rendering or generate GPU samples.

`profiler-comparison-ui-v1` opens an owned temporary window and checks baseline actions, all eight
comparison metrics, shared filters, operation-filter warnings, 205-stage paging, nullable/partial GPU
rows, inclusive/self allocation units and coverage, recycled tooltips/styles, serialized view settings and repeated CreateGUI scheduling. It restores
the user's current/baseline references, reload tokens and focus. Allow `windows,user-state`.
It is a functional UI check, not a screenshot/golden-layout comparison.

`profiler-table-layout-v1` measures actual UI Toolkit header/realized-row column bounds across
Summary, Comparison and Events, 680/1000-point windows, light/dark styles, with/without vertical
scrollbars and after vertical/horizontal scrolling. It also checks both allocation headers, ascending/
descending numeric sorting, unavailable-last ordering, partial/zero/recycled cells and serialized sort settings.
Comparison delta colors are checked in both themes for all metrics, including recycled rows,
rounded zeros, missing percentages and incomplete measurements; call-count changes stay neutral.
It uses synthetic rows in an owned window across real Editor frames;
the user's capture is never replaced. Allow `windows,user-state`. No screenshot goldens or assets.

`profiler-coverage-v1` checks editor instrumentation with owned transient documents and a hidden window:
per-document change provenance, nested edits, root/filter behavior, coalesced render requests and
capture boundaries, real cache miss/hit/release reasons, selection-mask reuse, brush/composite pixel
parity, JSON roundtrip and the in-memory reload serialization codec. It preserves a stopped user
capture and its reload backup; requires no pending GPU queries. Allow `windows`; no Unity assets
or document files are created. This is not a native reload test or end-to-end file-import/dialog test.

`profiler-fx-v1` uses an isolated capture only during synchronous renders of owned transient
FX child/group/Target/material fixtures; it preserves any stopped user capture. It checks CPU
preparation/submission accounting, distinct FX summary rows, real delayed GPU results over three
batches (including recorder reuse and draining after Stop), pending export/reload handling, exact
off/on pixel parity, UI columns and snapshot roundtrip. It also exercises the automatic UI callback:
warmup/ready status, delayed completion, read throttling, unchanged-capture no-op, preserved selection,
filters/sort/folding/scroll, and scheduler cleanup when rebuilding or disabling the window.
It does not enable the Unity Profiler window or use internal Unity APIs. Allow `temp-files,windows`.
The GPU backend must produce samples when supported; unsupported hardware returns SKIP, not a GPU PASS.
The fixture pumps ordinary Editor frames while waiting; no user document or project asset is changed.
Its JSON results are under `Temp/WhimTex/profiler-fx-<run-id>.json`.

`profiler-reload-v1` uses one real native compilation/domain reload, with the shared GUID-owned
reload protocol. It verifies automatic retention of exact completed events/timings, interruption
of an open root, unchanged capture ID, and automatic UI population. It refuses an existing user
capture and requires `temp-files,windows,user-state`; it creates no project assets.
`profiler-v1` also checks stopped-capture snapshot roundtrips, interrupted scopes, invalid snapshot
rejection and Clear preventing resurrection, without claiming these substitute for a real reload.

`profiler-v1` checks the opt-in capture API on owned transient documents: nested
wall/self accounting, change and layer identities, document filters, cache hits and
invalidation, bounded capacity/deadline, pagination and full JSON export. It compares
rendered pixels with recording off/on and builds an owned unattached profiler UI
tree for control/list checks, including layer-name snapshots, filtered hierarchy/bar scale,
recycled row colors, split-pane structure and tree folding across pages with filtered ancestor paths.
It also opens a temporary profiler window for real summary-header submit events, checks all four
numeric sort keys in both directions, missing timings, stable ties, unchanged bar scale and serialized
sort state, then closes that window and restores focus.
Group checks cover all six classifications, multi-selection/solo/none, pre-pagination filtering,
context-only ancestors, unchanged timings, counts for hidden groups and serialized UI selection.
`profiler-groups-readonly-v1` runs the filter/UI checks against a stopped retained capture of at most
2000 events containing `document.render`, without starting, stopping, clearing or replacing it. It checks
event and metadata identity afterward and owns only temporary windows (`--allow-effects windows`).
Synthetic cross-group hierarchy cases remain in `profiler-v1`.
Allow `temp-files,windows`; exports use unique names
under `Temp/WhimTex`. An existing user capture causes SKIP without modification.
The test does not enable Unity Profiler or claim GPU/worker timing coverage.

`distance-rbf-opt-capture-*` / `distance-rbf-opt-compare-*` are paired, opt-in
session checks for the RBF cold-build optimization. Capture the `small`, `star512`,
`rings512` and `star1024` suites BEFORE modifying the kernel; capture refuses to
overwrite a snapshot. Compare authenticates its SHA256 and checks every raster
and output byte, or reports SKIP if the session snapshot is missing. The small
suite has 30 fields covering both sharp modes, thresholds, channels and tiny/odd
dimensions. Each large suite measures five fresh CPU field constructions with
no retained geometry, excluding raster generation and input/output allocation.
Phase CSVs and source hashes stay in `Temp/WhimTex/rbf-optimization-20261014`.
Timings share Editor/compiler state and are diagnostics, not speed assertions.

`distance-round-contour` is an opt-in performance comparison, not a regression
verdict. It measures seven fresh-resource builds per mode at 512/1024 on a star,
36 rings and native HintedAA text, alternating Round/Contour AB/BA pairs. The
source raster/upload is shared and untimed; no field result or geometry is reused.
The Editor/compiler state and Unity RT pool remain shared. Reports retain the
resolved font, CPU field phase, full Render and synchronous completion/readback.
Use `--allow-effects temp-files --keep-going` after review; successful diagnostic
sample collection returns SKIP. Files are under `Temp/WhimTex/distance-fields/performance`.

`distance-contour` checks the separate Contour AA mode: distances to raw finite
threshold segments, soft diagonal ramps, circles/rings, ambiguous cells, exact
threshold contacts, small islands, degenerate dimensions, settings and native
SDF/Outline render/UI. It does not replace Round AA or AAEDT. The text diagnostic
is `Temp/WhimTex/distance-fields/contour/text-source-round-aaedt-contour.png`:
columns are source, Round AA, AAEDT and Contour; row pairs are Hinted AA,
Antialiased and Pixel, each with identity then fractional layer translation.
These generated comparisons are not goldens or proof of universal superiority.
Use `--allow-effects temp-files,windows,user-state` after reviewing its sources.

`distance-aaedt` checks the additional AAEDT + 8SED mode: bounded independent
coverage/geometry tests, a native comparison with Round AA on the authenticated
fifth star at thresholds 77/128/192, existing six-mode numerical regressions, and
eight-mode settings/render/UI checks. The comparison sheet and CSV go to
`Temp/WhimTex/distance-fields/aaedt`: thresholds left to right, Round AA above,
AAEDT below. The general SDF/Outline sheet is `eight-modes.png`. These outputs are
diagnostics, not accuracy or speed rankings. Select this profile with
`--allow-effects temp-files,windows,user-state` after reviewing its sources.

`distance-merge` is the opt-in contour-merge regression profile. It compares merge
0/1/2 for Sharp/MTSDF: bounded geometry, seven analytic rasters (42 CPU calls), and
18 native renders of the authenticated fifth capture at thresholds 77/128/192.
It also runs the six-mode kernel/boundary, settings roundtrip and render/UI cases.
Contact sheets and delta CSV go to `Temp/WhimTex/distance-fields/merge`; columns are
0/1/2 pixels, top row Sharp, bottom row MTSDF. These are diagnostic comparisons,
not output goldens or evidence that merging restores sharpness. Caller documents
are untouched; the UI test uses an owned transient window. Select this profile
with `--allow-effects temp-files,windows,user-state` after reviewing its sources.

The `distance-fields` profile includes independent raster-angle and five captured-input
checks in addition to the kernel, UI and render cases. `DistanceRasterCornerTests`
checks source hashes and analytic geometry, never newly rendered output goldens.
`DistanceCornerFitTests` still compares fit-window arithmetic with the frozen original;
whole-contour recovery is no longer asserted bit-identical after the raster-quality changes.
The fifth originally failing input is retained in [DistanceRaster](Fixtures/DistanceRaster/README.md)
and participates in the captured suite and `distance-safety-v1`. The three `distance-safety-*`
entries add independent finite-contour bounds, full RGB interpolation before median,
common-angle tips, thin strokes and holes. Their oracle excludes only raw/independent analytic
near-boundary bands, never bands derived from the current output. Each body stays within 30s;
35/106/60 production calls respectively. Raster reconstruction may extend a sampled-off tip,
so a raw-mask-only sign oracle is not valid at that independently known analytic boundary.
Sharp resolves ownership per contour before combining fields; these tests do not demand
unlimited acute miters or treat the Euclidean-nearest island as the sole artistic contributor.
The 15-case profile passed on 2026-10-13, receipt `2026-10-13T08-18-49.604Z-82572.json`.
See F19 for the finite-distance compromise and measured cold costs.

Runner reports, native input bundles and recovery logs stay under project `Temp/WhimTex`.
Do not copy them into `Tests~` or commit expanded inventory snapshots. The package ignores
generated result files. Fixture manifests and provenance are required input data, not reports.
A compact human summary can link to the historical Git snapshot without embedding raw results.

Generated diagnostics must retain their actual samples/artifacts before owned cleanup.
The opt-in `distance-field-performance` profile measures actual SDF/Outline Render
calls on owned antialiased star/ring inputs, bypassing the outer document cache.
Review the profile, then run with its receipt, `--allow-effects temp-files` and
`--keep-going` to collect all diagnostic SKIPs. Raw JSON is retained in
`Temp/WhimTex/distance-fields/performance`; nested phase times overlap. Render time
includes input readback/output submission, not final GPU completion. The separate
completion readback includes full RGBAFloat transfer and is not GPU-only timing.

`distance-field-cold` selects six opt-in diagnostics with zero algorithm warmups:
SDF star 512/1024/2048, Outline star 512/1024 and SDF rings 512. Each sample creates
a new behaviour/material/LUT and rebuilds the field, geometry and scratch buffers;
it does not reuse a persistent result cache. The source fixture, running Editor,
compiler state and Unity's global temporary-RT pool remain shared: this measures
cold resource construction, not a cold process/JIT or first shader compilation.
The same review, `--allow-effects temp-files` and `--keep-going` requirements apply.
Raw reports retain `creationMs`, `renderMs`, separate `completionReadbackMs`,
`firstSampleForMode` and every sample, so compare creation + Render consistently.
Cleanup is outside this construction interval. Diagnostics return SKIP even when
all timing samples were collected; compare the matching production fingerprints
with a separately passed `distance-fields` quality run.

For a paired CPU-only comparison of the first six modes, explicitly select
`distance-classic-opt-capture-{small,star512,rings512,star1024}` **before** editing
production, then the corresponding `distance-classic-opt-compare-*` IDs afterward.
These are individual IDs, not a brace-expanding runner profile. Both need reviewed
sources and `--allow-effects temp-files`. The session snapshots under
`Temp/WhimTex/classic-sdf-optimization-20261015` cannot be overwritten by capture;
compare authenticates their SHA256 and requires identical input and output bytes,
including all four MTSDF channels. Missing snapshots produce SKIP, not PASS.
The small matrix covers 180 fields; each large fixture measures seven fresh builds
per mode in Guarded Sharp. CSVs retain all samples and nested phase timings, and
`.sources` files record production hashes, Editor version and CPU. The interval
includes geometry/field workspace construction and disposal, but excludes source
generation, input/output allocation, GPU transfer and rendering. No persistent
field cache or explicit warmup is used; Editor/compiler state remains shared.
PASS means exact field equivalence and finite/repeatable output, not a speed claim.
Use matching source hashes to identify runs when comparing a restored baseline.

`distance-reconstruction` checks the experimental Corner Fit AA and Spring Simulation
modes independently of the legacy Sharp/MTSDF guards. It includes exact pixel-area
oracles, an AA-capped triangle that must actually recover a corner, 10–90 degree
corners at 16–64 pixels, rotations/subpixel phases, holes, thin bars, tiny islands,
channel selection, binary/ambiguous fallbacks and the authenticated false-ray input.
`distance-spring-contribution-v1` compares 12 independently rasterized CornerFit/Spring
pairs and requires measurable Spring influence in the final field. The existing sign,
supported-side accuracy and remote-extension bounds also apply to these inputs.
The native comparison writes `distance-fields/reconstruction` under project Temp;
its single-render times are diagnostics, not a controlled performance benchmark.
The final native render check covers all ten modes and writes `ten-modes.png`.
Use the normal reviewed receipt and declared effect grants; no borrowed working
document is changed. A passed matrix is not a guarantee of recovering lost geometry.

`distance-preparation` covers retained CornerFit/Spring preparation and distance evaluation.
The native render-cache case compares 512px range/width and miter edits against fresh full
rebuilds, checks phase counts and all rendered channels, and writes `preparation/interaction.csv`
under project `Temp/WhimTex/distance-fields`. Render times exclude the subsequent verification
readback and are interaction diagnostics in the same Editor, not cold-process benchmarks.

`distance-corner-parameters` includes an opt-in comparison with this session's pre-change
native float snapshot. `distance-corner-parameters-capture-v1` is a diagnostic producer:
run it only BEFORE changing the production kernel; it refuses overwrite and returns SKIP.
`distance-corner-parameters-v1` authenticates the frozen SHA256 and checks the 24 CornerFit
fields bitwise. The 24 Spring fields now record historical differences, without asserting
equivalence: Spring deliberately stopped rejecting relaxation against source AA coverage
after that snapshot. It records prepared-kernel timings and differences in project
`Temp/WhimTex/distance-fields/corner-parameters`.
If the session snapshot is unavailable, comparison is SKIP; it must never be rebuilt using
the optimized kernel. Portable analytic/render/cache regressions remain independently runnable.

Successful timing/manual producers can still return SKIP; a saved PNG, CSV or timing array
does not establish historical equivalence or a performance acceptance threshold. Unavailable
process-memory counters must be labelled unavailable, not interpreted as zero memory usage.


<a id="stroke-tile-pool"></a>

### Stroke atlas pool, 2026-10-18

`brush-tile-buffer` compares unchanged full-target stamping with sparse accumulation using
identical generated stamps, every pixel of a 513×517 image, weak alpha, SDR/HDR, masks,
per-stamp blending, pressure, channel locks, erasing, wrapping and partial tile edges. It also
checks concurrent stroke ownership and the global 64 MiB idle-pool bound. Full-assembly oracle
shaders remain frozen/authenticated; a test-only adapter reconstructs their stroke input.
`brush-buffered-compute-v1`, `brush-buffered-raster-v1`, `brush-preview-cache` and the focused
`brush-first-stamp` pass assembly, downstream consumers and dynamic first-stamp correction.
`paint-tile-history-small` passes byte-exact Half/storage Undo, hidden RGB, queued weak strokes,
native history interleaving and TIFF synchronization. SDR/HDR `paint-tile-history-8k-frame[-hdr]`
pass exact Undo/Redo for a full-canvas perimeter, including restored alpha coverage.

`brush-tile-buffer-8192-{81,2048}-normal`, `...-8192-81-hdr` and `...-8192-2048-stamp`
run a 48-input curved path across almost the full canvas, yielding Editor updates. They compare
bounded 32² probes across tile corners and use only 1×1 timing fences, never full 8K readback.
They open no windows, inject no input and touch no user document. The paired baseline keeps a
full-size accumulator and old single-submission incremental preview. Stamp generation/reflection
is included only on the new-path CPU side. GPU values are fenced queue latency, not isolated
hardware timestamps or displayed frame rate.

RTX 5060 / D3D12 / Unity 6000.7.0a6, Linear, paired results:

| 8K workload | Stroke pages | Former accumulator | New / former accumulation wait, median | New / former first accumulation wait |
| --- | ---: | ---: | ---: | ---: |
| 81 px normal | 128 MiB | 512 MiB | 0.66 / 0.23 ms | 1.37 / 15.53 ms |
| 2048 px normal | 448 MiB | 512 MiB | 1.42 / 0.48 ms | 4.34 / 17.35 ms |
| 81 px HDR | 128 MiB | 512 MiB | 0.68 / 0.23 ms | 1.41 / 10.88 ms |
| 2048 px per-stamp Multiply | 448 MiB | 512 MiB | 3.82 / 2.07 ms | 4.99 / 179.86 ms |

These are individual runs, not a claim that every input is faster. A discarded prototype with
one RenderTexture per block took about 2.43 ms median for the 81 px path; atlas pages reduced
that overhead. Warm sparse submissions still cost more than a single full target.

Paired fixtures retain extra reference textures. `...-isolated` cases use production resources
only. Median accumulation waits were 0.63/0.94/0.67 ms for 81 px/2048 px/HDR; median preview waits
were 0.24/0.88/0.28 ms. Their first preview waits were 27.49/22.73/22.76 ms. A paired HDR first
preview reached 196.51 ms; it did not recur in the isolated run, so its cause is not attributed
to sparse accumulation. The isolated first wide-brush accumulation still took 19.01 ms.
Cold allocation variability remains; the Half source and straight preview are still 512 MiB each.

All tested strokes returned their active pages and retained at most 64 MiB idle. Active storage
is bounded by touched source blocks rounded to page capacity, not by the idle limit: a dense
8K stroke can need 512 MiB. Sequential-backdrop scratch is another 256² Half (0.5 MiB). No
source block is discarded based on alpha. These accumulation measurements exclude release and Undo;
see the dense-release diagnostics below for the subsequent history changes.
Local reports: `Temp/WhimTex/brush-tiles` and `Temp/WhimTex/test-runs`.

The older `BrushPipelineBenchmark` full-assembly control includes the sparse-to-full test adapter;
its timings must not be used as an accumulation A/B comparison. Full-target clear/replay controls
are explicitly unsupported for sparse storage; use the paired tile-buffer cases above.

## Dense stroke release and repeated input

`paint-history-codec` checks byte-exact block roundtrips, arbitrary Half bit patterns,
incompressible fallback, repeated runs, and malformed/truncated payload rejection.
`paint-undo-reservation-release` uses an isolated 1 GiB Temp store and twenty 1536px HDR strokes
without idle maintenance. Every writer releases its worst-case reservation; no history boundary
is retired, and all twenty Undo/Redo steps remain exact.

`paint-tile-history-8k-sweep[-hdr]` paints a serpentine 2048px stroke over all 1024 source blocks.
It checks snapshot limits, mask/opacity, HDR and exact Half Undo/Redo probes. Its input is submitted
synchronously: the following one-pixel fence can include queued drawing, so it is not a displayed
frame-rate or pure next-input latency measurement. No full 8K synchronous readback is used.

`paint-history-burst-512-paced` preflights the asynchronous fixture. The 8K `-paced` case makes
three dense strokes across Editor updates; `-saturation` makes six with no explicit history drain
between them. Both use an isolated Temp journal, no windows or OS input, and a one-pixel GPU fence
before release. Snapshot and writer queues stay bounded; final ordered Undo/Redo checks all states.
They require an idle Editor and `temp-files,user-state`; only owned objects/history are removed.
Reports and stage captures are under `Temp/WhimTex/paint-tile-history`.

Burst reports also include frame start/end ticks and per-page worker timestamps, compression,
input gathering, output copying, file writes and checksum times. Worker fields are read only after
their Tasks complete. Worker wall intervals overlap; do not sum them as UI latency. Restrict profile
spans to `brush.history.commit` when attributing release pauses, excluding later Undo/Redo.
Idle Editor cadence and Pipeline polling can lengthen the background tail; it is not disk latency.
The current writer allowance scales up to 256 MiB on larger CPUs; GPU staging and the two-page
readback limit remain unchanged. One completed FIFO head can additionally overlap the next read;
burst reports assert that bound and record `reading` / `cpuHeads`. Vertical transfer strips make
full tiles contiguous for direct codec input; partial blocks retain the row-gathering path.
`paint-history-native-pages` checks raw copy sentinels, bounds rejection and exact CPU/before/after
planes at both byte depths with Burst enabled and disabled. The queued, subtile, retention and
boundary cases cover overlapping revisions, soft/zero masks, tiny alpha, hidden RGB and parameter Undo.
A four-page readback control did not reduce release pauses on
the tested 8K series and was discarded. These detached tests do not establish interactive FPS.

Individual RTX 5060 / D3D12 / Unity 6000.7.0a6 observations, 2026-10-18:

- The original user release took 6849 ms, including 5986 ms waiting for Deflate writers.
  Portable Burst block packing reduced a subsequent similar user release to 1183 ms; those are
  two user strokes, not identical benchmark inputs. The new format trades some compression ratio
  for throughput and keeps the existing disk quota.
- A 1536 MiB shared snapshot allowance lets one standard dense 8K release return without CPU
  extraction. Repeated strokes can still saturate it: raising the bounded writer queue from
  64 to 128 MiB on this 32-thread CPU reduced the six-stroke release sequence from
  40/1462/2651/2855/2803/2824 ms to 36/863/1311/1387/1385/1254 ms. Peak owned snapshots were
  1520 MiB in both runs; queued writer payload peaked at 48/120 MiB. Both completed exact Undo/Redo.
- The rapid-series test exposed delayed disk-reservation accounting: earlier fifth/sixth releases
  took about 71 seconds while unnecessary synchronous retirement ran. Successful page writers now
  finalize their stroke reservation immediately; the quota is retried after draining before retirement.
  The final six-stroke test completed without those minute-long stalls.
- Background requests are submitted and updated without requiring a canvas repaint. A new snapshot
  does not remove transfer/encoding work: the final saturation run still had about 7 seconds of
  background tail while the Editor was idle. Actual quota exhaustion, saturation, Undo and save can
  still wait. These diagnostics do not establish displayed FPS or other-device performance.

The final dense HDR case also passed: 1536 MiB of snapshots, zero capacity waits, 55.6 ms for the
synchronous submission/commit call, 1582 ms for an explicitly forced drain, and exact Undo/Redo.
Its subsequent 141 ms one-pixel fence includes queued GPU work. The final small history and retention
regressions passed, covering weak alpha, hidden RGB, mask, HDR, TIFF and actual history pruning.

## Undo block-size comparison

`paint-undo-block-size-correctness` compares fresh 64/128/256px histories against the 256px
capture control on 518px SDR/HDR fixtures. It verifies every stored and Half byte through
three Undo/Redo revisions, low flow, eraser, fractional/zero selection, hidden RGB, partial
edge blocks, empty payloads and Half reconstruction. Each fixture has one fixed layout;
old in-memory/disk blocks are neither converted nor mixed into the experiment.

`paint-undo-block-512-64-skip-thin` preflights the asynchronous benchmark. The eight opt-in
`paint-undo-block-8192-{256-all,256-skip,128-skip,64-skip}-{thin,wide}` cases compare two
32px curved strokes or two 2048px serpentine strokes over most of a detached 8K canvas.
The queue drains between strokes: these are not saturation or interactive FPS tests.
Run serially with `temp-files,user-state`; no windows, OS input or user documents are used.
GPU paint tiles stay 256px, transfer pages stay at most 1024px, and `paintSurface` stays Half.
Only owned diagnostic layers select smaller history blocks; the UI default stays 256px.

The `skip` cases omit a block only when both its Half before/after bytes and its straight
stored before/after bytes match. Portable Burst compares raw words, retaining hidden RGB,
signed zero and Half bit patterns. When Burst is enabled the test asserts it actually ran;
a managed fallback cannot silently count as a Burst measurement. No alpha-only shortcut is used.

Reports under `Temp/WhimTex/undo-block-size` separate release submission, background tail,
comparison, extraction/CPU patching, worker compression/write and Undo/Redo. Compression
includes stream writes; sums of concurrent worker times are not elapsed drain time. Tail
depends on Editor update cadence as well as work. Raw history volume is cumulative data,
not resident RAM: writer-queue peaks, staging and GPU readback bytes are separate metrics.
The 8K checks use whole CPU-storage hashes and bounded Half probes; full byte-for-byte Half
coverage belongs to the small regression. No full 8K synchronous GPU readback is performed.

Final `burst-words-v2` measurements on 2026-10-18, Unity 6000.7.0a6 / RTX 5060 / D3D12,
two strokes per row (CPU times are per-stroke means):

| Brush / history | Raw MiB | Compare ms | Extract/patch ms | Writer queue peak MiB |
| --- | ---: | ---: | ---: | ---: |
| Thin / 256 control | 451.5 | 0 | 111.2 | 72 |
| Thin / 256 skip | 441.0 | 35.2 | 90.7 | 70.5 |
| Thin / 128 skip | 238.5 | 80.2 | 82.5 | 28.5 |
| Thin / 64 skip | 141.2 | 106.2 | 153.9 | 15.7 |
| Wide / 256 control | 1536 | 0 | 397.5 | 120 |
| Wide / 128 skip | 1536 | 4.9 | 1371.0 | 72 |
| Wide / 64 skip | 1536 | 13.4 | 2622.6 | 72 |

All eight cases, the small exactness regression and the 512px preflight passed; whole stored
hashes also matched between all layouts for each path. The initial `burst-words-v1` diagnostic
with a non-blittable instrumentation field fell back to managed execution; its timings are
excluded. The final guard rejects that failure. Earlier byte-span prototypes are excluded too.

The smaller layouts reduce thin-stroke payload and queued RAM, but barely change compressed
files (first stroke 16.1–16.9 MiB). GPU staging/readback remains 380 MiB thin / 1280 MiB wide.
Wide strokes keep all blocks and gain no payload reduction; splitting the existing managed
payload arrays greatly increases extraction cost. Small-block wide Undo/Redo also remained
slower (about 3.2 s for 128 and 3.6 s for 64 versus 3.0 s control on this run). Therefore the
experiment does not justify changing the normal 256px default yet. Shared page-backed payloads
and batched restoration are candidates before adopting a smaller layout. CPU comparisons could
instead move to GPU change tracking, but that is not implemented by this test.

## Native history pages

The subsequent native-page change retains 256px production blocks, Half source/preview,
compute assembly, Task workers and the existing memory limits. Completed readback planes
move to the writer; only the stored before-image is copied before FIFO CPU patching.
There are no managed payload arrays per captured block. Atlas rows still gather once into
reusable native codec scratch; compressed output still copies to a reusable file-write buffer.
The native idle pool is capped at 64 MiB; pending writers remain capped at 64–128 MiB and
charge resident planes including padding. Workspaces are exclusive and reused, with at most
four idle codecs (~6.3 MiB). Small-block omission now reduces file payload, not native page residency.

`paint-history-native-pages` checks reuse without reallocation, zero active bytes after
completion, bounded idle storage, an injected owned-file failure and exact HDR Undo/Redo
from retained native planes. Explicit deletion releases that retained payload exactly once.
`paint-history-native-no-burst` runs exact SDR/HDR raw-page recovery with the Burst option
temporarily disabled and restored. `paint-history-codec` checks native contiguous/strided
input, partial rows, raw fallback, malformed data and separate/reused workspace leases.

The existing small history, queued history, raw history, subtile/mask exactness and retention
regressions passed. `paint-history-burst-8192-saturation` and its `-hdr` variant perform six
full-canvas strokes without draining between strokes, followed by ordered Undo/Redo.
HDR uses nine Half probes across the canvas; these 8K probes are not a full GPU-byte comparison.
Full Half/storage comparisons run separately on smaller fixtures. The native reload pair
verifies a real domain reload, zero active/idle native planes after shutdown drain, and exact
restored Half/storage and Undo/Redo. An Editor-process restart was not performed.

Local comparison on 2026-10-18, Unity 6000.7.0a6 / RTX 5060 / D3D12 (two strokes per path):

| Measurement | Before | Native pages |
| --- | ---: | ---: |
| Thin 8K CPU extraction/patch | 98–110 ms | 39 ms |
| Wide 8K CPU extraction/patch | 376–377 ms | 132–133 ms |
| Wide single release | 25–42 ms | 19–20 ms |
| Saturated SDR releases 2–6 | 879–1517 ms | 532–969 ms |
| Managed allocations during two wide strokes, all Editor threads | 134.1 MiB | 23.2 MiB |

Whole stored CPU hashes matched the pre-change capture for both paths and both revisions.
GPU staging/readback byte counts and compressed-file sizes were unchanged. Idle background
tails fell from 2.0–2.1 s / 7.2–7.3 s to 0.25–0.29 s / 0.92–1.28 s for thin/wide paths, but
these include Editor scheduling; the baseline was unusually slow relative to earlier runs.
Do not interpret those ratios as an isolated codec speedup or presented frame rate.

The six-stroke HDR run still paused for 1.05–1.59 s at saturated releases. Active native-page
samples peaked at 160 MiB for SDR and 176 MiB for HDR; idle buffers stayed within 64 MiB.
Managed heap samples fell, while Unity-native allocation samples increased as ownership moved
to native pages. This does not establish a reduction of total process RAM. The direct per-thread
GC counter returned zero on this Editor; allocation figures above instead use the available
all-Editor profiler counter. Background worker sums still show compression dominating file
Write calls; sums from concurrent Tasks must not be added to UI latency. Reports and raw paths:
project `Temp/WhimTex/page-buffer-comparison/report.md` and `cases.json`.

### Per-layer / per-FX viewport checks (2026-10-19)

`canvas-viewport-render-v1` now includes color FX with canvas UV/input dimensions, spatial
helper reads, mixed FX order, group/clipping/processor input, cache retention across frames
and pan, and generated-wrapper restoration without applying pending source. Active brush
comparisons include a color FX, masks, low alpha, signed HDR, blending and erasure.
572 assertions passed. `hlsl-only-fx-v1` passed 73 assertions covering group/Target,
thumbnail/export and document round trips. These are detached fixtures, not user documents.

`canvas-viewport-fx-8k` runs four automatic brush curves: 81/2048 px, fit/native view,
with HSV (Hue 35) on Drawing and separate 64px Text. All four passed on D3D12.
Native output was 1216×960, fit output 512²; brush caches were 17.81/4 MiB ARGBFloat.
The Half paint surface remains 8192² (512 MiB logical payload), and source/atlas/Undo
memory is separate. CPU paint medians were 0.26–0.51 ms; canvas submission 1.68–1.80 ms
(p95 2.21–2.74 ms). Native no-FX, single-layer controls were 1.12–1.16 ms canvas submission:
the extra FX and text have a measurable cost, while ordinary stamp submission remains similar.
The initial regional implementation unnecessarily serialized/cached the changing Drawing
layer (5.53–6.26 ms canvas medians); bypassing this cache removed that overhead.
HSV GPU intervals were about 0.09 ms at native view and 0.025–0.027 ms at fit view.
These are stage timings, not presented FPS; graphics-memory figures are texture payloads,
not physical VRAM or proof that every spatial effect has bounded native-zoom cost.

`freeform-figure-v1` checks Shape/Vector Freeform fill and stroke CPU/GPU agreement, HDR/alpha,
coverage reuse, Undo, TIFF document blocks/JSON, grouped/Target/clipping consumers and native 8K viewport regions.
`freeform-gradient-canvas-v1` also exercises the shared figure point inspector and transformed fill/stroke gestures.

### Profiler window load and lifecycle (2026-10-20)

The opt-in `profiler-load` profile runs `profiler-load-lifecycle` and `profiler-load-long`.
Both require an idle graphical Editor and a stopped capture; the previous capture is restored.
The lifecycle case creates an unshown owned window and verifies deferred/synchronous read parity,
filter/clear/replacement/close cancellation and late GPU revision refresh. The long diagnostic
opens one owned profiler window, never sends mouse/keyboard input, and runs three 60-second
brush/render workloads (512²): recording off, recording only, and recording with scheduled UI
updates. Dense short spans stress the event history without requiring an expensive GPU workload.
It then checks event/time limits, pending-worker completion and three clear/restart cycles.
Its declared effects are `temp-files,user-state,windows`; timeout is 300 seconds. Cancellation
awaits owned workers, cancels the owned stroke, releases resources, closes the window and restores
capture/focus. Reports stay in project `Temp/WhimTex/profiler-load` and `test-runs`.

The separate `profiler-load-before` / `profiler-load-after` diagnostics measure retained captures
with 32,768 and 262,144 deterministic events, four filter/tree queries, and three timed reads.
The after run requires authentic pre-change JSON results in `Temp/WhimTex/profiler-load`;
it is deliberately excluded from the reusable profile. Never regenerate these references with
the changed code to establish before/after parity. The recorded baseline here was captured against
`35f33b06fe25db0ed9d285a4820ed51b1a8a12ec`. The current `profiler-load-lifecycle` provides an
independent reusable correctness test without those retained files.

| Measurement | 32,768 events | 262,144 events |
| --- | ---: | ---: |
| Full UI data read before | 328.16 ms | 2441.68 ms |
| Full UI data read after | 45.94 ms | 303.67 ms |
| Maximum automatic read slice | 13.63 ms | 12.93 ms |
| Gen0 collections across three full UI reads, before → after | 1 → 0 | 13 → 1 |

Those UI data reads use an unshown window and do not include on-screen layout/raster. The
real-window minute measured a maximum scheduled callback of 27.39 ms. Median owned brush/render
batch time was 1.315 / 2.005 / 1.945 ms for off / record / record+window; p95 was
1.987 / 2.635 / 2.713 ms. These timings include the same reflection harness and short synthetic
spans, not physical input-to-present or 8K drawing speed. Editor update gaps include throttling
and task scheduling and must not be treated as presented frame times.

Managed heap samples fluctuate with GC (about 168–561 MiB across the entire Editor); they do not
establish whole-process RAM use or prove absence of long-term leaks. Event capacity and pending
worker limits were checked separately. The attempted full 262K JSON reload snapshot exceeded
the existing 256 MiB reader limit (278,911,734 bytes); max-size reload is not claimed as passing.
Small current-format worker/latency snapshot roundtrip still passes `profiler-followup`.


### Gradient CPU contract update (F30)

The existing core, contract, defaults, midpoint and window cases use ColorMode and
Interpolation separately. Their assertions and numeric tolerances remain in place;
midpoint/tangent assertions target Balanced, not Adaptive's different midpoint semantics.
No new cases were added and this update is not a test-run result.
`whim-tex-gradient-rounded-v2` and `whim-tex-gradient-rounded-capture-v2` are retired
from profiles: the former domain remap no longer exists. Explicit calls return **skipped**,
never PASS. Frozen fixtures and previously captured output were not regenerated.
Document payload/JSON are v3, gradient clipboard is v2, and binary brush presets are v2.
Older-format fixtures require an explicit unsupported-format expectation, not reinterpretation.


## Hue & Saturation: Unify Hue

`selective-hsv` checks four ordinary 0…100 sliders with zero defaults, circular hue convergence,
HSV saturation/value and HDR retention, exact alpha, feather/gate strength, overlap normalization,
Master interaction, unchanged selection masks, parameter export/JSON storage and composite,
group, Target, clipping, thumbnail and PSD pixel-source rendering. It creates only owned transient
objects and small float render targets. The shader must compile without warnings.

`selective-hsv-unify-zero` is an optional diagnostic with an external pre-edit source requirement:
`Temp/WhimTex/unify-hue/HueSaturation.before.hlsl`, authenticated by SHA-256 in the case. It compares
zero Unify Hue against that source across 90 combinations of correction, opacity and output,
including HDR and hidden RGB (RGB tolerance 2e-6 absolute/relative; alpha exact). Do not regenerate
this source from the changed implementation. It is not part of the regular regression profile.

Both passed in Unity 6000.7.0a6 on 2026-11-05. Reports remain in project `Temp/WhimTex/test-runs`.

The `caustics-dispersion` profile also checks inline/parameter Spectrum gradients, White Balance,
black palettes, resource-edit invalidation, JSON state and HLSL/SVM parity for custom colors.

## Bilateral Quality

On 2026-11-17, `shader-bilateral` passed in Unity 6000.7.0a6: 24 GPU cases,
integration and seven-field UI verification (279304 checks). Standard/High retain
signed HDR and independent RGBA, Source/Custom guide widths and connected controls.
Independent CPU error <=2.88e-6; HLSL/SVM after explicit Buffer difference=0.
Native Bilateral remains HLSL. JSON, fingerprint invalidation, mode independence,
composition/groups, hidden Layer input, clipping, thumbnails/export and caller
render state passed without shader diagnostics. Trial/after/timing diagnostics
also passed; see [study](Cases/FX/ShaderGraphBilateralStudy.md) for limitations and
small measured speed gains. Receipts: project `Temp/WhimTex/test-runs/bilateral-*.json`.


## Regional Blur Brush

`blur-regions` compares regional Blur with authenticated pre-change full-frame shaders:
repeated segments, soft selection, channel/alpha protection, hidden RGB, native source
resolution, odd sizes, transformed layers and external input, including repeat seams
and the native-grid exception for non-power-of-two repeated frames. It also checks native
Undo/Redo, cancellation, invalid-segment rollback and caller render state.
`blur-regions-8k` repeats the exact Half comparisons at 8192² with 2048/4096 px brushes,
inside and outside the Transform frame. These are expensive owned-fixture tests;
coordinate the Editor/GPU slot and run cases separately when diagnosing a timeout.

The test writes its last phase and cleanup outcome to project
`Temp/WhimTex/test-runs/blur-<side>-<diameter>-<inside|outside>-progress.json`.
A runner timeout remains a timeout; inspect this journal and Editor readiness before
releasing its exact runner lock or retrying. A successful test ends with
`stage:finished`, `cleanupComplete:true` and `status:passed`.
See [implementation, measurements and limits](Cases/Painting/BlurRegionStudy.md).


## Forward record preservation

Review and run `--profile storage-preservation` sequentially against the explicitly
selected Editor with `--allow-effects temp-files,user-state,assets`. Its three focused
scenarios use in-memory documents and a GUID-owned Assets folder removed in `finally`.
No open user document is edited. They also exercise the strict diagnostic reader,
which continues to reject unknown fields rather than generating lossy diagnostic JSON.

## Embedded JSON fields

`streaming-json-fields` runs the three explicit `ReadWriter.JsonField` groups and
all eight existing streaming groups. `streaming-json-fields-focused` runs only the
new groups. All eleven passed in Test6.6 (1,983 assertions; 145 new), using managed
in-memory records and fragmented non-seekable input; no user assets or documents.
Receipts: `Temp/WhimTex/test-runs/json-fields-1.json` and `json-fields-final.json`.
The focused rerun adds two negative/recovery assertions; runtime code did not change
between the runs (the module README did). Checks include exact parity with the
ordinary String wire kind, actual JSON payload inspection, prefix/suffix fields,
class/struct/null/array values, nested polymorphism, completion migrations,
new-old-new unknown preservation, shared limits and serializer recovery.
This is an explicit field API; document owners still require typed contracts.

## Attribute storage

`streaming-attributes` runs three attribute scenarios and the eleven existing
streaming scenarios. All fourteen passed in Test6.6 on 2026-11-30: 2,069 assertions,
including 86 new checks. Receipt: `Temp/WhimTex/test-runs/attributes-1.json`.
Coverage includes handwritten binary/JSON equality, private inherited fields,
declaration-order independence, sparse IDs, enum bits, struct writes by reference,
typed lists/jagged arrays, embedded JSON, explicit factories, minimum versions,
migrations, compatible unknown fields/subtypes, concurrency across independent
sessions, malformed metadata/input, limits and a 65,537-element list. All inputs
are managed in-memory records; no assets, windows or user documents are changed.

The separate `streaming-attributes-performance` diagnostic passed four assertions
in `attributes-performance-2.json`: calibrated allocation counters, byte parity
and equal warm allocations. The earlier `attributes-performance-1.json` used
`GC.GetAllocatedBytesForCurrentThread`, which returned constant zero in this Mono
runtime; its allocation numbers are invalid and superseded. The corrected test
calibrates public `GC.Alloc` event and `GC Allocated In Frame` byte counters with
two known allocations. Byte deltas are Editor-wide within a synchronous main-thread
interval, so the one-shot preparation total is approximate; event capacity/frame
boundaries are checked. Runtime source code did not change between the diagnostic
runs; only test instrumentation did.

For a fresh three-field type in the loaded module: preparation 1.8041 ms / 29,263 B,
then first write 0.0622 ms / 0 B. Warm averages over 10,000 operations: automatic vs
manual writes 0.0014 vs 0.0013 ms (both 0 B/op), reads 0.0017 vs 0.0016 ms (both
40 B/op for a new record instance). This is neither a domain-cold measurement nor
a full-document benchmark. Attribute contracts compile expressions once per CLR
type; no AOT/IL2CPP validation or source generation is claimed.
# StreamingStorage API cleanup — 2026-12-03

Manual FieldKey/RecordLayout tables, RecordSchema constructors, the legacy adapter
constructor/CanWrite and ActiveStreams are no longer public. The test-only
StorageContractTestAccess helper calls our internal constructors so malformed
schema checks and independent wire oracles still exercise the actual validation.
Common test IO helpers are shared; production has no new reflection path.

Unity: `storage-api-2.json` passed 48 scenarios / 70,504 assertions;
`storage-api-documents-3.json` passed 4 scenarios / 84 assertions, including
document reopening, copy, Undo/Redo and retained unknown fields/resources.
Runner contracts passed 3,475 assertions. Reports are under
`Temp/WhimTex/test-runs/` in the test project.

Physical C# lines, including comments and blank lines: module 4,814 → 4,800;
affected tests (including the new helper) 5,373 → 5,385; net −2.
No assertions or production exception checks were removed. Further removal of
internal layouts would affect prepared lookup, version selection and unknown-field
handling; removing the independent oracles would reduce validation coverage.
