const wrap = (value, size) => ((value % size) + size) % size;
const directions = ['DIRECTION_NORTHEAST', 'DIRECTION_EAST', 'DIRECTION_SOUTHEAST',
  'DIRECTION_SOUTHWEST', 'DIRECTION_WEST', 'DIRECTION_NORTHWEST'];

export function buildProjectedRiverPlan(geojson, raster, project) {
  const width = raster.length, height = raster[0].length;
  const isLand = id => !/COAST|OCEAN/.test(raster[id % width][Math.floor(id / width)][0]);
  function adjacent(id) {
    const x = id % width, y = Math.floor(id / width), east = x + (y & 1);
    return [[east, y + 1], [x + 1, y], [east, y - 1], [east - 1, y - 1], [x - 1, y], [east - 1, y + 1]]
      .map(([col, row], direction) => ({ id: row * width + wrap(col, width), row, direction }))
      .filter(point => point.row >= 0 && point.row < height);
  }
  const coastParent = new Int32Array(width * height).fill(-1), coastDistance = new Int32Array(width * height).fill(-1);
  const queue = [];
  for (let id = 0; id < width * height; id++) {
    if (!isLand(id)) continue;
    const water = adjacent(id).find(point => !isLand(point.id));
    if (water) { coastParent[id] = water.id; coastDistance[id] = 0; queue.push(id); }
  }
  for (let cursor = 0; cursor < queue.length; cursor++) {
    const id = queue[cursor];
    for (const point of adjacent(id)) {
      if (!isLand(point.id) || coastDistance[point.id] !== -1) continue;
      coastDistance[point.id] = coastDistance[id] + 1; coastParent[point.id] = id; queue.push(point.id);
    }
  }
  const graph = new Map(), directedHeadwaters = new Set();
  function link(a, b) {
    if (a === b) return;
    if (!adjacent(a).some(point => point.id === b)) throw new Error('Projected river routing produced a non-neighbor edge.');
    if (!graph.has(a)) graph.set(a, new Set());
    if (!graph.has(b)) graph.set(b, new Set());
    graph.get(a).add(b); graph.get(b).add(a);
  }
  function nearbyLand(id) {
    if (isLand(id)) return id;
    let frontier = [id];
    const visited = new Set(frontier);
    for (let radius = 0; radius < 2; radius++) {
      const next = [];
      for (const cell of frontier) {
        for (const point of adjacent(cell)) {
          if (isLand(point.id)) return point.id;
          if (!visited.has(point.id)) { visited.add(point.id); next.push(point.id); }
        }
      }
      frontier = next;
    }
    return null;
  }
  function route(from, to) {
    if (from === to) return [from];
    const parents = new Map([[from, null]]), work = [from], depths = new Map([[from, 0]]);
    for (let cursor = 0; cursor < work.length; cursor++) {
      const id = work[cursor], depth = depths.get(id);
      if (depth >= 12) continue;
      for (const point of adjacent(id)) {
        if (!isLand(point.id) || parents.has(point.id)) continue;
        parents.set(point.id, id); depths.set(point.id, depth + 1);
        if (point.id === to) {
          const result = [to];
          for (let current = to; parents.get(current) !== null;) { current = parents.get(current); result.push(current); }
          return result.reverse();
        }
        work.push(point.id);
      }
    }
    return null;
  }
  let samples = 0, waterSamples = 0, routes = 0, failedRoutes = 0, sourceFeatures = 0, waterCrossings = 0;
  const failures = [];
  for (const feature of geojson.features) {
    const lines = feature.geometry.type === 'LineString' ? [feature.geometry.coordinates]
      : feature.geometry.type === 'MultiLineString' ? feature.geometry.coordinates : [];
    if (!lines.length) continue;
    sourceFeatures++;
    for (const line of lines) {
      if (feature.properties.directed) {
        const first = project(...line[0]), last = project(...line[line.length - 1]);
        const source = nearbyLand(first.y * width + first.x), mouth = nearbyLand(last.y * width + last.x);
        if (source !== null && mouth !== null && source !== mouth) directedHeadwaters.add(source);
      }
      let prior = null;
      for (let i = 1; i < line.length; i++) {
        const a = line[i - 1], b = line[i], dx = wrap(b[0] - a[0] + 180, 360) - 180;
        const steps = Math.max(1, Math.ceil(Math.max(Math.abs(dx) * width / 360,
          Math.abs(Math.sin(b[1] * Math.PI / 180) - Math.sin(a[1] * Math.PI / 180)) * height / 2) * 3));
        for (let step = 0; step <= steps; step++) {
          const point = project(a[0] + dx * step / steps, a[1] + (b[1] - a[1]) * step / steps);
          if (feature.properties.featurecla === 'Lake Centerline' && !isLand(point.y * width + point.x)) {
            waterSamples++; prior = null; continue;
          }
          const id = nearbyLand(point.y * width + point.x);
          samples++;
          if (id === null) { waterSamples++; prior = null; continue; }
          if (prior !== null && prior !== id) {
            const path = route(prior, id);
            routes++;
            if (!path && coastDistance[prior] === 0 && coastDistance[id] === 0) {
              waterCrossings++;
              for (const end of [prior, id]) if (!graph.has(end)) graph.set(end, new Set());
            } else if (!path) {
              failedRoutes++;
              failures.push(`${feature.properties.name || 'unnamed'} ${prior % width},${Math.floor(prior / width)} -> ${id % width},${Math.floor(id / width)}`);
            }
            else for (let j = 1; j < path.length; j++) link(path[j - 1], path[j]);
          }
          prior = id;
        }
      }
    }
  }
  if (!routes || failedRoutes) {
    throw new Error(`Projected rivers could not route ${failedRoutes}/${routes} geographic segments: ${failures.slice(0, 3).join('; ')}`);
  }
  const visited = new Set(), extensions = [];
  for (const start of [...graph.keys()]) {
    if (visited.has(start)) continue;
    const component = [start]; visited.add(start);
    for (let cursor = 0; cursor < component.length; cursor++) {
      for (const next of graph.get(component[cursor])) {
        if (!visited.has(next)) { visited.add(next); component.push(next); }
      }
    }
    if (component.some(id => coastDistance[id] === 0)) continue;
    const outlet = component.reduce((best, id) => coastDistance[id] < coastDistance[best] ? id : best);
    if (coastDistance[outlet] < 0 || coastDistance[outlet] > 12) {
      throw new Error(`Projected river component has no plausible ocean/lake outlet near ${outlet % width},${Math.floor(outlet / width)}.`);
    }
    let id = outlet, added = 0;
    while (coastDistance[id] > 0) { const next = coastParent[id]; link(id, next); id = next; added++; }
    extensions.push(added);
  }
  const distance = new Map(), downstream = new Map(), ordered = [];
  for (const id of graph.keys()) {
    if (coastDistance[id] === 0 && !directedHeadwaters.has(id)) { distance.set(id, 0); downstream.set(id, coastParent[id]); ordered.push(id); }
  }
  for (let cursor = 0; cursor < ordered.length; cursor++) {
    const id = ordered[cursor];
    for (const next of graph.get(id)) {
      if (!distance.has(next)) {
        distance.set(next, distance.get(id) + 1); downstream.set(next, id); ordered.push(next);
      }
    }
  }
  if (ordered.length !== graph.size) throw new Error('Projected river graph contains undrained channels.');
  const contributing = new Map(ordered.map(id => [id, 1]));
  for (let i = ordered.length - 1; i >= 0; i--) {
    const to = downstream.get(ordered[i]);
    if (contributing.has(to)) contributing.set(to, contributing.get(to) + contributing.get(ordered[i]));
  }
  const rivers = ordered.map(id => {
    const to = downstream.get(id), edge = adjacent(id).find(point => point.id === to);
    return { x: id % width, y: Math.floor(id / width), toX: to % width, toY: Math.floor(to / width),
      direction: directions[edge.direction], distance: distance.get(id), contributingTiles: contributing.get(id),
      navigable: contributing.get(id) >= 8 };
  });
  return { rivers, stats: { sourceFeatures, sourceEdges: routes, samples, waterSamples, waterCrossings, failedRoutes,
    channels: rivers.length, navigable: rivers.filter(river => river.navigable).length,
    drainageExtensions: extensions.length, maximumDrainageExtension: Math.max(0, ...extensions) } };
}
