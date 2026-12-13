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

export function damageLoss(oldDamage, newDamage, maxDamage) {
  if (![oldDamage, newDamage, maxDamage].every(Number.isFinite) || maxDamage <= 0) {
    throw new Error('Unit damage: invalid native health values.');
  }
  return Math.max(0, Math.min(maxDamage, newDamage) - Math.max(0, oldDamage));
}

function shipmentsInRange(units, distance, type) {
  const byId = new Map(units.map(unit => [supplyUnitKey(unit.id), unit]));
  const positions = unitSupplyPositions(units);
  const sources = type === FOOD_SHIPMENT ? units.filter(unit => unit.type === type).map(food => ({
    line: positions.get(supplyUnitKey(food.id)), food: [food]
  })).filter(source => source.line && source.line.id.owner === source.food[0].id.owner) :
    units.filter(unit => unit.onMap && unit.type === SUPPLY_LINE).map(line => ({
    line, food: (line.cargo || []).map(id => byId.get(supplyUnitKey(id))).filter(cargo =>
      cargo && !cargo.onMap && cargo.type === type && cargo.id.owner === line.id.owner)
  })).filter(source => source.food.length);
  const result = new Map(), covered = new Map();
  for (const unit of units) {
    const position = positions.get(supplyUnitKey(unit.id));
    if (!position) continue;
    if (!covered.has(position)) covered.set(position, new Map());
    const owners = covered.get(position);
    if (!owners.has(unit.id.owner)) owners.set(unit.id.owner, sources.filter(({ line }) => line.id.owner === unit.id.owner &&
      distance(line.location, position.location) <= SUPPLY_RANGE).flatMap(source => source.food).sort((a, b) => a.id.id - b.id.id));
    result.set(supplyUnitKey(unit.id), owners.get(unit.id.owner));
  }
  return result;
}

export function unitSupplyStatus(units, distance) {
  return new Map([...shipmentsInRange(units, distance, FOOD_SHIPMENT)].map(([key, food]) => [key, food.length > 0]));
}

export function supplyAttritionPlan(units, protectedTerritory, distance, draw, turn) {
  const damage = new Map(), food = shipmentsInRange(units, distance, FOOD_SHIPMENT);
  for (const unit of units) {
    const key = supplyUnitKey(unit.id);
    if (unit.type === FOOD_SHIPMENT && !protectedTerritory.get(key))
      damage.set(key, Math.min(unit.hp, draw(unit.id, 5)));
  }
  if (turn > 1) for (const unit of [...units].sort((a, b) => a.id.id - b.id.id)) {
    const key = supplyUnitKey(unit.id);
    if (unit.type === FOOD_SHIPMENT || protectedTerritory.get(key) || !food.has(key)) continue;
    let remaining = Math.min(unit.hp, draw(unit.id, 10));
    for (const shipment of food.get(key)) {
      const source = supplyUnitKey(shipment.id), used = damage.get(source) || 0;
      const absorbed = Math.min(remaining, shipment.hp - used);
      damage.set(source, used + absorbed);
      remaining -= absorbed;
      if (!remaining) break;
    }
    if (remaining) damage.set(key, remaining);
  }
  return damage;
}

export function weaponsDamagePlan(units, fighter, amount, distance) {
  if (!Number.isFinite(amount) || amount < 0) throw new Error('Weapons Shipment: invalid combat damage.');
  const result = new Map();
  const shipments = shipmentsInRange(units, distance, WEAPONS_SHIPMENT).get(supplyUnitKey(fighter)) || [];
  for (const shipment of shipments) {
    if (!Number.isFinite(shipment.hp)) throw new Error('Weapons Shipment: invalid native shipment health.');
    const used = Math.min(amount, Math.max(0, shipment.hp));
    if (used) result.set(supplyUnitKey(shipment.id), used);
    amount -= used;
    if (!amount) break;
  }
  return result;
}

export class SupplyCombatLedger {
  begin(data, maxima) {
    this.battle = { attacker: data.attacker, defender: data.defender, maxima, seen: new Set() };
  }
  clear() { this.battle = null; }
  damage(data) {
    const battle = this.battle;
    if (!battle) return null;
    const key = supplyUnitKey(data.unit);
    let dealer;
    if (key === supplyUnitKey(battle.defender)) dealer = battle.attacker;
    else if (key === supplyUnitKey(battle.attacker)) dealer = battle.defender;
    else return null;
    const amount = damageLoss(data.oldDamage, data.newDamage, battle.maxima.get(key));
    const stamp = `${key}:${data.oldDamage}:${data.newDamage}`;
    if (!amount || battle.seen.has(stamp)) return null;
    battle.seen.add(stamp);
    return { dealer, amount };
  }
}
