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
  assert.deepEqual(Array.from(map.layout.groups, group => Array.from(group.children)), [[1, 2], [3, 4, 5, 6, 7]]);
  const childPlots = new Map(Array.from({ length: 7 }, (_, i) => [i + 1, []]));
  terrain.forEach((value, plot) => {
    if (!land(plot) || !map.subgroups[plot]) return;
    const child = map.subgroups[plot];
    childPlots.get(child).push(plot);
    assert.equal(map.owners[plot], child <= 2 ? 1 : 2, 'child ownership is logical world 1/2');
    for (const next of neighbors(plot)) {
      if (land(next) && map.subgroups[next]) assert.equal(map.subgroups[next], child, 'no broad inter-child land contacts');
    }
  });
  assert.equal(childPlots.size, 7);
  for (const [id, plots] of childPlots) {
    assert.ok(plots.length >= (width >= 100 ? 200 : 12), `substantial retained subgroup ${id}: ${plots.length}`);
  }
  for (const group of map.layout.groups) {
    const plots = terrain.flatMap((_, plot) => land(plot) && map.owners[plot] === group.id ? [plot] : []);
    const margin = Math.min(...plots.map(plot => Math.floor(plot / width)));
    assert.ok(margin >= 3 && margin <= 8, `actual southern margin ${margin}`);
    assert.equal(margin, group.margin, 'planned southern tip is actually retained');
    const tip = map.southernTips.find(tip => tip.worldId === group.id);
    assert.ok(land(tip.plot));
    const reached = flood(tip.plot, plot => land(plot) && map.subgroups[plot] === tip.childId, neighbors);
    assert.ok(reached.size > childPlots.get(tip.childId).length * 0.8, 'southern tip belongs to substantial mainland, not an island proxy');
  }
  assert.deepEqual(Array.from(map.links, link => [link.a, link.b]), [[1, 2], [4, 5], [5, 6], [6, 7]]);
  for (const link of map.links) {
    assert.equal(terrain[link.gap], 2, 'exactly one marine coastal gap');
    assert.deepEqual(neighbors(link.gap).filter(land).sort((a, b) => a - b),
      Array.from(link.tips).sort((a, b) => a - b), 'only the two one-tile tips face the gap');
    assert.ok(!neighbors(link.tips[0]).includes(link.tips[1]), 'no diagonal land bypass');
    for (const [index, tip] of Array.from(link.tips).entries()) {
      assert.equal(map.subgroups[tip], index === 0 ? link.a : link.b);
      assert.equal(neighbors(tip).filter(next => land(next) && map.subgroups[next] === map.subgroups[tip]).length, 1,
        'each peninsula ends in one tile with a one-tile neck');
      const reached = flood(tip, plot => land(plot) && map.subgroups[plot] === map.subgroups[tip], neighbors);
      assert.ok(reached.size > childPlots.get(map.subgroups[tip]).length * 0.8, 'tip is attached to its mainland');
    }
    assert.ok(link.a !== 3 && link.b !== 3, 'NW subgroup is completely water-separated');
  }
  const nw = map.layout.subgroups[2], nwTip = nw.tip.y * width + nw.tip.x;
  assert.ok(land(nwTip) && map.subgroups[nwTip] === 3);
  assert.ok(nw.x - nw.tip.x > Math.abs(nw.y - nw.tip.y) * 3);
  assert.ok(nw.tip.y < nw.y, 'NW cone points slightly south of west');
  const axis = { x: nw.tip.x - nw.x, y: nw.tip.y - nw.y };
  const length = Math.hypot(axis.x, axis.y);
  const sectionWidth = (low, high) => {
    const rows = new Map();
    for (const plot of childPlots.get(3)) {
      const x = plot % width - nw.x, y = Math.floor(plot / width) - nw.y;
      const t = (x * axis.x + y * axis.y) / (length * length);
      if (t <= low || t >= high) continue;
      const cross = (x * -axis.y + y * axis.x) / length, row = Math.round(t * length);
      if (!rows.has(row)) rows.set(row, []);
      rows.get(row).push(cross);
    }
    return [...rows.values()].reduce((sum, values) => sum + Math.max(...values) - Math.min(...values) + 1, 0) / rows.size;
  };
  assert.ok(sectionWidth(0.08, 0.30) > sectionWidth(0.72, 0.94) * 1.5, 'NW retained mainland is a westward cone');
  const { root, tip } = map.layout.northeastCone;
  assert.ok(land(map.northeastTip) && map.subgroups[map.northeastTip] === 4);
  assert.ok(root.y - tip.y > height * 0.2 && root.y - tip.y > Math.abs(root.x - tip.x) * 3);
  const neSpan = t => {
    const y = Math.round(root.y + (tip.y - root.y) * t);
    return childPlots.get(4).filter(plot => Math.floor(plot / width) === y && plot % width >= root.x - width * 0.04).length;
  };
  assert.ok(neSpan(0.20) > neSpan(0.90), 'NE-edge retained peninsula narrows southward');
  assert.ok(flood(map.northeastTip, plot => land(plot) && map.subgroups[plot] === 4, neighbors).size >
    childPlots.get(4).length * 0.8, 'NE cone is attached, not an offshore island');

  const waterStart = terrain.findIndex(value => value === 1);
  assert.equal(flood(waterStart, plot => !land(plot), neighbors).size, terrain.filter(value => value < 3).length,
    'every water tile has an ocean outlet');
  for (const { sea, path } of map.seas) {
    for (const plot of [...sea, ...path]) assert.equal(terrain[plot], 2, 'inland seas and their passages stay coastal');
    for (let index = 1; index < path.length; index++) assert.ok(neighbors(path[index - 1]).includes(path[index]));
  }
  const offshore = map.chains.filter(chain => !chain.nearshore);
  assert.ok(offshore.length >= (width >= 100 ? 5 : 3), 'additional mid-ocean chains');
  assert.ok(map.chains.filter(chain => chain.nearshore).length >= (width >= 100 ? 6 : 4));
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
