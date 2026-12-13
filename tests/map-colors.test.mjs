import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFile } from 'node:fs/promises';
import vm from 'node:vm';
import { loadModule } from './load.mjs';

const { CivColorUi } = await loadModule('anthroprocenia-civ-icon-ui.js');
const { civilizationColors, civilizationColorIndex, packCountryColor } = await loadModule('anthroprocenia-country-colors.js');
const source = await readFile(new URL('../anthroprocenia/ui/map/anthroprocenia-playback.js', import.meta.url), 'utf8');
function slice(name) {
  const start = source.indexOf(`function ${name}(`);
  assert.ok(start >= 0, name);
  let depth = 0, end = source.indexOf('{', start);
  for (; end < source.length; end++) {
    if (source[end] === '{') depth++;
    else if (source[end] === '}' && --depth === 0) break;
  }
  return source.slice(start, end + 1);
}
function fixture() {
  let kind = 'major', nativeCalls = 0;
  const identities = new Map(Array.from({ length: 64 }, (_, owner) => [owner, ['leader', 'Rome', 'Roman', 255, 16711680, 'CIVILIZATION_ROME']]));
  const ctx = vm.createContext({
    pos: 0, ownerColorCache: new Map(), identityForPos: () => identities, showAllianceColors: false,
    ownerMeta: () => ({ kind, dotType: '#123456' }),
    civilizationColors, civilizationColorIndex,
    UI: { Player: {
      getPrimaryColorValueAsHex() { nativeCalls++; return 255; },
      getSecondaryColorValueAsHex() { nativeCalls++; return 16711680; },
    } },
  });
  vm.runInContext(source.slice(source.indexOf('const PALETTE ='), source.indexOf('// Dual player colors.')), ctx);
  vm.runInContext(['ownerColors', 'unitColor', 'playerBorderColor'].map(slice).join('\n'), ctx);
  return { ctx, identities, nativeCalls: () => nativeCalls, setKind: value => { kind = value; } };
}
function lab(rgb) {
  const [r, g, b] = Array.from(rgb, value => {
    const channel = value / 255;
    return channel <= 0.04045 ? channel / 12.92 : ((channel + 0.055) / 1.055) ** 2.4;
  });
  const f = value => value > 216 / 24389 ? Math.cbrt(value) : value * 24389 / 27 / 116 + 16 / 116;
  const x = f((0.4124564 * r + 0.3575761 * g + 0.1804375 * b) / 0.95047);
  const y = f(0.2126729 * r + 0.7151522 * g + 0.072175 * b);
  const z = f((0.0193339 * r + 0.119192 * g + 0.9503041 * b) / 1.08883);
  return [116 * y - 16, 500 * (x - y), 200 * (y - z)];
}

test('duplicate civilizations receive six stable historical jerseys without rewriting recorded identity colors', () => {
  const { ctx, identities, nativeCalls } = fixture(), before = JSON.stringify([...identities]);
  const colors = Array.from({ length: 63 }, (_, owner) => ctx.ownerColors(owner));
  assert.equal(new Set(colors.map(color => color.primaryCss)).size, 6, 'base color plus five alternate jerseys');
  assert.deepEqual(Array.from(colors[0].primary), [147, 82, 173], 'Rome uses Roman purple');
  for (let owner = 0; owner < 63; owner++) {
    assert.equal(ctx.unitColor(owner), colors[owner].primaryCss);
    assert.equal(ctx.playerBorderColor(owner), colors[owner].secondaryCss);
    assert.equal(ctx.ownerColors(owner), colors[owner], 'repeat draws reuse the cached colors');
  }
  ctx.pos = 123; ctx.ownerColorCache.clear();
  assert.deepEqual(Array.from({ length: 63 }, (_, owner) => ctx.ownerColors(owner).primaryCss), colors.map(color => color.primaryCss));
  assert.equal(JSON.stringify([...identities]), before, 'recorded/native identity colors remain unchanged');
  assert.equal(nativeCalls(), 0, 'default major slots do not depend on native color availability');
  assert.deepEqual(Array.from(ctx.ownerColors(6).primary), Array.from(ctx.ownerColors(0).primary), 'a seventh duplicate cycles the six jerseys');
  identities.get(0)[5] = 'CIVILIZATION_PRUSSIA';
  ctx.pos++;
  assert.deepEqual(Array.from(ctx.ownerColors(0).primary), [0, 49, 83], 'an Age civilization change uses the new country color');
});

test('independent powers and barbarians retain their existing map styling and native identity colors', () => {
  const { ctx, setKind } = fixture();
  setKind('citystate');
  assert.deepEqual(Array.from(ctx.ownerColors(0).primary), [255, 0, 0]);
  assert.deepEqual(Array.from(ctx.ownerColors(0).secondary), [0, 0, 255]);
  assert.equal(ctx.unitColor(0), '#ffffff');
  assert.equal(ctx.playerBorderColor(0), '#123456');
  setKind('village');
  assert.equal(ctx.unitColor(0), '#e23b3b');
  assert.equal(ctx.playerBorderColor(0), '#5a1010');
});

test('Paradox country equivalents cover every authored and official civilization, with readable secondary colors', async () => {
  const official = 'ABBASID AKSUM AMERICA ASSYRIA BABYLON BUGANDA BULGARIA CARTHAGE CHOLA DAI_VIET EGYPT ENGLAND FRENCH_EMPIRE GAUL GORYEO GREAT_BRITAIN GREECE HAN HAWAII HEIAN ICELAND INCA JOSEON KHMER MAJAPAHIT MAURYA MAYA MEIJI MEXICO MING MISSISSIPPIAN MONGOLIA MUGHAL NEPAL NORMAN OTTOMANS PERSIA PIRATE_REPUBLIC PRUSSIA QAJAR QING ROME RUSSIA SENGOKU SHAWNEE SIAM SILLA SONGHAI SPAIN TONGA'.split(' ');
  const authored = (await Promise.all(['civilizations', 'civilizations-antiquity-additions',
    'civilizations-exploration-additions', 'civilizations-modern-additions'].map(async name =>
    JSON.parse(await readFile(new URL(`../tools/${name}.json`, import.meta.url), 'utf8'))))).flat();
  const luminance = rgb => rgb.reduce((sum, value, index) => {
    const channel = value / 255;
    return sum + (channel <= 0.04045 ? channel / 12.92 : ((channel + 0.055) / 1.055) ** 2.4) * [0.2126, 0.7152, 0.0722][index];
  }, 0);
  for (const type of [...official.map(key => `CIVILIZATION_${key}`), ...authored.map(civ => `CIVILIZATION_ANTHRO_${civ.key}`)]) {
    const variants = Array.from({ length: 6 }, (_, index) => civilizationColors(type, index));
    assert.equal(new Set(variants.map(colors => colors.primary.join(','))).size, 6, `${type}: five distinct alternatives`);
    const perceptual = variants.map(colors => lab(colors.primary));
    for (let i = 0; i < perceptual.length; i++) for (let j = i + 1; j < perceptual.length; j++)
      assert.ok(Math.hypot(...perceptual[i].map((value, index) => value - perceptual[j][index])) >= 20,
        `${type}: duplicate jerseys must have CIE76 separation of at least 20`);
    for (const colors of variants) {
      assert.ok(colors, type);
      const levels = [luminance(colors.primary), luminance(colors.secondary)].sort((a, b) => a - b);
      assert.ok((levels[1] + 0.05) / (levels[0] + 0.05) >= 4.5, `${type} primary/secondary contrast`);
      const packed = packCountryColor(colors.primary);
      assert.deepEqual([packed & 255, packed >>> 8 & 255, packed >>> 16 & 255], colors.primary);
    }
  }
  assert.deepEqual(civilizationColors('CIVILIZATION_ENGLAND').primary, [230, 69, 78]);
  assert.deepEqual(civilizationColors('CIVILIZATION_PRUSSIA').primary, [0, 49, 83]);
  assert.deepEqual(civilizationColors('CIVILIZATION_ANTHRO_AZTEC').primary, [0, 133, 22]);
  assert.equal(civilizationColors('CIVILIZATION_FUTURE_EXTENSION'), null, 'unrecognized extensions retain native colors');
});

test('duplicate color assignment is insertion-order independent and groups only the same civilization', () => {
  const identities = new Map([[9, [null, null, null, null, null, 'CIVILIZATION_ROME']],
    [3, [null, null, null, null, null, 'CIVILIZATION_ANTHRO_AZTEC']],
    [1, [null, null, null, null, null, 'CIVILIZATION_ROME']]]);
  assert.equal(civilizationColorIndex(1, 'CIVILIZATION_ROME', identities), 0);
  assert.equal(civilizationColorIndex(9, 'CIVILIZATION_ROME', identities), 1);
  assert.equal(civilizationColorIndex(3, 'CIVILIZATION_ANTHRO_AZTEC', identities), 0);
  assert.equal(civilizationColorIndex(9, 'CIVILIZATION_ROME', new Map([...identities].reverse())), 1);
});

test('subject colors take precedence over culture and exactly match the overlord, including alliance tints', () => {
  const { ctx, identities } = fixture();
  identities.get(0)[5] = 'CIVILIZATION_PRUSSIA';
  identities.get(1)[5] = 'CIVILIZATION_PRUSSIA';
  identities.get(0)[12] = 1;
  assert.deepEqual({ ...ctx.ownerColors(0) }, { ...ctx.ownerColors(1) });
  assert.deepEqual(Array.from(ctx.ownerColors(0).primary), [212, 136, 6], 'inherits the overlord alternate, not the subject or base jersey');
  ctx.ownerColorCache.clear(); ctx.showAllianceColors = true;
  identities.get(2)[5] = 'CIVILIZATION_ENGLAND';
  ctx.allianceColorFor = () => ({ owner: 2, rank: 1 });
  assert.deepEqual({ ...ctx.ownerColors(0) }, { ...ctx.ownerColors(1) });
  assert.deepEqual(Array.from(ctx.ownerColors(0).primary), [231, 74, 82]);
});

test('finished introductions enter the normal diplomacy hub without waiting on another scene wipe', () => {
  const calls = [];
  const manager = {
    requestSceneWipe(source, onCovered) { calls.push(source); this.covered = onCovered; return source; },
  };
  const ctx = vm.createContext({ LeaderModelManager: manager });
  vm.runInContext(slice('installDiplomacySceneHandoff'), ctx);
  ctx.installDiplomacySceneHandoff();
  const callback = function () { assert.equal(this, manager); calls.push('hub'); return 'entered'; };
  assert.equal(manager.requestSceneWipe('first-meet-to-hub', callback), 'entered');
  assert.deepEqual(calls, ['hub'], 'the first-meet callback runs immediately and only once');
  assert.equal(manager.requestSceneWipe('other-scene', callback), 'other-scene');
  assert.deepEqual(calls, ['hub', 'other-scene']);
  assert.equal(manager.covered, callback, 'other cinematic wipes keep their native callback');
  assert.equal(manager.requestSceneWipe('first-meet-to-hub', null), 'first-meet-to-hub');
  const baseManager = {}, baseContext = vm.createContext({ LeaderModelManager: baseManager });
  vm.runInContext(slice('installDiplomacySceneHandoff'), baseContext);
  baseContext.installDiplomacySceneHandoff();
  assert.deepEqual(baseManager, {}, 'the base-game manager without scene wipes is untouched');
});
test('the introduction watchdog adds no native update/RAF chains while animation frames are healthy', () => {
  let time = 0, updates = 0;
  const timers = [], manager = {
    stepSceneWipe() {}, showLeadersFirstMeet() { this.pendingSequenceStart = () => {}; },
    onUpdate() { updates++; if (time >= 800) this.pendingSequenceStart = null; },
  };
  const ctx = vm.createContext({ LeaderModelManager: manager, performance: { now: () => time },
    setTimeout: callback => timers.push(callback), err: error => assert.fail(error) });
  vm.runInContext(slice('installDiplomacyTransitionPump'), ctx); ctx.installDiplomacyTransitionPump();
  manager.showLeadersFirstMeet();
  for (time = 10; time <= 600; time += 10) {
    manager.onUpdate(time);
    if (time % 100 === 0) timers.shift()();
  }
  assert.equal(updates, 60, 'healthy frames must not receive extra timer-driven native updates');
  manager.onUpdate(600); manager.onUpdate(590);
  assert.equal(updates, 60, 'duplicate and delayed callbacks must not restart a frame chain');
  time = 700; timers.shift()();
  assert.equal(updates, 61, 'a stalled frame stream still receives fallback progress');
  time = 800; timers.shift()();
  assert.equal(manager.pendingSequenceStart, null);
  assert.equal(timers.length, 0);
});
test('Classic diplomacy transitions advance without animation frames and coalesce duplicate frame updates', () => {
  const timers = [], errors = [], calls = [];
  let time = 0, updates = 0;
  const manager = {
    stepSceneWipe() {},
    requestSceneWipe(source, callback) { this.transitionPhase = 'in'; this.covered = callback; return source; },
    clearLeaderModels() { this.isClosing = true; this.closeStarted = time; return 'closing'; },
    onUpdate(timestamp) {
      updates++;
      if (this.transitionPhase && timestamp >= 300) {
        this.transitionPhase = '';
        this.covered();
      }
      if (this.isClosing && timestamp - this.closeStarted >= 1000) this.isClosing = false;
      return 'updated';
    },
  };
  const ctx = vm.createContext({ LeaderModelManager: manager, performance: { now: () => time },
    setTimeout: (callback, delay) => { assert.equal(delay, 100); timers.push(callback); }, err: message => errors.push(message) });
  vm.runInContext(slice('installDiplomacyTransitionPump'), ctx);
  ctx.installDiplomacyTransitionPump();
  assert.equal(manager.requestSceneWipe('first-meet-to-hub', () => calls.push('hub')), 'first-meet-to-hub');
  assert.equal(manager.onUpdate(0), 'updated'); manager.onUpdate(0);
  assert.equal(updates, 1, 'several native RAF chains may not repeat work within the same frame');
  while (timers.length) { time += 100; timers.shift()(); }
  assert.deepEqual(calls, ['hub']); assert.equal(time, 300);
  assert.equal(manager.clearLeaderModels(), 'closing');
  while (timers.length) { time += 100; timers.shift()(); }
  assert.equal(manager.isClosing, false, 'the native close deadline runs even when RAF does not');
  assert.deepEqual(errors, []);
});
test('a failed or indefinitely pending native diplomacy transition reports once and stops fallback work', () => {
  for (const fail of [false, true]) {
    const timers = [], errors = [];
    let time = 0;
    const manager = {
      stepSceneWipe() {}, requestSceneWipe() { this.transitionPhase = 'wait'; },
      onUpdate() { if (fail) throw new Error('model unavailable'); },
    };
    const ctx = vm.createContext({ LeaderModelManager: manager, performance: { now: () => time },
      setTimeout: callback => timers.push(callback), err: message => errors.push(message) });
    vm.runInContext(slice('installDiplomacyTransitionPump'), ctx); ctx.installDiplomacyTransitionPump();
    manager.requestSceneWipe();
    while (timers.length) { time += 100; timers.shift()(); }
    assert.equal(errors.length, 1);
    assert.match(errors[0], fail ? /model unavailable/ : /10 seconds/);
    assert.ok(time <= 10000);
    assert.equal(manager.transitionPhase, 'wait', 'do not force completion or manufacture native success');
    if (!fail) {
      manager.onUpdate(time + 1); assert.equal(timers.length, 0, 'a stalled scene cannot start endless fallback loops');
      manager.transitionPhase = ''; manager.onUpdate(time + 2);
      manager.requestSceneWipe(); assert.equal(timers.length, 1, 'a later independent transition may retry');
    }
  }
  const update = () => {}, manager = { onUpdate: update };
  const ctx = vm.createContext({ LeaderModelManager: manager });
  vm.runInContext(slice('installDiplomacyTransitionPump'), ctx); ctx.installDiplomacyTransitionPump();
  assert.equal(manager.onUpdate, update, 'native managers without Classic scene wipes are untouched');
});
test('diplomacy hides hanging banners in every scene while preserving models, fallback handles and cached reuse', () => {
  const { ctx } = fixture(), calls = [], originalParams = { tintColor1: 255, tintColor2: 65535,
    angle: 45, scale: 1.8, foreground: true, initialState: 'SPAWN_Delay12', triggerCallbacks: true };
  class Group {
    addModel(asset, location, params, extra) {
      const model = asset === 'CIVILIZATION_FAIL_BANNER_GAME_ASSET' ? null : {
        asset, params, alpha: 1, setAlpha(value) { this.alpha = value; },
      };
      calls.push({ group: this, asset, location, params, extra, model });
      return model;
    }
  }
  const left = new Group(), right = new Group(), location = { x: 1 }, marker = {};
  const create = (group, fallback = false) => {
    group.addModel('LEADER_LIGHTING_SCENE_DEFAULT_LEFT', location, originalParams, marker);
    group.addModel('LEADER_TEST_GAME_ASSET', location, originalParams, marker);
    return group.addModel(fallback ? 'CIVILIZATION_FAIL_BANNER_GAME_ASSET' : 'CIVILIZATION_TEST_BANNER_GAME_ASSET', location, originalParams, marker)
      || group.addModel('CIVILIZATION_DEFAULT_BANNER_GAME_ASSET', location, originalParams, marker);
  };
  const manager = {
    leaderModelGroupLeft: left, leaderModelGroupRight: right, cached: null,
    showLeaderModels() { this.leader3DBannerLeft = create(this.leaderModelGroupLeft, true); this.leader3DBannerRight = create(this.leaderModelGroupRight); return marker; },
    showLeftLeaderModel() { return this.leader3DBannerLeft = create(this.leaderModelGroupLeft); },
    showRightLeaderModel(owner) {
      if (this.cached === owner) return this.leader3DBannerRight;
      this.cached = owner;
      return this.leader3DBannerRight = create(this.leaderModelGroupRight);
    },
  };
  const sequences = ['showRightIndLeaderModel', 'showLeadersFirstMeet', 'showLeadersDeclareWar',
    'showLeadersAcceptPeace', 'showLeadersRejectPeace', 'showLeadersDefeat'];
  for (const method of sequences) manager[method] = () => manager.leader3DBannerRight = create(right);
  ctx.LeaderModelManager = manager;
  ctx.err = message => assert.fail(message);
  vm.runInContext('let diplomacyBannersInstalled = false;\n' + slice('installDiplomacyBannerVisibility'), ctx);
  ctx.installDiplomacyBannerVisibility();
  const wrapped = manager.showLeaderModels; ctx.installDiplomacyBannerVisibility();
  assert.equal(manager.showLeaderModels, wrapped, 'installation is idempotent');
  assert.equal(manager.showLeaderModels(0, 1), marker);
  for (const method of sequences) assert.equal(manager[method]().alpha, 0, method);
  for (const call of calls) {
    assert.equal(call.location, location); assert.equal(call.extra, marker);
    assert.equal(call.params, originalParams);
    if (call.model) assert.equal(call.model.alpha, call.asset.endsWith('_BANNER_GAME_ASSET') ? 0 : 1, call.asset);
  }
  assert.equal(originalParams.tintColor1, 255, 'native options are not mutated');
  for (const group of [left, right]) {
    assert.equal(group.addModel, Group.prototype.addModel);
    assert.equal(Object.hasOwn(group, 'addModel'), false, 'native group methods are restored without shadow properties');
  }
  calls.length = 0;
  assert.equal(manager.showLeftLeaderModel(63).alpha, 0, 'independent-power hanging cloth is hidden too');
  manager.showRightLeaderModel(2);
  const before = calls.length, reused = manager.leader3DBannerRight;
  assert.equal(manager.showRightLeaderModel(2), reused); assert.equal(calls.length, before, 'native cached-model reuse is preserved');
  assert.equal(reused.alpha, 0);
});

test('diplomacy banner visibility preserves model groups and propagates native creation failures', () => {
  const { ctx } = fixture(), failure = new Error('native creation failed'), add = () => ({});
  const left = { addModel: add }, right = { addModel: add };
  ctx.LeaderModelManager = {
    leaderModelGroupLeft: left, leaderModelGroupRight: right,
    showLeaderModels() { throw failure; }, showLeftLeaderModel() {}, showRightLeaderModel() {},
  };
  for (const method of ['showRightIndLeaderModel', 'showLeadersFirstMeet', 'showLeadersDeclareWar',
    'showLeadersAcceptPeace', 'showLeadersRejectPeace', 'showLeadersDefeat']) ctx.LeaderModelManager[method] = () => {};
  ctx.err = message => assert.fail(message);
  vm.runInContext('let diplomacyBannersInstalled = false;\n' + slice('installDiplomacyBannerVisibility'), ctx);
  ctx.installDiplomacyBannerVisibility();
  assert.throws(() => ctx.LeaderModelManager.showLeaderModels(0, 1), error => error === failure);
  assert.equal(left.addModel, add); assert.equal(right.addModel, add);
});
test('diplomacy restores painted backgrounds, including shared fallback handles, and disables world-view skyboxes without changing other scene options', () => {
  const background = { alpha: 0, setAlpha(value) { this.alpha = value; } };
  const options = { skyboxGlobal: true, detailLevel: 2, packOptionOn: true };
  const sceneType = { sceneEnv() { assert.equal(this, sceneType); return options; } };
  const manager = { constructor: sceneType };
  for (const method of ['showLeaderModels', 'showLeftLeaderModel', 'showRightLeaderModel', 'showRightIndLeaderModel',
    'showLeadersFirstMeet', 'showLeadersDeclareWar', 'showLeadersAcceptPeace', 'showLeadersRejectPeace', 'showLeadersDefeat']) {
    manager[method] = function () {
      background.alpha = 0;
      this.leader3DBackgroundRight = background;
      this.leader3DBannerRight = background;
      return background;
    };
  }
  const ctx = vm.createContext({ LeaderModelManager: manager, err: assert.fail });
  vm.runInContext('let diplomacyBannersInstalled = false;\n' + slice('installDiplomacyBannerVisibility'), ctx);
  ctx.installDiplomacyBannerVisibility();
  for (const method of ['showLeaderModels', 'showLeadersFirstMeet', 'showRightLeaderModel']) {
    assert.equal(manager[method]().alpha, 1, 'painting must remain opaque even if it shares a fallback banner handle');
  }
  assert.deepEqual({ ...sceneType.sceneEnv() }, { ...options, skyboxGlobal: false });
  assert.equal(options.skyboxGlobal, true, 'do not mutate or persist another extension’s option store');
});

function colorElement(owner, leader = false) {
  const values = new Map(), priorities = new Map(), attrs = new Map(), classes = new Set();
  return {
    nodeType: 1, owner, leader, mode: 'normal',
    style: {
      get cssText() { return [...values].map(([key, value]) => `${key}:${value}${priorities.get(key) ? ' !important' : ''};`).join(''); },
      getPropertyValue: key => values.get(key) || '',
      getPropertyPriority: key => priorities.get(key) || '',
      setProperty(key, value, priority = '') { values.set(key, value); priorities.set(key, priority); },
      removeProperty(key) { values.delete(key); priorities.delete(key); },
    },
    classList: {
      contains: key => classes.has(key),
      toggle(key, on) { if (on) classes.add(key); else classes.delete(key); },
    },
    matches: selector => selector.split(',').some(part => part.trim() === 'leader-icon' ? leader :
      ['[data-player-id]', '[player-id]'].includes(part.trim()) && owner !== undefined),
    getAttribute: key => key === 'style' ? JSON.stringify([...values, ...priorities]) : attrs.get(key) ?? null,
    setAttribute(key, value) { attrs.set(key, value); },
    removeAttribute(key) { attrs.delete(key); },
  };
}
function colorUiFixture(ctx, resolveOwner = node => node.owner) {
  let observer, resolves = 0;
  const observed = new Set();
  const ui = new CivColorUi({
    MutationObserver: class {
      constructor(callback) { observer = { callback }; }
      observe(node) { observed.add(node); }
    },
    scopeMode: node => node.mode, resolveOwner,
    resolveColors: owner => {
      resolves++;
      if (!Number.isInteger(owner) || owner < 0 || owner >= 63) return null;
      const pair = ctx.ownerColors(owner);
      return { ...pair, variants: { isPrimaryLighter: true,
        primaryColor: { moreColor: pair.primaryCss, textColor: '#ffffff', accentColor: pair.secondaryCss },
        secondaryColor: { moreColor: pair.secondaryCss, textColor: '#ffffff', accentColor: pair.primaryCss } } };
    },
    reportError: message => assert.fail(message),
  });
  return { ui, observer, observed, resolves: () => resolves };
}

test('native leader/civ identity colors exactly match all 63 Map View pairs, including reused slots', () => {
  const { ctx } = fixture(), { ui } = colorUiFixture(ctx), node = colorElement(0, true);
  node.setAttribute('bg-color', 'purple');
  node.setAttribute('fg-color', 'white');
  for (let owner = 0; owner < 63; owner++) {
    node.owner = owner;
    ui.sync(node);
    const colors = ctx.ownerColors(owner);
    assert.equal(node.style.getPropertyValue('--player-color-primary'), colors.primaryCss);
    assert.equal(node.style.getPropertyValue('--player-color-secondary'), colors.secondaryCss);
    assert.equal(node.getAttribute('bg-color'), colors.primaryCss);
    assert.equal(node.getAttribute('fg-color'), 'white', 'readable native foregrounds are preserved');
    assert.equal(node.style.getPropertyPriority('--player-color-primary'), 'important');
  }
});

test('native recolors are reapplied without self-mutation loops and restore native/minor/save-load styling', () => {
  const { ctx } = fixture(), manager = colorUiFixture(ctx), node = colorElement(0, true);
  node.style.setProperty('--player-color-primary', 'purple');
  node.style.setProperty('--player-color-secondary', 'gold', 'important');
  node.setAttribute('bg-color', 'purple');
  manager.ui.sync(node);
  const resolves = manager.resolves();
  manager.observer.callback([{ target: node }, { target: node }]);
  assert.equal(manager.resolves(), resolves, 'own style mutations do not rescan or resolve again');
  node.style.setProperty('--player-color-primary', 'violet');
  node.setAttribute('bg-color', 'violet');
  manager.observer.callback([{ target: node }]);
  assert.equal(node.style.getPropertyValue('--player-color-primary'), ctx.ownerColors(0).primaryCss);
  assert.equal(node.getAttribute('bg-color'), ctx.ownerColors(0).primaryCss);
  node.mode = 'save-load';
  manager.ui.sync(node);
  assert.equal(node.style.getPropertyValue('--player-color-primary'), 'violet', 'latest native source is retained');
  assert.equal(node.style.getPropertyPriority('--player-color-primary'), '');
  assert.equal(node.style.getPropertyValue('--player-color-secondary'), 'gold');
  assert.equal(node.style.getPropertyPriority('--player-color-secondary'), 'important');
  assert.equal(node.getAttribute('bg-color'), 'violet');
  assert.equal(node.style.getPropertyValue('--player-color-primary-text'), '');
  node.mode = 'normal'; manager.ui.sync(node);
  node.owner = 63; manager.ui.sync(node);
  assert.equal(node.style.getPropertyValue('--player-color-primary'), 'violet', 'independent owners restore native styling');
  const unrelated = colorElement(undefined);
  manager.ui.sync(unrelated);
  assert.equal(manager.observed.has(unrelated), false, 'neutral controls are never watched or recolored');
});

test('Gameface styles without getPropertyPriority apply Map View colors and restore native priorities', () => {
  const { ctx } = fixture(), manager = colorUiFixture(ctx), node = colorElement(2, true);
  node.style.setProperty('--player-color-primary', 'purple', 'important');
  node.style.setProperty('--player-color-secondary', 'gold');
  node.setAttribute('bg-color', 'purple');
  delete node.style.getPropertyPriority;
  manager.ui.sync(node);
  assert.equal(node.style.getPropertyValue('--player-color-primary'), ctx.ownerColors(2).primaryCss);
  assert.equal(node.getAttribute('bg-color'), ctx.ownerColors(2).primaryCss);
  const resolves = manager.resolves();
  manager.observer.callback([{ target: node }]);
  assert.equal(manager.resolves(), resolves);
  node.style.setProperty('--player-color-secondary', 'violet', 'important');
  manager.observer.callback([{ target: node }]);
  assert.equal(node.style.getPropertyValue('--player-color-secondary'), ctx.ownerColors(2).secondaryCss);
  node.mode = 'save-load'; manager.ui.sync(node);
  assert.match(node.style.cssText, /--player-color-primary:purple !important;/);
  assert.match(node.style.cssText, /--player-color-secondary:violet !important;/);
  assert.equal(node.getAttribute('bg-color'), 'purple');
});

test('actual diplomacy panels and deferred frame tints follow local and selected map colors without recoloring neutral frames', () => {
  const { ctx } = fixture();
  ctx.GameContext = { localPlayerID: 0 };
  ctx.DiplomacyManager = { selectedPlayerID: 2 };
  vm.runInContext(slice('civUiIconOwner'), ctx);
  const manager = colorUiFixture(ctx, node => ctx.civUiIconOwner(node));
  const node = (tag, parentElement = null, identity = '') => {
    const element = colorElement(undefined);
    element.parentElement = parentElement;
    element.matches = selector => selector.split(',').some(part => part.trim() === tag || identity && part.trim() === identity);
    return element;
  };
  const local = node('panel-player-diplomacy-actions'), other = node('panel-other-player-diplomacy-actions');
  const localTint = node('div', local, '.subsystem-frame__diplo-tint');
  const otherTint = node('div', other, '.subsystem-frame__diplo-tint');
  const localSymbol = node('div', local, '#panel-diplomacy-actions__civ-symbol');
  const shadowTint = node('div', null, '.subsystem-frame__diplo-tint');
  shadowTint.getRootNode = () => ({ host: other });
  for (const element of [local, other, localTint, otherTint, localSymbol, shadowTint]) manager.ui.sync(element);
  for (const element of [local, localTint, localSymbol]) {
    assert.equal(element.style.getPropertyValue('--player-color-primary'), ctx.ownerColors(0).primaryCss);
  }
  for (const element of [other, otherTint, shadowTint]) {
    assert.equal(element.style.getPropertyValue('--player-color-primary'), ctx.ownerColors(2).primaryCss);
  }
  assert.equal(localTint.style.getPropertyValue('fxs-background-image-tint'), ctx.ownerColors(0).primaryCss);
  assert.equal(otherTint.style.getPropertyValue('fxs-background-image-tint'), ctx.ownerColors(2).primaryCss);
  assert.equal(local.style.getPropertyValue('fxs-background-image-tint'), '', 'only the native frame tint surface is tinted');
  delete otherTint.style.getPropertyPriority;
  otherTint.style.setProperty('fxs-background-image-tint', 'violet', 'important');
  manager.observer.callback([{ target: otherTint }]);
  assert.equal(otherTint.style.getPropertyValue('fxs-background-image-tint'), ctx.ownerColors(2).primaryCss);
  const resolves = manager.resolves();
  manager.observer.callback([{ target: otherTint }]);
  assert.equal(manager.resolves(), resolves, 'our tint writes cannot feed a mutation loop');
  ctx.DiplomacyManager.selectedPlayerID = 5;
  manager.ui.sync(otherTint); manager.ui.sync(localTint);
  assert.equal(otherTint.style.getPropertyValue('fxs-background-image-tint'), ctx.ownerColors(5).primaryCss);
  assert.equal(localTint.style.getPropertyValue('fxs-background-image-tint'), ctx.ownerColors(0).primaryCss);
  ctx.DiplomacyManager.selectedPlayerID = 63; manager.ui.sync(otherTint);
  assert.match(otherTint.style.cssText, /fxs-background-image-tint:violet !important;/);
  localTint.mode = 'save-load'; manager.ui.sync(localTint);
  assert.equal(localTint.style.getPropertyValue('fxs-background-image-tint'), '');
  const neutral = node('div');
  neutral.style.setProperty('fxs-background-image-tint', 'purple');
  manager.ui.sync(neutral);
  assert.equal(manager.observed.has(neutral), false);
  assert.equal(neutral.style.getPropertyValue('fxs-background-image-tint'), 'purple');
});

test('native UI installation caches contrast variants but refreshes changed civilization and subject jerseys', () => {
  const { ctx, identities } = fixture(), inputs = [];
  const body = colorElement(undefined), ribbon = colorElement(1), minor = colorElement(63);
  body.matches = selector => selector.includes('body');
  body.childNodes = [ribbon, minor]; ribbon.childNodes = []; minor.childNodes = [];
  minor.style.setProperty('--player-color-primary', 'purple');
  ctx.UI.Color = { createPlayerColorVariants(input) {
    inputs.push(input);
    return { isPrimaryLighter: true,
      primaryColor: { moreColor: '#ffaaaa', textColor: '#ffffff', accentColor: '#ff8888' },
      secondaryColor: { moreColor: '#aa5555', textColor: '#ffffff', accentColor: '#ffaaaa' } };
  } };
  Object.assign(ctx, {
    document: { body }, GameContext: { localPlayerID: 0 },
    Players: { get: owner => ({ isMajor: owner >= 0 && owner < 63 }) },
    CivColorUi, CivIconUi: class { owns() { return false; } sync() {} },
    MutationObserver: class { observe() {} },
    civUiObserver: null, civUiRescan: null, CIV_UI_ATTRIBUTES: [], civUiNameScope: () => false,
    civUiReplacements: () => [{}], civUiMode: () => 'normal', isMapDom: () => false,
    civUiIconOwner: node => node.owner, civUiDiplomacyMode: () => false, nativeWarUiReplacements: () => [],
    scheduleCivUiRescan() {}, err: message => assert.fail(message),
  });
  vm.runInContext(slice('installCivNameUiOverrides'), ctx);
  ctx.installCivNameUiOverrides();
  for (const [owner, node] of [[0, body], [1, ribbon]]) {
    const pair = ctx.ownerColors(owner);
    assert.equal(node.style.getPropertyValue('--player-color-primary'), pair.primaryCss);
    assert.equal(node.style.getPropertyValue('--player-color-secondary'), pair.secondaryCss);
    assert.deepEqual(Object.values(inputs[owner].primaryColor), [...pair.primary, 1]);
    assert.deepEqual(Object.values(inputs[owner].secondaryColor), [...pair.secondary, 1]);
  }
  assert.equal(minor.style.getPropertyValue('--player-color-primary'), 'purple');
  ctx.civUiRescan();
  assert.equal(inputs.length, 2, 'rescans reuse variants and never generate major-player colors for independents');
  identities.get(1)[5] = 'CIVILIZATION_PRUSSIA'; ctx.pos++; ctx.ownerColorCache.clear();
  ctx.civUiRescan();
  assert.equal(inputs.length, 3, 'a changed country gets new contrast variants');
  assert.equal(ribbon.style.getPropertyValue('--player-color-primary'), 'rgb(0,49,83)');
  identities.get(1)[12] = 0; ctx.ownerColorCache.clear();
  ctx.civUiRescan();
  assert.equal(inputs.length, 4, 'subjugation refreshes a previously cached native ribbon');
  assert.equal(ribbon.style.getPropertyValue('--player-color-primary'), body.style.getPropertyValue('--player-color-primary'));
});

test('native unit flag glyph tint follows every unit owner without recoloring health/frame surfaces', () => {
  const { ctx } = fixture();
  ctx.GameContext = { localPlayerID: 0 };
  ctx.ComponentID = { fromString: value => ({ owner: Number(value.split(':')[0]) }) };
  vm.runInContext(slice('civUiIconOwner'), ctx);
  let notify;
  const colors = new CivColorUi({
    MutationObserver: class { constructor(fn) { notify = fn; } observe() {} },
    scopeMode: node => node.mode, resolveOwner: node => ctx.civUiIconOwner(node),
    resolveColors: () => null,
    resolveUnitColor: owner => ctx.ownerColors(owner).secondaryCss,
    reportError: assert.fail,
  });
  const flag = colorElement(undefined), glyph = colorElement(undefined), health = colorElement(undefined);
  flag.setAttribute('unit-id', '1:7'); glyph.parentElement = health.parentElement = flag;
  glyph.matches = selector => selector.split(',').some(part => part.trim() === '.unit-flag__icon');
  for (const node of [glyph, health, flag]) node.style.setProperty('fxs-background-image-tint', '#eeeeee');
  colors.sync(glyph); colors.sync(health); colors.sync(flag);
  assert.equal(glyph.style.getPropertyValue('fxs-background-image-tint'), ctx.ownerColors(1).secondaryCss);
  assert.equal(health.style.getPropertyValue('fxs-background-image-tint'), '#eeeeee');
  assert.equal(flag.style.getPropertyValue('fxs-background-image-tint'), '#eeeeee');
  assert.equal(glyph.style.getPropertyValue('--player-color-primary'), '', 'only the glyph tint changes');
  glyph.style.setProperty('fxs-background-image-tint', '#cccccc');
  notify([{ target: glyph }]);
  assert.equal(glyph.style.getPropertyValue('fxs-background-image-tint'), ctx.ownerColors(1).secondaryCss);
  flag.setAttribute('unit-id', '0:8'); colors.sync(glyph);
  assert.equal(glyph.style.getPropertyValue('fxs-background-image-tint'), ctx.ownerColors(0).secondaryCss, 'local units also use their contrasting owner color');
  flag.setAttribute('unit-id', '2:9'); colors.sync(glyph);
  assert.equal(glyph.style.getPropertyValue('fxs-background-image-tint'), ctx.ownerColors(2).secondaryCss);
  glyph.mode = 'save-load'; colors.sync(glyph);
  assert.equal(glyph.style.getPropertyValue('fxs-background-image-tint'), '#cccccc');
});
