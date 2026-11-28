# Streaming storage verification and measurements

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
