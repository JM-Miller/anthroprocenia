import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFile } from 'node:fs/promises';
import vm from 'node:vm';

const playback = await readFile(new URL('../anthroprocenia/ui/map/anthroprocenia-playback.js', import.meta.url), 'utf8');
const recorder = await readFile(new URL('../anthroprocenia/ui/history/anthroprocenia-recorder.js', import.meta.url), 'utf8');
function slice(source, name) {
  const start = source.indexOf(`function ${name}(`);
  assert.ok(start >= 0);
  let depth = 0, end = source.indexOf('{', start);
  for (; end < source.length; end++) {
    if (source[end] === '{') depth++;
    else if (source[end] === '}' && --depth === 0) break;
  }
  return source.slice(start, end + 1);
}

test('movement captures coalesce event bursts within a bounded delay and retain resolved-turn bookkeeping', () => {
  const callbacks = [], captures = [];
  const ctx = vm.createContext({
    started: true, lastTurnRecorded: 6, Game: { age: 0, turn: 8 },
    localRecordingTurn: () => true, frameIndex: () => 1, window: { AnthroproceniaReplay: { isVisible: () => true } },
    setTimeout: (callback, delay) => { assert.equal(delay, 250); callbacks.push(callback); return callbacks.length; },
    record: turn => { captures.push(turn); ctx.lastTurnRecorded = turn; },
    err: message => assert.fail(message),
  });
  vm.runInContext(recorder.slice(recorder.indexOf('const MID_TURN_RECORD_DELAY_MS'), recorder.indexOf('window.AnthroproceniaRequestCapture')), ctx);
  ctx.scheduleMidTurnRecord(); ctx.scheduleMidTurnRecord();
  assert.equal(callbacks.length, 1); callbacks.shift()();
  assert.deepEqual(captures, [8]); assert.equal(ctx.lastTurnRecorded, 6);
  ctx.scheduleMidTurnRecord(); callbacks.shift()();
  assert.deepEqual(captures, [8, 8]);
});

test('recorded defense health is bounded and a missing native API reports once without losing settlements', () => {
  const errors = [], districts = { getDistrictHealth: () => 25, getDistrictMaxHealth: () => 100 };
  const ctx = vm.createContext({ Players: { get: () => ({ Districts: districts }) }, err: message => errors.push(message) });
  vm.runInContext("let cityDefenseApiWarned = false;\n" + slice(recorder, 'cityDefenseHealth'), ctx);
  const city = { owner: 0, location: { x: 1, y: 1 } };
  assert.deepEqual([...ctx.cityDefenseHealth(city)], [25, 100]);
  districts.getDistrictHealth = () => 150;
  assert.deepEqual([...ctx.cityDefenseHealth(city)], [100, 100]);
  districts.getDistrictHealth = undefined;
  assert.equal(ctx.cityDefenseHealth(city), null); assert.equal(ctx.cityDefenseHealth(city), null);
  assert.equal(errors.length, 1);
});
test('AI processing stops decorative simulation and scene rebuilds without destroying the walking scene', () => {
  const world = {}, scene = {}, tasks = [];
  let redraws = 0;
  const ctx = vm.createContext({
    townInterturn: { active: true, timer: 0 }, mapVisible: true,
    lastMapInputTs: 0, syncToLatestCapture: () => false,
    townRender: { pending: false }, syncTownVisibility() {}, syncRiverDeltas() {},
    setTimeout: fn => { tasks.push(fn); return tasks.length; }, redraw: () => redraws++,
    peopleLoop: 1, syncCrowdVisibility() {}, peopleActive: () => true,
    townLayer: scene, peopleSvg: {}, townWorld: world, peopleLast: 0, nowMs: () => 123,
    stopPeople: () => assert.fail('must retain walkers across AI processing'),
    syncMapLabelVisibility() {}, terrainMarkerPaths: new Map(), unitDom: {}, dotDom: {}, wonDom: {},
    townscapeActive: () => true, bgLayer: { el: {} }, columnShiftMarkersStale: false, fogMarkersStale: false,
    ensureTownscapeLayer: () => assert.fail('must not rebuild decorative scene between turns'),
    LeaderModelManager: {},
  });
  vm.runInContext(['setTownInterturn', 'peopleTick', 'syncTownscapes'].map(name => slice(playback, name)).join('\n'), ctx);
  ctx.peopleTick(); ctx.syncTownscapes();
  assert.equal(ctx.peopleLoop, 0);
  assert.equal(ctx.peopleLast, 123);
  assert.equal(ctx.townWorld, world); assert.equal(ctx.townLayer, scene);
  assert.equal(tasks.length, 0, 'no busy animation or polling loop during AI processing');
  ctx.setTownInterturn(false); ctx.setTownInterturn(false);
  assert.equal(tasks.length, 1, 'resume rebuilds coalesce and yield to native turn activation');
  tasks.shift()();
  assert.equal(redraws, 1);
  ctx.setTownInterturn(false); ctx.setTownInterturn(true);
  tasks.shift()();
  assert.equal(redraws, 1, 'a stale callback cannot restart the scene during another interturn');
  assert.match(playback, /engine.on\('LocalPlayerTurnEnd', \(\) => setTownInterturn\(true\)\)/);
  assert.match(playback, /engine.on\('LocalPlayerTurnBegin', \(\) => setTownInterturn\(false\)\)/);
});
test('age end, victory and local defeat resume replay animation without waiting for another local turn', () => {
  const handlers = new Map(), states = [];
  const ctx = vm.createContext({
    engine: { on: (name, fn) => handlers.set(name, fn) },
    GameContext: { localPlayerID: 7 }, setTownInterturn: active => states.push(active),
  });
  vm.runInContext(playback.slice(playback.indexOf("engine.on('LocalPlayerTurnEnd'"), playback.indexOf('let townLayer =')), ctx);
  handlers.get('PlayerDefeat')({ player: 3 });
  assert.deepEqual(states, [], 'a rival defeat must not restart work during AI turns');
  handlers.get('PlayerDefeat')({ playerId: 7 });
  handlers.get('GameAgeEnded')();
  handlers.get('TeamVictory')();
  assert.deepEqual(states, [false, false, false]);
});
test('pending provisional capture is canceled at turn begin while the resolved previous turn is still recorded', () => {
  const calls = [], canceled = [];
  const ctx = vm.createContext({
    started: true, midTurnTimer: 9, clearTimeout: id => canceled.push(id), recordingScope: null,
    Game: { turn: 8 }, lastTurnRecorded: 6, record: (turn, snap) => calls.push([turn, snap]),
    err: e => assert.fail(e),
  });
  vm.runInContext(slice(recorder, 'onTurnBegin'), ctx);
  ctx.onTurnBegin();
  assert.deepEqual(canceled, [9]);
  assert.deepEqual(calls, [[7, false]]);
  assert.equal(ctx.midTurnTimer, 0);
});
test('provisional scan rechecks view visibility when its delayed timer fires', () => {
  const tasks = [];
  let visible = true, captures = 0;
  const ctx = vm.createContext({
    started: true, midTurnTimer: 0, MID_TURN_RECORD_DELAY_MS: 250, midTurnDelayMs: 250,
    localRecordingTurn: () => true, window: { AnthroproceniaReplay: { isVisible: () => visible } },
    setTimeout: fn => { tasks.push(fn); return 1; }, Game: { turn: 8, age: 0 },
    frameIndex: () => 0, lastTurnRecorded: 6, record: () => captures++, err: e => assert.fail(e),
  });
  vm.runInContext(slice(recorder, 'scheduleMidTurnRecord'), ctx);
  ctx.scheduleMidTurnRecord();
  visible = false; tasks.shift()();
  assert.equal(captures, 0);
  visible = true; ctx.scheduleMidTurnRecord(); tasks.shift()();
  assert.equal(captures, 1);
  assert.equal(ctx.lastTurnRecorded, 6);
});
test('expensive captures back off by four times scan duration, bounded at five seconds', () => {
  let clock = 0, cost = 1000;
  const tasks = [], delays = [];
  const ctx = vm.createContext({
    Date: { now: () => clock }, started: true, midTurnTimer: 0,
    MID_TURN_RECORD_DELAY_MS: 250, midTurnDelayMs: 250,
    localRecordingTurn: () => true, window: { AnthroproceniaReplay: { isVisible: () => true } },
    setTimeout: (fn, ms) => { tasks.push(fn); delays.push(ms); return 1; },
    Game: { turn: 8, age: 0 }, frameIndex: () => 0, lastTurnRecorded: 6,
    record: () => { clock += cost; }, err: e => assert.fail(e),
  });
  vm.runInContext(slice(recorder, 'scheduleMidTurnRecord'), ctx);
  for (let i = 0; i < 100; i++) ctx.scheduleMidTurnRecord();
  assert.equal(tasks.length, 1);
  tasks.shift()();
  ctx.scheduleMidTurnRecord();
  assert.deepEqual(delays, [250, 4000]);
  cost = 2000; tasks.shift()();
  ctx.scheduleMidTurnRecord(); assert.equal(delays.at(-1), 5000);
  cost = 0; tasks.shift()();
  ctx.scheduleMidTurnRecord(); assert.equal(delays.at(-1), 250);
});

  test('mouse bursts perform one hover/path update per frame and cancel stale work on exit', t => {
    const frames = new Map(), hovers = [], paths = [];
    let sequence = 0;
    const ctx = vm.createContext({
      mapHoverFrame: 0, mapHoverEvent: null, mapVisible: true, pathPreview: { active: true },
      requestAnimationFrame(fn) { const id = ++sequence; frames.set(id, fn); return id; },
      cancelAnimationFrame(id) { frames.delete(id); },
      updatePathPreviewAt: (x, y) => paths.push([x, y]), onMapHover: e => hovers.push(e),
    });
    vm.runInContext(['queueMapHover', 'cancelMapHover'].map(name => slice(playback, name)).join('\n'), ctx);
    for (let i = 0; i < 100; i++) ctx.queueMapHover({ clientX: i, clientY: i + 1, target: 'world' });
    assert.equal(frames.size, 1);
    const [id, fn] = frames.entries().next().value; frames.delete(id); fn();
    assert.deepEqual(paths, [[99, 100]]);
    assert.equal(hovers.length, 1);
    ctx.queueMapHover({ clientX: 0, clientY: 0 }); ctx.cancelMapHover();
    assert.equal(frames.size, 0);
    assert.equal(hovers.length, 1);
    t.diagnostic('100 pointer events -> 1 hover and 1 path query (99% fewer burst updates)');
  });

  test('only held right-click on a visible native attack target draws; release clears even before queued hover', () => {
    let queries = 0, visible = true;
    const state = { key: '', held: false }, routePaths = {};
    for (const k of ['atk', 'atkUnder', 'atkHead']) routePaths[k] = { attrs: {}, setAttribute(k,v) { this.attrs[k] = v; } };
    const ctx = vm.createContext({ attackArrowState: state, routePaths, mapVisible: true, frames: [1], pos: 0,
      InterfaceMode: { getCurrent: () => 'INTERFACEMODE_UNIT_SELECTED' }, unitHighlightState: { revision: 1 },
      basePos: [0,1,2].map(x => ({ x: x * 20, y: 0 })), hexW: 20, hexH: 16, viewZoom: 1, mapPxW: 200,
      GameContext: { localPlayerID: 0 }, UI: { Player: { getHeadSelectedUnit: () => 1 } }, ComponentID: { toLogString: String },
      Units: { get: () => ({ owner: 0, location: { x: 0 }, Combat: { attacksRemaining: 1 }, Movement: { movementMovesRemaining: 2 } }),
        getReachableTargets() { queries++; return [2]; } },
      GameplayMap: { getIndexFromLocation: p => p.x, getLocationFromIndex: x => ({x,y:0}), getRevealedState: () => visible ? 2 : 1 },
      RevealedStates: {VISIBLE: 2}, gameOverlayActive: () => false, cmdRightActive: () => false, expansionWorldTarget: () => true,
      pointInRect: () => true, measureArea: () => ({}), overControlPanels: () => false, hexAt: x => x, err: assert.fail,
    });
    vm.runInContext(['clearAttackArrow','endAttackAim','beginAttackAim','updateAttackArrow'].map(n => slice(playback,n)).join('\n'),ctx);
    ctx.updateAttackArrow(2); assert.equal(queries, 0);
    ctx.beginAttackAim(1,0,{}); assert.equal(state.key, '');
    ctx.updateAttackArrow(2); assert.equal(state.key, '1|2'); assert.ok(routePaths.atk.attrs.d);
    visible = false; ctx.updateAttackArrow(2); assert.equal(routePaths.atk.attrs.d, '');
    visible = true; ctx.updateAttackArrow(2); assert.equal(queries, 1, 'one native range lookup per revision/gesture');
    const initialGeometry = routePaths.atkHead.attrs.d;
    for (const zoom of [2,10,50]) {
      ctx.viewZoom = zoom;
      ctx.updateAttackArrow(2);
      assert.ok(Number(routePaths.atk.attrs['stroke-width']) * zoom <= 1.2);
      assert.ok(Number(routePaths.atkUnder.attrs['stroke-width']) * zoom <= 2.04);
      const points = [...routePaths.atkHead.attrs.d.matchAll(/[-\d.]+/g)].map(m => Number(m[0]));
      assert.ok(Math.hypot(points[0]-points[2],points[1]-points[3])*zoom <= 8.2 + zoom*.15,
        'arrowhead remains small in screen space, including coordinate rounding');
    }
    assert.notEqual(routePaths.atkHead.attrs.d,initialGeometry,'zoom invalidates cached arrowhead geometry');
    assert.equal(queries,1,'zoom-only redraw does not repeat native attack-target queries');
    ctx.endAttackAim(); ctx.updateAttackArrow(2);
    assert.ok(Object.values(routePaths).every(p => p.attrs.d === '')); assert.equal(queries, 1);
  });

  test('Move To preview tracks hovered destinations without dragging and invalidates on cancel', () => {
    let mode = 'INTERFACEMODE_MOVE_TO', queries = 0, paints = 0;
    const id = { owner: 0, id: 1 }, p = { active: false };
    const ctx = vm.createContext({
      pathPreview: p, mapVisible: true, InterfaceMode: { getCurrent: () => mode },
      selectedLocalUnit: () => id, pointInRect: () => true, measureArea: () => ({}),
      overControlPanels: () => false, hexAt: x => x,
      Units: { getPathTo: () => { queries++; return { plots: [0, 1], turns: [0, 1] }; } },
      GameplayMap: { getLocationFromIndex: x => ({ x, y: 0 }) },
      renderPathPreview: () => paints++, hidePathPreview() {}, err: assert.fail,
    });
    vm.runInContext(['startPathPreview', 'updatePathPreviewAt', 'stopPathPreview'].map(name => slice(playback, name)).join('\n'), ctx);
    ctx.startPathPreview(1, 0);
    assert.equal(p.mode, 'button'); assert.equal(p.active, true); assert.equal(queries, 1);
    ctx.updatePathPreviewAt(1, 0); assert.equal(queries, 1, 'same destination does not recompute native pathfinding');
    ctx.updatePathPreviewAt(2, 0); assert.equal(queries, 2); assert.equal(paints, 3);
    ctx.stopPathPreview(); assert.equal(p.active, false); assert.equal(p.plots, null);
    mode = 'INTERFACEMODE_UNIT_SELECTED'; ctx.startPathPreview(3, 0);
    assert.equal(p.mode, 'drag', 'right-drag retains the same native path preview');
  });

  test('right gesture release, Escape, cancellation and lost focus clear attack geometry synchronously', () => {
    const handlers = {}, listen = (name, fn) => { handlers[name] = fn; };
    const state = {}, routePaths = {};
    for (const k of ['atk', 'atkUnder', 'atkHead']) routePaths[k] = { setAttribute(k,v) { this[k] = v; } };
    const ctx = vm.createContext({ window: { addEventListener: listen }, document: { hidden: true, addEventListener: listen },
      routePaths, attackArrowState: state, pathPreview: { mode: 'button' }, stopPathPreview() { assert.fail('Move To stays active'); } });
    vm.runInContext(['clearAttackArrow','endAttackAim','releaseRightPreview','installRightPreviewCleanup'].map(n => slice(playback,n)).join('\n'),ctx);
    ctx.installRightPreviewCleanup();
    for (const event of ['pointerup','mouseup','pointercancel','lostpointercapture','blur','keydown','mouseleave','visibilitychange']) {
      state.key = '1|2'; state.held = true;
      Object.values(routePaths).forEach(p => { p.d = 'arrow'; });
      handlers[event]({ button: 2, key: 'Escape' });
      assert.equal(state.held, false, event); assert.ok(Object.values(routePaths).every(p => p.d === ''), event);
    }
  });

  test('directional motion is opt-in to normal motion and only animates populated paths', () => {
    let css;
    const ctx = vm.createContext({ document: { getElementById: () => null, createElement: () => ({}),
      head: { appendChild(style) { css = style.textContent; } } } });
    vm.runInContext(slice(playback, 'ensureArrowStyle'), ctx); ctx.ensureArrowStyle();
    assert.match(css, /@media \(prefers-reduced-motion:no-preference\)\s*\{[^}]*\}\s*\.anthro-direction-flow\[d\]:not\(\[d=""\]\)/);
    assert.match(css, /stroke-dashoffset:-9/);
  });

test('movement preview reuses turn badges while panning and hides surplus badges on shorter paths', () => {
  let created = 0;
  const node = () => ({ style: {}, attrs: {}, children: [],
    setAttribute(k, v) { this.attrs[k] = v; }, getAttribute(k) { return this.attrs[k]; },
    appendChild(child) { this.children.push(child); } });
  const p = { active: true, dest: 2, plots: [0, 1, 2], turns: [0, 1, 2],
    svg: node(), under: node(), line: node(), arrows: node(), badges: node(), badgeNodes: [] };
  const ctx = vm.createContext({
    pathPreview: p, mapVisible: true, basePos: [{ x: 0, y: 0 }, { x: 10, y: 0 }, { x: 20, y: 0 }],
    hexW: 10, hexH: 10, viewZoom: 1, viewAspectY: 1, layoutCols: 3,
    mapX: 0, mapY: 0, mapPanX: 0, mapPanY: 0, window: { innerWidth: 100, innerHeight: 100 },
    unwrapPathPoints: points => points, mapToScreen: (x, y) => ({ x: x + ctx.mapPanX, y }),
    pathTurnLabels: plots => plots.slice(1).map((_, i) => ({ i: i + 1, turn: i + 1 })),
    ensurePathPreview() {}, hidePathPreview() {}, sizeScreenSvg() {},
    document: { createElement() { created++; return node(); } },
  });
  vm.runInContext(slice(playback, 'renderPathPreview'), ctx);
  ctx.renderPathPreview(); assert.equal(created, 2);
  const first = p.badgeNodes[0], initial = first.style.cssText;
  ctx.mapPanX = 5; ctx.renderPathPreview();
  assert.equal(created, 2); assert.equal(p.badgeNodes[0], first);
  assert.notEqual(first.style.cssText, initial, 'retained badges follow the camera');
  p.dest = 1; p.plots = [0, 1]; p.turns = [0, 1];
  ctx.renderPathPreview();
  assert.equal(created, 2); assert.equal(p.badgeNodes[1].style.display, 'none');
  p.svg.style.display = 'none'; ctx.renderPathPreview();
  assert.equal(p.svg.style.display, 'block', 'cached geometry can be restored after temporarily hiding the preview');
});
