// Independent read-only source/scalar replacement. Does not execute Unity, C#, or GPU code.
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { TestContext, finish } from '../../Framework/test-api.mjs';

const context = new TestContext('DocumentJsonSchema: source/scalar contracts');
const assert = context.assert;

context.case('DocumentJsonSchema original assertions and branches', async () => {
    const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '../../..');
    const behaviourIds = {"DrawingLayerBehaviour": "whimtex.drawing", "FileLayerBehaviour": "whimtex.file", "ColorFillLayerBehaviour": "whimtex.color", "GradientLayerBehaviour": "whimtex.gradient", "NoiseLayerBehaviour": "whimtex.noise", "ShaderLayerBehaviour": "whimtex.shader", "ShapeLayerBehaviour": "whimtex.shape", "VectorLayerBehaviour": "whimtex.vector", "TextLayerBehaviour": "whimtex.text", "OutlineLayerBehaviour": "whimtex.outline", "SDFLayerBehaviour": "whimtex.sdf", "NormalMapLayerBehaviour": "whimtex.normalmap", "BlurLayerBehaviour": "whimtex.blur", "SharpenLayerBehaviour": "whimtex.sharpen", "MakeSeamlessLayerBehaviour": "whimtex.makeseamless", "GroupLayerBehaviour": "whimtex.group", "BooleanGroupLayerBehaviour": "whimtex.booleangroup", "MorphGroupLayerBehaviour": "whimtex.morphgroup", "PendingLayerBehaviour": "whimtex.pending"};
    const behaviourRecord = (type, data = {}) => ({ type: behaviourIds[type], behaviourVersion: 1, data });
    const schema = JSON.parse(fs.readFileSync(path.join(root, 'Documentation~/AI/document.schema.json')));
    // The generated schema deliberately uses this small, dependency-free Draft 2020-12 vocabulary.
    const keywords = new Set(['$schema', '$ref', '$defs', 'title', 'type', 'enum', 'const', 'anyOf', 'oneOf', 'allOf', 'if', 'then', 'else',
      'properties', 'additionalProperties', 'required', 'items', 'prefixItems', 'minItems', 'maxItems', 'minLength', 'maxLength', 'pattern', 'minimum', 'exclusiveMinimum', 'maximum', 'exclusiveMaximum', 'deprecated', 'description', 'default', 'not', 'contentEncoding', 'uniqueItems']);
    function validate(value, rule, location = '$') {
      for (const key of Object.keys(rule)) assert(keywords.has(key), `Unsupported schema keyword ${key}`);
      if (rule.$ref) {
        const [file, fragment] = rule.$ref.split('#');
        assert(file === '' || file === 'document.schema.json', `Unsupported schema source ${file}`);
        const target = fragment.slice(1).split('/').reduce((node, key) => node?.[key.replaceAll('~1', '/').replaceAll('~0', '~')], schema);
        assert(target, `Unresolved schema reference ${rule.$ref}`);
        validate(value, target, location);
      }
      if (rule.oneOf) {
        const matches = rule.oneOf.filter(r => { try { validate(value, r, location); return true; } catch { return false; } });
        assert.equal(matches.length, 1, `${location}: exactly one schema variant must match`);
      }
      if (rule.anyOf) {
        const errors = [];
        const valid = rule.anyOf.some(r => { try { validate(value, r, location); return true; } catch (e) { errors.push(e.message); return false; } });
        assert(valid, `${location}: no allowed variant: ${errors.join('; ')}`);
      }
      if (rule.allOf) for (const r of rule.allOf) validate(value, r, location);
      if (rule.if) {
        let matches = true;
        try { validate(value, rule.if, location); } catch { matches = false; }
        const branch = matches ? rule.then : rule.else;
        if (branch) validate(value, branch, location);
      }
      if (rule.not) {
        let matches = false;
        try { validate(value, rule.not, location); matches = true; } catch {}
        assert(!matches, `${location}: excluded combination`);
      }
      if ('const' in rule) assert.deepEqual(value, rule.const, `${location}: constant`);
      if (rule.enum) assert(rule.enum.includes(value), `${location}: enum ${value}`);
      if (typeof value === 'string') {
        assert(value.length >= (rule.minLength ?? 0) && value.length <= (rule.maxLength ?? Infinity), `${location}: string length`);
        if (rule.pattern) assert(new RegExp(rule.pattern).test(value), `${location}: string pattern`);
      }
      if (typeof value === 'number') {
        assert(Number.isFinite(value), `${location}: non-finite number`);
        assert(value >= (rule.minimum ?? -Infinity) && value <= (rule.maximum ?? Infinity), `${location}: number range`);
        if ('exclusiveMinimum' in rule) assert(value > rule.exclusiveMinimum, `${location}: exclusive lower bound`);
        if ('exclusiveMaximum' in rule) assert(value < rule.exclusiveMaximum, `${location}: exclusive upper bound`);
      }
      if (rule.type) {
        const types = [].concat(rule.type);
        const actual = value === null ? 'null' : Array.isArray(value) ? 'array' : typeof value;
        assert(types.includes(actual) || types.includes('integer') && Number.isInteger(value), `${location}: ${actual} is not ${types}`);
      }
      if (value && typeof value === 'object' && !Array.isArray(value)) {
        for (const key of rule.required ?? []) assert(key in value, `${location}: missing ${key}`);
        for (const [key, item] of Object.entries(value)) {
          if (rule.properties?.[key]) validate(item, rule.properties[key], `${location}.${key}`);
          else if (rule.additionalProperties === false) assert.fail(`${location}: unknown ${key}`);
        }
      }
      if (Array.isArray(value)) {
        if (rule.uniqueItems) assert.equal(new Set(value.map(v => JSON.stringify(v))).size, value.length, `${location}: unique items`);
        assert(value.length >= (rule.minItems ?? 0) && value.length <= (rule.maxItems ?? Infinity), `${location}: tuple length`);
        value.forEach((v, i) => {
          const itemRule = rule.prefixItems?.[i] ?? rule.items;
          if (itemRule) validate(v, itemRule, `${location}[${i}]`);
        });
      }
    }
    const defaultsSource = fs.readFileSync(path.join(root, 'src/WhimTexJsonDefaultsV1.cs'), 'utf8');
    const defaultsLiteral = defaultsSource.match(/internal const string Data = @"((?:[^"]|"")*)";/);
    assert(defaultsLiteral, 'Frozen JSON defaults must be available independently of Unity');
    const defaults = JSON.parse(defaultsLiteral[1].replaceAll('""', '"'));
    defaults.ShaderFX = JSON.parse(defaultsSource.match(/internal const string ShaderFxData = @"((?:[^"]|"")*)";/)[1].replaceAll('""', '"'));
    defaults.FileLayerBehaviour.externalSourcePath = null;
    Object.assign(defaults.ShaderParameter, JSON.parse(defaultsSource.match(/internal const string NumericParameterData = @"((?:[^"]|"")*)";/)[1].replaceAll('""', '"')));
    Object.assign(defaults.WhimTexGradient, JSON.parse(defaultsSource.match(/internal const string CustomGradientData = @"((?:[^"]|"")*)";/)[1].replaceAll('""', '"')));
    defaults.WhimTexGradientCurveKey = JSON.parse(defaultsSource.match(/internal const string CustomGradientKeyData = @"((?:[^"]|"")*)";/)[1].replaceAll('""', '"'));
    const layoutLiteral = defaultsSource.match(/internal const string LayoutData = @"((?:[^"]|"")*)";/);
    assert(layoutLiteral, 'FX layout defaults must be frozen independently of runtime initializers');
    Object.assign(defaults, JSON.parse(layoutLiteral[1].replaceAll('""', '"')));
    Object.assign(defaults.ShaderParameterControl, JSON.parse(defaultsSource.match(/internal const string NumericControlData = @"((?:[^"]|"")*)";/)[1].replaceAll('""', '"')));
    const vectorDefaultsLiteral = defaultsSource.match(/internal const string VectorData = @"((?:[^"]|"")*)";/);
    assert(vectorDefaultsLiteral, 'Vector defaults must be frozen independently of runtime initializers');
    for (const [type, value] of Object.entries(JSON.parse(vectorDefaultsLiteral[1].replaceAll('""', '"')))) {
      assert(!(type in defaults), `${type}: additive vector defaults must not override existing contracts`);
      defaults[type] = value;
    }
    const shapeFillLiteral = defaultsSource.match(/internal const string ShapeFillData = @"((?:[^"]|"")*)";/);
    assert(shapeFillLiteral, 'Shared Shape fill defaults must be frozen independently of runtime initializers');
    Object.assign(defaults.ShapeLayerBehaviour, JSON.parse(shapeFillLiteral[1].replaceAll('""', '"')));
    defaults.ShapeLayerBehaviour.gradient = structuredClone(defaults.WhimTexGradient);
    defaults.VectorShape.gradient = structuredClone(defaults.WhimTexGradient);
    defaults.ShapeLayerBehaviour.strokeGradient = structuredClone(defaults.WhimTexGradient);
    defaults.VectorShape.strokeGradient = structuredClone(defaults.WhimTexGradient);
    const layerBooleanLiteral = defaultsSource.match(/internal const string LayerBooleanData = @"((?:[^"]|"")*)";/);
    assert(layerBooleanLiteral, 'Boolean operand defaults are frozen');
    Object.assign(defaults.Layer, JSON.parse(layerBooleanLiteral[1].replaceAll('""', '"')));
    const previewLiteral = defaultsSource.match(/internal const string PreviewControlData = @"((?:[^"]|"")*)";/);
    assert(previewLiteral, 'Preview metadata defaults are explicit');
    Object.assign(defaults.ShaderParameterControl, JSON.parse(previewLiteral[1].replaceAll('""', '"')));
    const cyclicLiteral = defaultsSource.match(/internal const string CyclicRangeData = @"((?:[^"]|"")*)";/);
    assert(cyclicLiteral, 'Cyclic metadata defaults are explicit');
    for (const type of ['ShaderParameter', 'ShaderParameterControl'])
      Object.assign(defaults[type], JSON.parse(cyclicLiteral[1].replaceAll('""', '"')));
    const textFillLiteral = defaultsSource.match(/internal const string TextFillData = @"((?:[^"]|"")*)";/);
    assert(textFillLiteral, 'Text fill defaults match the runtime JSON reader');
    Object.assign(defaults.TextLayerBehaviour, JSON.parse(textFillLiteral[1].replaceAll('""', '"')));
    defaults.TextLayerBehaviour.gradient = structuredClone(defaults.WhimTexGradient);
    const valueDefaultsSource = fs.readFileSync(path.join(root, 'src/WhimTexDocumentJson.Values.cs'), 'utf8');
    // The current reader adds lighting defaults to the original literal table.
    for (const [type, field, literal, value] of [
      ['WhimTexDocument', 'ambientColor', 'new JArray(1, 1, 1, 1)', [1, 1, 1, 1]],
      ['WhimTexLight', 'angle', '60', 60],
      ['WhimTexLight', 'softness', '.25f', .25],
      ['WhimTexLight', 'areaShape', '"Rectangle"', 'Rectangle'],
      ['WhimTexLight', 'size', 'new JArray(256, 256)', [256, 256]],
      ['WhimTexLight', 'rotation', '0', 0],
      ['WhimTexLight', 'cookie', 'JValue.CreateNull()', null]
    ]) {
      assert.ok(valueDefaultsSource.includes(`defaultsV1["${type}"]["${field}"] = ${literal};`),
        `${type}.${field}: explicit lighting default`);
      defaults[type][field] = value;
    }
    for (const field of ['containers', 'enableIf']) {
      assert.ok(valueDefaultsSource.includes(`defaultsV1["ShaderParameterControl"]["${field}"] = new JArray();`),
        `${field}: explicit empty metadata default`);
      defaults.ShaderParameterControl[field] = [];
    }
    const freeformLiteral = valueDefaultsSource.match(/defaultsV1\["GradientLayerBehaviour"\]\["freeform"\] = JObject.Parse\(@"((?:[^"]|"")*)"\);/);
    const pointLiteral = valueDefaultsSource.match(/defaultsV1\["FreeformGradientPoint"\] = JObject.Parse\(@"((?:[^"]|"")*)"\);/);
    assert(freeformLiteral && pointLiteral, 'Freeform defaults are frozen independently of runtime constructors');
    defaults.FreeformGradient = JSON.parse(freeformLiteral[1].replaceAll('""', '"'));
    defaults.FreeformGradientPoint = JSON.parse(pointLiteral[1].replaceAll('""', '"'));
    defaults.GradientLayerBehaviour.freeform = structuredClone(defaults.FreeformGradient);
    for (const type of ['ShapeLayerBehaviour', 'VectorShape']) {
      defaults[type].freeform = structuredClone(defaults.FreeformGradient);
      defaults[type].strokeFreeform = structuredClone(defaults.FreeformGradient);
      validate({ fillMode: 'Freeform', freeform: defaults.FreeformGradient, strokeMode: 'Freeform', strokeFreeform: defaults.FreeformGradient }, schema.$defs[type]);
      for (const fields of [{ fillMode: 'Freeform', freeform: null }, { strokeMode: 'Freeform', strokeFreeform: null },
        { freeform: { points: [] } }, { strokeFreeform: { points: [{ position: [0, 0], color: [1, 0, 0, 1], influence: 0 }] } }])
        assert.throws(() => validate(fields, schema.$defs[type]));
    }
    assert.throws(() => validate({ fillMode: 'Freeform' }, schema.$defs.TextLayerBehaviour), 'Text excludes Freeform');
    const fillModes = ['None', 'Solid', 'LinearGradient', 'RadialGradient', 'SquareGradient', 'AngularGradient', 'Freeform'];
    for (const type of ['ShapeLayerBehaviour', 'VectorShape']) {
      const rule = schema.$defs[type];
      assert.deepEqual(rule.properties.fillMode.enum, fillModes, `${type}: complete shared fill enum`);
      assert.equal(defaults[type].fillMode, 'Solid', `${type}: Solid default`);
      assert.deepEqual(defaults[type].gradientStart, [0, 0]);
      assert.deepEqual(defaults[type].gradientEnd, [1, 0]);
      assert.equal(defaults[type].gradientRepetitions, 1, `${type}: angular repetitions default`);
      assert.equal(rule.properties.gradientRepetitions.default, 1);
      assert.equal(rule.properties.gradientRepetitions.minimum, .0001);
      for (const fillMode of fillModes) {
        validate({ fillMode, gradient: defaults.WhimTexGradient, gradientStart: [-.1, .2], gradientEnd: [.8, 1.2] }, rule);
        validate({ fillMode, gradientStart: [.2, .2], gradientEnd: [.2, .2] }, rule);
        for (const gradientRepetitions of [.0001, .125, 1, 2.5, 1e30]) validate({ fillMode, gradientRepetitions }, rule);
        for (const gradientRepetitions of [0, -1, .00001, 1e40, Infinity, NaN, null, '2'])
          assert.throws(() => validate({ fillMode, gradientRepetitions }, rule), `${type}: invalid repetitions in ${fillMode}`);
        if (fillMode.endsWith('Gradient')) assert.throws(() => validate({ fillMode, gradient: null }, rule));
      }
      assert.throws(() => validate({ fillMode: 'UnknownGradient' }, rule));
      assert.throws(() => validate({ fillMode: 6 }, rule));
      assert.throws(() => validate({ gradientStart: [0] }, rule));
      assert.throws(() => validate({ gradientEnd: [0, Infinity] }, rule));
      assert.deepEqual(rule.properties.strokeMode.enum, fillModes, `${type}: complete stroke enum`);
      assert.equal(defaults[type].strokeMode, 'Solid');
      assert.deepEqual(defaults[type].strokeGradientStart, [0, 0]);
      assert.deepEqual(defaults[type].strokeGradientEnd, [1, 0]);
      assert.equal(defaults[type].strokeGradientRepetitions, 1);
      for (const strokeMode of fillModes) {
        validate({ strokeMode, strokeGradient: defaults.WhimTexGradient, strokeGradientStart: [-.1,.2], strokeGradientEnd: [.8,1.2] }, rule);
        for (const strokeGradientRepetitions of [.0001,.125,1,2.5,1e30]) validate({ strokeMode, strokeGradientRepetitions }, rule);
        for (const strokeGradientRepetitions of [0,-1,.00001,1e40,Infinity,NaN,null,'2'])
          assert.throws(() => validate({ strokeMode, strokeGradientRepetitions }, rule));
        if (strokeMode.endsWith('Gradient')) assert.throws(() => validate({ strokeMode, strokeGradient: null }, rule));
      }
      assert.throws(() => validate({ strokeMode: 'unknown' }, rule));
      assert.throws(() => validate({ strokeMode: 6 }, rule));
      assert.throws(() => validate({ strokeGradientStart: [0] }, rule));
      assert.throws(() => validate({ strokeGradientEnd: [0,Infinity] }, rule));
    }
    const identities = new Set(['$type', '$id', '$name', 'contentOmitted', 'id', 'recoveryId', 'shaderKey', 'formerIds', 'layerVersion']);
    // These models have no DefaultsFor table: the reader retains their constructors.
    // Mesh additionally requires its explicit lattice; Shader graphs validate their stored structure.
    const constructorDefaults = new Set(['MeshGradient', 'ShaderLayerBehaviour', 'ShaderProgram', 'ShaderGraph', 'ShaderGraphNode', 'ShaderGraphInput', 'ShaderGraphEdge',
      'ShaderGraphParameterItem', 'ShaderGraphFunction', 'ShaderGraphFunctionPort', 'ShaderGraphSource', 'ShaderGraphInclude',
      'ShaderGraphNote', 'ShaderGraphGroup', 'ShaderGraphSubGraph', 'ShaderGraphInterfacePort', 'ShaderGraphSwitchCase',
      'ShaderGraphDropdownOption', 'ShaderGraphDropdownSelection']);
    for (const [type, definition] of Object.entries(schema.$defs)) {
      if (constructorDefaults.has(type)) continue;
      assert(type in defaults, `${type}: missing frozen default object`);
      for (const [field, rule] of Object.entries(definition.properties)) {
        if (identities.has(field)) continue;
        // The reader explicitly retains the initial grid when inactive mesh data is omitted.
        if (type === 'GradientLayerBehaviour' && field === 'mesh') continue;
        if (type === 'ShaderFX' && (field === 'name' || field === 'program' && definition.required?.includes(field))) continue;
        if (type === 'Layer' && field === 'rendering') {
          for (const [name, itemRule] of Object.entries(rule.properties)) validate(defaults.Layer[name], itemRule, `defaults.Layer.rendering.${name}`);
          continue;
        }
        assert(field in defaults[type], `${type}.${field}: omitted input would use an unfrozen initializer or zero/null`);
        // A layer must explicitly supply its behaviour, despite the unused null baseline.
        if (type === 'Layer' && field === 'behaviour') continue;
        // Mandatory payloads have no valid omitted value; callers must supply them.
        if (['WhimTexComment', 'WhimTexCommentMessage', 'WhimTexCommentAttachment', 'WhimTexCommentMask', 'WhimTexAgentReceipt', 'VectorBrushDraft', 'MorphGuidePath'].includes(type) && definition.required?.includes(field)) continue;
        validate(defaults[type][field], rule, `defaults.${type}.${field}`);
      }
    }
    const directory = path.join(root, 'Samples~/AgentTextures');
    const files = fs.readdirSync(directory).filter(f => f.endsWith('.whimtex.json'));
    assert.equal(files.length, 38);
    for (const file of files) {
      const recipe = JSON.parse(fs.readFileSync(path.join(directory, file)));
      assert(!('kind' in recipe), `${file}: obsolete discriminator still written`);
      validate(recipe, schema, file);
    }
    const clipboardDirectory = path.join(root, 'Documentation~/Examples/Clipboard');
    const clipboardFiles = fs.readdirSync(clipboardDirectory).filter(f => f.endsWith('.json'));
    assert.equal(clipboardFiles.length, 9);
    for (const file of clipboardFiles) validate(JSON.parse(fs.readFileSync(path.join(clipboardDirectory, file))), schema, file);
    const compatibilityDirectory = path.join(root, 'Tests~/Fixtures/Compatibility0125');
    const compatibilityFiles = ['procedural-Full.json', 'procedural-FullOptimized.json', 'procedural-Compact.json', 'fragment.json'];
    for (const file of compatibilityFiles) {
      const archived = JSON.parse(fs.readFileSync(path.join(compatibilityDirectory, file)));
      assert.equal(archived.version, 1, 'Historical inputs are unchanged');
      assert.throws(() => validate(archived, schema, file), 'The retired root version field is outside the current schema');
    }
    assert.equal(schema.$defs.WhimTexDocument.properties.spriteSlices, undefined);
    assert.ok(schema.$defs.Layer.properties.fx);
    assert.equal(schema.$defs.Layer.properties.modifiers, undefined);
    assert.deepEqual(schema.$defs.TextLayerBehaviour.properties.overflow.enum, ['None', 'Clip', 'Ellipsis']);
    for (const overflow of ['None', 'Clip', 'Ellipsis']) validate({ format: 'whimtex.document', documentVersion: 1,
      layers: [{ id: 'text', behaviour: behaviourRecord('TextLayerBehaviour', { overflow }) }] }, schema);
    assert.throws(() => validate({ format: 'whimtex.document', documentVersion: 1,
      layers: [{ id: 'text', behaviour: behaviourRecord('TextLayerBehaviour', { overflow: 'unknown' }) }] }, schema));
    const layerFx = fields => ({ format: 'whimtex.document', documentVersion: 1,
      layers: [{ id: 'fx', behaviour: behaviourRecord('ColorFillLayerBehaviour'), ...fields }] });
    validate(layerFx({ fx: [] }), schema);
    assert.deepEqual(Object.keys(schema.$defs.ShaderFX.properties).sort(), ['active', 'formerIds', 'id', 'name', 'program']);
    assert.equal(schema.$defs.ShaderFX.properties.fxVersion, undefined);
    const fxRecord = { id: 'stable-fx', name: 'Editable display name', active: true, program: { mode: 'Graph' } };
    validate(layerFx({ layerVersion: 1, fx: [fxRecord, { ref: 'stable-fx' }] }), schema);
    validate(layerFx({ fx: [{ program: { mode: 'Graph' } }] }), schema);
    validate(layerFx({ layerVersion: 2, fx: [{ ...fxRecord, formerIds: ['old-fx'] }] }), schema);
    validate(layerFx({ fx: [{ ...fxRecord, formerIds: ['old-fx'] }] }), schema);
    assert.throws(() => validate(layerFx({ layerVersion: 1, fx: [{ ...fxRecord, formerIds: ['old-fx'] }] }), schema));
    for (const layerVersion of [undefined, 2, 3, 4]) {
      const fields = { fx: [{ ref: 'old-fx' }] };
      if (layerVersion !== undefined) fields.layerVersion = layerVersion;
      assert.throws(() => validate(layerFx(fields), schema));
    }
    for (const formerIds of [[], ['x','x'], [''], ['a'.repeat(129)], Array.from({length:129}, (_,i) => String(i))])
      assert.throws(() => validate(layerFx({ layerVersion: 2, fx: [{ ...fxRecord, formerIds }] }), schema));
    validate(layerFx({ layerVersion: 1, fx: [{ ...fxRecord, id: 'a'.repeat(128) }, { ref: 'a'.repeat(128) }] }), schema);
    for (const metadata of ['$type', '$id', '$name', '$ref', 'shaderKey', 'fxVersion'])
      assert.throws(() => validate(layerFx({ fx: [{ ...fxRecord, [metadata]: metadata === 'fxVersion' ? 1 : 'old' }] }), schema));
    const invalidFxIds = ['', ' ', null, 5, 'a'.repeat(129), 'a\nb', 'a\r', '\ta', 'a\0'];
    for (const ref of invalidFxIds) assert.throws(() => validate(layerFx({ fx: [{ ref }] }), schema));
    assert.throws(() => validate(layerFx({ fx: [{ ref: 'stable-fx', active: false }] }), schema));
    for (const id of invalidFxIds) assert.throws(() => validate(layerFx({ fx: [{ ...fxRecord, id }] }), schema));
    assert.throws(() => validate(layerFx({ fx: [{ ...fxRecord, program: { newRuntimeField: true } }] }), schema));
    assert.throws(() => validate({ name: '_Value', newRuntimeField: true }, schema.$defs.ShaderParameter));
    assert.throws(() => validate({ label: 'Value', newRuntimeField: true }, schema.$defs.ShaderParameterControl));
    assert.throws(() => validate({ title: 'Group', newRuntimeField: true }, schema.$defs.ShaderLayoutContainer));
    assert.throws(() => validate({ parameter: '_Value', newRuntimeField: true }, schema.$defs.ShaderEnableCondition));
    const generator = fs.readFileSync(path.join(root, 'Documentation~/scripts/DocumentJsonSchema.cs'), 'utf8');
    assert.match(generator, /GetMethod\("StorageFieldName"/);
    assert.match(generator, /properties\[fieldName\]/, 'Schema keys come from the codec storage descriptor');

    validate(layerFx({ layerVersion: 1, fx: [{ id: 'owned', name: 'Owned FX', active: true, program: { mode: 'Code', draftCode: 'float4 ApplyFX(PinnedUV _pinnedUv, float4 c){ float2 uv = _pinnedUv;return c;}' } }, { ref: 'owned' }, null] }), schema);
    for (const type of ['UnityEngine.Material', 'UnityEngine.Shader', 'DCFApixels.WhimTex.ShaderFX'])
      assert.throws(() => validate(layerFx({ fx: [{ $asset: { guid: 'missing', path: 'Assets/RemovedFX.asset', localId: '0', type } }] }), schema), 'Only HLSL model entries and internal identities are allowed');
    assert.throws(() => validate(layerFx({ modifiers: [] }), schema));
    for (const fields of [{ fx: [], modifiers: [] }, { fx: null, modifiers: [] }, { modifiers: null, fx: [] }])
      assert.throws(() => validate(layerFx(fields), schema));
    for (const file of ['Documentation~/AI/README.md', 'Documentation~/JSON_FORMAT.md'])
      for (const match of fs.readFileSync(path.join(root, file), 'utf8').matchAll(/\x60\x60\x60json\s*\n([\s\S]*?)\x60\x60\x60/g)) {
        const value = JSON.parse(match[1]);
        if (value.format === 'whimtex.gradient') continue;
        if (file === 'Documentation~/AI/README.md' && value.format === undefined &&
          typeof value.name === 'string' && Array.isArray(value.controls)) {
          validate(value, schema.$defs.ShaderParameter, file);
          continue;
        }
        validate(value, schema, file);
      }
    const empty = { format: 'whimtex.document', documentVersion: 1, document: {}, layers: [] };
    validate({ format: 'whimtex.document', layers: [{ behaviour: { type: 'gradient', data: { gradientType: 'Linear' } } }] }, schema);
    for (const documentVersion of [0, 2, 3, null, '1']) assert.throws(() => validate({ ...empty, documentVersion }, schema));
    for (const version of [1, 3]) assert.throws(() => validate({ ...empty, version }, schema));
    const gradient = { type: 'whimtex.gradient', behaviourVersion: 1, data: { gradientType: 'Linear' } };
    for (const layerVersion of [0, 5, null, '1'])
      assert.throws(() => validate({ ...empty, layers: [{ layerVersion, behaviour: gradient }] }, schema));
    for (const behaviourVersion of [0, 2, null, '1'])
      assert.throws(() => validate({ ...empty, layers: [{ behaviour: { ...gradient, behaviourVersion } }] }, schema));
    for (const type of ['Gradient', 'Whimtex.gradient', 'GradientLayerBehaviour', 'whimtex.unknown'])
      assert.throws(() => validate({ ...empty, layers: [{ behaviour: { ...gradient, type } }] }, schema));
    validate({ ...empty, layers: [{ rendering: { opacity: .5, blendMode: 'Normal' }, behaviour: gradient }] }, schema);
    assert.throws(() => validate({ ...empty, layers: [{ opacity: .5, behaviour: gradient }] }, schema));
    assert.throws(() => validate({ ...empty, layers: [{ behaviour: { $type: 'GradientLayerBehaviour', gradientType: 'Linear' } }] }, schema));
    assert.throws(() => validate({ ...empty, layers: [{ behaviour: { ...gradient, data: null } }] }, schema));
    const comments = value => ({ ...empty, document: { comments: value } });
    const note = { id: 'thread', anchor: [-.5, 1.25], color: [.9, .3, .1, 1], messages: [{ id: 'message', text: 'Note' }] };
    validate(comments([note]), schema);
    assert.equal(defaults.WhimTexComment.awaitingReview, false);
    for (const fields of [{ resolved: false, awaitingReview: false }, { awaitingReview: true }, { resolved: true }])
      validate(comments([{ ...note, ...fields }]), schema);
    assert.throws(() => validate(comments([{ ...note, resolved: true, awaitingReview: true }]), schema));
    assert.equal(defaults.WhimTexComment.useAuthorColor, false, 'Omitted automatic mode preserves old manual colors');
    for (const colorAuthorId of [null, '', '0123456789abcdef0123456789ABCDEF'])
      validate(comments([{ ...note, useAuthorColor: true, colorAuthorId }]), schema);
    for (const authorColor of [[0, 0, 0, 0], [.2, .5, .7, 1]])
      validate(comments([{ ...note, messages: [{ ...note.messages[0], authorColor, authorId: '0123456789abcdef0123456789ABCDEF' }] }]), schema);
    for (const invalid of [null, {}, { ...note, messages: [] }, { ...note, id: ' ' },
      { ...note, useAuthorColor: 'true' }, { ...note, colorAuthorId: 'not-a-profile' },
      { ...note, messages: [{ ...note.messages[0], authorColor: [1, 0, 0, 0] }] },
      { ...note, messages: [{ ...note.messages[0], authorColor: [1, 0, 0, .5] }] },
      { ...note, messages: [{ ...note.messages[0], authorId: 'not-a-profile' }] },
      { ...note, color: [2, 0, 0, 1] }, { ...note, color: [1, 0, 0, 0] },
      { ...note, messages: [{ id: 'message', text: ' ' }] },
      { ...note, messages: [{ id: 'message', text: 'x'.repeat(16385) }] }])
      assert.throws(() => validate(comments([invalid]), schema));
    validate(empty, schema);
    const vectorLayer = settings => ({ ...empty, layers: [{ id: 'vector-layer', behaviour: behaviourRecord('VectorLayerBehaviour', { ...settings }) }] });
    const draft = { width: 2, height: 1, coverage: 'AP8=', shapeId: 'figure' };
    validate(vectorLayer({ shapes: [], brushDraft: null }), schema);
    validate(vectorLayer({ brushDraft: draft }), schema);
    assert.deepEqual(defaults.VectorBrushDraft.frame, [0, 0, 1, 1]);
    const agentFields = JSON.parse(fs.readFileSync(path.join(root, 'Documentation~/AI/agent-fields.schema.json'), 'utf8'));
    const fxEdit = agentFields.$defs.fxEdit;
    for (const op of ['set', 'remove', 'move', 'apply', 'replace']) {
      const content = { op, ...(op === 'move' ? { toIndex: 0 } : {}), ...(op === 'replace' ? { mode: 'Graph' } : {}) };
      for (const selector of [{ index: 0 }, { fxId: 'persistent-fx' }, { index: 0, fxId: 'persistent-fx' }])
        validate({ ...content, ...selector }, fxEdit);
      assert.throws(() => validate(content, fxEdit), `${op} requires an existing effect selector`);
      assert.throws(() => validate({ ...content, fxId: '' }, fxEdit));
    }
    for (const source of [{ sourceIndex: 0 }, { sourceFxId: 'persistent-fx' }, { sourceIndex: 0, sourceFxId: 'persistent-fx' }])
      validate({ op: 'copy', sourceLayer: 'source-layer', index: 1, ...source }, fxEdit);
    assert.throws(() => validate({ op: 'copy', sourceLayer: 'source-layer' }, fxEdit));
    assert.throws(() => validate({ op: 'copy', sourceLayer: 'source-layer', sourceFxId: 'persistent-fx', fxId: 'destination' }, fxEdit));
    validate({ op: 'add', mode: 'Graph', index: 0 }, fxEdit);
    assert.throws(() => validate({ op: 'add', mode: 'Graph', fxId: 'persistent-fx' }, fxEdit));
    validate({ op: 'applyAll' }, fxEdit);
    assert.throws(() => validate({ op: 'applyAll', fxId: 'persistent-fx' }, fxEdit));
    validate({ op: 'set', fxId: 'persistent-fx', parameters: { 'parameter-id': .5, _Other: 1 } }, fxEdit);
    // The schema checks request shape; stack identity agreement and duplicate parameter targets require runtime data.
    const morphDefaults = defaults.MorphGroupLayerBehaviour;
    assert.equal(morphDefaults.visibilityMask, true);
    assert.equal(morphDefaults.preserveStationaryDetails, false, 'Omitted document setting defaults off');
    for (const rule of [agentFields.$defs.morphGroup, schema.$defs.MorphGroupLayerBehaviour]) {
      assert.equal(rule.properties.visibilityMask?.default, true);
      assert.equal(rule.properties.maskBlend?.default, 'Original');
      for (const maskBlend of ['Original', 'SeparateTone', 'NormalizeDetail']) validate({ maskBlend }, rule);
      assert.throws(() => validate({ maskBlend: 'invalid' }, rule));
      for (const visibilityMask of [true, false]) validate({ visibilityMask }, rule);
      assert.throws(() => validate({ visibilityMask: 1 }, rule));
      assert.equal(rule.properties.preserveStationaryDetails?.default, false, 'Stationary detail preservation defaults off in both schemas');
      validate({}, rule);
      for (const preserveStationaryDetails of [true, false]) validate({ preserveStationaryDetails }, rule);
      for (const preserveStationaryDetails of [null, 'true', 1]) assert.throws(() => validate({ preserveStationaryDetails }, rule));
    }
    for (const type of ['MorphAnchor', 'MorphSegment']) {
      const rule = schema.$defs[type];
      assert.equal(defaults[type].radius, 0);
      assert.equal(rule.properties.radius.default, 0);
      validate({}, rule);
      for (const radius of [0, .125, 1]) validate({ radius }, rule);
      for (const radius of [-.001, 1.001, '0.5', null]) assert.throws(() => validate({ radius }, rule));
    }
    assert.equal(defaults.MorphSegment.boundary, false);
    assert.equal(schema.$defs.MorphSegment.properties.boundary.default, false);
    for (const bezier of [true, false]) validate({ bezier, radius: .25, boundary: true }, schema.$defs.MorphSegment);
    assert.throws(() => validate({ boundary: 1 }, schema.$defs.MorphSegment));
    assert.throws(() => validate({ boundary: true }, schema.$defs.MorphAnchor));
    const transition = { fromId: 'A', toId: 'B', anchors: [{ from: [0,0], to: [1,1] }],
      nodes: [{ from: [0,0], to: [1,0] }], segments: [{ startNode: 1, fromEnd: [1,1], toEnd: [1,.5] }] };
    const knots = [[0,0], [1,0], [1,1]].map(position => ({ position }));
    const guide = { from: knots.slice(0,2), to: knots, boundary: true, marks: [[.25,.5]] };
    const pairRule = schema.$defs.MorphTransition;
    validate(transition, pairRule);
    validate({ ...transition, guides: [guide] }, pairRule);
    assert.deepEqual(defaults.MorphTransition.guides, []);
    assert.equal(agentFields.$defs.morphGroup.properties.transitions.items.$ref, 'document.schema.json#/$defs/MorphTransition');
    for (const patch of [{ from: [knots[0]] }, { to: null }, { from: [null,null] }, { radius: 2 },
      { foreground: true }, { marks: [[.5,1]] }, { marks: [[0,.5]] }, { marks: [[.5]] }])
      assert.throws(() => validate({ ...transition, guides: [{ ...guide, ...patch }] }, pairRule));
    const booleanLayer = fields => ({ ...empty, layers: [{ id: 'boolean', behaviour: behaviourRecord('BooleanGroupLayerBehaviour', { ...fields }) }] });
    validate(booleanLayer({}), schema);
    validate(booleanLayer({ style: { fillMode: 'Solid', stroke: true, contours: [] } }), schema);
    assert.throws(() => validate(booleanLayer({ style: { contours: [{ points: [] }] } }), schema));
    assert.equal(defaults.BooleanGroupLayerBehaviour.appearance, 'Group');
    for (const appearance of ['Group', 'Layers']) validate(booleanLayer({ appearance }), schema);
    assert.throws(() => validate(booleanLayer({ appearance: 'Unknown' }), schema));
    for (const booleanOperation of ['Union', 'Subtract', 'Intersect', 'Xor', 'Combine'])
      validate({ ...empty, layers: [{ id: 'operand', booleanOperation, behaviour: behaviourRecord('VectorLayerBehaviour') }] }, schema);
    assert.equal(schema.$defs.VectorBrushDraft.properties.coverage.contentEncoding, 'base64');
    for (const invalid of [{ ...draft, width: 0 }, { ...draft, height: 1025 }, { ...draft, coverage: [0, 255] },
      { ...draft, tolerance: .1 }, { ...draft, expansion: 257 }, { ...draft, shapeId: '' }])
      assert.throws(() => validate(vectorLayer({ brushDraft: invalid }), schema));
    for (const type of ['SDFLayerBehaviour', 'OutlineLayerBehaviour']) for (const mode of ['Contour', 'CornerFit', 'Spring']) {
      const metric = schema.$defs[type].properties.metric;
      assert.equal(metric.default, 'EuclideanAntialiased', 'Experimental modes do not change the default');
      assert(metric.enum.includes(mode), `${mode} is a persisted metric`);
      const document = settings => ({ ...empty, layers: [{ id: 'experimental', behaviour: behaviourRecord(type, { metric: mode, ...settings }) }] });
      validate(document({}), schema);
      if (type === 'SDFLayerBehaviour') {
        for (const encoding of ['Gradient', 'LinearData']) validate(document({ encoding }), schema);
        assert.throws(() => validate(document({ encoding: 'MultiChannelData' }), schema));
      }
    }
    validate({ format: 'whimtex.document', documentVersion: 1, layers: [] }, schema);
    for (const document of [{}, { width: 64 }, { height: 32 }, { outputSrgb: false }])
      validate({ ...empty, document }, schema);
    for (const document of [null, [], 'invalid', 1])
      assert.throws(() => validate({ ...empty, document }, schema));
    for (const kind of ['document', 'fragment', 'layers']) assert.throws(() => validate({ ...empty, kind }, schema));
    assert.equal(schema.properties.kind, undefined);
    assert.throws(() => validate({ ...empty, kind: 1 }, schema));
    assert.throws(() => validate({ ...empty, format: 'whimtex.layers' }, schema));
    assert.throws(() => validate({ ...empty, document: { unknown: 1 } }, schema));
    for (const layers of [null, [null], [{ id: '', behaviour: behaviourRecord('NoiseLayerBehaviour') }]])
      assert.throws(() => validate({ ...empty, layers }, schema));
    for (const width of [0, 16385, 1.5, '8', null])
      assert.throws(() => validate({ ...empty, document: { width } }, schema));
    for (const pixelScale of [.00001, .25, 1, 2.5, 16384])
      validate({ ...empty, document: { pixelScale } }, schema);
    for (const pixelScale of [0, -1, 16385, Infinity, NaN, '2', null])
      assert.throws(() => validate({ ...empty, document: { pixelScale } }, schema));
    const noise = (settings) => ({ ...empty, layers: [{ id: 'fixture', behaviour: behaviourRecord('NoiseLayerBehaviour', { ...settings }) }] });
    for (const settings of [{ scale: '8' }, { scale: 1e40 }, { noiseType: '999' }, { noiseType: 1 },
      { seed: 2.5 }, { seed: 2147483648 }, { offset: [0, '1', 0] }, { offset: [0] }, { offset: [0, 1, 2, 3] }])
      assert.throws(() => validate(noise(settings), schema));
    validate(noise({ offset: [0, 1] }), schema);
    const shape = (settings) => ({ ...empty, layers: [{ id: 'shape', behaviour: behaviourRecord('ShapeLayerBehaviour', { ...settings }) }] });
    const vector = (vectorValue) => ({ ...empty, layers: [{ id: 'vector', behaviour: behaviourRecord('ColorFillLayerBehaviour'),
      fx: [{ id: 'parameter-fixture', name: 'Parameter fixture', active: true, program: { mode: 'Code', draftCodeParameters: [{ type: 'Vector', vectorValue }] } }] }] });
    for (const value of [[1, 2], [1, 2, 3], [1, 2, 3, 4]]) validate(vector(value), schema);
    for (const value of [[1], [1, 2, 3, 4, 5]]) assert.throws(() => validate(vector(value), schema));
    validate(shape({ rectangleCorners: [{ amount: .1 }, { style: 'Bevel', amount: .4 }, {}, {}], edgeMode: 'Step' }), schema);
    validate(shape({ kind: 'Arc', arcThickness: 24, fill: true, fillColor: [1, 0, 0, 1],
      stroke: true, strokeColor: [0, 0, 1, 1], strokeWidth: 3, strokePosition: 'Outside' }), schema);
    for (const strokeJoin of ['Round', 'Miter', 'Bevel']) for (const strokeCap of ['Butt', 'Round', 'Square'])
      validate(shape({ strokeJoin, strokeCap, miterLimit: 4, dashPattern: [3, 2, .01, 2], dashOffset: -2 }), schema);
    validate(shape({ dashPattern: null }), schema);
    for (const fields of [{ strokeJoin: 'Unknown' }, { strokeCap: 'Unknown' }, { miterLimit: .5 },
      { dashPattern: [0, 1] }, { dashPattern: [-1] }, { dashPattern: Array(257).fill(1) }, { dashPatternRelative: false }])
      assert.throws(() => validate(shape(fields), schema));
    for (const arcThickness of ['24', null, [24]]) assert.throws(() => validate(shape({ kind: 'Arc', arcThickness }), schema));
    assert.throws(() => validate(shape({ cornerRoundness: [0, 0, 0, 0] }), schema));
    const color = (value) => ({ ...empty, layers: [{ id: 'color', behaviour: behaviourRecord('ColorFillLayerBehaviour', { storedColor: value }) }] });
    validate(color([1, 2, 3, 4]), schema);
    assert.throws(() => validate(color([1, 2, 3]), schema));
    validate(noise({ scale: 0, scaleY: 0, seed: -2147483648, offset: [-100, 200, 0] }), schema);
    validate(noise({ scale: 2000, warpStrength: -25 }), schema);
    const curve = (key) => ({ ...empty, layers: [{ id: 'curve', behaviour: behaviourRecord('ColorFillLayerBehaviour'),
      fx: [{ id: 'parameter-fixture', name: 'Parameter fixture', active: true, program: { mode: 'Code', draftCodeParameters: [{ type: 'Curve', curveValue: { preWrap: 'Default', postWrap: 'Default', keys: [key] } }] } }] }] });
    validate(curve([0, 1, 'Infinity', '-Infinity', 0.3, 0.3, 'Both']), schema);
    for (const key of [[0, 1, 'NaN', 0, 0, 0, 'None'], [0, 1, 0, 0, 0, 0, '999'], ['Infinity', 1, 0, 0, 0, 0, 'None']])
      assert.throws(() => validate(curve(key), schema));
});

await finish(context);
