export function ensureEarthlikeFeatures(width, height, features, terrainRows, biomeRows, api) {
  const present = new Map();
  for (let plot = 0; plot < width * height; plot++) {
    const feature = api.feature(plot);
    present.set(feature, (present.get(feature) || 0) + 1);
  }
  const reserved = new Set();
  const ordinary = features.filter(row => !api.isWonder(row.FeatureType) && row.FeatureType !== 'FEATURE_NONE');
  for (const row of ordinary) {
    if (present.has(row.$index)) continue;
    const terrains = terrainRows.filter(value => value.FeatureType === row.FeatureType).map(value => value.TerrainType);
    const biomes = biomeRows.filter(value => value.FeatureType === row.FeatureType).map(value => value.BiomeType);
    let placed = false;
    for (const adapt of [false, true]) {
      for (let plot = 0; plot < width * height && !placed; plot++) {
        const previousFeature = api.feature(plot);
        const replaceable = adapt && present.get(previousFeature) > 1 &&
          ordinary.some(feature => feature.$index === previousFeature);
        if (reserved.has(plot) || previousFeature !== api.noFeature && !replaceable ||
            api.wonder(plot) || api.resource(plot)) continue;
        const latitude = Math.abs(api.latitude(plot));
        if (latitude < row.MinLatitude || latitude > row.MaxLatitude ||
            row.PlacementClass === 'ICE' && latitude < 65) continue;
        if (row.PlacementClass === 'IN_LAKE' && !api.lake(plot)) continue;
        if (row.PlacementClass === 'VOLCANO' && !api.mountain(plot)) continue;
        if (row.PlacementClass === 'COASTAL' && !api.coastal(plot) ||
            row.PlacementClass === 'NEARRIVER' && !api.nearRiver(plot) ||
            row.PlacementClass === 'RIVERMOUTH' && !api.river(plot)) continue;
        if (row.NoLake && api.lake(plot)) continue;
        if (terrains.length && !terrains.includes(api.terrain(plot)) &&
            (!adapt || api.water(plot) || api.mountain(plot) || !terrains.includes('TERRAIN_FLAT'))) continue;
        const previousTerrain = api.terrain(plot), previousBiome = api.biome(plot);
        if (adapt) {
          if (previousFeature !== api.noFeature) api.setFeature(plot, api.noFeature);
          if (terrains.length && !terrains.includes(previousTerrain)) api.setTerrain(plot, 'TERRAIN_FLAT');
          if (biomes.length && !biomes.includes(previousBiome)) api.setBiome(plot, biomes[0]);
        }
        if (api.canHave(plot, row.$index)) {
          api.setFeature(plot, row.$index);
          if (api.feature(plot) !== row.$index) throw new Error(`Earthlike: native feature grant failed for ${row.FeatureType}.`);
          present.set(row.$index, 1);
          present.set(previousFeature, present.get(previousFeature) - 1);
          reserved.add(plot); placed = true;
        } else if (adapt) {
          api.setTerrain(plot, previousTerrain); api.setBiome(plot, previousBiome);
          if (previousFeature !== api.noFeature) api.setFeature(plot, previousFeature);
        }
      }
      if (placed) break;
    }
    if (!placed) throw new Error(`Earthlike: no legal habitat for required feature ${row.FeatureType}.`);
  }
  return reserved.size;
}

export function finalizeEarthlikeFeatures(width, height) {
  const location = plot => [plot % width, Math.floor(plot / width)];
  const wonders = new Set([...GameInfo.Feature_NaturalWonders].map(row => row.FeatureType));
  const definition = (table, value) => {
    const row = table.lookup(value);
    if (!row) throw new Error(`Earthlike: missing native definition ${value}.`);
    return row.$index;
  };
  const added = ensureEarthlikeFeatures(width, height, [...GameInfo.Features],
    [...GameInfo.Feature_ValidTerrains], [...GameInfo.Feature_ValidBiomes], {
      noFeature: FeatureTypes.NO_FEATURE,
      feature: plot => GameplayMap.getFeatureType(...location(plot)),
      isWonder: type => wonders.has(type),
      wonder: plot => GameplayMap.isNaturalWonder(...location(plot)),
      resource: plot => GameplayMap.getResourceType(...location(plot)) !== ResourceTypes.NO_RESOURCE,
      lake: plot => GameplayMap.isLake(...location(plot)),
      latitude: plot => GameplayMap.getPlotLatitude(...location(plot)),
      mountain: plot => GameplayMap.isMountain(...location(plot)),
      water: plot => GameplayMap.isWater(...location(plot)),
      coastal: plot => GameplayMap.isCoastalLand(...location(plot)),
      nearRiver: plot => GameplayMap.isAdjacentToRivers(...location(plot), 2),
      river: plot => GameplayMap.isRiver(...location(plot)) || GameplayMap.isNavigableRiver(...location(plot)) ||
        GameplayMap.isAdjacentToRivers(...location(plot), 1),
      terrain: plot => GameInfo.Terrains.lookup(GameplayMap.getTerrainType(...location(plot))).TerrainType,
      biome: plot => GameInfo.Biomes.lookup(GameplayMap.getBiomeType(...location(plot))).BiomeType,
      setTerrain: (plot, value) => TerrainBuilder.setTerrainType(...location(plot), definition(GameInfo.Terrains, value)),
      setBiome: (plot, value) => TerrainBuilder.setBiomeType(...location(plot), definition(GameInfo.Biomes, value)),
      canHave: (plot, feature) => TerrainBuilder.canHaveFeature(...location(plot), feature),
      setFeature: (plot, feature) => TerrainBuilder.setFeatureType(...location(plot),
        { Feature: feature, Direction: -1, Elevation: 0 }),
    });
  if (added) console.log(`Earthlike: added ${added} missing ordinary feature habitats.`);
}
