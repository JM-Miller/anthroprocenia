import { readFile } from 'node:fs/promises';
import { createHash } from 'node:crypto';
import { join, resolve } from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';
import { GetMap } from '../../anthroprocenia/maps/colossal-earth/anthro-colossal-earth-data.js';
import { sourceTiles, gameplayRegionNames } from '../../anthroprocenia/maps/colossal-earth/anthro-colossal-earth-source.js';
import { reconcileEarthRegions, reconcileEarthStarts } from '../../anthroprocenia/maps/colossal-earth/anthro-colossal-earth-geography.js';
import { homelandLandforms } from '../colossal-earth-layout.mjs';
import { createProject, parseProjectModule, validateProject } from './project.mjs';
import { loadCatalog } from './catalog.mjs';
import { gameRunning, saveProject } from './server.mjs';

export function reconcileProjectStarts(project) {
  const { width, height, tiles } = project;
  const geography = reconcileEarthRegions(GetMap(), gameplayRegionNames, sourceTiles,
    (x, y) => !/COAST|OCEAN/.test(tiles[y * width + x].terrain));
  return { ...project, starts: reconcileEarthStarts(project.starts, tiles, width, height, geography.names, homelandLandforms) };
}

async function main() {
  const directory = fileURLToPath(new URL('.', import.meta.url));
  const sourceDirectory = resolve(directory, '..', '..', 'anthroprocenia');
  const mapRelative = join('maps', 'colossal-earth', 'anthro-colossal-earth-editor-map.js');
  const previous = await readFile(join(sourceDirectory, mapRelative), 'utf8');
  const project = parseProjectModule(previous);
  if (!project) throw new Error('Save an edited Colossal Earth project before reconciling its starts.');
  const corrected = reconcileProjectStarts(project);
  const moved = corrected.starts.filter(row => row.alternate === 0).filter(row => {
    const original = project.starts.find(old => old.civilization === row.civilization && old.alternate === 0);
    return row.x !== original.x || row.y !== original.y;
  });
  console.log(`Starts: ${project.starts.length} -> ${corrected.starts.length}; relocated primaries: ${moved.length}.`);
  for (const row of moved) console.log(`${row.civilization}: ${row.x},${row.y}`);
  if (JSON.stringify(project.starts) === JSON.stringify(corrected.starts)) {
    console.log('Starts already match the edited shoreline.');
    return;
  }
  if (!process.argv.includes('--apply')) {
    console.log('Dry run only. Close Civ VII, install current source, then add --apply to back up and save.');
    return;
  }
  if (!process.env.LOCALAPPDATA) throw new Error('LOCALAPPDATA is required to locate the installed mod.');
  const baseProject = createProject(await readFile(join(sourceDirectory, 'maps', 'colossal-earth',
    'anthro-colossal-earth-coordinates.sql'), 'utf8'));
  const gameDirectory = process.env.ANTHRO_CIV7_PATH ||
    "C:\\Program Files (x86)\\Steam\\steamapps\\common\\Sid Meier's Civilization VII";
  const catalog = await loadCatalog(gameDirectory, sourceDirectory, baseProject);
  validateProject(corrected, catalog);
  const result = await saveProject({ project: corrected,
    revision: createHash('sha256').update(previous).digest('hex') }, {
    sourceDirectory, catalog, baseProject, isGameRunning: gameRunning,
    installedDirectory: join(process.env.LOCALAPPDATA, 'Firaxis Games', "Sid Meier's Civilization VII", 'Mods', 'anthroprocenia'),
    backupDirectory: join(directory, 'backups'),
  });
  console.log(`${result.message}\nBackup: ${result.backup}`);
}

if (process.argv[1] && import.meta.url === pathToFileURL(resolve(process.argv[1])).href) {
  main().catch(error => { console.error(error.message); process.exitCode = 1; });
}
