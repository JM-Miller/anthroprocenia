import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFile } from 'node:fs/promises';
import { loadModule } from './load.mjs';
import { playableLandforms, hexNeighbors, migrationRoutes, homelandLandforms, minorIslands,
  migrationShorelines, connectMigrationCoasts } from '../tools/colossal-earth-layout.mjs';
import { geographicToEarthPlot, earthPlotToGeographic, geographicDistanceKm } from '../anthroprocenia/ui/geography/anthroprocenia-earth-projection.js';

const generated = await loadModule('../../maps/colossal-earth/anthro-colossal-earth-data.js');
const { gameplayRegionNames: names } = await loadModule('../../maps/colossal-earth/anthro-colossal-earth-source.js');
const raster = generated.GetMap();
const water = index => /COAST|OCEAN/.test(raster[index % 128][Math.floor(index / 128)][0]);
const coast = index => raster[index % 128][Math.floor(index / 128)][0] === 'TERRAIN_COAST';
const cells = form => new Set(form.rows.flatMap(([y, x0, x1]) =>
  Array.from({ length: x1 - x0 + 1 }, (_, dx) => y * 128 + (x0 + dx + 128) % 128)));
const layout = { cells: new Map(playableLandforms.map(form => [form.name, cells(form)])) };
function flood(seeds, allowed) {
  const seen = new Set(seeds.filter(allowed)), queue = [...seen];
  for (let cursor = 0; cursor < queue.length; cursor++) for (const next of hexNeighbors(queue[cursor])) {
    if (seen.has(next) || !allowed(next)) continue;
    seen.add(next); queue.push(next);
  }
  return seen;
}

test('authored island components have open hex-water separation and correct region/continent definitions', () => {
  for (const form of playableLandforms) {
    const plots = cells(form), joins = new Set((form.joins || []).map(([x, y]) => y * 128 + x));
    for (const index of plots) {
      assert.equal(water(index), false, `${form.name} lost land at ${index}`);
      assert.equal(names[index], form.name);
      assert.equal(raster[index % 128][Math.floor(index / 128)][2], `CONTINENT_${form.continent}`);
      assert.ok(!/MOUNTAIN/.test(raster[index % 128][Math.floor(index / 128)][0]), `${form.name} has an impassable bottleneck`);
      if (form.island) for (const next of hexNeighbors(index)) {
        assert.ok(plots.has(next) || joins.has(next) || water(next), `${form.name} touches foreign land at ${next}`);
      }
    }
    if (!form.multiple) assert.equal(flood([[...plots][0]], index => plots.has(index)).size, plots.size, form.name);
  }
});

test('narrow peninsulas remain connected to their mainland and preserve their marine side rims', () => {
  for (const form of playableLandforms.filter(form => form.peninsula)) {
    const plots = cells(form), ys = form.rows.map(row => row[0]);
    const joins = new Set((form.joins || []).map(([x, y]) => y * 128 + x));
    const bottom = [...plots].filter(index => Math.floor(index / 128) === Math.min(...ys));
    const top = [...plots].filter(index => Math.floor(index / 128) === Math.max(...ys));
    assert.equal(flood(bottom, index => plots.has(index)).size, plots.size, form.name);
    if (form.name === 'Korea' || form.name === 'Central America') for (const removed of plots) {
      assert.ok(top.some(index => flood(bottom, index => plots.has(index) && index !== removed).has(index)),
        `${form.name} acquired an unintended one-hex chokepoint`);
    }
    const north = top.flatMap(index => hexNeighbors(index)).filter(index => !plots.has(index) && !water(index));
    assert.ok(north.length >= (form.name === 'The Malayan Peninsula' ? 1 : 2), `${form.name} lost its mainland connection`);
    if (form.name !== 'Central America') for (const index of plots) for (const next of hexNeighbors(index)) {
      if (plots.has(next) || joins.has(next) || Math.floor(next / 128) > Math.max(...ys)) continue;
      assert.ok(coast(next), `${form.name} has an unintended side connection at ${next}`);
    }
  }
});

test('Denmark and Sinai are oppositely facing three-hex coastal triangles with their intended land joins', () => {
  for (const name of ['Denmark', 'Sinai']) {
    const form = playableLandforms.find(form => form.name === name), plots = cells(form);
    const joins = new Set(form.joins.map(([x, y]) => y * 128 + x));
    assert.equal(plots.size, 3);
    const rows = new Map(form.rows.map(([y, x0, x1]) => [y, x1 - x0 + 1]));
    assert.equal(rows.get(Math.max(...rows.keys())), name === 'Denmark' ? 1 : 2);
    for (const index of plots) for (const next of hexNeighbors(index)) {
      if (plots.has(next)) continue;
      assert.ok(joins.has(next) ? !water(next) : coast(next), `${name}: incorrect rim at ${next}`);
    }
  }
  assert.equal(names[112 * 128 + 62], 'Brittany');
  assert.ok(!water(112 * 128 + 63), 'Brittany must join France');
});

test('Red Sea is open from Suez to the Gulf of Aden and Panama connects both American mainlands', () => {
  const start = 95 * 128 + 77, outlet = 77 * 128 + 83;
  assert.ok(flood([start], water).has(outlet), 'Red Sea has a closed water gap');
  assert.ok(coast(start) && coast(outlet));
  assert.equal(raster[77][96][2], 'CONTINENT_AFRICA');
  assert.equal(raster[80][96][2], 'CONTINENT_ASIA');
  assert.ok(flood([81 * 128 + 30], index => !water(index)).has(70 * 128 + 38), 'Panama is broken');
});

test('expanded marine routes have continuous 1/2/3-tile cross-sections and connect their intended island/mainland shores', () => {
  assert.equal(generated.migrationPaths.length, migrationRoutes.length);
  assert.ok(generated.migrationPaths.length > 52, 'new island/mainland connections must be baked into the map');
  const widths = new Set();
  for (const route of generated.migrationPaths) {
    assert.ok(route.plots.length);
    assert.equal(new Set(route.plots).size, route.plots.length, 'meanders must not contain closed loops');
    assert.ok(migrationShorelines(raster, layout, route.from).has(route.plots[0]), route.from);
    assert.ok(migrationShorelines(raster, layout, route.to).has(route.plots.at(-1)), route.to);
    const corridor = new Set(route.corridor);
    assert.equal(route.sections.length, route.plots.length);
    const expected = new Set();
    for (let i = 0; i < route.sections.length; i++) {
      const section = route.sections[i];
      assert.equal(section.plot, route.plots[i]);
      assert.equal(section.width, section.plots.length);
      assert.ok(section.width >= 1 && section.width <= 3);
      assert.equal(section.plots[0], section.plot);
      assert.equal(new Set(section.plots).size, section.width);
      for (const index of section.plots) {
        assert.ok(index === section.plot || hexNeighbors(section.plot).includes(index), 'corridor widened beyond its cross-section');
        assert.ok(coast(index), 'cross-sections must remain native marine water');
        expected.add(index);
      }
      widths.add(section.width);
    }
    assert.deepEqual(corridor, expected);
    for (const index of corridor) assert.ok(coast(index), `${route.from}/${route.to}: land or deep water in the corridor`);
    for (let i = 0; i < route.plots.length; i++) {
      assert.ok(coast(route.plots[i]), `${route.from}/${route.to}: not coastal water`);
      if (i) assert.ok(hexNeighbors(route.plots[i - 1]).includes(route.plots[i]));
    }
    assert.equal(flood([route.plots[0]], index => corridor.has(index)).size, corridor.size);
  }
  assert.deepEqual([...widths].sort(), [1, 2, 3]);
  const networks = ['Sumatra', 'Trinidad', 'Britain', 'Malta'].map(name =>
    flood([...migrationShorelines(raster, layout, name)].filter(coast), coast));
  for (const name of new Set(migrationRoutes.flat())) {
    const form = playableLandforms.find(form => form.name === name);
    if (!form) continue;
    for (const index of layout.cells.get(name)) {
      const adjacentWater = hexNeighbors(index).filter(water);
      assert.ok(!adjacentWater.length || adjacentWater.some(next => networks.some(network => network.has(next))),
        `${name} is off the coastal navigation network`);
    }
  }
  assert.ok(flood([43 * 128 + 115], index => !water(index)).has(37 * 128 + 111),
    'the route endpoint must be on mainland Australia');
});

test('marine meanders exceed shortest water paths and rebuild identically without unseeded randomness', () => {
  let longRoutes = 0, meanders = 0;
  for (const route of generated.migrationPaths) {
    const targets = migrationShorelines(raster, layout, route.to);
    const starts = [...migrationShorelines(raster, layout, route.from)];
    const queue = starts.map(plot => [plot, 1]), seen = new Set(starts);
    let shortest;
    for (let cursor = 0; cursor < queue.length; cursor++) {
      const [plot, length] = queue[cursor];
      if (targets.has(plot)) { shortest = length; break; }
      for (const next of hexNeighbors(plot)) if (water(next) && !seen.has(next)) {
        seen.add(next); queue.push([next, length + 1]);
      }
    }
    assert.equal(route.shortestLength, shortest, 'detour measurements must use the actual shortest water path');
    if (shortest >= 10) {
      longRoutes++;
      if (route.plots.length >= shortest + 2) meanders++;
    }
  }
  assert.ok(longRoutes >= 10);
  assert.ok(meanders >= longRoutes * 0.6, 'most long connectors must actually meander instead of following shortest paths');
  assert.equal(JSON.stringify(connectMigrationCoasts(generated.GetMap(), layout)), JSON.stringify(generated.migrationPaths));
});

test('isolated open-ocean connector sections really render at one, two and three tiles wide', () => {
  const owners = new Map(), nativeWidths = new Set();
  generated.migrationPaths.forEach((route, id) => {
    for (const plot of route.corridor) {
      if (!owners.has(plot)) owners.set(plot, new Set());
      owners.get(plot).add(id);
    }
  });
  generated.migrationPaths.forEach((route, id) => {
    for (let i = 2; i < route.plots.length - 2; i++) {
      const plot = route.plots[i], neighbors = hexNeighbors(plot);
      if (neighbors.length !== 6) continue;
      const direction = neighbors.indexOf(route.plots[i + 1]);
      if (hexNeighbors(route.plots[i - 1]).indexOf(plot) !== direction) continue;
      const nearby = new Set([plot, ...neighbors, ...neighbors.flatMap(next => hexNeighbors(next))]);
      if ([...nearby].some(index => !water(index))) continue;
      if ([...nearby].some(index => owners.has(index) && [...owners.get(index)].some(owner => owner !== id))) continue;
      if ([...nearby].some(index => route.plots.includes(index) && !route.plots.slice(i - 2, i + 3).includes(index))) continue;
      const left = neighbors[(direction + 1) % 6], right = neighbors[(direction + 5) % 6];
      nativeWidths.add(1 + Number(coast(left)) + Number(coast(right)));
    }
  });
  assert.deepEqual([...nativeWidths].sort(), [1, 2, 3], 'mixed widths must exist in native terrain, not just route metadata');
});

test('requested island counts, narrow rows, Italian boot and New Zealand dimensions are baked into the raster', () => {
  const plotsFor = name => cells(playableLandforms.find(form => form.name === name));
  for (const name of ['Corsica', 'Cyprus', 'Bali', 'Malta', 'Balearic Islands', ...minorIslands.map(row => row[0])]) {
    const plots = plotsFor(name);
    assert.equal(plots.size, 1, `${name} must be one tile`);
    assert.equal(flood([[...plots][0]], index => !water(index)).size, 1, `${name} has extra connected land`);
  }
  const hawaii = plotsFor('Hawaiian Islands'), remaining = new Set(hawaii), sizes = [];
  while (remaining.size) {
    const component = flood([[...remaining][0]], index => hawaii.has(index));
    sizes.push(component.size);
    for (const index of component) remaining.delete(index);
  }
  assert.deepEqual(sizes.sort((a, b) => a - b), [1, 1, 4]);
  assert.ok(coast(119 * 128 + 61), "Britain's northwestern tile must be marine coast");
  assert.ok(coast(119 * 128 + 63), "Britain's northeastern tile must be marine coast");
  for (const name of ['Italia', 'Greece', 'The Malayan Peninsula', 'Honshu', 'Hokkaido', 'Kyushu', 'Shikoku']) {
    const rows = new Map();
    for (const plot of plotsFor(name)) {
      const y = Math.floor(plot / 128);
      rows.set(y, (rows.get(y) || 0) + 1);
    }
    assert.ok([...rows.values()].every(width => width <= 2), name);
  }
  assert.deepEqual([...plotsFor('Crete')].sort((a, b) => a - b), [98 * 128 + 72, 98 * 128 + 73]);
  const sundas = [...plotsFor('Lesser Sunda Islands')];
  assert.ok(sundas.length >= 3 && sundas.length <= 4);
  assert.equal(new Set(sundas.map(plot => Math.floor(plot / 128))).size, 1);
  const north = plotsFor('North Island');
  for (const [y, oldWidth] of [[24, 2], [25, 3], [26, 2], [27, 3], [28, 2]]) {
    assert.equal([...north].filter(plot => Math.floor(plot / 128) === y).length, oldWidth - 1);
  }
  const southRows = [...plotsFor('South Island')].map(plot => Math.floor(plot / 128));
  assert.equal(Math.max(...southRows) - Math.min(...southRows) + 1, 7);
  assert.ok(plotsFor('Italia').has(103 * 128 + 69), 'Calabrian toe');
  assert.ok(plotsFor('Italia').has(105 * 128 + 70), 'Apulian heel');
  assert.ok(coast(104 * 128 + 70), 'the Ionian notch separates the ankle and heel');
  assert.ok(geographicDistanceKm({ longitude: 15.65, latitude: 38.11 }, earthPlotToGeographic(69, 103)) < 230);
  assert.ok(geographicDistanceKm({ longitude: 18.36, latitude: 39.8 }, earthPlotToGeographic(70, 105)) < 230);
});

test('Philippines and Sulawesi form connected one-cell-thick branches with water between their arms', () => {
  for (const group of [['Luzon', 'Visayas', 'Mindanao'], ['Sulawesi']]) {
    const plots = new Set(group.flatMap(name => [...cells(playableLandforms.find(form => form.name === name))]));
    assert.equal(flood([[...plots][0]], index => plots.has(index)).size, plots.size, `${group}: broken land chain`);
    const edges = [...plots].reduce((total, index) => total + hexNeighbors(index).filter(next => plots.has(next)).length, 0) / 2;
    assert.equal(edges, plots.size - 1, `${group}: solid patches instead of thin branches`);
    assert.ok([...plots].every(index => hexNeighbors(index).some(water)), 'every branch retains a shoreline');
  }
  for (let y = 62; y <= 64; y++) for (let x = 109; x <= 111; x++) {
    assert.ok(water(y * 128 + x), 'Sulawesi arm interiors must be marine water');
  }
  const sulawesi = [...layout.cells.get('Sulawesi')].map(plot => plot % 128);
  assert.equal(Math.max(...sulawesi) - Math.min(...sulawesi) + 1, 5 - 2, 'Sulawesi must be two columns thinner');
});

test('Baja is conical, Malaya has a one-wide shaft and square tip, and Florida/Scandinavia extend one row', () => {
  const widths = name => {
    const rows = new Map();
    for (const plot of layout.cells.get(name)) {
      const y = Math.floor(plot / 128);
      rows.set(y, (rows.get(y) || 0) + 1);
    }
    return rows;
  };
  const baja = widths('Baja California');
  assert.equal(baja.get(99), 3);
  assert.equal(baja.get(98), 2);
  for (const [y, width] of baja) if (y < 98) assert.equal(width, 1);
  const malaya = widths('The Malayan Peninsula');
  for (const [y, width] of malaya) assert.equal(width, y === 64 || y === 65 ? 2 : 1);
  assert.deepEqual([...layout.cells.get('The Malayan Peninsula')].filter(plot => Math.floor(plot / 128) <= 65).sort(),
    [64 * 128 + 101, 64 * 128 + 102, 65 * 128 + 101, 65 * 128 + 102].sort());
  assert.equal(Math.min(...widths('Florida').keys()), 93 - 1);
  assert.ok(flood([92 * 128 + 34], index => !water(index)).has(97 * 128 + 33), 'Florida must join its mainland');
  assert.equal(Math.max(...widths('Scandinavia').keys()), 124 + 1);
  assert.ok(flood([125 * 128 + 73], index => !water(index)).has(123 * 128 + 73), 'the new Scandinavian tip must remain attached');
});

test('Japan follows the southwest/eastward Honshu arc and keeps its four principal islands separate', () => {
  for (const [longitude, latitude] of [[130.94, 34.18], [135.77, 35.01], [139.69, 35.69], [141, 41]]) {
    const point = geographicToEarthPlot(longitude, latitude);
    const distance = Math.min(...[...layout.cells.get('Honshu')].map(plot =>
      geographicDistanceKm({ longitude, latitude }, earthPlotToGeographic(plot % 128, Math.floor(plot / 128)))));
    assert.ok(distance < 230, `Honshu's geographic arc misses ${longitude},${latitude}`);
    assert.ok(layout.cells.get('Honshu').has(point.y * 128 + point.x));
  }
  const islands = ['Honshu', 'Hokkaido', 'Kyushu', 'Shikoku'];
  for (const name of islands) {
    const plots = layout.cells.get(name);
    const connected = flood([[...plots][0]], index => !water(index));
    assert.equal(connected.size, plots.size, `${name} has an unwanted strait closure or ghost island extension`);
  }
  assert.ok(coast(106 * 128 + 114), 'Tsugaru Strait must separate Honshu and Hokkaido');
  assert.ok(coast(98 * 128 + 110), 'Kanmon Strait must separate Honshu and Kyushu');
});

test('mainland Mexico gains one or two tiles per row while the Gulf of California remains open', () => {
  for (const [y, oldWidth, increase] of [[92, 4, 2], [93, 4, 1], [94, 5, 2], [95, 5, 1], [96, 10, 1], [97, 10, 2]]) {
    let west = 25, east = 25;
    while (!water(y * 128 + west - 1)) west--;
    while (!water(y * 128 + east + 1)) east++;
    assert.equal(east - west + 1, oldWidth + increase, `mainland widening at row ${y}`);
  }
  assert.ok(flood([97 * 128 + 22], water).has(91 * 128 + 24), 'Gulf of California was filled or cut off');
  for (const plot of layout.cells.get('Mainland Mexico')) {
    assert.ok(flood([plot], index => !water(index)).has(85 * 128 + 28), 'widening must attach to mainland Mexico');
  }
  const panama = layout.cells.get('Panama');
  assert.equal(panama.size, 2);
  for (const removed of panama) {
    assert.ok(!flood([81 * 128 + 30], index => !water(index) && index !== removed).has(70 * 128 + 38),
      'the Panama connection must be exactly one tile wide');
  }
});

test('Hedjaz widens west without closing the locally shifted Red Sea or replacing either landmass interior', () => {
  for (const [y, oldWest] of [[83, 80], [84, 81], [85, 81], [86, 81], [87, 80], [88, 80],
    [89, 79], [90, 80], [91, 79], [92, 79], [93, 78]]) {
    assert.equal(names[y * 128 + oldWest - 1], 'Hedjaz');
    assert.equal(raster[oldWest - 1][y][2], 'CONTINENT_ASIA');
    assert.equal(raster[oldWest][y][2], 'CONTINENT_ASIA', 'the original Arabian inland edge must remain');
    assert.ok(water(y * 128 + oldWest - 2), 'the new west coast needs a marine channel');
    assert.equal(raster[oldWest - 3][y][2], 'CONTINENT_AFRICA', 'Africa must retain its adjacent inland edge');
  }
  assert.ok(flood([95 * 128 + 77], coast).has(77 * 128 + 83), 'Red Sea marine passage must remain continuous');
});

test('the two-wide Basque connection joins Iberia to mainland Europe without a one-cell neck', () => {
  const bridge = cells(playableLandforms.find(form => form.name === 'Basque Country'));
  for (const removed of bridge) {
    const reachable = flood([107 * 128 + 61, 107 * 128 + 62], index => !water(index) && index !== removed);
    assert.ok(reachable.has(112 * 128 + 63), `Basque bridge has a one-tile choke at ${removed}`);
  }
});

test('all mountain tiles retain a non-mountain land buffer before marine water', () => {
  let mountains = 0;
  for (let y = 0; y < 128; y++) for (let x = 0; x < 128; x++) {
    if (!/MOUNTAIN/.test(raster[x][y][0])) continue;
    mountains++;
    for (const next of hexNeighbors(y * 128 + x)) assert.ok(!water(next), `coastal mountain at ${x},${y}`);
  }
  assert.ok(mountains > 50, 'inland mountain ranges must be retained');
});

test('Africa translates exactly two columns east with its climate and resource-region bounds', async () => {
  const edited = new Set();
  for (const form of playableLandforms) {
    for (const plot of cells(form)) for (const next of [plot, ...hexNeighbors(plot)]) edited.add(next);
    if (form.clear) {
      const [x0, y0, x1, y1] = form.clear;
      for (let y = y0; y <= y1; y++) for (let x = x0; x <= x1; x++) edited.add(y * 128 + x);
    }
  }
  for (let y = 76; y <= 96; y++) for (let x = 76; x <= 85; x++) edited.add(y * 128 + x);
  const calibration = JSON.parse(await readFile(new URL('../tools/colossal-earth-calibration.json', import.meta.url), 'utf8'));
  const originalLand = new Set(generated.africaTranslation.landPlots);
  const moved = new Set([...originalLand].map(plot => Math.floor(plot / 128) * 128 + (plot % 128 + 2) % 128));
  assert.ok(originalLand.size > 500);
  let climateChecked = 0;
  for (const original of originalLand) {
    const y = Math.floor(original / 128), x = (original % 128 + 2) % 128, destination = y * 128 + x;
    if (!edited.has(destination)) {
      assert.ok(!water(destination), `African land did not move two columns: ${original}`);
      assert.equal(raster[x][y][2], 'CONTINENT_AFRICA');
      const source = calibration.palette[calibration.cells[original]];
      if (!/COAST|OCEAN/.test(source[0])) {
        assert.equal(raster[x][y][1], source[1], `African climate moved independently of terrain: ${original}`);
        climateChecked++;
      }
    }
    if (!moved.has(original) && !edited.has(original)) assert.ok(water(original), `vacated African tile was retained: ${original}`);
  }
  assert.ok(climateChecked > 300);
  const sql = await readFile(new URL('../anthroprocenia/maps/colossal-earth/anthro-colossal-earth-regions.sql', import.meta.url), 'utf8');
  for (const [name, x, y, width, height] of calibration.regions.filter(row => /AFRICA|MADAGASCAR/.test(row[0]))) {
    assert.ok(sql.includes(`'${name}',${x + 2},${y},${width},${height})`), `${name} has stale geographic resource bounds`);
  }
});

test('true starts and alternates stay on their own island or peninsula instead of crossing narrow straits', async () => {
  const sql = await readFile(new URL('../anthroprocenia/maps/colossal-earth/anthro-colossal-earth-coordinates.sql', import.meta.url), 'utf8');
  const starts = [...sql.matchAll(/\('CIVILIZATION_([^']+)',(\d+),(\d+),([01])\)/g)];
  assert.ok(starts.length > 109);
  for (const [, civ, x, y] of starts) {
    const index = Number(y) * 128 + Number(x);
    assert.ok(!water(index), `${civ} starts at sea`);
    if (homelandLandforms[civ]) assert.equal(names[index], homelandLandforms[civ], `${civ} is in the wrong homeland`);
  }
});
