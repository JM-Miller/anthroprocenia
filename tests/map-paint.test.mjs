import { test } from 'node:test';
import assert from 'node:assert/strict';
import { loadModule } from './load.mjs';
import { readFile } from 'node:fs/promises';
import vm from 'node:vm';
const { RetainedMapPaint } = await loadModule('anthroprocenia-map-paint.js');

function fixture() {
  const root = { children: [], setAttribute() {}, appendChild(node) { this.children.push(node); } };
  const document = { createElementNS() {
    return { style: {}, attributes: {}, writes: 0,
      setAttribute(key, value) { this.attributes[key] = value; this.writes++; } };
  } };
  const paint = new RetainedMapPaint(document, root);
  paint.resize(1280, 1280);
  return { paint, root };
}
test('thousands of redraws reuse paint slots, skip unchanged attributes, and retire stale geometry', () => {
  const { paint, root } = fixture();
  const draw = count => {
    paint.clearRect(0, 0, 1280, 1280);
    for (let i = 0; i < count; i++) {
      paint.fillStyle = i ? '#fff' : '#123456';
      paint.fillRect(i, 2, 3, 4);
    }
    paint.commit();
  };
  draw(2);
  const writes = root.children.map(path => path.writes);
  for (let i = 0; i < 3000; i++) draw(2);
  assert.equal(root.children.length, 2);
  assert.deepEqual(root.children.map(path => path.writes), writes);
  draw(1);
  assert.equal(root.children[0].style.display, '');
  assert.equal(root.children[1].style.display, 'none');
  draw(0); assert.ok(root.children.every(path => path.style.display === 'none'));
  assert.throws(() => paint.clearRect(1, 0, 10, 10), /complete layer/);
});
test('large territory batches split at complete subpaths below native geometry limits', () => {
  const { paint, root } = fixture();
  paint.beginPath();
  for (let i = 0; i < 16384; i++) {
    paint.moveTo(i, 0); paint.lineTo(i + 1, 0); paint.lineTo(i, 1); paint.closePath();
  }
  paint.fill(); paint.commit();
  assert.ok(root.children.length < 40);
  for (const { attributes } of root.children) {
    assert.ok(attributes.d.length <= 65536);
    assert.ok((attributes.d.match(/[MLZ]/g) || []).length <= 2048);
    assert.match(attributes.d, /^M.*Z$/);
    assert.equal(attributes['fill-rule'], 'evenodd');
  }
});

test('natural-wonder holes remain attached to their rings across command and character batch limits', async () => {
  const { paint, root } = fixture();
  const source = await readFile(new URL('../anthroprocenia/ui/map/anthroprocenia-playback.js', import.meta.url), 'utf8');
  const context = vm.createContext({ mapCtx: paint, TRI_RATIO: Math.sqrt(3) / 2 });
  vm.runInContext(source.match(/function triRingSubpath\([^]*?\n\}/)[0], context);
  paint.beginPath();
  for (let i = 0; i < 3000; i++) context.triRingSubpath(i * 100 + 0.123456789, 0.987654321, 16, 11);
  paint.fill(); paint.commit();
  let rings = 0;
  for (const { attributes } of root.children) {
    assert.ok(attributes.d.length <= 65536);
    assert.ok((attributes.d.match(/[MLZ]/g) || []).length <= 2048);
    for (const part of attributes.d.match(/M[^M]+/g)) {
      assert.equal((part.match(/[MLZ]/g) || []).length, 10, 'outer and inner triangles share one complete subpath');
      assert.match(part, /Z$/);
      rings++;
    }
  }
  assert.equal(rings, 3000);
});

test('dense whole-map geometry is culled before submission and restored on repeated pans without growing the pool', t => {
  const { paint, root } = fixture();
  paint.resize(1536, 1536);
  paint.beginPath();
  for (let y = 0; y < 128; y++) for (let x = 0; x < 128; x++) {
    paint.moveTo(x * 12 + 6, y * 12);
    for (const [dx, dy] of [[12, 3], [12, 9], [6, 12], [0, 9], [0, 3]]) paint.lineTo(x * 12 + dx, y * 12 + dy);
    paint.closePath();
  }
  paint.fill(); paint.commit();
  const full = root.children.map(path => path.attributes.d).join('');
  const slots = root.children.length;
  const visibleGeometry = () => root.children.filter(path => path.style.display !== 'none').map(path => path.attributes.d).join('');
  let maximum = 0;
  for (let i = 0; i < 100; i++) {
    const x = 240 + (i % 10) * 12, y = 240 + (i % 8) * 12;
    paint.setViewport(x, y, 120, 120);
    const d = visibleGeometry(), commands = (d.match(/[MLZ]/g) || []).length;
    maximum = Math.max(maximum, commands);
    assert.ok(commands > 0 && commands <= 1008, 'submit only the intersecting 12x12 tile neighborhood');
    for (const [_, sx, sy] of d.matchAll(/M(\d+),(\d+)/g)) {
      assert.ok(+sx >= x - 6 && +sx <= x + 126 && +sy >= y - 12 && +sy <= y + 120);
    }
    assert.equal(root.children.length, slots, 'panning reuses paths, not new renderer objects');
  }
  paint.setViewport(0, 0, 1536, 1536);
  assert.equal(visibleGeometry(), full, 'all original filled subpaths return without repainting terrain');
  const writes = root.children.map(path => path.writes);
  paint.setViewport(0, 0, 1536, 1536);
  assert.deepEqual(root.children.map(path => path.writes), writes, 'unchanged viewport emits no writes');
  t.diagnostic(`128x128 terrain: 114688 full-map commands, at most ${maximum} submitted while zoomed in`);
});

test('viewport culling retains enclosing fills, bridged holes and strokes touching the viewport', () => {
  const { paint, root } = fixture();
  paint.setViewport(100, 100, 10, 10);
  paint.fillRect(0, 0, 1000, 1000);
  paint.beginPath(); paint.moveTo(90, 90); paint.lineTo(120, 90); paint.lineTo(120, 120);
  paint.lineTo(90, 120); paint.lineTo(90, 90); paint.lineTo(102, 102); paint.lineTo(108, 102);
  paint.lineTo(108, 108); paint.lineTo(102, 108); paint.lineTo(102, 102); paint.closePath(); paint.fill();
  paint.beginPath(); paint.moveTo(99, 100); paint.lineTo(99, 110); paint.lineWidth = 4; paint.stroke();
  paint.fillRect(200, 200, 10, 10);
  paint.commit();
  assert.equal(root.children.length, 3, 'outside fill is never submitted');
  assert.ok(root.children[1].attributes.d.includes('L102,102'), 'hole stays in the original complete subpath');
  assert.equal(root.children[2].attributes.stroke, '#000', 'edge stroke is not culled by its centerline');
  assert.throws(() => paint.setViewport(0, 0, 0, 100), /positive viewport/);
});

test('the native SVG viewport updates retained-paint culling through zoom, aspect, pan and minimap return', async () => {
  const { paint, root } = fixture();
  root.style = {};
  const source = await readFile(new URL('../anthroprocenia/ui/map/anthroprocenia-playback.js', import.meta.url), 'utf8');
  const context = vm.createContext({ mapVisible: true, measureArea: () => ({ x: 100, y: 40, w: 600, h: 200 }),
    mapX: 10, mapY: 20, mapPanX: 50, mapPanY: -20, mapPxW: 1280, mapPxH: 1280,
    viewZoom: 2, viewAspectY: 0.5 });
  vm.runInContext(source.match(/function syncMapSvgViewport\([^]*?\n\}/)[0], context);
  paint.fillRect(350, 50, 10, 10); paint.fillRect(50, 50, 10, 10); paint.commit();
  context.syncMapSvgViewport(root);
  assert.deepEqual(paint.viewport, { x: 340, y: 40, width: 300, height: 200 });
  assert.match(root.children[0].attributes.d, /^M350,50/);
  context.mapPanX = 650; context.syncMapSvgViewport(root);
  assert.equal(paint.viewport.x, 40);
  assert.match(root.children[0].attributes.d, /^M50,50/);
  context.mapVisible = false; context.syncMapSvgViewport(root);
  assert.deepEqual(paint.viewport, { x: 0, y: 0, width: 1280, height: 1280 });
  assert.equal(root.children.filter(path => path.style.display !== 'none').length, 2);
});
