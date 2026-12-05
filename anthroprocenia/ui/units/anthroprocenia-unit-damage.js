import WorldAnchorTextManager from '/base-standard/ui/world-anchor-text/world-anchor-text-manager.js';

const damageStyle = document.createElement('style');
damageStyle.textContent = 'world-anchor-text[data-anchor-text-msg^="-"] .world-anchor-text { color: #ff625c; }';
document.head.appendChild(damageStyle);

export function damageLoss(oldDamage, newDamage, maxDamage) {
  if (![oldDamage, newDamage, maxDamage].every(Number.isFinite) || maxDamage <= 0) {
    throw new Error('Unit damage text: invalid native health values.');
  }
  return Math.max(0, Math.min(maxDamage, newDamage) - Math.max(0, oldDamage));
}

const known = new Map(), pending = new Map(), recent = [];
const anchors = new Set(), waiting = [];
let timer = null, generation = 0;
const keyFor = id => JSON.stringify(id);
function remember(unit) {
  if (!unit?.Health) return;
  const army = !unit.isOnMap ? Armies.get(unit.armyId) : null;
  const carrier = army ? Units.get(army.getCommanderId()) : null;
  const position = unit.isOnMap ? unit : carrier;
  if (position?.isOnMap) known.set(keyFor(unit.id), {
    location: { ...position.location }, maxDamage: unit.Health.maxDamage
  });
}
function rememberMovement(unit) {
  remember(unit);
  if (unit?.isCommanderUnit && unit.isOnMap) {
    for (const id of Armies.get(unit.armyId)?.getUnitIds() || []) remember(Units.get(id));
  }
}
function visible(location) {
  return GameContext.localObserverID >= 0 &&
    GameplayMap.getRevealedState(GameContext.localObserverID, location.x, location.y) >= 2;
}
function clear() {
  generation++;
  if (timer !== null) clearTimeout(timer);
  timer = null;
  known.clear(); pending.clear(); recent.length = 0; waiting.length = 0;
  for (const anchor of [...anchors]) anchor.remove();
}
function prime() {
  clear();
  for (const player of Players.getAlive()) {
    for (const id of player.Units.getUnitIds()) remember(Units.get(id));
  }
}
function pump() {
  timer = null;
  while (waiting.length && anchors.size < 24) {
    const message = waiting.shift();
    if (message.observer !== GameContext.localObserverID || !visible(message.location) ||
        document.body.classList.contains('anthroprocenia-map-open')) continue;
    const root = WorldAnchorTextManager.instance?.Root;
    if (!root) throw new Error('Unit damage text: native world-anchor container is unavailable.');
    const handle = WorldAnchors.RegisterFixedWorldAnchor(message.location, { x: 0, y: 0, z: 8 });
    if (!Number.isInteger(handle) || handle < 0) throw new Error('Unit damage text: native anchor registration failed.');
    const el = document.createElement('div'), text = document.createElement('div');
    el.classList.add('absolute', 'flex', 'justify-center', 'items-center', 'pointer-events-none');
    el.setAttribute('data-anchor-text-targetId', String(message.observer));
    el.setAttribute('data-bind-style-transform2d', `{{FixedWorldAnchors.offsetTransforms[${handle}].value}}`);
    el.setAttribute('data-bind-style-opacity', `{{FixedWorldAnchors.visibleValues[${handle}]}}`);
    text.classList.add('world-anchor-text', 'font-body', 'text-lg', 'text-shadow');
    text.style.color = '#ff625c';
    text.textContent = message.text;
    el.appendChild(text);
    const anchor = { remove() {
      if (!anchors.delete(anchor)) return;
      WorldAnchors.UnregisterFixedWorldAnchor(handle);
      el.remove();
    } };
    anchors.add(anchor); root.appendChild(el);
    setTimeout(() => { anchor.remove(); if (waiting.length && timer === null) timer = setTimeout(pump, 0); }, 7000);
  }
}
engine.on('GameStarted', prime);
engine.on('LoadComplete', prime);
engine.on('LocalPlayerChanged', prime);
engine.on('UnitAddedToMap', data => remember(Units.get(data.unit)));
engine.on('UnitMoved', data => rememberMovement(Units.get(data.unit)));
engine.on('UnitRemovedFromMap', data => {
  const key = keyFor(data.unit), born = generation;
  setTimeout(() => {
    if (born !== generation) return;
    const unit = Units.get(data.unit);
    if (unit && !unit.Health?.isDead) remember(unit);
    else known.delete(key);
  }, 7500);
});
engine.on('WorldTextMessage', data => {
  if (!data?.location || typeof data.text !== 'string' || !/^\s*-\d+(?:\s*HP)?\s*$/.test(data.text)) return;
  if ((data.targetID !== PlayerIds.NO_PLAYER && data.targetID !== GameContext.localObserverID) ||
      !visible(data.location)) return;
  recent.push({ ...data.location, remaining: parseInt(data.text.trim().slice(1), 10), time: Date.now() });
  while (recent.length && recent[0].time < Date.now() - 500) recent.shift();
});
engine.on('UnitDamageChanged', data => {
  const unit = Units.get(data.unit);
  remember(unit);
  const cached = known.get(keyFor(data.unit));
  if (!cached || !visible(cached.location)) return;
  const amount = damageLoss(data.oldDamage, data.newDamage, cached.maxDamage);
  if (!amount) return;
  const message = { text: `-${amount}`, amount, location: { ...cached.location },
    observer: GameContext.localObserverID, time: Date.now() };
  const key = `${keyFor(data.unit)}:${cached.location.x}:${cached.location.y}`, born = generation;
  const prior = pending.get(key);
  if (prior) {
    prior.amount += amount; prior.text = `-${prior.amount}`;
    return;
  }
  pending.set(key, message);
  setTimeout(() => {
    if (born !== generation) return;
    pending.delete(key);
    if (message.observer !== GameContext.localObserverID || !visible(message.location)) return;
    let remaining = message.amount;
    for (const row of recent) if (row.x === message.location.x && row.y === message.location.y &&
        row.time >= message.time - 50 && Date.now() - row.time < 500) {
      const represented = Math.min(row.remaining, remaining);
      row.remaining -= represented; remaining -= represented;
    }
    if (!remaining) return;
    message.text = `-${remaining}`;
    window.dispatchEvent(new CustomEvent('anthroprocenia-unit-damage', { detail: {
      text: message.text, location: message.location, visibility: 2, targetID: GameContext.localObserverID
    } }));
    if (!document.body.classList.contains('anthroprocenia-map-open')) {
      waiting.push(message); pump();
    }
  }, 150);
});
prime();
