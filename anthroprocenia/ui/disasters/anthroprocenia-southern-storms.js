const STORE_KEY = 'CivAnthroprocenia__southernStormTurnV1';
const STORM_CLASSES = new Set([
  'CLASS_BLIZZARD', 'CLASS_DUSTSTORM', 'CLASS_TORNADO',
  'CLASS_THUNDERSTORM', 'CLASS_HURRICANE',
]);
let lastProcessed;
let geography;

function unavailable(detail) {
  throw new Error(`Southern disasters: ${detail}`);
}

export function southernStormDraw(seed, age, turn, event, salt) {
  const text = `${seed}:${age}:${turn}:${event}:${salt}`;
  let hash = 2166136261;
  for (let index = 0; index < text.length; index++) {
    hash = Math.imul(hash ^ text.charCodeAt(index), 16777619);
  }
  hash ^= hash >>> 16;
  hash = Math.imul(hash, 0x85ebca6b);
  hash ^= hash >>> 13;
  hash = Math.imul(hash, 0xc2b2ae35);
  hash ^= hash >>> 16;
  return (hash >>> 0) / 4294967296;
}

// The runtime maximum already reflects AgeLength and speed (including the
// calendar mod's native 300% cap compensation). Never multiply speed again.
export function southernStormAgeTurns(age) {
  const progressions = [...GameInfo.AgeProgressions].filter(row => row.AgeType === age && row.EndsAge);
  const progression = progressions.length === 1 && progressions[0].AgeProgressionType;
  const turns = [...GameInfo.AgeProgressionTurns].filter(row =>
    row.AgeProgressionType === progression && row.Points !== 0);
  const maximum = Game.AgeProgressManager?.getMaxAgeProgressionPoints?.();
  if (!progression || turns.length !== 1 || !Number.isFinite(turns[0].Points) || turns[0].Points <= 0 ||
      ![false, 0].includes(turns[0].GameSpeedScaling) || !Number.isFinite(maximum) || maximum <= 0) {
    unavailable('cannot derive the active native age duration from one unscaled per-turn timer.');
  }
  return maximum / turns[0].Points;
}

function stormGeography(age, seed) {
  const width = GameplayMap.getGridWidth(), height = GameplayMap.getGridHeight();
  if (!Number.isInteger(width) || !Number.isInteger(height) || width <= 0 || height <= 0) {
    unavailable('native map dimensions are unavailable.');
  }
  const key = `${seed}:${age}:${width}:${height}`;
  if (geography?.key === key) return geography.biomes;
  const biomes = new Map(), rows = Math.ceil(height * 0.05);
  for (let y = 0; y < height; y++) {
    for (let x = 0; x < width; x++) {
      const biome = GameInfo.Biomes.lookup(GameplayMap.getBiomeType(x, y))?.BiomeType;
      if (!biome) unavailable('native plot biome is unavailable.');
      const water = GameplayMap.isWater(x, y);
      if ((biome === 'BIOME_MARINE') !== water) continue;
      let group = biomes.get(biome);
      if (!group) biomes.set(biome, group = { count: 0, south: [] });
      group.count++;
      if (y < rows) group.south.push({ x, y, plotIndex: GameplayMap.getIndexFromXY(x, y) });
    }
  }
  geography = { key, biomes };
  return biomes;
}

// Assumption: each event's OccurrencesPerAge is map-wide and its origins are
// uniform over matching-biome plots. Additional target = 9 * scaled frequency
// * southern eligible share / native timer turns. This is not a promise of 50x
// observed disasters: native rejection, immunity and age acceleration matter.
// Origins on existing storms are skipped, not whole future footprints. Native
// debug-entry spacing validation is unverified; footprints may leave the band.
export function runSouthernStorms(data) {
  if (!data.firstTimeThisTurn) return;
  const configuration = Configuration.getGame();
  if (configuration.isNetworkMultiplayer &&
      Network.getHostPlayerId() !== GameContext.localPlayerID) return;
  const age = GameInfo.Ages.lookup(Game.age)?.AgeType;
  const turn = Game.turn, seed = configuration.getValue('RandomSeed');
  if (!age || !Number.isInteger(turn) || !Number.isInteger(seed)) {
    unavailable('native age, turn or random seed is unavailable.');
  }
  const token = `${seed}:${age}:${turn}`;
  if (lastProcessed === token || configuration.getValue(STORE_KEY) === token) return;
  if (typeof Game.RandomEvents?.applyEvent !== 'function' || typeof MapStorms === 'undefined' ||
      typeof MapStorms.getActiveStormIDAtPlot !== 'function') {
    unavailable('native applyEvent or active-storm lookup API is unavailable.');
  }
  const writer = Configuration.editGame();
  if (typeof writer?.setValue !== 'function') unavailable('persistent game configuration is unavailable.');
  const realism = GameInfo.RealismSettings.lookup(configuration.getValue('RealismSettingType'))?.RealismSettingType;
  if (!realism) unavailable('selected native disaster realism setting is unavailable.');
  const ageTurns = southernStormAgeTurns(age);
  const frequencies = [...GameInfo.RandomEventFrequencies].filter(row => row.RealismSettingType === realism);
  if (!frequencies.length) unavailable('selected native disaster frequencies are unavailable.');
  const biomes = stormGeography(age, seed), plan = [];
  for (const frequency of frequencies) {
    const definition = GameInfo.RandomEvents.lookup(frequency.RandomEventType);
    if (!definition || definition.EffectOperatorType !== 'STORM' || !STORM_CLASSES.has(definition.EventClass)) continue;
    const group = biomes.get(definition.BiomeType);
    if (!group?.south.length) continue;
    const rate = frequency.OccurrencesPerAge;
    if (!Number.isFinite(rate) || rate < 0) unavailable('native storm frequency is invalid.');
    const expected = 9 * rate * group.south.length / group.count / ageTurns;
    const draw = salt => southernStormDraw(seed, age, turn, definition.RandomEventType, salt);
    const count = Math.floor(expected) + (draw('count') < expected % 1 ? 1 : 0);
    for (let index = 0; index < count; index++) {
      const location = group.south[Math.floor(draw(`plot:${index}`) * group.south.length)];
      plan.push({ eventType: definition.RandomEventType, biome: definition.BiomeType, ...location });
    }
  }
  // Claim before dispatch: reloading or another owner's activation cannot
  // replay effects. An interruption between claim and dispatch can lose a draw.
  writer.setValue(STORE_KEY, token);
  lastProcessed = token;
  const reserved = new Set();
  for (const event of plan) {
    const biome = GameInfo.Biomes.lookup(GameplayMap.getBiomeType(event.x, event.y))?.BiomeType;
    if (biome !== event.biome || GameplayMap.isWater(event.x, event.y) !== (biome === 'BIOME_MARINE')) continue;
    if (reserved.has(event.plotIndex) || MapStorms.getActiveStormIDAtPlot(event.plotIndex)) continue;
    reserved.add(event.plotIndex);
    // Verified in Base\Platforms\Windows\Config\TunerPanels\Random Events.ltp.
    // App-UI debug availability and host-to-client replication need a live test.
    Game.RandomEvents.applyEvent({ eventType: event.eventType, plotIndex: event.plotIndex });
  }
}

engine.on('PlayerTurnActivated', runSouthernStorms);
