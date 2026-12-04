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
