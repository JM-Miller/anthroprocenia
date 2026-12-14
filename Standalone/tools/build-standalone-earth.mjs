import { readFile, writeFile, mkdir } from 'node:fs/promises';
import { join } from 'node:path';
import { tmpdir } from 'node:os';
import { createHash } from 'node:crypto';
import assert from 'node:assert/strict';
import { deflateSync } from 'node:zlib';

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
  return climateSymbol(terrain, feature);
}
function climateSymbol(terrain, feature) {
  return terrain.endsWith('_MOUNTAIN') ? 'm' : terrain.endsWith('_HILLS') ? 'h' :
    feature === 'FEATURE_JUNGLE' ? 'j' : feature === 'FEATURE_FOREST' ? 'f' :
    feature === 'FEATURE_MARSH' ? 'w' : terrain === 'TERRAIN_PLAINS' ? 'p' :
    terrain === 'TERRAIN_DESERT' ? 'd' : terrain === 'TERRAIN_TUNDRA' ? 't' :
    terrain === 'TERRAIN_SNOW' ? 's' : 'g';
}
async function output(url, text) {
  if (process.argv.includes('--check'))
    assert.deepEqual(await readFile(url, Buffer.isBuffer(text) ? undefined : 'utf8'), text, `Stale generated asset: ${url.pathname}`);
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
  sizes: [128, 249], sources: Object.fromEntries(Object.entries(sources).sort(([a], [b]) => a.localeCompare(b))),
  visualHexes: { width: 24900, height: 24900, nominalWidthMiles: 1,
    maps: ['Half-Scale', 'Full Scale', 'Earthlike (generated movement landmasses unchanged)'],
    coverage: 'Natural Earth land minus lakes; visual only; projected width, not uniform ground distance.' }
}, null, 2) + '\n');
console.log(`${coasts.length} coastline/lake paths; ${channels.length} river paths; normalized seam-split linework verified.`);

const fineSize = 24900, previewSize = 2490;
const starts = Array.from({ length: fineSize }, () => []);
const ends = Array.from({ length: fineSize }, () => []);
const edges = [];
for (const [shapes, water] of [[landPolygons, false], [lakePolygons, true]]) {
  for (let polygon = 0; polygon < shapes.length; polygon++) {
    const key = water ? -(polygon + 1) : polygon + 1;
    for (const ring of shapes[polygon]) for (let i = 0, j = ring.length - 1; i < ring.length; j = i++) {
      const a = ring[j], b = ring[i];
      if (a[1] === b[1]) continue;
      const low = (1 - Math.sin(Math.max(a[1], b[1]) * radians)) / 2;
      const high = (1 - Math.sin(Math.min(a[1], b[1]) * radians)) / 2;
      const first = Math.max(0, Math.ceil(low * fineSize - .5));
      const last = Math.min(fineSize - 1, Math.ceil(high * fineSize - .5) - 1);
      if (first > last) continue;
      const id = edges.length;
      edges.push({ a, b, key });
      starts[first].push(id);
      if (last + 1 < fineSize) ends[last + 1].push(id);
    }
  }
}
const codes = { g: 2, f: 3, h: 4, p: 5, d: 6, t: 7, s: 8, m: 9, j: 10, w: 11 };
const climateCodes = Array.from({ length: 128 }, (_, y) =>
  Uint8Array.from(climate, column => codes[climateSymbol(...column[y])]));
const biomeField = new Uint8Array(previewSize * previewSize);
for (let y = 0; y < previewSize; y++) for (let x = 0; x < previewSize; x++) {
  const px = (x + .5) * 128 / previewSize - .5, py = 127.5 - (y + .5) * 128 / previewSize;
  const r = py + .32 * Math.sin(px * .71 + py * .49);
  const q = px + .32 * Math.sin(py * .83 + px * .37) - r / 2, s = -q - r;
  let rq = Math.round(q), rr = Math.round(r), rs = Math.round(s);
  const dq = Math.abs(rq - q), dr = Math.abs(rr - r), ds = Math.abs(rs - s);
  if (dq > dr && dq > ds) rq = -rr - rs; else if (dr > ds) rr = -rq - rs;
  const row = Math.max(0, Math.min(127, rr));
  const column = ((rq + (rr - (rr & 1)) / 2) % 128 + 128) % 128;
  biomeField[y * previewSize + x] = climateCodes[row][column];
}
const active = new Set(), row = new Uint8Array(fineSize), rows = [];
const alpha = new Uint16Array(previewSize * previewSize);
const rgb = new Uint16Array(previewSize * previewSize * 3);
const palette = { 2: [90, 116, 76], 3: [49, 87, 67], 4: [116, 116, 83],
  5: [149, 150, 88], 6: [193, 159, 94], 7: [139, 151, 135], 8: [221, 225, 209],
  9: [102, 101, 95], 10: [26, 78, 51], 11: [81, 119, 106] };
let fineLand = 0, runCount = 0;
for (let y = 0; y < fineSize; y++) {
  for (const id of ends[y]) active.delete(id);
  for (const id of starts[y]) active.add(id);
  const latitude = Math.asin(1 - 2 * (y + .5) / fineSize) / radians;
  const crossing = new Map();
  for (const id of active) {
    const { a, b, key } = edges[id];
    if (!crossing.has(key)) crossing.set(key, []);
    crossing.get(key).push(a[0] + (b[0] - a[0]) * (latitude - a[1]) / (b[1] - a[1]));
  }
  row.fill(0);
  for (const key of [...crossing.keys()].sort((a, b) => (a < 0) - (b < 0))) {
    const points = crossing.get(key).sort((a, b) => a - b);
    assert(points.length % 2 === 0, `Unpaired geographic edge at row ${y}.`);
    for (let i = 0; i < points.length; i += 2) {
      const first = Math.max(0, Math.min(fineSize, Math.ceil((points[i] + 180) / 360 * fineSize - .5 - (y & 1) / 2)));
      const last = Math.max(0, Math.min(fineSize, Math.ceil((points[i + 1] + 180) / 360 * fineSize - .5 - (y & 1) / 2)));
      row.fill(key > 0 ? 1 : 0, first, last);
      if ((y & 1) && points[i] <= -180 && points[i + 1] > -180) row[fineSize - 1] = key > 0 ? 1 : 0;
    }
  }
  const runs = [];
  let begin = 0, previous = 0;
  for (let x = 0; x <= fineSize; x++) {
    let code = 0;
    if (x < fineSize && row[x]) {
      code = biomeField[Math.floor(y / 10) * previewSize + Math.floor(x / 10)];
    }
    if (code === previous) continue;
    if (previous) runs.push([begin, x - begin, previous]);
    begin = x;
    previous = code;
  }
  const buffer = Buffer.alloc(2 + runs.length * 5);
  buffer.writeUInt16LE(runs.length);
  for (let i = 0; i < runs.length; i++) {
    const [x, length, code] = runs[i];
    buffer.writeUInt16LE(x, 2 + i * 5);
    buffer.writeUInt16LE(length, 4 + i * 5);
    buffer[6 + i * 5] = code;
    fineLand += length;
    for (let pixel = Math.floor(x / 10); pixel <= Math.floor((x + length - 1) / 10); pixel++) {
      const index = Math.floor(y / 10) * previewSize + pixel;
      const covered = Math.min(x + length, (pixel + 1) * 10) - Math.max(x, pixel * 10);
      alpha[index] += covered;
      for (let channel = 0; channel < 3; channel++) rgb[index * 3 + channel] += palette[code][channel] * covered;
    }
  }
  runCount += runs.length;
  rows.push(buffer);
}
assert(fineLand / fineSize ** 2 > .27 && fineLand / fineSize ** 2 < .32);
const header = Buffer.alloc(12);
header.write('AHX1');
header.writeUInt32LE(fineSize, 4);
header.writeUInt32LE(fineSize, 8);
await output(new URL('EarthVisualHexes.bin', assets), Buffer.concat([header, ...rows]));
const scanlines = Buffer.alloc(previewSize * (previewSize * 4 + 1));
for (let y = 0; y < previewSize; y++) for (let x = 0; x < previewSize; x++) {
  const offset = y * (previewSize * 4 + 1) + 1 + x * 4;
  const index = y * previewSize + x;
  for (let channel = 0; channel < 3; channel++)
    scanlines[offset + channel] = alpha[index] ? Math.round(rgb[index * 3 + channel] / alpha[index]) : 0;
  scanlines[offset + 3] = Math.round(alpha[index] * 255 / 100);
}
function chunk(type, data) {
  const name = Buffer.from(type), body = Buffer.concat([name, data]);
  let crc = 0xffffffff;
  for (const byte of body) {
    crc ^= byte;
    for (let bit = 0; bit < 8; bit++) crc = (crc >>> 1) ^ ((crc & 1) ? 0xedb88320 : 0);
  }
  const result = Buffer.alloc(data.length + 12);
  result.writeUInt32BE(data.length);
  body.copy(result, 4);
  result.writeUInt32BE((crc ^ 0xffffffff) >>> 0, result.length - 4);
  return result;
}
const ihdr = Buffer.alloc(13);
ihdr.writeUInt32BE(previewSize);
ihdr.writeUInt32BE(previewSize, 4);
ihdr[8] = 8;
ihdr[9] = 6;
await output(new URL('EarthVisualCoverage.png', assets), Buffer.concat([
  Buffer.from([137, 80, 78, 71, 13, 10, 26, 10]),
  chunk('IHDR', ihdr), chunk('IDAT', deflateSync(scanlines)), chunk('IEND', Buffer.alloc(0))
]));
console.log(`${fineSize} x ${fineSize} visual hexes: ${runCount} land/climate runs; no gameplay map changes.`);
