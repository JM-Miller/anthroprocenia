export function planOversizedLeaders(players, seed, force = false) {
  const leaders = new Set(players.flatMap(player => player.leaders));
  if (!force && players.length <= leaders.size) return [];
  const uses = new Map();
  for (const player of players) {
    if (player.leader !== 'RANDOM') uses.set(player.leader, (uses.get(player.leader) || 0) + 1);
  }
  const hash = value => {
    let result = 2166136261;
    for (let i = 0; i < value.length; i++) result = Math.imul(result ^ value.charCodeAt(i), 16777619);
    return result >>> 0;
  };
  const assignments = [];
  for (const player of players) {
    if (player.leader !== 'RANDOM') continue;
    if (!player.leaders.length) throw new Error(`No available leaders for player ${player.id}`);
    const choices = [...player.leaders].sort((a, b) =>
      (uses.get(a) || 0) - (uses.get(b) || 0) ||
      hash(`${seed}:${player.id}:${a}`) - hash(`${seed}:${player.id}:${b}`) ||
      (a < b ? -1 : a > b ? 1 : 0));
    const leader = choices[0];
    assignments.push({ id: player.id, leader });
    uses.set(leader, (uses.get(leader) || 0) + 1);
  }
  return assignments;
}

function prepareGameStart() {
  if (UI.isInGame()) return;
  const bypass = GameSetup.findGameParameter('NoCivUnlocks')?.value.value;
  if (bypass === true || bypass === 1 || bypass === '1') {
    GameSetup.setGameParameterValue('NoCivUnlocks', false);
    const updated = GameSetup.findGameParameter('NoCivUnlocks')?.value.value;
    if (updated !== false && updated !== 0 && updated !== '0') {
      throw new Error('Civilization predecessor restrictions could not be enabled; game launch cancelled.');
    }
    console.warn('[ANTHROPROCENIA] Disabled the saved civilization-unlock bypass; age transitions require a historical predecessor.');
  }
  const players = [];
  for (let id = 0; id < Configuration.getMap().maxMajorPlayers; id++) {
    const player = Configuration.getPlayer(id);
    if (player.slotStatus !== SlotStatus.SS_TAKEN && player.slotStatus !== SlotStatus.SS_COMPUTER) continue;
    const parameter = GameSetup.findPlayerParameter(id, 'PlayerLeader');
    if (!parameter?.domain.possibleValues) throw new Error(`Missing leader options for player ${id}`);
    players.push({
      id, leader: String(parameter.value.value),
      leaders: parameter.domain.possibleValues
        .filter(value => value.invalidReason === GameSetupDomainValueInvalidReason.Valid &&
          String(value.value).startsWith('LEADER_'))
        .map(value => String(value.value)),
    });
  }
  const seed = GameSetup.findGameParameter('GameRandomSeed')?.value.value;
  const assignments = planOversizedLeaders(players, String(seed));
  if (assignments.length) console.warn(`[ANTHROPROCENIA] Resolving ${assignments.length} random leaders for ${players.length} players; leaders repeat only after exhausting the available pool.`);
  for (const assignment of assignments) {
    GameSetup.setPlayerParameterValue(assignment.id, 'PlayerLeader', assignment.leader);
    const selected = GameSetup.findPlayerParameter(assignment.id, 'PlayerLeader')?.value.value;
    if (String(selected) !== assignment.leader) throw new Error(`Leader assignment rejected for player ${assignment.id}`);
  }
  const age = String(GameSetup.findGameParameter('Age')?.value.value);
  const ages = Database.query('config', 'SELECT AgeType, PlayerCivilizationDomain FROM Ages');
  const domain = ages?.find(row => String(row.AgeType) === age ||
    String(Database.makeHash(row.AgeType)) === age)?.PlayerCivilizationDomain;
  if (!domain) throw new Error(`Cannot determine civilization domain for starting age ${age}`);
  const rows = Database.query('config', 'SELECT Domain, CivilizationType FROM Civilizations');
  if (!rows) throw new Error(`Cannot read civilizations for starting age ${age}`);
  const ageCivilizations = new Set(rows.filter(row => row.Domain === domain).map(row => String(row.CivilizationType)));
  if (!ageCivilizations.size) throw new Error(`No civilizations for starting age ${age}`);
  const civilizations = players.map(({ id }) => {
    const parameter = GameSetup.findPlayerParameter(id, 'PlayerCivilization');
    if (!parameter?.domain.possibleValues) throw new Error(`Missing civilization options for player ${id}`);
    const selected = String(parameter.value.value);
    if (selected !== 'RANDOM' && !ageCivilizations.has(selected)) {
      console.warn(`[ANTHROPROCENIA] Replacing out-of-age civilization ${selected} for player ${id} with a ${age} choice.`);
    }
    return {
      id, leader: ageCivilizations.has(selected) ? selected : 'RANDOM',
      leaders: parameter.domain.possibleValues.filter(value =>
        value.invalidReason === GameSetupDomainValueInvalidReason.Valid && ageCivilizations.has(String(value.value)))
        .map(value => String(value.value)),
    };
  });
  const invalidAge = civilizations.some(player =>
    String(GameSetup.findPlayerParameter(player.id, 'PlayerCivilization').value.value) !== player.leader);
  const overflow = players.length > new Set(civilizations.flatMap(player => player.leaders)).size;
  if (!overflow && !invalidAge) return;
  const civAssignments = planOversizedLeaders(civilizations, String(seed), true);
  for (const assignment of civAssignments) {
    GameSetup.setPlayerParameterValue(assignment.id, 'PlayerCivilization', assignment.leader);
  }
  for (const player of civilizations) {
    const selected = String(GameSetup.findPlayerParameter(player.id, 'PlayerCivilization')?.value.value);
    if (!ageCivilizations.has(selected) ||
        selected !== (civAssignments.find(assignment => assignment.id === player.id)?.leader || player.leader)) {
      throw new Error(`Age-correct civilization assignment rejected for player ${player.id}`);
    }
  }
}

const engineCall = engine.call;
engine.call = function (method, ...args) {
  if (method === 'startGame') prepareGameStart();
  return engineCall.call(this, method, ...args);
};
const startNetworkGame = Network.startGame;
Network.startGame = function (...args) {
  if (Network.getHostPlayerId() === GameContext.localPlayerID) prepareGameStart();
  return startNetworkGame.apply(this, args);
};

const loadCreateGameSettings = GameSetup.loadCreateGameSettings;
GameSetup.loadCreateGameSettings = function (...args) {
  const result = loadCreateGameSettings.apply(this, args);
  if (UI.isInGame()) return result;
  const homelands = GameSetup.findGameParameter('CivilizationTSL');
  const transition = Database.makeHash('AGE_TRANSITION_CIV_SELECTION_MODE_SWITCHING');
  GameSetup.setGameParameterValue('EnableScoreVictory', false);
  GameSetup.setGameParameterValue('AgeTransitionCivSelectionMode', 'AGE_TRANSITION_CIV_SELECTION_MODE_SWITCHING');
  if (homelands) GameSetup.setGameParameterValue('CivilizationTSL', true);
  const victories = GameSetup.findGameParameter('Victories');
  if (!Array.isArray(victories?.values)) throw new Error('New-game victory configuration is unavailable.');
  const excluded = victories.values.map(value => value.value);
  if (!excluded.includes('VICTORY_SCORE')) excluded.push('VICTORY_SCORE');
  GameSetup.setGameParameterValue('Victories', excluded);
  if (Configuration.getGame().getValue('VICTORY_LEGACY') !== false ||
      Configuration.getGame().getValue('AgeTransitionCivSelectionMode') !== transition ||
      GameSetup.findGameParameter('EnableScoreVictory')?.value?.value !== false ||
      !GameSetup.findGameParameter('Victories')?.values?.some(value => value.value === 'VICTORY_SCORE') ||
      (homelands && (Configuration.getMap().getValue('CivilizationTSL') !== true ||
        GameSetup.findGameParameter('CivilizationTSL')?.value?.value !== true))) {
    throw new Error('New-game Score Victory, Apex transition or Historical Homelands defaults were rejected.');
  }
  return result;
};
