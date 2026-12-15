// Independent read-only source/scalar replacement. Does not execute Unity, C#, or GPU code.
import { readFileSync } from 'node:fs';
import { TestContext, finish } from '../../Framework/test-api.mjs';

const context = new TestContext('DrawingReload: source/scalar contracts');
const assert = context.assert;

context.case('DrawingReload original assertions and branches', async () => {
    const read = path => readFileSync(new URL('../../../src/' + path, import.meta.url), 'utf8');
    const drawing = read('Layers/DrawingLayerBehaviour.cs');
    const activeDocument = read('WhimTexDocument.cs');
    function body(source, signature) {
        const at = source.indexOf(signature);
        assert.ok(at >= 0, signature);
        const start = source.indexOf('{', at);
        let depth = 1, end = start + 1;
        while (depth) {
            if (source[end] === '{') depth++;
            if (source[end] === '}') depth--;
            end++;
            assert.ok(end <= source.length);
        }
        return source.slice(start + 1, end - 1);
    }
    const disable = body(activeDocument, 'private void OnDisable()');
    const destroy = body(activeDocument, 'private void OnDestroy()');
    assert.ok(disable.includes('ReleaseLayerResources(layers, preserveDrawingPixels: true)'));
    assert.ok(destroy.includes('ReleaseLayerResources(layers)'));
    const visit = body(activeDocument, 'private static void ReleaseLayerResources(');
    assert.match(visit, /if \(layer == null\)\s+continue;[\s\S]*preserveDrawingPixels && layer\.Behaviour is DrawingLayerBehaviour drawing/);
    assert.ok(visit.includes('drawing.ReleasePaintResources()'));
    assert.ok(visit.includes('ReleaseLayerResources(group.layers, preserveDrawingPixels)'));
    assert.ok(activeDocument.includes('bool preserveDrawingPixels = false'), 'Merge/deletion retain destructive cleanup by default');
    assert.ok(body(drawing, 'internal void PaintSegment(').includes('SubmitPaintSegment('));
    const paint = body(drawing, 'private void SubmitPaintSegment(');
    const draw = body(drawing, 'private void DrawBrushStamps(');
    assert.ok(paint.includes('DrawBrushStamps('));
    assert.ok(draw.indexOf('paintSurfaceDirty = true') >= 0 && draw.indexOf('paintSurfaceDirty = true') < draw.indexOf('PaintBrushRenderer.Draw('));
    assert.ok(drawing.includes('[NonSerialized] private bool paintSurfaceDirty;'));
    assert.ok(!paint.includes('SyncSurfaceToTexture()'), 'Painting does not gain extra readbacks');
    const sync = body(drawing, 'internal void SyncSurfaceToTexture()');
    assert.ok(sync.indexOf('paintSurfaceDirty = false') > sync.indexOf('pixels.Apply(false, false)'));
    const pending = body(drawing, 'internal void SyncPendingSurfaceToTexture()');
    const tiled = body(pending, 'if (HasTiledSource)');
    assert.match(tiled, /CommitTiledStroke\(\);[\s\S]*PaintTileTransfer\.DrainFor\(pixels\);\s*return;/);
    const dense = pending.slice(pending.indexOf(tiled) + tiled.length + 1);
    const syncPending = new Function('state', `with (state) { ${dense} }`);
    for (const dirty of [false, true]) for (const pixels of [null, {}]) {
        const calls = [];
        syncPending({ paintSurfaceDirty: dirty, pixels, EnsureDeferredTexture() { calls.push('init'); },
            PaintTileTransfer: { DrainFor(tex) { assert.equal(tex, pixels); calls.push('drain'); } },
            SyncSurfaceToTexture() { calls.push('sync'); } });
        assert.deepEqual(calls, dirty || pixels === null ? ['drain', 'init', 'sync'] : ['drain', 'init']);
    }
    assert.ok(body(activeDocument, 'internal void SyncDrawingLayerTextures()').includes('drawing.SyncPendingSurfaceToTexture()'));
    assert.ok(body(drawing, 'private void ReleasePaintSurface()').includes('paintSurfaceDirty = false'));
    const suspend = new Function('state', `with (state) { ${body(drawing, 'internal void ReleasePaintResources()')} }`);
    const dispose = new Function('state', `with (state) { ${body(drawing, 'internal override void ReleaseTransientResources()')} }`);
    for (const dirty of [false, true]) for (const persistent of [false, true]) {
        const pixels = { format: 'RGBAHalf', value: 2.5, persistent, hideFlags: 1 };
        const calls = [];
        const state = {
            pixels, paintSurfaceDirty: dirty, brushDynamics: null, HasTiledSource: false, visibleBounds: {},
            EndStroke() {}, ReleasePaintResources() { suspend(state); }, DestroyTiledPixels() {},
            DrawingPixelHistory: { ReleaseForTexture(tex) { assert.equal(tex, pixels); } },
            SyncSurfaceToTexture() { calls.push('sync'); state.pixels.value = 3.5; state.paintSurfaceDirty = false; },
            ReleasePaintSurface() { calls.push('release'); state.paintSurfaceDirty = false; },
            AssetDatabase: { Contains(texture) { return texture.persistent; } }, HideFlags: { DontSave: 1 },
            UnityEngine: { Object: { DestroyImmediate(texture) { calls.push('destroy'); texture.destroyed = true; } } },
        };
        suspend(state);
        assert.equal(state.pixels, pixels, 'Disable preserves native texture identity');
        assert.equal(pixels.value, dirty ? 3.5 : 2.5, 'HDR pixels survive without encoding or clamping');
        assert.deepEqual(calls, dirty ? ['sync', 'release'] : ['release']);
        suspend(state);
        assert.equal(calls.filter(x => x === 'sync').length, dirty ? 1 : 0, 'Read back only uncommitted pixels once');
        dispose(state);
        assert.equal(pixels.destroyed === true, !persistent, 'Final destruction does not delete persistent assets');
        assert.equal(state.pixels, persistent ? pixels : null);
    }
    const failed = {
        paintSurfaceDirty: true, HasTiledSource: false, brushDynamics: null, visibleBounds: {}, pixels: null,
        EndStroke() {}, ReleasePaintResources() { suspend(failed); }, DestroyTiledPixels() {},
        SyncSurfaceToTexture() { throw new Error('readback failed'); },
        ReleasePaintSurface() { failed.released = true; },
    };
    assert.throws(() => suspend(failed), /readback failed/);
    assert.ok(!failed.released, 'Do not destroy the only pixel copy when readback fails');
    assert.throws(() => dispose(failed), /readback failed/);
    assert.ok(failed.released, 'Final destruction still releases the surface');
});

await finish(context);

