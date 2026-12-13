import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFile } from 'node:fs/promises';
import vm from 'node:vm';
import { allianceGroups, treatyPairs, treatyArrowPaths, movementSegments, movementArrowPaths, wrappedSegments } from '../anthroprocenia/ui/map/anthroprocenia-diplomatic-map.js';
import { collectOccupationCities, updateOccupationState, occupationTileStyle } from '../anthroprocenia/ui/map/anthroprocenia-occupation.js';

test('alliance colors group mutual allies without combining enemies through an intermediary', () => {
  assert.deepEqual(allianceGroups(new Map([['0,1', 3], ['0,2', 3], ['1,2', 3], ['2,3', 3], ['0,3', 4]])), [[0, 1, 2]]);
  assert.deepEqual(allianceGroups(new Map([['0,1', 3], ['1,2', 3], ['0,2', 4], ['3,4', 3]])), [[0, 1], [3, 4]]);
});

test('active treaties deduplicate both participants, exclude wars and secret third-party agreements', () => {
  const rel = new Map([['0,1', 0], ['0,2', 4], ['1,2', 3], ['2,3', 0]]);
  const event = (a, b, extra = {}) => ({ initialPlayer: a, targetPlayer: b, actionGroup: 7, ...extra });
  assert.deepEqual(treatyPairs([event(0, 1), event(1, 0), event(0, 2),
    event(2, 3, { hidden: true }), event(0, 1, { actionGroup: 8 })], 7, rel, 0), [[0, 1], [1, 2]]);
  assert.deepEqual(treatyPairs([], 7, new Map([['0,1', 0]]), 0), [], 'expired treaty is absent on the next frame');
});

test('treaty borders get three separate parallel arrows, excluding fog and unrelated borders', () => {
  const frame = new Map([[0, 0], [1, 8], [2, 16]]), neighbors = [[1], [0, 2], [1]];
  const positions = [{ x: 0, y: 0 }, { x: 30, y: 0 }, { x: 60, y: 0 }];
  const paths = treatyArrowPaths(frame, neighbors, positions, [2, 2, 2], [[0, 1]], 30, 26, 120);
  assert.equal((paths.shafts.match(/M/g) || []).length, 3);
  assert.equal((paths.heads.match(/Z/g) || []).length, 3);
  const lanes = [...paths.shafts.matchAll(/M[^,]+,([^L]+)/g)].map(match => Number(match[1]));
  assert.equal(new Set(lanes).size, 3);
  assert.deepEqual(treatyArrowPaths(frame, neighbors, positions, [2, 0, 2], [[0, 1]], 30, 26, 120), { shafts: '', heads: '' });
});

test('previous movement follows every recorded bend and loop without inventing skipped tiles', () => {
  const neighbors = [[1], [0, 2], [1, 3], [2]];
  assert.deepEqual(movementSegments([0, 1, 2, 1, 0], neighbors), [[0, 1], [1, 2], [2, 1], [1, 0]]);
  assert.deepEqual(movementSegments([0, 3], neighbors), [], 'legacy multi-tile chords and teleports are not actual routes');
  assert.deepEqual(movementSegments([0, 1, 2, 3], neighbors, [2, 2, 0, 2]), [[0, 1]]);
});

test('observed movement and treaty arrows cross the map seam without a world-spanning chord', () => {
  assert.deepEqual(wrappedSegments([15, 10], [285, 20], 300), [[[15, 10], [0, 15]], [[300, 15], [285, 20]]]);
  assert.deepEqual(wrappedSegments([0, 10], [300, 20], 300), [[[0, 10], [0, 20]], [[300, 10], [300, 20]]]);
  assert.deepEqual(wrappedSegments([15, 10], [303, 20], 300), [[[15, 10], [3, 20]]]);
  const positions = [{ x: 0, y: 0 }, { x: 270, y: 0 }], neighbors = [[1], [0]];
  const unit = [1, 0, 0, 100, 0]; unit[9] = [0, 1];
  const movement = movementArrowPaths([unit], neighbors, positions, [2, 2], 30, 26, 300);
  assert.equal((movement.shafts.match(/M/g) || []).length, 2);
  assert.equal((movement.heads.match(/Z/g) || []).length, 1);
  const seamDestination = movementArrowPaths([unit], neighbors, [{ x: 0, y: 0 }, { x: 285, y: 0 }], [2, 2], 30, 26, 300);
  assert.equal((seamDestination.heads.match(/Z/g) || []).length, 2);
  assert.ok(seamDestination.heads.includes('M300.0,13.0') && seamDestination.heads.includes('M0.0,13.0'));
  const treaty = treatyArrowPaths(new Map([[0, 0], [1, 8]]), neighbors, positions, [2, 2], [[0, 1]], 30, 26, 300);
  assert.equal((treaty.shafts.match(/M/g) || []).length, 6);
  assert.equal((treaty.heads.match(/Z/g) || []).length, 3);
  const seamTreaty = treatyArrowPaths(new Map([[0, 0], [1, 8]]), neighbors, [{ x: 0, y: 0 }, { x: 285, y: 0 }], [2, 2], [[0, 1]], 30, 26, 300);
  assert.equal((seamTreaty.heads.match(/Z/g) || []).length, 5);
  for (const segment of seamTreaty.shafts.matchAll(/M([-\d.]+),[-\d.]+L([-\d.]+),[-\d.]+/g)) {
    assert.ok(Math.abs(Number(segment[2]) - Number(segment[1])) <= 30);
  }
});

test('movement arrowheads stay delicate at high zoom without dropping any recorded path segment', () => {
  const unit = [2,0,0,100,0]; unit[9] = [0,1,2];
  for (const zoom of [1,10,50]) {
    const paths = movementArrowPaths([unit],[[1],[0,2],[1]],[{x:0,y:0},{x:30,y:0},{x:60,y:0}],
      [2,2,2],30,26,300,zoom);
    assert.equal((paths.shafts.match(/M/g)||[]).length,2);
    assert.equal((paths.heads.match(/Z/g)||[]).length,2);
    for (const triangle of paths.heads.split('Z').filter(Boolean)) {
      const p = [...triangle.matchAll(/[-\d.]+/g)].map(m => Number(m[0]));
      assert.ok(Math.hypot(p[0]-p[2],p[1]-p[3])*zoom <= 7 + zoom*.15);
    }
  }
});

const recorder = await readFile(new URL('../anthroprocenia/ui/history/anthroprocenia-recorder.js', import.meta.url), 'utf8');
const playback = await readFile(new URL('../anthroprocenia/ui/map/anthroprocenia-playback.js', import.meta.url), 'utf8');
function functionSource(name, source = recorder) {
  const start = source.indexOf(`function ${name}(`);
  let depth = 0, end = source.indexOf('{', start);
  for (; end < source.length; end++) {
    if (source[end] === '{') depth++;
    else if (source[end] === '}' && --depth === 0) break;
  }
  return source.slice(start, end + 1);
}

test('fortification capture loads existing effects then rechecks only changed plots, including decay', () => {
  const effects = new Map([[0, [{ effectType: 1 }]], [1, [{ effectType: 2 }]]]);
  const reads = [];
  const ctx = vm.createContext({
    fortificationPlots: null, fortificationAge: null, changedFortPlots: new Set(), scheduleMidTurnRecord() {},
    GameplayMap: { getGridWidth: () => 3, getGridHeight: () => 1, getIndexFromLocation: i => i },
    MapPlotEffects: { getPlotEffects: i => { reads.push(i); return effects.get(i); } },
    GameInfo: { PlotEffects: { lookup: type => ({ PlotEffectType: type === 1 ? 'PLOTEFFECT_UNIT_FORTIFICATIONS' : 'SNOW' }) } },
  });
  vm.runInContext(functionSource('readFortifications') + '\n' + functionSource('recordFortificationChange'), ctx);
  assert.deepEqual([...ctx.readFortifications(1)], [0]);
  reads.length = 0;
  assert.deepEqual([...ctx.readFortifications(1)], [0]); assert.deepEqual(reads, []);
  effects.delete(0); effects.set(2, [{ effectType: 1 }]);
  for (const [location, effectType] of [[0, 1], [1, 2], [2, 1]]) ctx.recordFortificationChange({ location, effectType });
  assert.deepEqual([...ctx.readFortifications(1)], [2]); assert.deepEqual(reads, [0, 2]);
});

test('movement events retain intermediate tiles and readUnits preserves the same-turn saved trail', () => {
  const id = { id: 12 }, unit = { owner: 0, type: 100, location: { plot: 1 } };
  let saved = { u: [0], i: ['0:12'], p: [[0, 1]] };
  const ctx = vm.createContext({
    started: true, lastUnitPlot: new Map([['0:12', 1]]), unitMovementPaths: new Map(),
    pendingTraversals: [], GameContext: { localPlayerID: 0 },
    Units: { get: () => unit },
    GameplayMap: { getIndexFromLocation: location => location.plot, getLocationFromIndex: plot => ({ x: plot, y: 0 }),
      getRevealedState: () => 2, getOwner: () => -1 },
    RevealedStates: { VISIBLE: 2, HIDDEN: 0 }, PlayerIds: { NO_PLAYER: -1 },
    scheduleMidTurnRecord() {}, err: message => assert.fail(message), Game: { turn: 4, age: 1 },
    MAX_PLAYER_ID: 0, Players: { get: () => ({ Units: { getUnitIds: () => [id] }, Diplomacy: { isAtWarWith: () => false } }) },
    frameIndex: () => 0, getCatalog: () => ({ getObject: () => ({ read: () => JSON.stringify(saved) }) }), OBJ_UNITS: 'units',
    unitCombatTurns: new Map(), unitFormationOperations: new Map(), unitStrengthBonusPercent: () => 0,
    unitFormationState: () => 0, unitTypeIndex: () => 0, packUnit: plot => plot, unitHealthPercent: () => 100, readRoutes: () => [],
  });
  vm.runInContext(functionSource('recordUnitMovement') + '\n' + functionSource('readUnits'), ctx);
  unit.location.plot = 3;
  ctx.recordUnitMovement({ unit: id, location: { plot: 2 } });
  ctx.recordUnitMovement({ unit: id, location: { plot: 3 } });
  ctx.recordUnitMovement({ unit: id, path: { plots: [1, 2, 3] } });
  assert.deepEqual(Array.from(ctx.unitMovementPaths.get('0:12')), [1, 2, 3]);
  assert.deepEqual(Array.from(ctx.readUnits(4).p[0]), [0, 1, 2, 3]);
  saved = ctx.readUnits(4); ctx.unitMovementPaths.clear();
  assert.deepEqual(Array.from(ctx.readUnits(4).p[0]), [0, 1, 2, 3], 'reload/re-record does not erase earlier steps');
  unit.location.plot = 1;
  ctx.recordUnitMovement({ unit: id, path: { plots: [3, 2, 3, 2, 1] } });
  assert.deepEqual(Array.from(ctx.readUnits(4).p[0]), [0, 1, 2, 3, 2, 3, 2, 1], 'batched steps retain actual reversals and loops');
});

test('traversal capture records every observed step with event-time hostility toward the tile holder', () => {
  const id = { id: 7 }, unit = { owner: 1, type: 100, location: { plot: 2 } };
  const owners = [0, 1, 0, -1];
  const ctx = vm.createContext({
    started: true, lastUnitPlot: new Map([['1:7', 1]]), unitMovementPaths: new Map(),
    pendingTraversals: [], GameContext: { localPlayerID: 0 },
    Units: { get: () => unit },
    GameplayMap: { getIndexFromLocation: location => location.plot, getLocationFromIndex: plot => ({ x: plot, y: 0 }),
      getRevealedState: () => 2, getOwner: x => owners[x] },
    RevealedStates: { VISIBLE: 2, HIDDEN: 0 }, PlayerIds: { NO_PLAYER: -1 },
    scheduleMidTurnRecord() {}, err: message => assert.fail(message),
    Players: { get: () => ({ Diplomacy: { isAtWarWith: other => other === 0 } }) },
  });
  vm.runInContext(functionSource('recordUnitMovement'), ctx);
  ctx.recordUnitMovement({ unit: id });
  assert.deepEqual(JSON.parse(JSON.stringify(ctx.pendingTraversals)), [
    { localPlayerID: 0, owner: 1, atWar: false, steps: [[1, 2]] },
    { localPlayerID: 0, owner: 1, atWar: true, steps: [[2, 2]] },
  ], 'the unit\'s own tile is never hostile; the invaded tile is marked hostile at event time');
});

test('recorder occupation integration keeps each tile\'s latest occupant and removes marks at peace', () => {
  let war = true, sight = 2;
  const ctx = vm.createContext({
    occupationState: null, pendingTraversals: [{ localPlayerID: 0, owner: 1, atWar: true, steps: [[2, 2]] }],
    Map, Set,
    GameContext: { localPlayerID: 0 }, MAX_PLAYER_ID: 1,
    Players: { get: () => ({ Diplomacy: { isAtWarWith: () => war } }) },
    GameplayMap: { getLocationFromIndex: plot => ({ x: plot, y: 0 }), getRevealedState: () => sight, isWater: () => false },
    RevealedStates: { VISIBLE: 2, HIDDEN: 0 }, prevRelationships: new Map([['0,1', 4]]),
    CityTransferTypes: { BY_INCORPORATE_CITY_STATE: 3 }, collectOccupationCities, updateOccupationState,
  });
  vm.runInContext(functionSource('captureOccupation'), ctx);
  const owners = [0, 1, 0, -1];
  let state = ctx.captureOccupation({}, owners, { u: [0 * 65536 + 1024] });
  assert.deepEqual(state.trails, [[0, 1], [2, 1]], 'standing enemy unit and actual observed step both mark invaded land');
  ctx.pendingTraversals.length = 0;
  state = ctx.captureOccupation({}, owners, { u: [] });
  assert.deepEqual(state.trails, [[0, 1], [2, 1]], 'death does not erase wartime footprints');
  sight = 0;
  state = ctx.captureOccupation({}, owners, { u: [3 * 65536 + 1024] });
  assert.deepEqual(state.trails, [[0, 1], [2, 1]], 'invisible enemy positions do not become observed trails');
  sight = 2;
  state = ctx.captureOccupation({}, owners, { u: [0 * 65536 + 0] });
  assert.deepEqual(state.trails, [[2, 1]], 'the owner\'s returning unit restores its own tile');
  war = false; ctx.prevRelationships.set('0,1', 0);
  state = ctx.captureOccupation({}, owners, { u: [] });
  assert.deepEqual(state.trails, []);
});

test('territory renderer uses original-owner base without altering real ownership, and respects its visibility toggles', () => {
  const index = new Map([[0, { kind: 'occupation', baseOwner: 0, stripeOwners: [1] }]]);
  const ctx = vm.createContext({
    showTerritory: true, showOccupationStripes: true, ownerMeta: () => ({ kind: 'major' }),
    ownerColors: owner => ({ primaryCss: owner === 0 ? '#112244' : '#991122' }),
    isUntintedWater: () => false, isWaterTile: () => false, terrainCss: () => '#abcdef', occupationLocal: 0,
    occupationForPos: () => ({ index }), occupationTileStyle,
  });
  vm.runInContext(functionSource('cellKeyFill', playback), ctx);
  const frame = new Map([[0, 8]]);
  assert.equal(ctx.cellKeyFill(0, frame).fill, '#112244');
  ctx.isWaterTile = () => true;
  assert.equal(ctx.cellKeyFill(0, frame).fill, '#991122', 'occupation leaves the ordinary water fill alone');
  ctx.isWaterTile = () => false;
  assert.equal(frame.get(0), 8, 'occupier retains actual ownership');
  ctx.showOccupationStripes = false;
  assert.equal(ctx.cellKeyFill(0, frame).fill, '#991122', 'hiding the stripes restores the occupier\'s ordinary fill');
  ctx.showOccupationStripes = true;
  ctx.showTerritory = false;
  assert.equal(ctx.cellKeyFill(0, frame).fill, '#abcdef');
});

test('native stripe painting retains every polygon while bounding each path to 8192 vertices', () => {
  const polygons = Array.from({ length: 6000 }, (_, x) => [[x, 0], [x + 1, 0], [x + 1, 1], [x, 1]]);
  const index = new Map(polygons.map((_, i) => [i, { stripeOwners: [1] }]));
  const counts = [], shapes = [];
  let vertices = 0, closed = 0;
  const ctx = vm.createContext({
    showTerritory: true, showOccupationStripes: true, hexW: 30, basePos: polygons.map(() => ({})),
    occupationForPos: () => ({ index }), ownerColors: () => ({ primaryCss: '#991122' }),
    dimCss: color => color, hexVert() {}, isWaterTile: i => i === 1,
    occupationStripeGroups: selected => selected.size ? new Map([['#991122', [...selected.keys()].map(i => polygons[i])]]) : new Map(),
    mapCtx: { beginPath() { vertices = closed = 0; }, moveTo() { vertices++; },
      lineTo() { vertices++; }, closePath() { closed++; }, fill() { counts.push(vertices); shapes.push(closed); } },
  });
  vm.runInContext(functionSource('paintOccupationStripes', playback), ctx);
  ctx.paintOccupationStripes(null);
  assert.equal(shapes.reduce((sum, count) => sum + count, 0), polygons.length - 1);
  assert.ok(counts.length > 1);
  assert.ok(counts.every(count => count > 0 && count <= 8192));
  const painted = shapes.length;
  ctx.showOccupationStripes = false;
  ctx.paintOccupationStripes(null);
  assert.equal(shapes.length, painted, 'the stripes toggle suppresses every stripe fill');
});
