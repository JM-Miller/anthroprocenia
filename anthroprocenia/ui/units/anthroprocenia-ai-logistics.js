import { SUPPLY_LINE, FOOD_SHIPMENT, WEAPONS_SHIPMENT, supplyUnitKey } from './anthroprocenia-supply.js';

export function aiCargoSnapshot(player, units, armyFor, definitionFor, distance) {
  const owned = units.filter(unit => unit && unit.id.owner === player.id);
  const roster = owned.filter(unit => !unit.Health?.isDead);
  const byId = new Map(owned.map(unit => [supplyUnitKey(unit.id), unit]));
  const snapshot = { commanders: 0, loadedCommanders: 0, packedMilitary: 0, packedCivilian: 0,
    supplyLines: 0, suppliedLines: 0, looseFood: 0, adjacentUnpackedShipments: 0 };
  for (const unit of roster) {
    const definition = definitionFor(unit.type);
    if (!definition) throw new Error(`Anthro AI logistics: missing unit definition ${unit.type}.`);
    if (unit.isOnMap && definition.UnitType === FOOD_SHIPMENT) snapshot.looseFood++;
    if (!unit.isOnMap || !unit.isCommanderUnit) continue;
    snapshot.commanders++;
    const army = armyFor(unit.armyId);
    if (!army || typeof army.getUnitIds !== 'function') {
      throw new Error(`Anthro AI logistics: commander ${supplyUnitKey(unit.id)} has no native army.`);
    }
    const cargo = army.getUnitIds().filter(id => supplyUnitKey(id) !== supplyUnitKey(unit.id)).map(id => {
      if (id.owner !== player.id) throw new Error('Anthro AI logistics: foreign cargo in native army.');
      const passenger = byId.get(supplyUnitKey(id));
      if (!passenger) throw new Error(`Anthro AI logistics: native cargo absent from roster ${supplyUnitKey(id)}.`);
      return passenger;
    }).filter(passenger => !passenger.isOnMap && !passenger.Health?.isDead);
    if (cargo.length) snapshot.loadedCommanders++;
    for (const passenger of cargo) {
      const passengerDef = definitionFor(passenger.type);
      if (!passengerDef) throw new Error(`Anthro AI logistics: missing cargo definition ${passenger.type}.`);
      if (passengerDef.CoreClass === 'CORE_CLASS_MILITARY') snapshot.packedMilitary++;
      if (passengerDef.FormationClass === 'FORMATION_CLASS_CIVILIAN' || passengerDef.FoundCity) snapshot.packedCivilian++;
    }
    if (definition.UnitType !== SUPPLY_LINE) continue;
    snapshot.supplyLines++;
    if (cargo.some(passenger => definitionFor(passenger.type).UnitType === FOOD_SHIPMENT)) snapshot.suppliedLines++;
    snapshot.adjacentUnpackedShipments += roster.filter(passenger => passenger.isOnMap &&
      [FOOD_SHIPMENT, WEAPONS_SHIPMENT].includes(definitionFor(passenger.type).UnitType) &&
      distance(unit.location, passenger.location) <= 1).length;
  }
  return snapshot;
}

const audited = new Map();
function auditAI(playerId) {
  if (Configuration.getGame().isNetworkMultiplayer && Network.getHostPlayerId() !== GameContext.localPlayerID) return;
  const player = Players.get(playerId);
  if (!player || player.isHuman || !player.isMajor || !player.isAlive) return;
  const stamp = `${Game.age}:${Game.turn}`;
  const snapshot = aiCargoSnapshot(player, player.Units.getUnitIds().map(id => Units.get(id)),
    id => Armies.get(id), type => GameInfo.Units.lookup(type),
    (a, b) => GameplayMap.getPlotDistance(a.x, a.y, b.x, b.y));
  const signature = JSON.stringify(snapshot);
  if (audited.get(playerId) === `${stamp}:${signature}`) return;
  const message = `Anthro AI logistics: native cargo snapshot player=${playerId} turn=${stamp} ${signature}`;
  if (snapshot.adjacentUnpackedShipments && snapshot.suppliedLines < snapshot.supplyLines) {
    console.warn(`${message}; unpacked provisions remain: native formation not yet observed. No UI packing fallback.`);
  } else console.log(message);
  audited.set(playerId, `${stamp}:${signature}`);
}
let lastPlayer = null;
engine.on('PlayerTurnActivated', data => {
  if (!data.firstTimeThisTurn) return;
  // Recheck the previous AI after its simulation turn, not only before it acts.
  if (lastPlayer !== null) auditAI(lastPlayer);
  lastPlayer = data.player;
  auditAI(data.player);
});
