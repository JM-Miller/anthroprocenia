import './oversized-dimensions.js';
import { VoronoiEarthlike } from './earthlike-voronoi.js';
import { commonRequestMapData } from '/base-standard/maps/map-utilities.js';
import { generateMapFeatures, GenerationContext, GenerationPhases } from '/base-standard/scripts/common-generation.js';
import { generateResources } from '/base-standard/maps/resource-generator.js';
import { generateSnow } from '/base-standard/maps/snow-generator.js';
import { finalizeEarthlikeFeatures } from './earthlike-features.js';
import { assignEarthlikeHomelands } from './earthlike-starts.js';
import { assignStartPositionsFromHexMap } from '/base-standard/maps/assign-starting-plots.js';
import { generateDiscoveries } from '/base-standard/maps/discovery-generator.js';
import { g_PolarWaterRows } from '/base-standard/maps/map-globals.js';
import { assignAdvancedStartRegions } from '/base-standard/maps/assign-advanced-start-region.js';
import { g_HillTerrain, g_OceanTerrain } from '/base-standard/maps/map-globals.js';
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
  const context = new GenerationContext();
  context.phases &= ~(GenerationPhases.Resources | GenerationPhases.Snow);
  await generateMapFeatures(map.getHexTiles(), context);
  const coastalMountains = coastalMountainPlots(width, height,
    (x, y) => GameplayMap.isMountain(x, y),
    (x, y) => GameplayMap.isWater(x, y) && !GameplayMap.isNavigableRiver(x, y));
  for (const plot of coastalMountains) TerrainBuilder.setTerrainType(plot % width, Math.floor(plot / width), g_HillTerrain);
  finalizeEarthlikeFeatures(width, height);
  generateSnow(width, height);
  generateResources(width, height);
  for (const plot of map.earthlikeTopology.oceanSeparators) {
    if (GameplayMap.getTerrainType(plot % width, Math.floor(plot / width)) !== g_OceanTerrain) {
      throw new Error(`Earthlike: native finalization removed the deep-ocean separator at ${plot}.`);
    }
  }
  if (coastalMountains.length) FertilityBuilder.recalculate();
  map.createMajorPlayerAreas(tile => StartPositioner.getPlotFertilityForCoord(tile.coord.x, tile.coord.y));
  const starts = assignEarthlikeHomelands(width, height, assignStartPositionsFromHexMap(map.getHexTiles()));
  generateDiscoveries(width, height, starts, g_PolarWaterRows);
  FertilityBuilder.recalculate();
  assignAdvancedStartRegions();
}

engine.on('RequestMapInitData', commonRequestMapData(VoronoiEarthlike));
engine.on('GenerateMap', generateEarthlike);
