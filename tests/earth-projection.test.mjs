import { test } from 'node:test';
import assert from 'node:assert/strict';
import { loadModule } from './load.mjs';
import { readFile } from 'node:fs/promises';
import vm from 'node:vm';
import { civilizationHomelands, waterWonders, waterfallWonders } from '../tools/colossal-earth-landmarks.mjs';
import { homelandLandforms } from '../tools/colossal-earth-layout.mjs';

const projection = await loadModule('../geography/anthroprocenia-earth-projection.js');
const { geographicToEarthPlot, earthPlotToGeographic, earthCellAreaKm2,
  earthStandardParallel, geographicDistanceKm, projectedContinentField, EARTH_RADIUS_KM } = projection;

test('equal-area projection round-trips every native hex center including wrapped odd rows', () => {
  for (let y = 0; y < 128; y++) {
    for (let x = 0; x < 128; x++) {
      const location = earthPlotToGeographic(x, y);
      const plot = geographicToEarthPlot(location.longitude, location.latitude);
      assert.equal(plot.x, x);
      assert.equal(plot.y, y);
    }
  }
});

test('every projected longitude/latitude band has the same spherical area', () => {
  let total = 0;
  for (let y = 0; y < 128; y++) {
    const south = earthPlotToGeographic(0, y - 0.5).latitude * Math.PI / 180;
    const north = earthPlotToGeographic(0, y + 0.5).latitude * Math.PI / 180;
    const cell = 2 * Math.PI * EARTH_RADIUS_KM ** 2 * (Math.sin(north) - Math.sin(south)) / 128;
    assert.ok(Math.abs(cell - earthCellAreaKm2()) < 1e-6);
    total += cell * 128;
  }
  assert.ok(Math.abs(total - 4 * Math.PI * EARTH_RADIUS_KM ** 2) < 1e-5);
  assert.ok(earthStandardParallel() > 52 && earthStandardParallel() < 53);
});

test('world landmarks retain hemispheres and geographic quantization bounds', () => {
  for (const [longitude, latitude] of [[-0.1276, 51.5072], [31.2357, 30.0444], [-99.1332, 19.4326],
    [139.6917, 35.6895], [151.2093, -33.8688], [-155.5828, 19.8968], [172.6362, -43.5321],
    [-21.9426, 64.1466], [-47, 74], [-68.303, -54.8019]]) {
    const plot = geographicToEarthPlot(longitude, latitude);
    const restored = earthPlotToGeographic(plot.x, plot.y);
    assert.equal(Math.sign(restored.latitude), Math.sign(latitude));
    assert.ok(geographicDistanceKm({ longitude, latitude }, restored) < 230,
      `${longitude},${latitude} exceeds one coarse world tile`);
  }
  assert.ok(geographicDistanceKm({ longitude: 180, latitude: 0 }, { longitude: -180, latitude: 0 }) < 1e-8);
  assert.deepEqual({ ...geographicToEarthPlot(180, 0) }, { ...geographicToEarthPlot(-180, 0) });
  assert.equal(geographicToEarthPlot(0, -90).y, 0);
  assert.equal(geographicToEarthPlot(0, 90).y, 127);
});

test('invalid coordinates fail explicitly instead of becoming valid-looking map positions', () => {
  assert.throws(() => geographicToEarthPlot(0, 91), /latitude/);
  assert.throws(() => geographicToEarthPlot(NaN, 0), /finite/);
  assert.throws(() => earthPlotToGeographic(0, 128), /latitude/);
  assert.throws(() => earthCellAreaKm2(0, 128), /dimensions/);
});

const generated = await loadModule('../../maps/colossal-earth/anthro-colossal-earth-data.js');
const raster = generated.GetMap();
const isWater = (x, y) => /COAST|OCEAN/.test(raster[x][y][0]);
const africanSources = new Set(generated.africaTranslation.sourcePlots);
const gameplayPlot = (longitude, latitude) => {
  const plot = geographicToEarthPlot(longitude, latitude);
  if (africanSources.has(plot.y * 128 + plot.x)) plot.x = (plot.x + 2) % 128;
  return plot;
};

test('waterfall/cliff geometry is authored before native river finalization without changing unrelated elevations', async () => {
  const source = await readFile(new URL('../anthroprocenia/maps/colossal-earth/anthro-colossal-earth-map.js', import.meta.url), 'utf8');
  const events = new Map(), order = [];
  let written;
  const ctx = {
    engine: { on: (name, callback) => events.set(name, callback) },
    metadata: generated.metadata, riverPlan: generated.riverPlan, wonderSites: generated.wonderSites,
    wonderAnchors: generated.wonderAnchors, editorMap: null, earthEditorHooks: () => ({}),
    GetMap: generated.GetMap,
    GameplayMap: { getGridWidth: () => 128, getGridHeight: () => 128,
      getElevation: (x, y) => x === 10 && y === 10 ? 250 : isWater(x, y) ? 184 : 200,
      isCliffCrossing: () => true },
    TerrainBuilder: { setElevation: heights => { written = heights; order.push('elevation'); },
      generateCliffsFromElevation: () => order.push('cliffs') },
    DirectionTypes: { DIRECTION_WEST: 4 },
    carveEarthRiverBeds: (_rivers, _width, heights) => heights.slice(),
    generateColossalEarth: (_name, _data, options) => options.prepareRivers(),
    console: { log() {} },
  };
  vm.runInNewContext(source.replace(/^import .*;\r?\n/gm, ''), ctx);
  events.get('GenerateMap')();
  assert.deepEqual(order, ['elevation', 'cliffs']);
  const river = generated.riverPlan.rivers.find(r => r.x === generated.wonderSites.gullfoss.x && r.y === generated.wonderSites.gullfoss.y);
  assert.equal(written[river.y * 128 + river.x] - written[river.toY * 128 + river.toX], 32);
  assert.ok(written.every(value => value >= 184 && value <= 250), 'native elevation range is preserved');
  assert.equal(written[80 * 128 + 80], ctx.GameplayMap.getElevation(80, 80), 'unrelated geography is unchanged');
});

test('native coast-to-land cleanup receives the nearest authored continent without missing-type errors', () => {
  const field = projectedContinentField(raster);
  assert.equal(raster[126][23][2], -1, 'fixture is an authored water cell converted to land by native validation');
  assert.equal(field[23 * 128 + 126], 'CONTINENT_OCEANIA');
  for (let y = 0; y < 128; y++) for (let x = 0; x < 128; x++) {
    if (raster[x][y][2] !== -1) assert.equal(field[y * 128 + x], raster[x][y][2]);
  }
  assert.throws(() => projectedContinentField(Array.from({ length: 4 }, () =>
    Array.from({ length: 4 }, () => ['TERRAIN_OCEAN', -1, -1]))), /no authored land/);
});

test('all geographic wonder anchors match their native land/water domain and waterfalls retain real rivers', () => {
  const riverCells = new Set(generated.riverPlan.rivers.map(river => river.y * 128 + river.x));
  assert.equal(generated.wonderAnchors.length, 19);
  for (const [type, x, y, longitude, latitude] of generated.wonderAnchors) {
    assert.equal(isWater(x, y), waterWonders.has(type), `${type} has the wrong native domain`);
    if (waterfallWonders.has(type)) assert.ok(riverCells.has(y * 128 + x), `${type} requires its real river`);
    if (type === 'FEATURE_GULLFOSS') {
      const waterfall = generated.riverPlan.rivers.find(river => river.x === x && river.y === y);
      assert.ok(waterfall.distance > 0, 'Hvita retains an upstream waterfall and a separate downstream mouth');
    }
    if (type === 'FEATURE_MAPU_A_VAEA_BLOWHOLES') {
      assert.ok(y < generated.wonderSites.tonga.y, "blowholes occupy Tonga's actual southern coast");
      assert.ok(isWater((x + (y & 1)) % 128, y + 1), 'two-water-tile footprint must not consume the Tonga homeland');
    }
    const original = geographicToEarthPlot(longitude, latitude);
    const shifted = africanSources.has(original.y * 128 + original.x);
    assert.ok(geographicDistanceKm({ longitude, latitude }, earthPlotToGeographic(shifted ? (x + 126) % 128 : x, y)) < 230);
  }
});
test('real georeferenced coastlines and all authored homelands survive native tile quantization', () => {
  const land = raster.flat().filter(row => !/COAST|OCEAN/.test(row[0])).length;
  assert.ok(Math.abs(land / (128 * 128) - 0.292) < 0.01, 'world land area remains within coarse-grid quantization tolerance');
  for (const [name, [longitude, latitude]] of Object.entries(civilizationHomelands)) {
    const point = gameplayPlot(longitude, latitude);
    if (!homelandLandforms[name]) assert.ok(!isWater(point.x, point.y), `${name} has no playable homeland`);
  }
  for (const [longitude, latitude] of [[-140, 0], [-30, 0], [75, -30], [0, -89], [-106, 39], [134, -25]]) {
    const point = geographicToEarthPlot(longitude, latitude);
    const expectedWater = latitude > -80 && (longitude === -140 || longitude === -30 || longitude === 75);
    assert.equal(isWater(point.x, point.y), expectedWater, `incorrect real coastline at ${longitude},${latitude}`);
  }
});

test('geographic rivers use adjacent, acyclic native channels and terminate in real ocean/lake water', () => {
  const plan = generated.riverPlan, channels = new Map(plan.rivers.map(river => [river.y * 128 + river.x, river]));
  assert.ok(channels.size > 500, 'world river networks were not discarded');
  assert.equal(plan.stats.failedRoutes, 0);
  for (const river of plan.rivers) {
    assert.ok(!isWater(river.x, river.y), 'river channels occupy land banks, not displaced ocean cells');
    const east = river.x + (river.y & 1);
    const neighbors = [[east, river.y + 1], [river.x + 1, river.y], [east, river.y - 1],
      [east - 1, river.y - 1], [river.x - 1, river.y], [east - 1, river.y + 1]];
    assert.ok(neighbors.some(([x, y]) => ((x + 128) % 128) === river.toX && y === river.toY));
    const downstream = channels.get(river.toY * 128 + river.toX);
    if (downstream) assert.ok(downstream.distance < river.distance, 'every channel descends toward its outlet');
    else assert.ok(isWater(river.toX, river.toY), 'inland dead-end river');
  }
});

test('coarse coastal generalization preserves the English Channel without deleting either homeland', () => {
  const british = geographicToEarthPlot(-0.13, 51.51), french = geographicToEarthPlot(2.35, 48.86);
  const visited = new Set([british.y * 128 + british.x]), queue = [british];
  for (let cursor = 0; cursor < queue.length; cursor++) {
    const point = queue[cursor], east = point.x + (point.y & 1);
    for (const [col, y] of [[east, point.y + 1], [point.x + 1, point.y], [east, point.y - 1],
      [east - 1, point.y - 1], [point.x - 1, point.y], [east - 1, point.y + 1]]) {
      const x = (col + 128) % 128, id = y * 128 + x;
      if (y < 0 || y >= 128 || visited.has(id) || isWater(x, y)) continue;
      visited.add(id); queue.push({ x, y });
    }
  }
  assert.ok(!visited.has(french.y * 128 + french.x), 'Britain must not become land-connected to France');
  assert.ok(!isWater(british.x, british.y) && !isWater(french.x, french.y));
});
