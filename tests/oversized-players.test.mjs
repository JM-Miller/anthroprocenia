import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFile } from 'node:fs/promises';
import vm from 'node:vm';

const source = await readFile(new URL('../anthroprocenia/ui/setup/anthroprocenia-oversized-players.js', import.meta.url), 'utf8');
const context = vm.createContext({
  engine: { call() {} },
  Network: { startGame() {} },
  GameSetup: { loadCreateGameSettings() {} },
});
vm.runInContext(source.replace(/^import .*;\r?\n/m, '').replace(/^export /gm, ''), context);
const plan = (players, seed = '123') => JSON.parse(JSON.stringify(context.planOversizedLeaders(players, seed)));
const leaders = ['LEADER_A', 'LEADER_B', 'LEADER_C'];
const players = count => Array.from({ length: count }, (_, id) => ({ id, leader: 'RANDOM', leaders }));

test('ordinary player counts retain native random leader resolution', () => {
  assert.deepEqual(plan(players(3)), []);
});

test('overflow uses every available leader before balanced repeats and is seed deterministic', () => {
  const assignments = plan(players(63));
  assert.equal(assignments.length, 63);
  assert.equal(new Set(assignments.slice(0, 3).map(player => player.leader)).size, 3);
  for (const leader of leaders) assert.equal(assignments.filter(player => player.leader === leader).length, 21);
  assert.deepEqual(plan(players(63)), assignments);
  assert.notDeepEqual(plan(players(63), '456'), assignments);
});

test('manual choices and per-player ownership restrictions are preserved', () => {
  const slots = players(5);
  slots[0].leader = 'LEADER_A';
  slots[1].leaders = ['LEADER_B'];
  const assignments = plan(slots);
  assert.equal(assignments.some(player => player.id === 0), false);
  assert.equal(assignments.find(player => player.id === 1).leader, 'LEADER_B');
  slots[1].leaders = [];
  assert.throws(() => plan(slots), /No available leaders for player 1/);
});

function runtime(host = true, count = 5, loadSettings = () => {}) {
  const slots = players(count).map(player => ({ ...player, civ: 'RANDOM' }));
  const calls = [];
  const assignments = [];
  const civAssignments = [];
  const civs = ['CIVILIZATION_A', 'CIVILIZATION_B', 'CIVILIZATION_C'];
  let bypass = false;
  const setup = vm.createContext({
    UI: { isInGame: () => false },
    Configuration: {
      getMap: () => ({ maxMajorPlayers: slots.length }),
      getPlayer: () => ({ slotStatus: 1 }),
    },
    SlotStatus: { SS_TAKEN: 0, SS_COMPUTER: 1 },
    GameSetupDomainValueInvalidReason: { Valid: 0 },
    GameSetup: {
      loadCreateGameSettings(...args) { return loadSettings.apply(this, args); },
      findPlayerParameter: (id, name) => ({
        value: { value: name === 'PlayerLeader' ? slots[id].leader : slots[id].civ },
        domain: { possibleValues: (name === 'PlayerLeader' ? leaders : [...civs, 'CIVILIZATION_LATER']).map(value => ({ value, invalidReason: 0 })) },
      }),
      findGameParameter: key => ({ value: { value: key === 'NoCivUnlocks' ? bypass : '123' } }),
      setGameParameterValue(key, value) {
        assert.equal(key, 'NoCivUnlocks');
        bypass = value;
      },
      setPlayerParameterValue(id, key, value) {
        if (key === 'PlayerLeader') { slots[id].leader = value; assignments.push(id); }
        else { slots[id].civ = value; civAssignments.push(id); }
      },
    },
    Database: {
      query: (_database, sql) => sql.includes('FROM Ages') ?
        [{ AgeType: '123', PlayerCivilizationDomain: 'AntiquityCivilizations' }] :
        [...civs.map(CivilizationType => ({ Domain: 'AntiquityCivilizations', CivilizationType })),
          { Domain: 'ExplorationCivilizations', CivilizationType: 'CIVILIZATION_LATER' }],
      makeHash: () => 123,
    },
    console: { warn() {} },
    engine: { call(...args) { calls.push(args); return 'started'; } },
    Network: {
      startGame() { calls.push(['network']); return 'network-started'; },
      getHostPlayerId: () => host ? 0 : 1,
    },
    GameContext: { localPlayerID: 0 },
  });
  vm.runInContext(source.replace(/^export /gm, ''), setup);
  return { setup, calls, assignments, civAssignments, slots, civs };
}

test('shared engine launch resolves overflow before starting, without affecting other calls', () => {
  const { setup, calls, assignments } = runtime();
  assert.equal(setup.engine.call('unrelated', 7), 'started');
  assert.equal(assignments.length, 0);
  assert.equal(setup.engine.call('startGame'), 'started');
  assert.equal(assignments.length, 5);
  assert.deepEqual(calls, [['unrelated', 7], ['startGame']]);
});

test('network clients do not resolve leader choices; only the host does', () => {
  for (const host of [false, true]) {
    const { setup, assignments } = runtime(host);
    assert.equal(setup.Network.startGame(), 'network-started');
    assert.equal(assignments.length, host ? 5 : 0);
  }
});

test('rejected native assignments prevent launching instead of silently continuing', () => {
  const { setup, calls } = runtime();
  setup.GameSetup.setPlayerParameterValue = () => {};
  assert.throws(() => setup.engine.call('startGame'), /Leader assignment rejected/);
  assert.equal(calls.length, 0);
});

test('saved unlock bypasses are disabled before launch and failure prevents starting', () => {
  for (const original of [true, 1, '1']) {
    const { setup, calls } = runtime();
    let value = original;
    setup.GameSetup.findGameParameter = key => ({ value: { value: key === 'NoCivUnlocks' ? value : '123' } });
    setup.GameSetup.setGameParameterValue = (_, updated) => { value = updated; };
    assert.equal(setup.engine.call('startGame'), 'started');
    assert.equal(value, false);
    assert.equal(calls.length, 1);
  }
  const { setup, calls } = runtime();
  setup.GameSetup.findGameParameter = () => ({ value: { value: true } });
  setup.GameSetup.setGameParameterValue = () => {};
  assert.throws(() => setup.engine.call('startGame'), /predecessor restrictions could not be enabled/);
  assert.equal(calls.length, 0);
});

test('network clients cannot alter the civilization unlock bypass', () => {
  for (const host of [false, true]) {
    const { setup } = runtime(host);
    let updates = 0;
    setup.GameSetup.findGameParameter = key => ({ value: { value: key === 'NoCivUnlocks' ? updates === 0 : '123' } });
    setup.GameSetup.setGameParameterValue = () => { updates++; };
    setup.Network.startGame();
    assert.equal(updates, host ? 1 : 0);
  }
});

test('63-player random rosters repeat only the starting age civilizations, including repair of out-of-era choices', () => {
  const { setup, slots, civs, civAssignments } = runtime(true, 63);
  slots[0].civ = 'CIVILIZATION_A';
  slots[1].civ = 'CIVILIZATION_LATER';
  setup.engine.call('startGame');
  assert.equal(slots[0].civ, 'CIVILIZATION_A');
  assert.equal(civAssignments.length, 62);
  for (const civ of civs) assert.equal(slots.filter(slot => slot.civ === civ).length, 21);
  assert.ok(slots.every(slot => civs.includes(slot.civ)));
});

test('civilization assignments are verified after the entire roster and rejection prevents native launch', () => {
  const { setup, calls } = runtime();
  const set = setup.GameSetup.setPlayerParameterValue;
  setup.GameSetup.setPlayerParameterValue = (id, key, value) => {
    if (key === 'PlayerLeader') set(id, key, value);
  };
  assert.throws(() => setup.engine.call('startGame'), /Age-correct civilization assignment rejected/);
  assert.equal(calls.length, 0);
});

test('new-game defaults override saved settings once while preserving starting selection and later choices', () => {
  const game = new Map(), map = new Map(), parameters = new Map();
  const { setup } = runtime(true, 5, () => {
    game.set('VICTORY_LEGACY', true);
    game.set('AgeTransitionCivSelectionMode', 1);
    game.set('GameStartCivSelectionMode', 'saved-starting-selection');
    map.set('CivilizationTSL', false);
    map.set('RandomSeed', 123);
    parameters.set('EnableScoreVictory', true);
    parameters.set('AgeTransitionCivSelectionMode', 'old-transition');
    parameters.set('CivilizationTSL', false);
    parameters.set('Victories', ['VICTORY_MILITARY']);
    return 'saved-settings-loaded';
  });
  setup.GameSetup.findGameParameter = key => key === 'Victories' ?
    { values: parameters.get(key).map(value => ({ value })) } : { value: { value: parameters.get(key) } };
  setup.GameSetup.setGameParameterValue = (key, value) => {
    parameters.set(key, value);
    if (key === 'EnableScoreVictory') game.set('VICTORY_LEGACY', value);
    else if (key === 'AgeTransitionCivSelectionMode') game.set(key, setup.Database.makeHash(value));
    else if (key === 'CivilizationTSL') map.set(key, value);
    else if (key === 'Victories') game.set('ExcludeVictories', value);
    else assert.fail('Unexpected default: ' + key);
  };
  setup.Configuration.getGame = () => ({ getValue: key => game.get(key) });
  setup.Configuration.getMap = () => ({ getValue: key => map.get(key) });
  setup.Database.makeHash = value => {
    assert.equal(value, 'AGE_TRANSITION_CIV_SELECTION_MODE_SWITCHING');
    return 5040;
  };
  assert.equal(setup.GameSetup.loadCreateGameSettings(), 'saved-settings-loaded');
  assert.equal(game.get('VICTORY_LEGACY'), false);
  assert.equal(game.get('AgeTransitionCivSelectionMode'), 5040);
  assert.equal(map.get('CivilizationTSL'), true);
  assert.equal(parameters.get('EnableScoreVictory'), false, 'native setup model is updated too');
  assert.equal(parameters.get('CivilizationTSL'), true);
  assert.deepEqual([...game.get('ExcludeVictories')], ['VICTORY_MILITARY', 'VICTORY_SCORE']);
  assert.equal(game.get('GameStartCivSelectionMode'), 'saved-starting-selection');
  assert.equal(map.get('RandomSeed'), 123);
  game.set('VICTORY_LEGACY', true);
  map.set('CivilizationTSL', false);
  assert.equal(game.get('VICTORY_LEGACY'), true, 'defaults do not lock user choices');
  assert.equal(map.get('CivilizationTSL'), false);
});

test('rejected defaults are surfaced and saved-game settings are not changed', () => {
  const { setup } = runtime();
  setup.GameSetup.setGameParameterValue = () => {};
  setup.GameSetup.findGameParameter = key => key === 'Victories' ? { values: [] } : { value: { value: true } };
  setup.Configuration.getGame = () => ({ getValue: () => true });
  setup.Configuration.getMap = () => ({ getValue: () => false });
  assert.throws(() => setup.GameSetup.loadCreateGameSettings(), /defaults were rejected/);
  setup.UI.isInGame = () => true;
  assert.doesNotThrow(() => setup.GameSetup.loadCreateGameSettings());
});

test('maps without a Historical Homelands parameter retain their own settings', () => {
  const { setup } = runtime();
  const values = new Map();
  setup.GameSetup.findGameParameter = key => key === 'CivilizationTSL' ? null :
    key === 'Victories' ? { values: (values.get(key) || []).map(value => ({ value })) } :
      { value: { value: values.get(key) } };
  setup.GameSetup.setGameParameterValue = (key, value) => values.set(key, value);
  setup.Configuration.getGame = () => ({ getValue: key =>
    key === 'VICTORY_LEGACY' ? values.get('EnableScoreVictory') : 123 });
  setup.GameSetup.loadCreateGameSettings();
  assert.deepEqual([...values.keys()], ['EnableScoreVictory', 'AgeTransitionCivSelectionMode', 'Victories']);
});
