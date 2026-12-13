import { readFile } from 'node:fs/promises';
import { geographicToEarthPlot, earthPlotToGeographic } from './anthroprocenia/ui/geography/anthroprocenia-earth-projection.js';
import { GetMap } from './anthroprocenia/maps/colossal-earth/anthro-colossal-earth-data.js';
import { gameplayRegionNames } from './anthroprocenia/maps/colossal-earth/anthro-colossal-earth-source.js';
import { editorMap } from './anthroprocenia/maps/colossal-earth/anthro-colossal-earth-editor-map.js';
const raster = GetMap();
const pts = { NAVAJO: [-109.53, 36.15], LAKHOTA: [-103.46, 43.88], AZTEC: [-99.13, 19.43], PURUPECHA: [-101.61, 19.51], MISSISSIPPIAN: [-90.06, 38.66],
  chaco: [-107.96, 36.06], arroyoCuervo: [-107.1, 35.6], fourCorners: [-109.05, 37.0], mesaVerde: [-108.49, 37.18], santaFe: [-105.94, 35.69], taos: [-105.57, 36.41],
  chiricahua: [-109.3, 31.9], gila: [-108.5, 32.9], ojoCaliente: [-107.6, 33.57], sanCarlos: [-110.45, 33.35], whiteriver: [-109.96, 33.83], mescalero: [-105.77, 33.16], janos: [-108.19, 30.89], tucson: [-110.97, 32.22], elpaso: [-106.49, 31.76] };
for (const [k, [lon, lat]] of Object.entries(pts)) { const p = geographicToEarthPlot(lon, lat); console.log(k.padEnd(14), p.x, p.y, raster[p.x][p.y][0], '| editor:', editorMap.tiles[p.y * 128 + p.x].terrain, editorMap.tiles[p.y * 128 + p.x].feature, '| region', gameplayRegionNames[p.y * 128 + p.x]); }
const code = t => /OCEAN/.test(t) ? '~~' : /COAST/.test(t) ? '~.' : /NAVIGABLE/.test(t) ? 'RR' : /MOUNTAIN/.test(t) ? 'MM' : (/DESERT/.test(t) ? 'd' : /PLAINS/.test(t) ? 'p' : /GRASS/.test(t) ? 'g' : /TUNDRA/.test(t) ? 't' : /SNOW/.test(t) ? 's' : '?') + (/HILL/.test(t) ? 'h' : ' ');
for (const [label, get] of [['generated', (x, y) => raster[x][y][0]], ['editor', (x, y) => editorMap.tiles[y * 128 + x].terrain]]) {
  console.log(label); let header = '    '; for (let x = 16; x <= 34; x++) header += String(x).padStart(3); console.log(header);
  for (let y = 112; y >= 96; y--) { let line = String(y).padStart(3) + ' '; for (let x = 16; x <= 34; x++) line += ' ' + code(get(x, y)); console.log(line); }
}
const starts = editorMap.starts.filter(s => /NAVAJO|LAKHOTA|AZTEC|MEXICO|PURUPECHA|MISSISSIPPIAN|NAHUATL|AMERICA|SHAWNEE/.test(s.civilization) && s.alternate === 0);
console.log(JSON.stringify(starts));
console.log('editor starts total', editorMap.starts.length, 'civs', new Set(editorMap.starts.map(s => s.civilization)).size);
const sql = await readFile('./anthroprocenia/maps/colossal-earth/anthro-colossal-earth-coordinates.sql', 'utf8');
const sqlStarts = [...sql.matchAll(/\('(CIVILIZATION_[^']+)',(\d+),(\d+),([01])\)/g)].map(([, c, x, y, a]) => ({ civilization: c, x: +x, y: +y, alternate: +a }));
console.log('sql starts', sqlStarts.length, 'civs', new Set(sqlStarts.map(s => s.civilization)).size);
const key = s => `${s.civilization}:${s.x}:${s.y}:${s.alternate}`;
const a = new Set(editorMap.starts.map(key)), b = new Set(sqlStarts.map(key));
console.log('only editor', [...a].filter(k => !b.has(k)).length, 'only sql', [...b].filter(k => !a.has(k)).length);
console.log('order same?', JSON.stringify(editorMap.starts) === JSON.stringify(sqlStarts));
console.log(JSON.stringify(sqlStarts.filter(s => /NAVAJO/.test(s.civilization))));
console.log(JSON.stringify(editorMap.starts.filter(s => /NAVAJO/.test(s.civilization))));
console.log('last sql civs', [...new Set(sqlStarts.map(s => s.civilization))].slice(-6), 'last editor civs', [...new Set(editorMap.starts.map(s => s.civilization))].slice(-6));
