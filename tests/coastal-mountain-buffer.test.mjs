import { test } from 'node:test';
import assert from 'node:assert/strict';
import { coastalMountainPlots } from '../anthroprocenia/maps/coastal-mountain-buffer.js';

test('the coastal land buffer includes all six hex directions, odd rows and wrapped shores', () => {
  for (const [water, expected] of [[24, [33, 25, 17, 16, 31, 32]], [20, [28, 21, 12, 11, 19, 27]]]) {
    const mountains = new Set([...expected, 45]);
    const selected = coastalMountainPlots(8, 6, (x, y) => mountains.has(y * 8 + x),
      (x, y) => y * 8 + x === water);
    assert.deepEqual(selected.sort((a, b) => a - b), expected.slice().sort((a, b) => a - b));
    for (const plot of selected) mountains.delete(plot);
    assert.deepEqual([...mountains], [45], 'inland mountains are preserved');
  }
  assert.throws(() => coastalMountainPlots(0, 6, () => true, () => false), /dimensions/);
});

test('the polar map edge does not wrap north to south or create an invalid neighbor', () => {
  const mountains = new Set([0, 1, 7, 8, 9, 40, 41]);
  const selected = coastalMountainPlots(8, 6, (x, y) => mountains.has(y * 8 + x),
    (x, y) => y === 0 && x === 0);
  assert.deepEqual(selected, [1, 7, 8]);
});
