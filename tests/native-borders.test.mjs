import { test } from 'node:test';
import assert from 'node:assert/strict';
import { installCityBorderGuard } from '../anthroprocenia/ui/map/anthroprocenia-native-borders.js';

function world() {
  let owner = 1, center = 0, allocations = 0, nextTimer = 0;
  const events = new Map(), timers = new Map(), errors = [], writes = [], clears = [];
  const original = () => assert.fail('Unsafe native ownership callback was retained');
  const layer = {
    borderOverlayMap: new Map(), ownedPlotMap: new Map(), onPlotOwnershipChanged: original,
    findCityCenterIndexForPlotIndex: () => center,
    getBorderOverlay(plot) {
      allocations++;
      const overlay = { setPlotGroups: index => writes.push(index), clearPlotGroups: index => clears.push(index) };
      this.borderOverlayMap.set(plot, overlay);
      return overlay;
    },
  };
  const engine = {
    on(name, fn) { if (!events.has(name)) events.set(name, new Set()); events.get(name).add(fn); },
    off(name, fn) { events.get(name)?.delete(fn); },
  };
  engine.on('PlotOwnershipChanged', original);
  const guard = installCityBorderGuard(layer, {
    engine, noPlayer: -1, report: message => errors.push(message),
    map: { getIndexFromLocation: location => location.x, getLocationFromIndex: x => ({ x, y: 0 }), getOwner: () => owner },
    players: { get: id => id >= 0 ? { id } : undefined },
    schedule(fn) { timers.set(++nextTimer, fn); return nextTimer; }, cancel: id => timers.delete(id),
  });
  return { layer, guard, events, timers, errors, writes, clears, original,
    owner(value) { owner = value; }, center(value) { center = value; }, allocations: () => allocations,
    event(owner) { for (const fn of events.get('PlotOwnershipChanged')) fn({ location: { x: 8, y: 0 }, priorOwner: 1, owner }); },
    tick() { const work = [...timers.values()]; timers.clear(); for (const fn of work) fn(); },
  };
}

test('thousands of already-unowned ownership notifications allocate zero orphan native overlays', () => {
  const w = world(); w.owner(-1);
  for (let i = 0; i < 10000; i++) w.event(-1);
  assert.equal(w.allocations(), 0);
  assert.equal(w.timers.size, 0);
  assert.equal(w.layer.ownedPlotMap.size, 0);
  assert.equal(w.events.get('PlotOwnershipChanged').size, 1);
});

test('valid ownership reuses one city overlay including center plot zero and clears it on release', () => {
  const w = world();
  for (let i = 0; i < 1000; i++) w.event(1);
  assert.equal(w.allocations(), 1);
  assert.equal(w.layer.ownedPlotMap.get(8), 0);
  w.owner(-1); w.event(-1);
  assert.equal(w.allocations(), 1);
  assert.equal(w.layer.ownedPlotMap.has(8), false);
  assert.equal(w.clears.length, 1000);
});

test('settlement initialization retries without allocating invalid overlays; stale and unresolved work is bounded', () => {
  const w = world(); w.center(-1); w.event(1);
  assert.equal(w.allocations(), 0);
  w.center(4); w.tick();
  assert.equal(w.allocations(), 1);
  assert.equal(w.layer.ownedPlotMap.get(8), 4);
  w.center(-1); w.event(1);
  for (let i = 0; i < 5; i++) w.tick();
  assert.equal(w.allocations(), 1);
  assert.equal(w.timers.size, 0);
  assert.equal(w.errors.length, 1);
  w.center(5);
  for (const fn of w.events.get('CityInitialized')) fn();
  w.tick();
  assert.equal(w.layer.ownedPlotMap.get(8), 5, 'late settlement initialization restores the deferred border');
  assert.equal(w.allocations(), 2);
  w.center(-1);
  w.event(1); w.owner(-1); w.event(-1); w.tick();
  assert.equal(w.allocations(), 2);
  w.guard.dispose();
  w.guard.dispose();
  assert.equal(w.layer.onPlotOwnershipChanged, w.original);
  assert.equal(w.events.get('PlotOwnershipChanged').size, 1);
});
