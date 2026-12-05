export const SUPPLY_LINE = 'UNIT_ANTHRO_SUPPLY_LINE';
export const FOOD_SHIPMENT = 'UNIT_ANTHRO_FOOD_SHIPMENT';
export const WEAPONS_SHIPMENT = 'UNIT_ANTHRO_WEAPONS_SHIPMENT';
export const SUPPLY_RANGE = 1;
export const supplyUnitKey = id => JSON.stringify(id);

export function unitSupplyStatus(units, distance) {
  const byId = new Map(units.map(unit => [supplyUnitKey(unit.id), unit]));
  const carriers = new Map();
  for (const commander of units) if (commander.onMap) {
    for (const id of commander.cargo || []) {
      if (supplyUnitKey(id) !== supplyUnitKey(commander.id)) carriers.set(supplyUnitKey(id), commander);
    }
  }
  const sources = units.filter(unit => unit.onMap && unit.type === SUPPLY_LINE &&
    (unit.cargo || []).some(id => {
      const cargo = byId.get(supplyUnitKey(id));
      return cargo && !cargo.onMap && cargo.type === FOOD_SHIPMENT;
    }));
  const result = new Map();
  for (const unit of units) {
    const position = unit.onMap ? unit : carriers.get(supplyUnitKey(unit.id));
    if (!position) continue;
    result.set(supplyUnitKey(unit.id), sources.some(source => source.id.owner === unit.id.owner &&
      distance(source.location, position.location) <= SUPPLY_RANGE));
  }
  return result;
}
