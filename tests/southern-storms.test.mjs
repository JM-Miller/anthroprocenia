import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFile } from 'node:fs/promises';
import vm from 'node:vm';

const source = await readFile(new URL(
  '../anthroprocenia/ui/disasters/anthroprocenia-southern-storms.js', import.meta.url), 'utf8');

function runtime({ width = 4, height = 40, store = new Map(), host = 0, network = false,
  maximum = 90, rate = 200, biomeAt = () => 'BIOME_TUNDRA', occupied = () => null } = {}) {
  const calls = [], writes = [], callbacks = {};
  const table = (rows, key) => Object.assign(rows, {
    lookup: value => rows.find(row => row[key] === value || row.$index === value),
  });
  const events = [
    { RandomEventType: 'BLIZZARD', EventClass: 'CLASS_BLIZZARD', BiomeType: 'BIOME_TUNDRA', EffectOperatorType: 'STORM' },
    { RandomEventType: 'HURRICANE', EventClass: 'CLASS_HURRICANE', BiomeType: 'BIOME_MARINE', EffectOperatorType: 'STORM' },
    { RandomEventType: 'PLAGUE', EventClass: 'CLASS_PLAGUE', EffectOperatorType: 'PLAGUE' },
    { RandomEventType: 'VOLCANO', EventClass: 'CLASS_VOLCANO', EffectOperatorType: 'VOLCANO' },
    { RandomEventType: 'TORNADO', EventClass: 'CLASS_TORNADO', BiomeType: 'BIOME_PLAINS', EffectOperatorType: 'STORM' },
  ];
  const config = {
    isNetworkMultiplayer: network,
    getValue: key => store.has(key) ? store.get(key) :
      ({ RandomSeed: 123, RealismSettingType: 10 })[key],
  };
  const context = vm.createContext({
    engine: { on: (name, callback) => { callbacks[name] = callback; } },
    Game: { age: 0, turn: 1, AgeProgressManager: { getMaxAgeProgressionPoints: () => maximum },
      RandomEvents: { applyEvent: event => { calls.push({ ...event }); } } },
    GameInfo: {
      Ages: table([{ $index: 0, AgeType: 'AGE_ANTIQUITY' }], 'AgeType'),
      RealismSettings: table([{ $index: 10, RealismSettingType: 'LIGHT' }], 'RealismSettingType'),
      RandomEvents: table(events, 'RandomEventType'),
      RandomEventFrequencies: events.flatMap(row => [
        { RandomEventType: row.RandomEventType, RealismSettingType: 'LIGHT', OccurrencesPerAge: rate },
        { RandomEventType: row.RandomEventType, RealismSettingType: 'HEAVY', OccurrencesPerAge: rate * 100 },
      ]),
      Biomes: table(['BIOME_TUNDRA', 'BIOME_MARINE', 'BIOME_PLAINS'].map(BiomeType => ({ BiomeType })), 'BiomeType'),
      NamedRivers: table([], 'NamedRiverType'),
      Features: Object.assign(table([], 'FeatureType'), { tableName: 'Features' }),
      AgeProgressions: [{ AgeType: 'AGE_ANTIQUITY', EndsAge: true, AgeProgressionType: 'TIMER' }],
      AgeProgressionTurns: [{ AgeProgressionType: 'TIMER', Points: 1, GameSpeedScaling: false },
        { AgeProgressionType: 'TIMER', Points: 0, GameSpeedScaling: true }],
    },
    Configuration: { getGame: () => config, editGame: () => ({
      setValue: (key, value) => { writes.push([key, value]); store.set(key, value); },
    }) },
    Network: { getHostPlayerId: () => host },
    GameContext: { localPlayerID: 0 },
    GameplayMap: {
      getGridWidth: () => width, getGridHeight: () => height,
      getIndexFromXY: (x, y) => y * width + x,
      getLocationFromIndex: plot => ({ x: plot % width, y: Math.floor(plot / width) }),
      getBiomeType: biomeAt, isWater: (x, y) => biomeAt(x, y) === 'BIOME_MARINE',
    },
    MapStorms: { getActiveStormIDAtPlot: occupied },
    MapRivers: { numRivers: 0, getRiverPlots: () => [] },
    MapFeatures: { numVolcanoes: 0, getVolcanoIDByIndex: () => -1 },
    Database: { makeHash: value => value },
  });
  vm.runInContext(source.replace(/^export /gm, ''), context);
  return { context, calls, writes, store, activate: (player = 0, firstTimeThisTurn = true) =>
    callbacks.PlayerTurnActivated({ player, firstTimeThisTurn }) };
}

test('regional origins match biomes and selected realism; unrelated plague never spawns', () => {
  for (const height of [40, 41, 128]) {
    const r = runtime({ height, rate: 2000, biomeAt: (x, y) => x < 2 ? 'BIOME_TUNDRA' : 'BIOME_MARINE' });
    const seen = new Set();
    for (let turn = 1; turn <= 100; turn++) {
      r.context.Game.turn = turn;
      r.activate();
    }
    assert.ok(r.calls.length > 100);
    for (const event of r.calls) {
      const y = Math.floor(event.plotIndex / 4), x = event.plotIndex % 4;
      assert.ok(r.context.disasterRowMultiplier(y, height) > 1);
      seen.add(y);
      assert.equal(event.eventType, x < 2 ? 'BLIZZARD' : 'HURRICANE');
      assert.deepEqual(Object.keys(event).sort(), ['eventType', 'plotIndex']);
    }
    assert.equal(seen.size, 40, 'all requested bands are reachable');
  }
});

test('measured regional supplemental rates match x8/x6/x3 targets and scale with the native Age timer', () => {
  const normal = runtime({ height: 128, width: 16 }), slower = runtime({ height: 128, width: 16, maximum: 180 });
  const rows = new Map();
  for (let turn = 1; turn <= 2000; turn++) {
    normal.context.Game.turn = slower.context.Game.turn = turn;
    normal.activate(); slower.activate();
  }
  const expected = 2000 * 200 * (20 * 7 + 10 * 5 + 10 * 2) / 128 / 90;
  assert.ok(Math.abs(normal.calls.length - expected) < 100);
  assert.ok(Math.abs(slower.calls.length - expected / 2) < 100);
  for (const { plotIndex } of normal.calls) {
    const multiplier = normal.context.disasterRowMultiplier(Math.floor(plotIndex / 16), 128);
    rows.set(multiplier, (rows.get(multiplier) || 0) + 1);
  }
  for (const [multiplier, rowCount] of [[8, 20], [6, 10], [3, 10]]) {
    const target = 2000 * 200 * rowCount * (multiplier - 1) / 128 / 90;
    assert.ok(Math.abs(rows.get(multiplier) - target) < target * .1, `x${multiplier} band`);
  }
});

test('exact even/odd row boundaries and small-map overlaps use a single multiplier', () => {
  const { context } = runtime(), multiplier = context.disasterRowMultiplier;
  for (const [y, expected] of [[0,8],[9,8],[10,1],[53,1],[54,3],[58,3],[59,6],[68,6],
    [69,3],[73,3],[74,1],[117,1],[118,8],[127,8]]) assert.equal(multiplier(y,128), expected, `row ${y}`);
  assert.equal(multiplier(59,129),6);
  assert.equal(multiplier(68,129),6);
  assert.equal(multiplier(69,129),3);
  assert.ok(Array.from({ length: 10 }, (_, y) => multiplier(y,10)).every(value => value === 8));
  for (const [y,h] of [[-1,128],[128,128],[1,0],[1.5,128]]) assert.throws(() => multiplier(y,h), /invalid disaster row/);
});

test('seeded draws and event choices are reproducible and change with seed, age and turn', () => {
  const a = runtime(), b = runtime();
  for (let turn = 1; turn <= 100; turn++) {
    a.context.Game.turn = b.context.Game.turn = turn;
    a.activate(); b.activate();
  }
  assert.deepEqual(a.calls, b.calls);
  const draw = a.context.southernStormDraw;
  assert.equal(draw(123, 'AGE', 1, 'EVENT', 1), draw(123, 'AGE', 1, 'EVENT', 1));
  assert.notEqual(draw(123, 'AGE', 1, 'EVENT', 1), draw(124, 'AGE', 1, 'EVENT', 1));
  assert.notEqual(draw(123, 'AGE', 1, 'EVENT', 1), draw(123, 'AGE2', 1, 'EVENT', 1));
  assert.notEqual(draw(123, 'AGE', 1, 'EVENT', 1), draw(123, 'AGE', 2, 'EVENT', 1));
});

test('one claim per global turn across owner activations, reloads and age transitions', () => {
  const first = runtime();
  first.activate(0, false);
  assert.equal(first.writes.length, 0);
  first.activate(0); first.activate(1); first.activate(0);
  assert.ok(first.calls.length > 0);
  assert.equal(first.writes.length, 1);
  const reloaded = runtime({ store: first.store });
  reloaded.activate();
  assert.equal(reloaded.calls.length, 0);
  reloaded.context.Game.turn++;
  reloaded.activate();
  const afterTurn = reloaded.calls.length;
  assert.ok(afterTurn > 0);
  reloaded.context.GameInfo.Ages[0].AgeType = 'AGE_EXPLORATION';
  reloaded.context.GameInfo.AgeProgressions[0].AgeType = 'AGE_EXPLORATION';
  reloaded.activate();
  assert.ok(reloaded.calls.length > afterTurn, 'same numbered turn in another Age is independent');
});

test('only network host mutates gameplay or persistence; active hazard origins are skipped', () => {
  const client = runtime({ network: true, host: 1 });
  client.activate();
  assert.equal(client.calls.length, 0);
  assert.equal(client.writes.length, 0);
  const host = runtime({ network: true });
  host.activate();
  assert.ok(host.calls.length > 0);
  const blocked = runtime({ occupied: () => ({ id: 2, owner: -1 }) });
  blocked.activate();
  assert.equal(blocked.calls.length, 0);
  const wrongDomain = runtime();
  wrongDomain.context.GameplayMap.isWater = () => true;
  wrongDomain.activate();
  assert.equal(wrongDomain.calls.length, 0, 'land-biome storms cannot be forced onto water');
});

test('zero frequency never spawns and rates above one event/turn are not capped', () => {
  const zero = runtime({ rate: 0 }), high = runtime({ rate: 1000 });
  zero.activate(); high.activate();
  assert.equal(zero.calls.length, 0);
  assert.ok(high.calls.length > 1 && high.calls.length <= 160);
  assert.equal(new Set(high.calls.map(row => row.plotIndex)).size, high.calls.length,
    'same-turn origins are reserved even before native storm changes are observable');
});

test('missing native mutation, persistence, settings or supported timer fails explicitly before claim', () => {
  for (const mutate of [
    r => { delete r.context.Game.RandomEvents.applyEvent; },
    r => { delete r.context.MapStorms.getActiveStormIDAtPlot; },
    r => { delete r.context.MapStorms; },
    r => { r.context.Configuration.editGame = () => ({}); },
    r => { r.context.GameInfo.RealismSettings.length = 0; },
    r => { r.context.Game.AgeProgressManager.getMaxAgeProgressionPoints = () => 0; },
    r => { r.context.GameInfo.AgeProgressionTurns[0].GameSpeedScaling = true; },
  ]) {
    const r = runtime(); mutate(r);
    assert.throws(() => r.activate(), /Regional disasters:/);
    assert.equal(r.writes.length, 0);
  }
});

test('regional floods and volcanoes use native feature arguments and preserve inactive/occupied hazards', () => {
  const r = runtime({ height: 128, rate: 900 }), { context: c } = r;
  c.GameInfo.RandomEventFrequencies = c.GameInfo.RandomEventFrequencies.filter(f => ['VOLCANO','FLOOD'].includes(f.RandomEventType));
  c.GameInfo.RandomEvents.push({ RandomEventType: 'FLOOD', EventClass: 'CLASS_FLOOD', EffectOperatorType: 'FLOODPLAIN' });
  c.GameInfo.RandomEventFrequencies.push({ RandomEventType: 'FLOOD', RealismSettingType: 'LIGHT', OccurrencesPerAge: 900 });
  c.GameInfo.NamedRivers.push({ $index: 12, NamedRiverType: 'RIVER_TEST' });
  c.MapRivers = { numRivers: 1, getRiverIDByIndex: () => 1, getRiver: () => ({ type: 12, isFloodable: true, isFlooded: false }),
    getRiverPlots: () => [59 * 4, 60 * 4] };
  c.MapFeatures = { numVolcanoes: 2, getVolcanoIDByIndex: i => i ? 20 * 4 : 2 * 4,
    getVolcanoTypeByIndex: i => ({ collection: 'NamedVolcanoes', type: i }),
    isVolcanoActiveAt: plot => plot === 2 * 4, getVolcanoEruptionInfoAt: () => null };
  r.activate();
  assert.equal(r.calls.filter(e => e.eventType === 'FLOOD').length,1);
  assert.equal(r.calls.filter(e => e.eventType === 'VOLCANO').length,1);
  assert.deepEqual(r.calls.find(e => e.eventType === 'FLOOD'),{ eventType:'FLOOD',river:12 });
  assert.equal(r.calls.find(e => e.eventType === 'VOLCANO').plotIndex,8);
  c.Game.turn++;
  c.MapRivers.getRiver = () => ({ type:12,isFloodable:true,isFlooded:true });
  c.MapFeatures.getVolcanoEruptionInfoAt = () => ({ isErupting:true });
  r.activate();
  assert.equal(r.calls.length,2,'flooded rivers and erupting volcanoes are not reapplied');
});

test('claim precedes native dispatch so a thrown native call cannot be replayed after reload', () => {
  const r = runtime();
  r.context.Game.RandomEvents.applyEvent = () => { throw new Error('native rejection'); };
  assert.throws(() => r.activate(), /native rejection/);
  assert.equal(r.writes.length, 1);
  const reloaded = runtime({ store: r.store });
  reloaded.activate();
  assert.equal(reloaded.calls.length, 0);
});
