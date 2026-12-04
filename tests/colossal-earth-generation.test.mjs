import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFile } from 'node:fs/promises';
import vm from 'node:vm';
import { GetMap, riverPlan, wonderAnchors } from '../anthroprocenia/maps/colossal-earth/anthro-colossal-earth-data.js';
import { resourceGeography } from '../anthroprocenia/maps/colossal-earth/anthro-colossal-earth-resources.js';
import { coastalMountainPlots } from '../anthroprocenia/maps/coastal-mountain-buffer.js';
import { hexNeighbors } from '../tools/colossal-earth-layout.mjs';

const source = (await readFile(new URL('../anthroprocenia/maps/colossal-earth/anthro-colossal-earth-generation.js', import.meta.url), 'utf8'))
  .replace(/^import .*;\r?\n/gm, '').replace(/^export /gm, '');
const editorSource = (await readFile(new URL('../anthroprocenia/maps/colossal-earth/anthro-colossal-earth-editor.js', import.meta.url), 'utf8'))
  .replace(/^export /gm, '');
const sql = await readFile(new URL('../anthroprocenia/maps/colossal-earth/anthro-colossal-earth-coordinates.sql', import.meta.url), 'utf8');
const homelands = [...sql.matchAll(/\('(CIVILIZATION_[^']+)',(\d+),(\d+),([01])\)/g)]
  .map(([, Civilization, X, Y, AlternateStart]) => ({ Civilization, X: +X, Y: +Y, AlternateStart: +AlternateStart }));

function context(extra = {}) {
  const ctx = { console: { log() {} }, resourceGeography, coastalMountainPlots, Map, Set,
    terrain: { g_MountainTerrain: 1, g_HillTerrain: 2, g_CoastTerrain: 3, g_OceanTerrain: 4, g_FlatTerrain: 5,
      g_MarineBiome: 6, g_TropicalBiome: 7, g_GrasslandBiome: 8, g_PlainsBiome: 9, g_DesertBiome: 10,
      g_TundraBiome: 11, g_PolarWaterRows: 2 }, ...extra };
  vm.createContext(ctx);
  vm.runInContext(source, ctx);
  return ctx;
}

test('standalone start planning preserves a human homeland and clusters duplicates deterministically', () => {
  const ctx = context(), width = 12, height = 8;
  const players = [{ id: 8, civilization: 'A', human: false }, { id: 3, civilization: 'B', human: false },
    { id: 5, civilization: 'A', human: true }];
  const starts = [{ Civilization: 'A', X: 4, Y: 4, AlternateStart: 0 },
    { Civilization: 'B', X: 5, Y: 4, AlternateStart: 0 }];
  const distance = (a, b) => {
    const ay = Math.floor(a / width), by = Math.floor(b / width);
    const dq = a % width - (ay - (ay & 1)) / 2 - (b % width - (by - (by & 1)) / 2);
    return Math.max(Math.abs(dq), Math.abs(ay - by), Math.abs(dq + ay - by));
  };
  const plan = list => ctx.planEarthStarts(list, starts, () => true, distance, () => 1, width, height);
  const first = plan(players);
  assert.equal(first.get(5), 4 * width + 4);
  assert.equal(first.get(3), 4 * width + 5);
  assert.equal(distance(first.get(8), first.get(5)), 1);
  assert.deepEqual([...plan(players.slice().reverse())], [...first]);
  assert.throws(() => ctx.planEarthStarts(players, starts, () => false, distance, () => 0, width, height), /No legal/);
});

test('standalone river carving retains downhill channels and rejects incomplete elevations', () => {
  const ctx = context();
  const rivers = [{ x: 1, y: 0, toX: 2, toY: 0 }, { x: 0, y: 0, toX: 1, toY: 0 }];
  const heights = [200, 220, 180, 240];
  assert.deepEqual([...ctx.carveEarthRiverBeds(rivers, 4, heights)], [200, 200, 180, 240]);
  assert.deepEqual(heights, [200, 220, 180, 240]);
  assert.throws(() => ctx.carveEarthRiverBeds(rivers, 3, heights), /complete finite/);
  assert.equal(ctx.earthTerrain(['TERRAIN_PLAINS_HILLS', 'FEATURE_JUNGLE']).biome, 7);
  assert.throws(() => ctx.earthTerrain(['TERRAIN_UNKNOWN', -1]), /Unsupported/);
});

test('regional resource migration keeps resource counts and never requires a provider database', () => {
  const width = 4, height = 2, slots = Array(8).fill(-1); slots[3] = 2;
  const ctx = context({
    GameInfo: { AnthroEarthRegions: [{ Region: 'NORTH_AFRICA', X: 0, Y: 0, Width: 2, Height: 2 }],
      Resources: { lookup: () => ({ ResourceType: 'RESOURCE_CAMELS' }) } },
    GameplayMap: { getResourceType: (x, y) => slots[y * width + x] },
    ResourceTypes: { NO_RESOURCE: -1 },
    ResourceBuilder: { canHaveResource: () => true, setResourceType: (x, y, type) => { slots[y * width + x] = type; } },
    TerrainBuilder: { getRandomNumber: () => 0 },
  });
  ctx.placeEarthResources(width, height);
  assert.equal(slots.filter(type => type === 2).length, 1);
  assert.equal(slots[3], -1);
  assert.equal(slots[0], 2);
  ctx.placeEarthResources(width, height, new Set([0, 1]));
  assert.equal(slots[0], -1, 'random resources must not displace a civilization from its historical primary');
  assert.equal(slots[1], -1, 'relocation must not consume another reserved primary');
  assert.equal(slots[4], 2);
  assert.equal(slots.filter(type => type === 2).length, 1, 'start protection preserves resources at a native-valid geographic site');
});

test('rejected wonders and authored decorations cannot abort the 63-player true-start pipeline', () => {
  const width = 128, height = 128, data = GetMap(), nativeTerrain = new Map(), phases = [], written = new Map();
  const features = new Set(), continents = new Set(), biomes = new Set(), classified = new Map();
  const continentField = Array.from({ length: width * height }, (_, plot) =>
    data[plot % width][Math.floor(plot / width)][2]);
  continentField[0] = 'CONTINENT_NORTH_AMERICA';
  const civilizations = [...new Set(homelands.map(row => row.Civilization))].slice(0, 63);
  const project = { width, tiles: Array.from({ length: width * height }, () => ({ authored: [] })),
    starts: homelands.map(row => ({ civilization: row.Civilization, x: row.X, y: row.Y, alternate: row.AlternateStart })),
    wonders: wonderAnchors.map(([feature, x, y]) => ({ feature, x, y, direction: -1 })) };
  Object.assign(project.tiles[69 * width + 61], { terrain: 'TERRAIN_GRASS', biome: 'BIOME_MARINE',
    feature: 'FEATURE_RAINFOREST', authored: ['terrain', 'feature'] });
  Object.assign(project.tiles[74 * width + 59], { terrain: 'TERRAIN_PLAINS_HILLS', biome: 'BIOME_MARINE',
    feature: 'FEATURE_RAINFOREST', authored: ['terrain', 'feature'] });
  Object.assign(project.tiles[91 * width + 72], { feature: 'FEATURE_PLAINS_FLOODPLAIN_NAVIGABLE',
    authored: ['feature'] });
  const nativeBiomes = new Map(), warnings = [];
  let riverCount = 0, wonderCount = 0, discoveries = 0, classifications = 0;
  const isWater = (x, y) => (x === 72 && y === 91) || /COAST|OCEAN/.test(data[x][y][0]);
  const coastalCandidate = Array.from({ length: width * height }, (_, plot) => plot).find(plot =>
    !isWater(plot % width, Math.floor(plot / width)) &&
    hexNeighbors(plot).some(next => isWater(next % width, Math.floor(next / width))));
  const ctx = context({
    console: { log: message => { if (message.includes('omitting this decoration')) warnings.push(message); } },
    GameInfo: {
      Maps: { lookup: () => ({ NumNaturalWonders: 19 }) },
      Civilizations: { lookup: CivilizationType => ({ CivilizationType }) },
      AnthroColossalEarthStarts: homelands,
      AnthroColossalEarthWonders: wonderAnchors.map(([FeatureType, X, Y]) => ({ FeatureType, X, Y })),
      AnthroEarthRegions: [], Resources: { lookup: () => null },
      Features: { lookup: type => ({ $index: type }) },
      Biomes: { lookup: type => ({ $index: type === 'BIOME_TROPICAL' ? 7 : 9 }) },
      Feature_ValidBiomes: [
        { FeatureType: 'FEATURE_RAINFOREST', BiomeType: 'BIOME_TROPICAL' },
        { FeatureType: 'FEATURE_PLAINS_FLOODPLAIN_NAVIGABLE', BiomeType: 'BIOME_PLAINS' },
      ],
      Feature_NaturalWonders: { lookup: () => ({ Direction: -1 }) },
    },
    Configuration: { getMapValue: key => key === 'NWPlacementMode' ? 'real-only' : 1 },
    Database: { makeHash: value => value },
    GameplayMap: {
      getGridWidth: () => width, getGridHeight: () => height, isWater,
      isMountain: (x, y) => nativeTerrain.get(y * width + x) === 1, isNaturalWonder: (x, y) => features.has(y * width + x),
      getElevation: () => 200, isNavigableRiver: () => false, getFeatureType: () => -1,
      getResourceType: () => -1,
      getPlotDistance: (x, y, a, b) => Math.abs(x - a) + Math.abs(y - b),
    },
    TerrainBuilder: {
      setTerrainType: (x, y, type) => nativeTerrain.set(y * width + x, type),
      setBiomeType: (x, y, biome) => { biomes.add(y * width + x); nativeBiomes.set(y * width + x, biome); },
      setPlotTag() {}, addPlotTag() {}, setLandmassRegionId: (x, y, region) => {
        classifications++; classified.set(y * width + x, region);
      },
      validateAndFixTerrain: () => { phases.push('validate'); nativeTerrain.set(coastalCandidate, 1); },
      buildElevation: () => phases.push('elevation'),
      setRiverInfo: () => { riverCount++; }, finalizeRivers: () => phases.push('rivers'),
      stampContinents() {}, addFloodplains() {},
      canHaveFeatureParam: (x, y, params) => params.Feature === 'FEATURE_RAINFOREST'
        ? nativeTerrain.get(y * width + x) === 5 && nativeBiomes.get(y * width + x) === 7
        : params.Feature === 'FEATURE_PLAINS_FLOODPLAIN_NAVIGABLE'
          ? nativeBiomes.get(y * width + x) === 9 : params.Feature !== wonderAnchors[0][0],
      setFeatureType: (x, y, params) => {
        if (params.Feature === -1) features.delete(y * width + x);
        else if (!['FEATURE_RAINFOREST', 'FEATURE_PLAINS_FLOODPLAIN_NAVIGABLE'].includes(params.Feature)) {
          features.add(y * width + x); wonderCount++;
        }
      },
      storeWaterData: () => phases.push('water'),
    },
    DirectionTypes: {}, RiverTypes: { RIVER_NAVIGABLE: 2, RIVER_MINOR: 1 },
    FeatureTypes: { NO_FEATURE: -1 }, ResourceTypes: { NO_RESOURCE: -1 },
    LandmassRegion: { LANDMASS_REGION_EAST: 2, LANDMASS_REGION_WEST: 1 }, PlotTags: {},
    AreaBuilder: { recalculateAreas() {} },
    MapPlotEffects: { getPlotEffectTypesContainingTags: () => [1], addPlotEffect() {} },
    buildRainfallMap() {}, addFeatures() {}, addNaturalWonders() { assert.fail('Default Earth must use its geographic wonders'); },
    generateResources() {
      assert.equal(classifications, width * height, 'landmass classification precedes native resources');
      phases.push('resources');
    },
    FertilityBuilder: { recalculate: () => phases.push('fertility') },
    Players: { getAliveMajorIds: () => civilizations.map((_, id) => id), isHuman: id => id === 0,
      getEverAlive: () => civilizations.map(civilizationType => ({ civilizationType })) },
    StartPositioner: { getPlotFertilityForCoord: () => 1, getStartPosition: id => written.get(id),
      setStartPosition: (plot, id) => { assert.ok(![...written.values()].includes(plot)); written.set(id, plot); } },
    generateDiscoveries(_width, _height, starts) { discoveries = starts.length; phases.push('discoveries'); },
    assignAdvancedStartRegions() { assert.equal(written.size, 63); phases.push('advanced'); },
  });
  vm.runInContext(editorSource, ctx);
  const editor = ctx.earthEditorHooks(project, wonderAnchors);
  ctx.generateColossalEarth('AnthroColossalEarth', data, {
    ...editor,
    prepareRivers: () => { phases.push('prepare-rivers'); return riverPlan; },
    paintContinents: () => {
      for (let plot = 0; plot < width * height; plot++) continents.add(plot);
      return continentField;
    },
  });
  assert.equal(written.size, 63);
  assert.equal(warnings.length, 1, 'only the native-invalid hill rainforest is omitted');
  assert.equal(nativeBiomes.get(69 * width + 61), 7, 'valid rainforest gets its native tropical biome');
  assert.equal(nativeBiomes.get(91 * width + 72), 9, 'authored floodplain biome wins even on native water');
  const primaryPlots = homelands.filter(row => row.AlternateStart === 0)
    .map(row => row.Y * width + row.X);
  for (const [id, civilization] of civilizations.entries()) {
    const row = homelands.find(row => row.Civilization === civilization && row.AlternateStart === 0);
    const plot = row.Y * width + row.X;
    if (!isWater(row.X, row.Y) && nativeTerrain.get(plot) !== 1 && !features.has(plot) &&
        primaryPlots.filter(point => point === plot).length === 1) {
      assert.equal(written.get(id), plot, `${civilization} retains its assigned historical primary`);
    }
  }
  assert.equal(nativeTerrain.size, width * height);
  assert.equal(nativeTerrain.get(coastalCandidate), 2, 'native terrain validation cannot restore a coastal mountain');
  assert.equal(biomes.size, width * height);
  assert.equal(continents.size, width * height);
  assert.equal(classified.get(0), 2, 'water inherits its nearest authored continent rather than all defaulting west');
  assert.equal(riverCount, riverPlan.rivers.length);
  assert.equal(wonderCount, 18);
  assert.equal(discoveries, 10);
  assert.ok(phases.indexOf('prepare-rivers') < phases.indexOf('rivers'));
  assert.ok(phases.indexOf('resources') < phases.indexOf('discoveries'));
  assert.equal(phases.at(-1), 'advanced');
});
