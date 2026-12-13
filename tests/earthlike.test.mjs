import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFile } from 'node:fs/promises';
import { existsSync } from 'node:fs';
import vm from 'node:vm';
import { assertTopology, flood } from './earthlike-assertions.mjs';
import { coastalMountainPlots } from '../anthroprocenia/maps/coastal-mountain-buffer.js';
import { planEarthlikeStarts, earthlikeHomeland, assignEarthlikeHomelands } from '../anthroprocenia/maps/earthlike-starts.js';
import { ensureEarthlikeFeatures } from '../anthroprocenia/maps/earthlike-features.js';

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
    earthlikeTopology = { oceanSeparators: new Set([0, 128]) };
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
      isWater: (x, y) => x === 6 && y === 5, isNavigableRiver: () => false, getTerrainType: () => 1 },
    coastalMountainPlots, g_HillTerrain: 4, g_OceanTerrain: 1,
    TerrainBuilder: { setTerrainType: (x, y, terrain) => {
      assert.deepEqual([x, y, terrain], [5, 5, 4]);
      coastalMountain = false; calls.push('coastal-hill');
    } },
    GameInfo: { Maps: { lookup: () => ({}) } }, Configuration: { getMapValue: () => 'SEA_LEVEL_HIGH' },
    GenerationContext: class { phases = 4294967295; }, GenerationPhases: { Resources: 2048, Snow: 1024 },
    generateSnow: () => calls.push('snow'),
    finalizeEarthlikeFeatures: () => calls.push('feature-coverage'),
    generateResources: () => calls.push('resources'),
    assignEarthlikeHomelands: (width, height, starts) => {
      assert.deepEqual([width, height], [128, 128]); calls.push('homelands'); return starts;
    },
    Players: { getAliveMajorIds: () => [0, 1] }, StartPositioner: { getPlotFertilityForCoord: (x, y) => x + y + 3 },
    generateMapFeatures: async (value, context) => {
      assert.equal(value, hex); assert.equal(context.phases & (2048 | 1024), 0);
      await Promise.resolve(); calls.push('features');
    },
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
    'feature-coverage', 'snow', 'resources', 'fertility/duplicate-cluster', 'areas', 'starts', 'homelands',
    'discoveries', 'fertility/duplicate-cluster', 'advanced']);
  const manifest = await readFile(new URL('anthroprocenia.modinfo', root), 'utf8');
  assert.match(manifest, /<MapGenScripts>\s*<Item>maps\/anthro-duplicate-starts.js<\/Item>/);
  assert.doesNotMatch(source, /import .*anthro-duplicate-starts/);
  assert.doesNotMatch(source, /MapName|generateYnAMP|colossal-earth/);
});

test('historical homelands choose the closest scaled, wrapped, unoccupied legal land', () => {
  for (const [width, height] of [[60, 38], [128, 128]]) {
    const homelands = { TEST: [-179, 20], OTHER: [15, 40] };
    const players = [{ id: 2, civilization: 'CIVILIZATION_TEST' },
      { id: 1, civilization: 'CIVILIZATION_TEST', human: true },
      { id: 3, civilization: 'CIVILIZATION_OTHER' }];
    const valid = plot => plot % 7 === 0;
    const starts = planEarthlikeStarts(players, width, height, valid, plot => plot % 11, homelands);
    const occupied = new Set();
    for (const id of [1, 2, 3]) {
      const player = players.find(player => player.id === id);
      const target = earthlikeHomeland(...homelands[player.civilization.replace('CIVILIZATION_', '')], width, height);
      const distance = plot => {
        const dx = Math.abs(plot % width - target.x);
        return Math.hypot(Math.min(dx, width - dx), Math.floor(plot / width) - target.y);
      };
      const plot = starts.get(id);
      assert.ok(valid(plot) && !occupied.has(plot));
      for (let candidate = 0; candidate < width * height; candidate++) {
        if (valid(candidate) && !occupied.has(candidate)) assert.ok(distance(plot) <= distance(candidate));
      }
      occupied.add(plot);
    }
    assert.deepEqual(starts, planEarthlikeStarts(players.reverse(), width, height, valid, plot => plot % 11, homelands));
  }
  assert.throws(() => planEarthlikeStarts([{ id: 0, civilization: 'UNKNOWN' }], 60, 38, () => true, () => 0), /no historical homeland/);
  assert.throws(() => planEarthlikeStarts([{ id: 0, civilization: 'CIVILIZATION_ROME' }], 60, 38, () => false, () => 0), /no unoccupied legal homeland/);
});

test('disabling historical homelands preserves the native start assignments', () => {
  const previous = globalThis.Configuration;
  try {
    for (const disabled of [false, 0, '0']) {
      globalThis.Configuration = { getMapValue: () => disabled };
      const starts = [23, 27];
      assert.equal(assignEarthlikeHomelands(60, 38, starts), starts);
    }
  } finally { globalThis.Configuration = previous; }
});

test('feature completion preserves existing features and wonders, adapts legal habitats, and refuses impossible grants', () => {
  const features = [
    { FeatureType: 'FOREST', $index: 1, PlacementClass: 'SCATTER' },
    { FeatureType: 'LOTUS', $index: 2, PlacementClass: 'IN_LAKE' },
    { FeatureType: 'FLOODPLAIN', $index: 3, PlacementClass: 'RIVERMOUTH' },
    { FeatureType: 'WONDER', $index: 4 },
    { FeatureType: 'REEF', $index: 5, NoLake: true, MinLatitude: 55, MaxLatitude: 90 },
  ];
  const tiles = [
    { feature: 1, terrain: 'TERRAIN_FLAT', biome: 'GRASS', latitude: 20 },
    { feature: 4, terrain: 'TERRAIN_FLAT', biome: 'GRASS', latitude: 20 },
    { feature: -1, terrain: 'TERRAIN_COAST', biome: 'MARINE', lake: true, latitude: 60 },
    { feature: -1, terrain: 'TERRAIN_NAVIGABLE_RIVER', biome: 'PLAINS', latitude: 20 },
    { feature: -1, terrain: 'TERRAIN_COAST', biome: 'MARINE', latitude: 60 },
  ];
  const terrains = [{ FeatureType: 'LOTUS', TerrainType: 'TERRAIN_COAST' },
    { FeatureType: 'FLOODPLAIN', TerrainType: 'TERRAIN_NAVIGABLE_RIVER' },
    { FeatureType: 'REEF', TerrainType: 'TERRAIN_COAST' }];
  const biomes = [{ FeatureType: 'FLOODPLAIN', BiomeType: 'DESERT' }];
  const api = {
    noFeature: -1, feature: plot => tiles[plot].feature, wonder: plot => tiles[plot].feature === 4,
    resource: () => false, isWonder: type => type === 'WONDER', mountain: () => false,
    water: plot => tiles[plot].terrain === 'TERRAIN_COAST', lake: plot => !!tiles[plot].lake,
    latitude: plot => tiles[plot].latitude,
    river: () => true, nearRiver: () => true, coastal: () => true,
    terrain: plot => tiles[plot].terrain, biome: plot => tiles[plot].biome,
    setTerrain: (plot, value) => { tiles[plot].terrain = value; },
    setBiome: (plot, value) => { tiles[plot].biome = value; },
    canHave: (plot, feature) => feature !== 3 || tiles[plot].biome === 'DESERT',
    setFeature: (plot, value) => { tiles[plot].feature = value; },
  };
  assert.equal(ensureEarthlikeFeatures(5, 1, features, terrains, biomes, api), 3);
  assert.deepEqual(tiles.map(tile => tile.feature), [1, 4, 2, 3, 5]);
  assert.equal(tiles[3].terrain, 'TERRAIN_NAVIGABLE_RIVER', 'river terrain is preserved');
  assert.equal(ensureEarthlikeFeatures(5, 1, features, terrains, biomes, api), 0);
  tiles[3].feature = -1; tiles[3].biome = 'PLAINS'; api.canHave = () => false;
  assert.throws(() => ensureEarthlikeFeatures(5, 1, features, terrains, biomes, api), /no legal habitat.*FLOODPLAIN/);
  assert.equal(tiles[3].biome, 'PLAINS', 'failed adaptations are restored');
  api.canHave = () => true; api.setFeature = () => {};
  assert.throws(() => ensureEarthlikeFeatures(5, 1, features, terrains, biomes, api), /native feature grant failed/);
});

const nativeTerrain = String.raw`C:\Program Files (x86)\Steam\steamapps\common\Sid Meier's Civilization VII\Base\modules\base-standard\data\terrain.xml`;
test('every native ordinary feature is represented, including all ten floodplains and freshwater lotus', {
  skip: !existsSync(nativeTerrain),
}, async () => {
  const xml = await readFile(nativeTerrain, 'utf8');
  const rows = table => Array.from(xml.match(new RegExp(`<${table}>([\\s\\S]*?)<\\/${table}>`))[1].matchAll(/<Row\b([^>]+)\/>/g),
    match => Object.fromEntries(Array.from(match[1].matchAll(/(\w+)="([^"]*)"/g), value =>
      [value[1], value[2] === 'true' ? true : value[2] === 'false' ? false : value[2]])));
  const features = rows('Features').map((row, $index) => ({ ...row, $index }));
  const terrains = rows('Feature_ValidTerrains'), biomes = rows('Feature_ValidBiomes');
  const wonders = new Set(rows('Feature_NaturalWonders').map(row => row.FeatureType));
  const featureIndex = type => features.find(row => row.FeatureType === type).$index;
  const tiles = Array.from({ length: 160 }, (_, plot) => ({
    feature: plot === 0 ? featureIndex('FEATURE_ULURU') :
      plot >= 100 && plot < 110 ? featureIndex('FEATURE_PLAINS_FLOODPLAIN_NAVIGABLE') : -1,
    terrain: plot < 100 ? 'TERRAIN_FLAT' : plot < 110 ? 'TERRAIN_NAVIGABLE_RIVER' :
      plot < 130 ? 'TERRAIN_COAST' : plot < 150 ? 'TERRAIN_OCEAN' : 'TERRAIN_MOUNTAIN',
    biome: plot < 110 || plot >= 150 ? 'BIOME_PLAINS' : 'BIOME_MARINE',
  }));
  const api = {
    noFeature: -1, feature: plot => tiles[plot].feature,
    wonder: plot => plot === 0, resource: () => false, isWonder: type => wonders.has(type),
    mountain: plot => tiles[plot].terrain === 'TERRAIN_MOUNTAIN',
    water: plot => ['TERRAIN_COAST', 'TERRAIN_OCEAN'].includes(tiles[plot].terrain),
    lake: plot => plot === 110, latitude: plot => plot % 2 ? 70 : 20,
    coastal: () => true, river: plot => plot < 110, nearRiver: plot => plot < 100,
    terrain: plot => tiles[plot].terrain, biome: plot => tiles[plot].biome,
    setTerrain: (plot, value) => { tiles[plot].terrain = value; },
    setBiome: (plot, value) => { tiles[plot].biome = value; },
    setFeature: (plot, value) => { tiles[plot].feature = value; },
    canHave: (plot, feature) => {
      const type = features[feature].FeatureType, tile = tiles[plot];
      const allowedTerrain = terrains.filter(row => row.FeatureType === type);
      const allowedBiome = biomes.filter(row => row.FeatureType === type);
      return tile.feature === -1 &&
        (!allowedTerrain.length || allowedTerrain.some(row => row.TerrainType === tile.terrain)) &&
        (!allowedBiome.length || allowedBiome.some(row => row.BiomeType === tile.biome));
    },
  };
  ensureEarthlikeFeatures(160, 1, features, terrains, biomes, api);
  const placed = new Set(tiles.map(tile => tile.feature));
  const ordinary = features.filter(row => !wonders.has(row.FeatureType));
  assert.equal(ordinary.filter(row => row.FeatureType.includes('FLOODPLAIN')).length, 10);
  assert.ok(ordinary.every(row => placed.has(row.$index)), 'exact native ordinary feature coverage');
  assert.equal(tiles[110].feature, featureIndex('FEATURE_LOTUS'));
  assert.equal(tiles.filter(tile => tile.feature >= 0 && wonders.has(features[tile.feature].FeatureType)).length, 1);
  for (const tile of tiles) if (tile.feature >= 0 && !wonders.has(features[tile.feature].FeatureType)) {
    const type = features[tile.feature].FeatureType;
    const terrain = terrains.filter(row => row.FeatureType === type), biome = biomes.filter(row => row.FeatureType === type);
    assert.ok(!terrain.length || terrain.some(row => row.TerrainType === tile.terrain));
    assert.ok(!biome.length || biome.some(row => row.BiomeType === tile.biome));
  }
});
