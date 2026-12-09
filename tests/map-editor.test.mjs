import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFile, writeFile, mkdir, mkdtemp, rm, readdir } from 'node:fs/promises';
import { join } from 'node:path';
import { tmpdir } from 'node:os';
import { createHash } from 'node:crypto';
import vm from 'node:vm';
import { createProject, validateProject, serializeProject, parseProjectModule, neighbor, terrains, directions, projectGeography } from '../tools/map-editor/project.mjs';
import { geographyFields } from '../anthroprocenia/maps/colossal-earth/anthro-colossal-earth-geography.js';
import { createEditorServer, saveProject } from '../tools/map-editor/server.mjs';
import { loadCatalog } from '../tools/map-editor/catalog.mjs';
import { earthEditorHooks, orderEditorRivers } from '../anthroprocenia/maps/colossal-earth/anthro-colossal-earth-editor.js';
import { wonderAnchors } from '../anthroprocenia/maps/colossal-earth/anthro-colossal-earth-data.js';

const startSQL = await readFile(new URL('../anthroprocenia/maps/colossal-earth/anthro-colossal-earth-coordinates.sql', import.meta.url), 'utf8');
const base = createProject(startSQL);
const values = field => [...new Set(base.tiles.flatMap(tile => Array.isArray(tile[field]) ? tile[field] : tile[field] === null ? [] : [tile[field]]))];
const catalog = {
  terrain: terrains, biome: values('biome'), feature: [...values('feature'), 'FEATURE_REEF'],
  resource: ['RESOURCE_GOLD'], continent: values('continent'), effect: [...values('effects'), 'PLOTEFFECT_BURNED'],
  civilization: [...new Set(base.starts.map(row => row.civilization))],
  wonder: base.wonders.map(row => row.feature), directions,
};
const digest = value => createHash('sha256').update(value).digest('hex');
const relative = join('maps', 'colossal-earth', 'anthro-colossal-earth-editor-map.js');
const emptyModule = serializeProject(null);

test('compiled and saved Colossal Earth maps keep distinct Orinoco and Taino starts on round-trip', async () => {
  const authored = parseProjectModule(await readFile(
    new URL('../anthroprocenia/maps/colossal-earth/anthro-colossal-earth-editor-map.js', import.meta.url), 'utf8'));
  for (const project of [base, authored]) {
    const restored = parseProjectModule(serializeProject(project));
    const starts = ['ORINOCO', 'TAINO'].map(key =>
      restored.starts.filter(start => start.civilization === `CIVILIZATION_ANTHRO_${key}`));
    assert.ok(starts.every(rows => rows.length > 0));
    assert.notDeepEqual(starts[0].map(({ x, y }) => [x, y]), starts[1].map(({ x, y }) => [x, y]));
  }
});

test('complete Earth projects round-trip independently without altering compiled geography', () => {
  validateProject(base, catalog);
  const project = structuredClone(base);
  project.tiles[4000].feature = 'FEATURE_REEF';
  project.tiles[4000].authored.push('feature');
  project.tiles[4000].elevation = 190;
  project.tiles[4000].authored.push('elevation');
  validateProject(project, catalog);
  assert.deepEqual(parseProjectModule(serializeProject(project)), project);
  assert.notEqual(createProject(startSQL).tiles[4000].feature, 'FEATURE_REEF');
  assert.equal(earthEditorHooks(null).mapData, undefined);
  assert.equal(earthEditorHooks(base, wonderAnchors).wonderRows, undefined, 'unchanged wonders retain native defaults and optional-DLC behavior');
  assert.throws(() => parseProjectModule('export const editorMap = executeCode();'), /Unrecognized/);
});

test('project validation rejects broken topology, unknown definitions and malformed tile fields', () => {
  const project = structuredClone(base);
  assert.deepEqual(neighbor(127, 40, 1), { x: 0, y: 40 });
  assert.equal(neighbor(5, 127, 0), null);
  project.rivers = [
    { x: 127, y: 40, toX: 0, toY: 40, direction: directions[1], navigable: false },
    { x: 0, y: 40, toX: 127, toY: 40, direction: directions[4], navigable: true },
  ];
  assert.throws(() => validateProject(project, catalog), /cycle/);
  project.rivers.pop();
  validateProject(project, catalog);
  project.rivers[0].toX = 1;
  assert.throws(() => validateProject(project, catalog), /neighbor/);
  project.rivers = [];
  project.tiles[0].resource = 'RESOURCE_NOT_INSTALLED';
  assert.throws(() => validateProject(project, catalog), /Unknown/);
  project.tiles[0].resource = null;
  project.tiles[0].elevation = 256;
  assert.throws(() => validateProject(project, catalog), /Elevation/);
  project.tiles[0].elevation = null;
  project.tiles[0].authored.push('arbitrary');
  assert.throws(() => validateProject(project, catalog), /authored/);
});

test('geographic assignments round-trip with custom spelling, legacy compatibility and strict placement validation', () => {
  const project = structuredClone(base);
  const land = project.tiles.findIndex(tile => !/COAST|OCEAN|NAVIGABLE_RIVER/.test(tile.terrain));
  const sea = project.tiles.findIndex(tile => /COAST|OCEAN/.test(tile.terrain));
  const mountain = project.tiles.findIndex(tile => /MOUNTAIN/.test(tile.terrain));
  const river = project.rivers[0].y * project.width + project.rivers[0].x;
  for (const field of Object.keys(geographyFields)) {
    const index = ['oceanName', 'seaName', 'gulfName', 'lakeName'].includes(field) ? sea
      : field === 'mountainName' ? mountain : field === 'riverName' ? river : land;
    project.tiles[index][field] = `My ${geographyFields[field]} & Highlands`;
    project.tiles[index].authored.push(field);
  }
  validateProject(project, catalog);
  assert.deepEqual(parseProjectModule(serializeProject(project)), project);
  const tile = project.tiles[land];
  tile.regionName = ' untrimmed ';
  assert.throws(() => validateProject(project, catalog), /trimmed/);
  tile.regionName = 'A'.repeat(121);
  assert.throws(() => validateProject(project, catalog), /120/);
  delete tile.regionName;
  assert.throws(() => validateProject(project, catalog), /missing/);
  tile.regionName = null;
  tile.seaName = 'Sea on dry land'; tile.authored.push('seaName');
  assert.throws(() => validateProject(project, catalog), /water tiles/);
  tile.seaName = null;
  tile.mountainName = 'Range in the sea';
  project.tiles[sea].mountainName = 'Range in the sea'; project.tiles[sea].authored.push('mountainName');
  assert.throws(() => validateProject(project, catalog), /Mountain range names require/);
  validateProject(base, catalog);
});

test('geographic preview shares the native atlas and never mutates the authored project', () => {
  const before = JSON.stringify(base), names = projectGeography(base);
  const britain = Object.entries(names.regionName).find(([, name]) => name === 'Britain');
  assert.ok(britain);
  assert.ok(['Wales', 'England', 'Scotland'].includes(names.subregionName[britain[0]]));
  assert.equal(names.islandName[britain[0]], 'Britain');
  assert.equal(JSON.stringify(base), before);
});

test('runtime river order is downstream-first regardless of paint order', () => {
  const rivers = [
    { x: 0, y: 5, toX: 1, toY: 5 },
    { x: 1, y: 5, toX: 2, toY: 5 },
    { x: 2, y: 5, toX: 3, toY: 5 },
  ];
  assert.deepEqual(orderEditorRivers(rivers, 128), rivers.slice().reverse());
  assert.throws(() => orderEditorRivers([...rivers, { x: 3, y: 5, toX: 0, toY: 5 }], 128), /cyclic/);
});

test('authored overrides call native APIs, warn for illegal decorations and reject illegal resources', async () => {
  const script = (await readFile(new URL('../anthroprocenia/maps/colossal-earth/anthro-colossal-earth-editor.js', import.meta.url), 'utf8'))
    .replace(/^export /gm, '');
  const project = structuredClone(base), tile = project.tiles[4000], calls = [], warnings = [];
  Object.assign(tile, { feature: 'FEATURE_REEF', resource: 'RESOURCE_GOLD', effects: ['PLOTEFFECT_BURNED'],
    biome: 'BIOME_PLAINS', elevation: 211, authored: ['terrain', 'feature', 'resource', 'effects', 'biome', 'elevation'] });
  let valid = true;
  const table = { lookup: type => ({ $index: type }) };
  const ctx = vm.createContext({ Map, Set, console: { log: message => warnings.push(message) },
    GameInfo: { Features: table, Resources: table, Biomes: table, PlotEffects: table },
    GameplayMap: { getElevation: () => 180 }, FeatureTypes: { NO_FEATURE: -1 }, ResourceTypes: { NO_RESOURCE: -1 },
    TerrainBuilder: { canHaveFeatureParam: () => valid, setFeatureType: (...args) => calls.push(['feature', ...args]),
      setTerrainType: (...args) => calls.push(['terrain', ...args]), setBiomeType: (...args) => calls.push(['biome', ...args]) },
    ResourceBuilder: { canHaveResource: () => valid, setResourceType: (...args) => calls.push(['resource', ...args]) },
    MapPlotEffects: { addPlotEffect: (...args) => calls.push(['effect', ...args]) },
  });
  vm.runInContext(script, ctx);
  const hooks = ctx.earthEditorHooks(project);
  hooks.applyTerrain(() => ({ terrain: 'authored-native-terrain', biome: 'default-biome' }));
  hooks.applyFeatures(); hooks.applyResources(); hooks.applyEffects();
  assert.equal(calls.filter(([kind]) => kind === 'feature').length, 2);
  assert.equal(calls.filter(([kind]) => kind === 'resource').length, 2);
  assert.deepEqual(calls.find(([kind]) => kind === 'effect'), ['effect', 4000, 'PLOTEFFECT_BURNED']);
  assert.equal(hooks.biome(32, 31), 'BIOME_PLAINS');
  assert.deepEqual(calls.find(([kind]) => kind === 'terrain'), ['terrain', 32, 31, 'authored-native-terrain']);
  assert.deepEqual(calls.find(([kind]) => kind === 'biome'), ['biome', 32, 31, 'BIOME_PLAINS']);
  assert.equal(hooks.elevations(Array(16384).fill(170))[4000], 211);
  assert.equal(hooks.hasEffects(32, 31), true);
  assert.equal(hooks.hasEffects(31, 31), false);
  valid = false;
  hooks.applyFeatures();
  assert.equal(warnings.length, 1);
  assert.match(warnings[0], /WARNING.*FEATURE_REEF at 32,31.*omitting this decoration/);
  assert.equal(calls.at(-1)[3].Feature, -1, 'a rejected decoration leaves the tile cleared');
  assert.throws(() => hooks.applyResources(), /Native rules reject/);
});

test('automatic feature biomes use native requirements without overriding explicit biomes or terrain', async () => {
  const script = (await readFile(new URL('../anthroprocenia/maps/colossal-earth/anthro-colossal-earth-editor.js', import.meta.url), 'utf8'))
    .replace(/^export /gm, '');
  const project = structuredClone(base), calls = [], warnings = [];
  Object.assign(project.tiles[4000], { terrain: 'TERRAIN_GRASS', biome: 'BIOME_MARINE',
    feature: 'FEATURE_RAINFOREST', authored: ['terrain', 'feature'] });
  Object.assign(project.tiles[4001], { terrain: 'TERRAIN_PLAINS_HILLS',
    feature: 'FEATURE_RAINFOREST', authored: ['terrain', 'feature'] });
  Object.assign(project.tiles[4002], { biome: 'BIOME_DESERT',
    feature: 'FEATURE_PLAINS_FLOODPLAIN_NAVIGABLE', authored: ['feature'] });
  Object.assign(project.tiles[4003], { biome: 'BIOME_PLAINS',
    feature: 'FEATURE_RAINFOREST', authored: ['biome', 'feature'] });
  const table = { lookup: type => ({ $index: type }) };
  const ctx = vm.createContext({ Map, Set, console: { log: message => warnings.push(message) },
    GameInfo: { Biomes: table, Features: table, Feature_ValidBiomes: [
      { FeatureType: 'FEATURE_RAINFOREST', BiomeType: 'BIOME_TROPICAL' },
      { FeatureType: 'FEATURE_PLAINS_FLOODPLAIN_NAVIGABLE', BiomeType: 'BIOME_PLAINS' },
    ] },
    FeatureTypes: { NO_FEATURE: -1 }, GameplayMap: { getElevation: () => 180 },
    TerrainBuilder: { setTerrainType: (...args) => calls.push(['terrain', ...args]),
      setBiomeType: (...args) => calls.push(['biome', ...args]),
      setFeatureType: (...args) => calls.push(['feature', ...args]),
      canHaveFeatureParam: x => x !== 33 && x !== 35 },
  });
  vm.runInContext(script, ctx);
  const hooks = ctx.earthEditorHooks(project);
  assert.equal(hooks.biome(32, 31), 'BIOME_TROPICAL');
  assert.equal(hooks.biome(34, 31), 'BIOME_PLAINS', 'Nile floodplains infer their own biome');
  assert.equal(hooks.biome(35, 31), 'BIOME_PLAINS', 'explicit biome choices remain authoritative');
  hooks.applyTerrain(([type]) => ({ terrain: type, biome: 'BIOME_GRASSLAND' }));
  assert.deepEqual(calls.find(([kind, x]) => kind === 'biome' && x === 32),
    ['biome', 32, 31, 'BIOME_TROPICAL']);
  assert.deepEqual(calls.find(([kind, x]) => kind === 'terrain' && x === 33),
    ['terrain', 33, 31, 'TERRAIN_PLAINS_HILLS']);
  hooks.applyFeatures();
  assert.equal(warnings.length, 2);
  assert.ok(calls.some(([kind, x, , params]) => kind === 'feature' && x === 32 && params.Feature === 'FEATURE_RAINFOREST'));
});

async function fixture(t) {
  const root = await mkdtemp(join(tmpdir(), 'anthro-editor-test-'));
  t.after(() => rm(root, { recursive: true, force: true }));
  const options = { sourceDirectory: join(root, 'source'), installedDirectory: join(root, 'installed'),
    backupDirectory: join(root, 'backups'), baseProject: base, catalog, isGameRunning: async () => false };
  for (const directory of [options.sourceDirectory, options.installedDirectory]) {
    await mkdir(join(directory, 'maps', 'colossal-earth'), { recursive: true });
    await mkdir(join(directory, 'ui', 'geography'), { recursive: true });
    await writeFile(join(directory, 'ui', 'geography', 'anthroprocenia-geography.js'), 'fixture integration');
    await writeFile(join(directory, relative), emptyModule);
    for (const file of ['anthroprocenia.modinfo', ...['map', 'generation', 'editor', 'data', 'geography', 'hierarchy', 'geography-data', 'source']
      .map(name => join('maps', 'colossal-earth', `anthro-colossal-earth-${name}.js`))]) {
      await writeFile(join(directory, file), 'fixture integration');
    }
  }
  return options;
}

test('Save Changes backs up the old project and verifies both source and installed map; stale writes are rejected', async t => {
  const options = await fixture(t), project = structuredClone(base);
  project.name = 'Edited Earth';
  const tile = project.tiles.find(tile => !/COAST|OCEAN/.test(tile.terrain));
  tile.subregionName = 'Saved custom subregion'; tile.authored.push('subregionName');
  const result = await saveProject({ project, revision: digest(emptyModule) }, options);
  assert.equal(await readFile(join(result.backup, 'source-editor-map.js'), 'utf8'), emptyModule);
  assert.equal(JSON.parse(await readFile(join(result.backup, 'project.json'), 'utf8')).tiles.length, 16384);
  const saved = await readFile(join(options.sourceDirectory, relative), 'utf8');
  assert.equal(await readFile(join(options.installedDirectory, relative), 'utf8'), saved);
  assert.equal(result.revision, digest(saved));
  assert.deepEqual(parseProjectModule(saved), project);
  await assert.rejects(saveProject({ project, revision: digest(emptyModule) }, options), /changed on disk/);
  assert.equal((await readdir(options.backupDirectory)).length, 1);
});

test('Save Changes refuses a running game or mismatched installation without changing files', async t => {
  const options = await fixture(t), payload = { project: base, revision: digest(emptyModule) };
  await assert.rejects(saveProject(payload, { ...options, isGameRunning: async () => true }), /Close Civilization/);
  await writeFile(join(options.installedDirectory, 'anthroprocenia.modinfo'), 'old install');
  await assert.rejects(saveProject(payload, options), /differs from source/);
  assert.equal(await readFile(join(options.sourceDirectory, relative), 'utf8'), emptyModule);
});

test('loopback API rejects foreign origins and unauthorized writes and serves complete projects', async t => {
  const options = await fixture(t), server = createEditorServer(options);
  await new Promise(resolve => server.listen(0, '127.0.0.1', resolve));
  t.after(() => new Promise(resolve => { server.close(resolve); server.closeAllConnections(); }));
  const url = `http://127.0.0.1:${server.address().port}`;
  assert.equal((await fetch(`${url}/api/project`, { headers: { Origin: 'https://example.invalid' } })).status, 403);
  assert.equal((await fetch(`${url}/api/save`, { method: 'POST' })).status, 403);
  const project = await (await fetch(`${url}/api/project`)).json();
  assert.equal(project.project.tiles.length, 16384);
  assert.ok(Object.values(project.geography.subregionName).includes('England'));
  assert.equal((await fetch(`${url}/geography.mjs`)).status, 200);
  const { token } = await (await fetch(`${url}/api/session`)).json();
  const result = await fetch(`${url}/api/save`, { method: 'POST',
    headers: { 'Content-Type': 'application/json', 'X-Editor-Token': token }, body: JSON.stringify(project) });
  assert.equal(result.status, 200);
  assert.ok((await result.json()).backup);
});

test('catalogue includes native DLC wonders and effects declared without Types rows but excludes feature classes', async t => {
  const root = await mkdtemp(join(tmpdir(), 'anthro-editor-catalog-'));
  t.after(() => rm(root, { recursive: true, force: true }));
  const data = join(root, 'Base', 'modules', 'base-standard', 'data');
  await mkdir(data, { recursive: true });
  const definitions = Array.from({ length: 11 }, (_, i) =>
    `<Row Type="FEATURE_TEST_${i}" Kind="KIND_FEATURE"/><Row Type="RESOURCE_TEST_${i}" Kind="KIND_RESOURCE"/>`).join('');
  await writeFile(join(data, 'terrain.xml'), `<Database><Types>${definitions}<Row Type="FEATURE_CLASS_WET" Kind="KIND_FEATURE_CLASS"/></Types>
    <PlotEffects><Row PlotEffectType="PLOTEFFECT_TEST_EFFECT"/></PlotEffects></Database>`);
  const dlc = join(root, 'DLC', 'example', 'modules', 'data');
  await mkdir(dlc, { recursive: true });
  await writeFile(join(dlc, 'wonders.xml'), '<Database><Types><Row Type="FEATURE_TEST_WONDER" Kind="KIND_FEATURE"/></Types><Feature_NaturalWonders><Row FeatureType="FEATURE_TEST_WONDER"/></Feature_NaturalWonders></Database>');
  const result = await loadCatalog(root, join(root, 'mod'), base);
  assert.ok(result.wonder.includes('FEATURE_TEST_WONDER'));
  assert.ok(result.effect.includes('PLOTEFFECT_TEST_EFFECT'));
  assert.ok(!result.feature.includes('FEATURE_CLASS_WET'));
});
