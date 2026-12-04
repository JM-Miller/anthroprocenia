export function warCanoeDamage(seed, turn, player, id) {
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
  return 10 + ((hash >>> 0) % 16);
}

const damaged = new Map();

engine.on('PlayerTurnActivated', data => {
  if (!data.firstTimeThisTurn) return;
  const configuration = Configuration.getGame();
  if (configuration.isNetworkMultiplayer &&
      Network.getHostPlayerId() !== GameContext.localPlayerID) return;
  const player = Players.get(data.player);
  if (!player) throw new Error(`War Canoes: unavailable active player ${data.player}.`);
  const canoes = player.Units.getUnitIds().map(id => Units.get(id)).filter(unit =>
    unit && GameInfo.Units.lookup(unit.type)?.UnitType === 'UNIT_ANTHRO_WAR_CANOES');
  if (!canoes.length) return;
  const turn = Game.turn, seed = configuration.getValue('RandomSeed');
  if (!Number.isInteger(turn) || !Number.isInteger(seed)) {
    throw new Error('War Canoes: native turn or random seed is unavailable.');
  }
  let state = damaged.get(data.player);
  if (!state || state.turn !== turn) {
    state = { turn, units: new Set() };
    damaged.set(data.player, state);
  }
  for (const unit of canoes) {
    const key = JSON.stringify(unit.id);
    if (state.units.has(key)) continue;
    if (typeof unit.Health?.damageUnit !== 'function') {
      throw new Error('War Canoes: native unit damage API is unavailable.');
    }
    const amount = warCanoeDamage(seed, turn, data.player, unit.id);
    unit.Health.damageUnit(amount);
    state.units.add(key);
  }
});
