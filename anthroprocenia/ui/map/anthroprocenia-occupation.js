/**
 * Recorder integration: collectOccupationCities consumes the city objects from
 * player.Cities.getCities() and GameplayMap, not guessed city occupation methods.
 * Native base-standard/ui/diplomacy-peace-deal/panel-diplomacy-peace-deal.js
 * identifies captured settlements by originalOwner != owner, excluding
 * mostRecentTranseferType == CityTransferTypes.BY_INCORPORATE_CITY_STATE (native spelling).
 * Stripes last only through Happiness.hasUnrest, the native purchase restriction.
 * ui/lenses/layer/city-borders-layer.js uses city.getPurchasedPlots() for territory.
 *
 * Persist updateOccupationState's complete JSON result on EVERY player frame,
 * including same-turn replacements; restore it on load. Missing legacy state
 * starts empty: historical movement/ownership must never be invented.
 * City observations update only currently visible territory; unobserved tiles
 * retain last-observed ownership. Movements are actual traversals, not inferred
 * straight lines between recorder unit endpoints. Each step is [plot, visibility]
 * as observed by localPlayerID AT MOVEMENT TIME (2 = visible). Never supply a
 * unit's globally queried hidden position as an observed step.
 * Trails track the MOST RECENT observed occupant per LAND tile: a tile stripes
 * only while its latest observed unit belongs to a civilization at war with the
 * tile's current owner. Any newer observed unit replaces or clears the mark,
 * and every mark reverts as soon as that war ends or the tile changes hands.
 *
 * Playback: buildOccupationOverlayIndex once per frame with LOCAL reveal gating,
 * then occupationTileStyle for base fill groups and occupationStripeGroups for
 * stripe fill groups, before borders/labels. Batch one canvas fill per color,
 * never per tile: native Cohtml retains resources for every fill. Keep normal
 * owner data for gameplay/borders; the style
 * overrides the fill base only. Fog gating is mandatory even with optional fog
 * rendering disabled. Occupation wins over coincident trails without deleting
 * them. Rebuild the index when reveal state changes.
 */

const VERSION = 2;
const SQRT2 = Math.SQRT2;

function integer(value, name) {
  if (!Number.isInteger(value) || value < 0) throw new TypeError(`${name} must be a non-negative integer.`);
  return value;
}

function pair(a, b) { return a < b ? `${a},${b}` : `${b},${a}`; }

/**
 * Returns [{originalOwner, owner, occupied, plots}], with only locally visible
 * city centers and locally visible purchased plots. Pass the COMPLETE native
 * city collection, not a collection restricted to the local player's cities.
 * Native exceptions propagate; absent APIs are integration errors, not fallbacks.
 */
export function collectOccupationCities({ cities, map, localPlayerID, cityTransferTypes }) {
  integer(localPlayerID, 'localPlayerID');
  if (!map || typeof map.getRevealedState !== 'function' ||
      typeof map.getLocationFromIndex !== 'function') throw new TypeError('Occupation capture requires native map visibility and locations.');
  if (cityTransferTypes?.BY_INCORPORATE_CITY_STATE == null) throw new TypeError('Occupation capture requires CityTransferTypes.BY_INCORPORATE_CITY_STATE.');
  const observations = [];
  for (const city of cities) {
    if (!city?.location) throw new TypeError('Occupation capture requires a city location.');
    const { x, y } = city.location;
    if (map.getRevealedState(localPlayerID, x, y) !== 2) continue;
    integer(city.originalOwner, 'city.originalOwner');
    integer(city.owner, 'city.owner');
    if (city.mostRecentTranseferType == null || typeof city.getPurchasedPlots !== 'function') {
      throw new TypeError('Occupation capture requires native city transfer type and purchased plots.');
    }
    const plots = [];
    for (const plot of city.getPurchasedPlots()) {
      integer(plot, 'city plot');
      const location = map.getLocationFromIndex(plot);
      if (map.getRevealedState(localPlayerID, location.x, location.y) === 2) plots.push(plot);
    }
    observations.push({
      originalOwner: city.originalOwner, owner: city.owner,
      occupied: city.Happiness?.hasUnrest === true && city.originalOwner !== city.owner &&
        city.mostRecentTranseferType !== cityTransferTypes.BY_INCORPORATE_CITY_STATE,
      plots,
    });
  }
  return observations;
}

/**
 * Trails normalize to Map(plot => [occupant owners]): version 2 stores one most
 * recent occupant per plot; version 1 rows ([owner, [plot, ...]]) are accepted
 * so previously recorded frames still render their historical stripes.
 */
function readState(previous, localPlayerID) {
  if (previous == null) return { occupation: new Map(), trails: new Map(), version: VERSION };
  if (previous.version !== VERSION && previous.version !== 1) throw new TypeError(`Unsupported occupation state version: ${previous.version}.`);
  if (!Array.isArray(previous.occupation) || !Array.isArray(previous.trails)) throw new TypeError('Invalid occupation state arrays.');
  integer(previous.localPlayerID, 'previous.localPlayerID');
  const occupation = new Map(), trails = new Map();
  for (const row of previous.occupation) {
    if (!Array.isArray(row) || row.length !== 3) throw new TypeError('Invalid occupation row.');
    const [plot, originalOwner, owner] = row;
    integer(plot, 'occupation plot'); integer(originalOwner, 'original owner'); integer(owner, 'occupant');
    if (originalOwner === owner) throw new TypeError('Occupation owners must differ.');
    occupation.set(plot, [originalOwner, owner]);
  }
  if (previous.version === 1) {
    for (const row of previous.trails) {
      if (!Array.isArray(row) || row.length !== 2 || !Array.isArray(row[1])) throw new TypeError('Invalid trail row.');
      const [owner, plots] = row;
      integer(owner, 'trail owner');
      for (const plot of plots) {
        integer(plot, 'trail plot');
        if (!trails.has(plot)) trails.set(plot, []);
        trails.get(plot).push(owner);
      }
    }
  } else {
    for (const row of previous.trails) {
      if (!Array.isArray(row) || row.length !== 2) throw new TypeError('Invalid trail row.');
      const [plot, owner] = row;
      integer(plot, 'trail plot'); integer(owner, 'trail occupant');
      trails.set(plot, [owner]);
    }
  }
  // A viewpoint change must not inherit another human's observations.
  return previous.localPlayerID === localPlayerID ? { occupation, trails, version: previous.version }
    : { occupation: new Map(), trails: new Map(), version: VERSION };
}

/**
 * Input cities: collectOccupationCities result; visibility(plot) is LOCAL
 * current native/reconstructed reveal state (0/1/2).
 * Input movements: [{localPlayerID, owner, steps: [[plot, visibilityAtStep], ...]}].
 * Feed only newly captured traversals plus every unit's current standing plot,
 * including the local player's own units: the LATEST observed unit on a tile
 * replaces or clears its mark. Do NOT replay merged historical same-frame paths
 * after peace, or old traces could revive.
 * Optional movement.atWar records event-time hostility toward the step's tile
 * holder. Supply it on segments spanning diplomacy changes; without it the
 * supplied relationship graph must also describe the traversal time. Peaceful
 * movement before a declaration is not hostile movement, even when the next
 * capture's current graph says war.
 * Input relationships: complete broad relationship Map("min,max" => code);
 * code 4 is war. Missing pairs are not war. Capture this map BEFORE delta coding.
 * Input tileOwner(plot): the tile's current owner (-1 unowned); isLand(plot):
 * whether the tile is land. A mark exists only on land while its occupant is at
 * war with the tile's owner — peace, conquest, or a newer occupant removes it.
 * Optional clearedPlots: locally observed razing/territory-loss plots no longer
 * belonging to any observed city. Absence from a fog-filtered city collection
 * alone is NOT evidence of destruction. Clear only explicitly observed losses.
 * Output: {version:2, localPlayerID, occupation:[[plot,originalOwner,occupant],...],
 *          trails:[[plot,occupantOwner],...]}, sorted, deduplicated, JSON-safe.
 * The previous object is never mutated. No ids/units/turn histories are retained.
 */
export function updateOccupationState({ previous, cities = [], clearedPlots = [], movements = [], relationships, localPlayerID, visibility, tileOwner, isLand }) {
  integer(localPlayerID, 'localPlayerID');
  if (!(relationships instanceof Map) || typeof visibility !== 'function') throw new TypeError('Occupation update requires relationships Map and local visibility.');
  if (typeof tileOwner !== 'function' || typeof isLand !== 'function') throw new TypeError('Occupation update requires tile ownership and land classification.');
  const { occupation, trails, version } = readState(previous, localPlayerID);
  if (version === 1) trails.clear();   // v1 trails lack per-tile occupants; marks regrow from fresh observations
  const hostileOn = (owner, plot) => {
    const holder = tileOwner(plot);
    return Number.isInteger(holder) && holder >= 0 && holder !== owner && relationships.get(pair(owner, holder)) === 4;
  };
  for (const plot of [...trails.keys()]) {
    if (!isLand(plot) || !trails.get(plot).every(owner => hostileOn(owner, plot))) trails.delete(plot);
  }
  for (const plot of clearedPlots) {
    integer(plot, 'cleared occupation plot');
    if (visibility(plot) === 2) occupation.delete(plot);
  }
  for (const city of cities) {
    integer(city.originalOwner, 'city original owner'); integer(city.owner, 'city owner');
    if (typeof city.occupied !== 'boolean' || !Array.isArray(city.plots)) throw new TypeError('Invalid city observation.');
    for (const plot of city.plots) {
      integer(plot, 'city plot');
      if (visibility(plot) !== 2) continue;
      if (city.occupied && city.originalOwner !== city.owner) occupation.set(plot, [city.originalOwner, city.owner]);
      else occupation.delete(plot);
    }
  }
  for (const movement of movements) {
    integer(movement.owner, 'movement owner'); integer(movement.localPlayerID, 'movement localPlayerID');
    if (!Array.isArray(movement.steps)) throw new TypeError('Actual movement steps are required.');
    if (movement.atWar != null && typeof movement.atWar !== 'boolean') throw new TypeError('Movement atWar must be an event-time boolean.');
    if (movement.localPlayerID !== localPlayerID) continue;
    for (const step of movement.steps) {
      if (!Array.isArray(step) || step.length !== 2 || ![0, 1, 2].includes(step[1])) throw new TypeError('Movement steps require [plot, local visibility at traversal].');
      const [plot, revealedState] = step;
      integer(plot, 'movement plot');
      if (revealedState !== 2 || !isLand(plot)) continue;
      if (movement.atWar !== false && hostileOn(movement.owner, plot)) trails.set(plot, [movement.owner]);
      else trails.delete(plot);
    }
  }
  return {
    version: VERSION, localPlayerID,
    occupation: [...occupation].sort((a, b) => a[0] - b[0]).map(([plot, owners]) => [plot, ...owners]),
    trails: [...trails].sort((a, b) => a[0] - b[0]).map(([plot, owners]) => [plot, owners[owners.length - 1]]),
  };
}

/** Mandatory local fog filter; remembered observations may render in revealed fog (1). */
export function buildOccupationOverlayIndex(state, { localPlayerID, visibility }) {
  integer(localPlayerID, 'localPlayerID');
  if (typeof visibility !== 'function') throw new TypeError('Occupation rendering requires local visibility.');
  const { occupation, trails } = readState(state, localPlayerID), index = new Map();
  for (const [plot, owners] of [...trails].sort((a, b) => a[0] - b[0])) {
    if (![1, 2].includes(visibility(plot))) continue;
    index.set(plot, { kind: 'trail', stripeOwners: [...owners] });
  }
  for (const [plot, [originalOwner, owner]] of occupation) {
    if (![1, 2].includes(visibility(plot))) continue;
    index.set(plot, { kind: 'occupation', baseOwner: originalOwner, stripeOwners: [owner] });
  }
  return index;
}

/**
 * colorForOwner returns the SAME canvas fill color used by normal civ territory.
 * baseOwner is the real tile owner; display-only trail contrast NEVER changes it.
 * Trails on unowned tiles use terrainColor. On an invading owner's own territory
 * use the local player's color underneath, so same-color stripes remain visible.
 * True city occupation always uses its original owner's base, taking precedence.
 */
export function occupationTileStyle(overlay, baseOwner, colorForOwner, { localPlayerID, terrainColor } = {}) {
  if (!overlay) return null;
  let baseColor;
  if (overlay.kind === 'occupation') baseColor = colorForOwner(overlay.baseOwner);
  else if (baseOwner == null || baseOwner < 0) {
    if (typeof terrainColor !== 'string' || !terrainColor) throw new TypeError('Unowned hostile trail tiles require their ordinary terrain color.');
    baseColor = terrainColor;
  } else if (overlay.stripeOwners.includes(baseOwner)) {
    integer(localPlayerID, 'localPlayerID for hostile trail contrast');
    baseColor = colorForOwner(localPlayerID);
  } else baseColor = colorForOwner(baseOwner);
  return {
    baseColor,
    stripeColors: overlay.stripeOwners.map(owner => colorForOwner(owner)),
  };
}

function clipBand(vertices, boundary, above) {
  const result = [];
  for (let i = 0; i < vertices.length; i++) {
    const a = vertices[i], b = vertices[(i + 1) % vertices.length];
    const da = (a[1] - a[0]) / SQRT2 - boundary, db = (b[1] - b[0]) / SQRT2 - boundary;
    const insideA = above ? da >= 0 : da <= 0, insideB = above ? db >= 0 : db <= 0;
    if (insideA) result.push(a);
    if (insideA !== insideB) {
      const t = da / (da - db);
      result.push([a[0] + t * (b[0] - a[0]), a[1] + t * (b[1] - a[1])]);
    }
  }
  return result;
}

/**
 * Convex tile polygon -> clipped bands [{band, vertices}].
 * Screen coordinates (+y down): every stripe is parallel to (1,1), exactly
 * TOP-LEFT to BOTTOM-RIGHT. Global phase keeps neighboring tiles aligned.
 * Spacing/width are perpendicular screen-pixel distances; width < spacing
 * leaves the original owner's base visible. No browser/native dependencies.
 */
export function descendingStripePolygons(vertices, { spacing = 8, width = 3, phase = 0 } = {}) {
  if (!Array.isArray(vertices) || vertices.length < 3 ||
      vertices.some(p => !Array.isArray(p) || p.length !== 2 || !p.every(Number.isFinite))) throw new TypeError('Stripes require a finite convex tile polygon.');
  if (!Number.isFinite(spacing) || !Number.isFinite(width) || !Number.isFinite(phase) ||
      width <= 0 || spacing <= width) throw new RangeError('Stripe spacing must exceed its positive width.');
  const projections = vertices.map(([x, y]) => (y - x) / SQRT2);
  const first = Math.floor((Math.min(...projections) - phase - width) / spacing);
  const last = Math.floor((Math.max(...projections) - phase) / spacing);
  const bands = [];
  for (let band = first; band <= last; band++) {
    const start = phase + band * spacing;
    const polygon = clipBand(clipBand(vertices, start, true), start + width, false);
    if (polygon.length >= 3) bands.push({ band, vertices: polygon });
  }
  return bands;
}

/**
 * Returns Map(canvasColor => [polygon, ...]) for one beginPath/fill per color.
 * verticesForPlot(plot) supplies a convex tile polygon, e.g. six hexVert results.
 * The supplied overlay index has already passed mandatory local fog gating.
 * Paint base territory groups first, then these stripe groups. Exact clipping
 * prevents adjacent hexes overlapping and punching native even-odd fill holes.
 */
export function occupationStripeGroups(overlays, { verticesForPlot, colorForOwner, geometry } = {}) {
  if (!(overlays instanceof Map) || typeof verticesForPlot !== 'function' || typeof colorForOwner !== 'function') {
    throw new TypeError('Stripe grouping requires an overlay Map, tile vertices and player colors.');
  }
  const groups = new Map();
  for (const [plot, overlay] of [...overlays].sort((a, b) => a[0] - b[0])) {
    const colors = overlay.stripeOwners.map(owner => colorForOwner(owner));
    if (!colors.length) continue;
    for (const stripe of descendingStripePolygons(verticesForPlot(plot), geometry)) {
      const index = ((stripe.band % colors.length) + colors.length) % colors.length;
      const color = colors[index];
      if (!groups.has(color)) groups.set(color, []);
      groups.get(color).push(stripe.vertices);
    }
  }
  return groups;
}

/**
 * Standalone/test canvas convenience: base FIRST, then clipped stripes.
 * Persistent native map rendering must use occupationStripeGroups instead,
 * batching fills by color to avoid Cohtml's cumulative resource leak.
 */
export function paintOccupationTile(context, vertices, style, geometry) {
  if (!style || !Array.isArray(style.stripeColors) || !style.stripeColors.length) throw new TypeError('Occupation painting requires base and stripe colors.');
  const stripes = descendingStripePolygons(vertices, geometry);
  const fill = (polygon, color) => {
    context.beginPath();
    context.moveTo(...polygon[0]);
    for (let i = 1; i < polygon.length; i++) context.lineTo(...polygon[i]);
    context.closePath();
    context.fillStyle = color;
    context.fill();
  };
  context.save();
  try {
    fill(vertices, style.baseColor);
    for (const stripe of stripes) {
      const index = ((stripe.band % style.stripeColors.length) + style.stripeColors.length) % style.stripeColors.length;
      fill(stripe.vertices, style.stripeColors[index]);
    }
  } finally { context.restore(); }
}
