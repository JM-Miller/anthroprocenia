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
      getBiomeType: biomeAt, isWater: (x, y) => biomeAt(x, y) === 'BIOME_MARINE',
    },
    MapStorms: { getActiveStormIDAtPlot: occupied },
  });
  vm.runInContext(source.replace(/^export /gm, ''), context);
  return { context, calls, writes, store, activate: (player = 0, firstTimeThisTurn = true) =>
    callbacks.PlayerTurnActivated({ player, firstTimeThisTurn }) };
}

test('only bottom ceil(5%) origins spawn; matching biomes, selected realism, and no plague or volcano', () => {
  for (const height of [20, 21, 40]) {
    const r = runtime({ height, biomeAt: (x, y) => x < 2 ? 'BIOME_TUNDRA' : 'BIOME_MARINE' });
    const seen = new Set();
    for (let turn = 1; turn <= 100; turn++) {
      r.context.Game.turn = turn;
      r.activate();
    }
    assert.ok(r.calls.length > 100 && r.calls.length < 500);
    for (const event of r.calls) {
      const y = Math.floor(event.plotIndex / 4), x = event.plotIndex % 4;
      assert.ok(y >= 0 && y < Math.ceil(height * .05));
      seen.add(y);
      assert.equal(event.eventType, x < 2 ? 'BLIZZARD' : 'HURRICANE');
      assert.deepEqual(Object.keys(event).sort(), ['eventType', 'plotIndex']);
    }
    assert.equal(seen.size, Math.ceil(height * .05), 'inclusive final southern row is reachable');
  }
});

test('additional target is 9 times already-scaled local frequency, with native timer/speed maximum', () => {
  const normal = runtime(), slower = runtime({ maximum: 180 });
  for (let turn = 1; turn <= 2000; turn++) {
    normal.context.Game.turn = slower.context.Game.turn = turn;
    normal.activate(); slower.activate();
  }
  assert.equal(normal.calls.length, 2000, '9 * 200 * .05 / 90 = 1 extra event/turn');
  assert.ok(slower.calls.length > 900 && slower.calls.length < 1100, 'twice the age duration halves the rate');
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
  assert.equal(first.calls.length, 1);
  assert.equal(first.writes.length, 1);
  const reloaded = runtime({ store: first.store });
  reloaded.activate();
  assert.equal(reloaded.calls.length, 0);
  reloaded.context.Game.turn++;
  reloaded.activate();
  assert.equal(reloaded.calls.length, 1);
  reloaded.context.GameInfo.Ages[0].AgeType = 'AGE_EXPLORATION';
  reloaded.context.GameInfo.AgeProgressions[0].AgeType = 'AGE_EXPLORATION';
  reloaded.activate();
  assert.equal(reloaded.calls.length, 2, 'same numbered turn in another Age is independent');
});

test('only network host mutates gameplay or persistence; active hazard origins are skipped', () => {
  const client = runtime({ network: true, host: 1 });
  client.activate();
  assert.equal(client.calls.length, 0);
  assert.equal(client.writes.length, 0);
  const host = runtime({ network: true });
  host.activate();
  assert.equal(host.calls.length, 1);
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
  assert.ok(high.calls.length > 1 && high.calls.length <= 5);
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
    assert.throws(() => r.activate(), /Southern disasters:/);
    assert.equal(r.writes.length, 0);
  }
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
