import '../oversized-dimensions.js';
import { generateColossalEarth, carveEarthRiverBeds } from './anthro-colossal-earth-generation.js';
import { GetMap, metadata, riverPlan, wonderSites, wonderAnchors } from './anthro-colossal-earth-data.js';
import { projectedContinentField } from '../../ui/geography/anthroprocenia-earth-projection.js';
import { editorMap } from './anthro-colossal-earth-editor-map.js';
import { earthEditorHooks } from './anthro-colossal-earth-editor.js';
import { sourceTiles, gameplayRegionNames } from './anthro-colossal-earth-source.js';
import { reconcileEarthRegions } from './anthro-colossal-earth-geography.js';

const MAP_NAME = 'AnthroColossalEarth';

function requestMapData(params) {
  if (params.width !== metadata.width || params.height !== metadata.height) {
    throw new Error(`[ANTHROPROCENIA] Colossal Earth requires ${metadata.width}x${metadata.height}; received ${params.width}x${params.height}.`);
  }
  params.wrapX = true;
  params.wrapY = false;
  console.log(`[ANTHROPROCENIA] Colossal Earth: ${params.width}x${params.height}, ${metadata.projection}.`);
  engine.call('SetMapInitData', params);
}

function generateMap() {
  const width = GameplayMap.getGridWidth(), height = GameplayMap.getGridHeight();
  if (width !== metadata.width || height !== metadata.height) throw new Error('[ANTHROPROCENIA] Colossal Earth native grid mismatch.');
  const base = GetMap();
  const geography = editorMap ? reconcileEarthRegions(base, gameplayRegionNames, sourceTiles,
    (x, y) => !/COAST|OCEAN/.test(editorMap.tiles[y * width + x].terrain)) : null;
  const editor = earthEditorHooks(editorMap, wonderAnchors, geography);
  const importedMap = editor.mapData ? editor.mapData(base) : base;
  const activeRiverPlan = editor.riverPlan ? editor.riverPlan(riverPlan) : riverPlan;
  generateColossalEarth(MAP_NAME, importedMap, {
    ...editor,
    prepareRivers() {
      const elevations = Array.from({ length: width * height }, (_, i) =>
        GameplayMap.getElevation(i % width, Math.floor(i / width)));
      const carved = carveEarthRiverBeds(activeRiverPlan.rivers, width, elevations);
      const maximumElevation = elevations.reduce((maximum, value) => Math.max(maximum, value), -Infinity);
      const waterfall = activeRiverPlan.rivers.find(river => river.x === wonderSites.gullfoss.x && river.y === wonderSites.gullfoss.y);
      if (!waterfall && !editorMap) throw new Error('[ANTHROPROCENIA] Gullfoss is missing its authored river reach.');
      let upstream, downstream;
      if (waterfall) {
        upstream = waterfall.y * width + waterfall.x; downstream = waterfall.toY * width + waterfall.toX;
        carved[upstream] = Math.min(maximumElevation, Math.max(carved[upstream], carved[downstream] + 32));
        carved[downstream] = Math.min(carved[downstream], carved[upstream] - 32);
      }
      const { x, y } = wonderSites.tonga, east = x + (y & 1);
      const coast = [[east, y + 1], [x + 1, y], [east, y - 1], [east - 1, y - 1], [x - 1, y], [east - 1, y + 1]]
        .filter(([col, row]) => row >= 0 && row < height && /COAST|OCEAN/.test(importedMap[(col + width) % width][row][0]))
        .map(([col, row]) => carved[row * width + (col + width) % width]);
      if (!coast.length && !editorMap) throw new Error('[ANTHROPROCENIA] Mapu a Vaea requires the authored Tonga coastline.');
      if (coast.length) carved[y * width + x] = Math.min(maximumElevation, Math.max(carved[y * width + x], Math.min(...coast) + 32));
      editor.elevations?.(carved);
      TerrainBuilder.setElevation(carved);
      TerrainBuilder.generateCliffsFromElevation();
      if (waterfall) console.log(`[ANTHROPROCENIA] Gullfoss river-edge cliff=${GameplayMap.isCliffCrossing(waterfall.x, waterfall.y, DirectionTypes[waterfall.direction])}; river drop=${carved[upstream] - carved[downstream]}.`);
      return activeRiverPlan;
    },
    paintContinents(data) {
      console.log(`[ANTHROPROCENIA] Native river enums: minor=${RiverTypes.RIVER_MINOR}, navigable=${RiverTypes.RIVER_NAVIGABLE}; finalized Hvita class=${GameplayMap.getRiverType(wonderSites.gullfoss.x, wonderSites.gullfoss.y)}.`);
      const projected = projectedContinentField(data);
      const field = editor.continents ? editor.continents(projected) : projected, definitions = new Map();
      for (const type of new Set(field)) {
        const definition = GameInfo.Continents.lookup(type);
        if (!definition) throw new Error(`[ANTHROPROCENIA] Missing projected continent definition ${type}.`);
        definitions.set(type, definition.$index);
      }
      for (let y = 0; y < height; y++) {
        for (let x = 0; x < width; x++) {
          if (GameplayMap.isWater(x, y)) continue;
          TerrainBuilder.setContinentType(x, y, definitions.get(field[y * width + x]));
        }
      }
      return field;
    },
  });
  console.log(`[ANTHROPROCENIA] Colossal Earth generated; ${activeRiverPlan.rivers.length} projected river channels.`);
}

engine.on('RequestMapInitData', requestMapData);
engine.on('GenerateMap', generateMap);
