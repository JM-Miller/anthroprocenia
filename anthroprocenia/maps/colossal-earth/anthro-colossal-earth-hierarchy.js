import { geographyDefinition } from './anthro-colossal-earth-geography-data.js';

export const hierarchyFields = ['continentName', 'subcontinentName', 'regionName', 'subregionName'];
const kinds = ['continent', 'subcontinent', 'region', 'subregion'];
export const featureNameFields = {
  islandName: 'island', archipelagoName: 'archipelago', oceanName: 'ocean',
  seaName: 'sea', gulfName: 'gulf', lakeName: 'lake', riverName: 'river', mountainName: 'mountains',
};
const compiled = new WeakMap();

export function geographyTiles(text, size) {
  const tiles = [], seen = new Set();
  for (const token of (text || '').split(',').filter(Boolean)) {
    const match = /^(\d+)(?:-(\d+))?$/.exec(token.trim());
    if (!match) throw new Error(`Invalid geography tile range: ${token}`);
    const first = Number(match[1]), last = Number(match[2] || match[1]);
    if (last < first || last >= size) throw new Error(`Geography tile range is outside the map: ${token}`);
    for (let tile = first; tile <= last; tile++) {
      if (seen.has(tile)) throw new Error(`Repeated geography tile: ${tile}`);
      seen.add(tile); tiles.push(tile);
    }
  }
  return tiles;
}

function atlas(definition) {
  if (compiled.has(definition)) return compiled.get(definition);
  const byId = new Map(), byName = new Map(), children = new Map();
  for (const area of definition.areas) {
    if (byId.has(area.id)) throw new Error(`Repeated geography ID: ${area.id}`);
    byId.set(area.id, area);
    for (const name of [area.name, ...(area.aliases || [])]) {
      const key = `${area.kind}|${name}`;
      if (!byName.has(key)) byName.set(key, []);
      byName.get(key).push(area);
    }
    if (!children.has(area.parent)) children.set(area.parent, []);
    children.get(area.parent).push(area);
  }
  const chain = area => {
    const result = [], seen = new Set();
    while (area && area.kind !== 'world') {
      if (seen.has(area.id)) throw new Error(`Cyclic geography parent: ${area.id}`);
      seen.add(area.id); result.unshift(area);
      if (area.parent && !byId.has(area.parent)) throw new Error(`Missing geography parent: ${area.parent}`);
      area = byId.get(area.parent);
    }
    return result;
  };
  const defaults = Array(definition.width * definition.height);
  for (const area of definition.areas) {
    if (area.kind !== 'subregion') continue;
    const path = chain(area);
    if (path.length !== 4 || path.some((entry, level) => entry.kind !== kinds[level])) {
      throw new Error(`Expected continent/subcontinent/region/subregion ancestry: ${area.id}`);
    }
    for (const plot of geographyTiles(area.tiles, defaults.length)) {
      if (defaults[plot]) throw new Error(`Overlapping default subregions at tile ${plot}`);
      defaults[plot] = path;
    }
  }
  for (let plot = 0; plot < defaults.length; plot++) {
    if (!defaults[plot]) throw new Error(`No default subregion at tile ${plot}`);
  }
  const result = { byId, byName, children, chain, defaults };
  compiled.set(definition, result);
  return result;
}

export function hierarchyTileNames(tile, plot, definition = geographyDefinition) {
  const data = atlas(definition), path = data.defaults[plot]?.slice();
  if (!path) throw new Error(`No geographic hierarchy for tile ${plot}`);
  const authored = field => tile.authored.includes(field);
  const generated = (level, parent, name) => ({
    id: `editor:${parent?.id || 'world'}:${kinds[level]}:${encodeURIComponent(name)}`,
    kind: kinds[level], parent: parent?.id || 'world', name,
  });
  for (let level = 0; level < hierarchyFields.length; level++) {
    const field = hierarchyFields[level];
    if (!authored(field)) continue;
    const name = tile[field] || '';
    const candidates = data.byName.get(`${kinds[level]}|${name}`) || [];
    const matching = candidates.filter(area => {
      const ancestors = data.chain(area);
      return ancestors.every((entry, index) => index === level || !authored(hierarchyFields[index]) ||
        (tile[hierarchyFields[index]] || '') === entry.name);
    });
    if (candidates.length && !matching.length) {
      throw new Error(`Conflicting geographic parent for ${name} at tile ${plot}`);
    }
    const chosen = matching.find(area => data.chain(area)[0].id === path[0].id) || matching[0];
    if (chosen) {
      const ancestors = data.chain(chosen);
      for (let index = 0; index <= level; index++) path[index] = ancestors[index];
    } else path[level] = generated(level, path[level - 1], name);
    for (let index = level + 1; index < path.length; index++) {
      if (path[index].parent === path[index - 1].id) continue;
      path[index] = generated(index, path[index - 1], '');
    }
  }
  return path;
}

export function prepareHierarchyPaint(tile, field, value, definition = geographyDefinition) {
  const level = hierarchyFields.indexOf(field);
  if (level < 0) return;
  const data = atlas(definition), candidates = data.byName.get(`${kinds[level]}|${value}`) || [];
  if (candidates.length > 1) throw new Error(`Use a unique geographic name in XML for ${value}`);
  const ancestors = candidates.length ? data.chain(candidates[0]) : [];
  for (let index = 0; index < hierarchyFields.length; index++) {
    if (index === level) continue;
    const key = hierarchyFields[index];
    if (index < level && ancestors[index]) {
      tile[key] = ancestors[index].name;
      if (!tile.authored.includes(key)) tile.authored.push(key);
    } else if (index > level) {
      delete tile[key];
      tile.authored = tile.authored.filter(item => item !== key);
    }
  }
}

function neighbors(plot, width, height) {
  const x = plot % width, y = Math.floor(plot / width), east = x + (y & 1);
  return [[east, y + 1], [x + 1, y], [east, y - 1],
    [east - 1, y - 1], [x - 1, y], [east - 1, y + 1]].map(([column, row], direction) => ({
    index: row < 0 || row >= height ? null : row * width + (column + width) % width,
    direction, wrapped: column < 0 || column >= width,
  }));
}

export function projectHierarchy(project, definition = geographyDefinition) {
  if (project.width !== definition.width || project.height !== definition.height) {
    throw new Error('Geography XML dimensions do not match the editor map.');
  }
  const { width, height } = project, data = atlas(definition);
  const collections = kinds.map(() => new Map()), fieldMaps = Object.fromEntries(
    [...hierarchyFields, ...Object.keys(featureNameFields)].map(field => [field, {}]));
  const regionForTile = new Map(), subregionForTile = new Map(), locations = new Map();
  for (let plot = 0; plot < project.tiles.length; plot++) {
    const path = hierarchyTileNames(project.tiles[plot], plot, definition);
    locations.set(plot, { x: plot % width, y: Math.floor(plot / width) });
    for (let level = 0; level < path.length; level++) {
      const area = path[level], entries = collections[level];
      if (!entries.has(area.id)) entries.set(area.id, { id: area.id, name: area.name,
        parentId: level ? path[level - 1].id : null, type: area.kind, continentId: path[0].id,
        subcontinentId: level > 0 ? path[1].id : null, tiles: [], boundary: [], water: true,
        nativeEarthName: true, requiredEarthName: true });
      const entry = entries.get(area.id);
      entry.tiles.push(plot);
      if (!/COAST|OCEAN|NAVIGABLE_RIVER/.test(project.tiles[plot].terrain)) entry.water = false;
      fieldMaps[hierarchyFields[level]][plot] = area.name;
    }
    regionForTile.set(plot, path[2].id); subregionForTile.set(plot, path[3].id);
  }
  const finish = entry => {
    const membership = new Set(entry.tiles), anchor = entry.tiles[0] % width;
    const x = entry.tiles.reduce((sum, plot) => sum + anchor +
      ((plot % width - anchor + width * 1.5) % width) - width / 2, 0) / entry.tiles.length;
    const y = entry.tiles.reduce((sum, plot) => sum + Math.floor(plot / width), 0) / entry.tiles.length;
    entry.center = entry.tiles.reduce((best, plot) => {
      const distance = value => {
        const dx = Math.abs(value % width - (x + width) % width);
        return Math.min(dx, width - dx) ** 2 + (Math.floor(value / width) - y) ** 2;
      };
      return distance(plot) < distance(best) ? plot : best;
    }, entry.tiles[0]);
    for (const plot of entry.tiles) for (const neighbor of neighbors(plot, width, height)) {
      if (neighbor.index === null || neighbor.wrapped || !membership.has(neighbor.index)) {
        entry.boundary.push({ index: plot, direction: neighbor.direction });
      }
    }
    return entry;
  };
  const features = [];
  for (const [field, kind] of Object.entries(featureNameFields)) {
    const authored = new Set(), groups = new Map(), replacementNames = new Set();
    for (let plot = 0; plot < project.tiles.length; plot++) {
      const tile = project.tiles[plot];
      if (!tile.authored.includes(field)) continue;
      authored.add(plot);
      if (tile[field]) {
        replacementNames.add(tile[field]);
        if (!groups.has(tile[field])) groups.set(tile[field], { id: `editor:${kind}:${encodeURIComponent(tile[field])}`,
          name: tile[field], type: kind, tiles: [], boundary: [], nativeEarthName: true });
        groups.get(tile[field]).tiles.push(plot);
      }
    }
    for (const area of definition.areas) {
      if (area.kind !== kind || replacementNames.has(area.name)) continue;
      const tiles = geographyTiles(area.tiles, project.tiles.length).filter(plot => !authored.has(plot));
      if (tiles.length) groups.set(area.name, { id: area.id, name: area.name, type: kind,
        parentId: area.parent, tiles, boundary: [], nativeEarthName: true });
    }
    for (const feature of groups.values()) {
      finish(feature);
      if (!feature.parentId) feature.parentId = regionForTile.get(feature.center);
      features.push(feature);
      for (const plot of feature.tiles) fieldMaps[field][plot] = feature.name;
    }
  }
  const [continents, subcontinents, regions, subregions] = collections.map(entries => [...entries.values()].map(finish));
  const boundary = regions.flatMap(region => region.boundary.map(edge => ({ ...edge, regionId: region.id })));
  return { width, height, continents, subcontinents, regions, subregions, features,
    regionForTile, subregionForTile, locations, boundary, fieldMaps };
}

export function geographyPalette(definition = geographyDefinition) {
  return Object.fromEntries([...hierarchyFields.map((field, level) => [field, kinds[level]]),
    ...Object.entries(featureNameFields)].map(([field, kind]) => [field,
    [...new Set(definition.areas.filter(area => area.kind === kind).map(area => area.name))].sort()]));
}
