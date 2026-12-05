import { uiGlyph, installModUi } from '/shared/anthroprocenia-ui.js';
import { geographyFields, validateGeographyNames, validateGeographyPlacement } from '/geography.mjs';
import { hierarchyFields, prepareHierarchyPaint, projectHierarchy } from '/hierarchy.mjs';

installModUi(document, 'editor-root', caption => caption);
const $ = id => document.getElementById(id);
const fields = ['terrain', 'biome', 'feature', 'resource', 'effects', 'continent', 'elevation', ...Object.keys(geographyFields)];
const directionNames = ['NORTHEAST', 'EAST', 'SOUTHEAST', 'SOUTHWEST', 'WEST', 'NORTHWEST'];
const directions = directionNames.map(name => `DIRECTION_${name}`);
const nullable = ['feature', 'resource', 'continent', ...Object.keys(geographyFields)];
const clone = value => structuredClone(value);
const equal = (a, b) => JSON.stringify(a) === JSON.stringify(b);
const label = value => geographyFields[value] || String(value).replace(/^(TERRAIN|BIOME|FEATURE|RESOURCE|PLOTEFFECT|CONTINENT|CIVILIZATION|DIRECTION)_/, '').replaceAll('_', ' ').toLowerCase().replace(/\b\w/g, c => c.toUpperCase());
const catalogKey = field => ({ effects: 'effect', start: 'civilization' }[field] || field);
const state = {
  project: null, baseline: null, revision: null, catalog: null, busy: true,
  saved: '', dirty: false, tool: 'terrain', mode: 'paint', values: {},
  selected: null, hover: null, undo: [], redo: [], transaction: null,
  gesture: null, space: false, layers: {}, geography: {}, geographyLayer: 'regionName', camera: { x: 0, y: 0, scale: 8 },
};
const canvas = $('map'), ctx = canvas.getContext('2d');
const initialViewport = $('canvas-wrap').getBoundingClientRect();
let frame = 0, viewportWidth = Math.max(1, initialViewport.width - 2), viewportHeight = Math.max(1, initialViewport.height - 2);
const SQRT3 = Math.sqrt(3);

function iconButton(button, icon) {
  const text = button.textContent;
  button.innerHTML = uiGlyph(icon);
  button.append(document.createTextNode(text));
}
document.querySelectorAll('[data-icon]').forEach(button => iconButton(button, button.dataset.icon));
function message(text, kind = '') {
  $('status').textContent = text;
  $('status').dataset.kind = kind;
  $('status').setAttribute('role', kind === 'error' ? 'alert' : 'status');
}
window.addEventListener('error', event => message(`Editor error: ${event.message}`, 'error'));
window.addEventListener('unhandledrejection', event => message(`Editor error: ${event.reason?.message || event.reason}`, 'error'));
function setBusy(busy) {
  state.busy = busy;
  const disabled = busy || !state.project;
  for (const id of ['file-actions', 'tools', 'view-controls', 'layers']) $(id).disabled = disabled;
  // Reload and Open remain available after an initial load failure.
  $('file-actions').disabled = busy;
  for (const id of ['save', 'export']) $(id).disabled = disabled;
  $('inspector-fields').disabled = disabled || !state.selected;
  $('tile-objects').querySelectorAll('button').forEach(button => { button.disabled = disabled; });
  $('reload').disabled = busy;
  $('open').disabled = busy;
  $('map').setAttribute('aria-busy', String(busy));
  updateHistory();
}
function updateHistory() {
  $('undo').disabled = state.busy || !state.undo.length;
  $('redo').disabled = state.busy || !state.redo.length;
}
function updateDirty() {
  state.dirty = !!state.project && JSON.stringify(state.project) !== state.saved;
  document.title = `${state.dirty ? '● ' : ''}${state.project?.name || 'Colossal Earth'} · Map Atelier`;
  $('save').textContent = state.dirty ? 'Save Changes •' : 'Save Changes';
  iconButton($('save'), 'pin');
}
async function request(url, options = {}) {
  const response = await fetch(url, { cache: 'no-store', ...options });
  if (!response.ok) {
    const body = await response.text();
    throw new Error(`${response.status} ${response.statusText}${body ? `: ${body.slice(0, 1000)}` : ''}`);
  }
  return response.json();
}

function validateCatalog(catalog) {
  for (const key of ['terrain', 'biome', 'feature', 'resource', 'effect', 'continent', 'civilization', 'wonder', 'directions']) {
    if (!Array.isArray(catalog?.[key]) || !catalog[key].every(value => typeof value === 'string')) throw new Error(`Catalog ${key} must be a string array.`);
  }
  if (!catalog.terrain.length || !catalog.biome.length || !directions.every(value => catalog.directions.includes(value))) throw new Error('Catalog is missing terrain, biomes, or hex directions.');
  return catalog;
}
function validateProject(project) {
  const fail = text => { throw new Error(`Invalid project: ${text}`); };
  if (!project || project.format !== 'anthro-colossal-earth' || project.version !== 1) fail('expected anthro-colossal-earth version 1.');
  if (!Number.isInteger(project.width) || !Number.isInteger(project.height) || project.width < 1 || project.height < 1 || project.width > 512 || project.height > 512) fail('width and height must be integers from 1 to 512.');
  if (typeof project.name !== 'string') fail('name must be a string.');
  const validXY = (x, y) => Number.isInteger(x) && Number.isInteger(y) && x >= 0 && y >= 0 && x < project.width && y < project.height;
  if (!Array.isArray(project.tiles) || project.tiles.length !== project.width * project.height) fail('tile count does not match dimensions.');
  project.tiles.forEach((tile, index) => {
    if (!tile || typeof tile.terrain !== 'string' || typeof tile.biome !== 'string') fail(`tile ${index}: terrain and biome are required strings.`);
    for (const field of nullable) if ((!Object.hasOwn(geographyFields, field) || tile[field] !== undefined) &&
      tile[field] !== null && typeof tile[field] !== 'string') fail(`tile ${index}: ${field} must be a string or null.`);
    if (tile.elevation !== null && (typeof tile.elevation !== 'number' || !Number.isFinite(tile.elevation))) fail(`tile ${index}: elevation must be finite or null.`);
    if (!Array.isArray(tile.effects) || !tile.effects.every(value => typeof value === 'string')) fail(`tile ${index}: effects must be strings.`);
    if (!Array.isArray(tile.authored) || !tile.authored.every(value => typeof value === 'string')) fail(`tile ${index}: authored must be field names.`);
  });
  for (const key of ['rivers', 'starts', 'wonders']) {
    if (!Array.isArray(project[key])) fail(`${key} must be an array.`);
    for (const [index, item] of project[key].entries()) {
      if (!item || !validXY(item.x, item.y)) fail(`${key} ${index}: invalid origin.`);
      if (key === 'rivers' && (!validXY(item.toX, item.toY) || !directions.includes(item.direction) || typeof item.navigable !== 'boolean')) fail(`river ${index}: invalid endpoint, direction, or navigability.`);
      if (key === 'starts' && (typeof item.civilization !== 'string' || ![0, 1].includes(item.alternate))) fail(`start ${index}: invalid civilization or alternate flag.`);
      if (key === 'wonders' && (typeof item.feature !== 'string' || !Number.isInteger(item.direction) || item.direction < -1 || item.direction > 5)) fail(`wonder ${index}: invalid feature or direction.`);
    }
  }
  validateGeographyNames(project);
  return project;
}
function adoptProject(project, fromServer = false) {
  const geography = projectHierarchy(project).fieldMaps;
  state.project = project;
  state.geography = geography;
  state.baseline = clone(project);
  state.undo = []; state.redo = [];
  state.transaction = null; state.selected = null; state.hover = null;
  if (fromServer) state.saved = JSON.stringify(project);
  $('project-name').value = project.name;
  $('map-size').textContent = `${project.width} × ${project.height} · south Y=0`;
  renderInspector(); updatePalette(); updateDirty(); fit();
}
async function loadProject() {
  if (state.busy && state.project) return;
  finishGesture();
  if (state.dirty && !confirm('Discard unsaved changes and reload the server project?')) return;
  setBusy(true); message('Loading project and catalogs…');
  try {
    const [result, catalog] = await Promise.all([request('/api/project'), request('/api/catalog')]);
    validateProject(result.project);
    if (!Object.hasOwn(result, 'revision')) throw new Error('Project response is missing its revision.');
    state.catalog = validateCatalog(catalog);
    state.revision = result.revision;
    state.geography = result.geography;
    adoptProject(result.project, true);
    message('Project loaded. No files are changed until you confirm Save Changes.', 'success');
  } catch (error) { message(`Load failed: ${error.message}`, 'error'); }
  finally { setBusy(false); }
}
async function saveProject() {
  if (state.busy || !state.project) return;
  finishGesture();
  if (!confirm('Save Changes will create a backup and apply this project to the local mod files. Continue?')) return;
  setBusy(true); message('Saving project and applying overrides…');
  try {
    validateProject(state.project);
    const session = await request('/api/session');
    if (typeof session.token !== 'string' || !session.token) throw new Error('The server did not supply an editor session token.');
    const result = await request('/api/save', {
      method: 'POST', headers: { 'Content-Type': 'application/json', 'X-Editor-Token': session.token },
      body: JSON.stringify({ project: state.project, revision: state.revision }),
    });
    if (!Object.hasOwn(result, 'revision')) throw new Error('Save response is missing its revision; reload before saving again.');
    state.revision = result.revision;
    state.saved = JSON.stringify(state.project);
    updateDirty();
    message(`${result.message || 'Changes saved.'} Backup: ${result.backup || 'No backup path returned.'}`, 'success');
  } catch (error) { message(`Save failed: ${error.message}`, 'error'); }
  finally { setBusy(false); }
}
$('reload').addEventListener('click', loadProject);
$('save').addEventListener('click', saveProject);
$('open').addEventListener('click', () => { if (!state.busy) $('file').click(); });
$('file').addEventListener('change', async event => {
  const file = event.target.files[0];
  if (!file || state.busy) return;
  finishGesture();
  setBusy(true); message('Validating imported JSON…');
  try {
    const project = validateProject(JSON.parse(await file.text()));
    if (!state.catalog) state.catalog = validateCatalog(await request('/api/catalog'));
    // Keep the server revision: imported projects still save against the last observed server revision.
    if (state.revision === null) {
      const current = await request('/api/project');
      if (!Object.hasOwn(current, 'revision')) throw new Error('Cannot establish the server revision.');
      state.revision = current.revision;
      state.saved = JSON.stringify(validateProject(current.project));
      state.geography = current.geography;
    }
    if (state.dirty && !confirm('Discard unsaved changes and replace the map with this JSON file?')) {
      message('Import cancelled; current project retained.');
      return;
    }
    adoptProject(project);
    message('JSON opened locally. Restore uses this imported initial state. Save Changes is still required to apply it.', 'success');
  } catch (error) { message(`Open failed: ${error.message}`, 'error'); }
  finally { $('file').value = ''; setBusy(false); }
});
$('export').addEventListener('click', () => {
  if (state.busy || !state.project) return;
  finishGesture();
  try {
    const blob = new Blob([JSON.stringify(state.project, null, 2)], { type: 'application/json' });
    const url = URL.createObjectURL(blob), anchor = document.createElement('a');
    anchor.href = url; anchor.download = `${state.project.name.replace(/[^a-z0-9_-]/gi, '_') || 'colossal-earth'}.json`;
    anchor.click();
    setTimeout(() => URL.revokeObjectURL(url), 1000);
    message('Project exported. Local mod files were not changed.', 'success');
  } catch (error) { message(`Export failed: ${error.message}`, 'error'); }
});
window.addEventListener('beforeunload', event => {
  if (state.dirty || state.transaction) { event.preventDefault(); event.returnValue = ''; }
});

// Transactions retain only touched tiles and changed object collections, not a map per pointer event.
function begin() {
  if (!state.transaction) state.transaction = { tiles: new Map(), collections: new Map(), name: undefined };
}
function touch(index) {
  begin();
  if (!state.transaction.tiles.has(index)) state.transaction.tiles.set(index, clone(state.project.tiles[index]));
}
function collection(key) {
  begin();
  if (!state.transaction.collections.has(key)) state.transaction.collections.set(key, clone(state.project[key]));
}
function commit() {
  const transaction = state.transaction;
  if (!transaction) return;
  state.transaction = null;
  const entry = { tiles: [], collections: [], name: null };
  for (const [index, before] of transaction.tiles) {
    const after = state.project.tiles[index];
    if (!equal(before, after)) entry.tiles.push({ index, before, after: clone(after) });
  }
  for (const [key, before] of transaction.collections) {
    const after = state.project[key];
    if (!equal(before, after)) entry.collections.push({ key, before, after: clone(after) });
  }
  if (transaction.name !== undefined && transaction.name !== state.project.name) entry.name = { before: transaction.name, after: state.project.name };
  if (entry.tiles.length || entry.collections.length || entry.name) {
    if (entry.tiles.length) state.geography = projectHierarchy(state.project).fieldMaps;
    state.undo.push(entry);
    if (state.undo.length > 100) state.undo.shift();
    state.redo = [];
    updateDirty();
  }
  updateHistory(); renderInspector(); draw();
}
function history(redo = false) {
  if (state.busy || !state.project) return;
  finishGesture();
  const source = redo ? state.redo : state.undo, target = redo ? state.undo : state.redo;
  const entry = source.pop();
  if (!entry) return;
  const side = redo ? 'after' : 'before';
  for (const item of entry.tiles) state.project.tiles[item.index] = clone(item[side]);
  for (const item of entry.collections) state.project[item.key] = clone(item[side]);
  if (entry.name) state.project.name = entry.name[side];
  if (entry.tiles.length) state.geography = projectHierarchy(state.project).fieldMaps;
  target.push(entry);
  $('project-name').value = state.project.name;
  updateHistory(); updateDirty(); renderInspector(); draw();
}
$('undo').addEventListener('click', () => history());
$('redo').addEventListener('click', () => history(true));
$('project-name').addEventListener('input', event => {
  if (state.busy || !state.project) return;
  begin();
  if (state.transaction.name === undefined) state.transaction.name = state.project.name;
  state.project.name = event.target.value; updateDirty();
});
$('project-name').addEventListener('change', commit);

function addOption(select, value, text = label(value)) {
  const option = document.createElement('option');
  option.value = value; option.textContent = text; select.append(option);
}
function updatePalette() {
  const key = catalogKey(state.tool), geographic = Object.hasOwn(geographyFields, key);
  const values = geographic ? [...new Set([...(state.catalog?.[key] || []),
    ...(state.project?.tiles.map(tile => tile[key]).filter(Boolean) || []), state.values[key]].filter(Boolean))].sort()
    : state.catalog?.[key] || [];
  const filter = $('search').value.toLowerCase(), palette = $('palette');
  palette.replaceChildren();
  const visible = values.filter(value => `${value} ${label(value)}`.toLowerCase().includes(filter));
  for (const value of visible) addOption(palette, value, geographic ? value : label(value));
  if (!values.includes(state.values[key])) state.values[key] = geographic ? '' : values[0] || '';
  if (visible.includes(state.values[key])) palette.value = state.values[key];
  else palette.selectedIndex = -1;
  $('palette-count').textContent = `${visible.length} / ${values.length} values${state.values[key] ? ` · ${geographic ? state.values[key] : label(state.values[key])}` : ''}`;
  if (geographic) $('place-name').value = state.values[key] || '';
}
function updateTool() {
  finishGesture();
  state.tool = $('tool').value;
  const tileTool = fields.includes(state.tool);
  const geographic = Object.hasOwn(geographyFields, state.tool);
  $('palette-area').hidden = !geographic && !['terrain', 'biome', 'feature', 'resource', 'effects', 'continent', 'wonder', 'start'].includes(state.tool);
  $('place-name-label').hidden = !geographic;
  if (geographic) { state.geographyLayer = state.tool; $('geography-layer').value = state.tool; }
  $('radius-label').hidden = !tileTool;
  $('elevation-label').hidden = state.tool !== 'elevation';
  $('direction-options').hidden = !['river', 'wonder'].includes(state.tool);
  $('navigable-label').hidden = state.tool !== 'river';
  $('alternate-label').hidden = state.tool !== 'start';
  const direction = $('direction'), previous = direction.value;
  direction.replaceChildren();
  if (state.tool === 'wonder') addOption(direction, '-1', 'Automatic (−1)');
  directions.forEach((value, index) => addOption(direction, state.tool === 'wonder' ? String(index) : value));
  if ([...direction.options].some(option => option.value === previous)) direction.value = previous;
  for (const button of document.querySelectorAll('[data-mode]')) button.disabled = button.dataset.mode === 'restore' && !tileTool;
  if (!tileTool && state.mode === 'restore') setMode('paint');
  const hints = {
    terrain: 'Legacy terrain IDs. Erase uses the loaded terrain as an explicit override.',
    biome: 'Native biome IDs. Erase uses the loaded biome as an explicit override.',
    feature: 'Paint a feature; Erase explicitly removes it.',
    resource: 'Paint a resource; Erase explicitly removes it.',
    effects: 'Paint adds an effect; Erase explicitly clears all effects.',
    continent: 'Paint a continent; Erase explicitly clears it.',
    elevation: 'Set elevation, or Erase to null. Cliffs follow elevation in game.',
    river: 'Paint an outgoing edge to the selected neighbor. Erase removes rivers originating here.',
    wonder: 'Paint/upsert a wonder at this origin. Erase removes wonders originating here.',
    start: 'Move/upsert the chosen civilization + alternate slot. Erase removes starts at the clicked origin.',
    inspect: 'Click a tile to inspect or edit its fields. Right click always inspects.',
    pan: 'Drag to pan. Wheel zooms at the cursor.',
  };
  $('tool-help').textContent = geographic
    ? `${geographyFields[state.tool]}: choose or type a name, then paint its exact tiles. Hierarchy: Continent > Subcontinent > Region > Subregion. Known names bring their XML ancestors with them; changing a parent resets its descendants. Restore recovers the loaded hierarchy.`
    : hints[state.tool];
  canvas.dataset.pan = String(state.tool === 'pan' || state.space);
  updatePalette(); draw();
}
function setMode(mode) {
  finishGesture();
  state.mode = mode;
  document.querySelectorAll('[data-mode]').forEach(button => button.setAttribute('aria-pressed', String(button.dataset.mode === mode)));
}
$('tool').addEventListener('change', updateTool);
$('search').addEventListener('input', updatePalette);
$('palette').addEventListener('change', () => {
  state.values[catalogKey(state.tool)] = $('palette').value; updatePalette();
});
$('place-name').addEventListener('input', () => {
  state.values[state.tool] = $('place-name').value.trim();
  $('palette').selectedIndex = -1;
});
$('place-name').addEventListener('change', updatePalette);
for (const [field, caption] of Object.entries(geographyFields)) addOption($('geography-layer'), field, caption);
$('geography-layer').value = state.geographyLayer;
$('geography-layer').addEventListener('change', () => { state.geographyLayer = $('geography-layer').value; draw(); });
document.querySelectorAll('[data-mode]').forEach(button => button.addEventListener('click', () => setMode(button.dataset.mode)));
$('radius').addEventListener('input', () => { $('radius-value').value = $('radius').value; draw(); });
document.querySelectorAll('[data-layer]').forEach(input => {
  state.layers[input.dataset.layer] = input.checked;
  input.addEventListener('change', () => { state.layers[input.dataset.layer] = input.checked; draw(); });
});

const wrapX = x => ((x % state.project.width) + state.project.width) % state.project.width;
function neighbor(x, y, direction) {
  const odd = y & 1;
  const offsets = [[odd, 1], [1, 0], [odd, -1], [odd - 1, -1], [-1, 0], [odd - 1, 1]];
  const offset = offsets[direction];
  const ny = y + offset[1];
  return ny >= 0 && ny < state.project.height ? { x: wrapX(x + offset[0]), y: ny } : null;
}
function center(x, y) {
  return { x: SQRT3 * (x + (y & 1) / 2), y: (state.project.height - 1 - y) * 1.5 };
}
function screenPoint(event) {
  const rect = canvas.getBoundingClientRect();
  return { x: event.clientX - rect.left, y: event.clientY - rect.top };
}
function worldPoint(point) {
  return { x: (point.x - state.camera.x) / state.camera.scale, y: (point.y - state.camera.y) / state.camera.scale };
}
function hit(point) {
  if (!state.project) return null;
  const world = worldPoint(point);
  const approximateY = state.project.height - 1 - Math.round(world.y / 1.5);
  let best = null, distance = Infinity;
  for (let y = approximateY - 1; y <= approximateY + 1; y++) {
    if (y < 0 || y >= state.project.height) continue;
    const approximateX = Math.round(world.x / SQRT3 - (y & 1) / 2);
    for (let x = approximateX - 1; x <= approximateX + 1; x++) {
      if (x < 0 || x >= state.project.width) continue;
      const c = center(x, y), dx = Math.abs(world.x - c.x), dy = Math.abs(world.y - c.y);
      if (dx <= SQRT3 / 2 && dy <= 1 && dx / SQRT3 + dy <= 1) {
        const d = dx * dx + dy * dy;
        if (d < distance) { distance = d; best = { x, y }; }
      }
    }
  }
  return best;
}
function brushTiles(origin) {
  const radius = Number($('radius').value), result = [origin];
  const seen = new Set([`${origin.x},${origin.y}`]);
  let frontier = [origin];
  for (let step = 0; step < radius; step++) {
    const next = [];
    for (const tile of frontier) for (let direction = 0; direction < 6; direction++) {
      const n = neighbor(tile.x, tile.y, direction);
      if (n && !seen.has(`${n.x},${n.y}`)) { seen.add(`${n.x},${n.y}`); result.push(n); next.push(n); }
    }
    frontier = next;
  }
  return result;
}
function writeField(index, field, value, restore = false) {
  touch(index);
  const tile = state.project.tiles[index], base = state.baseline.tiles[index];
  if (hierarchyFields.includes(field)) {
    if (restore) {
      for (const key of hierarchyFields) {
        tile[key] = clone(base[key]);
        tile.authored = tile.authored.filter(item => item !== key);
        if (base.authored.includes(key)) tile.authored.push(key);
      }
      return;
    }
    prepareHierarchyPaint(tile, field, value);
  }
  tile[field] = clone(restore ? base[field] : value);
  if (restore) {
    if (base.authored.includes(field)) {
      if (!tile.authored.includes(field)) tile.authored.push(field);
    } else tile.authored = tile.authored.filter(item => item !== field);
  } else if (!tile.authored.includes(field)) tile.authored.push(field);
}
function applyAt(origin) {
  if (!origin || state.busy || !state.project || ['inspect', 'pan'].includes(state.tool)) return;
  if (fields.includes(state.tool)) {
    const field = state.tool, mode = state.mode;
    const tiles = brushTiles(origin);
    let value = state.values[catalogKey(field)];
    if (field === 'elevation') {
      value = $('elevation').value.trim() === '' ? NaN : Number($('elevation').value);
      if (mode === 'paint' && !Number.isFinite(value)) { message('Enter a finite elevation before painting.', 'error'); return; }
    } else if (mode === 'paint' && !value) { message('No palette value is selected for this tool.', 'error'); return; }
    if (mode === 'paint' && Object.hasOwn(geographyFields, field)) {
      try { validateGeographyPlacement(state.project, field, tiles.map(({ x, y }) => y * state.project.width + x), value); }
      catch (error) { message(error.message, 'error'); return; }
    }
    for (const { x, y } of tiles) {
      const index = y * state.project.width + x, tile = state.project.tiles[index];
      let next = value;
      if (mode === 'erase') next = ['terrain', 'biome'].includes(field) ? state.baseline.tiles[index][field] : field === 'effects' ? [] : null;
      else if (field === 'effects') next = [...new Set([...tile.effects, value])];
      writeField(index, field, next, mode === 'restore');
    }
  } else {
    const { x, y } = origin, erase = state.mode === 'erase';
    const key = { river: 'rivers', wonder: 'wonders', start: 'starts' }[state.tool];
    if (!key) return;
    if (erase) {
      collection(key);
      state.project[key] = state.project[key].filter(item => item.x !== x || item.y !== y);
    } else if (key === 'rivers') {
      const direction = $('direction').value, endpoint = neighbor(x, y, directions.indexOf(direction));
      if (!endpoint) { message('No neighboring tile beyond the north/south map boundary.', 'error'); return; }
      collection(key);
      const river = state.project.rivers.find(item => item.x === x && item.y === y && item.direction === direction);
      const update = { x, y, toX: endpoint.x, toY: endpoint.y, direction, navigable: $('navigable').checked };
      if (river) Object.assign(river, update); else state.project.rivers.push(update);
    } else if (key === 'wonders') {
      const feature = state.values.wonder;
      if (!feature) { message('Choose a natural wonder first.', 'error'); return; }
      collection(key);
      const wonder = state.project.wonders.find(item => item.x === x && item.y === y);
      const update = { feature, x, y, direction: Number($('direction').value) };
      if (wonder) Object.assign(wonder, update); else state.project.wonders.push(update);
    } else {
      const civilization = state.values.civilization, alternate = Number($('alternate').checked);
      if (!civilization) { message('Choose a civilization first.', 'error'); return; }
      collection(key);
      const existing = state.project.starts.find(item => item.civilization === civilization && item.alternate === alternate);
      state.project.starts = state.project.starts.filter(item => item.civilization !== civilization || item.alternate !== alternate);
      state.project.starts.push({ ...existing, civilization, x, y, alternate });
    }
  }
  draw();
}

function renderInspector() {
  const container = $('inspector-fields'), objects = $('tile-objects');
  const focusedId = container.contains(document.activeElement) ? document.activeElement.id : '';
  const controlScroll = focusedId ? document.activeElement.scrollTop : 0;
  container.replaceChildren(); objects.replaceChildren();
  container.disabled = state.busy || !state.selected;
  if (!state.selected || !state.project) { $('selection').textContent = 'Select a hex to inspect.'; return; }
  const { x, y } = state.selected, index = y * state.project.width + x;
  const tile = state.project.tiles[index];
  $('selection').textContent = `Hex (${x}, ${y}) · row-major index ${index} · ${tile.authored.length ? 'explicit overrides present' : 'native generated'}`;
  for (const field of fields) {
    const row = document.createElement('div'), caption = document.createElement('label');
    const authored = tile.authored.includes(field);
    row.className = `inspector-row${authored ? ' authored' : ''}`;
    caption.htmlFor = `inspect-${field}`;
    caption.append(document.createTextNode(label(field)));
    const origin = document.createElement('span');
    origin.className = 'origin'; origin.textContent = authored ? '● Authored' : '○ Automatic';
    caption.append(origin); row.append(caption);
    let control;
    if (Object.hasOwn(geographyFields, field)) {
      control = document.createElement('input'); control.maxLength = 120;
      control.value = tile[field] ?? '';
      control.placeholder = authored ? 'Cleared (authored)' : state.geography?.[field]?.[index] || 'Automatic / native-generated';
      const suggestions = document.createElement('datalist'); suggestions.id = `names-${field}`;
      const names = new Set([...(state.catalog?.[field] || []), ...state.project.tiles.map(item => item[field]).filter(Boolean)]);
      for (const name of names) addOption(suggestions, name, name);
      control.setAttribute('list', suggestions.id); row.append(suggestions);
    } else if (field === 'elevation') {
      control = document.createElement('input'); control.type = 'number'; control.step = 'any';
      control.placeholder = 'null / automatic'; control.value = tile[field] ?? '';
    } else {
      control = document.createElement('select');
      if (field === 'effects') { control.multiple = true; control.size = 3; }
      else if (nullable.includes(field)) addOption(control, '', 'None (null)');
      const current = field === 'effects' ? tile.effects : [tile[field]];
      const values = [...new Set([...(state.catalog?.[catalogKey(field)] || []), ...current.filter(value => value !== null)])];
      values.forEach(value => addOption(control, value));
      if (field === 'effects') for (const option of control.options) option.selected = tile.effects.includes(option.value);
      else control.value = tile[field] ?? '';
    }
    control.id = `inspect-${field}`;
    control.addEventListener('change', () => {
      if (state.busy) return;
      let value;
      if (field === 'elevation') {
        if (control.validity.badInput) { message('Elevation must be a finite number or empty.', 'error'); return; }
        value = control.value === '' ? null : Number(control.value);
        if (value !== null && !Number.isFinite(value)) { message('Elevation must be a finite number or empty.', 'error'); return; }
      } else if (Object.hasOwn(geographyFields, field)) {
        value = control.value.trim() || null;
        try { validateGeographyPlacement(state.project, field, [index], value); }
        catch (error) { message(error.message, 'error'); control.value = tile[field] ?? ''; return; }
      } else if (field === 'effects') value = [...control.selectedOptions].map(option => option.value);
      else value = control.value || null;
      writeField(index, field, value); commit();
    });
    row.append(control);
    const actions = document.createElement('div'); actions.className = 'row-actions';
    const restore = document.createElement('button'); restore.textContent = 'Restore loaded';
    restore.title = `Restore loaded ${field} value and original authorship`;
    restore.addEventListener('click', () => { if (!state.busy) { writeField(index, field, null, true); commit(); } });
    actions.append(restore);
    if (nullable.includes(field) || ['effects', 'elevation'].includes(field)) {
      const clear = document.createElement('button'); clear.textContent = 'Clear (authored)';
      clear.title = `Explicitly clear ${field} (remains authored)`;
      clear.addEventListener('click', () => { if (!state.busy) { writeField(index, field, field === 'effects' ? [] : null); commit(); } });
      actions.append(clear);
    }
    row.append(actions); container.append(row);
  }
  for (const key of ['rivers', 'wonders', 'starts']) {
    state.project[key].forEach((item, itemIndex) => {
      if (item.x !== x || item.y !== y) return;
      const row = document.createElement('div'); row.className = 'object-row';
      const text = key === 'rivers' ? `River → (${item.toX}, ${item.toY}) · ${label(item.direction)} · ${item.navigable ? 'navigable' : 'minor'}` :
        key === 'wonders' ? `Wonder: ${label(item.feature)} · direction ${item.direction}` :
          `Start: ${label(item.civilization)}${item.alternate ? ' · alternate' : ' · primary'}`;
      row.textContent = text;
      const remove = document.createElement('button'); remove.textContent = 'Remove'; remove.setAttribute('aria-label', `Remove ${text}`);
      iconButton(remove, 'clear'); remove.disabled = state.busy;
      remove.addEventListener('click', () => {
        if (state.busy) return;
        collection(key); state.project[key].splice(itemIndex, 1); commit();
      });
      row.append(remove); objects.append(row);
    });
  }
  if (focusedId && $(focusedId) && !container.disabled) {
    $(focusedId).focus({ preventScroll: true });
    $(focusedId).scrollTop = controlScroll;
  }
}
function selectTile(tile) {
  if (!tile) return;
  state.selected = tile;
  $('coordinate').textContent = `X ${tile.x} · Y ${tile.y} · ${label(state.project.tiles[tile.y * state.project.width + tile.x].terrain)}`;
  renderInspector(); draw();
}

function fit() {
  if (!state.project) return;
  const width = SQRT3 * (state.project.width + .5), height = 1.5 * (state.project.height - 1) + 2;
  state.camera.scale = Math.max(.25, Math.min(80, (viewportWidth - 36) / width, (viewportHeight - 36) / height));
  state.camera.x = (viewportWidth - width * state.camera.scale) / 2 + SQRT3 / 2 * state.camera.scale;
  state.camera.y = (viewportHeight - height * state.camera.scale) / 2 + state.camera.scale;
  draw();
}
function zoom(factor, point = { x: viewportWidth / 2, y: viewportHeight / 2 }) {
  if (state.busy || !state.project) return;
  const world = worldPoint(point), scale = Math.max(.25, Math.min(100, state.camera.scale * factor));
  state.camera.scale = scale;
  state.camera.x = point.x - world.x * scale; state.camera.y = point.y - world.y * scale;
  draw();
}
$('fit').addEventListener('click', fit);
$('zoom-in').addEventListener('click', () => zoom(1.25));
$('zoom-out').addEventListener('click', () => zoom(.8));
new ResizeObserver(() => {
  const rect = $('canvas-wrap').getBoundingClientRect();
  const previousWidth = viewportWidth, previousHeight = viewportHeight;
  viewportWidth = Math.max(1, rect.width - 2); viewportHeight = Math.max(1, rect.height - 2);
  state.camera.x += (viewportWidth - previousWidth) / 2;
  state.camera.y += (viewportHeight - previousHeight) / 2;
  draw();
}).observe($('canvas-wrap'));
canvas.addEventListener('contextmenu', event => event.preventDefault());
canvas.addEventListener('wheel', event => {
  event.preventDefault();
  zoom(Math.exp(-Math.max(-200, Math.min(200, event.deltaY)) * .002), screenPoint(event));
}, { passive: false });
canvas.addEventListener('pointerdown', event => {
  if (state.busy || !state.project || state.gesture || ![0, 1, 2].includes(event.button)) return;
  event.preventDefault(); canvas.focus();
  const point = screenPoint(event), pan = event.button !== 0 || state.tool === 'pan' || state.space;
  state.gesture = { pointerId: event.pointerId, button: event.button, pan, start: point, last: point, moved: false, visited: new Set() };
  canvas.setPointerCapture(event.pointerId);
  canvas.dataset.dragging = String(pan);
  if (!pan) {
    const tile = hit(point);
    selectTile(tile);
    if (tile) { state.gesture.visited.add(`${tile.x},${tile.y}`); applyAt(tile); }
  }
});
canvas.addEventListener('pointermove', event => {
  if (state.busy || !state.project) return;
  const point = screenPoint(event), gesture = state.gesture;
  const hover = hit(point);
  if (hover?.x !== state.hover?.x || hover?.y !== state.hover?.y) { state.hover = hover; draw(); }
  if (!gesture || event.pointerId !== gesture.pointerId) return;
  if (Math.hypot(point.x - gesture.start.x, point.y - gesture.start.y) > 3) gesture.moved = true;
  if (gesture.pan) {
    state.camera.x += point.x - gesture.last.x; state.camera.y += point.y - gesture.last.y; draw();
  } else {
    // Sample the pointer segment so fast strokes cannot skip intervening hexes.
    const steps = Math.max(1, Math.ceil(Math.hypot(point.x - gesture.last.x, point.y - gesture.last.y) / Math.max(1, state.camera.scale * .5)));
    for (let step = 1; step <= steps; step++) {
      const tile = hit({ x: gesture.last.x + (point.x - gesture.last.x) * step / steps, y: gesture.last.y + (point.y - gesture.last.y) * step / steps });
      if (tile && !gesture.visited.has(`${tile.x},${tile.y}`)) {
        gesture.visited.add(`${tile.x},${tile.y}`); applyAt(tile);
      }
    }
  }
  gesture.last = point;
});
function finishGesture(event) {
  const gesture = state.gesture;
  if (!gesture) {
    if (!event && state.transaction) commit();
    return;
  }
  if (event && event.pointerId !== gesture.pointerId) return;
  state.gesture = null; canvas.dataset.dragging = 'false';
  if (canvas.hasPointerCapture(gesture.pointerId)) canvas.releasePointerCapture(gesture.pointerId);
  if (event?.type === 'pointerup' && gesture.button === 2 && !gesture.moved) selectTile(hit(gesture.last));
  commit();
}
canvas.addEventListener('pointerup', finishGesture);
canvas.addEventListener('pointercancel', finishGesture);
canvas.addEventListener('lostpointercapture', finishGesture);
canvas.addEventListener('pointerleave', () => { if (!state.gesture) { state.hover = null; draw(); } });
window.addEventListener('blur', () => { finishGesture(); state.space = false; canvas.dataset.pan = String(state.tool === 'pan'); });
document.addEventListener('keydown', event => {
  if (event.target.closest('input,select,textarea,[contenteditable="true"]')) return;
  if (state.busy || !state.project) return;
  const key = event.key.toLowerCase(), command = event.ctrlKey || event.metaKey;
  if (command) {
    if (key === 'z' || key === 'y') { event.preventDefault(); history(key === 'y' || event.shiftKey); }
    else if (key === 's') { event.preventDefault(); saveProject(); }
    return;
  }
  if (event.altKey) return;
  if (key === ' ') { event.preventDefault(); state.space = true; canvas.dataset.pan = 'true'; }
  else if (['p', 'i', 'b'].includes(key)) {
    $('tool').value = { p: 'pan', i: 'inspect', b: 'terrain' }[key]; updateTool();
  } else if (key === 'e') setMode(state.mode === 'erase' ? 'paint' : 'erase');
  else if (key === 'f') fit();
  else if (key === '+' || key === '=') { event.preventDefault(); zoom(1.25); }
  else if (key === '-') { event.preventDefault(); zoom(.8); }
  else if (key === '[' || key === ']') {
    $('radius').value = Math.max(0, Math.min(8, Number($('radius').value) + (key === ']' ? 1 : -1)));
    $('radius-value').value = $('radius').value; draw();
  } else if (event.target === canvas && key.startsWith('arrow')) {
    event.preventDefault();
    const current = state.selected || { x: Math.floor(state.project.width / 2), y: Math.floor(state.project.height / 2) };
    const x = wrapX(current.x + (key === 'arrowright' ? 1 : key === 'arrowleft' ? -1 : 0));
    const y = Math.max(0, Math.min(state.project.height - 1, current.y + (key === 'arrowup' ? 1 : key === 'arrowdown' ? -1 : 0)));
    selectTile({ x, y }); revealSelection();
  } else if (event.target === canvas && key === 'enter') {
    event.preventDefault();
    if (state.selected) { applyAt(state.selected); commit(); }
  } else if (key === 'escape') finishGesture();
});
document.addEventListener('keyup', event => {
  if (event.code === 'Space') { state.space = false; canvas.dataset.pan = String(state.tool === 'pan'); }
});
function revealSelection() {
  const point = center(state.selected.x, state.selected.y), camera = state.camera;
  const x = point.x * camera.scale + camera.x, y = point.y * camera.scale + camera.y;
  if (x < 20 || x > viewportWidth - 20 || y < 20 || y > viewportHeight - 20) {
    camera.x = viewportWidth / 2 - point.x * camera.scale;
    camera.y = viewportHeight / 2 - point.y * camera.scale; draw();
  }
}

function hex(x, y, radius = 1) {
  ctx.beginPath();
  for (let index = 0; index < 6; index++) {
    const angle = (index * 60 - 90) * Math.PI / 180;
    const px = x + Math.cos(angle) * radius, py = y + Math.sin(angle) * radius;
    if (index) ctx.lineTo(px, py); else ctx.moveTo(px, py);
  }
  ctx.closePath();
}
function hash(text) {
  let value = 2166136261;
  for (const char of String(text)) value = Math.imul(value ^ char.charCodeAt(0), 16777619);
  return value >>> 0;
}
function terrainColor(tile) {
  const text = `${tile.terrain} ${tile.biome}`.toUpperCase();
  if (/OCEAN/.test(text)) return '#164564';
  if (/COAST/.test(text)) return '#267b92';
  if (/LAKE/.test(text)) return '#338ca4';
  if (/SNOW|ICE|POLAR/.test(text)) return '#c7dde1';
  if (/TUNDRA/.test(text)) return '#899890';
  if (/DESERT/.test(text)) return '#c6ad72';
  if (/TROPICAL|JUNGLE/.test(text)) return '#427854';
  if (/PLAINS|SAVANNA/.test(text)) return '#9b9e61';
  if (/WETLAND|MARSH/.test(text)) return '#527f70';
  return '#688c59';
}
function mountain(x, y, snow = false) {
  ctx.fillStyle = '#74776c'; ctx.strokeStyle = '#3e4d45'; ctx.lineWidth = .045;
  ctx.beginPath(); ctx.moveTo(x - .5, y + .36); ctx.lineTo(x - .05, y - .5); ctx.lineTo(x + .47, y + .36); ctx.closePath(); ctx.fill(); ctx.stroke();
  ctx.fillStyle = snow ? '#edf3e6' : '#b4b5a0';
  ctx.beginPath(); ctx.moveTo(x - .05, y - .5); ctx.lineTo(x + .17, y - .1); ctx.lineTo(x - .04, y - .19); ctx.lineTo(x - .22, y - .16); ctx.closePath(); ctx.fill();
}
function tree(x, y, jungle) {
  ctx.strokeStyle = '#594c32'; ctx.lineWidth = .055; ctx.beginPath(); ctx.moveTo(x, y + .24); ctx.lineTo(x, y - .25); ctx.stroke();
  ctx.fillStyle = jungle ? '#174a3b' : '#244f35';
  ctx.beginPath();
  if (jungle) ctx.arc(x, y - .12, .21, 0, Math.PI * 2);
  else { ctx.moveTo(x, y - .43); ctx.lineTo(x + .22, y + .06); ctx.lineTo(x - .22, y + .06); ctx.closePath(); }
  ctx.fill();
}
function star(x, y, radius = .43) {
  ctx.beginPath();
  for (let index = 0; index < 10; index++) {
    const angle = index * Math.PI / 5 - Math.PI / 2, r = index % 2 ? radius * .43 : radius;
    if (index) ctx.lineTo(x + Math.cos(angle) * r, y + Math.sin(angle) * r);
    else ctx.moveTo(x + Math.cos(angle) * r, y + Math.sin(angle) * r);
  }
  ctx.closePath(); ctx.fill(); ctx.stroke();
}
function tileSymbols(tile, x, y, detail, tileX, tileY) {
  const text = `${tile.terrain} ${tile.biome}`.toUpperCase(), feature = (tile.feature || '').toUpperCase();
  if (/MOUNTAIN/.test(text)) mountain(x, y, /SNOW|TUNDRA/.test(text));
  else if (/HILL/.test(text)) {
    ctx.strokeStyle = '#48543b'; ctx.lineWidth = .055;
    ctx.beginPath(); ctx.moveTo(x - .5, y + .2); ctx.quadraticCurveTo(x - .15, y - .42, x + .19, y + .2); ctx.moveTo(x, y + .29); ctx.quadraticCurveTo(x + .32, y - .29, x + .55, y + .2); ctx.stroke();
  } else if (/WATER|OCEAN|COAST|LAKE/.test(text) && detail) {
    ctx.strokeStyle = '#9bdfeb33'; ctx.lineWidth = .04;
    ctx.beginPath(); ctx.moveTo(x - .4, y + .14); ctx.quadraticCurveTo(x - .2, y + .03, x, y + .14); ctx.quadraticCurveTo(x + .2, y + .25, x + .4, y + .14); ctx.stroke();
  } else if (/SNOW|ICE/.test(text) && detail) {
    ctx.strokeStyle = '#f3fcff'; ctx.lineWidth = .04;
    for (let index = 0; index < 3; index++) { const a = index * Math.PI / 3; ctx.beginPath(); ctx.moveTo(x - Math.cos(a) * .28, y - Math.sin(a) * .28); ctx.lineTo(x + Math.cos(a) * .28, y + Math.sin(a) * .28); ctx.stroke(); }
  }
  if (state.layers.features && feature) {
    ctx.save(); ctx.globalAlpha = tile.authored.includes('feature') ? 1 : .65;
    if (/FOREST|JUNGLE|RAINFOREST|TAIGA/.test(feature)) { tree(x - .23, y + .02, /JUNGLE|RAIN/.test(feature)); tree(x + .19, y - .08, /JUNGLE|RAIN/.test(feature)); }
    else if (/REEF/.test(feature)) {
      ctx.strokeStyle = '#e6a49c'; ctx.lineWidth = .07; ctx.beginPath(); ctx.moveTo(x, y + .3); ctx.lineTo(x, y - .3); ctx.moveTo(x, y + .04); ctx.lineTo(x - .25, y - .18); ctx.moveTo(x, y - .08); ctx.lineTo(x + .25, y - .28); ctx.stroke();
    } else if (/MARSH|SWAMP|WET/.test(feature)) {
      ctx.strokeStyle = '#b6d790'; ctx.lineWidth = .045;
      for (let i = -1; i <= 1; i++) { ctx.beginPath(); ctx.moveTo(x + i * .24, y + .22); ctx.lineTo(x + i * .24, y - .22); ctx.lineTo(x + i * .24 + .12, y - .12); ctx.stroke(); }
    } else if (/VOLCANO/.test(feature)) { mountain(x, y); ctx.fillStyle = '#f18b44'; ctx.beginPath(); ctx.arc(x - .04, y - .36, .12, 0, Math.PI * 2); ctx.fill(); }
    else if (/ICE/.test(feature)) { ctx.fillStyle = '#deeff3'; hex(x, y, .36); ctx.fill(); }
    else { ctx.fillStyle = '#e9e0aa'; ctx.beginPath(); ctx.arc(x, y, .12, 0, Math.PI * 2); ctx.fill(); }
    ctx.restore();
  }
  if (state.layers.resources && tile.resource) {
    ctx.save(); ctx.globalAlpha = tile.authored.includes('resource') ? 1 : .6;
    ctx.fillStyle = '#f4d781'; ctx.strokeStyle = '#423320'; ctx.lineWidth = .06;
    ctx.beginPath(); ctx.moveTo(x + .4, y + .12); ctx.lineTo(x + .64, y + .38); ctx.lineTo(x + .4, y + .64); ctx.lineTo(x + .16, y + .38); ctx.closePath(); ctx.fill(); ctx.stroke();
    if (detail) { ctx.fillStyle = '#4c3b25'; ctx.font = 'bold .22px sans-serif'; ctx.textAlign = 'center'; ctx.fillText(label(tile.resource).slice(0, 1), x + .4, y + .46); }
    ctx.restore();
  }
  if (state.layers.effects && tile.effects.length) {
    ctx.strokeStyle = '#efb4ff'; ctx.lineWidth = .055; ctx.setLineDash([.1, .07]); hex(x, y, .7); ctx.stroke(); ctx.setLineDash([]);
  }
  // Elevation discontinuities are schematic cliffs, never independently authored cliff flags.
  if (detail && tile.elevation !== null) {
    const east = neighbor(tileX, tileY, 1);
    if (east) {
      const other = state.project.tiles[east.y * state.project.width + east.x].elevation;
      if (other !== null && Math.abs(tile.elevation - other) >= 2) {
        ctx.strokeStyle = '#4d3e2e'; ctx.lineWidth = .1; ctx.beginPath(); ctx.moveTo(x + SQRT3 / 2, y - .42); ctx.lineTo(x + SQRT3 / 2, y + .42); ctx.stroke();
      }
    }
  }
}
function draw() {
  if (!frame) frame = requestAnimationFrame(render);
}
function geographicName(tile, index, field) {
  if (tile.authored.includes(field)) return tile[field] || '';
  const water = /COAST|OCEAN|NAVIGABLE_RIVER/.test(tile.terrain);
  if (water && ['islandName', 'archipelagoName'].includes(field)) return '';
  return state.geography?.[field]?.[index] || '';
}
function render() {
  frame = 0;
  const dpr = window.devicePixelRatio || 1;
  const width = Math.round(viewportWidth * dpr), height = Math.round(viewportHeight * dpr);
  if (canvas.width !== width || canvas.height !== height) { canvas.width = width; canvas.height = height; }
  ctx.setTransform(dpr, 0, 0, dpr, 0, 0); ctx.clearRect(0, 0, viewportWidth, viewportHeight);
  ctx.fillStyle = '#080f1c'; ctx.fillRect(0, 0, viewportWidth, viewportHeight);
  if (!state.project) return;
  const camera = state.camera, scale = camera.scale;
  $('zoom-level').textContent = `${Math.round(scale / 16 * 100)}%`;
  ctx.translate(camera.x, camera.y); ctx.scale(scale, scale);
  const left = -camera.x / scale - 2, right = (viewportWidth - camera.x) / scale + 2;
  const top = -camera.y / scale - 2, bottom = (viewportHeight - camera.y) / scale + 2;
  const minY = Math.max(0, state.project.height - 1 - Math.ceil(bottom / 1.5));
  const maxY = Math.min(state.project.height - 1, state.project.height - 1 - Math.floor(top / 1.5));
  const visible = point => point.x >= left && point.x <= right && point.y >= top && point.y <= bottom;
  const geographicLabels = new Map(), geographicField = state.geographyLayer;
  for (let y = minY; y <= maxY; y++) {
    const minX = Math.max(0, Math.floor(left / SQRT3 - (y & 1) / 2));
    const maxX = Math.min(state.project.width - 1, Math.ceil(right / SQRT3 - (y & 1) / 2));
    for (let x = minX; x <= maxX; x++) {
      const tile = state.project.tiles[y * state.project.width + x], point = center(x, y);
      ctx.fillStyle = terrainColor(tile); hex(point.x, point.y); ctx.fill();
      if (state.layers.continents && tile.continent) {
        ctx.fillStyle = `hsla(${hash(tile.continent) % 360},75%,60%,.24)`; ctx.fill();
      }
      if (state.layers.geography) {
        const name = geographicName(tile, y * state.project.width + x, geographicField);
        if (name) {
          ctx.fillStyle = `hsla(${hash(name) % 360},75%,65%,.38)`; ctx.fill();
          if (!geographicLabels.has(name)) geographicLabels.set(name, []);
          geographicLabels.get(name).push(point);
          ctx.strokeStyle = `hsl(${hash(name) % 360},85%,78%)`; ctx.lineWidth = 1.6 / scale;
          for (let direction = 0; direction < 6; direction++) {
            const n = neighbor(x, y, direction), index = n && n.y * state.project.width + n.x;
            if (n && geographicName(state.project.tiles[index], index, geographicField) === name) continue;
            const a = (direction * 60 - 90) * Math.PI / 180, b = a + Math.PI / 3;
            ctx.beginPath(); ctx.moveTo(point.x + Math.cos(a), point.y + Math.sin(a));
            ctx.lineTo(point.x + Math.cos(b), point.y + Math.sin(b)); ctx.stroke();
          }
        }
      }
      if (state.layers.grid && scale >= 3) { ctx.strokeStyle = '#0b152744'; ctx.lineWidth = 1 / scale; ctx.stroke(); }
      if (scale >= 2.5) tileSymbols(tile, point.x, point.y, scale >= 10, x, y);
      if (tile.authored.length && scale >= 6) {
        ctx.strokeStyle = '#ffe4a988'; ctx.lineWidth = 1 / scale; ctx.setLineDash([.12, .1]); hex(point.x, point.y, .9); ctx.stroke(); ctx.setLineDash([]);
      }
    }
  }
  if (state.layers.rivers) {
    for (const river of state.project.rivers) {
      const a = center(river.x, river.y), actualB = center(river.toX, river.toY);
      let dx = actualB.x - a.x;
      const circumference = SQRT3 * state.project.width;
      if (dx > circumference / 2) dx -= circumference;
      else if (dx < -circumference / 2) dx += circumference;
      for (const shift of [0, -circumference, circumference]) {
        const p = { x: a.x + shift, y: a.y }, q = { x: a.x + dx + shift, y: actualB.y };
        if (Math.max(p.x, q.x) < left || Math.min(p.x, q.x) > right || Math.max(p.y, q.y) < top || Math.min(p.y, q.y) > bottom) continue;
        ctx.strokeStyle = '#123b5b'; ctx.lineWidth = river.navigable ? .24 : .13; ctx.lineCap = 'round';
        ctx.beginPath(); ctx.moveTo(p.x, p.y); ctx.lineTo(q.x, q.y); ctx.stroke();
        ctx.strokeStyle = river.navigable ? '#79dcf1' : '#4fb3dc'; ctx.lineWidth *= .5; ctx.stroke();
      }
    }
  }
  if (state.layers.wonders) for (const wonder of state.project.wonders) {
    const point = center(wonder.x, wonder.y);
    if (!visible(point)) continue;
    ctx.fillStyle = '#fff0af'; ctx.strokeStyle = '#655020'; ctx.lineWidth = .06; star(point.x, point.y);
    if (scale > 22) {
      ctx.font = 'bold .2px sans-serif'; ctx.textAlign = 'center'; ctx.fillStyle = '#fff0af';
      ctx.strokeStyle = '#172536'; ctx.lineWidth = .06; ctx.strokeText(label(wonder.feature), point.x, point.y + .69); ctx.fillText(label(wonder.feature), point.x, point.y + .69);
    }
  }
  if (state.layers.starts) for (const start of state.project.starts) {
    const point = center(start.x, start.y);
    if (!visible(point)) continue;
    ctx.strokeStyle = '#fff2cd'; ctx.fillStyle = `hsl(${hash(start.civilization) % 360},55%,45%)`; ctx.lineWidth = .06;
    ctx.beginPath(); ctx.arc(point.x, point.y, .36, 0, Math.PI * 2); ctx.fill(); ctx.stroke();
    ctx.fillStyle = '#fff'; ctx.font = 'bold .3px sans-serif'; ctx.textAlign = 'center';
    ctx.fillText(start.alternate ? 'A' : 'S', point.x, point.y + .11);
    if (scale > 22) { ctx.font = 'bold .19px sans-serif'; ctx.strokeStyle = '#172536'; ctx.strokeText(label(start.civilization), point.x, point.y - .5); ctx.fillText(label(start.civilization), point.x, point.y - .5); }
  }
  $('geography-key').textContent = state.layers.geography
    ? `${geographyFields[geographicField]} overlay: ${geographicLabels.size} visible names. Colors mark exact shared tile memberships. Default hierarchy and footprints are editable in data/geography-hierarchy.xml.` : '';
  if (state.layers.geography && scale >= 3) {
    ctx.font = `bold ${Math.max(.22, 11 / scale)}px Georgia,serif`; ctx.textAlign = 'center';
    ctx.strokeStyle = '#101722'; ctx.fillStyle = '#fff0bd'; ctx.lineWidth = 3 / scale;
    for (const [name, points] of geographicLabels) {
      const mean = points.reduce((sum, point) => ({ x: sum.x + point.x / points.length, y: sum.y + point.y / points.length }), { x: 0, y: 0 });
      const at = points.reduce((a, b) => Math.hypot(a.x - mean.x, a.y - mean.y) < Math.hypot(b.x - mean.x, b.y - mean.y) ? a : b);
      ctx.strokeText(name, at.x, at.y); ctx.fillText(name, at.x, at.y);
    }
  }
  if (state.hover && fields.includes(state.tool)) {
    ctx.fillStyle = '#ffe3a129'; ctx.strokeStyle = '#ffe3a16b'; ctx.lineWidth = 1 / scale;
    for (const tile of brushTiles(state.hover)) { const point = center(tile.x, tile.y); hex(point.x, point.y, .97); ctx.fill(); ctx.stroke(); }
  }
  if (state.selected) {
    const point = center(state.selected.x, state.selected.y);
    ctx.strokeStyle = '#fff2c6'; ctx.lineWidth = 2.5 / scale; hex(point.x, point.y, .94); ctx.stroke();
  }
}

updateTool();
loadProject();
