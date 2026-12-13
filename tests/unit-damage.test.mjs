import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFile } from 'node:fs/promises';
import vm from 'node:vm';
import { damageLoss } from '../anthroprocenia/ui/units/anthroprocenia-supply.js';
const source = await readFile(new URL('../anthroprocenia/ui/units/anthroprocenia-unit-damage.js', import.meta.url), 'utf8');
function fixture() {
  const handlers = new Map(), timers = new Map(), events = [], registered = [], removed = [];
  let time = 0, nextTimer = 0;
  function element() {
    const children = [];
    return { children, style: {}, classList: { add() {}, contains: () => false },
      setAttribute() {}, appendChild(child) { children.push(child); },
      remove() {} };
  }
  const root = element(), body = element();
  const unit = { id: { owner: 0, id: 1 }, isOnMap: true, armyId: 1,
    location: { x: 3, y: 4 }, Health: { maxDamage: 100 } };
  const carrier = { id: { owner: 0, id: 2 }, isOnMap: true, location: { x: 6, y: 7 }, Health: { maxDamage: 100 } };
  const roster = [unit, carrier];
  const context = vm.createContext({
    damageLoss,
    WorldAnchorTextManager: { instance: { Root: root } },
    engine: { on: (name, callback) => handlers.set(name, callback) },
    Units: { get: id => roster.find(unit => JSON.stringify(unit.id) === JSON.stringify(id)) },
    Armies: { get: () => ({ getCommanderId: () => carrier.id }) },
    Players: { getAlive: () => [{ Units: { getUnitIds: () => roster.map(unit => unit.id) } }] },
    GameContext: { localObserverID: 0 }, PlayerIds: { NO_PLAYER: -1 },
    GameplayMap: { getRevealedState: () => 2 },
    document: { body, head: element(), createElement: element },
    window: { dispatchEvent: event => events.push(event) },
    CustomEvent: class { constructor(type, options) { this.type = type; this.detail = options.detail; } },
    WorldAnchors: { RegisterFixedWorldAnchor: location => { registered.push(location); return registered.length - 1; },
      UnregisterFixedWorldAnchor: handle => removed.push(handle) },
    Date: { now: () => time }, clearTimeout: id => timers.delete(id),
    setTimeout: (callback, delay) => { const id = ++nextTimer; timers.set(id, { callback, time: time + delay }); return id; }
  });
  vm.runInContext(source.replace(/^import .*;\r?\n/gm, '').replace(/^export \{.*\};\r?\n/gm, '').replace(/^export /gm, ''), context);
  function advance(duration) {
    const end = time + duration;
    while (true) {
      const next = [...timers].filter(([, timer]) => timer.time <= end).sort((a, b) => a[1].time - b[1].time)[0];
      if (!next) break;
      time = next[1].time; timers.delete(next[0]); next[1].callback();
    }
    time = end;
  }
  handlers.get('GameStarted')();
  const damage = (oldDamage, newDamage) => handlers.get('UnitDamageChanged')({ unit: unit.id, oldDamage, newDamage });
  return { context, handlers, advance, damage, unit, carrier, roster, root, events, registered, removed };
}
test('healing has no popup and lethal loss is capped; native anchors are red and removed including handle zero', () => {
  const f = fixture();
  f.damage(10, 0); f.advance(150); assert.equal(f.events.length, 0);
  f.damage(90, 125); f.advance(150);
  assert.equal(f.events[0].detail.text, '-10');
  assert.equal(f.root.children[0].children[0].style.color, '#ff625c');
  f.advance(7000); assert.deepEqual(f.removed, [0]);
  assert.throws(() => f.context.damageLoss(0, NaN, 100), /invalid native health/);
});
test('packed and lethal damage uses cached carrier position; hidden damage and observer changes are suppressed', () => {
  const f = fixture(); f.unit.isOnMap = false;
  f.damage(0, 10); f.advance(150);
  assert.deepEqual({ ...f.events[0].detail.location }, f.carrier.location);
  f.roster.splice(0, 1); f.damage(10, 20); f.advance(150);
  assert.equal(f.events[1].detail.text, '-10');
  f.context.GameplayMap.getRevealedState = () => 1;
  f.damage(20, 30); f.advance(150); assert.equal(f.events.length, 2);
  f.context.GameplayMap.getRevealedState = () => 2;
  f.damage(30, 40); f.context.GameContext.localObserverID = 1;
  f.handlers.get('LocalPlayerChanged')(); f.advance(150); assert.equal(f.events.length, 2);
});
test('only a matching visible native damage message suppresses the supplemental text', () => {
  for (const targetID of [0, 1]) {
    const f = fixture();
    f.damage(0, 10);
    f.handlers.get('WorldTextMessage')({ targetID, location: f.unit.location, text: '-10' });
    f.advance(150);
    assert.equal(f.events.length, targetID === 0 ? 0 : 1);
  }
});
test('coalesced damage emits only the loss not already represented by native HP text', () => {
  const f = fixture();
  f.damage(0, 10); f.damage(10, 20);
  f.handlers.get('WorldTextMessage')({ targetID: 0, location: f.unit.location, text: '-10' });
  f.advance(150);
  assert.equal(f.events[0].detail.text, '-10');
});
test('damage at separate locations stays separate and yield-loss messages cannot suppress HP text', () => {
  const f = fixture();
  f.damage(0, 10);
  f.unit.location = { x: 8, y: 9 };
  f.damage(10, 20);
  f.handlers.get('WorldTextMessage')({ targetID: 0, location: f.unit.location, text: '-10 [icon:YIELD_GOLD]' });
  f.advance(150);
  assert.equal(f.events.length, 2);
  assert.deepEqual(f.events.map(event => ({ ...event.detail.location })), [{ x: 3, y: 4 }, { x: 8, y: 9 }]);
});
