// Independent Node assertions; no Unity commands or Legacy runtime dependencies.
import { TestContext, finish } from '../../Framework/test-api.mjs';
import { readFileSync, readdirSync } from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
const context = new TestContext("UserSettingsCleanup source/reference tests");
const assert = context.assert;
context.case("UserSettingsCleanup original assertion inputs and source contracts", async () => {

  const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '../../..');
  const read = file => readFileSync(path.join(root, file), 'utf8');
  function scan(directory) {
    for (const item of readdirSync(path.join(root, directory), { withFileTypes: true })) {
      const file = path.join(directory, item.name);
      if (item.isDirectory()) scan(file);
      else if (file.endsWith('.cs')) {
        assert.doesNotMatch(read(file), /DCFApixels\.WhimTex\.(?:Preview\.|PreviewTool|PreviewTransformReturnTool|PaintingPreviewScale|Canvas\.PaintingScale)/, file);
        assert.doesNotMatch(read(file), /LegacyDataFolder/, file);
      }
    }
  }
  scan('src');
  const settings = read('src/WhimTexUserSettings.cs');
  for (const suffix of ['CheckerLight', 'CheckerDark', 'InvalidPixels', 'CheckerSize', 'ShowManta', 'PostFxBackground', 'PostFxBackgroundMode'])
    assert(settings.includes('"DCFApixels.WhimTex.CanvasView.' + suffix + '"'), suffix);
  const tools = read('src/WhimTexWindow.Tools.cs');
  const toolSettings = read('src/WhimTexUserSettings.Tools.cs');
  for (const suffix of ['Tool', 'TransformReturnTool', 'PaintToolSettings'])
    assert(toolSettings.includes('"DCFApixels.WhimTex.Canvas.' + suffix + '"'), suffix);
  assert.doesNotMatch(tools, /blurOpacity/);
  assert.match(tools, /SaveToolPreferences\(\)/);
  assert.doesNotMatch(tools, /EditorPrefs\./);
  const preferences = read('src/WhimTexWindow.ToolPreferences.cs');
  assert.match(preferences, /RegisterBrush\(0,\s*"paint",\s*"brushPreset",/, 'Left mouse button keeps the primary brush keys');
  assert.match(preferences, /RegisterBrush\(1,\s*"paintRight",\s*"rightBrushPreset",/, 'Right mouse button uses separate brush keys');
  assert.match(preferences, /preferences\.Register\(key,\s*\(\)\s*=>\s*BrushForButton\(button\)/);
  assert.match(preferences, /preferences\.Register\(presetKey,\s*\(\)\s*=>\s*BrushForButton\(button\)\.Preset\b/);
  assert.match(tools, /BindCanvasSettingsRow\([^]*?TrackToolPreferenceChanges\(row\)/);
  assert.match(preferences, /RegisterCallback<ChangeEvent<T>>[^]*?TrickleDown\.TrickleDown/);
  const folder = settings.split('internal static string DefaultPresetsFolder')[1].split('internal static bool TrySetPresetsFolder')[0];
  assert.match(folder, /Environment\.SpecialFolder\.LocalApplicationData/);
  assert.doesNotMatch(folder, /Directory\.|File\.|AssetDatabase\./);
  for (const forbidden of ['Directory.Move', 'Directory.Delete', 'File.Move', 'File.Delete'])
    assert(!settings.includes(forbidden), forbidden);

});
await finish(context);

