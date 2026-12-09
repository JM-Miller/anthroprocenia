export const SUPPLY_LINE = 'UNIT_ANTHRO_SUPPLY_LINE';
export const FOOD_SHIPMENT = 'UNIT_ANTHRO_FOOD_SHIPMENT';
export const WEAPONS_SHIPMENT = 'UNIT_ANTHRO_WEAPONS_SHIPMENT';
export const SUPPLY_RANGE = 1;
export const supplyUnitKey = id => JSON.stringify(id);

export function unitSupplyPositions(units) {
  const carriers = new Map(), byId = new Map(units.map(unit => [supplyUnitKey(unit.id), unit]));
  for (const commander of units) {
    const commanderKey = supplyUnitKey(commander.id);
    for (const id of commander.cargo || []) {
      const key = supplyUnitKey(id);
      if (key !== commanderKey) carriers.set(key, commander);
    }
  }
  const positions = new Map();
  for (const key of byId.keys()) {
    const chain = new Set();
    let next = key;
    while (!positions.has(next)) {
      if (chain.has(next)) throw new Error('Supply Line: cyclic native cargo ownership.');
      chain.add(next);
      const unit = byId.get(next);
      if (!unit || unit.onMap) { positions.set(next, unit); break; }
      const carrier = carriers.get(next);
      if (!carrier) { positions.set(next, undefined); break; }
      next = supplyUnitKey(carrier.id);
    }
    const position = positions.get(next);
    for (const packed of chain) positions.set(packed, position);
  }
  return positions;
}

export function unitTerritoryProtection(units, ownerAt, allowsTerritory) {
  const positions = unitSupplyPositions(units), result = new Map(), owners = new Map(), access = new Map();
  for (const unit of units) {
    const key = supplyUnitKey(unit.id), position = positions.get(key);
    if (!position) { result.set(key, false); continue; }
    if (!owners.has(position)) owners.set(position, ownerAt(position.location));
    const owner = owners.get(position), accessKey = `${unit.id.owner}:${owner}`;
    if (!access.has(accessKey)) access.set(accessKey, owner === unit.id.owner || allowsTerritory(unit.id.owner, owner));
    result.set(key, access.get(accessKey));
  }
  return result;
}

export function unitSupplyStatus(units, distance) {
  const byId = new Map(units.map(unit => [supplyUnitKey(unit.id), unit]));
  const positions = unitSupplyPositions(units);
  const sources = units.filter(unit => unit.onMap && unit.type === SUPPLY_LINE &&
    (unit.cargo || []).some(id => {
      const cargo = byId.get(supplyUnitKey(id));
      return cargo && !cargo.onMap && cargo.type === FOOD_SHIPMENT;
    }));
  const result = new Map(), covered = new Map();
  for (const unit of units) {
    const position = positions.get(supplyUnitKey(unit.id));
    if (!position) continue;
    if (!covered.has(position)) covered.set(position, new Map());
    const owners = covered.get(position);
    if (!owners.has(unit.id.owner)) owners.set(unit.id.owner, sources.some(source => source.id.owner === unit.id.owner &&
      distance(source.location, position.location) <= SUPPLY_RANGE));
    result.set(supplyUnitKey(unit.id), owners.get(unit.id.owner));
  }
  return result;
}
