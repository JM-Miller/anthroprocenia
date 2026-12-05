import { VoronoiContinents } from '/base-standard/scripts/voronoi_maps/continents.js';
import { RandomImpl } from '/base-standard/scripts/random-pcg-32.js';
import { TerrainType, BiomeType, FeatureType, isLand } from '/base-standard/scripts/voronoi-types.js';
import { createEarthlikeLayout, sculptEarthlike, repairEarthlikeLakes } from './earthlike-geometry.js';
import { coastalMountainPlots } from './coastal-mountain-buffer.js';

export class VoronoiEarthlike extends VoronoiContinents {
  static getName() { return 'Earthlike'; }

  simulate() {
    super.simulate();
    const hex = this.getHexTiles(), { width, height } = hex.getDims();
    const tiles = hex.getTiles().flat();
    const layout = createEarthlikeLayout(width, height,
      RandomImpl.getRandomNumber(2147483647, 'Earthlike continental geometry'), Configuration.getMapValue('SeaLevel'));
    const result = sculptEarthlike(layout, tiles, (x, y) => this.getRegionCellForHex(x, y), {
      coast: TerrainType.Coast, ocean: TerrainType.Ocean, flat: TerrainType.Flat, isLand,
    });
    this.earthlikeTopology = result;
    tiles.forEach((tile, plot) => {
      tile.terrainType = result.terrain[plot];
      tile.playerLandmassId = result.owners[plot];
      tile.earthlikeSubgroupId = result.subgroups[plot];
      tile.majorPlayerRegionId = -1;
      tile.visited = 0;
      if (!isLand(tile.terrainType)) {
        tile.biomeType = BiomeType.Ocean;
        tile.featureType = FeatureType.None;
      } else if (tile.biomeType === BiomeType.Ocean) {
        tile.biomeType = BiomeType.Unknown;
        tile.featureType = FeatureType.None;
      }
    });
    const bufferMountains = () => {
      for (const plot of coastalMountainPlots(width, height,
        (x, y) => tiles[y * width + x].terrainType === TerrainType.Mountainous,
        (x, y) => tiles[y * width + x].terrainType === TerrainType.Coast ||
          tiles[y * width + x].terrainType === TerrainType.Ocean)) {
        tiles[plot].terrainType = TerrainType.Rough;
      }
    };
    bufferMountains();
    // Preserve native lake generation, but give its enclosed water a shallow
    // ocean outlet before common-generation writes terrain/resources/wonders.
    const generateLakes = hex.GenerateLakes.bind(hex);
    hex.GenerateLakes = () => {
      generateLakes();
      const { terrain, retained, rejected } = repairEarthlikeLakes(tiles.map(tile => tile.terrainType), result, {
        coast: TerrainType.Coast, ocean: TerrainType.Ocean, isLand,
      });
      console.log(`Earthlike: retained ${retained} native lakes; omitted ${rejected} that severed a mainland.`);
      tiles.forEach((tile, plot) => {
        tile.terrainType = terrain[plot];
        if (!isLand(terrain[plot])) {
          tile.biomeType = BiomeType.Ocean;
          tile.featureType = FeatureType.None;
          tile.majorPlayerRegionId = -1;
        }
      });
      bufferMountains();
    };
  }
}
