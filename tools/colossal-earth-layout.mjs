import { geographicToEarthPlot } from '../anthroprocenia/ui/geography/anthroprocenia-earth-projection.js';
import { randomSource } from '../anthroprocenia/maps/earthlike-geometry.js';

// Row spans are authored on the final 128x128 odd-row hex grid, not the source map.
export const playableLandforms = [
  { name: 'Britain', continent: 'EUROPE', island: true, clear: [59, 113, 64, 119], rows: [
    [114, 63, 64], [115, 63, 64], [116, 62, 64], [117, 62, 63], [118, 62, 63], [119, 62, 62],
  ] },
  { name: 'Ireland', continent: 'EUROPE', island: true, rows: [
    [114, 59, 60], [115, 59, 60], [116, 59, 60],
  ] },
  { name: 'Brittany', continent: 'EUROPE', rows: [[112, 62, 62]] },
  { name: 'Denmark', continent: 'EUROPE', coastalRim: true,
    joins: [[66, 115], [67, 115]], rows: [[116, 66, 67], [117, 66, 66]] },
  { name: 'Scandinavia', continent: 'EUROPE', rows: [[124, 73, 73], [125, 73, 73]] },
  { name: 'Sinai', continent: 'ASIA', coastalRim: true,
    joins: [[77, 96], [80, 96]], rows: [[95, 78, 78], [96, 78, 79]] },
  { name: 'Iceland', continent: 'EUROPE', island: true, clear: [54, 120, 58, 123], rows: [
    [120, 55, 56], [121, 55, 57], [122, 56, 57],
  ] },
  { name: 'Greenland', continent: 'NORTH_AMERICA', island: true, clear: [43, 119, 55, 127], rows: [
    [119, 47, 48], [120, 46, 49], [121, 45, 50], [122, 44, 51], [123, 44, 53],
    [124, 44, 54], [125, 44, 55], [126, 43, 55], [127, 46, 52],
  ] },
  { name: 'Italia', continent: 'EUROPE', peninsula: true, clear: [64, 100, 74, 108], rows: [
    [103, 68, 69], [104, 69, 69], [105, 69, 70], [106, 68, 69], [107, 67, 68], [108, 66, 67],
  ] },
  { name: 'Sicily', continent: 'EUROPE', island: true, rows: [[98, 69, 70], [99, 69, 70]] },
  { name: 'Sardinia', continent: 'EUROPE', island: true, rows: [[103, 64, 65], [104, 64, 65], [105, 64, 65]] },
  { name: 'Corsica', continent: 'EUROPE', island: true, rows: [[107, 64, 64]] },
  { name: 'Iberia', continent: 'EUROPE', rows: [[106, 62, 63], [107, 61, 62]] },
  { name: 'Basque Country', continent: 'EUROPE', rows: [[108, 61, 62], [109, 61, 62], [110, 62, 63]] },
  { name: 'Central North Africa', continent: 'AFRICA', rows: [[100, 67, 68], [101, 67, 68]] },
  { name: 'Greece', continent: 'EUROPE', peninsula: true, rows: [
    [101, 72, 73], [102, 73, 74], [103, 72, 73], [104, 72, 73],
    [105, 72, 73], [106, 72, 73],
  ] },
  { name: 'The Balkans', continent: 'EUROPE', rows: [[107, 71, 74], [108, 70, 74]] },
  { name: 'Crete', continent: 'EUROPE', island: true, clear: [71, 97, 74, 99], rows: [[98, 72, 73]] },
  { name: 'Cyprus', continent: 'ASIA', island: true, clear: [74, 99, 77, 101], rows: [[100, 75, 75]] },
  { name: 'Malta', continent: 'EUROPE', island: true, rows: [[97, 67, 67]] },
  { name: 'Balearic Islands', continent: 'EUROPE', island: true, rows: [[103, 62, 62]] },
  { name: 'Hedjaz', continent: 'ASIA', multiple: true, rows: [
    [83, 79, 79], [84, 80, 80], [85, 80, 80], [86, 80, 80], [87, 79, 79], [88, 79, 79],
    [89, 78, 78], [90, 79, 79], [91, 78, 78], [92, 78, 78], [93, 77, 77],
  ] },
  { name: 'The Malayan Peninsula', continent: 'ASIA', peninsula: true, clear: [96, 51, 120, 77], rows: [
    [64, 101, 102], [65, 101, 102], [66, 101, 101], [67, 101, 101], [68, 101, 101],
    [69, 100, 100], [70, 100, 100], [71, 100, 100], [72, 100, 100],
    [73, 100, 100], [74, 100, 100], [75, 100, 100], [76, 100, 100], [77, 100, 100],
  ] },
  { name: 'Sumatra', continent: 'ASIA', island: true, rows: [
    [59, 99, 101], [60, 99, 100], [61, 98, 100], [62, 98, 99],
    [63, 97, 99], [64, 97, 98], [65, 97, 98], [66, 97, 98],
  ] },
  { name: 'Java', continent: 'ASIA', island: true, rows: [[55, 101, 104], [56, 101, 104], [57, 101, 102]] },
  { name: 'Bali', continent: 'ASIA', island: true, rows: [[55, 106, 106]] },
  { name: 'Lesser Sunda Islands', continent: 'ASIA', island: true, rows: [[53, 109, 112]] },
  { name: 'Borneo', continent: 'ASIA', island: true, rows: [
    [62, 104, 106], [63, 104, 106], [64, 104, 106], [65, 104, 106],
    [66, 104, 106], [67, 104, 106], [68, 104, 106],
  ] },
  { name: 'Sulawesi', continent: 'ASIA', island: true, rows: [
    [60, 108, 108], [61, 108, 110], [62, 108, 108],
    [63, 108, 108], [64, 108, 108], [65, 108, 109],
  ] },
  { name: 'New Guinea', continent: 'OCEANIA', island: true, rows: [
    [55, 118, 120], [56, 114, 120], [57, 113, 119], [58, 112, 118], [59, 112, 117],
  ] },
  { name: 'Luzon', continent: 'ASIA', island: true, joins: [[107, 77]], clear: [105, 78, 109, 85], rows: [
    [78, 107, 107], [79, 107, 107], [80, 107, 107], [81, 106, 106], [82, 106, 106], [83, 106, 107], [84, 106, 106],
  ] },
  { name: 'Visayas', continent: 'ASIA', island: true, joins: [[108, 73], [107, 78]],
    rows: [[74, 108, 108], [75, 108, 108], [76, 108, 108], [77, 107, 107]] },
  { name: 'Mindanao', continent: 'ASIA', island: true, joins: [[108, 74]],
    rows: [[70, 109, 110], [71, 108, 108], [72, 108, 108], [73, 108, 108]] },
  { name: 'Korea', continent: 'ASIA', peninsula: true, clear: [107, 99, 110, 105], rows: [
    [100, 108, 109], [101, 108, 109], [102, 108, 109], [103, 108, 109], [104, 108, 109], [105, 108, 109],
  ] },
  { name: 'Taiwan', continent: 'ASIA', island: true, clear: [106, 88, 109, 93], rows: [
    [89, 107, 108], [90, 107, 108], [91, 107, 108], [92, 107, 108],
  ] },
  { name: 'Honshu', continent: 'ASIA', island: true, clear: [110, 95, 117, 104], rows: [
    [99, 110, 111], [100, 111, 112], [101, 112, 113], [102, 112, 113],
    [103, 113, 114], [104, 113, 114], [105, 113, 113],
  ] },
  { name: 'Hokkaido', continent: 'ASIA', island: true, clear: [113, 105, 118, 113], rows: [
    [107, 114, 115], [108, 113, 114], [109, 114, 115],
  ] },
  { name: 'Kyushu', continent: 'ASIA', island: true, clear: [108, 94, 111, 98],
    rows: [[95, 109, 110], [96, 109, 110], [97, 109, 109], [98, 109, 109]] },
  { name: 'Shikoku', continent: 'ASIA', island: true, rows: [[97, 111, 112]] },
  { name: 'Baja California', continent: 'NORTH_AMERICA', peninsula: true, clear: [21, 90, 24, 98], rows: [
    [91, 23, 23], [92, 23, 23], [93, 22, 22], [94, 22, 22], [95, 21, 21],
    [96, 21, 21], [97, 21, 21], [98, 21, 22], [99, 21, 23],
  ] },
  { name: 'Mainland Mexico', continent: 'NORTH_AMERICA', multiple: true, rows: [
    [92, 29, 30], [93, 29, 29], [94, 30, 31], [95, 30, 30], [96, 24, 24], [97, 23, 24],
  ] },
  { name: 'Florida', continent: 'NORTH_AMERICA', peninsula: true, joins: [[32, 96]], clear: [33, 92, 35, 95],
    rows: [[92, 34, 34], [93, 34, 34], [94, 34, 34], [95, 34, 34], [96, 33, 34]] },
  { name: 'Cuba', continent: 'NORTH_AMERICA', island: true, clear: [34, 81, 44, 89], rows: [
    [86, 35, 37], [87, 33, 37], [88, 32, 35],
  ] },
  { name: 'Hispaniola', continent: 'NORTH_AMERICA', island: true, rows: [[83, 38, 41], [84, 38, 41]] },
  { name: 'Jamaica', continent: 'NORTH_AMERICA', island: true, rows: [[82, 34, 35], [83, 34, 35]] },
  { name: 'Puerto Rico', continent: 'NORTH_AMERICA', island: true, rows: [[81, 43, 44], [82, 43, 44]] },
  { name: 'Bahamas', continent: 'NORTH_AMERICA', island: true, rows: [[91, 36, 37], [92, 36, 37]] },
  { name: 'Hawaiian Islands', continent: 'OCEANIA', island: true, multiple: true, clear: [4, 83, 10, 89], rows: [
    [84, 8, 9], [85, 8, 9], [87, 6, 6], [89, 4, 4],
  ] },
  { name: 'North Island', continent: 'OCEANIA', island: true, clear: [120, 17, 127, 29], rows: [
    [24, 127, 127], [25, 126, 127], [26, 126, 126], [27, 125, 126], [28, 125, 125],
  ] },
  { name: 'South Island', continent: 'OCEANIA', island: true, rows: [
    [16, 120, 121], [17, 120, 121], [18, 121, 122], [19, 121, 123],
    [20, 122, 123], [21, 122, 124], [22, 123, 124],
  ] },
  { name: 'Madagascar', continent: 'AFRICA', island: true, rows: [
    [37, 81, 81], [38, 82, 82], [39, 81, 82], [40, 81, 82], [41, 81, 82],
    [42, 82, 82], [43, 81, 82], [44, 82, 83], [45, 81, 82], [46, 82, 83],
    [47, 82, 82], [48, 83, 83],
  ] },
  { name: 'Australia', continent: 'AUSTRALIA', rows: [[43, 115, 115]] },
  { name: 'Central America', continent: 'NORTH_AMERICA', peninsula: true, rows: [
    [74, 34, 35], [75, 33, 35],
    [76, 32, 34], [77, 32, 33], [78, 31, 33], [79, 31, 32], [80, 30, 32], [81, 30, 31],
  ] },
  { name: 'Panama', continent: 'NORTH_AMERICA', coastalRim: true,
    joins: [[35, 74], [36, 71]], rows: [[72, 36, 36], [73, 35, 35]] },
];

export const minorIslands = [
  ['Tonga', -175.2, -21.14], ['Tahiti', -149.43, -17.65],
  ['Palau', 134.5, 7.5], ['Guam', 144.8, 13.4], ['Caroline Islands', 158.2, 6.9],
  ['Marshall Islands', 171.2, 7.1], ['Kiribati', 173, 1.4],
  ['Solomon Islands', 160, -9], ['Vanuatu', 167, -16], ['Fiji', 178, -18],
  ['Samoa', -172, -14], ['New Caledonia', 165.5, -21.5],
  ['Marquesas Islands', -139.5, -9], ['Rapa Nui', -109.35, -27.1],
  ['Cocos Islands', 96.8, -12.2], ['Chagos Islands', 72.5, -6.2], ['Seychelles', 55.5, -4.6],
  ['Zanzibar', 39.2, -6.2], ['Barbados', -59.5, 13.2], ['Trinidad', -61.3, 10.4],
  ['Western Aleutian Islands', 172, 52], ['Central Aleutian Islands', -175, 52],
  ['Eastern Aleutian Islands', -166, 54],
];
for (const [name, longitude, latitude] of minorIslands) {
  const { x, y } = geographicToEarthPlot(longitude, latitude);
  const continent = /Seychelles|Zanzibar/.test(name) ? 'AFRICA' : /Cocos|Chagos/.test(name) ? 'ASIA' :
    /Barbados|Trinidad|Aleutian/.test(name) ? 'NORTH_AMERICA' : 'OCEANIA';
  const column = name === 'Tonga' ? x - 1 : continent === 'AFRICA' ? x + 2 : x;
  playableLandforms.push({ name, continent, island: true,
    rows: [[y, column, column]] });
}

export const migrationRoutes = [
  ['The Malayan Peninsula', 'Sumatra'], ['Sumatra', 'Java'], ['Java', 'Bali'],
  ['Bali', 'Lesser Sunda Islands'], ['Borneo', 'Luzon'], ['Luzon', 'Visayas'],
  ['Visayas', 'Mindanao'], ['Mindanao', 'Sulawesi'], ['Sulawesi', 'New Guinea'],
  ['Lesser Sunda Islands', 'New Guinea'], ['Mindanao', 'Palau'], ['Palau', 'Guam'],
  ['Guam', 'Caroline Islands'], ['Caroline Islands', 'Marshall Islands'], ['Marshall Islands', 'Kiribati'],
  ['Kiribati', 'Fiji'], ['New Guinea', 'Solomon Islands'], ['Solomon Islands', 'Vanuatu'],
  ['Vanuatu', 'New Caledonia'], ['New Caledonia', 'North Island'], ['North Island', 'South Island'],
  ['Vanuatu', 'Fiji'], ['Fiji', 'Tonga'], ['Tonga', 'Samoa'], ['Samoa', 'Tahiti'],
  ['Tahiti', 'Marquesas Islands'], ['Marquesas Islands', 'Hawaiian Islands'], ['Tahiti', 'Rapa Nui'],
  ['Sumatra', 'Cocos Islands'], ['Cocos Islands', 'Chagos Islands'], ['Chagos Islands', 'Seychelles'],
  ['Seychelles', 'Zanzibar'], ['Zanzibar', 'Madagascar'], ['Madagascar', 'Chagos Islands'],
  ['New Guinea', 'Australia'], ['Australia', 'New Caledonia'], ['Australia', 'South Island'],
  ['Luzon', 'Taiwan'], ['Taiwan', 'Kyushu'], ['Kyushu', 'Shikoku'], ['Shikoku', 'Honshu'],
  ['Honshu', 'Hokkaido'], ['Hokkaido', 'Western Aleutian Islands'],
  ['Western Aleutian Islands', 'Central Aleutian Islands'], ['Central Aleutian Islands', 'Eastern Aleutian Islands'],
  ['Eastern Aleutian Islands', 'Hawaiian Islands'],
  ['Trinidad', 'Barbados'], ['Barbados', 'Puerto Rico'], ['Puerto Rico', 'Hispaniola'],
  ['Hispaniola', 'Cuba'], ['Cuba', 'Jamaica'], ['Cuba', 'Bahamas'],
  ['Sumatra', 'Borneo'], ['Borneo', 'Sulawesi'], ['Bali', 'Australia'],
  ['Palau', 'New Guinea'], ['Guam', 'Honshu'], ['Marshall Islands', 'Hawaiian Islands'],
  ['Kiribati', 'Tahiti'], ['Fiji', 'North Island'], ['Rapa Nui', 'South America'],
  ['Eastern Aleutian Islands', 'Alaska'], ['Taiwan', 'Mainland Asia'], ['Kyushu', 'Mainland Asia'],
  ['Chagos Islands', 'India'], ['Seychelles', 'Eastern Africa'],
  ['Britain', 'Ireland'], ['Britain', 'Iceland'], ['Iceland', 'Greenland'],
  ['Iceland', 'Scandinavia'], ['Britain', 'Mainland Europe'],
  ['Corsica', 'Sardinia'], ['Sardinia', 'Sicily'], ['Sicily', 'Italia'],
  ['Sicily', 'Malta'], ['Crete', 'Greece'], ['Crete', 'Cyprus'],
  ['Balearic Islands', 'Iberia'], ['Cuba', 'Florida'], ['Bahamas', 'Florida'],
  ['Jamaica', 'Central America'], ['Trinidad', 'South America'],
];

function hexDirections(index, width = 128, height = 128) {
  const x = index % width, y = Math.floor(index / width), east = x + (y & 1);
  return [[east, y + 1], [x + 1, y], [east, y - 1], [east - 1, y - 1], [x - 1, y], [east - 1, y + 1]]
    .map(([col, row]) => row >= 0 && row < height ? row * width + (col + width) % width : -1);
}

export function hexNeighbors(index, width = 128, height = 128) {
  return hexDirections(index, width, height).filter(index => index >= 0);
}

export function applyPlayableEarthLayout(mask, africanPlots = new Set()) {
  if (mask.length !== 128 * 128) throw new Error('Playable Earth layout requires the authored 128x128 grid.');
  const names = {}, continents = {}, cells = new Map();
  for (const index of africanPlots) continents[index] = 'CONTINENT_AFRICA';
  for (const form of playableLandforms) {
    if (form.clear) {
      const [x0, y0, x1, y1] = form.clear;
      for (let y = y0; y <= y1; y++) for (let x = x0; x <= x1; x++) mask[y * 128 + x] = 0;
    }
    const plots = new Set();
    for (const [y, x0, x1] of form.rows) for (let x = x0; x <= x1; x++) plots.add(y * 128 + (x + 128) % 128);
    cells.set(form.name, plots);
    for (const index of plots) {
      if (names[index]) throw new Error(`Earth landforms overlap: ${form.name} and ${names[index]}.`);
      names[index] = form.name;
      continents[index] = `CONTINENT_${form.continent}`;
    }
  }
  // Keep the entire six-neighbor shoreline open, including odd-row diagonal contacts.
  for (const form of playableLandforms.filter(form =>
    form.island || form.coastalRim || form.peninsula && form.name !== 'Central America')) {
    const joins = new Set((form.joins || []).map(([x, y]) => y * 128 + x));
    const north = Math.max(...form.rows.map(row => row[0]));
    for (const index of cells.get(form.name)) for (const next of hexNeighbors(index)) {
      const mainland = form.peninsula && Math.floor(next / 128) > north || joins.has(next);
      if (names[next] && names[next] !== form.name && !mainland) throw new Error(`Earth landforms touch: ${form.name} and ${names[next]}.`);
      if (!names[next] && !mainland) mask[next] = 0;
    }
    for (const index of joins) mask[index] = 1;
  }
  for (const index of Object.keys(names)) mask[index] = 1;
  const redSea = [];
  const suez = geographicToEarthPlot(32.6, 29.6);
  const aden = geographicToEarthPlot(43.4, 12.7), outlet = geographicToEarthPlot(49, 12);
  const anchors = [{ x: suez.x + 2, y: suez.y },
    ...[[94, 77], [93, 76], [92, 77], [91, 77], [90, 78], [89, 77], [88, 78],
      [87, 78], [86, 79], [85, 79], [84, 79], [83, 78], [82, 79], [82, 80], [81, 80]]
      .map(([y, x]) => ({ x, y })),
    { x: aden.x + 2, y: aden.y }, { x: outlet.x + 2, y: outlet.y }];
  for (let i = 1; i < anchors.length; i++) {
    const from = anchors[i - 1], to = anchors[i];
    let index = from.y * 128 + from.x;
    const target = to.y * 128 + to.x;
    const distance = id => {
      const x = id % 128, y = Math.floor(id / 128);
      const q = x - (y - (y & 1)) / 2, tq = to.x - (to.y - (to.y & 1)) / 2;
      return Math.max(Math.abs(q - tq), Math.abs(y - to.y), Math.abs(q + y - tq - to.y));
    };
    while (true) {
      if (names[index]) throw new Error(`Red Sea conflicts with ${names[index]}.`);
      mask[index] = 0; redSea.push(index);
      if (index === target) break;
      const next = hexNeighbors(index).find(next => distance(next) < distance(index));
      if (next === undefined) throw new Error('Unable to connect the Red Sea.');
      index = next;
    }
  }
  // Suez joins Africa on the west and Arabia on the east, not another African tile.
  continents[96 * 128 + 77] = 'CONTINENT_AFRICA';
  continents[96 * 128 + 80] = 'CONTINENT_ASIA';
  return { names, continents, redSea: [...new Set(redSea)], cells };
}

export const migrationLandfalls = Object.fromEntries([
  ['Mainland Asia', 121, 30, 'ASIA'], ['India', 73.5, 17, 'ASIA'],
  ['Eastern Africa', 39, -8, 'AFRICA'], ['Alaska', -160, 60, 'NORTH_AMERICA'],
  ['South America', -75, 5, 'SOUTH_AMERICA'], ['Mainland Europe', 2.35, 48.86, 'EUROPE'],
].map(([name, longitude, latitude, continent]) => {
  const point = geographicToEarthPlot(longitude, latitude);
  if (continent === 'AFRICA') point.x += 2;
  return [name, { ...point, continent: `CONTINENT_${continent}` }];
}));

export function migrationShorelines(raster, layout, name) {
  const isWater = index => /COAST|OCEAN/.test(raster[index % 128][Math.floor(index / 128)][0]);
  let plots = layout.cells.get(name);
  if (!plots) {
    const landfall = migrationLandfalls[name];
    if (!landfall) throw new Error(`Missing migration landfall ${name}.`);
    const remaining = new Set();
    for (let dy = -3; dy <= 3; dy++) for (let dx = -3; dx <= 3; dx++) {
      const y = landfall.y + dy, x = (landfall.x + dx + 128) % 128;
      if (y < 0 || y >= 128 || isWater(y * 128 + x) || raster[x][y][2] !== landfall.continent) continue;
      remaining.add(y * 128 + x);
    }
    plots = new Set();
    while (remaining.size) {
      const queue = [[...remaining][0]], component = new Set(queue);
      remaining.delete(queue[0]);
      for (let cursor = 0; cursor < queue.length; cursor++) for (const next of hexNeighbors(queue[cursor])) {
        if (!remaining.delete(next)) continue;
        component.add(next); queue.push(next);
      }
      if (component.size > plots.size) plots = component;
    }
    if (plots.size < 4) throw new Error(`No substantial native mainland near ${name}.`);
  }
  return new Set([...plots].flatMap(index => hexNeighbors(index)).filter(isWater));
}

export function connectMigrationCoasts(raster, layout) {
  const isWater = index => index >= 0 && /COAST|OCEAN/.test(raster[index % 128][Math.floor(index / 128)][0]);
  const ocean = new Set([64 * 128]), oceanQueue = [...ocean];
  if (!isWater(oceanQueue[0])) throw new Error('Earth marine routes require an open central Pacific.');
  for (let cursor = 0; cursor < oceanQueue.length; cursor++) for (const next of hexNeighbors(oceanQueue[cursor])) {
    if (!isWater(next) || ocean.has(next)) continue;
    ocean.add(next); oceanQueue.push(next);
  }
  const shore = name => new Set([...migrationShorelines(raster, layout, name)].filter(index => ocean.has(index)));
  const marinePath = (starts, target, random, label) => {
    const queue = [...starts], parent = new Map(queue.map(index => [index, -1]));
    const turn = Math.floor(random() * 6);
    let end = queue.find(index => target.has(index));
    for (let cursor = 0; cursor < queue.length && end === undefined; cursor++) {
      const directions = hexDirections(queue[cursor]);
      for (let side = 0; side < 6; side++) {
        const next = directions[(turn + side) % 6];
        if (parent.has(next) || !ocean.has(next)) continue;
        parent.set(next, queue[cursor]); queue.push(next);
        if (target.has(next)) { end = next; break; }
      }
    }
    if (end === undefined) throw new Error(`No marine migration route for ${label}.`);
    const plots = [];
    for (let index = end; index !== -1; index = parent.get(index)) plots.push(index);
    return plots.reverse();
  };
  const paths = [];
  for (const [from, to] of migrationRoutes) {
    const label = `${from}/${to}`;
    let seed = 2166136261;
    for (const character of label) seed = Math.imul(seed ^ character.charCodeAt(0), 16777619);
    const random = randomSource(seed), direct = marinePath(shore(from), shore(to), random, label);
    const controls = [direct[0]];
    let side = random() < 0.5 ? -1 : 1;
    for (let i = 5; i < direct.length - 3; i += 6 + Math.floor(random() * 4)) {
      const direction = hexDirections(direct[i]).indexOf(direct[i + 1]);
      let control = direct[i];
      const offset = (direction + side * (1 + Math.floor(random() * 2)) + 6) % 6;
      const amplitude = 2 + Math.floor(random() * 2);
      for (let step = 0; step < amplitude; step++) {
        const next = hexDirections(control)[offset];
        if (!ocean.has(next)) break;
        control = next;
      }
      controls.push(control); side = -side;
    }
    controls.push(direct[direct.length - 1]);
    const walked = [];
    for (let i = 1; i < controls.length; i++) {
      const part = marinePath([controls[i - 1]], new Set([controls[i]]), random, label);
      walked.push(...(i === 1 ? part : part.slice(1)));
    }
    // Erase only closed loops; retain the seeded lateral excursions.
    const plots = [], positions = new Map();
    for (const index of walked) {
      if (positions.has(index)) {
        while (plots.length > positions.get(index) + 1) positions.delete(plots.pop());
      } else { positions.set(index, plots.length); plots.push(index); }
    }
    const corridor = new Set(), sections = [];
    let width = 1, nextWidth = 0, bank = 1;
    for (let i = 0; i < plots.length; i++) {
      if (i === nextWidth) {
        width = 1 + Math.floor(random() * 3); bank = random() < 0.5 ? -1 : 1;
        nextWidth = i + 5 + Math.floor(random() * 5);
      }
      const directions = hexDirections(plots[i]);
      const next = plots[i + 1] === undefined ? plots[i - 1] : plots[i + 1];
      const direction = next === undefined ? 0 : directions.indexOf(next);
      const lateralWater = index => isWater(index) && !positions.has(index);
      const left = [1, 2].map(offset => directions[(direction + offset) % 6]).find(lateralWater);
      const right = [1, 2].map(offset => directions[(direction + 6 - offset) % 6]).find(lateralWater);
      const crossSection = [plots[i]];
      if (width === 3) {
        if (left !== undefined) crossSection.push(left);
        if (right !== undefined) crossSection.push(right);
      } else if (width === 2) {
        const extra = bank < 0 ? (left === undefined ? right : left) : (right === undefined ? left : right);
        if (extra !== undefined) crossSection.push(extra);
      }
      for (const index of crossSection) corridor.add(index);
      sections.push({ plot: plots[i], width: crossSection.length, plots: crossSection });
    }
    for (const index of corridor) {
      const row = raster[index % 128][Math.floor(index / 128)];
      row[0] = 'TERRAIN_COAST'; row[1] = -1;
    }
    paths.push({ from, to, shortestLength: direct.length, plots, sections, corridor: [...corridor] });
  }
  return paths;
}

export const homelandLandforms = {
  ENGLAND: 'Britain', GREAT_BRITAIN: 'Britain', ANTHRO_BRITONS: 'Britain',
  ANTHRO_PICTISH: 'Britain', ANTHRO_CALEDONIA: 'Britain', ANTHRO_SCOTLAND: 'Britain',
  ANTHRO_GAELS: 'Ireland', ANTHRO_IRELAND: 'Ireland', ANTHRO_IRELAND_MODERN: 'Ireland',
  ICELAND: 'Iceland', ROME: 'Italia', ANTHRO_PAPAL_STATES: 'Italia', ANTHRO_VATICAN: 'Italia',
  GREECE: 'Greece', SILLA: 'Korea', GORYEO: 'Korea', JOSEON: 'Korea',
  HEIAN: 'Honshu', SENGOKU: 'Honshu', MEIJI: 'Honshu',
  MAJAPAHIT: 'Java', ANTHRO_JAVANESE: 'Java', ANTHRO_INDONESIA: 'Java',
  ANTHRO_HAITI: 'Hispaniola', ANTHRO_DOMINICAN: 'Hispaniola', ANTHRO_TAINO_EXPLORATION: 'Hispaniola',
  PIRATE_REPUBLIC: 'Bahamas',
  HAWAII: 'Hawaiian Islands', TONGA: 'Tonga', ANTHRO_TAHITI: 'Tahiti',
  CARTHAGE: 'Central North Africa', ANTHRO_IBERIA: 'Iberia',
  ANTHRO_MADAGASCAR: 'Madagascar',
};
