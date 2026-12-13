import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import test from 'node:test';
import vm from 'node:vm';

const source = readFileSync(new URL('../anthroprocenia/ui/units/anthroprocenia-caravan.js', import.meta.url), 'utf8')
  .replace(/^import .*;\r?\n/m, '').replace(/\bexport /g, '');
const lines = [];
const events = new Map();
const context = vm.createContext({
  SUPPLY_LINE: 'SUPPLY', FOOD_SHIPMENT: 'FOOD', SUPPLY_RANGE: 1,
  supplyUnitKey: id => `${id.owner}:${id.id}`,
  console: { error: line => lines.push(line) },
  engine: { on: (name, handler) => events.set(name, handler) }
});
vm.runInContext(source + '\nthis.api = { startingConvoyState, requestedCaravanMovement };', context);
const { startingConvoyState, requestedCaravanMovement } = context.api;
const caravan = 'UNIT_ANTHRO_CARAVAN';
const unit = (id, type, x, onMap = true, owner = 0) => ({
  id: { owner, id }, type, onMap, location: { x, y: 0 }, cargo: []
});
const distance = (a, b) => Math.abs(a.x - b.x);

test('acceptance oracle stacks each packed Caravan and removes its contribution on unloading/death/range exit', () => {
  const commander = unit(1, 'SUPPLY', 0), first = unit(2, caravan, 0, false), second = unit(3, caravan, 0, false);
  commander.cargo = [first.id, second.id];
  const nearby = unit(4, 'SPEARMAN', 1), far = unit(5, 'SCOUT', 2), foreign = unit(6, 'SPEARMAN', 0, true, 1);
  const roster = [commander, first, second, nearby, far, foreign];
  let expected = requestedCaravanMovement(0, roster, distance);
  assert.equal(expected.get('0:1'), 3);
  assert.equal(expected.get('0:4'), 3);
  assert.equal(expected.get('0:5'), 1);
  assert.equal(expected.has('1:6'), false);
  second.onMap = true;
  assert.equal(requestedCaravanMovement(0, roster, distance).get('0:4'), 2);
  first.dead = true;
  assert.equal(requestedCaravanMovement(0, roster, distance).get('0:4'), 1);
  first.dead = false;
  nearby.location.x = 2;
  assert.equal(requestedCaravanMovement(0, roster, distance).get('0:4'), 1);
  commander.dead = true;
  assert.equal(requestedCaravanMovement(0, roster, distance).get('0:1'), undefined);
});

test('acceptance oracle combines different Supply Lines but not cargo in unrelated armies', () => {
  const a = unit(1, 'SUPPLY', 0), b = unit(2, 'SUPPLY', 2), fleet = unit(3, 'FLEET', 1);
  const caravans = [unit(4, caravan, 0, false), unit(5, caravan, 2, false), unit(6, caravan, 1, false)];
  a.cargo = [caravans[0].id]; b.cargo = [caravans[1].id]; fleet.cargo = [caravans[2].id];
  const target = unit(7, 'SETTLER', 1);
  assert.equal(requestedCaravanMovement(0, [a, b, fleet, ...caravans, target], distance).get('0:7'), 3);
});

test('movement audit retains fast-unit baselines and adds road allowance only on roads', () => {
  const fast = { ...unit(1, 'FIELD_SLINGERS', 0), baseMoves: 2, onRoad: true };
  assert.equal(requestedCaravanMovement(0, [fast], distance).get('0:1'), 3);
  fast.onRoad = false;
  assert.equal(requestedCaravanMovement(0, [fast], distance).get('0:1'), 2);
});

test('starting-state proof rejects loose, foreign, dead, missing and duplicate provisions for human and AI owners', () => {
  for (const owner of [0, 1]) {
    const commander = unit(1, 'SUPPLY', 0, true, owner);
    const food = unit(2, 'FOOD', 0, false, owner), cart = unit(3, caravan, 0, false, owner);
    commander.cargo = [commander.id, food.id, cart.id];
    const roster = [commander, food, cart];
    assert.equal(startingConvoyState(owner, roster).complete, true);
    cart.onMap = true;
    assert.equal(startingConvoyState(owner, roster).complete, false);
    cart.onMap = false; cart.dead = true;
    assert.equal(startingConvoyState(owner, roster).complete, false);
    cart.dead = false; commander.cargo = [food.id];
    assert.equal(startingConvoyState(owner, roster).complete, false);
    commander.cargo.push(cart.id);
    const extra = unit(4, caravan, 0, false, owner);
    commander.cargo.push(extra.id);
    assert.equal(startingConvoyState(owner, [...roster, extra]).complete, false);
    assert.equal(startingConvoyState(owner, [commander, food]).complete, false);
  }
});

test('runtime audit checks every major civ and reports native failure without UI operations or success stamps', () => {
  lines.length = 0;
  const player = { Units: { getUnitIds: () => [1, 2] } };
  const nativeUnits = new Map([
    [1, { ...unit(1, 'SUPPLY', 0), type: 'SUPPLY', isOnMap: true, isCommanderUnit: true,
      armyId: 1, Movement: { maxMoves: 2 } }],
    [2, { ...unit(2, caravan, 0), type: caravan, isOnMap: true, Movement: { maxMoves: 1 } }]
  ]);
  Object.assign(context, {
    Game: { turn: 1, age: 0 }, Configuration: { getGame: () => ({ isNetworkMultiplayer: false }) },
    Players: { getAliveMajorIds: () => [0, 1], get: () => player },
    Units: { get: id => nativeUnits.get(id) }, GameInfo: { Units: { lookup: type => ({ UnitType: type, BaseMoves: 1 }) },
      Routes: { lookup: () => null } },
    Armies: { get: () => ({ getUnitIds: () => [] }) },
    GameplayMap: { getPlotDistance: (ax, ay, bx, by) => Math.abs(ax - bx), getRouteType: () => -1 }
  });
  events.get('GameStarted')();
  assert.equal(lines.filter(line => line.includes('packed starting convoy NOT verified')).length, 2);
  assert.equal(lines.filter(line => line.includes('movement allowances NOT verified')).length, 1);
  const count = lines.length;
  events.get('GameCoreEventPlaybackComplete')();
  assert.equal(lines.length, count);
  assert.doesNotMatch(source, /sendRequest|setValue|Units\.create|packUnit\(/);
});
