# Full-assembly brush reference

These shaders were captured on 2026-10-17 immediately before dirty-region optimization,
after the unified immutable paintSurface plus stroke-buffer path was implemented.
`provenance.json` authenticates LF-normalized contents; do not regenerate these files
from the optimized implementation. `Reference.cs` compiles transient shaders through
the public ShaderUtil API, with no assets or Unity-internal reflection.

`brush-buffered-compute-v1` and `brush-buffered-raster-v1` compare the live
tiles and committed pixels against this reference. The tests cover transformed and
wrapped selections, off-center stamps and partial tiles on a 2053 × 1157 source.
The large case exercises both tiled commit backends. All test fixtures are detached.

The retired region benchmark compared this full-image assembly and full-size
commit scratch with bounded assembly. Both paths shared a stamp renderer with
compact stamp-backdrop copies. See [current brush diagnostics](../../../RUNNING_TESTS.md#brush-performance-diagnostics).
The older conditional-buffer comparison is documented in
[BrushBaseline](../BrushBaseline/README.md).

Each historical isolated run executed one path in a synchronous Editor call with
two warmup strokes, nine timed strokes and one phase diagnostic. Path 1 was full
assembly and path 2 was bounded assembly. Paired runs alternated both paths.

Every stroke includes 16 preview updates and a completion read from a dedicated 1 × 1
render target. No 8K/full-source ReadPixels is used. Timings are main-thread wall latency
with GPU completion, not isolated GPU timestamps, UI frame pacing or pointer latency.
Memory fields describe owned texture estimates and logical scratch lifetimes; driver
allocation totals do not establish physical VRAM residency or eviction.

Earlier paced diagnostics were retired after Editor responsiveness/cleanup timeouts.
Their recovered ownership does not turn partial runs into passes or establish the cause
of the delay. Keep their raw reports separately from synchronous captures. Review the
current catalog and sources before every run; generated reports belong only in project
`Temp/WhimTex`.
