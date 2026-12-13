import { SUPPLY_LINE, FOOD_SHIPMENT, SUPPLY_RANGE, supplyUnitKey } from './anthroprocenia-supply.js';

export const CARAVAN = 'UNIT_ANTHRO_CARAVAN';

export function startingConvoyState(playerId, roster) {
  const owned = roster.filter(unit => unit.id.owner === playerId && !unit.dead);
  const commanders = owned.filter(unit => unit.type === SUPPLY_LINE && unit.onMap);
  const convoys = commanders.map(commander => {
    const members = new Set((commander.cargo || []).map(supplyUnitKey));
    const packed = owned.filter(unit => !unit.onMap && members.has(supplyUnitKey(unit.id)));
    return { commander: commander.id,
      food: packed.filter(unit => unit.type === FOOD_SHIPMENT).length,
      caravans: packed.filter(unit => unit.type === CARAVAN).length };
  });
  return { complete: convoys.length === 1 && convoys[0].food === 1 && convoys[0].caravans === 1, convoys };
}

// This is an acceptance oracle, not a gameplay mutation or an engine-effects test.
export function requestedCaravanMovement(playerId, roster, distance) {
  const owned = roster.filter(unit => unit.id.owner === playerId && !unit.dead);
  const byId = new Map(owned.map(unit => [supplyUnitKey(unit.id), unit]));
  const sources = owned.filter(unit => unit.type === SUPPLY_LINE && unit.onMap).map(commander => ({
    commander,
    count: Array.from(new Set((commander.cargo || []).map(supplyUnitKey))).filter(key => {
      const passenger = byId.get(key);
      return passenger && !passenger.onMap && passenger.type === CARAVAN;
    }).length
  }));
  return new Map(owned.filter(unit => unit.onMap).map(unit => [
    supplyUnitKey(unit.id), (unit.baseMoves ?? 1) + (unit.onRoad ? 1 : 0) + sources.reduce((bonus, source) =>
      bonus + (source.count && distance(source.commander.location, unit.location) <= SUPPLY_RANGE ? source.count : 0), 0)
  ]));
}

const auditSignatures = new Map();
function auditCaravans() {
  if (Configuration.getGame().isNetworkMultiplayer && Network.getHostPlayerId() !== GameContext.localPlayerID) return;
  if (Game.turn < 1) return;
  for (const playerId of Players.getAliveMajorIds()) {
    const player = Players.get(playerId);
    if (!player) throw new Error(`Caravan: unavailable native player ${playerId}.`);
    const roster = player.Units.getUnitIds().map(id => Units.get(id)).filter(unit =>
      unit && unit.id.owner === playerId).map(unit => ({
      id: unit.id, type: GameInfo.Units.lookup(unit.type)?.UnitType,
      onMap: unit.isOnMap, dead: !!unit.Health?.isDead, location: unit.location,
      maxMoves: unit.Movement?.maxMoves, baseMoves: GameInfo.Units.lookup(unit.type)?.BaseMoves,
      onRoad: unit.isOnMap && GameInfo.Routes.lookup(GameplayMap.getRouteType(unit.location.x, unit.location.y))?.RouteType === 'ROUTE_ROAD',
      cargo: unit.isCommanderUnit ? Armies.get(unit.armyId)?.getUnitIds() : []
    }));
    const expected = requestedCaravanMovement(playerId, roster,
      (a, b) => GameplayMap.getPlotDistance(a.x, a.y, b.x, b.y));
    const mismatches = roster.filter(unit => unit.onMap && !unit.dead &&
      expected.get(supplyUnitKey(unit.id)) !== unit.maxMoves).map(unit => ({
      id: unit.id, actual: unit.maxMoves, requested: expected.get(supplyUnitKey(unit.id))
    }));
    const start = Game.turn === 1 ? startingConvoyState(playerId, roster) : null;
    const signature = JSON.stringify({ start, mismatches });
    const stamp = `${Game.age}:${Game.turn}:${signature}`;
    if (auditSignatures.get(playerId) === stamp) continue;
    auditSignatures.set(playerId, stamp);
    if (start && !start.complete) {
      console.error(`Caravan: packed starting convoy NOT verified for player ${playerId}: ${JSON.stringify(start)}. No loose-unit or AI UI-command fallback.`);
    }
    if (mismatches.length) {
      console.error(`Caravan: requested native movement allowances NOT verified for player ${playerId}: ${JSON.stringify(mismatches)}.`);
    }
  }
}
engine.on('GameStarted', auditCaravans);
engine.on('LoadComplete', auditCaravans);
engine.on('GameCoreEventPlaybackComplete', auditCaravans);
engine.on('PlayerTurnActivated', data => { if (data.firstTimeThisTurn) auditCaravans(); });
