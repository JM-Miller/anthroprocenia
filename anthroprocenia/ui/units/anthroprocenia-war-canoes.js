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
    hp: unit.Health.maxDamage - unit.Health.damage,
    cargo: unit.isCommanderUnit ? Armies.get(unit.armyId)?.getUnitIds() : []
  }));
}

const combatLedger = new SupplyCombatLedger(), combatKnown = new Map();
let combatRosters = new Map();
function cacheCombatRoster(player) {
  const native = nativeUnits(player), roster = supplyRoster(native), positions = unitSupplyPositions(roster);
  for (let index = 0; index < roster.length; index++) {
    const unit = roster[index], key = supplyUnitKey(unit.id), position = positions.get(key);
    if (position) combatKnown.set(key, {
      unit: { ...unit, onMap: true, location: { ...position.location } },
      maxDamage: native[index].Health.maxDamage
    });
  }
  return roster;
}
function primeCombat() {
  combatLedger.clear(); combatKnown.clear(); combatRosters.clear();
  if (isAuthority()) for (const player of Players.getAlive()) cacheCombatRoster(player);
  provisionStartingArmies();
}
engine.on('Combat', data => {
  if (!isAuthority()) return;
  combatRosters = new Map();
  const maxima = new Map();
  for (const id of [data.attacker, data.defender]) {
    if (!id) continue;
    if (!combatRosters.has(id.owner)) {
      const player = Players.get(id.owner);
      combatRosters.set(id.owner, player ? cacheCombatRoster(player) : []);
    }
    const key = supplyUnitKey(id), known = combatKnown.get(key), roster = combatRosters.get(id.owner);
    if (known) {
      maxima.set(key, known.maxDamage);
      if (!roster.some(unit => supplyUnitKey(unit.id) === key)) roster.push(known.unit);
    }
  }
  combatLedger.begin(data, maxima);
});
engine.on('UnitDamageChanged', data => {
  if (!isAuthority()) return;
  const hit = combatLedger.damage(data);
  if (!hit) return;
  const units = (combatRosters.get(hit.dealer.owner) || []).map(unit => {
    if (unit.type !== WEAPONS_SHIPMENT) return unit;
    const live = Units.get(unit.id);
    return { ...unit, hp: live && !live.Health.isDead ? live.Health.maxDamage - live.Health.damage : 0 };
  });
  const plan = weaponsDamagePlan(units, hit.dealer, hit.amount,
    (a, b) => GameplayMap.getPlotDistance(a.x, a.y, b.x, b.y));
  for (const unit of units) {
    const amount = plan.get(supplyUnitKey(unit.id));
    if (!amount) continue;
    const live = Units.get(unit.id);
    if (typeof live?.Health?.damageUnit !== 'function')
      throw new Error('Weapons Shipment: native unit damage API is unavailable.');
    live.Health.damageUnit(amount);
  }
});
engine.on('UnitOperationStarted', () => combatLedger.clear());
engine.on('UnitOperationSegmentComplete', () => combatLedger.clear());
for (const event of ['UnitMoved', 'UnitAddedToMap']) engine.on(event, data => {
  if (!isAuthority()) return;
  const player = Players.get(data.unit.owner);
  if (player) cacheCombatRoster(player);
});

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

function attritionTerritoryOwner(location) {
  const owner = GameplayMap.getOwner(location.x, location.y);
  if (owner < 0) return owner;
  const district = Districts.getAtLocation(location);
  if (district && (district.type === DistrictTypes.CITY_CENTER || districtHasSettlementWalls(district))) {
    const { current, maximum } = settlementDistrictHealth(district);
    if (maximum > 0) return current > 0 ? owner : -1;
  }
  for (const id of MapConstructibles.getConstructibles(location.x, location.y)) {
    const constructible = Constructibles.getByComponentID(id);
    if (!constructible) throw new Error('Supply Line: native tile constructible is unavailable.');
    if (!constructible.damaged) continue;
    const definition = GameInfo.Constructibles.lookup(constructible.type);
    if (!definition) throw new Error('Supply Line: native constructible definition is unavailable.');
    if (definition.ConstructibleClass === 'BUILDING' || definition.ConstructibleClass === 'IMPROVEMENT') return -1;
  }
  return owner;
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
engine.on('GameStarted', primeCombat);
engine.on('LoadComplete', primeCombat);
engine.on('GameCoreEventPlaybackComplete', () => { combatLedger.clear(); provisionStartingArmies(); });
function provisionWhenReady() {
  if (Game.turn < 1) { setTimeout(provisionWhenReady, 250); return; }
  provisionStartingArmies();
}
provisionWhenReady();

engine.on('PlayerTurnActivated', data => {
  combatLedger.clear();
  for (const [key, cached] of combatKnown) if (cached.unit.id.owner === data.player && !Units.get(cached.unit.id))
    combatKnown.delete(key);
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
  const units = supplyRoster(roster);
  const protectedTerritory = unitTerritoryProtection(units, attritionTerritoryOwner, territoryAccess(data.player, player));
  const plan = supplyAttritionPlan(units, protectedTerritory,
    (a, b) => GameplayMap.getPlotDistance(a.x, a.y, b.x, b.y),
    (id, minimum) => warCanoeDamage(seed, turn, data.player, id, minimum), turn);
  for (const unit of roster) {
    const key = supplyUnitKey(unit.id);
    const amount = plan.get(key);
    if (!amount || state.units.has(key) || unit.Health?.isDead) continue;
    if (typeof unit.Health?.damageUnit !== 'function') {
      throw new Error('Supply Line: native unit damage API is unavailable.');
    }
    unit.Health.damageUnit(amount);
    state.units.add(key);
  }
  writer.setValue(storeKey, stamp);
});

import { SUPPLY_LINE, FOOD_SHIPMENT, WEAPONS_SHIPMENT, SUPPLY_RANGE, supplyUnitKey, supplyAttritionPlan, unitTerritoryProtection, unitSupplyPositions, weaponsDamagePlan, SupplyCombatLedger } from './anthroprocenia-supply.js';
import { districtHasSettlementWalls, settlementDistrictHealth } from './anthroprocenia-settlement-defenses.js';
