import { test } from 'node:test';
import assert from 'node:assert/strict';
import { SUPPLY_LINE, FOOD_SHIPMENT, supplyUnitKey, unitSupplyStatus } from '../anthroprocenia/ui/units/anthroprocenia-supply.js';

test('only packed food in a friendly Supply Line supplies units within one tile, including carrier cargo', () => {
  const unit = (id, owner, x, type = 'UNIT_SETTLER', onMap = true) =>
    ({ id: { id, owner }, location: { x, y: 0 }, type, onMap });
  const supply = unit(1, 0, 0, SUPPLY_LINE), food = unit(2, 0, -1, FOOD_SHIPMENT, false);
  const near = unit(3, 0, 1), far = unit(4, 0, 2), enemy = unit(5, 1, 0);
  const carrier = unit(6, 0, 1, 'UNIT_GALLEY'), cargo = unit(7, 0, -1, 'UNIT_SETTLER', false);
  const absent = unit(8, 0, -1, 'UNIT_SETTLER', false);
  supply.cargo = [food.id]; carrier.cargo = [cargo.id];
  const units = [supply, food, near, far, enemy, carrier, cargo, absent];
  const check = () => unitSupplyStatus(units, (a, b) => Math.abs(a.x - b.x));
  const status = check();
  for (const supplied of [supply, food, near, carrier, cargo]) assert.equal(status.get(supplyUnitKey(supplied.id)), true);
  for (const unsupplied of [far, enemy]) assert.equal(status.get(supplyUnitKey(unsupplied.id)), false);
  assert.equal(status.has(supplyUnitKey(absent.id)), false);
  food.onMap = true;
  assert.equal(check().get(supplyUnitKey(near.id)), false);
  food.onMap = false; supply.type = 'UNIT_ARMY_COMMANDER';
  assert.equal(check().get(supplyUnitKey(near.id)), false);
});
