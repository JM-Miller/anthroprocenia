import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFile } from 'node:fs/promises';
import { performance } from 'node:perf_hooks';
import vm from 'node:vm';
import { loadModule } from './load.mjs';

const timeline = await loadModule('anthroprocenia-timeline.js');
const source = await readFile(new URL('../anthroprocenia/ui/map/anthroprocenia-playback.js', import.meta.url), 'utf8');
function slice(name) {
  const start = source.indexOf(`function ${name}(`);
  assert.ok(start >= 0, name);
  let depth = 0, end = source.indexOf('{', start);
  for (; end < source.length; end++) {
    if (source[end] === '{') depth++;
    else if (source[end] === '}' && --depth === 0) break;
  }
  return source.slice(start, end + 1);
}
function workload() {
  const events = Array.from({ length: 60000 }, (_, i) => ({
    turn: Math.floor(i / 60), date: `${Math.floor(i / 60)} CE`,
    text: `Settlement ${i % 60} hired new scholars & artisans.`,
    details: 'Recorded workforce changes, with complete historical evidence.',
    importance: i % 3 ? 'medium' : 'high', plots: [i % 1000],
  }));
  const counts = { grouped: 0, serialized: 0, queries: 0, writes: 0 };
  const state = { key: '1|1000', complete: true, events, start: 0, html: '' };
  const rows = { scrollWidth: 8800, clientWidth: 880, scrollLeft: 0,
    set innerHTML(value) { this.html = value; counts.writes++; },
    get innerHTML() { return this.html; }, querySelectorAll() { counts.queries++; return []; } };
  const ctx = vm.createContext({
    ...timeline, worldTimelineState: state, mapVisible: true, historyControlsExpanded: true,
    fogMode: false, gameOverlayActive: () => false, manifest: { rev: 1 },
    frames: Array.from({ length: 1000 }, (_, turn) => [0, turn + 1]), Game: { age: 0, turn: 1000 },
    playing: false, pos: 0, ps: n => n, nowMs: () => 0, escHtml: value => String(value).replace(/&/g, '&amp;'),
    highlightChronicleEvent() {}, syncWorldScrollbar() {}, err: assert.fail,
    els: { worldTimelineRows: rows, worldTimelinePage: {}, worldTimelinePrev: {}, worldTimelineNext: {} },
    groupTimelineEvents(events, significance) { counts.grouped += events.length; return timeline.groupTimelineEvents(events, significance); },
  });
  vm.runInContext(['syncWorldTimeline', 'worldTimelineRowsHtml', 'datedTimelineRowsHtml',
    'worldTimelineEventAt', 'syncWorldTimelineHighlights'].map(slice).join('\n'), ctx);
  const render = ctx.worldTimelineRowsHtml;
  ctx.worldTimelineRowsHtml = (...args) => { counts.serialized++; return render(...args); };
  return { ctx, counts, state, rows, events };
}
test('Chronicle long-history idle and playback workload', t => {
  const { ctx, counts, rows } = workload();
  ctx.syncWorldTimeline();
  const started = performance.now();
  for (let i = 0; i < 60; i++) ctx.syncWorldTimeline();
  const idle = performance.now() - started;
  ctx.playing = true;
  const playbackStarted = performance.now();
  for (let i = 0; i < 60; i++) { ctx.pos = i; ctx.syncWorldTimeline(); }
  const playback = performance.now() - playbackStarted;
  assert.match(rows.innerHTML, /Settlement/);
  assert.equal(counts.grouped, 60000, 'one grouping pass, not two full-history passes per poll');
  assert.equal(counts.serialized, 2, 'only a changed date page is serialized during playback');
  assert.equal(counts.queries, 2, 'event elements are retained until the page DOM changes');
  assert.equal(counts.writes, 2);
  t.diagnostic(JSON.stringify({ events: 60000, polls: 60, idleMs: +idle.toFixed(2), playbackMs: +playback.toFixed(2), ...counts }));
});

test('Chronicle cached pages invalidate for provisional replacements, appends, date expansion, scaling and reset', () => {
  const { ctx, counts, state, rows, events } = workload();
  ctx.syncWorldTimeline();
  const initial = rows.innerHTML;
  const replacement = { ...events[0], text: 'Corrected provisional narrative' };
  state.events = [replacement, ...events.slice(1)];
  ctx.syncWorldTimeline();
  assert.match(rows.innerHTML, /Corrected provisional narrative/);
  assert.equal(counts.writes, 2);
  state.events.push({ turn: 1000, date: '1000 CE', text: 'New turn' });
  ctx.syncWorldTimeline();
  assert.equal(state.groups.length, 2001);
  assert.equal(counts.writes, 2, 'new distant events do not replace the unchanged visible DOM');
  state.expanded = new Set(['high|0 CE']); state.renderKey = '';
  ctx.syncWorldTimeline();
  assert.match(rows.innerHTML, /data-history-group="high\|0 CE" aria-expanded="true"/);
  ctx.ps = n => n * 2; ctx.syncWorldTimeline();
  assert.match(rows.innerHTML, /width:440px/);
  assert.notEqual(rows.innerHTML, initial);
  state.start = 2000; ctx.syncWorldTimeline();
  assert.match(rows.innerHTML, /New turn/);
  vm.runInContext(slice('resetWorldTimeline'), ctx);
  ctx.resetWorldTimeline();
  assert.equal(state.model, null); assert.equal(state.events.length, 0);
  assert.equal(state.groups, null); assert.equal(state.groupedEvents, null); assert.equal(state.followGroups, null);
  assert.equal(rows.__worldEventElements, null);
});

test('history reconstruction yields between expensive frames without skipping turns or committing a provisional frame', () => {
  let time = 0;
  const frames = Array.from({ length: 41 }, (_, turn) => [0, turn + 1, turn === 0 ? 1 : 0, `${turn} CE`]);
  const records = frames.map((_, turn) => ({ s: turn === 0 ? 1 : 0, terr: turn === 0 ? [8] : [], set: [[0, `City ${turn}`, 1, 'Town']] }));
  const state = { model: null, next: 0 }, visits = [];
  const ctx = vm.createContext({
    ...timeline, frames, PEOPLE_PROGRESSION_NODES: [], nowMs: () => time, pos: 40,
    readTurnCached(turn) { time += 5; visits.push(turn); return records[turn]; },
    readPlayersRec: turn => turn === 0 ? { idd: [[0, 'Leader', 'Romans', 'Roman']] } : null,
    civTimelineWarName: () => 'War', civTimelineExtras: () => ({}),
  });
  vm.runInContext(slice('civTimelineEvents'), ctx);
  let events, batches = 0;
  do {
    const before = visits.length;
    events = ctx.civTimelineEvents(state, 0, null, 40, time + 8); batches++;
    assert.ok(visits.length - before <= 2, 'an 8ms slice observes at most two simulated 5ms frames');
  } while (state.pending);
  assert.equal(batches, 21);
  assert.deepEqual(visits, Array.from({ length: 41 }, (_, i) => i));
  assert.equal(events.length, 41); assert.equal(state.model.events.length, 40);
  records[40].set[0][1] = 'Updated live city';
  const replaced = ctx.civTimelineEvents(state, 0, null, 40, time + 8);
  assert.equal(replaced.length, 41); assert.match(replaced.at(-1).text, /Updated live city/);
  assert.doesNotMatch(events.at(-1).text, /Updated live city/);
  ctx.pos = 0;
  const past = ctx.civTimelineEvents(state, 0, null, 0, time + 8);
  assert.equal(past.length, 1, 'rewind resets committed future history');
});

test('playback highlights retain their turn index instead of rereading every event from Gameface', t => {
  let reads = 0, writes = 0;
  const entries = Array.from({ length: 2400 }, (_, i) => ({
    turn: Math.floor(i / 60), style: {}, attrs: {},
    getAttribute() { reads++; return String(this.turn); },
    setAttribute(key, value) { writes++; this.attrs[key] = value; },
    removeAttribute(key) { writes++; delete this.attrs[key]; },
  }));
  const ctx = vm.createContext({
    frames: Array.from({ length: 60 }, (_, turn) => [0, turn + 1]), Game: { age: 0, turn: 60 },
    playing: true, pos: 0, els: { worldTimelineRows: { querySelectorAll: () => entries } },
  });
  vm.runInContext(slice('syncWorldTimelineHighlights'), ctx);
  const start = performance.now();
  for (let turn = 0; turn < 60; turn++) { ctx.pos = turn; ctx.syncWorldTimelineHighlights(); }
  const elapsed = performance.now() - start;
  assert.ok(entries.every(entry => entry.attrs['data-history-current'] !== 'true'), 'turns outside this page clear every former highlight');
  ctx.pos = 10; ctx.syncWorldTimelineHighlights();
  assert.equal(entries.filter(entry => entry.attrs['aria-current'] === 'step').length, 60);
  assert.equal(reads, 2400, 'each DOM turn attribute is read only when a page is mounted');
  assert.equal(writes, 9720, 'only leaving and entering turn groups receive highlight mutations');
  t.diagnostic(JSON.stringify({ highlightMs: +elapsed.toFixed(2), reads, writes }));
});
