import { GetMap, metadata, riverPlan, wonderAnchors } from '../../anthroprocenia/maps/colossal-earth/anthro-colossal-earth-data.js';
import { sourceTiles, gameplayRegionNames } from '../../anthroprocenia/maps/colossal-earth/anthro-colossal-earth-source.js';
import { geographyFields, validateGeographyNames, reconcileEarthRegions, GIANT_EARTH_ATLAS, nearestEarthAtlasAnchor } from '../../anthroprocenia/maps/colossal-earth/anthro-colossal-earth-geography.js';

export const directions = ['NORTHEAST', 'EAST', 'SOUTHEAST', 'SOUTHWEST', 'WEST', 'NORTHWEST']
  .map(value => `DIRECTION_${value}`);
export const terrains = ['TERRAIN_COAST', 'TERRAIN_OCEAN', 'TERRAIN_NAVIGABLE_RIVER',
  ...['GRASS', 'PLAINS', 'DESERT', 'TUNDRA', 'SNOW'].flatMap(biome =>
    ['', '_HILLS', '_MOUNTAIN'].map(shape => `TERRAIN_${biome}${shape}`))];
export const tileFields = ['terrain', 'biome', 'feature', 'continent', 'resource', 'elevation', 'effects', ...Object.keys(geographyFields)];

export function projectGeography(project) {
  const { width, height } = project;
  const land = index => !/COAST|OCEAN|NAVIGABLE_RIVER/.test(project.tiles[index].terrain);
  const geography = reconcileEarthRegions(GetMap(), gameplayRegionNames, sourceTiles,
    (x, y) => land(y * width + x));
  const result = Object.fromEntries(Object.keys(geographyFields).map(field => [field, {}]));
  for (const [key, name] of Object.entries(geography.names)) {
    const index = Number(key), source = geography.sources[index];
    result.regionName[index] = name;
    result.subregionName[index] = GIANT_EARTH_ATLAS[name]
      ? nearestEarthAtlasAnchor({ x: source % 180, y: Math.floor(source / 180) }, [name]).name : name;
  }
  const remaining = new Set(project.tiles.flatMap((_, index) => land(index) ? [index] : []));
  const limit = Math.max(8, Math.floor(width * height * 0.04));
  while (remaining.size) {
    const origin = remaining.values().next().value, queue = [origin];
    remaining.delete(origin);
    for (let cursor = 0; cursor < queue.length; cursor++) {
      const index = queue[cursor];
      for (let direction = 0; direction < 6; direction++) {
        const n = neighbor(index % width, Math.floor(index / width), direction, width, height);
        const next = n && n.y * width + n.x;
        if (n && remaining.delete(next)) queue.push(next);
      }
    }
    if (queue.length > limit || queue.some(index => /Australia|Antarctica/.test(geography.names[index] || ''))) continue;
    for (const index of queue) {
      const name = geography.names[index];
      if (name) result[/Islands|Isles|Archipelago/.test(name) ? 'archipelagoName' : 'islandName'][index] = name;
    }
  }
  return result;
}

export function neighbor(x, y, direction, width = 128, height = 128) {
  const east = x + (y & 1);
  const point = [[east, y + 1], [x + 1, y], [east, y - 1],
    [east - 1, y - 1], [x - 1, y], [east - 1, y + 1]][direction];
  if (!point || point[1] < 0 || point[1] >= height) return null;
  return { x: (point[0] + width) % width, y: point[1] };
}

export function createProject(startSQL) {
  const data = GetMap();
  return {
    format: 'anthro-colossal-earth', version: 1, name: 'Colossal Earth',
    width: metadata.width, height: metadata.height,
    tiles: Array.from({ length: metadata.width * metadata.height }, (_, plot) => {
      const row = data[plot % metadata.width][Math.floor(plot / metadata.width)], type = row[0];
      return {
        terrain: type,
        biome: /COAST|OCEAN/.test(type) ? 'BIOME_MARINE' : row[1] === 'FEATURE_JUNGLE' ? 'BIOME_TROPICAL'
          : type.includes('GRASS') ? 'BIOME_GRASSLAND' : type.includes('PLAINS') ? 'BIOME_PLAINS'
          : type.includes('DESERT') ? 'BIOME_DESERT' : 'BIOME_TUNDRA',
        feature: row[1] === -1 ? null : row[1] === 'FEATURE_JUNGLE' ? 'FEATURE_RAINFOREST'
          : row[1] === 'FEATURE_FLOODPLAINS' ? `FEATURE_${type.includes('DESERT') ? 'DESERT' : 'PLAINS'}_FLOODPLAIN_MINOR` : row[1],
        continent: row[2] === -1 ? null : row[2], resource: null, elevation: null,
        effects: type.includes('SNOW') ? ['PLOTEFFECT_SNOW_HEAVY_PERMANENT'] : [], authored: [],
      };
    }),
    rivers: structuredClone(riverPlan.rivers),
    starts: [...startSQL.matchAll(/\('(CIVILIZATION_[^']+)',(\d+),(\d+),([01])\)/g)]
      .map(([, civilization, x, y, alternate]) => ({ civilization, x: +x, y: +y, alternate: +alternate })),
    wonders: wonderAnchors.map(([feature, x, y]) => ({ feature, x, y, direction: -1 })),
  };
}

function requireValue(condition, message) {
  if (!condition) throw new Error(message);
}
function record(value) {
  return value !== null && typeof value === 'object' && !Array.isArray(value);
}

export function validateProject(project, catalog) {
  requireValue(record(project) && project.format === 'anthro-colossal-earth' && project.version === 1,
    'Open a version 1 Anthroprocenia Colossal Earth project.');
  requireValue(project.width === 128 && project.height === 128, 'Colossal Earth must remain 128 x 128.');
  requireValue(typeof project.name === 'string' && project.name.trim().length > 0 && project.name.length <= 120,
    'Map name must contain 1 to 120 characters.');
  requireValue(Array.isArray(project.tiles) && project.tiles.length === 16384, 'Project must contain all 16,384 tiles.');
  const sets = Object.fromEntries(Object.entries(catalog).filter(([, values]) => Array.isArray(values))
    .map(([key, values]) => [key, new Set(values)]));
  const known = (kind, value, nullable = false) => (nullable && value === null) || sets[kind]?.has(value);
  for (const [plot, tile] of project.tiles.entries()) {
    requireValue(record(tile), `Invalid tile ${plot}.`);
    requireValue(known('terrain', tile.terrain) && known('biome', tile.biome) &&
      known('feature', tile.feature, true) && known('resource', tile.resource, true) &&
      known('continent', tile.continent, true), `Unknown terrain, biome, feature, resource or continent at tile ${plot}.`);
    requireValue(tile.elevation === null || (Number.isInteger(tile.elevation) && tile.elevation >= 0 && tile.elevation <= 255),
      `Elevation at tile ${plot} must be 0 to 255 or automatic.`);
    requireValue(Array.isArray(tile.effects) && tile.effects.every(type => known('effect', type)) &&
      new Set(tile.effects).size === tile.effects.length, `Invalid plot effects at tile ${plot}.`);
    requireValue(Array.isArray(tile.authored) && tile.authored.every(field => tileFields.includes(field)) &&
      new Set(tile.authored).size === tile.authored.length, `Invalid authored fields at tile ${plot}.`);
  }
  const coordinate = row => record(row) && Number.isInteger(row.x) && row.x >= 0 && row.x < 128 &&
    Number.isInteger(row.y) && row.y >= 0 && row.y < 128;
  for (const field of ['rivers', 'starts', 'wonders']) {
    requireValue(Array.isArray(project[field]) && project[field].length <= 16384, `Invalid ${field} list.`);
  }
  const channels = new Set();
  for (const row of project.rivers) {
    requireValue(coordinate(row) && directions.includes(row.direction) && typeof row.navigable === 'boolean',
      'Invalid river origin, direction or class.');
    const target = neighbor(row.x, row.y, directions.indexOf(row.direction));
    requireValue(target && row.toX === target.x && row.toY === target.y, 'River must flow to its indicated neighboring hex.');
    const key = row.y * 128 + row.x;
    requireValue(!channels.has(key), `Multiple river outflows at ${row.x},${row.y}.`);
    channels.add(key);
  }
  // Native river finalization requires an acyclic downstream graph.
  const edges = new Map(project.rivers.map(row => [row.y * 128 + row.x, row.toY * 128 + row.toX]));
  const done = new Set();
  for (const origin of edges.keys()) {
    let plot = origin;
    const path = new Set();
    while (edges.has(plot) && !done.has(plot)) {
      requireValue(!path.has(plot), 'River channels cannot form a downstream cycle.');
      path.add(plot); plot = edges.get(plot);
    }
    for (const point of path) done.add(point);
  }
  const starts = new Set();
  for (const row of project.starts) {
    requireValue(coordinate(row) && known('civilization', row.civilization) && [0, 1].includes(row.alternate),
      'Invalid civilization start.');
    const key = `${row.civilization}:${row.x}:${row.y}:${row.alternate}`;
    requireValue(!starts.has(key), 'Duplicate civilization start.');
    starts.add(key);
  }
  const wonders = new Set();
  for (const row of project.wonders) {
    requireValue(coordinate(row) && known('wonder', row.feature) && Number.isInteger(row.direction) &&
      row.direction >= -1 && row.direction <= 5, 'Invalid natural wonder placement.');
    requireValue(!wonders.has(row.feature), `Place ${row.feature} only once.`);
    wonders.add(row.feature);
  }
  validateGeographyNames(project);
  return project;
}

export function serializeProject(project) {
  return `// Saved by the standalone Colossal Earth editor. Backups are outside the mod.\nexport const editorMap = ${JSON.stringify(project)};\n`;
}

export function parseProjectModule(text) {
  const match = /^\/\/[^\n]*\nexport const editorMap = ([\s\S]*);\s*$/.exec(text);
  if (!match) throw new Error('Unrecognized editor map module; refusing to execute or overwrite it.');
  return JSON.parse(match[1]);
}
