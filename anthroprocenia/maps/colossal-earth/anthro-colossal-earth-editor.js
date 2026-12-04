function nativeIndex(table, type) {
  const row = table.lookup(type);
  if (!row) throw new Error(`[ANTHROPROCENIA EDITOR] Missing active-game definition ${type}. Check the selected Age and enabled DLC.`);
  return row.$index;
}

export function orderEditorRivers(rivers, width) {
  const byPlot = new Map(rivers.map(row => [row.y * width + row.x, row]));
  const incoming = new Map([...byPlot.keys()].map(plot => [plot, 0]));
  for (const row of rivers) {
    const target = row.toY * width + row.toX;
    if (incoming.has(target)) incoming.set(target, incoming.get(target) + 1);
  }
  const queue = [...incoming].filter(([, count]) => count === 0).map(([plot]) => plot), ordered = [];
  for (let cursor = 0; cursor < queue.length; cursor++) {
    const row = byPlot.get(queue[cursor]);
    ordered.push(row);
    const target = row.toY * width + row.toX;
    if (incoming.has(target)) {
      incoming.set(target, incoming.get(target) - 1);
      if (incoming.get(target) === 0) queue.push(target);
    }
  }
  if (ordered.length !== rivers.length) throw new Error('[ANTHROPROCENIA EDITOR] Duplicate or cyclic river channels.');
  return ordered.reverse();
}

export function earthEditorHooks(project, defaultWonders = [], geography = null) {
  if (!project) return {};
  const width = project.width, each = callback => project.tiles.forEach((tile, plot) =>
    callback(tile, plot % width, Math.floor(plot / width), plot));
  const authored = (tile, field) => tile.authored.includes(field);
  const biome = (x, y) => {
    const tile = project.tiles[y * width + x];
    if (authored(tile, 'biome')) return nativeIndex(GameInfo.Biomes, tile.biome);
    if (authored(tile, 'feature') && tile.feature !== null) {
      const allowed = [...GameInfo.Feature_ValidBiomes].filter(row => row.FeatureType === tile.feature);
      if (allowed.length === 1) return nativeIndex(GameInfo.Biomes, allowed[0].BiomeType);
    }
    return undefined;
  };
  const wonderRows = project.wonders.map(row => ({
    FeatureType: row.feature, X: row.x, Y: row.y, Direction: row.direction,
    Authored: row.direction !== -1 || !defaultWonders.some(([feature, x, y]) =>
      feature === row.feature && x === row.x && y === row.y),
  }));
  const sameWonders = wonderRows.length === defaultWonders.length && wonderRows.every(row => !row.Authored);
  return {
    project,
    startRows: project.starts.map(row => ({
      Civilization: row.civilization, X: row.x, Y: row.y, AlternateStart: row.alternate,
    })),
    wonderRows: sameWonders ? undefined : wonderRows,
    mapData(data) {
      each((tile, x, y, plot) => {
        data[x][y][0] = tile.terrain;
        if (geography) data[x][y][2] = /COAST|OCEAN/.test(tile.terrain) ? -1
          : authored(tile, 'continent') && tile.continent !== null ? tile.continent
            : geography.continents[plot] ?? -1;
      });
      return data;
    },
    riverPlan(plan) {
      return { ...plan, rivers: orderEditorRivers(project.rivers, width) };
    },
    elevations(values) {
      each((tile, _x, _y, plot) => {
        if (authored(tile, 'elevation') && tile.elevation !== null) values[plot] = tile.elevation;
      });
      return values;
    },
    biome,
    continents(values) {
      each((tile, _x, _y, plot) => {
        if (authored(tile, 'continent') && tile.continent !== null) values[plot] = tile.continent;
      });
      return values;
    },
    hasEffects(x, y) {
      return authored(project.tiles[y * width + x], 'effects');
    },
    hasTerrain(x, y) {
      return authored(project.tiles[y * width + x], 'terrain');
    },
    applyTerrain(convert) {
      each((tile, x, y) => {
        if (authored(tile, 'terrain')) {
          const value = convert([tile.terrain, tile.feature]);
          TerrainBuilder.setTerrainType(x, y, value.terrain);
          TerrainBuilder.setBiomeType(x, y, biome(x, y) ?? value.biome);
        } else if (authored(tile, 'biome')) {
          TerrainBuilder.setBiomeType(x, y, nativeIndex(GameInfo.Biomes, tile.biome));
        }
      });
    },
    applyEffects() {
      each((tile, _x, _y, plot) => {
        if (!authored(tile, 'effects')) return;
        for (const type of tile.effects) MapPlotEffects.addPlotEffect(plot, nativeIndex(GameInfo.PlotEffects, type));
      });
    },
    applyFeatures() {
      each((tile, x, y) => {
        if (!authored(tile, 'feature')) return;
        const params = { Feature: tile.feature === null ? FeatureTypes.NO_FEATURE : nativeIndex(GameInfo.Features, tile.feature),
          Direction: -1, Elevation: GameplayMap.getElevation(x, y) };
        // Clear generated vegetation before testing a replacement on the same plot.
        TerrainBuilder.setFeatureType(x, y, { ...params, Feature: FeatureTypes.NO_FEATURE });
        if (tile.feature !== null && !TerrainBuilder.canHaveFeatureParam(x, y, params)) {
          console.log(`[ANTHROPROCENIA WARNING] Native rules reject authored ${tile.feature} at ${x},${y}; ` +
            'omitting this decoration so Earth start placement can complete. Correct its terrain/biome in the editor.');
          return;
        }
        TerrainBuilder.setFeatureType(x, y, params);
      });
    },
    applyResources() {
      each((tile, x, y) => {
        if (!authored(tile, 'resource')) return;
        const type = tile.resource === null ? ResourceTypes.NO_RESOURCE : nativeIndex(GameInfo.Resources, tile.resource);
        ResourceBuilder.setResourceType(x, y, ResourceTypes.NO_RESOURCE);
        if (tile.resource !== null && !ResourceBuilder.canHaveResource(x, y, type)) {
          throw new Error(`[ANTHROPROCENIA EDITOR] Native rules reject ${tile.resource} at ${x},${y}. Correct its terrain/feature in the editor.`);
        }
        ResourceBuilder.setResourceType(x, y, type);
      });
    },
  };
}
