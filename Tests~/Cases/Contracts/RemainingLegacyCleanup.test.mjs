// Independent Node assertions; no Unity commands or Legacy runtime dependencies.
import { TestContext, finish } from '../../Framework/test-api.mjs';
import { readFileSync, existsSync } from 'node:fs';
const context = new TestContext("RemainingLegacyCleanup source/reference tests");
const assert = context.assert;
context.case("RemainingLegacyCleanup original assertion inputs and source contracts", async () => {
  const read = path => readFileSync(new URL('../../../' + path, import.meta.url), 'utf8');
  const window = read('src/WhimTexWindow.DocumentFile.cs');
  for (const name of ['documentFileOwner', 'documentFileGuid', 'documentFilePath']) assert.ok(!window.includes(name), name);
  assert.match(window, /path = WhimTexDocumentService.PathOf\(document\);\s*return !string.IsNullOrEmpty\(path\);/);
  const fx = read('src/ShaderFX.cs'), catalog = read('src/ShaderFX.Catalog.cs');
  assert.ok(!fx.includes('declaredInCode'));
  assert.ok(!catalog.includes('UsesCodeParameters'));
  assert.ok(!fx.includes('UpgradeTransformHelpers') && !read('src/ShaderSourceBuilder.cs').includes('UpgradeTransformHelpers'));
  assert.ok(!read('src/Editor/ShaderFXEditor.cs').includes('ShaderFXParameterDrawer'));
  assert.ok(!read('src/Editor/ShaderParameterView.cs').includes('if (control == null)'));
  const live = read('src/Automation/WhimTexApi.LiveFx.cs');
  assert.ok(!live.includes('ReadLiveFxParameters'));
  // Live FX uses the shared program contract; the retired flat `code` field is not accepted.
  const liveFxKeys = live.match(/else Keys\(spec,\s*([^;]+)\);/)?.[1];
  assert.deepEqual(liveFxKeys?.match(/"[^"]+"/g)?.map(key => JSON.parse(key)), [
    'op', 'index', 'fxId', 'program', 'mode', 'draftGraph', 'draftCode', 'workingCode', 'draftCodeParameters', 'compile',
    'presetId', 'includeBasePath', 'parameters', 'randomizeSeeds', 'enabled'
  ], 'Live FX accepts current shared program fields and rejects retired inputs');
  assert.match(read('src/Automation/WhimTexApi.FxOperations.cs'), /ReadFxParameterValue\(ShaderParameter target, JToken token/);
  assert.equal(existsSync(new URL('../../../src/WhimTexFileCompatibility0125.cs', import.meta.url)), false);
  assert.doesNotMatch(fx, /DeclareSavedParameters|NormalizeFileParameters/);
  assert.ok(!read('src/ShaderMetadata.cs').includes('match.declaredInCode'));
  assert.ok(!read('src/ShaderPresetWriter.cs').includes('UsesCodeParameters'));
  const binary = read('src/WhimTexDocumentSerializer.cs');
  assert.ok(!binary.includes('IsExactFloat'));
  assert.doesNotMatch(binary, /DiscardRetiredValue|WhimTexFileCompatibility0125|declared == typeof\(Vector[34]\)/);
  assert.match(binary, /case TagVector2: return new Vector2\(_reader.ReadSingle\(\), _reader.ReadSingle\(\)\);/);
  assert.match(binary, /case TagVector3: return new Vector3\(_reader.ReadSingle\(\), _reader.ReadSingle\(\), _reader.ReadSingle\(\)\);/);
  assert.doesNotMatch(binary, /if \(declared == typeof\(Vector[23]Int\)\)/);
  assert.match(binary, /case TagVector2Int: return new Vector2Int\(_reader.ReadInt32\(\), _reader.ReadInt32\(\)\);/);
  assert.match(binary, /case TagVector3Int: return new Vector3Int\(_reader.ReadInt32\(\), _reader.ReadInt32\(\), _reader.ReadInt32\(\)\);/);
  assert.match(binary, /case TagFloat: return _reader.ReadSingle\(\);/);
  assert.ok(!binary.includes('Contains(sampling)'));
  const json = read('src/WhimTexDocumentJson.cs');
  assert.match(json, /CheckKeys\(root, "format", "documentVersion", "document", "layers", "writeMode"\)/);
  assert.match(json, /if \(root.ContainsKey\("version"\)\)/, 'Retired root version is explicitly rejected');
  assert.ok(!read('src/Layers/NoiseLayerBehaviour.cs').includes('scaleY == 0'));
  assert.ok(!read('src/Layers/FillPatternSettings.cs').includes('sizeY == 0'));
  assert.ok(!read('src/Layers/ShapeLayerBehaviour.cs').includes('result[i] < 0'));
  const schema = JSON.parse(read('Documentation~/AI/document.schema.json'));
  assert.equal(schema.properties.kind, undefined);
  assert.equal(schema.$defs.ShaderParameter.properties.declaredInCode, undefined);
  assert.equal(schema.$defs.ShapeLayerBehaviour.properties.roundness, undefined);
  assert.equal(schema.$defs.Layer.properties.modifiers, undefined);
  assert.match(read('src/WhimTexDocumentContainer.cs'), /!result.Contains\(IntegrityBlock\).*manifest is missing/g);
  for (const block of read('Documentation~/LiveAgentAPI.md').matchAll(/```json\s+([\s\S]*?)```/g)) {
      const request = JSON.parse(block[1]);
      for (const entry of request.layer?.fx ?? request.fx ?? [])
          assert.ok(entry.parameters === undefined || entry.parameters !== null &&
              typeof entry.parameters === 'object' && !Array.isArray(entry.parameters),
              'FX parameter edits are name/value objects, not legacy declaration arrays');
  }

});
await finish(context);
