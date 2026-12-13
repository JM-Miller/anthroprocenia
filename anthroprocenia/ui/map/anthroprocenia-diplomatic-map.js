export function allianceGroups(relationships) {
  const candidates = new Set();
  for (const [pair, code] of relationships) if (code === 3) {
    for (const id of pair.split(',').map(Number)) candidates.add(id);
  }
  const groups = [], assigned = new Set();
  for (const id of [...candidates].sort((a, b) => a - b)) {
    if (assigned.has(id)) continue;
    const group = [id];
    for (const other of [...candidates].sort((a, b) => a - b)) {
      if (other <= id || assigned.has(other)) continue;
      if (group.every(member => relationships.get(`${Math.min(member, other)},${Math.max(member, other)}`) === 3)) group.push(other);
    }
    if (group.length > 1) {
      groups.push(group);
      for (const member of group) assigned.add(member);
    }
  }
  return groups;
}

export function allianceColors(relationships, identities) {
  const colors = new Map();
  for (const group of allianceGroups(relationships)) group.forEach((id, rank) => colors.set(id, { owner: group[0], rank }));
  for (const [subject, identity] of identities) {
    const lord = identity[12];
    const pair = `${Math.min(subject, lord)},${Math.max(subject, lord)}`;
    if (!Number.isInteger(lord) || !relationships.has(pair) || relationships.get(pair) === 4) continue;
    const color = colors.get(lord) || { owner: lord, rank: 0 };
    colors.set(lord, color);
    colors.set(subject, color);
  }
  return colors;
}

// Shared edges between tiles of different owners painted in one alliance colour, where the frontier would otherwise vanish.
// `colorOwner(tile)` is the player whose colour fills the tile (negative when it has none); `colorGroup(owner)` is that
// player's shared-colour group. Neighbours farther apart than `reach` meet across the map seam.
export function allianceDividerEdges(tiles, neighbors, positions, visible, colorOwner, colorGroup, reach) {
  const edges = [], seen = new Set(), groups = new Map();
  const groupOf = owner => {
    if (!groups.has(owner)) groups.set(owner, colorGroup(owner));
    return groups.get(owner);
  };
  const shown = index => positions[index] && (!visible || visible[index] > 0);
  for (const index of tiles) {
    if (!shown(index)) continue;
    const owner = colorOwner(index);
    if (!(owner >= 0)) continue;
    const group = groupOf(owner);
    if (group === undefined) continue;
    const near = neighbors[index] || [];
    for (let d = 0; d < near.length; d++) {
      const other = near[d];
      if (!(other >= 0) || other === index || !shown(other)) continue;
      const lo = Math.min(index, other), hi = Math.max(index, other), key = lo * 1048576 + hi;
      if (seen.has(key)) continue;
      seen.add(key);
      const otherOwner = colorOwner(other);
      if (!(otherOwner >= 0) || otherOwner === owner || groupOf(otherOwner) !== group) continue;
      const direction = lo === index ? d : (neighbors[lo] || []).indexOf(hi);
      const back = hi === index ? d : (neighbors[hi] || []).indexOf(lo);
      if (direction < 0) continue;
      edges.push({ lo, hi, direction, back, group, seam: reach > 0 && Math.abs(positions[hi].x - positions[lo].x) > reach });
    }
  }
  return edges;
}

// A seam shade that stays legible on its own territory colour: darker on bright colours, lighter on deep ones.
export function allianceDividerColor(rgb) {
  const bright = rgb[0] * 0.299 + rgb[1] * 0.587 + rgb[2] * 0.114 >= 110;
  const toward = bright ? [12, 14, 18] : [255, 255, 255], amount = bright ? 0.42 : 0.5;
  return rgb.map((value, k) => Math.round(value * (1 - amount) + toward[k] * amount));
}

export function treatyPairs(events, treatyGroup, relationships, localPlayer) {
  const pairs = new Set();
  for (const [pair, code] of relationships) if (code === 3) pairs.add(pair);
  for (const event of events) {
    const a = event.initialPlayer, b = event.targetPlayer;
    if (event.actionGroup !== treatyGroup || !Number.isInteger(a) || !Number.isInteger(b) || a < 0 || b < 0 || a === b) continue;
    if (event.hidden && !event.revealed && a !== localPlayer && b !== localPlayer) continue;
    const pair = `${Math.min(a, b)},${Math.max(a, b)}`;
    if (relationships.has(pair) && relationships.get(pair) !== 4) pairs.add(pair);
  }
  return [...pairs].sort().map(pair => pair.split(',').map(Number));
}

export function treatyArrowPaths(frame, neighbors, positions, visible, pairs, width, height, mapWidth, zoom = 1) {
  const treaties = new Set(pairs.map(([a, b]) => `${Math.min(a, b)},${Math.max(a, b)}`));
  const shafts = [], heads = [], head = Math.min(width * 0.07, 5 / zoom);
  for (const [index, value] of frame) {
    if (!positions[index] || visible && !(visible[index] > 0)) continue;
    const owner = (value >> 3) & 63;
    for (const other of neighbors[index] || []) {
      if (other <= index || !frame.has(other) || !positions[other] || visible && !(visible[other] > 0)) continue;
      const nextOwner = (frame.get(other) >> 3) & 63;
      if (owner === nextOwner || !treaties.has(`${Math.min(owner, nextOwner)},${Math.max(owner, nextOwner)}`)) continue;
      const a = positions[index], b = positions[other], dy = b.y - a.y;
      let dx = b.x - a.x;
      if (mapWidth) dx -= Math.round(dx / mapWidth) * mapWidth;
      const length = Math.hypot(dx, dy);
      if (!length) continue;
      const ux = dx / length, uy = dy / length;
      for (let lane = -1; lane <= 1; lane++) {
        const direction = lane === 0 ? -1 : 1, offset = lane * width * 0.11;
        const start = direction === 1 ? a : b, end = direction === 1 ? b : a;
        const sx = start.x + width / 2 - uy * offset, sy = start.y + height / 2 + ux * offset;
        const ex = end.x + width / 2 - uy * offset, ey = end.y + height / 2 + ux * offset;
        const tx = ux * direction, ty = uy * direction, hx = ex - tx * head, hy = ey - ty * head;
        for (const [from, to] of wrappedSegments([sx, sy], [hx, hy], mapWidth)) shafts.push(`M${from[0]},${from[1]}L${to[0]},${to[1]}`);
        const ox = -ty * head * 0.5, oy = tx * head * 0.5;
        const shifts = [0], minX = Math.min(ex, hx + ox, hx - ox), maxX = Math.max(ex, hx + ox, hx - ox);
        if (mapWidth && minX < 0) shifts.push(mapWidth);
        if (mapWidth && maxX > mapWidth) shifts.push(-mapWidth);
        for (const shift of shifts) heads.push(`M${ex + shift},${ey}L${hx + ox + shift},${hy + oy}L${hx - ox + shift},${hy - oy}Z`);
      }
    }
  }
  return { shafts: shafts.join(''), heads: heads.join('') };
}

export function movementSegments(plots, neighbors, visible) {
  const segments = [];
  for (let i = 1; i < plots.length; i++) {
    const from = plots[i - 1], to = plots[i];
    if (!(neighbors[from] || []).includes(to)) continue;
    if (visible && (!(visible[from] > 0) || !(visible[to] > 0) || visible[from] !== 2 && visible[to] !== 2)) continue;
    segments.push([from, to]);
  }
  return segments;
}

export function wrappedSegments(from, to, mapWidth) {
  if (mapWidth) {
    if (from[0] < 0 || from[0] > mapWidth) from = [((from[0] % mapWidth) + mapWidth) % mapWidth, from[1]];
    if (to[0] < 0 || to[0] > mapWidth) to = [((to[0] % mapWidth) + mapWidth) % mapWidth, to[1]];
  }
  const dx = to[0] - from[0];
  if (!mapWidth || Math.abs(dx) <= mapWidth / 2) return [[from, to]];
  const wrappedDx = dx - Math.round(dx / mapWidth) * mapWidth;
  if (!wrappedDx) return [[from, [from[0], to[1]]], [[to[0], from[1]], to]];
  const boundary = from[0] + wrappedDx < 0 ? 0 : mapWidth;
  const y = from[1] + (to[1] - from[1]) * (boundary - from[0]) / wrappedDx;
  return [[from, [boundary, y]], [[boundary === 0 ? mapWidth : 0, y], to]];
}

export function movementArrowPaths(units, neighbors, positions, visible, width, height, mapWidth, zoom = 1) {
  const shafts = [], heads = [], seen = new Set(), head = Math.min(width * 0.08, 6 / zoom);
  for (const unit of units) {
    const plots = Array.isArray(unit[9]) ? unit[9] : unit[4] >= 0 ? [unit[4], unit[0]] : [];
    for (const [from, to] of movementSegments(plots, neighbors, visible)) {
      if (!positions[from] || !positions[to]) continue;
      const key = `${from}>${to}>${unit[1]}`;
      if (seen.has(key)) continue;
      seen.add(key);
      const a = [positions[from].x + width / 2, positions[from].y + height / 2];
      const b = [positions[to].x + width / 2, positions[to].y + height / 2];
      let dx = b[0] - a[0];
      if (mapWidth) dx -= Math.round(dx / mapWidth) * mapWidth;
      const dy = b[1] - a[1], length = Math.hypot(dx, dy);
      if (!length) continue;
      const ux = dx / length, uy = dy / length;
      const pieces = wrappedSegments(a, b, mapWidth);
      for (let index = 0; index < pieces.length; index++) {
        const [start, end] = pieces[index], final = index === pieces.length - 1;
        if (start[0] === end[0] && start[1] === end[1]) continue;
        const bx = end[0] - (final ? ux * head * 0.6 : 0), by = end[1] - (final ? uy * head * 0.6 : 0);
        shafts.push(`M${start[0].toFixed(1)},${start[1].toFixed(1)}L${bx.toFixed(1)},${by.toFixed(1)}`);
      }
      const hx = b[0] - ux * head, hy = b[1] - uy * head, sx = -uy * head * 0.55, sy = ux * head * 0.55;
      const shifts = [0], minX = Math.min(b[0], hx + sx, hx - sx), maxX = Math.max(b[0], hx + sx, hx - sx);
      if (mapWidth && minX < 0) shifts.push(mapWidth);
      if (mapWidth && maxX > mapWidth) shifts.push(-mapWidth);
      for (const shift of shifts) {
        heads.push(`M${(b[0] + shift).toFixed(1)},${b[1].toFixed(1)}L${(hx + sx + shift).toFixed(1)},${(hy + sy).toFixed(1)}L${(hx - sx + shift).toFixed(1)},${(hy - sy).toFixed(1)}Z`);
      }
    }
  }
  return { shafts: shafts.join(''), heads: heads.join('') };
}
