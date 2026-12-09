import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFile } from 'node:fs/promises';
import vm from 'node:vm';
import { SUPPLY_LINE, FOOD_SHIPMENT, SUPPLY_RANGE, supplyUnitKey, unitSupplyPositions, unitSupplyStatus, unitTerritoryProtection } from '../anthroprocenia/ui/units/anthroprocenia-supply.js';

const source = await readFile(new URL('../anthroprocenia/ui/units/anthroprocenia-war-canoes.js', import.meta.url), 'utf8');
test('nested Supply Lines and their cargo use the outer naval carrier location for attrition protection', () => {
  const id = id => ({ owner: 0, id });
  const food = { id: id(3), type: FOOD_SHIPMENT, onMap: false };
  const supply = { id: id(2), type: SUPPLY_LINE, onMap: false, cargo: [food.id] };
  const ship = { id: id(1), type: 'UNIT_GALLEY', onMap: true, location: { x: 10, y: 10 }, cargo: [supply.id] };
  const roster = [food, supply, ship], positions = unitSupplyPositions(roster);
  assert.equal(positions.get(supplyUnitKey(food.id)), ship);
  let ownerQueries = 0;
  const protection = unitTerritoryProtection(roster, location => {
    assert.equal(location, ship.location); ownerQueries++; return 0;
  }, () => false);
  assert.equal(ownerQueries, 1);
  assert.ok([...protection.values()].every(Boolean));
  ship.onMap = false; ship.cargo = [supply.id]; supply.cargo.push(ship.id);
  assert.throws(() => unitSupplyPositions(roster), /cyclic/);
});
test('packed cargo share supply-radius checks without losing any protected units', t => {
  const cargo = Array.from({ length: 500 }, (_, i) => ({
    id: { owner: 0, id: i + 1 }, type: i === 0 ? FOOD_SHIPMENT : 'UNIT_WARRIOR', onMap: false,
  }));
  const commander = { id: { owner: 0, id: 0 }, type: SUPPLY_LINE, onMap: true,
    location: { x: 0, y: 0 }, cargo: cargo.map(unit => unit.id) };
  let checks = 0;
  const covered = unitSupplyStatus([commander, ...cargo], () => { checks++; return 0; });
  assert.equal(covered.size, 501); assert.ok([...covered.values()].every(Boolean));
  assert.equal(checks, 1);
  t.diagnostic('501 colocated units -> 1 radius query instead of 501');
});
function runtime(network = false, host = 0, turn = 2) {
  const roster = [
    { id: { owner: 0, id: 1 }, type: 'UNIT_ANTHRO_WAR_CANOES', isOnMap: true, location: { x: 10, y: 0 } },
    { id: { owner: 1, id: 2 }, type: 'UNIT_WARRIOR', isOnMap: true, location: { x: 0, y: 0 } },
    { id: { owner: 0, id: 3 }, type: 'UNIT_GALLEY', isOnMap: true, location: { x: 0, y: 0 } },
    { id: { owner: 0, id: 4 }, type: SUPPLY_LINE, isOnMap: true, isCommanderUnit: true, armyId: 1, location: { x: 0, y: 0 } },
    { id: { owner: 0, id: 5 }, type: FOOD_SHIPMENT, isOnMap: false, location: { x: -1, y: -1 } },
  ];
  for (const unit of roster) {
    unit.Health = { damage: unit.id.owner === 1 ? 90 : 0, maxDamage: 100,
      damageUnit(amount) { this.damage += amount; this.isDead = this.damage >= 100; } };
  }
  const handlers = new Map();
  const timers = [];
  const stored = new Map();
  if (turn === 0) { roster[4].isOnMap = true; roster[4].location = { x: 0, y: 0 }; }
  const player = owner => ({ Units: { getUnitIds: () => roster.filter(unit => unit.id.owner === owner).map(unit => unit.id) } });
  const context = vm.createContext({
    SUPPLY_LINE, FOOD_SHIPMENT, SUPPLY_RANGE, supplyUnitKey, unitSupplyStatus, unitTerritoryProtection,
    engine: { on: (name, callback) => handlers.set(name, callback) },
    Game: { turn, age: 'AGE_ANTIQUITY', UnitCommands: {
      canStart: () => ({ Success: true }),
      sendRequest(id, command, args) {
        assert.equal(command, 'UNITCOMMAND_ADD_TO_ARMY');
        assert.deepEqual({ ...args }, { X: 0, Y: 0 });
        roster.find(unit => supplyUnitKey(unit.id) === supplyUnitKey(id)).isOnMap = false;
      }
    } },
    Configuration: { getGame: () => ({ isNetworkMultiplayer: network, gameSeed: 123,
      getValue: key => stored.get(key) }),
      editGame: () => ({ setValue: (key, value) => stored.set(key, value) }) },
    Network: { getHostPlayerId: () => host }, GameContext: { localPlayerID: 0 },
    Players: { get: player, getAlive: () => [player(0), player(1)] },
    Units: { get: id => roster.find(unit => supplyUnitKey(unit.id) === supplyUnitKey(id)) },
    Armies: { get: () => ({ getUnitIds: () => [roster[3].id, roster[4].id],
      packUnit(id) { roster.find(unit => supplyUnitKey(unit.id) === supplyUnitKey(id)).isOnMap = false; } }) },
    GameplayMap: { getPlotDistance: (x, y, a, b) => Math.abs(x - a) + Math.abs(y - b), getOwner: () => -1 },
    GameInfo: { Units: { lookup: type => ({ UnitType: type }) } }, console,
    setTimeout: callback => timers.push(callback),
  });
  vm.runInContext(source.replace(/^import .*;\r?\n/gm, '').replace(/^export /gm, ''), context);
  return { context, roster, handlers, stored, timers, activate: handlers.get('PlayerTurnActivated') };
}
test('friendly territory protects all units, including Food aboard any located commander', () => {
  for (const carrier of [SUPPLY_LINE, 'UNIT_GALLEY']) {
    const { context, roster, activate } = runtime();
    roster[3].type = carrier;
    context.GameplayMap.getOwner = () => 0;
    activate({ player: 0, firstTimeThisTurn: true });
    assert.ok(roster.filter(unit => unit.id.owner === 0).every(unit => unit.Health.damage === 0));
  }
});
test('allied and active open-borders territory protects the unit owner; wars and expired treaties do not', () => {
  for (const mode of ['alliance', 'open', 'expired', 'war', 'third-party']) {
    const { context, roster, activate } = runtime();
    context.GameplayMap.getOwner = () => 1;
    const getPlayer = context.Players.get;
    context.Players.get = owner => ({ ...getPlayer(owner), Diplomacy: {
      isAtWarWith: () => mode === 'war', hasAllied: () => mode === 'alliance' || mode === 'war'
    } });
    context.DiplomacyActionTypes = { DIPLOMACY_ACTION_OPEN_BORDERS: 7 };
    context.DiplomacyActionTargetTypes = { NO_DIPLOMACY_TARGET: -1 };
    context.DiplomacyActionGroups = { NO_DIPLOMACY_ACTION_GROUP: -1 };
    context.DiplomacyProjectStatus = { PROJECT_ACTIVE: 2 };
    context.Game.Diplomacy = {
      getPlayerEvents: () => [{ actionType: 7, uniqueID: 10, initialPlayer: mode === 'third-party' ? 2 : 0, targetPlayer: 1 }],
      getProjectDataForUI: () => [{ actionID: 10, projectStatus: mode === 'expired' ? 0 : 2 }]
    };
    activate({ player: 0, firstTimeThisTurn: true });
    if (mode === 'alliance' || mode === 'open') {
      assert.ok(roster.filter(unit => unit.id.owner === 0).every(unit => unit.Health.damage === 0), mode);
    } else {
      assert.ok(roster[0].Health.damage >= 10 && roster[4].Health.damage >= 5, mode);
    }
  }
});
test('seeded attrition spans 10-25 and repeats exactly', () => {
  const { context } = runtime(), values = new Set();
  for (let turn = 1; turn <= 1024; turn++) {
    const id = { owner: 0, id: 1 }, amount = context.warCanoeDamage(123, turn, 0, id);
    assert.equal(amount, context.warCanoeDamage(123, turn, 0, id));
    assert.ok(amount >= 10 && amount <= 25); values.add(amount);
  }
  assert.equal(values.size, 16);
});
test('food protects other friendly units but consumes health once per turn even while packed', () => {
  const { context, roster, activate } = runtime();
  const event = player => ({ player, firstTimeThisTurn: true });
  activate(event(0));
  const damage = roster[0].Health.damage;
  assert.ok(damage >= 10 && damage <= 25);
  assert.deepEqual(roster.slice(2, 4).map(unit => unit.Health.damage), [0, 0]);
  const foodDamage = roster[4].Health.damage;
  assert.ok(foodDamage >= 5 && foodDamage <= 25);
  activate(event(0));
  assert.equal(roster[0].Health.damage, damage);
  assert.equal(roster[4].Health.damage, foodDamage);
  activate(event(1));
  assert.equal(roster[1].Health.damage, 100, 'enemy unit receives only its remaining ten HP of damage');
  roster[4].isOnMap = true;
  context.Game.turn++;
  activate(event(0));
  assert.ok(roster.slice(2, 4).every(unit => unit.Health.damage >= 10), 'unpacked food does not supply units');
  assert.ok(roster[4].Health.damage > foodDamage);
  const persistent = roster[0].Health.damage;
  vm.runInContext('damaged.clear()', context);
  activate(event(0));
  assert.equal(roster[0].Health.damage, persistent, 'saved configuration prevents repeat damage after runtime reset');
});
test('starting provisions pack only within one tile and food attrition begins on the first turn', () => {
  const { context, roster, activate, handlers, stored } = runtime();
  context.Game.turn = 1;
  roster[4].isOnMap = true; roster[4].location = { x: 1, y: 0 };
  handlers.get('GameStarted')();
  assert.equal(roster[4].isOnMap, false);
  activate({ player: 0, firstTimeThisTurn: true });
  assert.equal(roster[0].Health.damage, 0);
  assert.ok(roster[4].Health.damage >= 5 && roster[4].Health.damage <= 25);
  assert.equal(stored.get('CivAnthroprocenia__startingProvisionsV1_0_4'), true);
});
test('food draws cover 5-25, are deterministic, and can kill packed provisions without leaving protection behind', () => {
  const { context, roster, activate } = runtime(), values = new Set();
  for (let turn = 1; turn <= 1024; turn++) {
    const amount = context.warCanoeDamage(123, turn, 0, roster[4].id, 5);
    assert.equal(amount, context.warCanoeDamage(123, turn, 0, roster[4].id, 5));
    assert.ok(amount >= 5 && amount <= 25); values.add(amount);
  }
  assert.equal(values.size, 21);
  roster[4].Health.damage = 99;
  activate({ player: 0, firstTimeThisTurn: true });
  assert.equal(roster[4].isOnMap, false);
  assert.equal(roster[4].Health.damage, 100);
  assert.equal(roster[4].Health.isDead, true);
  assert.ok(roster[3].Health.damage >= 10, 'empty Supply Line no longer protects its commander');
});
test('food still takes attrition when packed without a located carrier or carried by another commander type', () => {
  for (const carrier of ['unlocated', 'naval']) {
    const { context, roster, activate } = runtime();
    if (carrier === 'unlocated') context.Armies.get = () => ({ getUnitIds: () => [] });
    else roster[3].type = 'UNIT_GALLEY';
    activate({ player: 0, firstTimeThisTurn: true });
    assert.ok(roster[4].Health.damage >= 5 && roster[4].Health.damage <= 25);
  }
});
test('only the multiplayer host applies attrition and unavailable damage APIs fail explicitly', () => {
  const event = { player: 0, firstTimeThisTurn: true }, client = runtime(true, 1), host = runtime(true, 0);
  client.activate(event); assert.equal(client.roster[0].Health.damage, 0);
  host.activate(event); assert.ok(host.roster[0].Health.damage >= 10);
  const invalid = runtime(); delete invalid.roster[0].Health.damageUnit;
  assert.throws(() => invalid.activate(event), /damage API is unavailable/);
});
test('initial provisions wait through the introduction without relying on missed startup events', () => {
  const { context, roster, timers } = runtime(false, 0, 0);
  assert.equal(roster[4].isOnMap, true);
  context.Game.turn = 1;
  timers.shift()();
  assert.equal(roster[4].isOnMap, false);
});
test('playback completion only retries local provisions, not every inactive player', () => {
  const { context, handlers } = runtime(false, 0, 1);
  const visited = [];
  context.Players.get = owner => {
    visited.push(owner);
    return { Units: { getUnitIds: () => [] } };
  };
  handlers.get('GameCoreEventPlaybackComplete')();
  assert.deepEqual(visited, [0]);
});
test('AI starting provisions never issue local-player UI packing requests but still consume Food health', () => {
  const { context, roster, activate } = runtime(false, 0, 1);
  roster[4].isOnMap = true;
  roster[4].location = { x: 0, y: 0 };
  const getPlayer = context.Players.get;
  context.Players.get = owner => ({ ...getPlayer(owner), isHuman: false });
  context.Game.UnitCommands.canStart = () => { throw new Error('AI UI command must not be attempted'); };
  activate({ player: 0, firstTimeThisTurn: true });
  assert.equal(roster[4].isOnMap, true, 'native AI formation, not UI, owns the packing decision');
  assert.ok(roster[4].Health.damage >= 5, 'attrition behavior is unchanged');
});
