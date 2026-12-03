# Native storage and boxing audit — 2026-12-03

Unity 6000.7.0a6, Editor Mono, Release optimization. Public API, WTRW 2,
migrations, unknown fields, validation and native rollback are unchanged.
This report supersedes the earlier experiment with typed ownership slots.

## Accepted changes

- Native numeric handlers are selected once per nonempty container, using the
  existing numeric transfer method. Custom handlers and overrides remain checked.
- Nullable adapter and dictionary-key checks call `Equals(null)` directly.
  Ordinary structs skip that call; references retain an identity null check.
  There is no reflected method binding, nullable delegate or additional cache.
- Native ownership retains its existing `List<IDisposable>` and one boxing
  allocation per container. The pool was removed because its first read was worse.
  Adapter snapshots also retain their original object dispatch.

The optimization changes three runtime files, without new runtime types or
helpers. An ordinary-key allocation regression in an intermediate null check was
caught and fixed; the regression test now covers both nullable and ordinary keys.

## Allocations

Reusable sessions, preallocated streams, 100 operations, counters collected
separately from warm timing. Values below are per operation.

| Case | Before bytes / events | After bytes / events |
|---|---:|---:|
| NativeArray<int> read, 0 or 4096 items | 64 / 1 | 64 / 1 |
| NativeList<float> read, 0 or 4096 items | 48 / 1 | 48 / 1 |
| Native writes; ordinary struct adapter IO | 0 / 0 | 0 / 0 |
| Nullable struct root adapter read or write | 24 / 1 | 0 / 0 |
| Dictionary<int,int>, 64 entries, read | 1564 / 3 | 1564 / 3 |
| Dictionary<int?,int>, 64 entries, read | 4408 / 131 | 3128 / 67 |
| Struct adapter item retaining unknown data, write | 18566 / 16 | 18566 / 16 |
| Same retained item, read | 19319 / 27 | 19319 / 27 |

The nullable dictionary still boxes inside Mono's `Dictionary.TryAdd`; the
serializer removes its own additional check allocation. Native memory allocation
and caller disposal remain. `GC.Alloc` counts events; its Value is duration, not
bytes. Bytes use the editor-wide `GC Allocated In Frame` live counter. Counters
were calibrated and checked for overflow and frame reset.

## Timing and limits

Before/after source copies were compiled by Unity's public AssemblyBuilder in
Release and loaded from bytes. Their binary output signatures matched. Five
paired rounds alternate order, with 512 operations per 4096-item native case.
Median times, microseconds per operation:

| Case | Before | After |
|---|---:|---:|
| NativeArray<int> write | 349.416 | 293.111 |
| NativeArray<int> read | 453.058 | 335.776 |
| NativeList<float> write | 356.180 | 289.236 |
| NativeList<float> read | 357.840 | 340.691 |

Editor timings varied substantially, including unchanged control paths. A separate
17-pair nullable-only check measured median within-pair changes of -4.6% for root
write, -0.1% for root read, and -1.2% for nullable dictionary read. Ordinary dictionary
read was -0.7%. These small changes do not establish a CPU speedup. For example,
the separate medians for nullable root write were 1.940 and 2.242 us, despite most
individual pairs favoring the new code. No consistent slowdown was established,
but this noisy Editor run cannot guarantee identical timing on every call.

Four fresh-assembly pairs, alternating order, measured a first-use root containing
16 native array items and 16 native list items, without serializer warmup.
GC.Alloc was enabled for this cold probe; common Editor/BCL state was already warm.

| Stage | Before median ms | After median ms | Before bytes/events | After bytes/events |
|---|---:|---:|---:|---:|
| Preparation | 11.198 | 10.827 | 33135 / 607 | 33135 / 607 |
| Session | 0.514 | 0.464 | 18353 / 17 | 18353 / 17 |
| First write | 6.699 | 5.409 | 4786 / 68 | 4282 / 64 |
| First read | 2.096 | 1.673 | 1562 / 25 | 1562 / 25 |

The rejected pool's extra first-read metadata is gone. These small samples do not
prove an end-to-end document or first-Editor-launch speedup.

## Remaining boundaries

Runtime polymorphism, enabled observer snapshots and retained adapter snapshots
still cross object/interface boundaries. Attribute accessor preparation uses its
existing reflection/Expression path; enum registration inspects reflected constants.
The JSON parser and failure-only diagnostic data retain boxed values. These paths
were not replaced with new dispatch machinery merely to remove an IL box opcode.

## Verification

- `streaming-layouts`: **48 scenarios / 70,499 assertions**, all passed.
- `streaming-native-focused`: ownership, rollback, overrides, unknown fields,
  nullable validation and ordinary-key allocation limits; included in the full run.
- `streaming-native-performance`: reusable diagnostic entry for native timings,
  allocation counters and first-use measurements.
- Full report: `Temp/WhimTex/test-runs/storage-direct-checks-final.json`.
- Local paired evidence: `Temp/WhimTex/NativeStorage/paired-inputs-accepted.json`,
  `accepted-focused-times.csv`, `accepted-focused-allocations.csv`,
  `targeted-times.csv`, `targeted-allocations.csv`, `paired-cold.csv`;
  helpers `PairedProbe.cs`, `PairedFocused.cs`, `PairedTargeted.cs`, `PairedCold.cs`.

Deferred reliability item: aggregate read budgets across the entire document
(total records/elements), beyond the existing per-value limits.
