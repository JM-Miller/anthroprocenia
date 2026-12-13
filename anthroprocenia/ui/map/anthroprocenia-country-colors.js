// Country RGB values from Victoria 3's common/country_definitions; white/black are authored jerseys.
const COUNTRY_RGB = {
  AFG: [92, 148, 152], APC: [198, 158, 109], ASH: [97, 98, 195],
  ATB: [88, 105, 137], BEL: [235, 200, 127], BRZ: [39, 156, 84],
  BUG: [21, 21, 227], BUL: [116, 107, 140], BYZ: [147, 82, 173],
  CAM: [127, 180, 60], CHE: [105, 145, 40], CHI: [252, 185, 61],
  DAI: [136, 117, 90], DOM: [93, 194, 122], EGY: [255, 205, 155],
  ETH: [56, 120, 191], FRA: [20, 50, 210], GAO: [62, 175, 151],
  GBR: [230, 69, 78], GCO: [255, 244, 100], GER: [147, 130, 110],
  GRE: [122, 180, 210], GUA: [115, 194, 251], HAI: [139, 179, 207],
  HAW: [48, 169, 96], HUN: [152, 85, 92], ICL: [62, 129, 155],
  IDN: [0, 128, 128], IND: [128, 170, 63], IRE: [112, 150, 105],
  IRQ: [122, 132, 110], IRO: [87, 182, 80], JAP: [194, 53, 60],
  JAV: [164, 217, 127], KAZ: [110, 150, 190], KHI: [188, 123, 103],
  KOR: [157, 144, 97], LKT: [198, 114, 168], LOM: [146, 108, 146],
  MAD: [117, 150, 120], MAL: [75, 179, 27], MAY: [98, 88, 142],
  MEX: [56, 143, 53], MGL: [255, 224, 124], MOR: [224, 146, 113],
  MUG: [33, 96, 48], NAH: [0, 133, 22], NEP: [137, 183, 124],
  NET: [204, 95, 41], NNV: [205, 214, 216], NVJ: [126, 180, 154],
  ORG: [138, 80, 126], ORN: [55, 120, 25], PAP: [211, 220, 178],
  PER: [60, 150, 230], PEU: [124, 140, 162], POR: [28, 82, 148],
  PRU: [0, 49, 83], PUE: [162, 128, 8], RUS: [47, 91, 18],
  SCA: [62, 122, 189], SCO: [199, 175, 12], SER: [166, 72, 57],
  SHA: [189, 113, 42], SIA: [88, 137, 172], SPA: [212, 136, 6],
  SWE: [87, 130, 199], TAR: [31, 218, 229], TNG: [69, 38, 162],
  TUA: [66, 98, 114], TUN: [131, 101, 85], TUR: [170, 206, 162],
  TUS: [84, 96, 136], USA: [66, 94, 193], VEN: [180, 12, 1],
  ZIM: [0, 173, 112],
  WHITE: [245, 242, 229], BLACK: [25, 29, 39],
};

// Strategy-map-inspired jerseys; the alternatives are not exact ports for each civilization.
const ALTERNATE_FAMILIES = {
  roman: ['BYZ', 'VEN', 'GBR', 'SPA', 'WHITE', 'PRU'],
  british: ['GBR', 'WHITE', 'VEN', 'PRU', 'SPA', 'POR'],
  prussian: ['PRU', 'SPA', 'GER', 'SWE', 'WHITE', 'BLACK'],
  nahua: ['NAH', 'MEX', 'RUS', 'SPA', 'PAP', 'PRU'],
  blue: ['FRA', 'PRU', 'SWE', 'ICL', 'WHITE', 'POR'],
  green: ['NAH', 'RUS', 'IND', 'SCA', 'WHITE', 'PAP'],
  red: ['GBR', 'VEN', 'BYZ', 'PRU', 'WHITE', 'SPA'],
  gold: ['CHI', 'SPA', 'GER', 'PAP', 'NAH', 'VEN'],
  purple: ['BYZ', 'ORG', 'VEN', 'FRA', 'WHITE', 'SPA'],
  neutral: ['GER', 'WHITE', 'BLACK', 'PAP', 'PRU', 'VEN'],
};

// Earlier cultures without their own tag use a related historical/geographical realm.
const CIVILIZATION_COUNTRY = {
  ABBASID: 'IRQ', AFGHANISTAN: 'AFG', AKSUM: 'ETH', ALGONQUIN: 'ORN',
  ALMOHADS: 'MOR', AMERICA: 'USA', APACHE: 'APC', ASHANTI: 'ASH',
  ASSYRIA: 'IRQ', ATHABASKANS: 'ATB', AYUTTHAYA: 'SIA', AZTEC: 'NAH',
  BABYLON: 'IRQ', BELGAE: 'BEL', BELGIUM: 'BEL', BERBER: 'TUA',
  BRAZIL: 'BRZ', BRITONS: 'GBR', BUGANDA: 'BUG', BULGARIA: 'BUL',
  BYZANTIUM: 'BYZ', CALEDONIA: 'SCO', CARALANS: 'PEU', CARTHAGE: 'TUN',
  CHOLA: 'IND', DAI_VIET: 'DAI', DOMINICAN: 'DOM', DUTCH: 'NET',
  EGYPT: 'EGY', ENGLAND: 'GBR', FLORENCE: 'TUS', FRANKS: 'FRA',
  FRENCH_EMPIRE: 'FRA', GAELS: 'IRE', GAUL: 'FRA', GORYEO: 'KOR',
  GRAN_COLOMBIA: 'GCO', GREAT_BRITAIN: 'GBR', GREECE: 'GRE', GUATEMALA: 'GUA',
  HAIDA: 'NNV', HAITI: 'HAI', HAN: 'CHI', HAWAII: 'HAW', HEIAN: 'JAP',
  HUNGARY: 'HUN', IBERIA: 'SPA', ICELAND: 'ICL', INCA: 'PEU',
  INDONESIA: 'IDN', INNU: 'ORN', INUIT: 'NNV', IRELAND: 'IRE',
  IRELAND_MODERN: 'IRE', JAVANESE: 'JAV', JOSEON: 'KOR', KAZAKH: 'KAZ',
  KHMER: 'CAM', KHWARAZMIANS: 'KHI', LAKHOTA: 'LKT', LOMBARDS: 'LOM',
  MADAGASCAR: 'MAD', MAJAPAHIT: 'JAV', MAURYA: 'IND', MAYA: 'MAY',
  MEIJI: 'JAP', MEXICO: 'MEX', MING: 'CHI', MISSISSIPPIAN: 'CHE',
  MOHAWK: 'IRO', MONGOLIA: 'MGL', MUGHAL: 'MUG', NAHUATL: 'NAH',
  NAVAJO: 'NVJ', NEPAL: 'NEP', NORDIC: 'SCA', NORMAN: 'FRA',
  ORINOCO: 'GCO', OSHARA: 'PUE', OTTOMANS: 'TUR', PAPAL_STATES: 'PAP',
  PERSIA: 'PER', PICTISH: 'SCO', PIRATE_REPUBLIC: 'ORG', PORTUGAL: 'POR',
  PRUSSIA: 'PRU', PUEBLO: 'PUE', PURUPECHA: 'TAR', QAJAR: 'PER',
  QING: 'CHI', ROME: 'BYZ', RUS: 'RUS', RUSSIA: 'RUS', SCOTLAND: 'SCO',
  SCYTHIA: 'KAZ', SELJUK: 'TUR', SENGOKU: 'JAP', SERBIA: 'SER',
  SHAWNEE: 'SHA', SIAM: 'SIA', SILLA: 'KOR', SLAVIC: 'RUS',
  SONGHAI: 'GAO', SPAIN: 'SPA', SUEBI: 'GER', SWEDEN: 'SWE',
  TAHITI: 'TNG', TAINO: 'HAI', THRACE: 'BUL', TIMURIDS: 'MUG',
  TONGA: 'TNG', TYRE: 'BYZ', VATICAN: 'PAP', VENICE: 'VEN',
  WAFDIST_EGYPT: 'EGY', WAGADU: 'MAL', XIONGNU: 'MGL', ZIMBABWE: 'ZIM',
};

const countryKey = type => typeof type === 'string' ? type.replace(/^CIVILIZATION_/, '').replace(/^ANTHRO_/, '') : null;

const linearRgb = rgb => rgb.map(value => {
  const channel = value / 255;
  return channel <= 0.04045 ? channel / 12.92 : ((channel + 0.055) / 1.055) ** 2.4;
});
function colorLab(rgb) {
  const [r, g, b] = linearRgb(rgb);
  const f = value => value > 216 / 24389 ? Math.cbrt(value) : value * 24389 / 27 / 116 + 16 / 116;
  const x = f((0.4124564 * r + 0.3575761 * g + 0.1804375 * b) / 0.95047);
  const y = f(0.2126729 * r + 0.7151522 * g + 0.072175 * b);
  const z = f((0.0193339 * r + 0.119192 * g + 0.9503041 * b) / 1.08883);
  return [116 * y - 16, 500 * (x - y), 200 * (y - z)];
}
const countryPalettes = new Map();
function countryPalette(tag) {
  if (countryPalettes.has(tag)) return countryPalettes.get(tag);
  const primary = COUNTRY_RGB[tag], [r, g, b] = primary;
  const family = tag === 'BYZ' ? 'roman' : tag === 'GBR' ? 'british' :
    tag === 'PRU' ? 'prussian' : tag === 'NAH' ? 'nahua' :
    Math.max(r, g, b) - Math.min(r, g, b) < 40 ? 'neutral' :
    r > g * 1.15 && b > g * 1.15 ? 'purple' : r > b * 1.2 && g > b * 1.2 ? 'gold' :
    g > r && g > b ? 'green' : b > r && b > g ? 'blue' : 'red';
  const palette = [primary], labs = [colorLab(primary)];
  const candidates = [...ALTERNATE_FAMILIES[family], ...ALTERNATE_FAMILIES.neutral,
    ...ALTERNATE_FAMILIES.roman, ...ALTERNATE_FAMILIES.green, ...ALTERNATE_FAMILIES.blue];
  for (const candidate of candidates) {
    const color = COUNTRY_RGB[candidate], lab = colorLab(color);
    if (labs.some(other => Math.hypot(...lab.map((value, index) => value - other[index])) < 20)) continue;
    palette.push(color); labs.push(lab);
    if (palette.length === 6) break;
  }
  if (palette.length !== 6) throw new Error(`Country colors: insufficient distinct jerseys for ${tag}.`);
  countryPalettes.set(tag, palette);
  return palette;
}

export function civilizationColorIndex(owner, type, identities) {
  const key = countryKey(type);
  if (!key) return 0;
  let earlier = 0;
  for (const [other, identity] of identities)
    if (other < owner && countryKey(identity?.[5]) === key) earlier++;
  return earlier % 6;
}

export function civilizationColors(type, variant = 0) {
  if (typeof type !== 'string') return null;
  if (!Number.isInteger(variant) || variant < 0 || variant > 5)
    throw new Error('Country colors: expected one of six civilization jerseys.');
  const key = countryKey(type);
  const tag = CIVILIZATION_COUNTRY[key];
  if (!tag) return null;
  const primary = [...countryPalette(tag)[variant]];
  const luminance = linearRgb(primary).reduce((sum, value, index) => sum + value * [0.2126, 0.7152, 0.0722][index], 0);
  const secondary = luminance < 0.179 ? [255, 255, 255] : [0, 0, 0];
  return { primary, secondary };
}

export function packCountryColor(rgb) {
  return (rgb[0] | rgb[1] << 8 | rgb[2] << 16 | 255 << 24) >>> 0;
}
