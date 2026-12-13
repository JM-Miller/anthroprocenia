import { civilizationHomelands } from './civilization-homelands.js';

export function earthlikeHomeland(longitude, latitude, width, height) {
  return { x: ((longitude + 180) / 360 * width + width) % width,
    y: Math.max(0, Math.min(height - 1, (latitude + 90) / 180 * height)) };
}

export function planEarthlikeStarts(players, width, height, valid, fertility, homelands = civilizationHomelands) {
  const occupied = new Set(), starts = new Map();
  for (const player of players.slice().sort((a, b) => Number(b.human) - Number(a.human) || a.id - b.id)) {
    const coordinates = homelands[player.civilization.replace(/^CIVILIZATION_/, '')];
    if (!coordinates) throw new Error(`Earthlike: no historical homeland for ${player.civilization}.`);
    const target = earthlikeHomeland(...coordinates, width, height);
    let best = -1, bestDistance = Infinity, bestFertility = -Infinity;
    for (let plot = 0; plot < width * height; plot++) {
      if (occupied.has(plot) || !valid(plot)) continue;
      const dx = Math.abs(plot % width - target.x);
      const distance = Math.hypot(Math.min(dx, width - dx), Math.floor(plot / width) - target.y);
      const value = fertility(plot);
      if (distance < bestDistance || distance === bestDistance && value > bestFertility) {
        best = plot; bestDistance = distance; bestFertility = value;
      }
    }
    if (best < 0) throw new Error(`Earthlike: no unoccupied legal homeland for player ${player.id}.`);
    occupied.add(best); starts.set(player.id, best);
  }
  return starts;
}

export function assignEarthlikeHomelands(width, height, ordinaryStarts) {
  const option = Configuration.getMapValue('CivilizationTSL');
  if (option === false || option === 0 || option === '0') return ordinaryStarts;
  const location = plot => [plot % width, Math.floor(plot / width)];
  const players = Players.getAliveMajorIds().map(id => {
    const player = Players.get(id);
    return { id, human: player.isHuman,
      civilization: GameInfo.Civilizations.lookup(player.civilizationType).CivilizationType };
  });
  const starts = planEarthlikeStarts(players, width, height, plot =>
    !GameplayMap.isWater(...location(plot)) && !GameplayMap.isMountain(...location(plot)) &&
    !GameplayMap.isNaturalWonder(...location(plot)) &&
    !GameInfo.Features.lookup(GameplayMap.getFeatureType(...location(plot)))?.Impassable &&
    GameplayMap.getResourceType(...location(plot)) === ResourceTypes.NO_RESOURCE,
  plot => StartPositioner.getPlotFertilityForCoord(...location(plot)));
  for (const [id, plot] of starts) {
    StartPositioner.setStartPosition(plot, id);
    if (StartPositioner.getStartPosition(id) !== plot) throw new Error(`Earthlike: native homeland assignment failed for ${id}.`);
  }
  console.log(`Earthlike: assigned ${starts.size} scale-adjusted historical homelands.`);
  return [...starts.values()];
}
