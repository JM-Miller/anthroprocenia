import { test } from 'node:test';
import assert from 'node:assert/strict';
import { existsSync } from 'node:fs';
import { readFile } from 'node:fs/promises';
import path from 'node:path';
import vm from 'node:vm';
import { fileURLToPath } from 'node:url';
import { assertTopology } from './earthlike-assertions.mjs';

const modules = process.env.CIV7_MODULES_PATH ||
  String.raw`C:\Program Files (x86)\Steam\steamapps\common\Sid Meier's Civilization VII\Base\modules`;
const available = existsSync(path.join(modules, 'base-standard', 'scripts', 'voronoi_maps', 'continents.js'));
const local = fileURLToPath(new URL('../anthroprocenia/maps/earthlike-voronoi.js', import.meta.url));

test('real native Voronoi tessellation, relief, HexMap lake processing and player areas remain compatible', {
  skip: !available ? 'Requires installed native game scripts or CIV7_MODULES_PATH' :
    !vm.SourceTextModule ? 'Run node --experimental-vm-modules --test tests\\earthlike-native.test.mjs' : false,
}, async () => {
  const context = vm.createContext({ performance, console: { log() {}, warn() {}, error() {} },
    Configuration: { getMapValue: () => 'SEA_LEVEL_STANDARD' } });
  const cache = new Map();
  async function getModule(filename) {
    if (!cache.has(filename)) {
      const source = await readFile(filename, 'utf8');
      cache.set(filename, new vm.SourceTextModule(source, { context, identifier: filename }));
    }
    return cache.get(filename);
  }
  const entry = await getModule(local);
  await entry.link((specifier, parent) => getModule(specifier.startsWith('/')
    ? path.join(modules, ...specifier.slice(1).split('/'))
    : path.resolve(path.dirname(parent.identifier), specifier)));
  await entry.evaluate();
  const { VoronoiEarthlike } = entry.namespace;
  const random = cache.get(path.join(modules, 'base-standard', 'scripts', 'random-pcg-32.js')).namespace.RandomImpl;
  const { TerrainType, BiomeType, FeatureType, isLand } = cache.get(path.join(modules, 'base-standard', 'scripts', 'voronoi-types.js')).namespace;
  const geometry = cache.get(path.join(path.dirname(local), 'earthlike-geometry.js')).namespace;
  const snapshots = [];
  for (const [seed, width, height, players] of [[1, 128, 128, 8], [42, 128, 128, 63], [731, 60, 38, 8]]) {
    random.seed(seed);
    const map = new VoronoiEarthlike();
    map.init({ x: width, y: height });
    map.setPrimaryMapSetting(['totalPlayers'], players);
    map.simulate();
    const hex = map.getHexTiles(), tiles = hex.getTiles().flat();
    assert.deepEqual({ ...hex.getDims() }, { width, height }, 'real HexMap API dimensions');
    assert.equal(tiles.length, width * height);
    assert.ok(map.getRegionCellForHex(Math.floor(width / 2), Math.floor(height / 2)).cell, 'real native Voronoi region cells');
    assert.ok(tiles.some(tile => tile.terrainType === TerrainType.Mountainous), 'native relief survives shaping');
    const neighbors = plot => Array.from(geometry.earthlikeNeighbors(plot, width, height));
    assertTopology(map.earthlikeTopology, neighbors, tiles.map(tile => tile.terrainType));
    hex.GenerateLakes();
    assertTopology(map.earthlikeTopology, neighbors, tiles.map(tile => tile.terrainType));
    for (let plot = 0; plot < tiles.length; plot++) if (tiles[plot].terrainType === TerrainType.Mountainous) {
      for (const next of neighbors(plot)) {
        assert.ok(tiles[next].terrainType !== TerrainType.Coast && tiles[next].terrainType !== TerrainType.Ocean,
          `coastal mountain remains after native lake generation: seed ${seed}, plot ${plot}`);
      }
    }
    for (const tile of tiles) if (isLand(tile.terrainType) && tile.earthlikeSubgroupId > 0) {
      assert.equal(tile.playerLandmassId, tile.earthlikeSubgroupId <= 2 ? 1 : 2,
        'native player landmass ownership remains exactly two logical worlds');
    }
    const water = tiles.filter(tile => !isLand(tile.terrainType));
    assert.ok(water.every(tile => tile.biomeType === BiomeType.Ocean && tile.featureType === FeatureType.None),
      'all sea passages and generated lake tiles have the native marine biome, never terrestrial features');
    const queue = [water[0].coord.y * width + water[0].coord.x], reached = new Set(queue);
    for (let cursor = 0; cursor < queue.length; cursor++) {
      for (const plot of geometry.earthlikeNeighbors(queue[cursor], width, height)) {
        if (!reached.has(plot) && !isLand(tiles[plot].terrainType)) { reached.add(plot); queue.push(plot); }
      }
    }
    assert.equal(reached.size, water.length - map.earthlikeTopology.lakes.size,
      'real native generated marine waters have ocean outlets; freshwater habitat is enclosed');
    const ocean = water.filter(tile => tile.terrainType === TerrainType.Ocean);
    assert.ok(ocean.length > width * height * 0.30, 'deep ocean is retained outside protected shallow water');
    map.createMajorPlayerAreas(() => 10);
    const playerAreas = new Set(tiles.filter(tile => isLand(tile.terrainType)).map(tile => tile.majorPlayerRegionId));
    for (let player = 0; player < players; player++) assert.ok(playerAreas.has(player), `native player area ${player} exists`);
    snapshots.push(tiles.map(tile => tile.terrainType).join(''));
  }
  assert.notEqual(snapshots[0], snapshots[1], 'actual engine-independent native seeds differ');
});
