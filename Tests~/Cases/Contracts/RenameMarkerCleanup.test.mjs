// Independent Node assertions; no Unity commands or Legacy runtime dependencies.
import { TestContext, finish } from '../../Framework/test-api.mjs';
import fs from 'node:fs';
import path from 'node:path';
import { createHash } from 'node:crypto';
import { fileURLToPath } from 'node:url';
const context = new TestContext("RenameMarkerCleanup source/reference tests");
const assert = context.assert;
const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '../../..');
const read = name => fs.readFileSync(path.join(root, name), 'utf8');

context.case('Document readers use explicit records without Unity rename markers', () => {
  function scan(directory) {
    for (const file of fs.readdirSync(path.join(root, directory), { withFileTypes: true })) {
      const name = path.join(directory, file.name);
      if (file.isDirectory()) scan(name);
      else if (name.endsWith('.cs'))
        assert.doesNotMatch(read(name), /\[(?:UnityEngine\.(?:Serialization|Scripting\.APIUpdating)\.)?(?:MovedFrom|FormerlySerializedAs)\(/, name);
    }
  }
  scan('src');
  const facade = read('src/WhimTexDocumentSerializer.cs');
  const storage = read('src/WhimTexDocumentJson.Storage.cs');
  const preservation = read('src/StoragePreservation.cs');
  const records = read('src/WhimTexDocumentStorage.cs');
  for (const source of [facade, storage, records, preservation, read('src/WhimTexDocumentTypes.cs')])
    assert.doesNotMatch(source, /FindMovedType|MovedTypeNames|MatchesMovedName|AttributesNamed|StringMember/);
  assert.match(facade, /WhimTexDocumentJson\.DeserializeStorage\(/);
  assert.match(records, /StoragePreservation\.Read\([^;]*DocumentRecord\.Schema/);
  assert.match(storage, /WhimTexDocumentStorage\.ReadPreserving\([^)]*ref\s+(\w+)\)[^]*?\.storagePreservation\s*=\s*\1;/,
    'Keep unknown fields with the loaded document');
  assert.match(preservation, /if\s*\(\w+\.OpaqueTypes\s*!=\s*0\)\s*throw new WhimTexDocumentException\(/,
    'Reject unknown concrete types instead of guessing by former name');
});

context.case('Frozen FX sources authenticate the original presets and current metadata has no rename aliases', () => {
  const directory = 'Tests~/Fixtures/ShaderFX0125';
  const manifest = JSON.parse(read(directory + '/manifest.json'));
  assert.equal(manifest.packageVersion, '0.12.5');
  assert.equal(manifest.commit, 'a72cc9544d39f93555ca6e9f39c137340e3028f0');
  assert.equal(manifest.files.length, 5);
  for (const entry of manifest.files) {
    assert.equal(path.basename(entry.file), entry.file);
    const bytes = fs.readFileSync(path.join(root, directory, entry.file));
    const gitBlob = createHash('sha1').update(Buffer.from('blob ' + bytes.length + '\0')).update(bytes).digest('hex');
    assert.equal(gitBlob, entry.gitBlob, entry.file + ': immutable tag source');
    // The frozen tag authenticates provenance, not current implementation bytes.
    // The documented current successor of HSV is Hue & Saturation.
    const currentFile = entry.file === 'HSV.hlsl' ? 'HueSaturation.hlsl' : entry.file;
    const current = read('src/FXPresets/' + currentFile).replace(/\r\n/g, '\n');
    assert.doesNotMatch(current, /@formerlyserializedas/);
    assert.match(current, /^\/\/ @whimtex-effect \S[^\n]*$/m, currentFile + ': current effect metadata');
    assert.match(current, /@param hidden float _Opacity/);
  }
  for (const file of ['src/ShaderMetadata.cs', 'src/ShaderPresetWriter.cs', 'src/BrushTipProgram.cs',
    'src/ShaderFX.cs', 'ExternalTools~/WhimTexVSCode/metadata.js', 'ExternalTools~/WhimTexVSCode/extension.js'])
    assert.doesNotMatch(read(file), /formerlyserializedas|formerlySerializedAs|HasFormerName/);
  for (const file of fs.readdirSync(path.join(root, 'src/FXPresets')).filter(file => file.endsWith('.hlsl')))
    assert.doesNotMatch(read('src/FXPresets/' + file), /@formerlyserializedas/, file);
});
await finish(context);
