const STORE_KEY = 'CivAnthroprocenia__southernStormTurnV1';
const STORM_CLASSES = new Set([
  'CLASS_BLIZZARD', 'CLASS_DUSTSTORM', 'CLASS_TORNADO',
  'CLASS_THUNDERSTORM', 'CLASS_HURRICANE',
]);
let lastProcessed;
let geography;

function unavailable(detail) {
  throw new Error(`Regional disasters: ${detail}`);
}

export function disasterRowMultiplier(y, height) {
  if (!Number.isInteger(height) || height <= 0 || !Number.isInteger(y) || y < 0 || y >= height) {
    unavailable('invalid disaster row or map height.');
  }
  const start = Math.max(0, Math.floor((height - 10) / 2)), end = Math.min(height, start + 10);
  if (y < 10 || y >= height - 10) return 8;
  if (y >= start && y < end) return 6;
  if (y >= start - 5 && y < end + 5) return 3;
  return 1;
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
  const biomes = new Map();
  for (let y = 0; y < height; y++) {
    for (let x = 0; x < width; x++) {
      const biome = GameInfo.Biomes.lookup(GameplayMap.getBiomeType(x, y))?.BiomeType;
      if (!biome) unavailable('native plot biome is unavailable.');
      const water = GameplayMap.isWater(x, y);
      if ((biome === 'BIOME_MARINE') !== water) continue;
      let group = biomes.get(biome);
      if (!group) biomes.set(biome, group = { count: 0, origins: [] });
      group.count++;
      const weight = disasterRowMultiplier(y, height) - 1;
      if (weight) group.origins.push({ x, y, plotIndex: GameplayMap.getIndexFromXY(x, y), weight });
    }
  }
  geography = { key, biomes };
  return biomes;
}

function disasterOrigins(definition, biomes) {
  if (definition.EffectOperatorType === 'STORM' && STORM_CLASSES.has(definition.EventClass)) {
    return biomes.get(definition.BiomeType);
  }
  const height = GameplayMap.getGridHeight(), origins = [];
  let count = 0;
  if (definition.EventClass === 'CLASS_FLOOD' && definition.EffectOperatorType === 'FLOODPLAIN') {
    if (typeof MapRivers === 'undefined' || typeof MapRivers.getRiverPlots !== 'function') {
      unavailable('native floodable-river lookup is unavailable.');
    }
    for (let index = 0; index < MapRivers.numRivers; index++) {
      const id = MapRivers.getRiverIDByIndex(index), river = MapRivers.getRiver(id);
      if (!river?.isFloodable || !GameInfo.NamedRivers.lookup(river.type)) continue;
      const plots = MapRivers.getRiverPlots(id);
      if (!plots?.length) unavailable('native floodable river has no plots.');
      count++;
      // A flood affects the whole river; average its rows rather than counting
      // a river that crosses several bands as several independent disasters.
      const weight = plots.reduce((sum, plot) => sum +
        disasterRowMultiplier(GameplayMap.getLocationFromIndex(plot).y, height) - 1, 0) / plots.length;
      if (weight) origins.push({ river: river.type, riverID: id, weight });
    }
  } else if (definition.EventClass === 'CLASS_VOLCANO' && definition.EffectOperatorType === 'VOLCANO') {
    if (typeof MapFeatures === 'undefined' || typeof MapFeatures.getVolcanoIDByIndex !== 'function') {
      unavailable('native volcano lookup is unavailable.');
    }
    for (let index = 0; index < MapFeatures.numVolcanoes; index++) {
      const plotIndex = MapFeatures.getVolcanoIDByIndex(index);
      const volcano = MapFeatures.getVolcanoTypeByIndex(index);
      const feature = volcano.collection === Database.makeHash(GameInfo.Features.tableName) ?
        GameInfo.Features.lookup(volcano.type)?.FeatureType : null;
      if (!MapFeatures.isVolcanoActiveAt(plotIndex) ||
          (definition.NaturalWonder ? feature !== definition.NaturalWonder : feature)) continue;
      count++;
      const weight = disasterRowMultiplier(GameplayMap.getLocationFromIndex(plotIndex).y, height) - 1;
      if (weight) origins.push({ plotIndex, volcano, weight });
    }
  }
  return { count, origins };
}

function availableOrigin(definition, origin, reserved) {
  const key = origin.riverID !== undefined ? `river:${origin.riverID}` : `plot:${origin.plotIndex}`;
  if (reserved.has(key)) return false;
  if (definition.EffectOperatorType === 'STORM') {
    const biome = GameInfo.Biomes.lookup(GameplayMap.getBiomeType(origin.x, origin.y))?.BiomeType;
    if (biome !== definition.BiomeType ||
        GameplayMap.isWater(origin.x, origin.y) !== (biome === 'BIOME_MARINE') ||
        MapStorms.getActiveStormIDAtPlot(origin.plotIndex)) return false;
  } else if (origin.riverID !== undefined) {
    if (MapRivers.getRiver(origin.riverID).isFlooded) return false;
  } else if (MapFeatures.getVolcanoEruptionInfoAt(origin.plotIndex)?.isErupting) return false;
  return true;
}

// Frequencies already include global scaling. Supplement each eligible origin
// by (regional multiplier - 1); native occupied hazards and immunity still apply.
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
  const biomes = stormGeography(age, seed), plan = [], reserved = new Set();
  for (const frequency of frequencies) {
    const definition = GameInfo.RandomEvents.lookup(frequency.RandomEventType);
    if (!definition) unavailable('native disaster definition is unavailable.');
    const group = disasterOrigins(definition, biomes);
    if (!group?.origins.length) continue;
    const rate = frequency.OccurrencesPerAge;
    if (!Number.isFinite(rate) || rate < 0) unavailable('native storm frequency is invalid.');
    const totalWeight = group.origins.reduce((sum, origin) => sum + origin.weight, 0);
    const expected = rate * totalWeight / group.count / ageTurns;
    const draw = salt => southernStormDraw(seed, age, turn, definition.RandomEventType, salt);
    const count = Math.floor(expected) + (draw('count') < expected % 1 ? 1 : 0);
    const choices = group.origins.filter(origin => availableOrigin(definition, origin, reserved));
    let remainingWeight = choices.reduce((sum, origin) => sum + origin.weight, 0);
    for (let index = 0; index < count; index++) {
      if (!choices.length) break;
      let threshold = draw(`plot:${index}`) * remainingWeight, selected = 0;
      while (selected < choices.length - 1 && threshold >= choices[selected].weight) {
        threshold -= choices[selected++].weight;
      }
      const [origin] = choices.splice(selected, 1);
      remainingWeight -= origin.weight;
      reserved.add(origin.riverID !== undefined ? `river:${origin.riverID}` : `plot:${origin.plotIndex}`);
      const event = { eventType: definition.RandomEventType };
      if (origin.plotIndex !== undefined) event.plotIndex = origin.plotIndex;
      if (origin.river !== undefined) event.river = origin.river;
      if (origin.volcano !== undefined) event.volcano = origin.volcano;
      if (definition.NaturalWonder) event.feature = definition.NaturalWonder;
      plan.push(event);
    }
  }
  // Claim before dispatch: reloading or another owner's activation cannot
  // replay effects. An interruption between claim and dispatch can lose a draw.
  writer.setValue(STORE_KEY, token);
  lastProcessed = token;
  for (const event of plan) {
    // Verified in Base\Platforms\Windows\Config\TunerPanels\Random Events.ltp.
    // App-UI debug availability and host-to-client replication need a live test.
    Game.RandomEvents.applyEvent(event);
  }
}

engine.on('PlayerTurnActivated', runSouthernStorms);
