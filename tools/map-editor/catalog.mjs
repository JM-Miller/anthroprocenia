import { readdir, readFile } from 'node:fs/promises';
import { join } from 'node:path';
import { directions, terrains, projectGeography } from './project.mjs';
import { geographyFields, GIANT_EARTH_ATLAS } from '../../anthroprocenia/maps/colossal-earth/anthro-colossal-earth-geography.js';

async function children(path) {
  try { return await readdir(path, { withFileTypes: true }); }
  catch (error) { if (error.code === 'ENOENT') return []; throw error; }
}

async function dataFiles(path) {
  const result = [];
  for (const entry of await children(path)) {
    const file = join(path, entry.name);
    if (entry.isDirectory()) result.push(...await dataFiles(file));
    else if (/\.(xml|sql)$/i.test(entry.name)) result.push(file);
  }
  return result;
}

export async function loadCatalog(gameDirectory, modDirectory, base) {
  const groups = Object.fromEntries(['biome', 'feature', 'resource', 'effect', 'continent', 'civilization', 'wonder']
    .map(key => [key, new Set()]));
  const modules = join(gameDirectory, 'Base', 'modules');
  const roots = (await children(modules)).filter(entry => entry.isDirectory()).map(entry => join(modules, entry.name, 'data'));
  if (!roots.length) throw new Error('Civilization VII data not found. Set ANTHRO_CIV7_PATH to its installation folder.');
  const dlc = join(gameDirectory, 'DLC');
  for (const entry of await children(dlc)) {
    if (entry.isDirectory()) roots.push(join(dlc, entry.name, 'modules', 'data'));
  }
  roots.push(join(modDirectory, 'data'), join(modDirectory, 'config'));
  for (const root of roots) for (const file of await dataFiles(root)) {
    const text = (await readFile(file, 'utf8')).replace(/<!--[\s\S]*?-->/g, '').replace(/--[^\n]*/g, '');
    const kinds = { BIOME: 'biome', FEATURE: 'feature', RESOURCE: 'resource', PLOTEFFECT: 'effect',
      CONTINENT: 'continent', CIVILIZATION: 'civilization' };
    for (const match of text.matchAll(/<(?:Row|InsertOrIgnore)\b([^>]+)>/g)) {
      const type = /\bType="([A-Z0-9_]+)"/.exec(match[1])?.[1];
      const kind = /\bKind="KIND_([A-Z_]+)"/.exec(match[1])?.[1];
      if (type && kinds[kind]) groups[kinds[kind]].add(type);
    }
    for (const match of text.matchAll(/'(BIOME_[A-Z0-9_]+|FEATURE_[A-Z0-9_]+|RESOURCE_[A-Z0-9_]+|PLOTEFFECT_[A-Z0-9_]+|CONTINENT_[A-Z0-9_]+|CIVILIZATION_[A-Z0-9_]+)'\s*,\s*'KIND_([A-Z_]+)'/g)) {
      if (kinds[match[2]]) groups[kinds[match[2]]].add(match[1]);
    }
    for (const section of text.matchAll(/<Feature_NaturalWonders>([\s\S]*?)<\/Feature_NaturalWonders>/g)) {
      for (const match of section[1].matchAll(/\bFeatureType="(FEATURE_[A-Z0-9_]+)"/g)) groups.wonder.add(match[1]);
    }
    for (const section of text.matchAll(/<PlotEffects>([\s\S]*?)<\/PlotEffects>/g)) {
      for (const match of section[1].matchAll(/\bPlotEffectType="(PLOTEFFECT_[A-Z0-9_]+)"/g)) groups.effect.add(match[1]);
    }
  }
  for (const tile of base.tiles) {
    groups.biome.add(tile.biome);
    if (tile.feature) groups.feature.add(tile.feature);
    if (tile.continent) groups.continent.add(tile.continent);
    for (const effect of tile.effects) groups.effect.add(effect);
  }
  for (const row of base.starts) groups.civilization.add(row.civilization);
  for (const row of base.wonders) { groups.wonder.add(row.feature); groups.feature.add(row.feature); }
  if (groups.feature.size < 10 || groups.resource.size < 10) throw new Error('The native terrain/resource catalogue is incomplete.');
  const geography = projectGeography(base);
  const names = Object.fromEntries(Object.keys(geographyFields).map(field => [field,
    [...new Set(Object.values(geography[field]))].sort()]));
  names.regionName = [...new Set([...names.regionName, ...Object.keys(GIANT_EARTH_ATLAS)])].sort();
  names.subregionName = [...new Set([...names.subregionName, ...Object.values(GIANT_EARTH_ATLAS).flat().map(([name]) => name)])].sort();
  return { terrain: terrains, ...Object.fromEntries(Object.entries(groups).map(([key, values]) => [key, [...values].sort()])), ...names, directions };
}
