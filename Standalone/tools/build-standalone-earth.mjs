import { readFile, writeFile, mkdir } from 'node:fs/promises';
import { join } from 'node:path';
import { tmpdir } from 'node:os';
import { createHash } from 'node:crypto';
import assert from 'node:assert/strict';

const source = new URL('../../anthroprocenia/maps/colossal-earth/anthro-colossal-earth-data.js', import.meta.url);
const original = await import(`data:text/javascript;base64,${Buffer.from(await readFile(source, 'utf8')).toString('base64')}`);
const climate = original.GetMap();
const cache = process.env.ANTHRO_GEODATA || join(tmpdir(), 'anthroprocenia-natural-earth');
await mkdir(cache, { recursive: true });
const sources = {};
async function dataset(name) {
  const expected = original.metadata.sources[name], path = join(cache, `${name}.geojson`);
  let text;
  try { text = await readFile(path, 'utf8'); }
  catch (error) {
    if (error.code !== 'ENOENT') throw error;
    const response = await fetch(expected.url);
    if (!response.ok) throw new Error(`${name}: HTTP ${response.status}`);
    text = await response.text();
    assert.equal(createHash('sha256').update(text).digest('hex'), expected.sha256, `${name}: upstream data changed`);
    await writeFile(path, text);
  }
  assert.equal(createHash('sha256').update(text).digest('hex'), expected.sha256, `${name}: cache differs from pinned source`);
  sources[name] = expected;
  return JSON.parse(text);
}
const [land, lakes, rivers] = await Promise.all([
  dataset('ne_50m_land'), dataset('ne_50m_lakes'), dataset('ne_50m_rivers_lake_centerlines')
]);
const radians = Math.PI / 180;
const polygons = data => data.features.flatMap(f => f.geometry.type === 'Polygon' ?
  [f.geometry.coordinates] : f.geometry.type === 'MultiPolygon' ? f.geometry.coordinates : []);
const landPolygons = polygons(land), lakePolygons = polygons(lakes);
function coverage(shapes, width, height) {
  const mask = new Uint8Array(width * height);
  for (let y = 0; y < height; y++) {
    const latitude = Math.asin(1 - 2 * (y + .5) / height) / radians;
    for (const rings of shapes) {
      const crossings = [];
      for (const ring of rings) for (let i = 0, j = ring.length - 1; i < ring.length; j = i++) {
        const a = ring[i], b = ring[j];
        if ((a[1] > latitude) !== (b[1] > latitude))
          crossings.push(a[0] + (b[0] - a[0]) * (latitude - a[1]) / (b[1] - a[1]));
      }
      crossings.sort((a, b) => a - b);
      for (let i = 0; i + 1 < crossings.length; i += 2) {
        for (let x = 0; x < width; x++) {
          let longitude = (x + .5 + (y & 1) / 2) * 360 / width - 180;
          if (longitude >= 180) longitude -= 360;
          if (longitude >= crossings[i] && longitude < crossings[i + 1]) mask[y * width + x] = 1;
        }
      }
    }
  }
  return mask;
}
const symbols = new Set('~.gfhpdtsmjw');
function terrainAt(longitude, latitude) {
  const sy = Math.max(0, Math.min(127, Math.round((Math.sin(latitude * radians) + 1) * 64 - .5)));
  const sx = ((Math.round((longitude + 180) * 128 / 360 - .5 - (sy & 1) / 2) % 128) + 128) % 128;
  const [terrain, feature] = climate[sx][sy];
  return terrain.endsWith('_MOUNTAIN') ? 'm' : terrain.endsWith('_HILLS') ? 'h' :
    feature === 'FEATURE_JUNGLE' ? 'j' : feature === 'FEATURE_FOREST' ? 'f' :
    feature === 'FEATURE_MARSH' ? 'w' : terrain === 'TERRAIN_PLAINS' ? 'p' :
    terrain === 'TERRAIN_DESERT' ? 'd' : terrain === 'TERRAIN_TUNDRA' ? 't' :
    terrain === 'TERRAIN_SNOW' ? 's' : 'g';
}
async function output(url, text) {
  if (process.argv.includes('--check'))
    assert.equal(await readFile(url, 'utf8'), text, `Stale generated asset: ${url.pathname}`);
  else await writeFile(url, text);
}
for (const size of [128, 249]) {
  const mask = coverage(landPolygons, size, size), lakeMask = coverage(lakePolygons, size, size);
  const cells = Array.from(mask, (value, plot) => {
    if (!value || lakeMask[plot]) return '~';
    const x = plot % size, y = Math.floor(plot / size);
    const latitude = Math.asin(1 - 2 * (y + .5) / size) / radians;
    return terrainAt((x + .5 + (y & 1) / 2) * 360 / size - 180, latitude);
  });
  for (let y = 0; y < size; y++) for (let x = 0; x < size; x++) {
    const plot = y * size + x;
    if (cells[plot] !== '~') continue;
    const east = x + (y & 1);
    const neighbors = [[x - 1, y], [x + 1, y], [east - 1, y - 1], [east, y - 1], [east - 1, y + 1], [east, y + 1]];
    if (neighbors.some(([nx, ny]) => ny >= 0 && ny < size && !'~.'.includes(cells[ny * size + (nx + size) % size])))
      cells[plot] = '.';
  }
  const fraction = cells.filter(s => !'~.'.includes(s)).length / cells.length;
  assert(fraction > .27 && fraction < .32, `Unexpected land area at size ${size}: ${fraction}`);
  assert(cells.every(s => symbols.has(s)));
  const rows = Array.from({ length: size }, (_, y) => cells.slice(y * size, (y + 1) * size).join(''));
  await output(new URL(`../src/Anthro.Core/${size === 128 ? 'ColossalEarth' : 'FullScaleEarth'}.map`, import.meta.url),
    `${size} ${size}\n${rows.join('\n')}\n`);
  console.log(`${size} x ${size}: independently rasterized Natural Earth land/lakes; ${(fraction * 100).toFixed(2)}% land.`);
}

function normalized([longitude, latitude]) {
  return [Number(((longitude + 180) / 360).toFixed(6)),
    Number(((1 - Math.sin(latitude * radians)) / 2).toFixed(6))];
}
function linework(lines) {
  const output = [];
  for (const line of lines) {
    let path = [];
    for (let i = 0; i < line.length; i++) {
      const p = normalized(line[i]), last = path.at(-1);
      if (last && Math.abs(p[0] - last[0]) > .5) {
        if (path.length > 1) output.push(path);
        path = [];
      }
      if (!path.length || i === line.length - 1 || Math.hypot(p[0] - path.at(-1)[0], p[1] - path.at(-1)[1]) >= .0002)
        path.push(p);
    }
    if (path.length > 1) output.push(path);
  }
  return output;
}
const coasts = linework([...landPolygons, ...lakePolygons].flat());
const channels = linework(rivers.features.flatMap(f => f.geometry.type === 'LineString' ?
  [f.geometry.coordinates] : f.geometry.type === 'MultiLineString' ? f.geometry.coordinates : []));
assert(coasts.length > 100 && channels.length > 100);
for (const path of [...coasts, ...channels]) for (let i = 0; i < path.length; i++) {
  assert(path[i].every(v => v >= 0 && v <= 1));
  if (i) assert(Math.abs(path[i][0] - path[i - 1][0]) <= .5, 'Dateline-spanning decoration segment');
}
const assets = new URL('../src/Anthro.Client.Xna/Assets/Maps/', import.meta.url);
await mkdir(assets, { recursive: true });
await output(new URL('EarthLinework.json', assets), JSON.stringify({ Coasts: coasts, Rivers: channels }) + '\n');
await output(new URL('EarthSources.json', assets), JSON.stringify({
  attribution: 'Made with Natural Earth. Public-domain geographic data, not satellite imagery or Civilization VII assets.',
  projection: 'Gall-Peters equal-area, standard parallels +/-45 degrees, rendered width/height pi/2; north at top.',
  sizes: [128, 249], sources: Object.fromEntries(Object.entries(sources).sort(([a], [b]) => a.localeCompare(b)))
}, null, 2) + '\n');
console.log(`${coasts.length} coastline/lake paths; ${channels.length} river paths; normalized seam-split linework verified.`);
