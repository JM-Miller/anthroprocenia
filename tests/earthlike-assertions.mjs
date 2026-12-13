import assert from 'node:assert/strict';

export function flood(start, allowed, neighbors) {
  const found = new Set([start]), queue = [start];
  for (let cursor = 0; cursor < queue.length; cursor++) for (const next of neighbors(queue[cursor])) {
    if (!found.has(next) && allowed(next)) { found.add(next); queue.push(next); }
  }
  return found;
}

export function assertTopology(map, neighbors, terrain = map.terrain) {
  const { width, height } = map.layout, land = plot => terrain[plot] >= 3;
  assert.deepEqual(Array.from(map.layout.groups, group => Array.from(group.children)), [[1, 2], [3, 4, 5, 6]]);
  const childPlots = new Map(Array.from({ length: 6 }, (_, i) => [i + 1, []]));
  terrain.forEach((value, plot) => {
    if (!land(plot) || !map.subgroups[plot]) return;
    const child = map.subgroups[plot];
    childPlots.get(child).push(plot);
    assert.equal(map.owners[plot], child <= 2 ? 1 : 2, 'child ownership is logical world 1/2');
  });
  assert.equal(childPlots.size, 6);
  for (const [id, plots] of childPlots) {
    assert.ok(plots.length >= width * height * (id === 3 ? 0.008 : id === 6 ? 0.012 : 0.02),
      `substantial retained continent ${id}: ${plots.length}`);
  }
  assert.deepEqual(Array.from(map.links, link => [link.a, link.b]), [[1, 2], [4, 5]]);
  for (const link of map.links) {
    assert.ok(link.path.every(land), 'Panama and Sinai are actual protected land isthmuses');
    for (let index = 1; index < link.path.length; index++) {
      assert.ok(neighbors(link.path[index - 1]).includes(link.path[index]));
    }
  }
  const america = flood(childPlots.get(1)[0], land, neighbors);
  assert.ok(childPlots.get(2).every(plot => america.has(plot)), 'the Americas meet at Panama');
  const eurasia = flood(childPlots.get(3)[0], land, neighbors);
  assert.ok(childPlots.get(4).every(plot => eurasia.has(plot)), 'Europe is joined broadly to Asia');
  assert.ok(childPlots.get(5).every(plot => eurasia.has(plot)), 'Africa connects through Sinai');
  assert.ok(childPlots.get(6).every(plot => !eurasia.has(plot) && !america.has(plot)),
    'Australia is separated from both continental systems');
  assert.ok(childPlots.get(1).every(plot => !eurasia.has(plot)), 'the Atlantic and Pacific separate the Americas');
  const coastalAmerica = flood(childPlots.get(1)[0], plot => terrain[plot] !== 1, neighbors);
  for (const id of [3, 4, 5, 6]) assert.ok(childPlots.get(id).every(plot => !coastalAmerica.has(plot)),
    'every Old/New World crossing requires an Ocean tile, not just Coast');
  for (const plot of map.oceanSeparators) {
    assert.equal(terrain[plot], 1, 'protected Ocean survives sculpting and native lakes');
    assert.ok(neighbors(plot).every(next => terrain[next] < 3), 'deep ocean has a water buffer');
  }
  const mean = (id, axis) => childPlots.get(id).reduce((sum, plot) =>
    sum + (axis === 'x' ? plot % width / width : Math.floor(plot / width) / height), 0) / childPlots.get(id).length;
  assert.ok(mean(1, 'x') < 0.35 && mean(1, 'y') > 0.65, 'North America is northwest');
  assert.ok(mean(2, 'x') < 0.45 && mean(2, 'y') < 0.5, 'South America is southwest');
  assert.ok(mean(3, 'x') > 0.45 && mean(3, 'x') < 0.65 && mean(3, 'y') > 0.7, 'Europe is west of Asia and north of Africa');
  assert.ok(mean(4, 'x') > 0.65 && mean(4, 'y') > 0.6, 'Asia spans the northeast');
  assert.ok(mean(5, 'x') > 0.45 && mean(5, 'x') < 0.65 && mean(5, 'y') < 0.6, 'Africa straddles the equator');
  assert.ok(mean(6, 'x') > 0.75 && mean(6, 'y') < 0.4, 'Australia is southeast');
  assert.ok(childPlots.get(4).length > childPlots.get(1).length && childPlots.get(1).length > childPlots.get(6).length,
    'Asia and North America are large; Australia is smaller');

  const waterStart = terrain.findIndex(value => value === 1);
  assert.equal(flood(waterStart, plot => !land(plot), neighbors).size,
    terrain.filter(value => value < 3).length - map.lakes.size, 'every marine tile has an ocean outlet');
  assert.equal(map.lakes.size, 1, 'freshwater aquatic habitat is reserved');
  for (const plot of map.lakes) {
    assert.equal(terrain[plot], 2);
    assert.ok(neighbors(plot).every(land), 'freshwater habitat remains enclosed');
  }
  for (const { sea, path } of map.seas) {
    for (const plot of [...sea, ...path]) assert.equal(terrain[plot], 2, 'inland seas and their passages stay coastal');
    for (let index = 1; index < path.length; index++) assert.ok(neighbors(path[index - 1]).includes(path[index]));
  }
  const offshore = map.chains.filter(chain => !chain.nearshore);
  assert.ok(offshore.length >= (width >= 100 ? 5 : 3), 'additional mid-ocean chains');
  assert.ok(map.chains.filter(chain => chain.nearshore).length >= (width >= 100 ? 5 : 3));
  let singles = 0, pairs = 0, islands = 0;
  for (const chain of map.chains) {
    assert.ok(chain.islands.length >= 2);
    for (const plot of chain.path) {
      if (chain.nearshore) assert.ok(map.mainlandDistance[plot] >= 2 && map.mainlandDistance[plot] <= 4,
        'entire nearshore chain follows the physical coast, not a latitude band');
      else assert.ok(map.mainlandDistance[plot] >= (width >= 100 ? 6 : 4), 'offshore chain is genuinely oceanic');
    }
    const connected = flood(chain.islands[0][0], plot => terrain[plot] === 2 || land(plot) && map.owners[plot] === 0, neighbors);
    for (const island of chain.islands) {
      islands++;
      if (island.length === 1) singles++; else pairs++;
      if (!chain.nearshore) assert.equal(island.length, 1);
      for (const plot of island) {
        assert.ok(connected.has(plot), 'chain connected through coastal marine water');
        assert.equal(flood(plot, land, neighbors).size, island.length, 'island has no accidental land contacts');
      }
    }
  }
  assert.ok(singles >= islands * 0.70, 'mostly single-tile islands');
  assert.ok(pairs >= 1, 'some nearshore pairs survive');
  assert.ok(islands < width * height * 0.035, 'islands remain restrained');
}
