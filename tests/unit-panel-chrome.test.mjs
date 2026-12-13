import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFile } from 'node:fs/promises';
import vm from 'node:vm';

const playback = await readFile(new URL('../anthroprocenia/ui/map/anthroprocenia-playback.js', import.meta.url), 'utf8');
function functionSource(name) {
  const start = playback.indexOf(`function ${name}(`);
  assert.ok(start >= 0, name);
  let depth = 0, end = playback.indexOf('{', start);
  for (; end < playback.length; end++) {
    if (playback[end] === '{') depth++;
    else if (playback[end] === '}' && --depth === 0) break;
  }
  return playback.slice(start, end + 1);
}
function element(tag = 'div') {
  const classes = new Set();
  return {
    tag, style: {}, attrs: {}, children: [], events: {}, innerHTML: '',
    classList: { add: (...names) => names.forEach(name => classes.add(name)),
      toggle(name, on) { if (on) classes.add(name); else classes.delete(name); },
      contains: name => classes.has(name) },
    set className(value) { classes.clear(); for (const name of value.split(/\s+/)) if (name) classes.add(name); },
    get className() { return [...classes].join(' '); },
    setAttribute(key, value) { this.attrs[key] = value; },
    getAttribute(key) { return this.attrs[key] === undefined ? null : this.attrs[key]; },
    appendChild(child) { this.children.push(child); return child; },
    addEventListener(name, handler) { (this.events[name] = this.events[name] || []).push(handler); },
    querySelector(selector) {
      const name = selector.slice(1);
      const find = node => node.classList?.contains?.(name) ? node
        : (node.children || []).reduce((found, child) => found || find(child), null);
      return (this.children || []).reduce((found, child) => found || find(child), null);
    },
  };
}

test('the red dismissal seal appears once on the unit panel and relieves every selected unit', () => {
  let deselected = 0;
  const actions = element('unit-actions');
  const ctx = vm.createContext({
    document: { createElement: element },
    ps: value => value,
    Locale: { compose: key => key === 'LOC_UNITCOMMAND_DESELECT_NAME' ? 'Deselect' : key },
    UI: { Player: { deselectAllUnits: () => { deselected++; } } },
    err: message => assert.fail(message),
  });
  vm.runInContext(functionSource('ensureUnitPanelDeselect'), ctx);
  ctx.ensureUnitPanelDeselect(null);
  ctx.ensureUnitPanelDeselect(actions);
  ctx.ensureUnitPanelDeselect(actions);
  const buttons = actions.children.filter(child => child.classList.contains('anthroprocenia-unit-deselect'));
  assert.equal(buttons.length, 1, 'repeat syncs never duplicate the button');
  const button = buttons[0];
  assert.equal(button.attrs.role, 'button');
  assert.equal(button.attrs.title, 'Deselect');
  assert.match(button.style.cssText, /pointer-events:auto/);
  assert.match(button.style.cssText, /#a62c22/, 'the seal is red');
  let stopped = 0;
  button.events.click[0]({ preventDefault() {}, stopPropagation() { stopped++; } });
  assert.equal(deselected, 1);
  assert.equal(stopped, 1, 'the click never leaks into the panel behind it');
});

test('cargo commanders lock empty slots past their combined military and civilian allowance', () => {
  const makeButton = filled => {
    const button = element('unit-button');
    const portrait = element();
    portrait.classList.add('army-panel__unit-portrait-image');
    if (filled) portrait.style.backgroundImage = 'url("live:/UNIT_GALLEY")';
    button.appendChild(portrait);
    return button;
  };
  // Creation order fills the top row (0-2) then the bottom row (3-5); one packed unit, five empties.
  const buttons = [makeButton(true), ...Array.from({ length: 5 }, () => makeButton(false))];
  const top = element(); top.className = 'army-panel__top-army-row'; top.children = buttons.slice(0, 3);
  const bottom = element(); bottom.className = 'army-panel__bottom-army-row'; bottom.children = buttons.slice(3);
  const panel = element('army-panel'); panel.appendChild(top); panel.appendChild(bottom);
  // The native panel locked everything past the MILITARY capacity before our pass.
  for (const button of buttons.slice(2)) button.classList.add('locked');
  const definition = { UnitType: 'UNIT_GALLEY', Domain: 'DOMAIN_SEA', CoreClass: 'CORE_CLASS_MILITARY' };
  const army = { combatUnitCapacity: 2 };
  const ctx = vm.createContext({
    document: { querySelector: selector => selector === 'army-panel' ? panel : null, createElement: element },
    Locale: { compose: (key, index) => `${key}:${index}` },
    UI: { Player: { getHeadSelectedUnit: () => 7 } },
    ComponentID: { isValid: () => true },
    Units: { get: () => ({ isCommanderUnit: true, type: 1, armyId: 3 }) },
    GameInfo: { Units: { lookup: () => definition } },
    Armies: { get: () => army },
    uiGlyph: (kind, slashed) => `<svg>${kind}:${slashed}</svg>`,
    Number,
  });
  vm.runInContext(functionSource('syncArmyPanelCargoSlots'), ctx);
  ctx.syncArmyPanelCargoSlots();
  assert.deepEqual(buttons.map(button => button.classList.contains('locked')),
    [false, false, false, false, true, true],
    'two military and two civilian spaces leave four usable slots; the rest carry the native lock');
  assert.match(top.style.cssText, /flex-direction:column/);
  assert.ok(buttons.every(button => button.querySelector('.anthro-transport-row-label')));
  assert.deepEqual(buttons.map(button => button.attrs['data-anthro-cargo-type']),
    ['occupied', 'military', 'civilian', 'civilian', 'locked', 'locked']);
  assert.notEqual(buttons[1].style.cssText, buttons[2].style.cssText, 'military and civilian vacancies have distinct highlight colors');
  assert.match(buttons[1].querySelector('.anthro-transport-row-label').textContent, /MILITARY_SPACE/);
  assert.match(buttons[2].querySelector('.anthro-transport-row-label').textContent, /CIVILIAN_SPACE/);
  assert.match(buttons[4].querySelector('.anthro-transport-row-type').innerHTML, /true/, 'unavailable spaces have a slashed insignia');
  assert.equal(buttons[0].querySelector('.army-panel__unit-portrait-image').style.backgroundImage, 'url("live:/UNIT_GALLEY")',
    'row layout preserves the native portrait');
  army.civilianUnitCapacity = 1;
  ctx.syncArmyPanelCargoSlots();
  assert.deepEqual(buttons.map(button => button.classList.contains('locked')),
    [false, false, false, true, true, true], 'a native civilian capacity reading is preferred when exposed');
  const civilianDefinition = { UnitType: 'UNIT_SETTLER', CoreClass: 'CORE_CLASS_CIVILIAN' };
  buttons[0].querySelector('.army-panel__unit-portrait-image').style.backgroundImage = 'url("live:/UNIT_SETTLER")';
  ctx.GameInfo.Units.lookup = type => type === 'UNIT_SETTLER' ? civilianDefinition : definition;
  ctx.syncArmyPanelCargoSlots();
  assert.deepEqual(buttons.map(button => button.attrs['data-anthro-cargo-type']),
    ['occupied', 'military', 'military', 'locked', 'locked', 'locked'],
    'a packed civilian exhausts the civilian allowance without using military berths');
  buttons[0].querySelector('.army-panel__unit-portrait-image').style.backgroundImage = 'url("live:/UNIT_GALLEY")';
  definition.Domain = 'DOMAIN_LAND';
  for (const button of buttons) button.classList.toggle('locked', false);
  buttons[5].classList.add('locked');
  ctx.syncArmyPanelCargoSlots();
  assert.deepEqual(buttons.map(button => button.classList.contains('locked')),
    [false, false, false, false, false, true], 'ordinary land commanders keep the native locking untouched');
  definition.UnitType = 'UNIT_ANTHRO_SUPPLY_LINE';
  delete army.civilianUnitCapacity;
  army.combatUnitCapacity = 1;
  ctx.syncArmyPanelCargoSlots();
  assert.deepEqual(buttons.map(button => button.classList.contains('locked')),
    [false, false, true, true, true, true], 'Supply Lines share the paired military/civilian allowance');
});
