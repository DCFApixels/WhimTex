# Streaming storage verification and measurements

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
