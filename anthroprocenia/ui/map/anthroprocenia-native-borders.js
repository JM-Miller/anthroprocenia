export function installCityBorderGuard(layer, { engine, map, players, noPlayer, report,
  schedule = callback => setTimeout(callback, 0), cancel = id => clearTimeout(id) }) {
  if (!layer || !(layer.borderOverlayMap instanceof Map) || !(layer.ownedPlotMap instanceof Map) ||
      typeof layer.onPlotOwnershipChanged !== 'function') {
    throw new Error('Native city-border layer is unavailable; renderer allocation guard was not installed.');
  }
  if (layer.anthroBorderGuard) return layer.anthroBorderGuard;
  const original = layer.onPlotOwnershipChanged, pending = new Map(), waiting = new Map();
  let timer = null, disposed = false;
  const apply = (plot, entry) => {
    if (map.getOwner(entry.location.x, entry.location.y) !== entry.owner || !players.get(entry.owner)) {
      pending.delete(plot);
      return true;
    }
    const center = layer.findCityCenterIndexForPlotIndex(plot);
    if (!Number.isInteger(center) || center < 0) return false;
    const location = map.getLocationFromIndex(center);
    if (map.getOwner(location.x, location.y) !== entry.owner) return false;
    const overlay = layer.borderOverlayMap.get(center) || layer.getBorderOverlay(center);
    overlay.setPlotGroups(plot, 0);
    layer.ownedPlotMap.set(plot, center);
    pending.delete(plot);
    return true;
  };
  const flush = () => {
    timer = null;
    for (const [plot, entry] of pending) {
      if (!apply(plot, entry) && ++entry.attempts >= 3) {
        if (!entry.reported) {
          report(`Native city border deferred at plot ${plot}: ownership has no valid settlement center. No GPU overlay was allocated.`);
          entry.reported = true;
        }
        waiting.set(plot, entry);
        pending.delete(plot);
      }
    }
    if (pending.size) timer = schedule(flush);
  };
  const retry = () => {
    if (pending.size && timer === null) timer = schedule(flush);
  };
  const initialized = () => {
    for (const [plot, entry] of waiting) {
      entry.attempts = 0;
      pending.set(plot, entry);
    }
    waiting.clear();
    retry();
  };
  const changed = data => {
    const plot = map.getIndexFromLocation(data.location);
    // Ownership events report the new state. Looking up the old border must never allocate one.
    const previousCenter = layer.ownedPlotMap.get(plot);
    const previous = layer.borderOverlayMap.get(previousCenter) || layer.borderOverlayMap.get(plot);
    if (previous) previous.clearPlotGroups(plot);
    layer.ownedPlotMap.delete(plot);
    pending.delete(plot);
    waiting.delete(plot);
    if (data.owner === noPlayer) return;
    const entry = { location: data.location, owner: data.owner, attempts: 0 };
    if (!apply(plot, entry)) { pending.set(plot, entry); retry(); }
  };
  engine.off('PlotOwnershipChanged', original);
  layer.onPlotOwnershipChanged = changed;
  engine.on('PlotOwnershipChanged', changed);
  engine.on('CityInitialized', initialized);
  engine.on('CityAddedToMap', initialized);
  const guard = {
    dispose() {
      if (disposed) return;
      disposed = true;
      if (timer !== null) cancel(timer);
      pending.clear();
      waiting.clear();
      engine.off('PlotOwnershipChanged', changed);
      engine.off('CityInitialized', initialized);
      engine.off('CityAddedToMap', initialized);
      layer.onPlotOwnershipChanged = original;
      engine.on('PlotOwnershipChanged', original);
      delete layer.anthroBorderGuard;
    },
  };
  layer.anthroBorderGuard = guard;
  return guard;
}
