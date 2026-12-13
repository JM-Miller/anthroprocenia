import { test } from 'node:test';
import assert from 'node:assert/strict';
import { collectOccupationCities, updateOccupationState, buildOccupationOverlayIndex,
  occupationTileStyle, descendingStripePolygons, occupationStripeGroups, paintOccupationTile } from '../anthroprocenia/ui/map/anthroprocenia-occupation.js';

const visibility = () => 2;
const war = new Map([['1,3', 4], ['1,5', 4]]);
const update = options => updateOccupationState({ localPlayerID: 1, relationships: war, visibility,
  tileOwner: () => 1, isLand: () => true, ...options });
const occupied = { originalOwner: 1, owner: 3, occupied: true, plots: [0, 2, 8] };
const movement = (owner, steps) => ({ localPlayerID: 1, owner, steps });

test('native original owner and complete purchased territory retain blue base with red occupying stripes', () => {
  const city = { location: { x: 0, y: 0 }, originalOwner: 1, owner: 3, mostRecentTranseferType: 7,
    Happiness: { hasUnrest: true },
    getPurchasedPlots: () => [0, 2, 8, 9] };
  const map = { getLocationFromIndex: x => ({ x, y: 0 }), getRevealedState: (_, x) => x === 9 ? 0 : 2 };
  const cities = collectOccupationCities({ cities: [city], map, localPlayerID: 1, cityTransferTypes: { BY_INCORPORATE_CITY_STATE: 8 } });
  const state = update({ cities });
  assert.deepEqual(state.occupation, [[0, 1, 3], [2, 1, 3], [8, 1, 3]]);
  const overlay = buildOccupationOverlayIndex(state, { localPlayerID: 1, visibility });
  assert.deepEqual(occupationTileStyle(overlay.get(8), 3, owner => ({ 1: '#001b58', 3: '#ce2222' })[owner]),
    { baseColor: '#001b58', stripeColors: ['#ce2222'] });
  assert.equal(overlay.has(9), false);
  city.Happiness.hasUnrest = false;
  const pacified = collectOccupationCities({ cities: [city], map, localPlayerID: 1,
    cityTransferTypes: { BY_INCORPORATE_CITY_STATE: 8 } });
  assert.deepEqual(update({ previous: state, cities: pacified }).occupation, [],
    'ending unrest clears stripes without restoring the original owner or requiring peace');
  city.Happiness.hasUnrest = true;
  city.owner = 1;
  assert.equal(collectOccupationCities({ cities: [city], map, localPlayerID: 1, cityTransferTypes: { BY_INCORPORATE_CITY_STATE: 8 } })[0].occupied, false);
  city.owner = 3; city.mostRecentTranseferType = 8;
  assert.equal(collectOccupationCities({ cities: [city], map, localPlayerID: 1, cityTransferTypes: { BY_INCORPORATE_CITY_STATE: 8 } })[0].occupied, false);
});

test('same owner and explicit nonoccupation clear observed stripes without rewriting hidden ownership', () => {
  const previous = update({ cities: [occupied] });
  const state = update({ previous, cities: [{ ...occupied, owner: 1 }],
    visibility: plot => plot === 8 ? 1 : 2 });
  assert.deepEqual(state.occupation, [[8, 1, 3]]);
  assert.deepEqual(update({ previous: state, cities: [{ ...occupied, occupied: false }] }).occupation, []);
  assert.deepEqual(previous.occupation, [[0, 1, 3], [2, 1, 3], [8, 1, 3]], 'updates are immutable');
  assert.deepEqual(update({ previous, clearedPlots: [0, 8], visibility: plot => plot === 8 ? 0 : 2 }).occupation,
    [[2, 1, 3], [8, 1, 3]], 'observed razing clears only visible territory; hidden absence is not proof');
});

test('war footprints track each tile\'s latest observed occupant and clear only the war that ended', () => {
  const previous = update({ cities: [occupied], movements: [
    movement(3, [[12, 2], [15, 2]]), movement(5, [[12, 2], [18, 2]]),
    movement(1, [[20, 2]]), movement(7, [[21, 2]]),
    { ...movement(3, [[22, 2]]), atWar: false },
  ] });
  assert.deepEqual(previous.trails, [[12, 5], [15, 3], [18, 5]], 'the newest occupant owns each mark; peaceful and own-army steps leave none');
  assert.deepEqual(update({ previous }).trails, previous.trails, 'no unit history required for persistence');
  assert.deepEqual(update({ previous, movements: [movement(3, [[12, 2]])] }).trails,
    [[12, 3], [15, 3], [18, 5]], 'a newer hostile occupant replaces the previous mark');
  assert.deepEqual(update({ previous, movements: [movement(1, [[15, 2]])] }).trails,
    [[12, 5], [18, 5]], 'the owner\'s own unit returning to a tile restores it');
  const state = update({ previous: JSON.parse(JSON.stringify(previous)), relationships: new Map([['1,3', 1], ['1,5', 4]]) });
  assert.deepEqual(state.trails, [[12, 5], [18, 5]]);
  assert.deepEqual(state.occupation, previous.occupation, 'peace never clears city occupation');
  assert.deepEqual(update({ previous: state, relationships: new Map() }).trails, [], 'deleted relationship also ends this war');
  assert.deepEqual(update({ previous: update({ previous, relationships: new Map() }) }).trails, [], 'a new war does not revive old trails');
});

test('marks follow the war with the tile\'s owner, never spread to water, and vanish when the tile changes hands', () => {
  const owners = new Map([[4, 5], [6, -1], [9, 3]]);
  const tileOwner = plot => owners.has(plot) ? owners.get(plot) : 1;
  const relationships = new Map([['3,5', 4]]);
  const state = update({ relationships, tileOwner, isLand: plot => plot !== 9,
    movements: [movement(3, [[4, 2], [6, 2], [7, 2]]), movement(5, [[9, 2]])] });
  assert.deepEqual(state.trails, [[4, 3]],
    'only land owned by a civilization at war with the occupant is marked; unowned and third-party-peaceful tiles are not');
  owners.set(4, 3);
  assert.deepEqual(update({ previous: state, relationships, tileOwner }).trails, [],
    'conquest by the occupant ends the mark');
});

test('hidden and merely revealed movements never create traces, even if tiles become visible later', () => {
  const state = update({ movements: [movement(3, [[0, 0], [1, 1], [4, 2], [7, 0]])] });
  assert.deepEqual(state.trails, [[4, 3]], 'no connecting/interpolated tiles may be invented');
  const fogged = buildOccupationOverlayIndex(state, { localPlayerID: 1, visibility: () => 0 });
  assert.equal(fogged.size, 0);
  const remembered = buildOccupationOverlayIndex(state, { localPlayerID: 1, visibility: () => 1 });
  assert.equal(remembered.has(4), true, 'observed footprints survive fog until peace');
  assert.equal(remembered.has(7), false);
  assert.deepEqual(update({ previous: state, localPlayerID: 5 }).trails, [], 'local-player changes discard another viewpoint');
  assert.equal(buildOccupationOverlayIndex(state, { localPlayerID: 5, visibility }).size, 0);
  assert.deepEqual(update({ movements: [{ ...movement(3, [[8, 2]]), localPlayerID: 5 }] }).trails, []);
});

test('capture never reads hidden city ownership; native API failures are explicit', () => {
  const hiddenCity = { location: { x: 0, y: 0 }, get originalOwner() { assert.fail('Hidden city ownership read'); } };
  const map = { getLocationFromIndex: x => ({ x, y: 0 }), getRevealedState: () => 1 };
  assert.deepEqual(collectOccupationCities({ cities: [hiddenCity], map, localPlayerID: 1,
    cityTransferTypes: { BY_INCORPORATE_CITY_STATE: 8 } }), []);
  assert.throws(() => collectOccupationCities({ cities: [], map, localPlayerID: 1, cityTransferTypes: {} }), /CityTransferTypes/);
  assert.throws(() => update({ previous: { version: 99 } }), /Unsupported/);
  assert.throws(() => updateOccupationState({ localPlayerID: 1, relationships: war, visibility, tileOwner: () => 1 }), /land classification/);
  assert.deepEqual(update({ previous: undefined }).occupation, [], 'legacy frames migrate without inferred occupation');
  assert.throws(() => update({ movements: [{ localPlayerID: 1, owner: 3, steps: [[8]] }] }), /visibility at traversal/);
});

test('version 1 states keep rendering their stripes but updates rebuild marks from fresh observations', () => {
  const legacy = { version: 1, localPlayerID: 1, occupation: [[0, 1, 3]], trails: [[3, [12, 15]], [5, [12]]] };
  const index = buildOccupationOverlayIndex(legacy, { localPlayerID: 1, visibility });
  assert.deepEqual(index.get(12), { kind: 'trail', stripeOwners: [3, 5] }, 'historical frames retain coincident legacy stripes');
  assert.deepEqual(index.get(15), { kind: 'trail', stripeOwners: [3] });
  const migrated = update({ previous: legacy, movements: [movement(3, [[15, 2]])] });
  assert.equal(migrated.version, 2);
  assert.deepEqual(migrated.occupation, [[0, 1, 3]], 'city occupation survives migration');
  assert.deepEqual(migrated.trails, [[15, 3]], 'per-occupant history cannot be invented from legacy trails');
});

test('coincident hostile traces keep the newest occupant; city occupation takes visual precedence', () => {
  const state = update({ cities: [occupied], movements: [movement(5, [[0, 2], [12, 2]]), movement(3, [[12, 2]])] });
  const index = buildOccupationOverlayIndex(state, { localPlayerID: 1, visibility });
  assert.deepEqual(index.get(0), { kind: 'occupation', baseOwner: 1, stripeOwners: [3] });
  assert.deepEqual(index.get(12), { kind: 'trail', stripeOwners: [3] }, 'the latest observed occupant owns the mark');
  assert.deepEqual(state.trails, [[0, 5], [12, 3]], 'precedence does not remove traces');
});

test('legacy footprints on unowned and occupant-owned tiles keep contrasting display bases, without claiming ownership', () => {
  const legacy = { version: 1, localPlayerID: 1, occupation: [[0, 1, 3]], trails: [[3, [0, 12, 15]]] };
  const index = buildOccupationOverlayIndex(legacy, { localPlayerID: 1, visibility });
  const colors = owner => ({ 1: 'darkblue', 3: 'red', 5: 'yellow' })[owner];
  const options = { localPlayerID: 1, terrainColor: 'forestgreen' };
  assert.deepEqual(occupationTileStyle(index.get(12), -1, colors, options),
    { baseColor: 'forestgreen', stripeColors: ['red'] });
  assert.deepEqual(occupationTileStyle(index.get(15), 3, colors, options),
    { baseColor: 'darkblue', stripeColors: ['red'] });
  assert.deepEqual(occupationTileStyle(index.get(15), 5, colors, options),
    { baseColor: 'yellow', stripeColors: ['red'] });
  assert.equal(Object.hasOwn(index.get(15), 'baseOwner'), false, 'trail overlays never claim a territory owner');
  assert.deepEqual(occupationTileStyle(index.get(0), -1, colors, options),
    { baseColor: 'darkblue', stripeColors: ['red'] }, 'true occupation always keeps its original base');
  assert.throws(() => occupationTileStyle(index.get(12), -1, colors), /terrain color/);
  assert.throws(() => occupationTileStyle(index.get(15), 3, colors), /localPlayerID/);
});

test('stripes descend top-left to bottom-right and stay inside the tile, with base painted first', () => {
  const square = [[0, 0], [20, 0], [20, 20], [0, 20]];
  const geometry = { spacing: 8, width: 3, phase: 0 };
  const bands = descendingStripePolygons(square, geometry);
  assert.deepEqual(bands, descendingStripePolygons(square, geometry), 'geometry is deterministic');
  let descendingEdges = 0;
  for (const { vertices, band } of bands) {
    for (let i = 0; i < vertices.length; i++) {
      const [x, y] = vertices[i], [nx, ny] = vertices[(i + 1) % vertices.length];
      assert.ok(x >= -1e-10 && x <= 20 + 1e-10 && y >= -1e-10 && y <= 20 + 1e-10);
      const p = (y - x) / Math.SQRT2;
      assert.ok(p >= band * 8 - 1e-10 && p <= band * 8 + 3 + 1e-10);
      if (Math.abs(nx - x) > 1e-9 && Math.abs(ny - y) > 1e-9) {
        assert.ok(Math.abs((ny - y) / (nx - x) - 1) < 1e-9, 'diagonal edges must have screen slope +1, not -1');
        descendingEdges++;
      }
    }
  }
  assert.ok(descendingEdges > 0);
  const area = vertices => Math.abs(vertices.reduce((sum, [x, y], i) => {
    const [nx, ny] = vertices[(i + 1) % vertices.length]; return sum + x * ny - nx * y;
  }, 0)) / 2;
  assert.ok(bands.reduce((sum, b) => sum + area(b.vertices), 0) < 400, 'base color must remain visible between bands');
  const fills = [], calls = [];
  const context = { beginPath() {}, moveTo() {}, lineTo() {}, closePath() {},
    save() { calls.push('save'); }, restore() { calls.push('restore'); }, fill() { fills.push(this.fillStyle); } };
  paintOccupationTile(context, square, { baseColor: 'darkblue', stripeColors: ['red'] }, geometry);
  assert.equal(fills[0], 'darkblue');
  assert.ok(fills.slice(1).every(color => color === 'red'));
  assert.deepEqual(calls, ['save', 'restore']);
  assert.throws(() => descendingStripePolygons(square, { spacing: 3, width: 3 }), /spacing/);
});

test('native stripe batches group all tiles by color without issuing per-tile fills', () => {
  const state = update({ cities: [{ ...occupied, plots: [0, 1] }] });
  const overlays = buildOccupationOverlayIndex(state, { localPlayerID: 1, visibility });
  const verticesForPlot = plot => {
    const x = plot * 20; return [[x, 0], [x + 20, 0], [x + 20, 20], [x, 20]];
  };
  const colorForOwner = owner => owner === 3 ? 'red' : 'blue';
  const groups = occupationStripeGroups(overlays, { verticesForPlot, colorForOwner });
  assert.deepEqual([...groups.keys()], ['red']);
  assert.equal(groups.get('red').length, descendingStripePolygons(verticesForPlot(0)).length +
    descendingStripePolygons(verticesForPlot(1)).length, 'two tiles share one fill group');
  assert.deepEqual(groups, occupationStripeGroups(overlays, { verticesForPlot, colorForOwner }));
  assert.throws(() => occupationStripeGroups(overlays, { colorForOwner }), /tile vertices/);
});
