import { uiGlyph } from './anthroprocenia-ui.js';

export function disasterRecord(definition, key, plot, started, active) {
  if (!definition || !Number.isInteger(plot) || plot < 0) throw new Error('Invalid native disaster record.');
  return { key, plot, started, active, type: definition.RandomEventType,
    eventClass: definition.EventClass, name: definition.Name };
}
function stormIdKey(id) {
  if (id === null || id === undefined || id === false || id === -1 ||
      typeof id === 'object' && id.id < 0) return null;
  return JSON.stringify(id);
}

export function readStormDisasters(storms, definitions, turn, plotCount = 0) {
  const rows = [], byId = new Map();
  for (let index = 0; index < storms.numActiveStorms; index++) {
    const id = storms.getActiveStormIDByIndex(index);
    const key = stormIdKey(id);
    if (key === null) continue;
    const storm = storms.getStorm(id);
    if (!storm) throw new Error(`Missing active native storm ${id}.`);
    const row = disasterRecord(definitions.lookup(storm.type), `storm:${key}`,
      storm.currentPlot, Number.isInteger(storm.startTurn) ? storm.startTurn : turn, true);
    row.origin = storm.startPlot;
    row.plots = [];
    rows.push(row); byId.set(key, row);
  }
  if (rows.length) for (let plot = 0; plot < plotCount; plot++) {
    const row = byId.get(stormIdKey(storms.getActiveStormIDAtPlot(plot)));
    if (row) row.plots.push(plot);
  }
  return rows;
}

export function mergeDisasterRecords(previous, occurred, storms) {
  const rows = new Map();
  const representedByStorm = row => storms.some(storm => storm.type === row.type &&
    storm.started === row.started && (storm.origin === row.plot || storm.plot === row.plot));
  for (const row of previous || []) if (!row.active && !representedByStorm(row)) rows.set(row.key, row);
  for (const row of occurred) if (!representedByStorm(row)) rows.set(row.key, row);
  for (const row of storms) {
    const old = (previous || []).find(entry => entry.key === row.key);
    rows.set(row.key, old ? { ...row, started: old.started } : row);
  }
  return [...rows.values()];
}

export function acceptsWorldText(data, observer, autoplay, revealed) {
  return !!data && typeof data.text === 'string' && data.text.length > 0 &&
    (data.targetID === -1 || data.targetID === observer || autoplay) &&
    Number.isInteger(data.location?.x) && Number.isInteger(data.location?.y) &&
    Number.isFinite(data.visibility) && revealed >= data.visibility;
}

export class MapEventOverlay {
  constructor(document, zIndex = 100038) {
    this.document = document; this.zIndex = zIndex; this.markers = []; this.popups = [];
  }
  clear() {
    for (const slot of [...this.markers, ...this.popups]) slot.el.style.display = 'none';
    this.popups.forEach(slot => { slot.message = null; });
    if (this.footprint) this.footprint.style.display = 'none';
  }
  receive(data, plot, now) {
    if (this.popups.some(slot => slot.message?.text === data.text && slot.message.plot === plot && now - slot.message.born < 250)) return;
    let slot = this.popups.find(entry => !entry.message || now - entry.message.born >= 4200);
    if (!slot && this.popups.length >= 32) slot = this.popups.reduce((a, b) => a.message.born < b.message.born ? a : b);
    if (!slot) {
      const el = this.element('anthro-map-world-text');
      el.style.cssText += 'font:bold 18px sans-serif;color:#ffe4a0;text-shadow:0 2px 3px #000;white-space:nowrap;transform:translate(-50%,-100%);';
      slot = { el, message: null }; this.popups.push(slot);
    }
    const offset = this.popups.filter(entry => entry !== slot && entry.message?.plot === plot && now - entry.message.born < 4200).length;
    slot.message = { text: data.text, plot, born: now, offset };
    slot.el.style.color = /^\s*-\d/.test(data.text) ? '#ff625c' : '#ffe4a0';
    slot.el.setAttribute('data-l10n-id', data.text);
  }
  element(className) {
    const el = this.document.createElement('div');
    el.classList.add('anthro-map-render-layer', 'anthro-history-ui', className);
    el.style.cssText = `position:fixed;display:none;pointer-events:none;z-index:${this.zIndex};`;
    this.document.body.appendChild(el);
    return el;
  }
  sync({ active, live, now, disasters, project, visible, compose, iconUrl, pathForPlot, scale = 1 }) {
    if (!active) {
      this.clear(); return;
    }
    let used = 0;
    const paths = [], affected = new Set();
    if (pathForPlot) for (const row of disasters) for (const plot of row.plots?.length ? row.plots : [row.plot]) {
      if (affected.has(plot)) continue;
      affected.add(plot);
      if (visible(plot)) { const path = pathForPlot(plot); if (path) paths.push(path); }
    }
    if (paths.length && !this.footprint) {
      const svg = this.document.createElementNS('http://www.w3.org/2000/svg', 'svg');
      svg.classList.add('anthro-map-render-layer', 'anthro-history-ui');
      svg.style.cssText = `position:fixed;left:0;top:0;width:100%;height:100%;pointer-events:none;z-index:${this.zIndex - 1};`;
      this.footprintPath = this.document.createElementNS('http://www.w3.org/2000/svg', 'path');
      this.footprintPath.setAttribute('fill', '#d07946'); this.footprintPath.setAttribute('fill-opacity', '0.28');
      this.footprintPath.setAttribute('stroke', '#ffd48c'); this.footprintPath.setAttribute('stroke-width', '1.5');
      svg.appendChild(this.footprintPath); this.document.body.appendChild(svg); this.footprint = svg;
    }
    if (this.footprint) {
      const path = paths.join('');
      if (path !== this.footprintKey) { this.footprintPath.setAttribute('d', path); this.footprintKey = path; }
      this.footprint.style.display = path ? 'block' : 'none';
    }
    const occupied = new Set();
    for (const row of disasters) for (const plot of row.plots?.length ? row.plots : [row.plot]) {
      if (!visible(plot) || occupied.has(`${plot}|${row.eventClass}`)) continue;
      const point = project(plot);
      if (!point) continue;
      occupied.add(`${plot}|${row.eventClass}`);
      let slot = this.markers[used++];
      if (!slot) {
        const el = this.element('anthro-map-disaster'), icon = this.document.createElement('span');
        el.style.cssText += 'transform:translate(-50%,-50%);color:#ffe0a0;background:linear-gradient(180deg,#402c27,#151d2b);border:1px solid #c0a16a;border-radius:50%;box-shadow:inset 0 0 0 1px #65553c,0 2px 4px #000;padding:2px;align-items:center;';
        icon.style.cssText = 'display:block;background-size:contain;background-repeat:no-repeat;background-position:center;flex:0 0 auto;';
        el.appendChild(icon); slot = { el, icon };
        this.markers.push(slot);
      }
      const label = compose(row.name), url = iconUrl(row.eventClass);
      const key = `${label}|${row.active}|${url}|${scale}`;
      if (slot.key !== key) {
        slot.el.setAttribute('aria-label', label);
        slot.el.setAttribute('title', `${label}${row.active ? ' (active storm)' : ' (occurred this turn)'}`);
        slot.icon.style.width = slot.icon.style.height = `${24 * scale}px`;
        slot.icon.style.backgroundImage = url ? `url("${url}")` : '';
        slot.icon.innerHTML = url ? '' : uiGlyph('disaster', false, 24 * scale);
        slot.key = key;
      }
      slot.el.style.left = `${point.x}px`; slot.el.style.top = `${point.y}px`;
      slot.el.style.display = 'flex';
    }
    for (let index = used; index < this.markers.length; index++) this.markers[index].el.style.display = 'none';
    for (const slot of this.popups) {
      const message = slot.message, age = message ? now - message.born : 4200;
      if (!live || age >= 4200) slot.message = null;
      const point = slot.message && visible(message.plot) ? project(message.plot) : null;
      if (!point) { slot.el.style.display = 'none'; continue; }
      slot.el.style.left = `${point.x}px`;
      slot.el.style.top = `${point.y - (24 + message.offset * 24 + age / 140) * scale}px`;
      slot.el.style.fontSize = `${18 * scale}px`;
      slot.el.style.opacity = String(Math.min(1, (4200 - age) / 1400));
      slot.el.style.display = 'block';
    }
  }
}
