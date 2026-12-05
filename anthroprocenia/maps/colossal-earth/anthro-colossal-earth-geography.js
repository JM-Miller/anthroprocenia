export const geographyFields = {
  continentName: 'Continent name', subcontinentName: 'Subcontinent', regionName: 'Region', subregionName: 'Subregion', islandName: 'Island',
  archipelagoName: 'Archipelago', oceanName: 'Ocean', seaName: 'Sea', gulfName: 'Gulf',
  lakeName: 'Lake', riverName: 'River', mountainName: 'Mountain range',
};

// Original 180 x 94 atlas, shared by the native labels and standalone editor.
export const GIANT_EARTH_ATLAS = {
  "Eastern North Africa": [["Upper Aegyptus", 31, 45], ["Lower Aegyptus", 30, 50], ["Eastern Nubia", 33, 39], ["Western Nubia", 29, 39]],
  "Western North Africa": [["Maghreb", 8, 48], ["Western North African Coast", 6, 51], ["Western Sahara", 4, 41]],
  "Central North Africa": [["Tunisian Coast", 20, 50], ["Eastern Sahara", 22, 42]],
  "Eastern Central Africa": [["Ethiopia", 35, 32], ["Zagrab", 32, 35], ["Eastern Congo", 28, 25]],
  "Western Central Africa": [["Western Congo", 23, 25], ["Gold Coast", 12, 31], ["Ivory Coast", 9, 31]],
  "South Africa": [["Eastern South Africa", 30, 12], ["Western South Africa", 23, 12]],
  "Iberia": [["Catalonia", 11, 59], ["Cordoba", 7, 53], ["Northern Iberia", 7, 60], ["Western Iberia", 3, 56], ["Central Iberia", 7, 57]],
  "Britain": [["Wales", 8, 75], ["England", 11, 74], ["Scotland", 10, 80]],
  "Ireland": [["Northern Ireland", 5, 77], ["Southern Ireland", 4, 74]],
  "Scandinavia": [["Finland", 31, 82], ["Sweden", 26, 82], ["Norway", 21, 83], ["Denmark", 21, 75]],
  "Western Europe": [["Aquitaine", 12, 64], ["Provence", 16, 63], ["Brittany", 10, 68]],
  "Central Europe": [["Bohemia", 25, 68], ["Bavaria", 22, 66], ["Saxony", 23, 70], ["Pomerania", 25, 73], ["Switzerland", 19, 64], ["Hanover", 20, 72]],
  "Eastern Europe": [["Western Steppe", 38, 70], ["Western Siberia", 53, 82], ["Balkans", 27, 63], ["Greece", 28, 56], ["Latvia", 30, 76]],
  "East Asia": [["Japanese Archipelago", 99, 60], ["Southern China", 81, 52], ["Northern China", 81, 63], ["Inner Mongolia", 76, 68]],
  "North Asia": [["Outer Mongolia", 73, 73], ["Central Siberia", 76, 84], ["Eastern Siberia", 97, 86], ["Sakhalin", 96, 71]],
  "South Asia": [["Tibetan Plateau", 67, 59], ["Pakistan", 54, 53], ["Northeast India", 67, 51], ["Northwest India", 59, 51], ["Southeast India", 64, 40], ["Southwest India", 59, 40]],
  "Southeast Asia": [["Malaya", 76, 34], ["Western Indochina", 72, 45], ["Eastern Indochina", 79, 44], ["Indonesia", 83, 28]],
  "Eastern Australia": [["Southern Queensland", 101, 19], ["New South Wales", 101, 14], ["Victoria", 99, 10]],
  "Western Australia": [["Northwestern Australia", 85, 21], ["Southwestern Australia", 86, 11]],
  "Northern Australia": [["Northern Queensland", 101, 24], ["Australian Northern Territory", 93, 24], ["Northern West Australia", 88, 25]],
  "Southern Australia": [["Tasmania", 99, 4], ["Eastern South Australia", 96, 10], ["Western South Australia", 91, 10]],
  "Oceania": [["Micronesia", 106, 39], ["Melanesia", 110, 25], ["Hawaii", 117, 51], ["Northern Aotearoa Island", 112, 11], ["Southern Aotearoa Island", 109, 5], ["Taiwan", 88, 49]],
  "Greenland": [["Northeast Greenland", 174, 92], ["Southeast Greenland", 175, 88], ["Northwest Greenland", 166, 91], ["Southwest Greenland", 163, 86]],
  "Arctic North America": [["Eastern Arctic North America", 155, 86], ["Western Arctic North America", 127, 86]],
  "Great Plains": [["Northern Great Plains", 140, 70], ["Southern Great Plains", 140, 63]],
  "Great Lakes": [["Ohio", 149, 64], ["Pennsylvania", 153, 65], ["Michigan", 148, 68], ["Ontario", 151, 71], ["New York", 155, 67]],
  "Northeast": [["Newfoundland", 165, 73], ["Labrador", 163, 78], ["Massachusetts", 158, 66], ["Maine", 159, 69]],
  "Atlantic Southeast": [["Florida", 153, 55], ["Carolina", 154, 60], ["Virginia", 154, 63]],
  "Southern North America": [["Louisiana", 146, 57], ["Texas", 140, 57], ["Oklahoma", 141, 61], ["Alabama", 149, 59], ["Arkansas", 145, 61], ["Mississippi", 147, 59], ["Georgia", 151, 59]],
  "Southwest": [["Arizona", 132, 60], ["California", 129, 63], ["Utah", 133, 64], ["Nevada", 130, 64]],
  "North Pacific Coast": [["Oregon", 128, 69], ["Washington", 129, 72], ["Alberta", 134, 75]],
  "Western Amazon": [["Northwestern Amazon", 160, 31], ["Southwestern Amazon", 161, 24]],
  "Eastern Amazon": [["Orinoco", 161, 38], ["Northeastern Amazon", 172, 32], ["Southeastern Amazon", 173, 25]],
  "Northern Andes": [["Upper Northern Andes", 154, 37], ["Lower Northern Andes", 153, 28]],
  "Southern Andes": [["Upper Southern Andes", 156, 19], ["Lower Southern Andes", 158, 10]],
};

export function nearestEarthAtlasAnchor(source, parents) {
  let best = null, distance = Infinity;
  for (const parent of parents) for (const [name, x, y] of GIANT_EARTH_ATLAS[parent]) {
    const dx = Math.abs(source.x - x), d = Math.min(dx, 180 - dx) ** 2 + (source.y - y) ** 2;
    if (d < distance) { distance = d; best = { parent, name }; }
  }
  return best;
}

const featureFields = {
  islandName: 'island', archipelagoName: 'archipelago', oceanName: 'ocean',
  seaName: 'sea', gulfName: 'gulf', lakeName: 'lake', riverName: 'river', mountainName: 'mountains',
};

export function validateGeographyPlacement(project, field, indices, value) {
  if (value === null) return;
  const waterField = ['oceanName', 'seaName', 'gulfName', 'lakeName'].includes(field);
  const landField = ['islandName', 'archipelagoName', 'mountainName'].includes(field);
  const riverTiles = field === 'riverName' ? new Set(project.rivers.flatMap(row =>
    [row.y * project.width + row.x, row.toY * project.width + row.toX])) : null;
  for (const index of indices) {
    const tile = project.tiles[index], water = /COAST|OCEAN|NAVIGABLE_RIVER/.test(tile.terrain);
    const location = `${index % project.width},${Math.floor(index / project.width)}`;
    if (waterField && !water || landField && water) {
      throw new Error(`${geographyFields[field]} names require ${waterField ? 'water' : 'land'} tiles (${location}).`);
    }
    if (field === 'riverName' && !riverTiles.has(index) && !tile.terrain.includes('NAVIGABLE_RIVER')) {
      throw new Error(`River names require a river channel or endpoint (${location}).`);
    }
    if (field === 'mountainName' && !/MOUNTAIN/.test(tile.terrain) && !/VOLCANO/.test(tile.feature || '')) {
      throw new Error(`Mountain range names require mountains or a volcano (${location}).`);
    }
  }
}

export function validateGeographyNames(project) {
  const assigned = new Map(Object.keys(geographyFields).map(field => [field, []]));
  for (const [index, tile] of project.tiles.entries()) {
    for (const field of Object.keys(geographyFields)) {
      const value = tile[field];
      if (value !== undefined && value !== null &&
          (typeof value !== 'string' || value !== value.trim() || !value.length ||
           value.length > 120 || /[\x00-\x1f\x7f]/.test(value))) {
        throw new Error(`${geographyFields[field]} name at tile ${index} must be 1 to 120 trimmed characters, or null.`);
      }
      if (!tile.authored.includes(field)) continue;
      if (value === undefined) throw new Error(`Authored ${geographyFields[field]} name is missing at tile ${index}.`);
      if (value !== null) assigned.get(field).push(index);
    }
  }
  for (const [field, indices] of assigned) validateGeographyPlacement(project, field, indices, '');
}

export function applyEditorRegions(regions, regionForTile, project, helpers) {
  if (!project?.tiles.some(tile => ['regionName', 'islandName', 'archipelagoName']
    .some(field => tile.authored.includes(field)))) return;
  const groups = new Map(), assignedNames = new Set(project.tiles.flatMap(tile =>
    ['regionName', 'islandName', 'archipelagoName'].filter(field => tile.authored.includes(field))
      .map(field => tile[field])));
  for (const region of regions) for (const index of region.tiles) {
    const tile = project.tiles[index];
    const authored = field => tile.authored.includes(field);
    const island = !region.water && (authored('islandName') && !!tile.islandName ||
      authored('archipelagoName') && !!tile.archipelagoName || region.island);
    const field = authored('regionName') ? 'regionName'
      : !region.water && authored('islandName') ? 'islandName'
        : !region.water && authored('archipelagoName') ? 'archipelagoName' : null;
    const name = field ? tile[field] || '' : region.name;
    const key = JSON.stringify([name, region.water, region.continentId, !!island,
      assignedNames.has(name) || field ? null : region.id]);
    if (!groups.has(key)) groups.set(key, { ...region, name, island, tiles: [], boundary: [],
      earthAtlas: !!GIANT_EARTH_ATLAS[name], nativeEarthName: field ? true : region.nativeEarthName,
      requiredEarthName: field ? true : region.requiredEarthName });
    const entry = groups.get(key);
    if (field) { entry.nativeEarthName = true; entry.requiredEarthName = true; }
    entry.tiles.push(index);
  }
  regions.splice(0, regions.length, ...[...groups.values()].map(region => {
    region.tiles.sort((a, b) => a - b);
    return { ...region, id: `${region.water ? 'water' : 'land'}:${region.tiles[0]}`,
      center: helpers.center(region.tiles) };
  }));
  regionForTile.clear();
  for (const region of regions) for (const index of region.tiles) regionForTile.set(index, region.id);
}

function editedEntry(entry, tiles, id, name, helpers) {
  const membership = new Set(tiles), boundary = [];
  for (const index of tiles) for (const neighbor of helpers.neighbors(index)) {
    if (neighbor.index === null || neighbor.wrapped || !membership.has(neighbor.index)) {
      boundary.push({ index, direction: neighbor.direction });
    }
  }
  return { ...entry, id, name, tiles, boundary, center: helpers.center(tiles),
    nativeEarthName: true, requiredEarthName: true };
}

export function applyEditorSubregions(data, project, helpers) {
  if (!project?.tiles.some(tile => tile.authored.includes('subregionName'))) return data;
  const groups = new Map(), subregionForTile = new Map(), subregions = [];
  for (const entry of data.subregions) for (const index of entry.tiles) {
    const tile = project.tiles[index], authored = tile.authored.includes('subregionName');
    const name = authored ? tile.subregionName || '' : entry.name;
    const key = JSON.stringify([entry.parentId, name]);
    if (!groups.has(key)) groups.set(key, { entry, name, tiles: [] });
    groups.get(key).tiles.push(index);
  }
  for (const { entry, name, tiles } of groups.values()) for (const part of helpers.connected(tiles)) {
    part.sort((a, b) => a - b);
    const child = editedEntry(entry, part, `subregion:${entry.parentId}:${part[0]}`, name, helpers);
    subregions.push(child);
    for (const index of part) subregionForTile.set(index, child.id);
  }
  return { subregions, subregionForTile };
}

export function applyEditorFeatures(features, project, helpers) {
  if (!project) return features;
  for (const [field, type] of Object.entries(featureFields)) {
    const overrides = new Set(), groups = new Map();
    for (const [index, tile] of project.tiles.entries()) {
      if (!tile.authored.includes(field)) continue;
      overrides.add(index);
      if (!tile[field]) continue;
      if (!groups.has(tile[field])) groups.set(tile[field], []);
      groups.get(tile[field]).push(index);
    }
    if (!overrides.size) continue;
    const retained = [];
    for (const feature of features) {
      if (feature.type === type && groups.has(feature.name)) {
        groups.get(feature.name).push(...feature.tiles.filter(index => !overrides.has(index)));
        continue;
      }
      if (feature.type !== type || !feature.tiles.some(index => overrides.has(index))) { retained.push(feature); continue; }
      const tiles = feature.tiles.filter(index => !overrides.has(index));
      if (tiles.length) retained.push({ ...feature, tiles, center: helpers.center(tiles) });
    }
    for (const [name, tiles] of groups) {
      tiles.sort((a, b) => a - b);
      retained.push(editedEntry({ type }, tiles, `editor:${type}:${tiles[0]}`, name, helpers));
    }
    features = retained;
  }
  return features;
}

function neighbors(plot, width, height) {
  const x = plot % width, y = Math.floor(plot / width), east = x + (y & 1);
  return [[east, y + 1], [x + 1, y], [east, y - 1], [east - 1, y - 1], [x - 1, y], [east - 1, y + 1]]
    .filter(([, row]) => row >= 0 && row < height)
    .map(([col, row]) => row * width + (col + width) % width);
}

function nearest(origin, accept, width, height, radius) {
  const seen = new Set([origin]);
  let frontier = [origin];
  for (let distance = 0; distance <= radius; distance++) {
    const found = frontier.filter(accept).sort((a, b) => a - b)[0];
    if (found !== undefined) return found;
    const next = [];
    for (const plot of frontier) for (const neighbor of neighbors(plot, width, height)) {
      if (!seen.has(neighbor)) { seen.add(neighbor); next.push(neighbor); }
    }
    frontier = next;
  }
  return null;
}

export function reconcileEarthRegions(base, originalNames, originalSources, isLand) {
  const width = base.length, height = base[0].length, size = width * height;
  if (base.some(column => column.length !== height) || originalSources.length !== size) {
    throw new Error('Earth region reconciliation requires complete terrain and source grids.');
  }
  const baseLand = Array.from({ length: size }, (_, plot) => !/COAST|OCEAN/.test(base[plot % width][Math.floor(plot / width)][0]));
  const land = Array.from({ length: size }, (_, plot) => isLand(plot % width, Math.floor(plot / width)));
  const names = {}, sources = originalSources.slice(), continents = Array(size).fill(null), queue = [];
  for (let plot = 0; plot < size; plot++) {
    if (!land[plot]) continue;
    if (originalNames[plot]) { names[plot] = originalNames[plot]; queue.push(plot); }
    if (baseLand[plot]) continents[plot] = base[plot % width][Math.floor(plot / width)][2];
  }
  // Extend named shorelines through added land, never across unchanged mainland or water.
  for (let cursor = 0; cursor < queue.length; cursor++) {
    const plot = queue[cursor];
    for (const next of neighbors(plot, width, height)) {
      if (!land[next] || baseLand[next] || names[next]) continue;
      names[next] = names[plot]; queue.push(next);
    }
  }
  for (let plot = 0; plot < size; plot++) {
    if (!land[plot] || baseLand[plot]) continue;
    if (!names[plot]) {
      const named = nearest(plot, index => !!originalNames[index], width, height, 2);
      if (named !== null) names[plot] = originalNames[named];
    }
    const source = (names[plot] ? nearest(plot, index => baseLand[index] && originalNames[index] === names[plot],
      width, height, 4) : null) ?? nearest(plot, index => baseLand[index], width, height, 4);
    if (source !== null) {
      sources[plot] = originalSources[source];
      continents[plot] = base[source % width][Math.floor(source / width)][2];
    }
  }
  return { names, sources, continents };
}

export function reconcileEarthStarts(starts, tiles, width, height, regionNames, homelands) {
  const valid = plot => !/COAST|OCEAN|MOUNTAIN|NAVIGABLE_RIVER/.test(tiles[plot].terrain);
  const groups = new Map(), result = [];
  for (const row of starts) {
    if (!groups.has(row.civilization)) groups.set(row.civilization, []);
    groups.get(row.civilization).push(row);
  }
  for (const [civilization, rows] of groups) {
    const primary = rows.find(row => row.alternate === 0);
    if (!primary) { result.push(...rows.filter(row => valid(row.y * width + row.x))); continue; }
    const origin = primary.y * width + primary.x;
    let plot = origin;
    if (!valid(plot)) {
      const homeland = homelands[civilization.replace(/^CIVILIZATION_/, '')];
      const relocated = nearest(origin, index => valid(index) && (!homeland || regionNames[index] === homeland),
        width, height, 6);
      if (relocated === null) throw new Error(`No passable homeland remains for ${civilization}; place its primary start explicitly.`);
      plot = relocated;
    }
    const connected = new Set([plot]), queue = [plot];
    for (let cursor = 0; cursor < queue.length; cursor++) for (const next of neighbors(queue[cursor], width, height)) {
      if (connected.has(next) || /COAST|OCEAN/.test(tiles[next].terrain)) continue;
      connected.add(next); queue.push(next);
    }
    const region = regionNames[plot], candidates = [];
    const seen = new Set([plot]);
    let frontier = [plot];
    for (let distance = 1; distance <= 3; distance++) {
      const next = [];
      for (const current of frontier) for (const index of neighbors(current, width, height)) {
        if (seen.has(index)) continue;
        seen.add(index); next.push(index);
        if (connected.has(index) && valid(index) && (!region || regionNames[index] === region)) {
          candidates.push({ index, distance });
        }
      }
      frontier = next;
    }
    const existing = new Set(rows.filter(row => row.alternate).map(row => row.y * width + row.x));
    candidates.sort((a, b) => a.distance - b.distance || Number(existing.has(b.index)) - Number(existing.has(a.index)) || a.index - b.index);
    result.push({ ...primary, x: plot % width, y: Math.floor(plot / width) });
    const selected = candidates.slice(0, 8).sort((a, b) => a.distance - b.distance || a.index - b.index);
    for (const { index } of selected) result.push({
      civilization, x: index % width, y: Math.floor(index / width), alternate: 1,
    });
  }
  return result;
}
