import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFile } from 'node:fs/promises';
import vm from 'node:vm';

const source = await readFile(new URL('../anthroprocenia/maps/anthro-duplicate-starts.js', import.meta.url), 'utf8');
const width = 64, height = 40;
const neighbors = plot => {
  const x = plot % width, y = Math.floor(plot / width), shift = y & 1;
  return [[x + 1, y], [x - 1, y], [x + shift, y + 1], [x + shift - 1, y + 1],
    [x + shift, y - 1], [x + shift - 1, y - 1]]
    .filter(([a, b]) => a >= 0 && a < width && b >= 0 && b < height).map(([a, b]) => b * width + a);
};
const context = vm.createContext({ engine: { on() {} } });
vm.runInContext(source.replace(/^export /gm, ''), context);
const plan = (...args) => Array.from(context.planDuplicateStarts(...args), row => ({ ...row }));

test('63-player duplicate groups are connected by literal tile edges without collisions or moving unique starts', () => {
  const players = Array.from({ length: 63 }, (_, id) => ({
    id, civilization: `CIV_${id % 31}`, plot: Math.floor(id / 8) * 4 * width + (id % 8) * 8 + width + 1,
  }));
  const assignments = plan(players, neighbors, () => true, plot => plot % 7);
  const positions = new Map(players.map(player => [player.id, player.plot]));
  for (const { id, plot } of assignments) positions.set(id, plot);
  assert.equal(new Set(positions.values()).size, 63);
  for (const civilization of new Set(players.map(player => player.civilization))) {
    const group = players.filter(player => player.civilization === civilization);
    const reached = new Set([positions.get(group[0].id)]);
    for (let count = 0; count < group.length; count++) for (const player of group) {
      const plot = positions.get(player.id);
      if (neighbors(plot).some(point => reached.has(point))) reached.add(plot);
    }
    assert.equal(reached.size, group.length);
  }
  assert.deepEqual(plan(players, neighbors, () => true, plot => plot % 7), assignments);
});

test('clusters avoid illegal terrain and other anchors and keep singleton starts untouched', () => {
  const players = [{ id: 0, civilization: 'A', plot: 65 }, { id: 1, civilization: 'A', plot: 130 },
    { id: 2, civilization: 'B', plot: 66 }];
  const result = plan(players, neighbors, plot => plot !== 64 && plot !== 1, () => 0);
  assert.equal(result.some(row => row.id === 2 || row.plot === 66 || row.plot === 64 || row.plot === 1), false);
  assert.ok(neighbors(result[0].plot).includes(result[1].plot));
  assert.throws(() => plan(players, () => [], () => true, () => 0), /Cannot place/);
});

test('isolated original starts relocate to a connected legal group instead of failing generation unnecessarily', () => {
  const players = [{ id: 0, civilization: 'A', plot: 1 }, { id: 1, civilization: 'A', plot: 5 }];
  const result = plan(players, plot => plot === 200 ? [201] : plot === 201 ? [200] : [],
    () => true, () => 0, function* () { yield 200; yield 201; });
  assert.deepEqual(result, [{ id: 0, plot: 200 }, { id: 1, plot: 201 }]);
});

test('map generation runs the existing fertility/cultural hook before clustering and never changes authored TSL maps', () => {
  let generate, reassigned = 0, recalculated = 0;
  const runtime = vm.createContext({
    engine: { on: (_name, callback) => { generate = callback; } },
    Configuration: { getMapValue: () => 'AnthroColossalEarth' },
    FertilityBuilder: { recalculate() { recalculated++; } },
    StartPositioner: { setStartPosition() { reassigned++; } },
  });
  vm.runInContext(source.replace(/^export /gm, ''), runtime);
  const original = runtime.FertilityBuilder.recalculate;
  generate(); runtime.FertilityBuilder.recalculate();
  assert.equal(recalculated, 1);
  assert.equal(reassigned, 0);
  assert.equal(runtime.FertilityBuilder.recalculate, original);
});

test('random-map hook applies native terrain guards and writes adjacent major-player starts after assignment', () => {
  let generate, recalculated = false;
  const starts = new Map(), writes = [];
  const runtime = vm.createContext({
    engine: { on: (_name, callback) => { generate = callback; } }, console: { log() {} },
    Configuration: { getMapValue: () => null }, ResourceTypes: { NO_RESOURCE: -1 },
    Players: { getAliveMajorIds: () => [0, 1, 2], get: id => ({ civilizationType: id === 2 ? 'B' : 'A' }) },
    FertilityBuilder: { recalculate() { starts.set(0, 65); starts.set(1, 130); starts.set(2, 66); recalculated = true; } },
    GameplayMap: {
      getGridWidth: () => width, getGridHeight: () => height,
      getAdjacentPlotLocation: (loc, direction) => {
        const plot = neighbors(loc.y * width + loc.x)[direction];
        return plot === undefined ? null : { x: plot % width, y: Math.floor(plot / width) };
      },
      isWater: x => x === 0, isMountain: () => false, isNaturalWonder: () => false, getResourceType: () => -1,
    },
    StartPositioner: {
      getStartPosition: id => starts.get(id), getPlotFertilityForCoord: () => 10,
      setStartPosition(plot, id) { assert.ok(recalculated); starts.set(id, plot); writes.push(id); },
    },
  });
  vm.runInContext(source.replace(/^export /gm, ''), runtime);
  generate(); runtime.FertilityBuilder.recalculate();
  assert.deepEqual(writes, [0, 1]);
  assert.equal(starts.get(2), 66);
  assert.ok(neighbors(starts.get(0)).includes(starts.get(1)));
});

test('Historical Homelands on Randomized bypasses the global duplicate relocation hook', () => {
  let generate, recalculated = 0;
  const runtime = vm.createContext({
    engine: { on: (_name, callback) => { generate = callback; } },
    Configuration: { getMapValue: key => key === 'Script' ?
      '{anthroprocenia_map_history}maps/anthro-earthlike-voronoi.js' : key === 'CivilizationTSL' ? true : null },
    FertilityBuilder: { recalculate() { recalculated++; } },
    GameplayMap: { getGridWidth() { assert.fail('historical placement must own duplicate assignment'); } },
  });
  vm.runInContext(source.replace(/^export /gm, ''), runtime);
  generate(); runtime.FertilityBuilder.recalculate();
  assert.equal(recalculated, 1);
});
