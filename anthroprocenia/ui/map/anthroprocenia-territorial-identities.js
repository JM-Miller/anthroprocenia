import { geographyDefinition } from '../../maps/colossal-earth/anthro-colossal-earth-geography-data.js';

const mainlandCache = new WeakMap();
const civilizationKey = value => String(value || '').replace(/^CIVILIZATION_/i, '').replace(/_/g, '').toUpperCase();
const land = (terrain, plot) => terrain[plot] >= 2 && terrain[plot] <= 8;

function mainlandTiles(geography, terrain, continent) {
  let cached = mainlandCache.get(geography);
  if (!cached || cached.terrain !== terrain) {
    cached = { terrain, continents: new Map() };
    mainlandCache.set(geography, cached);
  }
  if (cached.continents.has(continent.id)) return cached.continents.get(continent.id);
  const { width, height } = geography;
  if (!width || !height) throw new Error('Mainland geography dimensions are unavailable.');
  const target = new Set(continent.tiles), visited = new Set();
  let mainland = new Set(), largest = 0;
  for (const origin of target) {
    if (visited.has(origin) || !land(terrain, origin)) continue;
    const queue = [origin], members = new Set();
    visited.add(origin);
    for (let cursor = 0; cursor < queue.length; cursor++) {
      const plot = queue[cursor], x = plot % width, y = Math.floor(plot / width), east = x + (y & 1);
      if (target.has(plot) && land(terrain, plot)) members.add(plot);
      for (const [column, row] of [[east, y + 1], [x + 1, y], [east, y - 1],
        [east - 1, y - 1], [x - 1, y], [east - 1, y + 1]]) {
        const next = row * width + (column + width) % width;
        // Navigable river channels connect mainland shores but do not count as owned land.
        if (row < 0 || row >= height || visited.has(next) || !land(terrain, next) && terrain[next] !== 10) continue;
        visited.add(next); queue.push(next);
      }
    }
    if (members.size > largest) { mainland = members; largest = members.size; }
  }
  cached.continents.set(continent.id, mainland);
  return mainland;
}

export function territorialCountryIdentities(frame, geography, terrain, identities, definition = geographyDefinition) {
  const result = new Map(), areas = new Map(definition.areas.map(area => [area.id, area]));
  const ownedLand = new Map();
  for (const [plot, value] of frame) if (land(terrain, plot)) {
    const owner = (value >> 3) & 63;
    ownedLand.set(owner, (ownedLand.get(owner) || 0) + 1);
  }
  const islands = (geography.features || []).filter(area => area.type === 'island')
    .concat((geography.regions || []).filter(area => area.island));
  for (const rule of definition.countryIdentities || []) {
    const area = areas.get(rule.island), names = new Set([area.name, ...(area.aliases || [])]);
    const tiles = [...new Set(islands.filter(island => names.has(island.name)).flatMap(island => island.tiles))]
      .filter(plot => land(terrain, plot));
    if (!tiles.length || !frame.has(tiles[0])) continue;
    const owner = (frame.get(tiles[0]) >> 3) & 63;
    if (result.has(owner) || !rule.civilizations.some(type => civilizationKey(type) === civilizationKey(identities.get(owner)?.[5])) ||
        !tiles.every(plot => frame.has(plot) && ((frame.get(plot) >> 3) & 63) === owner)) continue;
    if (rule.majorityLand && tiles.length <= ownedLand.get(owner) / 2) continue;
    if (rule.mainlandContinent) {
      const canonical = areas.get(rule.mainlandContinent);
      const continent = (geography.continents || []).find(entry => entry.id === canonical.id || entry.name === canonical.name);
      if (!continent || ![...mainlandTiles(geography, terrain, continent)]
        .some(plot => frame.has(plot) && ((frame.get(plot) >> 3) & 63) === owner)) continue;
    }
    result.set(owner, { id: rule.id, name: rule.name, adjective: rule.adjective, people: rule.people });
  }
  return result;
}
