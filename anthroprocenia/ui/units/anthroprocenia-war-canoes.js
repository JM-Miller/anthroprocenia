export function warCanoeDamage(seed, turn, player, id, minimum = 10) {
  const text = `${seed}:${turn}:${player}:${JSON.stringify(id)}`;
  let hash = 2166136261;
  for (let index = 0; index < text.length; index++) {
    hash = Math.imul(hash ^ text.charCodeAt(index), 16777619);
  }
  hash ^= hash >>> 16;
  hash = Math.imul(hash, 0x85ebca6b);
  hash ^= hash >>> 13;
  hash = Math.imul(hash, 0xc2b2ae35);
  hash ^= hash >>> 16;
  return minimum + ((hash >>> 0) % (26 - minimum));
}

const damaged = new Map();
const START_PROVISIONS = 'CivAnthroprocenia__startingProvisionsV1';
const ATTRITION_TURN = 'CivAnthroprocenia__attritionTurnV1';

function isAuthority() {
  return !Configuration.getGame().isNetworkMultiplayer ||
    Network.getHostPlayerId() === GameContext.localPlayerID;
}
function nativeUnits(player) {
  return player.Units.getUnitIds().map(id => Units.get(id)).filter(unit => unit && !unit.Health?.isDead);
}
function unitType(unit) { return GameInfo.Units.lookup(unit.type)?.UnitType; }
function supplyRoster(roster) {
  return roster.map(unit => ({
    id: unit.id, type: unitType(unit), onMap: unit.isOnMap, location: unit.location,
    cargo: unit.isCommanderUnit ? Armies.get(unit.armyId)?.getUnitIds() : []
  }));
}

function territoryAccess(playerID, player) {
  let openBorders;
  return (unitOwner, territoryOwner) => {
    if (territoryOwner < 0 || !Players.get(territoryOwner)) return false;
    if (unitOwner !== playerID) throw new Error('Supply Line: territory check has a foreign unit owner.');
    const diplomacy = player.Diplomacy;
    if (!diplomacy) throw new Error('Supply Line: native player diplomacy is unavailable.');
    if (diplomacy.isAtWarWith(territoryOwner)) return false;
    if (diplomacy.hasAllied(territoryOwner)) return true;
    if (!openBorders) {
      const events = Game.Diplomacy.getPlayerEvents(playerID);
      const projects = Game.Diplomacy.getProjectDataForUI(playerID, -1,
        DiplomacyActionTargetTypes.NO_DIPLOMACY_TARGET, DiplomacyActionGroups.NO_DIPLOMACY_ACTION_GROUP,
        -1, DiplomacyActionTargetTypes.NO_DIPLOMACY_TARGET);
      if (!Array.isArray(events) || !Array.isArray(projects)) {
        throw new Error('Supply Line: native diplomatic treaty data is unavailable.');
      }
      const active = new Set(projects.filter(project =>
        project.projectStatus === DiplomacyProjectStatus.PROJECT_ACTIVE).map(project => project.actionID));
      openBorders = new Set();
      for (const event of events) if (event.actionType === DiplomacyActionTypes.DIPLOMACY_ACTION_OPEN_BORDERS &&
          active.has(event.uniqueID)) {
        if (event.initialPlayer === playerID) openBorders.add(event.targetPlayer);
        else if (event.targetPlayer === playerID) openBorders.add(event.initialPlayer);
      }
    }
    return openBorders.has(territoryOwner);
  };
}

function packStartingProvisions(player) {
  if (Game.turn !== 1) return;
  // UI requests cannot command AI-owned units. Native AI formation owns that path.
  if (player.isHuman === false) return;
  const roster = nativeUnits(player);
  for (const commander of roster.filter(unit => unitType(unit) === SUPPLY_LINE && unit.isOnMap)) {
    const key = `${START_PROVISIONS}_${commander.id.owner}_${commander.id.id}`;
    if (Configuration.getGame().getValue(key)) continue;
    const army = Armies.get(commander.armyId);
    if (!army) throw new Error('Supply Line: starting commander has no native army.');
    const packed = army.getUnitIds().map(id => Units.get(id)).find(unit =>
      unit && !unit.isOnMap && unitType(unit) === FOOD_SHIPMENT);
    if (packed) { Configuration.editGame().setValue(key, true); continue; }
    const food = roster.find(unit => unitType(unit) === FOOD_SHIPMENT && unit.isOnMap &&
      GameplayMap.getPlotDistance(unit.location.x, unit.location.y, commander.location.x, commander.location.y) <= SUPPLY_RANGE);
    if (!food) {
      console.error(`Supply Line: no starting provisions in range for player ${commander.id.owner}.`);
      continue;
    }
    const args = { X: commander.location.x, Y: commander.location.y };
    const result = Game.UnitCommands.canStart(food.id, 'UNITCOMMAND_ADD_TO_ARMY', args, false);
    if (!result.Success) {
      console.error(`Supply Line: native packing rejected starting provisions for player ${commander.id.owner}: ${JSON.stringify(result)}`);
      continue;
    }
    Game.UnitCommands.sendRequest(food.id, 'UNITCOMMAND_ADD_TO_ARMY', args);
  }
}

function provisionStartingArmies() {
  if (!isAuthority() || Game.turn !== 1) return;
  const player = Players.get(GameContext.localPlayerID);
  if (player) packStartingProvisions(player);
}
engine.on('GameStarted', provisionStartingArmies);
engine.on('LoadComplete', provisionStartingArmies);
engine.on('GameCoreEventPlaybackComplete', provisionStartingArmies);
function provisionWhenReady() {
  if (Game.turn < 1) { setTimeout(provisionWhenReady, 250); return; }
  provisionStartingArmies();
}
provisionWhenReady();

engine.on('PlayerTurnActivated', data => {
  if (!data.firstTimeThisTurn) return;
  const configuration = Configuration.getGame();
  if (!isAuthority()) return;
  const player = Players.get(data.player);
  if (!player) throw new Error(`Supply Line: unavailable active player ${data.player}.`);
  packStartingProvisions(player);
  const roster = nativeUnits(player);
  const turn = Game.turn, seed = configuration.gameSeed;
  if (!Number.isInteger(turn) || !Number.isInteger(seed)) {
    throw new Error('Supply Line: native turn or random seed is unavailable.');
  }
  const stamp = `${Game.age}:${turn}`;
  const storeKey = `${ATTRITION_TURN}_${data.player}`;
  if (configuration.getValue(storeKey) === stamp) return;
  const writer = Configuration.editGame();
  if (typeof writer?.setValue !== 'function') {
    throw new Error('Supply Line: persistent game configuration is unavailable.');
  }
  let state = damaged.get(data.player);
  if (!state || state.turn !== stamp) {
    state = { turn: stamp, units: new Set() };
    damaged.set(data.player, state);
  }
  const applyDamage = (unit, minimum) => {
    const key = supplyUnitKey(unit.id);
    if (state.units.has(key) || unit.Health?.isDead) return;
    if (typeof unit.Health?.damageUnit !== 'function') {
      throw new Error('Supply Line: native unit damage API is unavailable.');
    }
    const amount = Math.min(warCanoeDamage(seed, turn, data.player, unit.id, minimum),
      unit.Health.maxDamage - unit.Health.damage);
    if (amount <= 0) return;
    unit.Health.damageUnit(amount);
    state.units.add(key);
  };
  const protectedTerritory = unitTerritoryProtection(supplyRoster(roster),
    location => GameplayMap.getOwner(location.x, location.y), territoryAccess(data.player, player));
  for (const unit of roster) if (unitType(unit) === FOOD_SHIPMENT &&
      !protectedTerritory.get(supplyUnitKey(unit.id))) applyDamage(unit, 5);
  const survivors = roster.filter(unit => !unit.Health?.isDead);
  const supplied = unitSupplyStatus(supplyRoster(survivors),
    (a, b) => GameplayMap.getPlotDistance(a.x, a.y, b.x, b.y));
  if (turn > 1) for (const unit of survivors) {
    const key = supplyUnitKey(unit.id);
    if (unitType(unit) !== FOOD_SHIPMENT && !protectedTerritory.get(key) &&
        supplied.has(key) && !supplied.get(key)) applyDamage(unit, 10);
  }
  writer.setValue(storeKey, stamp);
});

import { SUPPLY_LINE, FOOD_SHIPMENT, SUPPLY_RANGE, supplyUnitKey, unitSupplyStatus, unitTerritoryProtection } from './anthroprocenia-supply.js';
