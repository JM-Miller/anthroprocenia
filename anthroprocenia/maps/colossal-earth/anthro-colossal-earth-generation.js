import * as terrain from '/base-standard/maps/map-globals.js';
import { buildRainfallMap } from '/base-standard/maps/elevation-terrain-generator.js';
import { addFeatures } from '/base-standard/maps/feature-biome-generator.js';
import { addNaturalWonders } from '/base-standard/maps/natural-wonder-generator.js';
import { generateResources } from '/base-standard/maps/resource-generator.js';
import { generateDiscoveries } from '/base-standard/maps/discovery-generator.js';
import { assignAdvancedStartRegions } from '/base-standard/maps/assign-advanced-start-region.js';
import { resourceGeography } from './anthro-colossal-earth-resources.js';
import { coastalMountainPlots } from '../coastal-mountain-buffer.js';

function definition(table, type) {
  const row = table.lookup(type);
  if (!row) throw new Error(`[ANTHROPROCENIA] Colossal Earth is missing native definition ${type}.`);
  return row.$index;
}

export function carveEarthRiverBeds(rivers, width, elevations) {
  if (!Number.isInteger(width) || width < 1 || elevations.length % width ||
      elevations.some(value => !Number.isFinite(value))) {
    throw new Error('[ANTHROPROCENIA] River carving requires a complete finite elevation grid.');
  }
  const result = elevations.slice(), channels = new Set(rivers.map(row => row.y * width + row.x));
  // The generated plan is downstream-first; propagate upstream limits toward the mouths.
  for (const river of rivers.slice().reverse()) {
    const outlet = river.toY * width + river.toX;
    if (channels.has(outlet)) result[outlet] = Math.min(result[outlet], result[river.y * width + river.x]);
  }
  return result;
}

export function earthTerrain(row) {
  const type = row[0];
  if (type !== 'TERRAIN_NAVIGABLE_RIVER' && !/^TERRAIN_(COAST|OCEAN|GRASS|PLAINS|DESERT|TUNDRA|SNOW)(?:_HILLS|_MOUNTAIN)?$/.test(type)) {
    throw new Error(`[ANTHROPROCENIA] Unsupported Earth terrain ${type}.`);
  }
  const nativeTerrain = type === 'TERRAIN_NAVIGABLE_RIVER' ? terrain.g_NavigableRiverTerrain
    : type.endsWith('_MOUNTAIN') ? terrain.g_MountainTerrain
    : type.endsWith('_HILLS') ? terrain.g_HillTerrain
    : type === 'TERRAIN_COAST' ? terrain.g_CoastTerrain
    : type === 'TERRAIN_OCEAN' ? terrain.g_OceanTerrain : terrain.g_FlatTerrain;
  const biome = /COAST|OCEAN/.test(type) ? terrain.g_MarineBiome
    : row[1] === 'FEATURE_JUNGLE' ? terrain.g_TropicalBiome
    : type.includes('GRASS') ? terrain.g_GrasslandBiome
    : type.includes('PLAINS') ? terrain.g_PlainsBiome
    : type.includes('DESERT') ? terrain.g_DesertBiome : terrain.g_TundraBiome;
  return { terrain: nativeTerrain, biome };
}

function adjacent(plot, width, height) {
  const x = plot % width, y = Math.floor(plot / width), east = x + (y & 1);
  return [[east, y + 1], [x + 1, y], [east, y - 1],
    [east - 1, y - 1], [x - 1, y], [east - 1, y + 1]]
    .filter(([, row]) => row >= 0 && row < height)
    .map(([col, row]) => row * width + (col + width) % width);
}

export function planEarthStarts(players, homelands, valid, distance, fertility, width, height, historic = true) {
  const byCiv = new Map(), assigned = new Map(), occupied = new Set();
  for (const row of homelands) {
    if (!byCiv.has(row.Civilization)) byCiv.set(row.Civilization, []);
    byCiv.get(row.Civilization).push(row);
  }
  for (const rows of byCiv.values()) rows.sort((a, b) => a.AlternateStart - b.AlternateStart);
  const ordered = players.slice().sort((a, b) => Number(b.human) - Number(a.human) || a.id - b.id);
  const reserved = new Set(historic ? ordered.map(player => byCiv.get(player.civilization)?.[0])
    .filter(Boolean).map(row => row.Y * width + row.X) : []);
  const primaryOwners = new Set();
  for (const player of ordered) {
    const candidates = historic ? byCiv.get(player.civilization) || [] : [];
    const primary = candidates[0], duplicate = primaryOwners.has(player.civilization);
    let plot = -1;
    if (primary && !duplicate) {
      const point = primary.Y * width + primary.X;
      if (valid(point) && !occupied.has(point)) plot = point;
    }
    if (plot < 0 && duplicate) {
      const existing = ordered.filter(other => other.civilization === player.civilization && assigned.has(other.id))
        .map(other => assigned.get(other.id));
      const options = [...new Set(existing.flatMap(point => adjacent(point, width, height)))]
        .filter(point => valid(point) && !occupied.has(point) && !reserved.has(point));
      options.sort((a, b) => fertility(b) - fertility(a) || a - b);
      plot = options[0] ?? -1;
    }
    if (plot < 0 && historic) {
      const alternate = candidates.find(row => {
        const point = row.Y * width + row.X;
        return valid(point) && !occupied.has(point) && !reserved.has(point);
      });
      if (alternate) plot = alternate.Y * width + alternate.X;
    }
    if (plot < 0) {
      let best = -Infinity;
      for (let point = 0; point < width * height; point++) {
        if (!valid(point) || occupied.has(point) || reserved.has(point)) continue;
        const separation = occupied.size ? Math.min(...[...occupied].map(other => distance(point, other))) : 12;
        const score = primary ? -distance(point, primary.Y * width + primary.X) * 10000 + fertility(point)
          : Math.min(separation, 12) * 10000 + fertility(point);
        if (score > best) { best = score; plot = point; }
      }
    }
    if (plot < 0) throw new Error(`[ANTHROPROCENIA] No legal Colossal Earth start for player ${player.id}.`);
    if (primary && plot !== primary.Y * width + primary.X && !duplicate) {
      console.log(`[ANTHROPROCENIA WARNING] ${player.civilization}: occupied/invalid homeland; using nearest legal Earth start.`);
    }
    occupied.add(plot); assigned.set(player.id, plot); primaryOwners.add(player.civilization);
  }
  return assigned;
}

function placeEarthWonders(width, height, authoredRows) {
  const mode = authoredRows ? 'real-only' : Configuration.getMapValue('NWPlacementMode') ?? 'real-only';
  const matches = value => mode === value || mode === Database.makeHash(value);
  const randomOnly = matches('random') || matches('YNAMP_NW_PLACEMENT_RANDOM');
  const mixed = matches('real-and-random') || matches('YNAMP_NW_PLACEMENT_REAL_AND_RANDOM');
  let placed = 0;
  if (!randomOnly) {
    for (const row of authoredRows || GameInfo.AnthroColossalEarthWonders) {
      const feature = GameInfo.Features.lookup(row.FeatureType);
      const wonder = GameInfo.Feature_NaturalWonders.lookup(row.FeatureType);
      if (!feature || !wonder) {
        if (row.Authored) throw new Error(`[ANTHROPROCENIA EDITOR] Enable the DLC containing ${row.FeatureType}.`);
        continue; // Optional DLC wonders are not installed in every game.
      }
      const origin = row.Y * width + row.X, queue = [origin], seen = new Set(queue);
      let found = false;
      for (let cursor = 0; cursor < queue.length; cursor++) {
        const plot = queue[cursor], x = plot % width, y = Math.floor(plot / width);
        const directions = row.Authored && row.Direction >= 0 ? [row.Direction]
          : row.FeatureType === 'FEATURE_MAPU_A_VAEA_BLOWHOLES' ? [0]
          : wonder.Direction < 0 ? [-1] : [wonder.Direction, 0, 1, 2, 3, 4, 5];
        for (const direction of new Set(directions)) {
          const params = { Feature: feature.$index, Direction: direction, Elevation: GameplayMap.getElevation(x, y) };
          if (!TerrainBuilder.canHaveFeatureParam(x, y, params)) continue;
          TerrainBuilder.setFeatureType(x, y, params);
          found = true; placed++; break;
        }
        if (found || row.Authored) break;
        for (const next of adjacent(plot, width, height)) {
          if (seen.has(next)) continue;
          const nx = next % width, ny = Math.floor(next / width);
          if (GameplayMap.getPlotDistance(row.X, row.Y, nx, ny) > 2) continue;
          seen.add(next); queue.push(next);
        }
      }
      if (!found) {
        if (row.Authored) throw new Error(`[ANTHROPROCENIA EDITOR] Native rules reject ${row.FeatureType} at ${row.X},${row.Y}. Check its footprint, terrain, river and cliff requirements.`);
        console.log(`[ANTHROPROCENIA WARNING] Native placement rejected geographic wonder ${row.FeatureType}.`);
      }
    }
  }
  if (randomOnly || mixed) {
    const map = GameInfo.Maps.lookup(GameplayMap.getMapSize());
    addNaturalWonders(width, height, Math.max(0, map.NumNaturalWonders - placed));
  }
}

export function placeEarthResources(width, height, reservedStarts = new Set()) {
  const regions = Array.from({ length: width * height }, () => new Set());
  for (const row of GameInfo.AnthroEarthRegions) {
    for (let y = row.Y; y < Math.min(height, row.Y + row.Height); y++) {
      for (let x = row.X; x < Math.min(width, row.X + row.Width); x++) regions[y * width + x].add(row.Region);
    }
  }
  const exclusive = new Map(), deposits = new Map();
  for (const row of resourceGeography.ResourceRegionExclusive) {
    if (!exclusive.has(row.Resource)) exclusive.set(row.Resource, new Set());
    exclusive.get(row.Resource).add(row.Region);
  }
  for (const row of resourceGeography.ResourceRegionDeposit) {
    if (!deposits.has(row.Resource)) deposits.set(row.Resource, new Set());
    deposits.get(row.Resource).add(row.Region);
  }
  const allowed = (plot, type) => !exclusive.has(type) || [...regions[plot]].some(region => exclusive.get(type).has(region));
  const removed = [], active = new Map();
  for (let plot = 0; plot < width * height; plot++) {
    const x = plot % width, y = Math.floor(plot / width), type = GameplayMap.getResourceType(x, y);
    if (type === ResourceTypes.NO_RESOURCE) continue;
    const row = GameInfo.Resources.lookup(type);
    if (!row) throw new Error(`[ANTHROPROCENIA] Unknown Earth resource ${type}.`);
    active.set(row.ResourceType, type);
    if (reservedStarts.has(plot) || !allowed(plot, row.ResourceType)) {
      removed.push({ plot, type, name: row.ResourceType });
      ResourceBuilder.setResourceType(x, y, ResourceTypes.NO_RESOURCE);
    }
  }
  for (const resource of removed) {
    const candidates = [];
    for (let plot = 0; plot < width * height; plot++) {
      const x = plot % width, y = Math.floor(plot / width);
      if (reservedStarts.has(plot) || !allowed(plot, resource.name) || GameplayMap.getResourceType(x, y) !== ResourceTypes.NO_RESOURCE ||
          !ResourceBuilder.canHaveResource(x, y, resource.type)) continue;
      candidates.push(plot);
    }
    if (candidates.length) {
      const rich = candidates.filter(plot => [...regions[plot]].some(region => deposits.get(resource.name)?.has(region)));
      const options = rich.length ? rich : candidates;
      const plot = options[TerrainBuilder.getRandomNumber(options.length, 'Anthroprocenia Earth resource geography')];
      ResourceBuilder.setResourceType(plot % width, Math.floor(plot / width), resource.type);
      continue;
    }
    const x = resource.plot % width, y = Math.floor(resource.plot / width);
    const replacement = !reservedStarts.has(resource.plot) && [...active].find(([name, type]) =>
      allowed(resource.plot, name) && ResourceBuilder.canHaveResource(x, y, type));
    if (replacement) ResourceBuilder.setResourceType(x, y, replacement[1]);
    console.log(`[ANTHROPROCENIA WARNING] No native-valid geographic site for ${resource.name}; ` +
      (replacement ? `replaced with ${replacement[0]}.` : 'resource slot could not be restored.'));
  }
}

export function generateColossalEarth(mapName, data, hooks) {
  const width = GameplayMap.getGridWidth(), height = GameplayMap.getGridHeight();
  if (data.length !== width || data.some(column => column.length !== height)) {
    throw new Error('[ANTHROPROCENIA] Colossal Earth data does not match the native grid.');
  }
  const each = callback => {
    for (let y = 0; y < height; y++) for (let x = 0; x < width; x++) callback(x, y, data[x][y]);
  };
  each((x, y, row) => {
    TerrainBuilder.setPlotTag(x, y, PlotTags.PLOT_TAG_NONE);
    TerrainBuilder.setTerrainType(x, y, earthTerrain(row).terrain);
  });
  TerrainBuilder.validateAndFixTerrain();
  AreaBuilder.recalculateAreas();
  TerrainBuilder.buildElevation();
  const plan = hooks.prepareRivers();
  buildRainfallMap(width, height);
  for (const river of plan.rivers) {
    TerrainBuilder.setRiverInfo(river.x, river.y, DirectionTypes[river.direction],
      river.navigable ? RiverTypes.RIVER_NAVIGABLE : RiverTypes.RIVER_MINOR);
  }
  TerrainBuilder.finalizeRivers(false, 25, 2, 2);
  TerrainBuilder.validateAndFixTerrain();
  each((x, y, row) => TerrainBuilder.setBiomeType(x, y, hooks.biome?.(x, y) ??
    (GameplayMap.isWater(x, y) ? terrain.g_MarineBiome : earthTerrain(row).biome)));
  hooks.applyTerrain?.(earthTerrain);
  TerrainBuilder.stampContinents();
  const continentField = hooks.paintContinents(data);
  if (!continentField || continentField.length !== width * height) {
    throw new Error('[ANTHROPROCENIA] Missing complete Earth continent classification.');
  }
  each((x, y, row) => {
    const east = /NORTH_AMERICA|SOUTH_AMERICA|OCEANIA/.test(continentField[y * width + x]);
    TerrainBuilder.setLandmassRegionId(x, y, east ? LandmassRegion.LANDMASS_REGION_EAST : LandmassRegion.LANDMASS_REGION_WEST);
    TerrainBuilder.setPlotTag(x, y, GameplayMap.isWater(x, y) ? PlotTags.PLOT_TAG_WATER
      : east ? PlotTags.PLOT_TAG_EAST_LANDMASS : PlotTags.PLOT_TAG_WEST_LANDMASS);
    if (GameplayMap.isWater(x, y)) TerrainBuilder.addPlotTag(x, y,
      east ? PlotTags.PLOT_TAG_EAST_WATER : PlotTags.PLOT_TAG_WEST_WATER);
  });
  if (!hooks.wonderRows) placeEarthWonders(width, height);
  TerrainBuilder.addFloodplains(4, 10);
  addFeatures(width, height);
  const snow = MapPlotEffects.getPlotEffectTypesContainingTags(['SNOW', 'HEAVY', 'PERMANENT']);
  if (!snow?.length) throw new Error('[ANTHROPROCENIA] Missing native permanent-snow effect.');
  each((x, y, row) => {
    if (row[0].includes('SNOW') && !GameplayMap.isWater(x, y) && !hooks.hasEffects?.(x, y)) {
      MapPlotEffects.addPlotEffect(y * width + x, snow[0]);
    }
    if (row[1] !== 'FEATURE_JUNGLE' || GameplayMap.isWater(x, y) || GameplayMap.isNavigableRiver(x, y) ||
        GameplayMap.getFeatureType(x, y) !== FeatureTypes.NO_FEATURE) return;
    TerrainBuilder.setFeatureType(x, y, { Feature: definition(GameInfo.Features, 'FEATURE_RAINFOREST'), Direction: -1, Elevation: 0 });
  });
  for (const plot of coastalMountainPlots(width, height,
    (x, y) => GameplayMap.isMountain(x, y),
    (x, y) => GameplayMap.isWater(x, y) && !GameplayMap.isNavigableRiver(x, y))) {
    if (hooks.hasTerrain?.(plot % width, Math.floor(plot / width))) continue;
    TerrainBuilder.setTerrainType(plot % width, Math.floor(plot / width), terrain.g_HillTerrain);
  }
  hooks.applyFeatures?.();
  if (hooks.wonderRows) placeEarthWonders(width, height, hooks.wonderRows);
  hooks.applyEffects?.();
  AreaBuilder.recalculateAreas();
  TerrainBuilder.storeWaterData();
  const players = Players.getAliveMajorIds().slice().sort((a, b) => a - b).map(id => ({
    id, human: Players.isHuman(id),
    civilization: GameInfo.Civilizations.lookup(Players.getEverAlive()[id].civilizationType).CivilizationType,
  }));
  const startRows = hooks.startRows || [...GameInfo.AnthroColossalEarthStarts];
  const tsl = Configuration.getMapValue('CivilizationTSL');
  const historic = tsl !== false && tsl !== 0 && tsl !== '0';
  const activeCivs = new Set(players.map(player => player.civilization));
  const reservedStarts = new Set(historic ? startRows
    .filter(row => row.AlternateStart === 0 && activeCivs.has(row.Civilization))
    .map(row => row.Y * width + row.X) : []);
  generateResources(width, height);
  placeEarthResources(width, height, reservedStarts);
  hooks.applyResources?.();
  FertilityBuilder.recalculate();
  const location = plot => ({ x: plot % width, y: Math.floor(plot / width) });
  const valid = plot => {
    const { x, y } = location(plot);
    return !GameplayMap.isWater(x, y) && !GameplayMap.isMountain(x, y) &&
      !GameplayMap.isNaturalWonder(x, y) && GameplayMap.getResourceType(x, y) === ResourceTypes.NO_RESOURCE;
  };
  const starts = planEarthStarts(players, startRows, valid,
    (a, b) => {
      const first = location(a), second = location(b);
      return GameplayMap.getPlotDistance(first.x, first.y, second.x, second.y);
    }, plot => {
      const { x, y } = location(plot);
      return StartPositioner.getPlotFertilityForCoord(x, y);
    }, width, height, historic);
  for (const [id, plot] of starts) {
    StartPositioner.setStartPosition(plot, id);
    if (StartPositioner.getStartPosition(id) !== plot) {
      throw new Error(`[ANTHROPROCENIA] Native start assignment failed for player ${id}.`);
    }
    console.log(`[ANTHROPROCENIA] Earth start player=${id} civilization=${players.find(player => player.id === id).civilization}` +
      ` plot=${plot % width},${Math.floor(plot / width)} historical=${tsl !== false && tsl !== 0 && tsl !== '0'}.`);
  }
  generateDiscoveries(width, height, [...starts.values()].slice(0, 10), terrain.g_PolarWaterRows);
  FertilityBuilder.recalculate();
  assignAdvancedStartRegions();
  console.log(`[ANTHROPROCENIA] ${mapName}: standalone generation completed for ${starts.size} players.`);
}
