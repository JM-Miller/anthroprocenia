import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFile } from 'node:fs/promises';
import vm from 'node:vm';

const source = await readFile(new URL('../anthroprocenia/ui/units/anthroprocenia-war-canoes.js', import.meta.url), 'utf8');

function runtime(network = false, host = 0) {
  const canoes = [
    { id: { owner: 0, id: 1 }, type: 'UNIT_ANTHRO_WAR_CANOES', damage: 0 },
    { id: { owner: 1, id: 2 }, type: 'UNIT_ANTHRO_WAR_CANOES', damage: 90 },
    { id: { owner: 0, id: 3 }, type: 'UNIT_GALLEY', damage: 0 },
  ];
  for (const unit of canoes) {
    unit.Health = { damageUnit(amount) {
      unit.damage += amount;
      if (unit.damage >= 100) canoes.splice(canoes.indexOf(unit), 1);
    } };
  }
  let activate;
  const context = vm.createContext({
    engine: { on(name, callback) { assert.equal(name, 'PlayerTurnActivated'); activate = callback; } },
    Game: { turn: 1 },
    Configuration: { getGame: () => ({ isNetworkMultiplayer: network, getValue: () => 123 }) },
    Network: { getHostPlayerId: () => host },
    GameContext: { localPlayerID: 0 },
    Players: { get: owner => ({ Units: { getUnitIds: () => canoes.filter(unit => unit.id.owner === owner).map(unit => unit.id) } }) },
    Units: {
      get: id => canoes.find(unit => unit.id === id),
    },
    GameInfo: { Units: { lookup: type => ({ UnitType: type }) } },
    console: { log() {} },
  });
  vm.runInContext(source.replace(/^export /gm, ''), context);
  return { context, canoes, activate };
}

test('seeded turn damage spans the inclusive 10-25 range and is reproducible', () => {
  const { context } = runtime();
  const values = new Set();
  for (let turn = 1; turn <= 1024; turn++) {
    const id = { owner: 0, id: 1 };
    const amount = context.warCanoeDamage(123, turn, 0, id);
    assert.equal(amount, context.warCanoeDamage(123, turn, 0, id));
    assert.ok(Number.isInteger(amount) && amount >= 10 && amount <= 25);
    values.add(amount);
  }
  assert.equal(values.size, 16);
});

test('human and AI canoes take lethal native damage once per owner turn, but upgrades do not', () => {
  const { context, canoes, activate } = runtime();
  const event = owner => ({ player: owner, firstTimeThisTurn: true });
  activate(event(0));
  const firstDamage = canoes[0].damage;
  assert.ok(firstDamage >= 10 && firstDamage <= 25);
  activate(event(0));
  activate({ player: 0, firstTimeThisTurn: false });
  assert.equal(canoes[0].damage, firstDamage);
  assert.equal(canoes[2].damage, 0);
  activate(event(1));
  assert.equal(canoes.some(unit => unit.id.owner === 1), false);
  context.Game.turn++;
  activate(event(0));
  assert.ok(canoes[0].damage > firstDamage);
  canoes[0].type = 'UNIT_GALLEY';
  const upgradedDamage = canoes[0].damage;
  context.Game.turn++;
  activate(event(0));
  assert.equal(canoes[0].damage, upgradedDamage);
});

test('multiplayer clients do not duplicate the host damage and missing native APIs surface errors', () => {
  const client = runtime(true, 1);
  client.activate({ player: 0, firstTimeThisTurn: true });
  assert.equal(client.canoes[0].damage, 0);
  const host = runtime(true, 0);
  host.activate({ player: 0, firstTimeThisTurn: true });
  assert.ok(host.canoes[0].damage >= 10);
  const invalid = runtime();
  delete invalid.canoes[0].Health.damageUnit;
  assert.throws(() => invalid.activate({ player: 0, firstTimeThisTurn: true }), /damage API is unavailable/);
});
