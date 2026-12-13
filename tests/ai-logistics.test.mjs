import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFile } from 'node:fs/promises';
import vm from 'node:vm';
import { SUPPLY_LINE, FOOD_SHIPMENT, WEAPONS_SHIPMENT, supplyUnitKey } from '../anthroprocenia/ui/units/anthroprocenia-supply.js';

const source = await readFile(new URL('../anthroprocenia/ui/units/anthroprocenia-ai-logistics.js', import.meta.url), 'utf8');
function runtime({ network = false, host = 0 } = {}) {
  const definitions = new Map([
    [SUPPLY_LINE, 'CORE_CLASS_SUPPORT'], [FOOD_SHIPMENT, 'CORE_CLASS_SUPPORT'],
    [WEAPONS_SHIPMENT, 'CORE_CLASS_SUPPORT'], ['UNIT_SETTLER', 'CORE_CLASS_SUPPORT'],
    ['UNIT_WARRIOR', 'CORE_CLASS_MILITARY'], ['UNIT_ARMY_COMMANDER', 'CORE_CLASS_SUPPORT'],
    ['UNIT_CARRIER_COMMANDER', 'CORE_CLASS_SUPPORT'], ['UNIT_GALLEY', 'CORE_CLASS_MILITARY'],
  ].map(([UnitType, CoreClass]) => [UnitType, { UnitType, CoreClass, FormationClass:
    [FOOD_SHIPMENT, WEAPONS_SHIPMENT, 'UNIT_SETTLER'].includes(UnitType) ? 'FORMATION_CLASS_CIVILIAN' : null }]));
  const unit = (id, type, x = 0, onMap = true, owner = 1) =>
    ({ id: { id, owner }, type, isOnMap: onMap, location: { x, y: 0 }, Health: { isDead: false } });
  const supply = unit(1, SUPPLY_LINE), food = unit(2, FOOD_SHIPMENT, 1);
  const army = unit(3, 'UNIT_ARMY_COMMANDER'), warrior = unit(4, 'UNIT_WARRIOR', -1, false);
  const ship = unit(5, 'UNIT_GALLEY'), settler = unit(6, 'UNIT_SETTLER', -1, false);
  const carrier = unit(7, 'UNIT_CARRIER_COMMANDER'), weapons = unit(8, WEAPONS_SHIPMENT, -1, false);
  const units = [supply, food, army, warrior, ship, settler, carrier, weapons];
  const armies = new Map([[1, [supply.id, food.id]], [3, [army.id, warrior.id]],
    [5, [ship.id, settler.id]], [7, [carrier.id, weapons.id]]]);
  for (const commander of [supply, army, ship, carrier]) {
    commander.isCommanderUnit = true;
    commander.armyId = commander.id.id;
  }
  const player = { id: 1, isHuman: false, isMajor: true, isAlive: true,
    Units: { getUnitIds: () => units.map(unit => unit.id) } };
  const handlers = new Map(), logs = [], warnings = [];
  const context = vm.createContext({
    SUPPLY_LINE, FOOD_SHIPMENT, WEAPONS_SHIPMENT, supplyUnitKey,
    engine: { on: (name, callback) => handlers.set(name, callback) },
    Configuration: { getGame: () => ({ isNetworkMultiplayer: network }) },
    Network: { getHostPlayerId: () => host }, GameContext: { localPlayerID: 0 },
    Game: { age: 'AGE_ANTIQUITY', turn: 1 },
    Players: { get: id => id === 1 ? player : { id, isHuman: true } },
    Units: { get: id => units.find(unit => supplyUnitKey(unit.id) === supplyUnitKey(id)) },
    Armies: { get: id => armies.has(id) ? { getUnitIds: () => armies.get(id) } : null },
    GameInfo: { Units: { lookup: type => definitions.get(type) } },
    GameplayMap: { getPlotDistance: (x, y, a, b) => Math.abs(x - a) + Math.abs(y - b) },
    console: { log: message => logs.push(message), warn: message => warnings.push(message) },
  });
  vm.runInContext(source.replace(/^import .*;\r?\n/gm, '').replace(/^export /gm, ''), context);
  const activate = player => handlers.get('PlayerTurnActivated')({ player, firstTimeThisTurn: true });
  const snapshot = () => context.aiCargoSnapshot(player, units, context.Armies.get, context.GameInfo.Units.lookup,
    (a, b) => Math.abs(a.x - b.x));
  return { context, units, player, armies, logs, warnings, activate, snapshot };
}

test('diagnostics count real off-map cargo for army, naval, carrier and Supply commanders separately', () => {
  const state = runtime();
  assert.deepEqual({ ...state.snapshot() }, { commanders: 4, loadedCommanders: 3, packedMilitary: 1,
    packedCivilian: 2, supplyLines: 1, suppliedLines: 0, looseFood: 1, adjacentUnpackedShipments: 1 });
  state.units[1].isOnMap = false;
  const packed = state.snapshot();
  assert.equal(packed.suppliedLines, 1);
  assert.equal(packed.packedCivilian, 3);
  state.units[1].Health.isDead = true;
  assert.equal(state.snapshot().suppliedLines, 0, 'dead provisions never count as supplies');
});

test('missing native army, missing definition, missing cargo and foreign ownership fail explicitly', () => {
  for (const failure of ['army', 'definition', 'cargo', 'owner']) {
    const state = runtime();
    if (failure === 'army') state.armies.delete(1);
    if (failure === 'definition') state.units[0].type = 'UNDEFINED_UNIT';
    if (failure === 'cargo') state.armies.get(1).push({ owner: 1, id: 999 });
    if (failure === 'owner') state.armies.get(1).push({ owner: 2, id: 2 });
    assert.throws(state.snapshot, /Anthro AI logistics:/, failure);
  }
});

test('only host AI snapshots run; unchanged snapshots deduplicate and next activation audits actual packing', () => {
  const client = runtime({ network: true, host: 1 });
  client.activate(1);
  assert.equal(client.warnings.length, 0);
  const host = runtime({ network: true, host: 0 });
  host.activate(1);
  assert.match(host.warnings[0], /unpacked provisions remain.*No UI packing fallback/);
  host.activate(1);
  assert.equal(host.warnings.length, 1, 'no retry-command or duplicate diagnostic spam');
  host.units[1].isOnMap = false;
  host.activate(0);
  assert.equal(host.logs.length, 1, 'previous AI is audited after its native simulation turn');
  assert.match(host.logs[0], /"suppliedLines":1/);
  host.context.Game.turn++;
  host.activate(1);
  assert.equal(host.logs.length, 2, 'new turn gets its own snapshot');
  host.player.isHuman = true;
  host.context.Game.turn++;
  host.activate(1);
  assert.equal(host.logs.length, 2, 'human control is never audited or commanded');
});

test('native adjacency and roster ownership exclude distant and hostile loose cargo', () => {
  const state = runtime();
  state.units[1].location.x = 2;
  assert.equal(state.snapshot().adjacentUnpackedShipments, 0);
  state.units[1].location.x = 1;
  state.units[1].id.owner = 2;
  state.armies.get(1).splice(1);
  const snapshot = state.snapshot();
  assert.equal(snapshot.looseFood, 0);
  assert.equal(snapshot.adjacentUnpackedShipments, 0);
});

test('support-class unique founders count as civilian cargo rather than disappearing from diagnostics', () => {
  const state = runtime(), founder = { id:{owner:1,id:9},type:'UNIT_ZAMINDAR',isOnMap:false,Health:{isDead:false} };
  state.units.push(founder);
  state.armies.get(5).push(founder.id);
  const lookup = state.context.GameInfo.Units.lookup;
  state.context.GameInfo.Units.lookup = type => type === 'UNIT_ZAMINDAR' ?
    { UnitType:type,CoreClass:'CORE_CLASS_SUPPORT',FormationClass:'FORMATION_CLASS_SUPPORT',FoundCity:1 } : lookup(type);
  assert.equal(state.snapshot().packedCivilian,3);
  assert.equal(state.snapshot().packedMilitary,1);
});
