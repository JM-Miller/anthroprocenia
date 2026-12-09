import { test } from 'node:test';
import assert from 'node:assert/strict';
import { existsSync } from 'node:fs';
import { readFile } from 'node:fs/promises';
import { spawnSync } from 'node:child_process';
import { fileURLToPath } from 'node:url';
import vm from 'node:vm';
import { loadModule } from './load.mjs';

const root = new URL('../', import.meta.url);
const content = JSON.parse(await readFile(new URL('tools/civilizations.json', root), 'utf8'));
for (const era of ['antiquity', 'exploration', 'modern']) {
  content.push(...JSON.parse(await readFile(new URL(`tools/civilizations-${era}-additions.json`, root), 'utf8')));
}
const { syncCivilizationUnitPortrait, civilizationBackgroundTexture } = await loadModule('anthroprocenia-civilization-art.js');
const { CIV_ICON_CHOICES } = await loadModule('anthroprocenia-civ-icons.js');
const { cultureOf, NAME_CULTURES, generatedGiven } = await loadModule('anthroprocenia-namegen.js');
const base = process.env.CIV7_BASE_PATH || String.raw`C:\Program Files (x86)\Steam\steamapps\common\Sid Meier's Civilization VII\Base`;

test('Orinoco and Taino identities select their own Age, names, culture, artwork and narration', async () => {
  const narration = JSON.parse(await readFile(new URL('anthroprocenia/audio/narration/index.json', root), 'utf8'));
  for (const [key, age, display] of [['ORINOCO', 'ANTIQUITY', 'Orinoco'], ['TAINO', 'EXPLORATION', 'Ta\u00edno']]) {
    const civ = content.find(civ => civ.key === key);
    assert.equal(civ.age, age);
    assert.equal(civ.name, display);
    assert.equal(cultureOf(`ANTHRO_${key}`), key.toLowerCase());
    const recording = narration.recordings.find(entry => entry.tag === `LOC_CIVILIZATION_ANTHRO_${key}_DESCRIPTION`);
    assert.ok(recording.text.startsWith(`${display}. `));
    assert.ok(existsSync(new URL(`anthroprocenia/audio/narration/${recording.file}`, root)));
    assert.ok(existsSync(new URL(`anthroprocenia/art/civilizations/${key.toLowerCase()}.png`, root)));
    assert.ok(existsSync(new URL(`anthroprocenia/art/civilizations/scenes/scene_anthro_${key.toLowerCase()}.png`, root)));
  }
  assert.notDeepEqual(CIV_ICON_CHOICES.ANTHRO_ORINOCO, CIV_ICON_CHOICES.ANTHRO_TAINO);
});

test('six requested kits retain complete authored mechanics, naming, native art references and age paths', async () => {
  const kits = {};
  for (const era of ['antiquity', 'exploration', 'modern']) {
    Object.assign(kits, JSON.parse(await readFile(new URL(`tools/civilization-kits-${era}-additions.json`, root), 'utf8')));
  }
  const predecessors = JSON.parse(await readFile(new URL('tools/civilization-predecessors.json', root), 'utf8'));
  const icons = await readFile(new URL('anthroprocenia/data/civilization-icons.xml', root), 'utf8');
  const backgrounds = await readFile(new URL('anthroprocenia/ui/map/anthroprocenia-unit-art.js', root), 'utf8');
  const shell = await readFile(new URL('anthroprocenia/config/Civilizations.xml', root), 'utf8');
  const names = new Set(content.map(civ => civ.name));
  assert.equal(names.size, content.length, 'no duplicate display civilizations');
  const expected = {
    PUEBLO: ['EXPLORATION', 'pueblo'], DUTCH: ['EXPLORATION', 'dutch'],
    BELGAE: ['ANTIQUITY', 'celtic'], BELGIUM: ['MODERN', 'belgian'],
    FLORENCE: ['EXPLORATION', 'italian'], TYRE: ['ANTIQUITY', 'punic'],
  };
  for (const [key, [age, culture]] of Object.entries(expected)) {
    const civ = content.find(civ => civ.key === key), kit = kits[key];
    assert.equal(civ.age, age, key);
    assert.equal(civ.artReuse, undefined, `${key}: no unrelated art substitutes`);
    assert.equal(cultureOf(`ANTHRO_${key}`), culture);
    assert.equal(cultureOf(key), culture);
    assert.equal(kit.buildings.length, 2);
    assert.equal(kit.civics.length, 6);
    assert.equal(kit.traditions.length, 4);
    assert.equal(kit.civicHistory.length, 6);
    assert.deepEqual(Object.keys(kit.elementHistory).sort(),
      ['building1', 'building2', 'improvement', 'military', 'quarter', 'scout']);
    assert.ok(kit.history.length > 500 && kit.sources.length >= 2, key);
    for (const [index, [, prerequisites]] of kit.civics.entries()) {
      assert.ok(prerequisites.every(parent => parent >= 1 && parent <= index), `${key}: acyclic civic gates`);
    }
    const active = await readFile(new URL(`anthroprocenia/data/civilizations-${age.toLowerCase()}.sql`, root), 'utf8');
    for (let tier = 1; tier <= 4; tier++) {
      assert.ok(active.includes(`UNIT_ANTHRO_${key}_${tier}`), `${key}: native unit tier ${tier}`);
      assert.ok(icons.includes(`icons/unit_anthro_${key.toLowerCase()}_${tier}.png`));
    }
    for (const target of [`BUILDING_ANTHRO_${key}_1`, `BUILDING_ANTHRO_${key}_2`,
      `IMPROVEMENT_ANTHRO_${key}`, `QUARTER_ANTHRO_${key}`]) {
      assert.ok(shell.includes(`Type="${target}"`), `${key}: selection item ${target}`);
      assert.ok(icons.includes(`icons/${target.toLowerCase()}.png`));
    }
    assert.ok(backgrounds.includes(`scenes/scene_anthro_${key.toLowerCase()}.png`));
    if (age !== 'ANTIQUITY') assert.ok(predecessors[age][`ANTHRO_${key}`]?.length);
    if (age !== 'MODERN') assert.ok(Object.values(predecessors[age === 'ANTIQUITY' ? 'EXPLORATION' : 'MODERN'])
      .some(sources => sources.includes(`ANTHRO_${key}`)), `${key}: playable next age`);
  }
});

test('Papacy and Vatican preserve original identities and localized alternate formal names', async () => {
  const text = await readFile(new URL('anthroprocenia/text/en_us/Civilizations.xml', root), 'utf8');
  for (const [key, name, former] of [['PAPAL_STATES', 'Papacy', 'Papal States'], ['VATICAN', 'Vatican', 'Vatican City']]) {
    const civ = content.find(civ => civ.key === key);
    assert.equal(civ.name, name);
    assert.equal(civ.fullName, former);
    assert.ok(civ.alternateNames.includes(former));
    assert.ok(text.includes(`Tag="LOC_CIVILIZATION_ANTHRO_${key}_NAME">\n      <Text>${name}</Text>`));
    assert.ok(text.includes(`Tag="LOC_CIVILIZATION_ANTHRO_${key}_ALTERNATE_NAME_1">\n      <Text>${former}</Text>`));
  }
});

test('Madagascar has an Exploration kit, Malagasy naming and declared detailed artwork reuse', async () => {
  const civ = content.find(civ => civ.key === 'MADAGASCAR');
  assert.equal(civ.age, 'EXPLORATION');
  assert.equal(civ.name, 'Madagascar');
  assert.equal(civ.artReuse.emblem, 'javanese');
  assert.equal(civ.artReuse.scene, 'javanese');
  assert.equal(cultureOf('ANTHRO_MADAGASCAR'), 'malagasy');
  assert.equal(cultureOf('MADAGASCAR'), 'malagasy');
  assert.equal(CIV_ICON_CHOICES.ANTHRO_MADAGASCAR.length, 4);
  const folder = 'anthroprocenia/art/civilizations/';
  for (const [target, source] of [
    ['madagascar.png', 'javanese.png'],
    ['scenes/scene_anthro_madagascar.png', 'scenes/scene_anthro_javanese.png'],
    ...Object.entries(civ.artReuse.elements).map(([key, donor]) => {
      const [kind, tier] = key.split('_');
      return [`icons/${kind}_anthro_madagascar${tier ? '_' + tier : ''}.png`, `icons/${donor}.png`];
    }),
  ]) {
    assert.deepEqual(await readFile(new URL(folder + target, root)),
      await readFile(new URL(folder + source, root)), target);
  }
});

test('native cards and reactive menu stages display original art without tiling or changing other civilizations', async () => {
  const styles = [];
  const source = await readFile(new URL('anthroprocenia/ui/map/anthroprocenia-civilization-backgrounds.js', root), 'utf8');
  let replacement;
  const nativeLayer = { factory: () => props => props, overridePriority: 3 };
  const effects = [];
  vm.runInNewContext(source.replace(/^import .+;\n/gm, ''), {
    document: { createElement: tag => {
      assert.ok(['style', 'div'].includes(tag)); return { style: {} };
    },
      head: { appendChild: style => styles.push(style.textContent) } },
    civilizationBackgroundTexture,
    ComponentRegistry: { get: name => { assert.equal(name, 'CreateGameStage'); return nativeLayer; },
      register: (name, factory, priority) => {
        assert.equal(name, 'CreateGameStage'); assert.equal(priority, 4); replacement = factory;
      } },
    createRenderEffect: effect => { effects.push(effect); effect(); },
  });
  assert.equal(styles.length, 1);
  for (const { key } of content) for (const layout of ['card', 'panel']) {
    const path = `fs://game/anthroprocenia/art/civilizations/scenes/scene_anthro_${key.toLowerCase()}.png`;
    assert.ok(styles[0].includes(`.img-bg-${layout}-anthro_${key.toLowerCase()}, [style*="bg-${layout}-anthro_${key.toLowerCase()}"]`));
    assert.ok(styles[0].includes(`.img-bg_${layout}_anthro_${key.toLowerCase()}, [style*="bg_${layout}_anthro_${key.toLowerCase()}"]`));
    assert.ok(styles[0].includes(`background-image: url("${path}") !important;`));
    assert.equal(civilizationBackgroundTexture(`bg-${layout}-anthro_${key.toLowerCase()}`), path);
    assert.equal(civilizationBackgroundTexture(`blp:bg-${layout}-anthro_${key.toLowerCase()}.png`), path);
    assert.equal(civilizationBackgroundTexture(`blp:bg_${layout}_anthro_${key.toLowerCase()}.png`), path);
  }
  assert.equal(styles[0].split('\n').length, content.length * 3, 'only expansion background and emblem lookups are redirected');
  for (const { key } of content) {
    const rule = styles[0].split('\n').find(rule => rule.startsWith(`.img-civ_sym_anthro_${key.toLowerCase()},`));
    assert.ok(rule.includes(`/civilizations/${key.toLowerCase()}.png`));
    assert.ok(rule.includes('background-size: contain !important;'));
    assert.ok(!rule.includes('/scenes/'), 'native filename-based emblems never show scene art');
  }
  assert.ok(styles[0].split('\n').filter(rule => rule.startsWith('.img-bg-'))
    .every(rule => rule.includes('background-size: cover !important;')));
  assert.ok(styles[0].split('\n').every(rule => rule.includes('background-repeat: no-repeat !important;')));
  const props = { backgroundImage: 'bg-panel-anthro_britons', backgroundOpacity: 0.4 };
  const [background, native] = replacement(props);
  assert.match(background.style.cssText, /width:100%;height:100%/, 'Gameface backdrop has explicit dimensions');
  assert.equal(native, props, 'native stage props and controls remain intact');
  assert.match(background.style.backgroundImage, /scenes\/scene_anthro_britons.png/);
  assert.equal(background.style.opacity, '0.4');
  props.backgroundImage = 'bg-panel-anthro_orinoco';
  effects[0]();
  assert.match(background.style.backgroundImage, /scenes\/scene_anthro_orinoco.png/, 'art follows reused reactive stages');
  props.backgroundImage = 'bg_panel_anthro_nahuatl.png';
  effects[0]();
  assert.match(background.style.backgroundImage, /scenes\/scene_anthro_nahuatl.png/,
    'native underscore-form overview textures use original art too');
  props.backgroundImage = 'bg-panel-egypt';
  effects[0]();
  assert.equal(background.style.display, 'none', 'switching back restores native art');
  assert.equal(background.style.backgroundImage, '');
  for (const value of [null, undefined, 'bg-panel-egypt', 'bg-panel-anthro_unknown', 'shell-line-divider']) {
    assert.equal(civilizationBackgroundTexture(value), value);
  }
});

test('existing custom civs retain alternate emblems and all custom civs have supported naming families', () => {
  for (const { key } of content) {
    assert.equal(CIV_ICON_CHOICES['ANTHRO_' + key]?.length, 4, key);
  }
  assert.equal(CIV_ICON_CHOICES.ANTHRO_TAINO?.length, 4);
  for (const { key } of content) {
    const family = cultureOf('ANTHRO' + key);
    assert.notEqual(family, 'generic', key);
    assert.ok(NAME_CULTURES.includes(family), key);
    assert.ok(generatedGiven(family, false, key));
    assert.ok(generatedGiven(family, true, key));
  }
});

test('all unique-unit tiers redirect live portraits to native models without affecting other units', () => {
  for (const civ of content) for (const [index, donor] of [...(civ.models || civ.donors), civ.age === 'MODERN' ? 'EXPLORER' : 'SCOUT'].entries()) {
    const unitType = `UNIT_ANTHRO_${civ.key}_${index + 1}`;
    const actions = { component: { portraitImage: { style: { backgroundImage: `url("live:/${unitType}")` } } } };
    const calls = [], definitions = { lookup: () => ({ UnitType: unitType }) };
    const world = { requestPortrait: (...args) => calls.push(args) };
    syncCivilizationUnitPortrait(actions, { type: 42 }, definitions, world);
    syncCivilizationUnitPortrait(actions, { type: 42 }, definitions, world);
    assert.deepEqual(calls, [[`UNIT_${donor}`, `UNIT_${donor}`, 'UnitPortraitsBG_UNIQUE']]);
    assert.equal(actions.component.portraitImage.style.backgroundImage, `url("live:/UNIT_${donor}")`);
  }
  syncCivilizationUnitPortrait({ component: { portraitImage: { style: {} } } }, { type: 1 },
    { lookup: () => ({ UnitType: 'UNIT_WARRIOR' }) }, { requestPortrait() { assert.fail('native unit unchanged'); } });
});

test('GoTurks retain compatible internal identities but use early Turkic names instead of the Xiongnu palette', () => {
  const civ = content.find(civ => civ.key === 'XIONGNU');
  assert.equal(civ.name, 'GoTurks');
  assert.equal(cultureOf('ANTHRO_XIONGNU'), 'gokturk');
  assert.equal(cultureOf('ANTHRO_GOTURKS'), 'gokturk');
  const male = new Set(['Bumin', 'Istemi', 'Mugan', 'Taspar', 'Bilge', 'Tonyukuk', 'Kul Tigin']);
  const female = new Set(['Elbilge', 'Qutlug Sebag']);
  for (let seed = 0; seed < 40; seed++) {
    assert.ok(male.has(generatedGiven(cultureOf('ANTHRO_XIONGNU'), false, seed)));
    assert.ok(female.has(generatedGiven(cultureOf('ANTHRO_XIONGNU'), true, seed)));
  }
  assert.ok(civ.cities.includes('Otuken') && civ.cities.includes('Suyab'));
  assert.doesNotMatch(JSON.stringify({ ...civ, key: undefined, note: undefined }), /Xiongnu|Chanyu|Heqin/);
});

test('starter and land-privateer portraits use their native model donors without repeated requests', () => {
  const donors = { WAR_CANOES: 'TANKWA', LATCHED_REED_OARBOAT: 'GALLEY', CLUBMAN: 'WARRIOR', STONE_THROWER: 'SLINGER',
    RAIDER: 'SPEARMAN', HIGHWAYMEN: 'SWORDSMAN', PARTISAN: 'RIFLEMAN' };
  for (const [key, donor] of Object.entries(donors)) {
    const actions = { component: { portraitImage: { style: { backgroundImage: '' } } } };
    const calls = [], definitions = { lookup: () => ({ UnitType: 'UNIT_ANTHRO_' + key }) };
    const world = { requestPortrait: (...args) => calls.push(args) };
    syncCivilizationUnitPortrait(actions, { type: 42 }, definitions, world);
    syncCivilizationUnitPortrait(actions, { type: 42 }, definitions, world);
    assert.deepEqual(calls, [[`UNIT_${donor}`, `UNIT_${donor}`, 'UnitPortraitsBG_UNIQUE']]);
    assert.equal(actions.component.portraitImage.style.backgroundImage, `url("live:/UNIT_${donor}")`);
  }
});

for (const age of ['antiquity', 'exploration', 'modern']) test(`native ${age} schema accepts isolated Age definitions and every unique has art`, {
  skip: !existsSync(base) && 'Set CIV7_BASE_PATH to the installed Base directory for native schema checks',
}, () => {
  const result = spawnSync('python', [fileURLToPath(new URL('tests/civilizations-native.py', root)), base, age],
    { encoding: 'utf8', timeout: 60000 });
  assert.equal(result.status, 0, result.stdout + result.stderr);
  assert.match(result.stdout, new RegExp(`all ${content.length} selectable civs`));
});
