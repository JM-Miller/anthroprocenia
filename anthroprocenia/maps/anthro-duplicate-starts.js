export function planDuplicateStarts(players, neighbors, valid, fertility, fallbackPlots = function* () {}) {
  const groups = new Map();
  for (const player of players) {
    if (!Number.isInteger(player.plot) || player.plot < 0) throw new Error(`Missing starting plot for player ${player.id}`);
    if (player.civilization == null) throw new Error(`Missing civilization for player ${player.id}`);
    const key = String(player.civilization);
    if (!groups.has(key)) groups.set(key, []);
    groups.get(key).push(player);
  }
  const reserved = new Set([...groups.values()].map(group => group[0].plot));
  const assignments = [];
  for (const group of groups.values()) {
    if (group.length < 2) continue;
    reserved.delete(group[0].plot);
    let cluster = null;
    function* anchors() {
      yield* group.map(player => player.plot);
      yield* fallbackPlots();
    }
    for (const anchor of anchors()) {
      if (reserved.has(anchor) || !valid(anchor)) continue;
      const plots = [anchor], seen = new Set(plots);
      for (let cursor = 0; cursor < plots.length && plots.length < group.length; cursor++) {
        const options = neighbors(plots[cursor]).filter(plot =>
          !seen.has(plot) && !reserved.has(plot) && valid(plot));
        options.sort((a, b) => fertility(b) - fertility(a) || a - b);
        for (const plot of options) {
          if (plots.length === group.length) break;
          if (seen.has(plot)) continue;
          seen.add(plot); plots.push(plot);
        }
      }
      if (plots.length === group.length) { cluster = plots; break; }
    }
    if (!cluster) throw new Error(`Cannot place ${group.length} ${group[0].civilization} starts on adjacent legal land tiles`);
    group.forEach((player, index) => {
      reserved.add(cluster[index]);
      assignments.push({ id: player.id, plot: cluster[index] });
    });
  }
  return assignments;
}

function clusterDuplicateStarts() {
  // Authored maps retain their own TSL placement and alternate homelands.
  if (Configuration.getMapValue('MapName')) return;
  const script = Configuration.getMapValue('Script');
  const historical = Configuration.getMapValue('CivilizationTSL');
  if (String(script).includes('anthro-earthlike-voronoi.js') &&
      historical !== false && historical !== 0 && historical !== '0') return;
  const width = GameplayMap.getGridWidth(), height = GameplayMap.getGridHeight();
  const players = Players.getAliveMajorIds().slice().sort((a, b) => a - b).map(id => ({
    id, civilization: Players.get(id).civilizationType, plot: StartPositioner.getStartPosition(id),
  }));
  const location = plot => ({ x: plot % width, y: Math.floor(plot / width) });
  const valid = plot => {
    if (!Number.isInteger(plot) || plot < 0 || plot >= width * height) return false;
    const { x, y } = location(plot);
    return !GameplayMap.isWater(x, y) && !GameplayMap.isMountain(x, y) &&
      !GameplayMap.isNaturalWonder(x, y) && GameplayMap.getResourceType(x, y) === ResourceTypes.NO_RESOURCE;
  };
  const neighbors = plot => {
    const result = [];
    for (let direction = 0; direction < 6; direction++) {
      const point = GameplayMap.getAdjacentPlotLocation(location(plot), direction);
      if (point && point.x >= 0 && point.x < width && point.y >= 0 && point.y < height) {
        result.push(point.y * width + point.x);
      }
    }
    return result;
  };
  const assignments = planDuplicateStarts(players, neighbors, valid, plot => {
    const { x, y } = location(plot);
    return StartPositioner.getPlotFertilityForCoord(x, y);
  }, function* () {
    for (let plot = 0; plot < width * height; plot++) yield plot;
  });
  for (const assignment of assignments) StartPositioner.setStartPosition(assignment.plot, assignment.id);
  if (assignments.length) console.log(`[ANTHROPROCENIA] Placed ${assignments.length} duplicate civilization starts in tile-adjacent groups.`);
}

engine.on('GenerateMap', () => {
  const recalculate = FertilityBuilder.recalculate;
  FertilityBuilder.recalculate = function (...args) {
    FertilityBuilder.recalculate = recalculate;
    const result = recalculate.apply(this, args);
    clusterDuplicateStarts();
    return result;
  };
});
