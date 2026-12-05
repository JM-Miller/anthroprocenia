import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFile } from 'node:fs/promises';
import { GetMap } from '../anthroprocenia/maps/colossal-earth/anthro-colossal-earth-data.js';
import { reconcileEarthRegions, reconcileEarthStarts } from '../anthroprocenia/maps/colossal-earth/anthro-colossal-earth-geography.js';
import { earthEditorHooks } from '../anthroprocenia/maps/colossal-earth/anthro-colossal-earth-editor.js';
import { parseProjectModule } from '../tools/map-editor/project.mjs';
import { reconcileProjectStarts } from '../tools/map-editor/reconcile.mjs';
import { editorMap } from '../anthroprocenia/maps/colossal-earth/anthro-colossal-earth-editor-map.js';
import { geographyTiles, hierarchyTileNames, prepareHierarchyPaint, projectHierarchy } from '../anthroprocenia/maps/colossal-earth/anthro-colossal-earth-hierarchy.js';

test('shared geography exactly partitions all authored tiles through four contained hierarchy levels', () => {
  const geography = projectHierarchy(editorMap);
  let parents = null;
  for (const layer of ['continents', 'subcontinents', 'regions', 'subregions']) {
    const coverage = new Set(), records = new Map(geography[layer].map(area => [area.id, new Set(area.tiles)]));
    for (const area of geography[layer]) for (const plot of area.tiles) {
      assert.ok(!coverage.has(plot), `${layer} overlap at ${plot}`);
      coverage.add(plot);
      if (parents) assert.ok(parents.get(area.parentId)?.has(plot), `${area.name} escapes its parent`);
    }
    assert.equal(coverage.size, 16384);
    parents = records;
  }
  for (const [plot, tile] of editorMap.tiles.entries()) if (tile.authored.includes('subregionName')) {
    assert.equal(geography.fieldMaps.subregionName[plot], tile.subregionName || '');
    assert.equal(geography.subregions.find(area => area.id === geography.subregionForTile.get(plot)).name, tile.subregionName || '');
  }
  for (const name of ['Provence', 'Aquitaine', 'Brittany']) {
    const leaf = geography.subregions.find(area => area.name === name);
    assert.ok(leaf?.tiles.length);
    assert.deepEqual(hierarchyTileNames(editorMap.tiles[leaf.tiles[0]], leaf.tiles[0]).map(area => area.name),
      ['Europe', 'Western Europe', 'France', name]);
  }
  for (const name of ['Western Siberia', 'Eastern Siberia', 'Eastern Steppe']) {
    const leaf = geography.subregions.find(area => area.name === name);
    assert.ok(leaf?.tiles.length, name);
    assert.deepEqual(hierarchyTileNames(editorMap.tiles[leaf.tiles[0]], leaf.tiles[0]).map(area => area.name),
      ['Asia', 'North Asia', 'Siberia', name]);
  }
});

test('painting a hierarchy child moves its complete ancestry and changing a parent never invents named descendants', () => {
  const tile = { terrain: 'TERRAIN_GRASS', authored: [] }, plot = 7525;
  prepareHierarchyPaint(tile, 'subregionName', 'Provence');
  tile.subregionName = 'Provence'; tile.authored.push('subregionName');
  assert.deepEqual(hierarchyTileNames(tile, plot).map(area => area.name), ['Europe', 'Western Europe', 'France', 'Provence']);
  prepareHierarchyPaint(tile, 'regionName', 'Siberia');
  tile.regionName = 'Siberia';
  assert.deepEqual(hierarchyTileNames(tile, plot).map(area => area.name), ['Asia', 'North Asia', 'Siberia', '']);
  tile.continentName = 'Europe';
  assert.throws(() => hierarchyTileNames(tile, plot), /Conflicting geographic parent/);
});

test('painting an existing island name replaces its complete footprint with exactly the painted tiles', () => {
  const project = structuredClone(editorMap);
  for (const tile of project.tiles) tile.authored = tile.authored.filter(field => field !== 'islandName');
  const plots = [7525, 7526];
  for (const plot of plots) {
    project.tiles[plot].islandName = 'Sumatra';
    project.tiles[plot].authored.push('islandName');
  }
  const geography = projectHierarchy(project);
  assert.deepEqual(geography.features.find(feature => feature.name === 'Sumatra' && feature.type === 'island').tiles, plots);
  assert.deepEqual(Object.keys(geography.fieldMaps.islandName).filter(plot => geography.fieldMaps.islandName[plot] === 'Sumatra').map(Number), plots);
  assert.throws(() => geographyTiles('1-3,3', 10), /Repeated/);
  assert.throws(() => geographyTiles('8-10', 10), /outside/);
  assert.throws(() => geographyTiles('4-2', 10), /outside/);
});

function world() {
  const width = 12, height = 8, plot = (x, y) => y * width + x;
  const base = Array.from({ length: width }, () => Array.from({ length: height }, () => ['TERRAIN_OCEAN', -1, -1]));
  const names = {}, sources = Array.from({ length: width * height }, (_, i) => i + 100);
  const land = new Set();
  return { width, height, plot, base, names, sources, land,
    original(x, y, name) {
      base[x][y] = ['TERRAIN_GRASS', -1, 'CONTINENT_ASIA'];
      if (name) names[plot(x, y)] = name;
      land.add(plot(x, y));
    },
    reconcile() { return reconcileEarthRegions(base, names, sources, (x, y) => land.has(plot(x, y))); },
  };
}

test('edited shorelines lose flooded names and gain connected names and land-source calibration without swallowing mainland', () => {
  const w = world();
  w.original(3, 3, 'Java'); w.original(4, 3, 'Java'); w.original(2, 3);
  w.land.delete(w.plot(4, 3));
  w.land.add(w.plot(3, 4)); w.land.add(w.plot(3, 5)); w.land.add(w.plot(9, 7));
  const geography = w.reconcile();
  assert.equal(geography.names[w.plot(4, 3)], undefined);
  assert.equal(geography.continents[w.plot(4, 3)], null);
  assert.equal(geography.names[w.plot(3, 5)], 'Java');
  assert.equal(geography.names[w.plot(2, 3)], undefined, 'unchanged unnamed mainland must not inherit an island name');
  assert.equal(geography.names[w.plot(9, 7)], undefined, 'names must not cross distant ocean');
  assert.equal(geography.sources[w.plot(3, 4)], w.sources[w.plot(3, 3)]);
  assert.equal(geography.continents[w.plot(3, 4)], 'CONTINENT_ASIA');
  assert.equal(w.names[w.plot(3, 4)], undefined, 'compiled geography remains immutable');
});

test('moved small islands keep their nearby historic name and shoreline expansion wraps across the seam', () => {
  const w = world();
  w.original(4, 3, 'Java'); w.land.delete(w.plot(4, 3)); w.land.add(w.plot(5, 3));
  w.original(0, 6, 'Hawaiian Islands'); w.land.add(w.plot(11, 6));
  const geography = w.reconcile();
  assert.equal(geography.names[w.plot(5, 3)], 'Java');
  assert.equal(geography.names[w.plot(11, 6)], 'Hawaiian Islands');
  assert.equal(geography.sources[w.plot(11, 6)], w.sources[w.plot(0, 6)]);
});

test('invalid starts stay in their named homeland and alternates remain passable and land-connected; explicit valid starts survive', () => {
  const w = world(), tiles = Array.from({ length: w.width * w.height }, () => ({ terrain: 'TERRAIN_COAST' }));
  const tile = (x, y, terrain, region) => {
    tiles[w.plot(x, y)].terrain = terrain;
    if (region) w.names[w.plot(x, y)] = region;
  };
  tile(4, 3, 'TERRAIN_GRASS', 'Java');
  tile(5, 3, 'TERRAIN_GRASS', 'Borneo');
  tile(4, 1, 'TERRAIN_GRASS', 'Java');
  tile(3, 4, 'TERRAIN_GRASS_MOUNTAIN', 'Java');
  tile(9, 5, 'TERRAIN_GRASS', 'Borneo');
  tile(10, 6, 'TERRAIN_SNOW', 'Iceland');
  const starts = [
    { civilization: 'CIVILIZATION_INDONESIA', x: 3, y: 3, alternate: 0 },
    { civilization: 'CIVILIZATION_INDONESIA', x: 4, y: 1, alternate: 1 },
    { civilization: 'CIVILIZATION_CUSTOM', x: 9, y: 5, alternate: 0 },
    { civilization: 'CIVILIZATION_ICELAND', x: 10, y: 6, alternate: 0 },
  ];
  const result = reconcileEarthStarts(starts, tiles, w.width, w.height, w.names, { INDONESIA: 'Java', CUSTOM: 'Java', ICELAND: 'Iceland' });
  assert.deepEqual(result.find(row => row.civilization === 'CIVILIZATION_INDONESIA'),
    { civilization: 'CIVILIZATION_INDONESIA', x: 4, y: 3, alternate: 0 });
  assert.equal(result.filter(row => row.civilization === 'CIVILIZATION_INDONESIA').length, 1);
  assert.deepEqual(result.find(row => row.civilization === 'CIVILIZATION_CUSTOM'), starts[2]);
  assert.deepEqual(result.find(row => row.civilization === 'CIVILIZATION_ICELAND'), starts[3], 'native snow starts remain legal');
  tiles[w.plot(4, 3)].terrain = 'TERRAIN_OCEAN';
  tiles[w.plot(4, 1)].terrain = 'TERRAIN_OCEAN';
  assert.throws(() => reconcileEarthStarts(starts, tiles, w.width, w.height, w.names, { INDONESIA: 'Java' }), /No passable homeland/);
});

test('native continent seeds follow changed land rather than preserving flooded seeds and respect explicit continent paint', () => {
  const w = world();
  w.original(3, 3, 'Java'); w.original(4, 3, 'Java');
  w.land.delete(w.plot(4, 3)); w.land.add(w.plot(3, 4)); w.land.add(w.plot(3, 5));
  const project = { width: w.width, height: w.height, starts: [], wonders: [],
    tiles: Array.from({ length: w.width * w.height }, (_, plot) => ({
      terrain: w.land.has(plot) ? 'TERRAIN_GRASS' : 'TERRAIN_COAST', continent: null, authored: [],
    })) };
  Object.assign(project.tiles[w.plot(3, 5)], { continent: 'CONTINENT_OCEANIA', authored: ['continent'] });
  const data = earthEditorHooks(project, [], w.reconcile()).mapData(structuredClone(w.base));
  assert.equal(data[4][3][2], -1);
  assert.equal(data[3][4][2], 'CONTINENT_ASIA');
  assert.equal(data[3][5][2], 'CONTINENT_OCEANIA');
});

test('the current edited map reconciles without changing any terrain, river, wonder or valid primary start', async () => {
  const project = parseProjectModule(await readFile(new URL('../anthroprocenia/maps/colossal-earth/anthro-colossal-earth-editor-map.js', import.meta.url), 'utf8'));
  if (!project) return;
  const before = JSON.stringify(project), result = reconcileProjectStarts(project);
  assert.equal(JSON.stringify(project), before);
  const { starts: oldStarts, ...oldMap } = project, { starts: newStarts, ...newMap } = result;
  assert.deepEqual(newMap, oldMap);
  const valid = row => !/COAST|OCEAN|MOUNTAIN|NAVIGABLE_RIVER/.test(result.tiles[row.y * result.width + row.x].terrain);
  assert.ok(newStarts.every(valid));
  for (const row of oldStarts.filter(row => row.alternate === 0 && valid(row))) {
    assert.deepEqual(newStarts.find(next => next.civilization === row.civilization && next.alternate === 0), row);
  }
  assert.deepEqual(reconcileProjectStarts(result), result, 'cleanup is idempotent');
  assert.equal(GetMap().length, result.width);
});
