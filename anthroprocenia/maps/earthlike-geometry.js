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
  const phase = random() * Math.PI * 2;
  const make = (id, worldId, name, x, y, outline) => {
    const shiftX = (random() - 0.5) * 0.008, shiftY = (random() - 0.5) * 0.008;
    return { id, worldId, name, x: x * width, y: y * height,
      outline: outline.map(([px, py]) => ({
        x: (x + (px - x) * scale + shiftX + (random() - 0.5) * 0.005) * width,
        y: (y + (py - y) * scale + shiftY + (random() - 0.5) * 0.005) * height,
      })) };
  };
  const subgroups = [
    make(1, 1, 'North America', 0.23, 0.80, [
      [0.055,0.865],[0.105,0.905],[0.165,0.935],[0.235,0.925],[0.29,0.88],
      [0.325,0.895],[0.355,0.835],[0.335,0.775],[0.31,0.745],[0.305,0.695],
      [0.32,0.655],[0.30,0.66],[0.285,0.695],[0.255,0.655],[0.255,0.61],
      [0.28,0.565],[0.305,0.535],[0.295,0.515],[0.265,0.545],[0.235,0.575],
      [0.21,0.63],[0.175,0.665],[0.145,0.73],[0.125,0.81],[0.085,0.82],
    ]),
    make(2, 1, 'South America', 0.34, 0.40, [
      [0.295,0.535],[0.335,0.565],[0.38,0.54],[0.40,0.505],[0.425,0.455],
      [0.41,0.395],[0.385,0.35],[0.365,0.28],[0.35,0.205],[0.33,0.105],
      [0.315,0.14],[0.305,0.22],[0.295,0.30],[0.285,0.38],[0.275,0.46],
    ]),
    make(3, 2, 'Europe', 0.555, 0.78, [
      [0.465,0.715],[0.475,0.665],[0.51,0.675],[0.515,0.72],[0.535,0.73],
      [0.545,0.695],[0.56,0.665],[0.555,0.73],[0.575,0.705],[0.585,0.66],
      [0.60,0.71],[0.62,0.73],[0.62,0.87],[0.59,0.875],[0.575,0.925],
      [0.55,0.89],[0.535,0.835],[0.555,0.80],[0.535,0.765],[0.505,0.76],
    ]),
    make(4, 2, 'Asia', 0.755, 0.80, [
      [0.59,0.775],[0.60,0.87],[0.64,0.92],[0.73,0.945],[0.82,0.925],
      [0.91,0.89],[0.955,0.835],[0.97,0.745],[0.985,0.65],[0.96,0.67],
      [0.935,0.755],[0.91,0.705],[0.92,0.635],[0.895,0.615],[0.875,0.57],
      [0.875,0.515],[0.90,0.445],[0.865,0.40],[0.835,0.50],[0.805,0.55],
      [0.78,0.58],[0.745,0.445],[0.71,0.505],[0.69,0.585],[0.665,0.615],
      [0.66,0.545],[0.625,0.56],[0.595,0.625],[0.60,0.695],[0.575,0.72],
    ]),
    make(5, 2, 'Africa', 0.535, 0.51, [
      [0.445,0.625],[0.48,0.68],[0.53,0.685],[0.58,0.665],[0.60,0.625],
      [0.615,0.585],[0.64,0.555],[0.66,0.57],[0.63,0.505],[0.60,0.475],
      [0.595,0.40],[0.57,0.31],[0.54,0.25],[0.515,0.28],[0.50,0.355],
      [0.475,0.42],[0.475,0.49],[0.445,0.53],[0.435,0.575],
    ]),
    make(6, 2, 'Australia', 0.86, 0.285, [
      [0.78,0.25],[0.79,0.315],[0.825,0.35],[0.855,0.34],[0.88,0.40],
      [0.895,0.34],[0.925,0.32],[0.94,0.25],[0.915,0.195],[0.87,0.18],[0.82,0.215],
    ]),
  ];
  return {
    width, height, seed, phase, subgroups,
    groups: [{ id: 1, name: 'NewWorld', children: [1, 2] },
      { id: 2, name: 'OldWorld', children: [3, 4, 5, 6] }],
    junctions: [
      { a: 1, b: 2, west: 0.23, east: 0.36, south: 0.49, north: 0.61 },
      { a: 4, b: 5, west: 0.565, east: 0.65, south: 0.60, north: 0.72 },
    ],
  };
}

function polygonContains(outline, x, y) {
  let inside = false;
  for (let index = 0, previous = outline.length - 1; index < outline.length; previous = index++) {
    const a = outline[index], b = outline[previous];
    if ((a.y > y) !== (b.y > y) && x < (b.x - a.x) * (y - a.y) / (b.y - a.y) + a.x) inside = !inside;
  }
  return inside;
}

// Shared warping keeps the continental silhouette while native cells vary its coasts.
export function earthlikeSubgroupAt(layout, x, y, cellId = 0) {
  const jitter = (((Math.imul(cellId + 1, 1103515245) ^ layout.seed) >>> 8) % 1024 / 1023 - 0.5) *
    Math.min(1.2, layout.width / 100);
  const px = x + layout.width * 0.005 * Math.sin(y / layout.height * 23 + layout.phase) + jitter;
  const py = y + layout.height * 0.004 * Math.sin(x / layout.width * 31 + layout.phase) + jitter * 0.4;
  for (const child of layout.subgroups) {
    if (polygonContains(child.outline, px, py)) return child.id;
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

export function repairEarthlikeSeas(terrain, width, height, coast, ocean, isLand, protectedLand = new Set(), lakes = new Set()) {
  const neighbors = plot => earthlikeNeighbors(plot, width, height);
  const waters = components(terrain.flatMap((value, i) => isLand(value) || lakes.has(i) ? [] : [i]), neighbors);
  const outside = new Set(waters[0] || []), passages = [];
  for (const sea of waters.slice(1)) {
    const path = shortestPath(sea, plot => outside.has(plot), neighbors, plot => !protectedLand.has(plot) && !lakes.has(plot));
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

export function repairEarthlikeLakes(nativeTerrain, topology, { coast, ocean, isLand }) {
  const { width, height } = topology.layout;
  const neighbors = plot => earthlikeNeighbors(plot, width, height);
  const lakes = components(nativeTerrain.flatMap((value, plot) =>
    !isLand(value) && isLand(topology.terrain[plot]) && !topology.protectedLand.has(plot) ? [plot] : []), neighbors);
  let terrain = [...topology.terrain], retained = 0, rejected = 0;
  for (const lake of lakes) {
    const proposal = [...terrain];
    for (const plot of lake) proposal[plot] = coast;
    repairEarthlikeSeas(proposal, width, height, coast, ocean, isLand, topology.protectedLand, topology.lakes);
    // Marine outlets must not turn a peninsula into a detached continent.
    const connected = topology.layout.subgroups.every(child => {
      const plots = proposal.flatMap((value, plot) =>
        topology.subgroups[plot] === child.id && isLand(value) ? [plot] : []);
      return plots.length > 0 && components(plots, neighbors).length === 1;
    });
    if (connected) {
      terrain = proposal;
      retained++;
    } else {
      rejected++;
    }
  }
  for (const plot of topology.oceanSeparators) terrain[plot] = ocean;
  return { terrain, retained, rejected };
}

export function sculptEarthlike(layout, nativeTiles, cellAt, types) {
  const { width, height } = layout, { coast, ocean, flat, isLand } = types;
  const neighbors = plot => earthlikeNeighbors(plot, width, height);
  const terrain = new Array(width * height), subgroups = new Array(terrain.length).fill(0);
  const owners = new Array(terrain.length).fill(-1), protectedLand = new Set(), protectedWater = new Set();
  const oceanSeparators = new Set(), lakes = new Set();
  for (const x of [0, Math.round(width * 0.43)]) for (let y = 0; y < height; y++) {
    oceanSeparators.add(y * width + x);
    for (const dx of [-1, 0, 1]) protectedWater.add(y * width + (x + dx + width) % width);
  }
  const putLand = (plot, child) => {
    subgroups[plot] = child;
    terrain[plot] = isLand(nativeTiles[plot].terrainType) ? nativeTiles[plot].terrainType : flat;
  };
  const putWater = plot => { subgroups[plot] = 0; terrain[plot] = coast; };
  for (let plot = 0; plot < terrain.length; plot++) {
    const x = plot % width, y = Math.floor(plot / width);
    const region = cellAt(x, y);
    const child = earthlikeSubgroupAt(layout, x, y, region?.cell?.site?.id ?? region?.id ?? 0);
    terrain[plot] = ocean;
    if (child && !protectedWater.has(plot)) putLand(plot, child);
  }
  // Keep the large body of each envelope; Voronoi fringe pixels aren't islands.
  for (const child of layout.subgroups) {
    const parts = components(subgroups.flatMap((id, plot) => id === child.id ? [plot] : []), neighbors);
    if (!parts.length) throw new Error(`Earthlike: empty subgroup ${child.id}.`);
    for (const part of parts.slice(1)) for (const plot of part) putWater(plot);
  }
  const eurasianBorder = (a, b) => a === 3 && b === 4 || a === 4 && b === 3;
  const border = subgroups.flatMap((id, plot) => id && neighbors(plot).some(next =>
    subgroups[next] && subgroups[next] !== id && !eurasianBorder(id, subgroups[next])) ? [plot] : []);
  border.forEach(putWater);

  const links = [];
  for (const { a, b, west, east, south, north } of layout.junctions) {
    const inCorridor = plot => plot % width >= west * width && plot % width <= east * width &&
      Math.floor(plot / width) >= south * height && Math.floor(plot / width) <= north * height;
    const boundary = subgroups.flatMap((id, plot) => id === a && inCorridor(plot) ? [plot] : []);
    const path = shortestPath(boundary, plot => subgroups[plot] === b, neighbors, plot =>
      inCorridor(plot) && (!subgroups[plot] || subgroups[plot] === a || subgroups[plot] === b));
    if (!path.length) throw new Error(`Earthlike: cannot connect continental isthmus ${a}/${b}.`);
    const middle = Math.floor(path.length / 2);
    for (let index = 0; index < path.length; index++) {
      putLand(path[index], index < middle ? a : b);
      protectedLand.add(path[index]);
    }
    links.push({ a, b, path });
  }

  // Two real inland basins, each subsequently opened by a shallow hex passage.
  for (const [id, longitude, latitude] of [[1, 0.28, 0.78], [4, 0.67, 0.74]]) {
    const x = Math.round(longitude * width), y = Math.round(latitude * height);
    const radius = Math.max(1, Math.round(width * 0.015));
    for (let dy = -1; dy <= 1; dy++) for (let dx = -radius; dx <= radius; dx++) {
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
  for (let plot = 0; plot < subgroups.length; plot++) {
    if (subgroups[plot] && neighbors(plot).some(next => eurasianBorder(subgroups[plot], subgroups[next]))) {
      protectedLand.add(plot);
    }
  }
  const mainland = mainlandDistances(subgroups, neighbors);
  const chains = [], random = randomSource(layout.seed ^ 0x4f1bbcdc);
  const available = plot => !isLand(terrain[plot]) && !protectedWater.has(plot) &&
    neighbors(plot).every(next => !isLand(terrain[next])) &&
    Math.floor(plot / width) >= 2 && Math.floor(plot / width) < height - 2;
  const makeChain = (path, nearshore, childId = 0) => {
    const islands = [], previous = new Map();
    for (let step = 0; step < path.length; step += 4) {
      const plot = path[step];
      if (!available(plot)) continue;
      previous.set(plot, terrain[plot]);
      terrain[plot] = flat; owners[plot] = 0;
      const island = [plot];
      if (nearshore && islands.length === 1) {
        const extra = neighbors(plot).find(next => !path.includes(next) && !protectedWater.has(next) &&
          mainland.distance[next] >= 2 && !isLand(terrain[next]) &&
          neighbors(next).every(other => other === plot || !isLand(terrain[other])));
        if (extra !== undefined) {
          previous.set(extra, terrain[extra]);
          terrain[extra] = flat; owners[extra] = 0; island.push(extra);
        }
      }
      island.forEach(plot => protectedLand.add(plot));
      islands.push(island);
    }
    if (islands.length < 2) {
      for (const island of islands) for (const plot of island) {
        terrain[plot] = previous.get(plot); protectedLand.delete(plot);
      }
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
    const allowed = plot => available(plot) && mainland.distance[plot] >= minDistance;
    const first = Math.floor(random() * candidates.length), attempts = Math.min(12, candidates.length);
    for (let attempt = 0; attempt < attempts; attempt++) {
      const start = candidates[(first + Math.floor(attempt * candidates.length / attempts)) % candidates.length];
      if (makeChain(contourWalk([start, ...neighbors(start).filter(allowed)], allowed, 17), false)) break;
    }
  }
  repairEarthlikeSeas(terrain, width, height, coast, ocean, isLand, protectedLand);
  for (const plot of oceanSeparators) terrain[plot] = ocean;
  const lake = terrain.findIndex((value, plot) => isLand(value) && !protectedLand.has(plot) &&
    subgroups[plot] > 0 && neighbors(plot).length === 6 &&
    neighbors(plot).every(next => isLand(terrain[next]) && subgroups[next] === subgroups[plot]));
  if (lake < 0) throw new Error('Earthlike: no enclosed freshwater habitat.');
  putWater(lake); lakes.add(lake); protectedWater.add(lake);
  for (const next of neighbors(lake)) protectedLand.add(next);
  for (let plot = 0; plot < terrain.length; plot++) {
    if (subgroups[plot] && isLand(terrain[plot])) owners[plot] = layout.subgroups[subgroups[plot] - 1].worldId;
    else if (!isLand(terrain[plot])) {
      owners[plot] = terrain[plot] === ocean ? -1 : 0;
      for (const next of neighbors(plot)) if (subgroups[next] && isLand(terrain[next])) {
        owners[plot] = layout.subgroups[subgroups[next] - 1].worldId; break;
      }
    }
  }
  return { terrain, owners, subgroups, seas, chains, links, oceanSeparators, lakes,
    mainlandDistance: mainland.distance, protectedLand, protectedWater, layout };
}
