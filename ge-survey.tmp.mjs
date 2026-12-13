import { readFile } from 'node:fs/promises';
import { join } from 'node:path';
import vm from 'node:vm';
const modules = process.env.YNAMP_PATH || join(process.env.LOCALAPPDATA, 'Firaxis Games', "Sid Meier's Civilization VII", 'Mods', 'ynamp', 'modules');
const context = vm.createContext({ console: { log() {} } });
vm.runInContext((await readFile(join(modules, 'maps', 'giant-earth-map', 'giant-earth-data.js'), 'utf8')).replace(/^export /gm, ''), context);
const terrain = context.GetMap();
const code = t => /OCEAN/.test(t) ? '~~' : /COAST/.test(t) ? '~.' : /MOUNTAIN/.test(t) ? 'MM' : (/DESERT/.test(t) ? 'd' : /PLAINS/.test(t) ? 'p' : /GRASS/.test(t) ? 'g' : /TUNDRA/.test(t) ? 't' : /SNOW/.test(t) ? 's' : '?') + (/HILL/.test(t) ? 'h' : ' ');
let header = '    '; for (let x = 128; x <= 146; x++) header += String(x).padStart(4); console.log(header);
for (let y = 68; y >= 50; y--) { let line = String(y).padStart(3) + ' '; for (let x = 128; x <= 146; x++) { const t = terrain[x][y]; line += ' ' + code(t[0]) + (t[2] === 'CONTINENT_NORTH_AMERICA' ? ' ' : t[2] === 'CONTINENT_MESO_AMERICA' ? 'm' : '*'); } console.log(line); }
const city = await readFile(join(modules, 'maps', 'giant-earth-map', 'giant-earth-city.xml'), 'utf8');
for (const [row] of city.matchAll(/<Replace\b[^>]*\/>/g)) { const o = Object.fromEntries([...row.matchAll(/(\w+)="([^"]*)"/g)].map(([, k, v]) => [k, v])); if (o.MapName === 'GiantEarth' && +o.X >= 128 && +o.X <= 146 && +o.Y >= 50 && +o.Y <= 68) console.log(o.CityLocaleName, o.X, o.Y, o.Area ?? ''); }
console.log(JSON.stringify(terrain[137][62]), JSON.stringify(terrain[136][58]));
