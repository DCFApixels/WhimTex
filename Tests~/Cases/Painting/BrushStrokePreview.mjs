// Independent read-only source/scalar replacement. Does not execute Unity, C#, or GPU code.
import { readFileSync } from 'node:fs';
import { TestContext, finish } from '../../Framework/test-api.mjs';

const context = new TestContext('BrushStrokePreview: source/scalar contracts');
const assert = context.assert;

context.case('BrushStrokePreview original assertions and branches', async () => {
    const read = path => readFileSync(new URL('../../../' + path, import.meta.url), 'utf8');
    const layer = read('src/Layers/DrawingLayerBehaviour.BrushPreview.cs');
    const ui = read('src/WhimTexWindow.BrushPreview.cs');
    const body = layer.match(/internal static Vector2 BrushPreviewPoint[^]*?\{([^]*?)\n        \}/)[1]
      .replace(/\bconst float\b/g, 'const').replace(/\bfloat\b/g, 'let')
      .replace('new Vector2', 'point').replaceAll('Mathf.', 'math.')
      .replace(/(\d)f\b/g, '$1');
    const math = { Min: Math.min, Lerp: (a,b,t) => a+(b-a)*t, Sin: Math.sin, PI: Math.PI,
      Clamp01: value => Math.min(1,Math.max(0,value)) };
    const point = new Function('t','width','height','math','point','marginScale',body);
    for (const width of [128, 300, 596, 768]) {
      let last = -1;
      for (let i=0; i<=96; i++) {
        const [x,y] = point(i/96,width,192,math,(x,y)=>[x,y],1);
        assert.ok(x > last && x > 0 && x < 1); last=x;
        assert.ok(y >= .32-1e-7 && y <= .68+1e-7);
      }
      assert.equal(point(0,width,192,math,(x,y)=>[x,y],1)[1],.5 + .18 * (-.12 * Math.PI * 2));
    }
    assert.ok(layer.includes('PaintSegment(from, to, width, height, false, parameters.WithPressure(BrushPreviewPressure(t)))'));
    assert.ok(layer.includes('BeginStroke(from)') && layer.includes('EndStroke()'));
    assert.ok(layer.includes('RenderTexture.active = previous'));
    assert.ok(ui.includes('new DrawingLayerBehaviour()'));
    assert.ok(!ui.includes('JsonUtility.FromJson<BrushDynamics>') && layer.includes('JsonUtility.FromJson<BrushDynamics>'));
    assert.ok(layer.includes('tipStroke?.Dispose()') && layer.includes('ReleaseStrokeResources()'));
    assert.ok(ui.includes('RenderPanelStroke(') && !ui.includes('RenderBrushPreview('));
    assert.ok(read('src/Editor/BrushPresetAssetEditor.cs').includes('RenderBrushPreview('));
    assert.ok(layer.includes('DrawBrushInput(') && layer.includes('CancelStroke()'));
    assert.ok(read('src/WhimTexWindow.UI.cs').includes('paintingLayer.DrawBrushInput('));
    assert.ok(ui.includes('new Toggle("Simulate Pressure")'));
    const fit = ui.match(/float zoom = [^]*?float raster = [^;]+;/)[0]
      .replaceAll('float ', 'const ').replaceAll('Mathf.Min', 'Math.min').replace(/(\d)f\b/g, '$1');
    const sample = new Function('diameter', 'brushStrokePreviewScale', 'availableWidth', 'availableHeight',
      fit + 'return [zoom, raster]');
    for (const width of [128, 284, 600, 1024]) {
      for (const size of [1, 8, 28, 96, 4096]) {
        for (const scale of [.05,.1,.25,.5,1]) {
          const [zoom, raster] = sample(size, scale, width, 94);
          assert.ok(width*raster <= 768.001 && 94*raster <= 256.001);
          assert.ok(Math.abs(size*zoom - Math.min(size,47)*scale) < .00001);
          if (size <= 96 && width <= 284 && scale === 1)
            assert.ok(Math.abs(zoom*raster-1) < .00001, 'Render at native brush size while it fits');
        }
      }
    }
    assert.ok(ui.includes('new Slider("Preview Scale (%)", 5f, 100f)'));
    const scaleCallback = ui.match(/scale.RegisterValueChangedCallback[^]*?\{([^]*?)\n            \}/)[1];
    assert.ok(scaleCallback.includes('brushStrokePreviewDirty = true'));
    assert.ok(!/paintSettings|ApplyPaintToolChange|SavePaintToolSettings/.test(scaleCallback),
      'Preview slider must not modify brush settings');
    assert.ok(!ui.includes('dynamics.scatter') && !ui.includes('dynamics.sizeJitter'),
      'Variation must not trigger preview auto-fit');
    assert.ok(ui.includes('if (!brushStrokePreviewDirty) return'));
    assert.ok(ui.includes('EditorApplication.isCompiling || EditorApplication.isUpdating'));
    assert.ok(ui.includes('brushStrokePreviewSchedule?.Pause()'));
    assert.ok(ui.includes('ReleaseTransientResources()'));
    assert.ok(read('src/WhimTexWindow.cs').includes('ReleaseBrushStrokePreview();'));
    for(const forbidden of ['Undo.', 'AssetDatabase.', 'ReadPixels(', 'SyncSurfaceToTexture(', 'SaveAssets('])
      assert.ok(!(layer+ui).includes(forbidden), forbidden);
});

await finish(context);

