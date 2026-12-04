import { readFile, writeFile, mkdir } from 'node:fs/promises';
import { join } from 'node:path';
import { tmpdir } from 'node:os';
import { createHash } from 'node:crypto';
import { buildProjectedRiverPlan } from './colossal-earth-rivers.mjs';
import { civilizationHomelands, naturalWonderLocations, waterWonders, waterfallWonders } from './colossal-earth-landmarks.mjs';
import { applyPlayableEarthLayout, connectMigrationCoasts, homelandLandforms, hexNeighbors } from './colossal-earth-layout.mjs';
import { coastalMountainPlots } from '../anthroprocenia/maps/coastal-mountain-buffer.js';
import { COLOSSAL_EARTH_WIDTH as W, COLOSSAL_EARTH_HEIGHT as H, earthPlotToGeographic,
  geographicToEarthPlot, geographicDistanceKm, earthCellAreaKm2, earthStandardParallel,
  projectedContinentField } from '../anthroprocenia/ui/geography/anthroprocenia-earth-projection.js';

const cache = process.env.ANTHRO_GEODATA || join(tmpdir(), 'anthroprocenia-natural-earth');
const output = new URL('../anthroprocenia/maps/colossal-earth/', import.meta.url);
const newMapName = 'AnthroColossalEarth';
const wrap = (value, size) => ((value % size) + size) % size;
const clamp = (value, low, high) => Math.max(low, Math.min(high, value));
const water = row => /COAST|OCEAN/.test(row[0]);

await mkdir(cache, { recursive: true });
await mkdir(output, { recursive: true });
const sources = {};
async function dataset(name) {
  const file = join(cache, `${name}.geojson`);
  let contents;
  try { contents = await readFile(file, 'utf8'); }
  catch (error) {
    if (error.code !== 'ENOENT') throw error;
    const url = `https://raw.githubusercontent.com/nvkelso/natural-earth-vector/master/geojson/${name}.geojson`;
    const response = await fetch(url);
    if (!response.ok) throw new Error(`Natural Earth ${name}: HTTP ${response.status}`);
    contents = await response.text();
    const data = JSON.parse(contents);
    if (data.type !== 'FeatureCollection' || !data.features.length) throw new Error(`Invalid Natural Earth ${name}.`);
    await writeFile(file, contents);
  }
  sources[name] = { url: `https://raw.githubusercontent.com/nvkelso/natural-earth-vector/master/geojson/${name}.geojson`,
    sha256: createHash('sha256').update(contents).digest('hex') };
  return JSON.parse(contents);
}

const [land, lakes, rivers, calibrationText] = await Promise.all([
  dataset('ne_50m_land'), dataset('ne_50m_lakes'), dataset('ne_50m_rivers_lake_centerlines'),
  readFile(new URL('./colossal-earth-calibration.json', import.meta.url), 'utf8'),
]);
const calibration = JSON.parse(calibrationText), { anchors } = calibration;
if (calibration.width !== W || calibration.height !== H || calibration.cells.length !== W * H) {
  throw new Error('Incomplete Anthroprocenia Earth climate calibration.');
}
const original = Array.from({ length: W }, (_, x) => Array.from({ length: H }, (_, y) =>
  [...calibration.palette[calibration.cells[y * W + x]], [[0, -1], [0, -1], [0, -1]], [-1, 0], [0, 0, 0], -1]));
if (anchors.length < 100) throw new Error(`Only ${anchors.length} georeferencing anchors; refusing an uncalibrated map.`);

function solve(matrix, vector) {
  const a = matrix.map((row, i) => [...row, vector[i]]);
  for (let col = 0; col < 3; col++) {
    let pivot = col;
    for (let i = col + 1; i < 3; i++) if (Math.abs(a[i][col]) > Math.abs(a[pivot][col])) pivot = i;
    [a[col], a[pivot]] = [a[pivot], a[col]];
    if (Math.abs(a[col][col]) < 1e-12) throw new Error('Degenerate geographic calibration.');
    const divisor = a[col][col];
    for (let j = col; j < 4; j++) a[col][j] /= divisor;
    for (let i = 0; i < 3; i++) {
      if (i === col) continue;
      const factor = a[i][col];
      for (let j = col; j < 4; j++) a[i][j] -= factor * a[col][j];
    }
  }
  return a.map(row => row[3]);
}
function calibrate(a, b, reverse = false) {
  const period = reverse ? 180 : 360, scale = reverse ? 1 : Math.max(0.2, Math.cos(b * Math.PI / 180));
  const samples = anchors.map(point => {
    const dx = wrap((reverse ? point.x : point.longitude) - a + period / 2, period) - period / 2;
    const dy = (reverse ? point.y : point.latitude) - b;
    return { point, dx, dy, distance: (dx * scale) ** 2 + dy ** 2 };
  }).sort((p, q) => p.distance - q.distance).slice(0, 12);
  const reference = reverse ? samples[0].point.longitude : samples[0].point.x, targetPeriod = reverse ? 360 : 180;
  if (samples[0].distance < 1e-12) return reverse
    ? [samples[0].point.longitude, samples[0].point.latitude] : [samples[0].point.x, samples[0].point.y];
  const matrix = [[0, 0, 0], [0, 1e-7, 0], [0, 0, 1e-7]], vx = [0, 0, 0], vy = [0, 0, 0];
  for (const { point, dx, dy, distance } of samples) {
    const weight = 1 / (distance + 0.01) ** 2, terms = [1, dx, dy];
    const tx = reference + wrap((reverse ? point.longitude : point.x) - reference + targetPeriod / 2, targetPeriod) - targetPeriod / 2;
    const ty = reverse ? point.latitude : point.y;
    for (let i = 0; i < 3; i++) {
      vx[i] += terms[i] * tx * weight; vy[i] += terms[i] * ty * weight;
      for (let j = 0; j < 3; j++) matrix[i][j] += terms[i] * terms[j] * weight;
    }
  }
  return [solve(matrix, vx)[0], solve(matrix, vy)[0]];
}

function polygonCoverage(data) {
const polygons = data.features.flatMap(feature => feature.geometry.type === 'Polygon'
  ? [feature.geometry.coordinates] : feature.geometry.coordinates).map(rings => ({
  rings, minY: Math.min(...rings[0].map(p => p[1])), maxY: Math.max(...rings[0].map(p => p[1])),
}));
const coverage = new Uint8Array(W * H);
for (let y = 0; y < H; y++) {
  for (const offsetY of [-1 / 3, 0, 1 / 3]) {
    const latitude = earthPlotToGeographic(0, y + offsetY).latitude;
    for (const polygon of polygons) {
      if (latitude < polygon.minY || latitude > polygon.maxY) continue;
      const crossings = [];
      for (const ring of polygon.rings) {
        for (let i = 0, j = ring.length - 1; i < ring.length; j = i++) {
          const a = ring[i], b = ring[j];
          if ((a[1] > latitude) !== (b[1] > latitude)) crossings.push(a[0] + (b[0] - a[0]) * (latitude - a[1]) / (b[1] - a[1]));
        }
      }
      crossings.sort((a, b) => a - b);
      for (let i = 0; i + 1 < crossings.length; i += 2) {
        for (let x = 0; x < W; x++) {
          for (const offsetX of [-1 / 3, 0, 1 / 3]) {
            const longitude = earthPlotToGeographic(x + offsetX, y).longitude;
            if (longitude >= crossings[i] && longitude < crossings[i + 1]) coverage[y * W + x]++;
          }
        }
      }
    }
  }
}
return coverage;
}
const coverage = polygonCoverage(land), lakeCoverage = polygonCoverage(lakes);
const mask = Uint8Array.from(coverage, (value, i) => value >= 5 && lakeCoverage[i] < 5 ? 1 : 0);
const promotedHomelands = [];
for (const [civilization, [longitude, latitude]] of Object.entries(civilizationHomelands)) {
  const { x, y } = geographicToEarthPlot(longitude, latitude);
  if (!mask[y * W + x]) {
    mask[y * W + x] = 1;
    promotedHomelands.push(civilization);
  }
}
const africanSources = new Set(), africanLand = new Set(), africanDestinations = new Set();
const sourceContinents = projectedContinentField(original);
for (let y = 0; y < H; y++) for (let x = 0; x < W; x++) {
  const geographic = earthPlotToGeographic(x, y);
  if (nativeContinent(sourceContinents[y * W + x], geographic.latitude, geographic.longitude) !== 'CONTINENT_AFRICA') continue;
  const index = y * W + x;
  africanSources.add(index);
  if (mask[index]) africanLand.add(index);
}
for (const index of africanLand) mask[index] = 0;
for (const index of africanLand) {
  const moved = Math.floor(index / W) * W + wrap(index % W + 2, W);
  mask[moved] = 1; africanDestinations.add(moved);
}
function gameplayPlot(longitude, latitude) {
  const plot = geographicToEarthPlot(longitude, latitude);
  if (africanSources.has(plot.y * W + plot.x)) plot.x = wrap(plot.x + 2, W);
  return plot;
}
const gameplayLayout = applyPlayableEarthLayout(mask, africanDestinations);
const finalLandFraction = mask.reduce((sum, value) => sum + value, 0) / mask.length;
if (finalLandFraction < 0.27 || finalLandFraction > 0.32) throw new Error(`Implausible equal-area land fraction ${finalLandFraction}.`);

function sourceTile(longitude, latitude) {
  const [sx, sy] = calibrate(longitude, latitude);
  const x = wrap(Math.round(sx), 180), y = clamp(Math.round(sy), 0, 93);
  return { x, y };
}
function nearestSourceLand(point) {
  if (!water(original[point.x][point.y])) return original[point.x][point.y];
  for (let radius = 1; radius <= 12; radius++) {
    for (let dy = -radius; dy <= radius; dy++) {
      for (let dx = -radius; dx <= radius; dx++) {
        if (Math.max(Math.abs(dx), Math.abs(dy)) !== radius) continue;
        const row = original[wrap(point.x + dx, W)][clamp(point.y + dy, 0, H - 1)];
        if (!water(row)) return row;
      }
    }
  }
  throw new Error(`No source land near calibrated tile ${point.x},${point.y}.`);
}
function nativeContinent(source, latitude, longitude) {
  if (latitude < -63 || /ANTARCTICA/.test(source)) return 'CONTINENT_ANTARCTICA';
  if (/AFRICA|SAHARA|MADAGASCARIA/.test(source)) return 'CONTINENT_AFRICA';
  if (/BRITTANIA|IBERIA|FRANCIA|GERMANIA|ITALIA|SCANDINAVIA|BALKANIA|BALTICA|EUROPE/.test(source)) return 'CONTINENT_EUROPE';
  if (/SOUTH_AMERICA|PATAGONIA/.test(source)) return 'CONTINENT_SOUTH_AMERICA';
  if (/ALASKANIA|NORTH_AMERICA|MESO_AMERICA|CARIBBEANIA|LABRADORIA|GREENLANDIA/.test(source)) return 'CONTINENT_NORTH_AMERICA';
  if (/AUSTRALIA/.test(source)) return 'CONTINENT_AUSTRALIA';
  if (/MELANESIA|MICRONESIA|ZEALANDIA|POLYNESIA|OCEANIA/.test(source)) return 'CONTINENT_OCEANIA';
  if (/ASIA|ANATOLIA|ARABIAN|CAUCASIA|PERSIAN|KAZAKHSTANIA|SIBERIA|INDIA|MANCHURIA|KOLYMA/.test(source)) return 'CONTINENT_ASIA';
  throw new Error(`Unknown source continent ${source} at ${longitude},${latitude}.`);
}
const raster = Array.from({ length: W }, () => Array(H)), inverse = [];
for (let y = 0; y < H; y++) {
  for (let x = 0; x < W; x++) {
    const translated = africanDestinations.has(y * W + x);
    const sourceX = translated ? wrap(x - 2, W) : x;
    const geographic = earthPlotToGeographic(sourceX, y), point = sourceTile(geographic.longitude, geographic.latitude);
    inverse.push(point.y * 180 + point.x);
    let row;
    if (!mask[y * W + x]) row = ['TERRAIN_OCEAN', Math.abs(geographic.latitude) > 76 ? 'FEATURE_ICE' : -1,
      -1, [[0, -1], [0, -1], [0, -1]], [-1, 0], [0, 0, 0], -1];
    else if (geographic.latitude < -63) row = ['TERRAIN_SNOW', -1, 'CONTINENT_ANTARCTICA',
      [[0, -1], [0, -1], [0, -1]], [-1, 0], [0, 0, 0], -1];
    else {
      row = JSON.parse(JSON.stringify(nearestSourceLand({ x: sourceX, y })));
      row[3] = [[0, -1], [0, -1], [0, -1]]; row[4] = [-1, 0]; row[5] = [0, 0, 0];
      row[2] = gameplayLayout.continents[y * W + x] || nativeContinent(row[2], geographic.latitude, geographic.longitude);
      if (gameplayLayout.names[y * W + x]) {
        row[0] = row[0].replace(/_MOUNTAIN$/, '_HILLS');
        row[2] = gameplayLayout.continents[y * W + x];
      }
    }
    raster[x][y] = row;
  }
}
for (let y = 0; y < H; y++) {
  for (let x = 0; x < W; x++) {
    if (mask[y * W + x]) continue;
    if ([-1, 0, 1].some(dy => [-1, 0, 1].some(dx => y + dy >= 0 && y + dy < H && mask[(y + dy) * W + wrap(x + dx, W)]))) {
      raster[x][y][0] = 'TERRAIN_COAST';
    }
  }
}
for (const index of gameplayLayout.redSea) for (const next of [index, ...hexNeighbors(index)]) {
  const row = raster[next % W][Math.floor(next / W)];
  if (water(row)) { row[0] = 'TERRAIN_COAST'; row[1] = -1; }
}
const migrationPaths = connectMigrationCoasts(raster, gameplayLayout);
const coastalMountains = coastalMountainPlots(W, H, (x, y) => /MOUNTAIN/.test(raster[x][y][0]),
  (x, y) => water(raster[x][y]));
for (const plot of coastalMountains) {
  const row = raster[plot % W][Math.floor(plot / W)];
  row[0] = row[0].replace(/_MOUNTAIN$/, '_HILLS');
}
const riverGeometry = { ...rivers, features: [...rivers.features, {
  type: 'Feature', properties: { name: 'Hvita at Gullfoss', featurecla: 'River', scalerank: 6, directed: true },
  geometry: { type: 'LineString', coordinates: [[-20, 64.57], [-20.122, 64.327], [-20.8, 64], [-21.2, 63.85]] },
}] };
const riverPlan = buildProjectedRiverPlan(riverGeometry, raster, gameplayPlot);
const gullfoss = geographicToEarthPlot(...naturalWonderLocations.FEATURE_GULLFOSS);
if (!riverPlan.rivers.some(river => river.x === gullfoss.x && river.y === gullfoss.y)) {
  throw new Error('Gullfoss requires its real Hvita river channel.');
}
for (const river of riverPlan.rivers) {
  const row = raster[river.x][river.y];
  if (/MOUNTAIN/.test(row[0])) row[0] = row[0].replace(/_MOUNTAIN$/, '_HILLS');
}
function nearestLand(x, y, radius = 4, landform = null) {
  const candidates = [];
  for (let dy = -radius; dy <= radius; dy++) {
    for (let dx = -radius; dx <= radius; dx++) {
      const ny = y + dy, nx = wrap(x + dx, W);
      if (ny >= 0 && ny < H && mask[ny * W + nx] && !/MOUNTAIN/.test(raster[nx][ny][0]) &&
          (!landform || gameplayLayout.names[ny * W + nx] === landform)) {
        candidates.push({ x: nx, y: ny, distance: dx * dx + dy * dy });
      }
    }
  }
  candidates.sort((a, b) => a.distance - b.distance || a.y - b.y || a.x - b.x);
  return candidates[0] || null;
}
const lookup = [], dictionary = [], indexes = new Map(), packed = [], projectedStarts = [];
for (let y = 0; y < 94; y++) {
  for (let x = 0; x < 180; x++) {
    const [longitude, latitude] = calibrate(x, y, true), plot = gameplayPlot(longitude, clamp(latitude, -90, 90));
    const landPlot = nearestLand(plot.x, plot.y);
    lookup.push([x, y, plot.x, plot.y, landPlot?.x ?? null, landPlot?.y ?? null]);
  }
}
const projectedRegions = calibration.regions.map(([name, x, y, width, height]) =>
  [name, /AFRICA|MADAGASCAR/.test(name) ? x + 2 : x, y, width, height]);
for (const [civilization, [longitude, latitude]] of Object.entries(civilizationHomelands)) {
  const point = gameplayPlot(longitude, latitude);
  const primary = nearestLand(point.x, point.y, 4, homelandLandforms[civilization]);
  if (!primary || primary.distance > 4) throw new Error(`No nearby passable homeland for ${civilization}.`);
  projectedStarts.push([`CIVILIZATION_${civilization}`, primary.x, primary.y, 0]);
  const connected = new Set([primary.y * W + primary.x]), queue = [...connected];
  for (let cursor = 0; cursor < queue.length; cursor++) for (const next of hexNeighbors(queue[cursor])) {
    if (connected.has(next) || !mask[next]) continue;
    connected.add(next); queue.push(next);
  }
  const primaryLandform = gameplayLayout.names[primary.y * W + primary.x];
  const alternatives = [];
  for (let dy = -3; dy <= 3; dy++) {
    for (let dx = -3; dx <= 3; dx++) {
      const x = wrap(primary.x + dx, W), y = primary.y + dy, distance = dx * dx + dy * dy;
      if (distance > 0 && distance <= 10 && y >= 0 && y < H && connected.has(y * W + x) &&
          (!primaryLandform || gameplayLayout.names[y * W + x] === primaryLandform) &&
          !/MOUNTAIN|SNOW/.test(raster[x][y][0])) alternatives.push({ x, y, distance });
    }
  }
  alternatives.sort((a, b) => a.distance - b.distance || a.y - b.y || a.x - b.x);
  for (const alternate of alternatives.slice(0, 8)) projectedStarts.push([`CIVILIZATION_${civilization}`, alternate.x, alternate.y, 1]);
}
for (let y = 0; y < H; y++) {
  for (let x = 0; x < W; x++) {
    const key = JSON.stringify(raster[x][y]);
    if (!indexes.has(key)) { indexes.set(key, dictionary.length); dictionary.push(raster[x][y]); }
    packed.push(indexes.get(key));
  }
}
const riverCells = new Set(riverPlan.rivers.map(river => river.y * W + river.x));
const projectedWonders = Object.entries(naturalWonderLocations).map(([type, [longitude, latitude]]) => {
  const raw = gameplayPlot(longitude, latitude), candidates = [];
  const shifted = raw.x !== geographicToEarthPlot(longitude, latitude).x;
  for (let dy = -2; dy <= 2; dy++) {
    for (let dx = -2; dx <= 2; dx++) {
      const x = wrap(raw.x + dx, W), y = raw.y + dy;
      if (y < 0 || y >= H || water(raster[x][y]) !== waterWonders.has(type)) continue;
      if (type === 'FEATURE_MAPU_A_VAEA_BLOWHOLES' &&
          y >= geographicToEarthPlot(...civilizationHomelands.TONGA).y) continue;
      if (waterfallWonders.has(type) && !riverCells.has(y * W + x)) continue;
      const distance = geographicDistanceKm({ longitude, latitude }, earthPlotToGeographic(shifted ? wrap(x - 2, W) : x, y));
      if (distance < 230) candidates.push({ x, y, distance });
    }
  }
  candidates.sort((a, b) => a.distance - b.distance || a.y - b.y || a.x - b.x);
  if (!candidates.length) throw new Error(`No domain-correct geographic anchor within one world tile for ${type}.`);
  return [type, candidates[0].x, candidates[0].y, longitude, latitude];
});
const wonderSites = { tonga: geographicToEarthPlot(...civilizationHomelands.TONGA),
  gullfoss: { x: projectedWonders.find(row => row[0] === 'FEATURE_GULLFOSS')[1],
    y: projectedWonders.find(row => row[0] === 'FEATURE_GULLFOSS')[2] } };
const metadata = { projection: 'lambert-cylindrical-equal-area', width: W, height: H,
  standardParallel: earthStandardParallel(), cellAreaKm2: earthCellAreaKm2(), landFraction: finalLandFraction,
  georeferencingAnchors: anchors.length, sourceAttribution: 'Natural Earth public-domain geographic data; Anthroprocenia compiled climate calibration (historically calibrated with YnAMP).',
  sources: Object.fromEntries(Object.entries(sources).sort(([a], [b]) => a.localeCompare(b))),
  riverFeatures: rivers.features.length, rivers: riverPlan.stats, promotedHomelands,
  projectedCivilizations: Object.keys(civilizationHomelands).length, geographicWonders: projectedWonders.length,
  gameplayLandforms: [...gameplayLayout.cells.keys()], migrationRoutes: migrationPaths.length,
  coastalMountainsBuffered: coastalMountains.length, africaShiftColumns: 2 };
await writeFile(new URL('anthro-colossal-earth-source.js', output),
  `// Generated geographic calibration. Made with Natural Earth (public domain).\n` +
  `export const metadata = ${JSON.stringify(metadata)};\nexport const sourceTiles = ${JSON.stringify(inverse)};\n` +
  `export const gameplayRegionNames = ${JSON.stringify(gameplayLayout.names)};\n`);
await writeFile(new URL('anthro-colossal-earth-data.js', output),
  `// Generated by tools/build-colossal-earth.mjs. Made with Natural Earth (public domain).\n` +
  `export const metadata = ${JSON.stringify(metadata)};\nconst dictionary = ${JSON.stringify(dictionary)};\n` +
  `const cells = ${JSON.stringify(packed)};\nexport const sourceTiles = ${JSON.stringify(inverse)};\n` +
  `export const riverPlan = ${JSON.stringify(riverPlan)};\n` +
  `export const migrationPaths = ${JSON.stringify(migrationPaths)};\n` +
  `export const africaTranslation = ${JSON.stringify({ columns: 2, sourcePlots: [...africanSources],
    landPlots: [...africanLand] })};\n` +
  `export const wonderAnchors = ${JSON.stringify(projectedWonders)};\n` +
  `export const wonderSites = ${JSON.stringify(wonderSites)};\n` +
  `export function GetMap() {\n  return Array.from({ length: 128 }, (_, x) => Array.from({ length: 128 }, (_, y) => {\n` +
  `    const row = dictionary[cells[y * 128 + x]];\n    return [row[0], row[1], row[2], row[3].map(edge => edge.slice()), row[4].slice(), row[5].slice(), row[6]];\n  }));\n}\n`);
await writeFile(new URL('anthro-colossal-earth-coordinates.sql', output),
  '-- Generated geographic calibration; original Giant Earth coordinates remain unchanged.\n' +
  'CREATE TABLE IF NOT EXISTS AnthroColossalEarthCoordinates(SourceX INTEGER,SourceY INTEGER,X INTEGER,Y INTEGER,LandX INTEGER,LandY INTEGER,PRIMARY KEY(SourceX,SourceY));\n' +
  'DELETE FROM AnthroColossalEarthCoordinates;\nINSERT INTO AnthroColossalEarthCoordinates VALUES\n' +
  lookup.map(row => `(${row.map(value => value === null ? 'NULL' : value).join(',')})`).join(',\n') + ';\n' +
  'CREATE TABLE IF NOT EXISTS AnthroColossalEarthStarts(Civilization TEXT,X INTEGER,Y INTEGER,AlternateStart INTEGER);\n' +
  'DELETE FROM AnthroColossalEarthStarts;\nINSERT INTO AnthroColossalEarthStarts VALUES\n' +
  projectedStarts.map(row => `('${row[0]}',${row.slice(1).join(',')})`).join(',\n') + ';\n' +
  'CREATE TABLE IF NOT EXISTS AnthroColossalEarthWonders(FeatureType TEXT PRIMARY KEY,X INTEGER,Y INTEGER,Longitude REAL,Latitude REAL);\n' +
  'DELETE FROM AnthroColossalEarthWonders;\nINSERT INTO AnthroColossalEarthWonders VALUES\n' +
  projectedWonders.map(row => `('${row[0]}',${row.slice(1).join(',')})`).join(',\n') + ';\n');
await writeFile(new URL('anthro-colossal-earth-regions.sql', output),
  '-- Generated projected resource/cultural-region extents; date-line crossings are split.\n' +
  `DELETE FROM AnthroEarthRegions WHERE MapName='${newMapName}';\n` +
  'INSERT INTO AnthroEarthRegions(MapName,Region,X,Y,Width,Height) VALUES\n' +
  projectedRegions.map(row => `('${newMapName}','${row[0]}',${row.slice(1).join(',')})`).join(',\n') + ';\n');
await import('./build-colossal-earth-config.mjs');
await writeFile(join(cache, 'colossal-earth-build.json'), JSON.stringify({ ...metadata, anchors }, null, 2));
console.log(JSON.stringify(metadata, null, 2));
