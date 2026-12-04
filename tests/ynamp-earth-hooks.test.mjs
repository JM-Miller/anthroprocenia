import { test } from 'node:test';
import assert from 'node:assert/strict';
import { mkdtemp, mkdir, writeFile, readFile, rm } from 'node:fs/promises';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { execFileSync } from 'node:child_process';

const helper = fileURLToPath(new URL('../tools/patch-ynamp-earth.ps1', import.meta.url));
const quote = value => `'${value.replaceAll("'", "''")}'`;
const pipeline = `let importedRiverPlan = null;
    if (mapName === 'GiantEarth' && mapType === 'CIV6') {
        importedRiverPlan = 'legacy-river';
    }
    if (mapName === 'GiantEarth') {
        paintGiantEarthContinents(importedMap, iWidth, iHeight);
    }
    return importedRiverPlan;`;

test('YnAMP hooks are idempotent and preserve the original pipeline unless explicit callbacks are supplied', async () => {
  const directory = await mkdtemp(join(tmpdir(), 'anthro-earth-hooks-'));
  try {
    const root = join(directory, 'ynamp'), maps = join(root, 'modules', 'maps');
    await mkdir(join(maps, 'giant-earth-map'), { recursive: true });
    await writeFile(join(root, 'modules', 'ynamp.modinfo'), '<Mod id="ged-ynamp" version="1"/>');
    await writeFile(join(maps, 'giant-earth-map', 'giant-earth-rivers.js'), 'export const present = true;');
    const target = join(maps, 'ynamp-map-loading.js');
    await writeFile(target, pipeline);
    execFileSync('powershell', ['-NoProfile', '-Command',
      `. ${quote(helper)}; $p=Get-AnthroEarthCompatibilityPatch -ModsRoot ${quote(directory)}; ` +
      `if(-not $p.Changed){throw 'Missing patch'}; [IO.File]::WriteAllBytes($p.Path,$p.Bytes); ` +
      `$second=Get-AnthroEarthCompatibilityPatch -ModsRoot ${quote(directory)}; if($second.Changed){throw 'Not idempotent'}`],
    { encoding: 'utf8' });
    const patched = await readFile(target, 'utf8');
    const run = Function('mapName', 'mapType', 'genParameters', 'importedMap', 'iWidth', 'iHeight',
      'paintGiantEarthContinents', patched);
    let legacyPaints = 0, customPaints = 0;
    assert.equal(run('GiantEarth', 'CIV6', undefined, [], 180, 94, () => { legacyPaints++; }), 'legacy-river');
    assert.equal(legacyPaints, 1);
    const plan = { rivers: [] };
    assert.equal(run('AnthroColossalEarth', 'CIV6', {
      prepareRivers: () => plan, paintContinents: () => { customPaints++; },
    }, [], 128, 128, () => { legacyPaints++; }), plan);
    assert.equal(customPaints, 1);
    assert.equal(legacyPaints, 1);
  } finally { await rm(directory, { recursive: true, force: true }); }
});

test('unknown YnAMP layouts fail before changing any source bytes', async () => {
  const directory = await mkdtemp(join(tmpdir(), 'anthro-earth-hooks-'));
  try {
    const root = join(directory, 'ynamp'), maps = join(root, 'modules', 'maps');
    await mkdir(join(maps, 'giant-earth-map'), { recursive: true });
    await writeFile(join(root, 'ynamp.modinfo'), '<Mod id="ged-ynamp" version="1"/>');
    await writeFile(join(maps, 'giant-earth-map', 'giant-earth-rivers.js'), '');
    const target = join(maps, 'ynamp-map-loading.js'), original = 'differentGenerationPipeline();';
    await writeFile(target, original);
    assert.throws(() => execFileSync('powershell', ['-NoProfile', '-Command',
      `$ErrorActionPreference='Stop'; . ${quote(helper)}; Get-AnthroEarthCompatibilityPatch -ModsRoot ${quote(directory)}`],
    { encoding: 'utf8', stdio: 'pipe' }), /Unrecognized YnAMP generation pipeline/);
    assert.equal(await readFile(target, 'utf8'), original);
  } finally { await rm(directory, { recursive: true, force: true }); }
});
