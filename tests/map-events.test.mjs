import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFile } from 'node:fs/promises';
import { loadModule } from './load.mjs';

const { MapEventOverlay, acceptsWorldText, readStormDisasters, mergeDisasterRecords } = await loadModule('anthroprocenia-map-events.js');
const { CivilizationTimeline, LiveTimelineFeed } = await loadModule('anthroprocenia-timeline.js');
function element() {
  return { style: {}, attrs: {}, children: [], classList: { add() {} },
    setAttribute(key, value) { this.attrs[key] = value; }, appendChild(child) { this.children.push(child); } };
}
const disaster = { key: 'storm:0', plot: 12, type: 'RANDOM_EVENT_HURRICANE_CAT_5',
  eventClass: 'CLASS_HURRICANE', name: 'Hurricane', started: 1, active: true };

test('storm recording uses native current centers including ID zero, and rerecords retain occurred events', () => {
  const rows = readStormDisasters({ numActiveStorms: 1, getActiveStormIDByIndex: () => 0,
    getStorm: () => ({ type: 8, currentPlot: 12, startTurn: 1 }),
    getActiveStormIDAtPlot: plot => plot === 11 || plot === 12 ? 0 : -1 },
  { lookup: () => ({ RandomEventType: disaster.type, Name: disaster.name, EventClass: disaster.eventClass }) }, 2, 20);
  assert.equal(rows[0].plot, 12); assert.equal(rows[0].key, 'storm:0');
  assert.deepEqual(rows[0].plots, [11, 12]); assert.equal(rows[0].started, 1);
  const occurred = { ...disaster, type: 'RANDOM_EVENT_VOLCANO_CATASTROPHIC', key: 'event:1', active: false };
  const merged = mergeDisasterRecords([disaster, occurred], [occurred], rows);
  assert.equal(merged.length, 2);
  assert.equal(merged.find(row => row.active).started, 1);
  assert.deepEqual(mergeDisasterRecords(merged, [], []), [occurred], 'ended storms disappear but this-turn eruptions/floods remain');
  assert.deepEqual(mergeDisasterRecords([], [{ ...disaster, key: 'event:storm', active: false }], rows),
    rows, 'the native occurrence and active storm cannot create duplicate alarms');
});

test('world text honors target and native visibility, including pillage yield text and observer autoplay', () => {
  const data = { targetID: 2, visibility: 2, location: { x: 3, y: 4 }, text: '+25 [icon:YIELD_GOLD]' };
  assert.equal(acceptsWorldText(data, 2, false, 2), true);
  assert.equal(acceptsWorldText(data, 1, false, 2), false);
  assert.equal(acceptsWorldText(data, 2, false, 1), false);
  assert.equal(acceptsWorldText(data, 1, true, 2), true);
  assert.equal(acceptsWorldText({ ...data, targetID: -1 }, 1, false, 2), true);
  assert.equal(acceptsWorldText({ ...data, location: { x: -0.5, y: 0 } }, 2, false, 2), false);
});

test('native ComponentID values identify storm footprints by value rather than object identity', () => {
  const rows = readStormDisasters({ numActiveStorms: 1,
    getActiveStormIDByIndex: () => ({ id: 8, type: 4, owner: -1 }),
    getStorm: id => ({ type: id.id, currentPlot: 12, startTurn: 1 }),
    getActiveStormIDAtPlot: plot => plot === 12 ? { id: 8, type: 4, owner: -1 } : null },
  { lookup: () => ({ RandomEventType: disaster.type, Name: disaster.name, EventClass: disaster.eventClass }) }, 2, 20);
  assert.deepEqual(rows[0].plots, [12]);
  assert.notEqual(rows[0].key, 'storm:[object Object]');
});

test('map markers follow projection, obey fog/viewport, and live damage/yield text fades and resets', () => {
  const document = { body: element(), createElement: element, createElementNS: element }, overlay = new MapEventOverlay(document);
  let x = 50;
  const state = { active: true, live: true, now: 100, disasters: [disaster],
    project: () => ({ x, y: 100 }), visible: () => true, compose: value => value, iconUrl: () => 'storm.png' };
  overlay.receive({ text: '-40 HP' }, 12, 100);
  overlay.receive({ text: '+25 [icon:YIELD_GOLD]' }, 12, 100);
  overlay.receive({ text: '-40 HP' }, 12, 110);
  overlay.sync(state);
  assert.equal(overlay.popups.length, 2, 'duplicate native messages are not doubled');
  assert.equal(overlay.markers[0].el.attrs['aria-label'], 'Hurricane');
  assert.equal(overlay.markers[0].el.children.length, 1, 'disasters use icons without name badges');
  assert.equal(overlay.popups[0].el.style.color, '#ff625c');
  assert.equal(overlay.popups[1].el.style.color, '#ffe4a0');
  assert.equal(overlay.popups[1].el.attrs['data-l10n-id'], '+25 [icon:YIELD_GOLD]');
  assert.notEqual(overlay.popups[0].el.style.top, overlay.popups[1].el.style.top);
  x = 90; overlay.sync({ ...state, now: 3200 });
  assert.equal(overlay.markers[0].el.style.left, '90px');
  assert.equal(overlay.popups[0].el.style.left, '90px');
  assert.ok(+overlay.popups[0].el.style.opacity < 1);
  overlay.sync({ ...state, visible: () => false });
  assert.equal(overlay.markers[0].el.style.display, 'none');
  assert.equal(overlay.popups[0].el.style.display, 'none');
  overlay.sync({ ...state, project: () => null });
  assert.equal(overlay.markers[0].el.style.display, 'none', 'offscreen/stale wrapped coordinates cannot flash');
  overlay.sync({ ...state, now: 4400 });
  assert.ok(overlay.popups.every(slot => slot.message === null && slot.el.style.display === 'none'));
  overlay.receive({ text: '-10 HP' }, 12, 4500);
  overlay.sync({ ...state, now: 4500, live: false });
  assert.ok(overlay.popups.every(slot => slot.message === null), 'scrubbing cannot replay live rewards or damage');
  overlay.sync({ ...state, active: false });
  assert.equal(overlay.markers[0].el.style.display, 'none', 'map close and game menus hide disaster markers');
  overlay.sync({ ...state, disasters: [{ ...disaster, plots: [11, 12] }],
    pathForPlot: plot => `M${plot},0Z`, visible: plot => plot === 12 });
  assert.equal(overlay.footprintPath.attrs.d, 'M12,0Z', 'footprints include only native storm tiles visible through fog');
  overlay.sync({ ...state, disasters: [{ ...disaster, plots: [11, 12] }, { ...disaster, plots: [12] }],
    pathForPlot: plot => `M${plot},0Z` });
  assert.equal(overlay.markers.filter(slot => slot.el.style.display !== 'none').length, 2);
  assert.equal(overlay.footprintPath.attrs.d, 'M11,0ZM12,0Z');
  overlay.sync({ ...state, disasters: [], pathForPlot: plot => `M${plot},0Z` });
  assert.ok(overlay.markers.every(slot => slot.el.style.display === 'none'));
  assert.equal(overlay.footprint.style.display, 'none');
  overlay.clear(); assert.equal(overlay.footprint.style.display, 'none');
});

test('workforce changes remain low in history, wars and disasters are high, and only high notices are queued', () => {
  const model = new CivilizationTimeline(0), pack = plot => plot * 1024 + 8;
  const players = { idd: [[0, 'Leader', 'Gauls'], [1, 'Leader', 'Romans']], rel: [[0, 1, 0]] };
  const observe = (turn, record, diplomacy) => model.observe(turn, [0, turn + 1, 0, '4000 BCE'],
    record, diplomacy, String, () => 'A war', { occupationCounts: (_plot, at) => [0, at ? 200 : 100],
      disasterName: row => row.name });
  observe(0, { s: 1, terr: [pack(12)], set: [[12, 'Gaulia Celtia', 1, 'City', [1, 1]]] }, players);
  const feed = new LiveTimelineFeed(); feed.accept(model.events, 0);
  observe(1, { set: [[12, 'Gaulia Celtia', 1, 'City', [1, 2]]], dis: [disaster] },
    { rel: [[0, 1, 4]] });
  const hires = model.events.find(event => /hired/.test(event.text));
  assert.equal(hires.importance, 'low'); assert.match(hires.text, /100 new artisans/);
  assert.equal(model.events.find(event => /A war began/.test(event.text)).importance, 'high');
  assert.equal(model.events.find(event => /Hurricane struck/.test(event.text)).importance, 'high');
  feed.accept(model.events, 1);
  const popped = []; for (let event; (event = feed.take());) popped.push(event);
  assert.equal(popped.length, 2); assert.ok(popped.every(event => event.importance === 'high'));
  const before = model.events.length;
  observe(2, { dis: [disaster] });
  assert.equal(model.events.length, before, 'active storms do not create a new alarm every turn');
});

test('native world anchor texts are scoped out only while the full map is open', async () => {
  const source = await readFile(new URL('../anthroprocenia/ui/map/anthroprocenia-playback.js', import.meta.url), 'utf8');
  assert.match(source, /body\.anthroprocenia-map-open world-anchor-texts,body\.anthroprocenia-map-open world-anchor-text \{ display:none!important/);
  assert.match(source, /engine\.on\('WorldTextMessage'/);
});

test('a moving storm alerts when its footprint first reaches owned land, not only its center', () => {
  const model = new CivilizationTimeline(0);
  const observe = (turn, record) => model.observe(turn, [0, turn + 1, 0, '4000 BCE'],
    record, {}, String, String, { disasterName: row => row.name });
  const away = { ...disaster, plot: 15, plots: [14, 15] };
  observe(0, { s: 1, terr: [12 * 1024 + 8], dis: [away] });
  observe(1, { dis: [{ ...away, plots: [12, 14, 15] }] });
  const events = model.events.filter(event => /Hurricane struck/.test(event.text));
  assert.equal(events.length, 1);
  assert.deepEqual(events[0].plots, [12]);
  observe(2, { dis: [away] });
  observe(3, { dis: [{ ...away, plots: [12, 14, 15] }] });
  assert.equal(model.events.filter(event => /Hurricane struck/.test(event.text)).length, 1);
});
