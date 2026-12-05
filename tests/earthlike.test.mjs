import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFile } from 'node:fs/promises';
import vm from 'node:vm';
import { assertTopology, flood } from './earthlike-assertions.mjs';
import { coastalMountainPlots } from '../anthroprocenia/maps/coastal-mountain-buffer.js';

const root = new URL('../anthroprocenia/', import.meta.url);
const source = await readFile(new URL('maps/earthlike-geometry.js', root), 'utf8');
const geometry = vm.createContext({});
vm.runInContext(source.replace(/^export /gm, ''), geometry);
const { createEarthlikeLayout, sculptEarthlike, repairEarthlikeSeas, repairEarthlikeLakes,
  earthlikeNeighbors, earthlikeLandAt } = geometry;
const types = { coast: 2, ocean: 1, flat: 3, isLand: value => value >= 3 };
function fixture(seed, width = 128, height = 128, seaLevel) {
  const layout = createEarthlikeLayout(width, height, seed, seaLevel);
  const native = Array.from({ length: width * height }, (_, i) => ({ terrainType: i % 11 === 0 ? 5 : 3 }));
  return sculptEarthlike(layout, native, (x, y) => ({ id: Math.floor(x / 2) + Math.floor(y / 2) * 64 }), types);
}

for (const [width, height] of [[128, 128], [60, 38]]) {
  for (const seed of [1, 7, 42, 20261201, 2147483646]) {
    test(`${width}x${height}, seed ${seed}: six Earth-shaped continents, connected isthmuses, coastal chains and ocean outlets`, () => {
      const map = fixture(seed, width, height);
      assert.deepEqual(map, fixture(seed, width, height), 'same seed is repeatable');
      const neighbors = plot => Array.from(earthlikeNeighbors(plot, width, height));
      assertTopology(map, neighbors);
      assert.ok(map.terrain.some(value => value === 5), 'native relief survives');
      const landCount = map.terrain.filter(types.isLand).length;
      assert.ok(landCount > width * height * 0.25 && landCount < width * height * 0.48);
      for (let id = 1; id <= 6; id++) {
        const plots = map.subgroups.flatMap((child, plot) => child === id && types.isLand(map.terrain[plot]) ? [plot] : []);
        assert.equal(flood(plots[0], plot => map.subgroups[plot] === id && types.isLand(map.terrain[plot]), neighbors).size,
          plots.length, 'each pure subgroup is a retained connected mainland');
      }
    });
  }
}

test('continental hearts and major oceans retain recognizable Earth positions across seeds', () => {
  const maps = [1, 7, 42, 20261201, 2147483646].map(seed => fixture(seed));
  for (const map of maps) {
    for (const [id, x, y] of [[1,0.24,0.84],[2,0.34,0.36],[3,0.57,0.78],
      [4,0.77,0.84],[5,0.54,0.46],[6,0.86,0.28]]) {
      const plot = Math.round(y * 128) * 128 + Math.round(x * 128);
      assert.equal(map.subgroups[plot], id, `continental heart ${id}`);
      assert.ok(types.isLand(map.terrain[plot]));
    }
    for (const [x, y] of [[0.08,0.5],[0.42,0.6],[0.72,0.3],[0.5,0.08]]) {
      assert.ok(!types.isLand(map.terrain[Math.round(y * 128) * 128 + Math.round(x * 128)]),
        'Pacific, Atlantic, Indian and Southern ocean corridors remain open');
    }
    const south = id => Math.min(...map.subgroups.flatMap((child, plot) => child === id ? [Math.floor(plot / 128)] : []));
    assert.ok(south(2) < south(5) && south(2) < south(6), 'South America tapers farther south than Africa or Australia');
  }
});

test('sea level controls land fraction and native Voronoi cells materially affect coasts', () => {
  const counts = ['SEA_LEVEL_HIGH', 'SEA_LEVEL_STANDARD', 'SEA_LEVEL_LOW'].map(level =>
    fixture(44, 128, 128, level).terrain.filter(types.isLand).length);
  assert.ok(counts[0] < counts[1] && counts[1] < counts[2]);
  const layout = createEarthlikeLayout(128, 128, 33);
  let differences = 0;
  for (let y = 0; y < 128; y++) for (let x = 0; x < 128; x++) {
    if (earthlikeLandAt(layout, x, y, 1) !== earthlikeLandAt(layout, x, y, 200)) differences++;
  }
  assert.ok(differences > 40);
  assert.notDeepEqual(fixture(1).terrain, fixture(7).terrain);
  assert.throws(() => createEarthlikeLayout(59, 38, 1), /at least 60 x 38/);
  assert.throws(() => createEarthlikeLayout(60, 37, 1), /at least 60 x 38/);
});

test('all sea levels preserve continental connections across small-map seed variation', () => {
  const width = 60, height = 38;
  const neighbors = plot => Array.from(earthlikeNeighbors(plot, width, height));
  for (const seaLevel of ['SEA_LEVEL_HIGH', 'SEA_LEVEL_STANDARD', 'SEA_LEVEL_LOW']) {
    for (let seed = 0; seed < 16; seed++) {
      try { assertTopology(fixture(seed, width, height, seaLevel), neighbors); }
      catch (error) { throw new Error(`${seaLevel}, seed ${seed}: ${error.message}`, { cause: error }); }
    }
  }
});

test('native enclosed lakes become coastal seas without cutting protected landmarks', () => {
  const width = 128, height = 128, neighbors = plot => Array.from(earthlikeNeighbors(plot, width, height));
  const terrain = new Array(width * height).fill(types.flat);
  for (let x = 0; x < width; x++) terrain[x] = types.ocean;
  const protectedLand = new Set(Array.from({ length: 25 }, (_, x) => 25 * width + 50 + x));
  terrain[50 * width + 60] = types.ocean;
  terrain[50 * width + 61] = types.coast;
  const result = repairEarthlikeSeas(terrain, width, height, types.coast, types.ocean, types.isLand, protectedLand);
  assert.equal(result.length, 1);
  for (const plot of protectedLand) assert.equal(terrain[plot], types.flat);
  assert.ok(flood(60 + 50 * width, plot => terrain[plot] === types.coast, neighbors).has(result[0].path.at(-1)));
  assert.equal(terrain[60 + 50 * width], types.coast);
});

test('native lakes that sever a mainland are omitted rather than detaching its land', () => {
  const map = fixture(42);
  const neighbors = plot => Array.from(earthlikeNeighbors(plot, 128, 128));
  const terrain = [...map.terrain];
  const peninsula = map.subgroups.findIndex((id, plot) => id === 4 && !map.protectedLand.has(plot) &&
    neighbors(plot).every(next => map.subgroups[next] === 4 && !map.protectedLand.has(next)));
  assert.ok(peninsula >= 0);
  for (const next of neighbors(peninsula)) terrain[next] = types.coast;
  const repaired = repairEarthlikeLakes(terrain, map, types);
  assert.equal(repaired.rejected, 1);
  assertTopology(map, neighbors, repaired.terrain);
  assert.ok(neighbors(peninsula).every(plot => types.isLand(repaired.terrain[plot])));
});

test('entry point preserves upstream completion order and awaits feature generation', async () => {
  const source = await readFile(new URL('maps/anthro-earthlike-voronoi.js', root), 'utf8');
  const calls = [], handlers = new Map(), hex = {};
  let coastalMountain = true;
  class MapStub {
    init() { calls.push('init'); }
    setSelectedVariantKey(...args) { calls.push(args.join(':')); }
    setPrimaryMapSetting() { calls.push('players'); }
    simulate() { calls.push('simulate'); }
    getHexTiles() { return hex; }
    createMajorPlayerAreas(fertility) {
      assert.equal(fertility({ coord: { x: 2, y: 3 } }), 8);
      calls.push('areas');
    }
  }
  const context = vm.createContext({
    VoronoiEarthlike: MapStub, commonRequestMapData: ctor => ctor,
    engine: { on: (name, callback) => handlers.set(name, callback) },
    GameplayMap: { getGridWidth: () => 128, getGridHeight: () => 128, getMapSize: () => 7,
      isMountain: (x, y) => coastalMountain && x === 5 && y === 5,
      isWater: (x, y) => x === 6 && y === 5, isNavigableRiver: () => false },
    coastalMountainPlots, g_HillTerrain: 4,
    TerrainBuilder: { setTerrainType: (x, y, terrain) => {
      assert.deepEqual([x, y, terrain], [5, 5, 4]);
      coastalMountain = false; calls.push('coastal-hill');
    } },
    GameInfo: { Maps: { lookup: () => ({}) } }, Configuration: { getMapValue: () => 'SEA_LEVEL_HIGH' },
    Players: { getAliveMajorIds: () => [0, 1] }, StartPositioner: { getPlotFertilityForCoord: (x, y) => x + y + 3 },
    generateMapFeatures: async value => { assert.equal(value, hex); await Promise.resolve(); calls.push('features'); },
    assignStartPositionsFromHexMap: value => { assert.equal(value, hex); calls.push('starts'); return [11, 12]; },
    generateDiscoveries: () => calls.push('discoveries'), g_PolarWaterRows: 2,
    FertilityBuilder: { recalculate: () => calls.push('fertility/duplicate-cluster') },
    assignAdvancedStartRegions: () => calls.push('advanced'),
  });
  vm.runInContext(source.replace(/^import .*;\r?\n/gm, '').replace(/^export /gm, ''), context);
  assert.equal(handlers.get('RequestMapInitData'), MapStub);
  await handlers.get('GenerateMap')();
  assert.equal(coastalMountain, false, 'native finalization must not leave a mountain on the shore');
  assert.deepEqual(calls, ['Sea Level:High', 'init', 'players', 'simulate', 'features', 'coastal-hill',
    'fertility/duplicate-cluster', 'areas', 'starts', 'discoveries', 'fertility/duplicate-cluster', 'advanced']);
  const manifest = await readFile(new URL('anthroprocenia.modinfo', root), 'utf8');
  assert.match(manifest, /<MapGenScripts>\s*<Item>maps\/anthro-duplicate-starts.js<\/Item>/);
  assert.doesNotMatch(source, /import .*anthro-duplicate-starts/);
  assert.doesNotMatch(source, /MapName|generateYnAMP|colossal-earth/);
});
