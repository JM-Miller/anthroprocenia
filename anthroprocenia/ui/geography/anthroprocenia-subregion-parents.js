// Keeps every sub-region inside exactly one parent region of the same geography.
// A sub-region is valid when its parent exists and every one of its tiles lies in that parent, with no tile claimed
// twice. Anything else is repaired in place, deterministically: the parent becomes the region holding most of the
// sub-region's tiles, else the region sharing the longest border with it, else the nearest region.

function tileRecords(geography) {
  const width = geography.width || 0, height = geography.height || Infinity, locations = geography.locations;
  const at = index => (locations && typeof locations.get === 'function' && locations.get(index)) ||
    (width ? { x: index % width, y: Math.floor(index / width) } : null);
  const neighbors = index => {
    const plot = at(index);
    if (!plot || !width) return [];
    const east = plot.x + (plot.y & 1);
    return [[east, plot.y + 1], [plot.x + 1, plot.y], [east, plot.y - 1],
      [east - 1, plot.y - 1], [plot.x - 1, plot.y], [east - 1, plot.y + 1]].map(([column, row], direction) => ({
      index: row < 0 || row >= height ? null : row * width + (column + width) % width,
      direction, wrapped: column < 0 || column >= width,
    }));
  };
  return { width, at, neighbors };
}

function outline(tiles, neighbors) {
  const membership = new Set(tiles), boundary = [];
  for (const index of tiles) for (const neighbor of neighbors(index)) {
    if (neighbor.index === null || neighbor.wrapped || !membership.has(neighbor.index)) {
      boundary.push({ index, direction: neighbor.direction });
    }
  }
  return boundary;
}

function centroid(tiles, at, width) {
  const points = tiles.map(at).filter(Boolean);
  if (!points.length) return null;
  const anchor = points[0].x;
  let x = points.reduce((sum, point) => sum + (width
    ? anchor + ((point.x - anchor + width * 1.5) % width) - width / 2 : point.x), 0) / points.length;
  if (width) x = (x + width) % width;
  return { x, y: points.reduce((sum, point) => sum + point.y, 0) / points.length };
}

function distance(a, b, width) {
  let dx = Math.abs(a.x - b.x);
  if (width) { dx %= width; dx = Math.min(dx, width - dx); }
  return dx * dx + (a.y - b.y) ** 2;
}

function centerTile(tiles, at, width) {
  const middle = centroid(tiles, at, width);
  if (!middle) return tiles[0];
  return tiles.reduce((best, index) => {
    const delta = distance(at(index), middle, width) - distance(at(best), middle, width);
    return delta < 0 || delta === 0 && index < best ? index : best;
  }, tiles[0]);
}

// Lists every sub-region that is not wholly inside one existing parent region. Empty for sound geography.
export function findOrphanSubregions(geography) {
  const subregions = geography && Array.isArray(geography.subregions) ? geography.subregions : [];
  if (!subregions.length) return [];
  const parents = new Set((geography.regions || []).map(region => region.id));
  const regionForTile = geography.regionForTile, claimed = new Set(), orphans = [];
  for (const subregion of subregions) {
    let reason = parents.has(subregion.parentId) ? '' : 'missing-parent';
    for (const index of subregion.tiles || []) {
      if (claimed.has(index)) reason = reason || 'shared-tile';
      else if (!regionForTile || regionForTile.get(index) !== subregion.parentId) reason = reason || 'outside-parent';
      claimed.add(index);
    }
    if (reason) orphans.push({ id: subregion.id, parentId: subregion.parentId == null ? null : subregion.parentId, reason });
  }
  return orphans;
}

// Repairs the geography in place and returns one record per change. Sound geography is left untouched.
export function repairSubregionParents(geography) {
  const repairs = [];
  if (!findOrphanSubregions(geography).length) return repairs;
  const { width, at, neighbors } = tileRecords(geography);
  if (!Array.isArray(geography.regions)) geography.regions = [];
  const regions = geography.regions, order = new Map(regions.map((region, position) => [region.id, position]));
  const byId = new Map(regions.map(region => [region.id, region]));
  if (!geography.regionForTile || typeof geography.regionForTile.get !== 'function') {
    geography.regionForTile = new Map();
    for (const region of regions) for (const index of region.tiles || []) geography.regionForTile.set(index, region.id);
  }
  const regionForTile = geography.regionForTile;
  const regionOf = index => {
    const id = regionForTile.get(index);
    return byId.has(id) ? id : undefined;
  };
  const first = (candidates, score, keep) => {
    // Highest score wins; a tie keeps the present parent, else the region listed first in the geography.
    let best;
    for (const id of candidates) {
      const delta = best === undefined ? 1 : score(id) - score(best);
      if (delta > 0 || delta === 0 && best !== keep && (id === keep || order.get(id) < order.get(best))) best = id;
    }
    return best;
  };
  let centers = null;
  const regionCenter = id => {
    if (!centers) centers = new Map();
    if (!centers.has(id)) {
      const region = byId.get(id), tiles = region.tiles || [];
      centers.set(id, tiles.length ? centroid(tiles, at, width) : region.center != null ? at(region.center) : null);
    }
    return centers.get(id);
  };
  const touchedRegions = new Set(), claimed = new Set(), used = new Set(), result = [];
  for (const subregion of geography.subregions) used.add(subregion.id);
  const adopt = (subregion, parentId) => {
    const parent = byId.get(parentId);
    subregion.parentId = parentId;
    if ('continentId' in parent || 'continentId' in subregion) subregion.continentId = parent.continentId ?? null;
    if ('water' in subregion) subregion.water = !!parent.water;
    if ('island' in subregion || parent.island) subregion.island = parent.island;
  };
  const reshape = (subregion, tiles) => {
    subregion.tiles = tiles;
    if ('center' in subregion || width) subregion.center = centerTile(tiles, at, width);
    if (width) subregion.boundary = outline(tiles, neighbors);
  };
  for (const subregion of geography.subregions) {
    const original = subregion.tiles || [], from = subregion.parentId == null ? null : subregion.parentId;
    const tiles = [];
    for (const index of original) if (!claimed.has(index)) { claimed.add(index); tiles.push(index); }
    if (original.length && !tiles.length) {
      repairs.push({ id: subregion.id, from, to: null, reason: 'shared-tile', removed: true });
      continue;
    }
    const held = new Map(), loose = [];
    for (const index of tiles) {
      const id = regionOf(index);
      if (id === undefined) loose.push(index);
      else if (held.has(id)) held.get(id).push(index);
      else held.set(id, [index]);
    }
    let parentId, reason;
    if (held.size) {
      parentId = first(held.keys(), id => held.get(id).length, from);
      reason = 'most-tiles';
    } else {
      const borders = new Map();
      for (const index of loose) for (const neighbor of neighbors(index)) {
        const id = neighbor.index === null ? undefined : regionOf(neighbor.index);
        if (id !== undefined) borders.set(id, (borders.get(id) || 0) + 1);
      }
      const middle = loose.length ? centroid(loose, at, width) : null;
      const near = middle ? regions.map(region => region.id).filter(id => regionCenter(id)) : [];
      if (borders.size) { parentId = first(borders.keys(), id => borders.get(id), from); reason = 'longest-border'; }
      else if (near.length) { parentId = first(near, id => -distance(regionCenter(id), middle, width), from); reason = 'nearest'; }
      else if (byId.has(from)) { parentId = from; reason = 'kept'; }
      else if (regions.length) { parentId = regions[0].id; reason = 'first-region'; }
      else {
        // No region exists at all: the land of the sub-region becomes its own region.
        let id = `region:${subregion.id}`;
        while (byId.has(id)) id += '+';
        const region = { id, name: subregion.name, tiles: [], boundary: [], center: subregion.center,
          water: !!subregion.water, island: subregion.island, continentId: subregion.continentId ?? null };
        regions.push(region); byId.set(id, region); order.set(id, regions.length - 1);
        parentId = id; reason = 'own-region';
      }
    }
    const parent = byId.get(parentId), body = (held.get(parentId) || []).concat(loose);
    if (loose.length) {
      if (!Array.isArray(parent.tiles)) parent.tiles = [];
      for (const index of loose) { regionForTile.set(index, parentId); parent.tiles.push(index); }
      parent.tiles.sort((a, b) => a - b);
      touchedRegions.add(parentId);
      if (centers) centers.delete(parentId);
    }
    if (from !== parentId || body.length !== original.length) {
      repairs.push({ id: subregion.id, from, to: parentId, reason });
      adopt(subregion, parentId);
      if (body.length !== original.length || loose.length) reshape(subregion, body.slice().sort((a, b) => a - b));
    }
    result.push(subregion);
    // Parts lying in other regions stay where they are and answer to the region that holds them.
    for (const [id, part] of held) {
      if (id === parentId) continue;
      part.sort((a, b) => a - b);
      let pieceId = `subregion:${id}:${part[0]}`;
      while (used.has(pieceId)) pieceId += '+';
      used.add(pieceId);
      const piece = { ...subregion, id: pieceId };
      adopt(piece, id); reshape(piece, part);
      repairs.push({ id: pieceId, from, to: id, reason: 'split', source: subregion.id });
      result.push(piece);
    }
  }
  geography.subregions.length = 0;
  for (const subregion of result) geography.subregions.push(subregion);
  const lookup = geography.subregionForTile;
  if (lookup && typeof lookup.clear === 'function' && typeof lookup.set === 'function') lookup.clear();
  else geography.subregionForTile = new Map();
  for (const subregion of result) for (const index of subregion.tiles || []) geography.subregionForTile.set(index, subregion.id);
  if (width && touchedRegions.size) {
    for (const id of touchedRegions) byId.get(id).boundary = outline(byId.get(id).tiles, neighbors);
    if (Array.isArray(geography.boundary)) {
      geography.boundary = regions.flatMap(region => (region.boundary || []).map(edge => ({ ...edge, regionId: region.id })));
    }
  }
  return repairs;
}
