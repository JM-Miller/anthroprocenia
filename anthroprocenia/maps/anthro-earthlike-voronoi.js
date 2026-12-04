import './oversized-dimensions.js';
import { VoronoiEarthlike } from './earthlike-voronoi.js';
import { commonRequestMapData } from '/base-standard/maps/map-utilities.js';
import { generateMapFeatures } from '/base-standard/scripts/common-generation.js';
import { assignStartPositionsFromHexMap } from '/base-standard/maps/assign-starting-plots.js';
import { generateDiscoveries } from '/base-standard/maps/discovery-generator.js';
import { g_PolarWaterRows } from '/base-standard/maps/map-globals.js';
import { assignAdvancedStartRegions } from '/base-standard/maps/assign-advanced-start-region.js';
import { g_HillTerrain } from '/base-standard/maps/map-globals.js';
import { coastalMountainPlots } from './coastal-mountain-buffer.js';

export async function generateEarthlike() {
  const width = GameplayMap.getGridWidth(), height = GameplayMap.getGridHeight();
  if (!GameInfo.Maps.lookup(GameplayMap.getMapSize())) throw new Error('Earthlike: unknown native map size.');
  const map = new VoronoiEarthlike();
  const seaLevel = Configuration.getMapValue('SeaLevel');
  if (seaLevel === 'SEA_LEVEL_LOW') map.setSelectedVariantKey('Sea Level', 'Low');
  if (seaLevel === 'SEA_LEVEL_HIGH') map.setSelectedVariantKey('Sea Level', 'High');
  map.init({ x: width, y: height });
  map.setPrimaryMapSetting(['totalPlayers'], Players.getAliveMajorIds().length);
  map.simulate();
  // This is the native Continents finalization order. Await feature completion
  // so asynchronous failures cannot silently proceed to start placement.
  await generateMapFeatures(map.getHexTiles());
  const coastalMountains = coastalMountainPlots(width, height,
    (x, y) => GameplayMap.isMountain(x, y),
    (x, y) => GameplayMap.isWater(x, y) && !GameplayMap.isNavigableRiver(x, y));
  for (const plot of coastalMountains) TerrainBuilder.setTerrainType(plot % width, Math.floor(plot / width), g_HillTerrain);
  if (coastalMountains.length) FertilityBuilder.recalculate();
  map.createMajorPlayerAreas(tile => StartPositioner.getPlotFertilityForCoord(tile.coord.x, tile.coord.y));
  const starts = assignStartPositionsFromHexMap(map.getHexTiles());
  generateDiscoveries(width, height, starts, g_PolarWaterRows);
  FertilityBuilder.recalculate();
  assignAdvancedStartRegions();
}

engine.on('RequestMapInitData', commonRequestMapData(VoronoiEarthlike));
engine.on('GenerateMap', generateEarthlike);
