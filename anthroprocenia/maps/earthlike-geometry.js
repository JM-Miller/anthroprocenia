// Geographic coordinates: increasing Y is north; X wraps.
export function earthlikeNeighbors(plot, width, height) {
  const x = plot % width, y = Math.floor(plot / width), shift = y & 1;
  return [[x + 1, y], [x - 1, y], [x + shift, y + 1], [x + shift - 1, y + 1],
    [x + shift, y - 1], [x + shift - 1, y - 1]]
    .filter(([, row]) => row >= 0 && row < height)
    .map(([col, row]) => row * width + (col + width) % width);
}

export function randomSource(seed) {
  let state = seed >>> 0;
  return () => {
    state = (Math.imul(state, 1664525) + 1013904223) >>> 0;
    return state / 4294967296;
  };
}

export function createEarthlikeLayout(width, height, seed, seaLevel = 'SEA_LEVEL_STANDARD') {
  if (width < 60 || height < 38) throw new Error('Earthlike topology requires at least 60 x 38 tiles.');
  const random = randomSource(seed);
  const scale = seaLevel === 'SEA_LEVEL_LOW' ? 1.06 : seaLevel === 'SEA_LEVEL_HIGH' ? 0.94 : 1;
  const margins = [3 + Math.floor(random() * 6), 3 + Math.floor(random() * 6)];
  const make = (id, worldId, name, x, y, rx, ry) => ({
    id, worldId, name, x: x * width, y: y * height, rx: rx * width * scale, ry: ry * height * scale,
    phase: random() * Math.PI * 2, bend: (random() - 0.5) * width * 0.055,
  });
  const subgroups = [
    make(1, 1, 'NewNorth', 0.215, 0.755, 0.175, 0.205),
    make(2, 1, 'NewSouth', 0.255, 0.505, 0.130, 0),
    make(3, 2, 'OldNorthwest', 0.725, 0.835, 0, 0.085),
    make(4, 2, 'OldNortheast', 0.845, 0.805, 0.115, 0.145),
    make(5, 2, 'OldCentralWest', 0.615, 0.510, 0.105, 0.150),
    make(6, 2, 'OldCentralEast', 0.855, 0.465, 0.110, 0.145),
    make(7, 2, 'OldSouth', 0.755, 0.295, 0.115, 0),
  ];
  subgroups[1].tip = { x: Math.round(width * 0.285), y: margins[0] };
  subgroups[2].tip = { x: Math.round(width * 0.515), y: Math.round(height * 0.790) };
  subgroups[6].tip = { x: Math.round(width * 0.790), y: margins[1] };
  const northeastCone = {
    root: { x: width * 0.930, y: height * 0.855 },
    tip: { x: Math.min(width - 3, Math.round(width * 0.965)), y: Math.round(height * 0.595) },
    radius: Math.max(1.7, width * 0.028),
  };
  return {
    width, height, seed, subgroups, northeastCone,
    groups: [{ id: 1, name: 'NewWorld', children: [1, 2], margin: margins[0] },
      { id: 2, name: 'OldWorld', children: [3, 4, 5, 6, 7], margin: margins[1] }],
    junctions: [[1, 2], [4, 5], [5, 6], [6, 7]],
  };
}

function coneContains(x, y, root, tip, radius, jitter, bend = 0) {
  const dx = tip.x - root.x, dy = tip.y - root.y, length = Math.hypot(dx, dy);
  const t = ((x - root.x) * dx + (y - root.y) * dy) / (length * length);
  if (t < 0 || t > 1) return false;
  const cross = ((x - root.x) * -dy + (y - root.y) * dx) / length;
  const curve = bend * Math.sin(Math.PI * t);
  return Math.abs(cross - curve) <= Math.max(0.65, radius * Math.pow(1 - t, 0.70)) + jitter * (1 - t);
}

// Native dominant cells, not per-tile noise, perturb the curved envelopes.
export function earthlikeSubgroupAt(layout, x, y, cellId = 0) {
  const jitter = (((Math.imul(cellId + 1, 1103515245) ^ layout.seed) >>> 8) % 1024 / 1023 - 0.5) * 1.4;
  for (const child of layout.subgroups) {
    if (child.tip) {
      if (coneContains(x, y, child, child.tip, child.id === 3 ? child.ry : child.rx, jitter,
        child.id === 3 ? 0 : child.bend)) return child.id;
    } else {
      const v = (y - child.y) / child.ry;
      const center = child.x + child.bend * Math.sin(v * Math.PI);
      const radius = child.rx * Math.sqrt(Math.max(0, 1 - v * v)) *
        (1 + 0.075 * Math.sin(v * 17 + child.phase) + 0.035 * Math.sin(v * 37 + child.phase));
      if (Math.abs(v) <= 1 && Math.abs(x - center) <= radius + jitter) return child.id;
    }
    if (child.id === 4 && coneContains(x, y, layout.northeastCone.root, layout.northeastCone.tip,
      layout.northeastCone.radius, jitter * 0.3, 0.7)) return child.id;
  }
  return 0;
}

export function earthlikeLandAt(layout, x, y, cellId = 0) {
  const child = earthlikeSubgroupAt(layout, x, y, cellId);
  return child ? layout.subgroups[child - 1].worldId : 0;
}

function shortestPath(starts, isGoal, neighbors, canVisit = () => true) {
  const queue = [...starts], previous = new Map(queue.map(plot => [plot, -1]));
  for (let cursor = 0; cursor < queue.length; cursor++) {
    const plot = queue[cursor];
    if (isGoal(plot)) {
      const result = [];
      for (let at = plot; at !== -1; at = previous.get(at)) result.push(at);
      return result.reverse();
    }
    for (const next of neighbors(plot)) {
      if (!previous.has(next) && canVisit(next)) { previous.set(next, plot); queue.push(next); }
    }
  }
  return [];
}

function components(plots, neighbors) {
  const unseen = new Set(plots), result = [];
  while (unseen.size) {
    const queue = [unseen.values().next().value];
    unseen.delete(queue[0]);
    for (let cursor = 0; cursor < queue.length; cursor++) {
      for (const next of neighbors(queue[cursor])) if (unseen.delete(next)) queue.push(next);
    }
    result.push(queue);
  }
  return result.sort((a, b) => b.length - a.length);
}

export function repairEarthlikeSeas(terrain, width, height, coast, ocean, isLand, protectedLand = new Set()) {
  const neighbors = plot => earthlikeNeighbors(plot, width, height);
  const waters = components(terrain.flatMap((value, i) => isLand(value) ? [] : [i]), neighbors);
  const outside = new Set(waters[0] || []), passages = [];
  for (const sea of waters.slice(1)) {
    const path = shortestPath(sea, plot => outside.has(plot), neighbors, plot => !protectedLand.has(plot));
    if (!path.length) throw new Error('Earthlike: no unprotected marine outlet.');
    for (const plot of [...sea, ...path]) { terrain[plot] = coast; outside.add(plot); }
    passages.push({ sea, path });
  }
  terrain.forEach((value, plot) => {
    if (isLand(value)) for (const next of neighbors(plot)) if (terrain[next] === ocean) terrain[next] = coast;
  });
  return passages;
}

function mainlandDistances(subgroups, neighbors) {
  const distance = new Array(subgroups.length).fill(Infinity), nearest = new Array(subgroups.length).fill(0);
  const queue = [];
  subgroups.forEach((id, plot) => {
    if (id > 0) { distance[plot] = 0; nearest[plot] = id; queue.push(plot); }
  });
  for (let cursor = 0; cursor < queue.length; cursor++) {
    for (const next of neighbors(queue[cursor])) if (distance[next] === Infinity) {
      distance[next] = distance[queue[cursor]] + 1;
      nearest[next] = nearest[queue[cursor]];
      queue.push(next);
    }
  }
  return { distance, nearest };
}

export function sculptEarthlike(layout, nativeTiles, cellAt, types) {
  const { width, height } = layout, { coast, ocean, flat, isLand } = types;
  const neighbors = plot => earthlikeNeighbors(plot, width, height);
  const terrain = new Array(width * height), subgroups = new Array(terrain.length).fill(0);
  const owners = new Array(terrain.length).fill(-1), protectedLand = new Set(), protectedWater = new Set();
  const putLand = (plot, child) => {
    subgroups[plot] = child;
    terrain[plot] = isLand(nativeTiles[plot].terrainType) ? nativeTiles[plot].terrainType : flat;
  };
  const putWater = plot => { subgroups[plot] = 0; terrain[plot] = coast; };
  for (let plot = 0; plot < terrain.length; plot++) {
    const x = plot % width, y = Math.floor(plot / width);
    const child = earthlikeSubgroupAt(layout, x, y, cellAt(x, y)?.id ?? 0);
    terrain[plot] = ocean;
    if (child) putLand(plot, child);
  }
  // Keep the large body of each envelope; Voronoi fringe pixels aren't islands.
  for (const child of layout.subgroups) {
    const parts = components(subgroups.flatMap((id, plot) => id === child.id ? [plot] : []), neighbors);
    if (!parts.length) throw new Error(`Earthlike: empty subgroup ${child.id}.`);
    for (const part of parts.slice(1)) for (const plot of part) putWater(plot);
  }
  // No neighboring child bodies may quietly become a broad land bridge.
  const border = subgroups.flatMap((id, plot) => id && neighbors(plot).some(next =>
    subgroups[next] && subgroups[next] !== id) ? [plot] : []);
  border.forEach(putWater);

  const southernTips = [];
  for (const child of layout.subgroups.filter(child => child.tip)) {
    const tip = child.tip.y * width + child.tip.x;
    const path = shortestPath([tip], plot => subgroups[plot] === child.id &&
      Math.hypot(plot % width - child.x, Math.floor(plot / width) - child.y) < Math.max(child.rx, child.ry) + 2,
    neighbors, plot => !subgroups[plot] || subgroups[plot] === child.id);
    if (!path.length) throw new Error(`Earthlike: detached conical tip ${child.id}.`);
    for (const plot of path) { putLand(plot, child.id); protectedLand.add(plot); }
    protectedLand.add(tip);
    if (child.id !== 3) southernTips.push({ worldId: child.worldId, childId: child.id, plot: tip, path });
  }
  // Guarantee the NE-edge peninsula's actual conical endpoint as well.
  const northeastTip = layout.northeastCone.tip.y * width + layout.northeastCone.tip.x;
  const northeastPath = shortestPath([northeastTip], plot => subgroups[plot] === 4, neighbors,
    plot => !subgroups[plot] || subgroups[plot] === 4);
  for (const plot of northeastPath) { putLand(plot, 4); protectedLand.add(plot); }
  protectedLand.add(northeastTip);

  const links = [];
  for (const [a, b] of layout.junctions) {
    const boundary = subgroups.flatMap((id, plot) => id === a && neighbors(plot).some(next => !subgroups[next]) ? [plot] : []);
    const path = shortestPath(boundary, plot => subgroups[plot] === b, neighbors, plot => {
      if (subgroups[plot] === b) return true;
      return !subgroups[plot] && !protectedLand.has(plot) && neighbors(plot).every(next =>
        !subgroups[next] || subgroups[next] === a || subgroups[next] === b);
    });
    if (path.length < 3) throw new Error(`Earthlike: cannot form separated tips ${a}/${b}.`);
    const middle = Math.floor(path.length / 2), gap = path[middle], tips = [path[middle - 1], path[middle + 1]];
    for (let index = 0; index < path.length; index++) {
      if (index !== middle) { putLand(path[index], index < middle ? a : b); protectedLand.add(path[index]); }
    }
    putWater(gap);
    protectedWater.add(gap);
    // At the meeting, exactly two single-hex land tips face a single marine hex.
    for (const next of neighbors(gap)) if (!tips.includes(next)) { putWater(next); protectedWater.add(next); }
    for (const tip of tips) {
      const child = subgroups[tip], index = path.indexOf(tip);
      const back = path[index + (child === a ? -1 : 1)] ??
        neighbors(tip).find(next => subgroups[next] === child && next !== gap);
      if (back !== undefined) protectedLand.add(back);
      for (const next of neighbors(tip)) if (next !== back && next !== gap && !tips.includes(next)) {
        putWater(next); protectedWater.add(next);
      }
    }
    links.push({ a, b, path, gap, tips });
  }
  for (let plot = 0; plot < terrain.length; plot++) {
    if (!subgroups[plot]) continue;
    for (const next of neighbors(plot)) {
      if (subgroups[next] && subgroups[next] !== subgroups[plot]) {
        if (protectedLand.has(plot) && protectedLand.has(next)) throw new Error('Earthlike: protected tips touch.');
        putWater(protectedLand.has(plot) ? next : plot);
      }
    }
  }

  // Two real inland basins, each subsequently opened by a shallow hex passage.
  for (const id of [1, 5]) {
    const child = layout.subgroups[id - 1], x = Math.round(child.x), y = Math.round(child.y);
    for (let dy = -1; dy <= 1; dy++) for (let dx = -2; dx <= 2; dx++) {
      const plot = (y + dy) * width + x + dx;
      if (subgroups[plot] === id && !protectedLand.has(plot)) putWater(plot);
    }
  }
  const seas = repairEarthlikeSeas(terrain, width, height, coast, ocean, isLand, protectedLand);
  terrain.forEach((value, plot) => { if (!isLand(value)) subgroups[plot] = 0; });
  for (const child of layout.subgroups) {
    const parts = components(subgroups.flatMap((id, plot) => id === child.id ? [plot] : []), neighbors);
    const main = new Set(parts[0]);
    for (const part of parts.slice(1)) {
      if (!part.some(plot => protectedLand.has(plot))) { part.forEach(putWater); continue; }
      const path = shortestPath(part, plot => main.has(plot), neighbors, plot =>
        !protectedWater.has(plot) && (!subgroups[plot] || subgroups[plot] === child.id) &&
        neighbors(plot).every(next => !subgroups[next] || subgroups[next] === child.id));
      if (!path.length) throw new Error(`Earthlike: isolated protected subgroup ${child.id}.`);
      for (const plot of [...part, ...path]) { putLand(plot, child.id); main.add(plot); protectedLand.add(plot); }
    }
  }
  const mainland = mainlandDistances(subgroups, neighbors);
  const chains = [], random = randomSource(layout.seed ^ 0x4f1bbcdc);
  const available = plot => !isLand(terrain[plot]) && !protectedWater.has(plot) &&
    neighbors(plot).every(next => !isLand(terrain[next])) &&
    Math.floor(plot / width) >= 2 && Math.floor(plot / width) < height - 2;
  const makeChain = (path, nearshore, childId = 0) => {
    const islands = [];
    for (let step = 0; step < path.length; step += 4) {
      const plot = path[step];
      if (!available(plot)) continue;
      terrain[plot] = flat; owners[plot] = 0;
      const island = [plot];
      if (nearshore && islands.length === 1) {
        const extra = neighbors(plot).find(next => !path.includes(next) && !protectedWater.has(next) &&
          mainland.distance[next] >= 2 && !isLand(terrain[next]) &&
          neighbors(next).every(other => other === plot || !isLand(terrain[other])));
        if (extra !== undefined) { terrain[extra] = flat; owners[extra] = 0; island.push(extra); }
      }
      island.forEach(plot => protectedLand.add(plot));
      islands.push(island);
    }
    if (islands.length < 2) {
      for (const island of islands) for (const plot of island) { terrain[plot] = coast; protectedLand.delete(plot); }
      return false;
    }
    for (const plot of path) if (!isLand(terrain[plot])) terrain[plot] = coast;
    chains.push({ nearshore, childId, path, islands });
    return true;
  };
  function contourWalk(starts, allowed, length) {
    let best = [];
    for (const start of starts) {
      const path = [start], seen = new Set(path);
      for (let step = 1; step < length; step++) {
        const choices = neighbors(path[path.length - 1]).filter(plot => !seen.has(plot) && allowed(plot));
        choices.sort((a, b) => {
          const score = plot => Math.abs(mainland.distance[plot] - 3) +
            neighbors(plot).filter(next => seen.has(next)).length * 2;
          return score(a) - score(b) || a - b;
        });
        if (!choices.length) break;
        path.push(choices[0]); seen.add(choices[0]);
      }
      if (path.length > best.length) best = path;
    }
    return best;
  }
  for (const child of layout.subgroups) {
    const allowed = plot => available(plot) && mainland.distance[plot] >= 2 &&
      mainland.distance[plot] <= 4 && mainland.nearest[plot] === child.id;
    const candidates = terrain.flatMap((_, plot) => allowed(plot) ? [plot] : []);
    const starts = candidates.filter((_, index) => index % Math.max(1, Math.floor(candidates.length / 12)) === 0);
    makeChain(contourWalk(starts, allowed, width >= 100 ? 19 : 13), true, child.id);
  }
  const offshoreCount = width >= 100 ? 5 : 3, minDistance = width >= 100 ? 6 : 4;
  for (let chain = 0; chain < offshoreCount; chain++) {
    const candidates = terrain.flatMap((_, plot) => available(plot) && mainland.distance[plot] >= minDistance &&
      chains.every(other => other.nearshore || other.path.every(point =>
        Math.hypot(point % width - plot % width, Math.floor(point / width) - Math.floor(plot / width)) > 5)) ? [plot] : []);
    if (!candidates.length) break;
    const start = candidates[Math.floor(random() * candidates.length)];
    const allowed = plot => available(plot) && mainland.distance[plot] >= minDistance;
    makeChain(contourWalk([start, ...neighbors(start).filter(allowed)], allowed, 17), false);
  }
  repairEarthlikeSeas(terrain, width, height, coast, ocean, isLand, protectedLand);
  for (let plot = 0; plot < terrain.length; plot++) {
    if (subgroups[plot] && isLand(terrain[plot])) owners[plot] = layout.subgroups[subgroups[plot] - 1].worldId;
    else if (!isLand(terrain[plot])) {
      owners[plot] = terrain[plot] === ocean ? -1 : 0;
      for (const next of neighbors(plot)) if (subgroups[next] && isLand(terrain[next])) {
        owners[plot] = layout.subgroups[subgroups[next] - 1].worldId; break;
      }
    }
  }
  return { terrain, owners, subgroups, seas, chains, links, southernTips, northeastTip,
    mainlandDistance: mainland.distance, protectedLand, protectedWater, layout };
}
