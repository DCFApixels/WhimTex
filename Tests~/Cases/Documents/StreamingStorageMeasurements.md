# Streaming storage verification and measurements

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
