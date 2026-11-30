import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

// These indexes are derived from scenario metadata. Curated profiles are left intact.
export function syncCatalogIndexes(catalog) {
    const changed = [];
    const feature = scenario => scenario.file.startsWith('Tests~/Cases/')
        ? scenario.file.split('/')[2].toLowerCase() : 'runner';
    for (const scenario of catalog.scenarios) {
        const group = feature(scenario);
        if (!scenario.groups.includes(group)) {
            scenario.groups.push(group);
            changed.push('group: ' + scenario.id + ' → ' + group);
        }
    }
    const filters = new Map([
        ['regressions', s => s.category === 'regression'],
        ['source-guards', s => s.category === 'source-guard'],
        ['runner', s => s.category === 'runner'],
        ['diagnostics', s => s.category === 'diagnostic'],
        ['verify', s => s.category !== 'diagnostic'],
        ['node', s => s.runner === 'node' && !s.requiresUnity && s.effects.length === 0]
    ]);
    for (const group of new Set(catalog.scenarios.map(feature))) {
        if (group === 'runner') continue;
        filters.set(group === 'compatibility' ? 'compatibility-files' : group,
            s => feature(s) === group && s.category !== 'diagnostic');
    }
    for (const [name, filter] of filters) {
        const expected = catalog.scenarios.filter(filter).map(s => s.id);
        if (JSON.stringify(catalog.profiles[name]) !== JSON.stringify(expected)) {
            catalog.profiles[name] = expected;
            changed.push('profile: ' + name + ' (' + expected.length + ')');
        }
    }
    return changed;
}

if (process.argv[1] && path.resolve(process.argv[1]) === fileURLToPath(import.meta.url)) {
    const args = process.argv.slice(2);
    if (args.length > 1 || args.some(arg => arg !== '--check' && arg !== '--write'))
        throw Error('Usage: node Tests~/scripts/sync-test-catalog.mjs [--check|--write]');
    const file = new URL('./test-catalog.json', import.meta.url);
    const catalog = JSON.parse(fs.readFileSync(file, 'utf8'));
    const changed = syncCatalogIndexes(catalog);
    if (changed.length && args[0] === '--write')
        fs.writeFileSync(file, JSON.stringify(catalog, null, 2) + '\n');
    console.log(changed.length ? changed.join('\n') : 'Catalog indexes are current.');
    if (changed.length && args[0] !== '--write') process.exitCode = 1;
}
