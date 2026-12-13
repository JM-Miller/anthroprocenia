import { negotiationDebugEnabled } from './negotiation-debug.js';

export const SUBJUGATION = 'DIPLOMACY_ACTION_ANTHRO_SUBJUGATION';
const ALLIANCE = 'DIPLOMACY_ACTION_FORM_ALLIANCE';
const key = subject => Database.makeHash(`AnthroSubjugation_v1_${subject}`);
const between = (event, a, b) => event.initialPlayer === a && event.targetPlayer === b ||
  event.initialPlayer === b && event.targetPlayer === a;
export function announceSubjugationChange() {
  if (typeof window !== 'undefined') window.dispatchEvent(new CustomEvent('anthroprocenia-subjugation-changed'));
}
export function releaseSubject(lord, subject) {
  if (overlordOf(subject) !== lord) throw new Error('Subjugation: only the current overlord may release this subject.');
  GameTutorial.setProperty(key(subject), '');
  announceSubjugationChange();
}

export function subjectIdentitySnapshot(identity) {
  return new Map([...identity].map(([owner, value]) => {
    const copy = value.slice(), lord = overlordOf(owner);
    copy.length = 12;
    if (lord !== null) copy[12] = lord;
    return [owner, copy];
  }));
}

function allianceId(lord, subject) {
  if (!Players.get(subject)?.Diplomacy?.hasAllied(lord)) return null;
  const event = Game.Diplomacy.getPlayerEvents(subject).find(e => e.actionTypeName === ALLIANCE && between(e, lord, subject));
  return Number.isInteger(event?.uniqueID) ? event.uniqueID : null;
}

export function overlordOf(subject) {
  if (typeof GameTutorial === 'undefined' || typeof GameTutorial.getProperty !== 'function' ||
      Configuration.getGame().isNetworkMultiplayer) return null;
  const stored = GameTutorial.getProperty(key(subject));
  if (typeof stored !== 'string' || !stored) return null;
  const [age, lord, alliance, war] = stored.split(':');
  if (age === String(Game.age) && /^\d+$/.test(lord || '') && alliance === 'peace' && /^\d+$/.test(war || '')) {
    const a = Players.get(+lord), b = Players.get(subject);
    if (a?.isAlive && b?.isAlive && !b.Diplomacy.isAtWarWith(+lord)) return +lord;
    GameTutorial.setProperty(key(subject), '');
    return null;
  }
  if (age !== String(Game.age) || !/^\d+$/.test(lord || '') || !/^-?\d+$/.test(alliance || '')) return null;
  return allianceId(+lord, subject) === +alliance ? +lord : null;
}

export function eligibleSubjugationPartners(lord, subject) {
  if (Configuration.getGame().isNetworkMultiplayer || typeof GameTutorial === 'undefined' ||
      typeof GameTutorial.getProperty !== 'function' || typeof GameTutorial.setProperty !== 'function' || lord === subject) return false;
  const a = Players.get(lord), b = Players.get(subject);
  return !!(a?.isMajor && b?.isMajor && a.isAlive && b.isAlive &&
    a.Cities.getCityIds().length > 0 && b.Cities.getCityIds().length > 0 &&
    overlordOf(lord) === null && overlordOf(subject) === null &&
    !Players.getAliveMajorIds().some(id => overlordOf(id) === subject));
}

export function eligiblePartners(lord, subject) {
  return eligibleSubjugationPartners(lord, subject) && allianceId(lord, subject) !== null &&
    Players.get(lord).Cities.getCityIds().length > Players.get(subject).Cities.getCityIds().length;
}

export function recordPeaceSubjugation(lord, subject, war) {
  if (!(war === null || Number.isInteger(war) && war >= 0) || !eligibleSubjugationPartners(lord, subject) ||
      Players.get(subject).Diplomacy.isAtWarWith(lord)) {
    throw new Error('Subjugation: accepted peace has ineligible partners.');
  }
  GameTutorial.setProperty(key(subject), `${Game.age}:${lord}:peace:${war ?? 0}`);
  announceSubjugationChange();
}

export function recordResponse(event) {
  if (Configuration.getGame().isNetworkMultiplayer || event.response !== DiplomaticResponseTypes.DIPLOMACY_RESPONSE_ACCEPT) return;
  const data = Game.Diplomacy.getDiplomaticEventData(event.actionID);
  if (!data || data.actionTypeName !== SUBJUGATION || data.targetPlayer !== event.targetPlayer ||
      !eligiblePartners(data.initialPlayer, data.targetPlayer)) return;
  const { initialPlayer: lord, targetPlayer: subject } = data;
  // Tie consent to this particular alliance, not to two reusable player slots or an ordinary future alliance.
  GameTutorial.setProperty(key(subject), `${Game.age}:${lord}:${allianceId(lord, subject)}`);
  announceSubjugationChange();
}

export function canJoinWar(subject, enemy) {
  const lord = overlordOf(subject);
  return lord === null || (enemy !== lord && Players.get(lord)?.Diplomacy?.isAtWarWith(enemy) === true);
}

const rejectionKey = (from, to) => Database.makeHash(`AnthroSubjugationRejected_v1_${from}_${to}`);
export function recordSubjugationRejection(from, to) {
  GameTutorial.setProperty(rejectionKey(from, to), `${Game.age}:${Game.turn}`);
}
export function subjugationOnCooldown(from, to) {
  const saved = GameTutorial.getProperty(rejectionKey(from, to));
  if (!saved) return false;
  const [age, turn] = saved.split(':').map(Number);
  if (!Number.isInteger(age) || !Number.isInteger(turn)) throw new Error('Subjugation: invalid rejection cooldown.');
  return age === Game.age && Game.turn - turn < 50;
}
export function aiSubjugationDraw(seed, age, turn, lord, subject, purpose = 'proposal') {
  const hash = Database.makeHash(`AnthroAiDecision:${seed}:${age}:${turn}:${lord}:${subject}:${purpose}`);
  if (!Number.isInteger(hash)) throw new Error('Subjugation: deterministic proposal hash is unavailable.');
  return (hash >>> 0) / 4294967296;
}
export function treatyRejectionChance(proposer, responder) {
  const strength = player => Players.get(player).Units.getUnitIds().reduce((sum, id) => {
    const unit = Units.get(id);
    if (!unit) throw new Error('Subjugation: military unit is unavailable.');
    const combat = unit.Combat;
    if (!combat) return sum;
    const power = Math.max(combat.getMeleeStrength(false), combat.rangedStrength, combat.bombardStrength);
    if (!Number.isFinite(power)) throw new Error('Subjugation: military strength is unavailable.');
    return sum + Math.max(0, power);
  }, 0);
  const ours = strength(proposer), theirs = strength(responder);
  // Equal forces reject half the time; stronger defenders are less willing to concede.
  return ours + theirs === 0 ? 0.5 : Math.max(0.05, Math.min(0.95, theirs / (ours + theirs)));
}
export function aiRejectsTreaty(proposer, responder, purpose = 'submission') {
  if (proposer === GameContext.localPlayerID && Players.get(responder)?.isHuman === false && negotiationDebugEnabled()) return false;
  const seed = Configuration.getGame().getValue('RandomSeed');
  if (!Number.isFinite(seed)) throw new Error('Subjugation: game seed is unavailable.');
  return aiSubjugationDraw(seed, Game.age, Game.turn, proposer, responder, purpose) <
    treatyRejectionChance(proposer, responder);
}

export function grantSubjectTribute(lord) {
  if (Configuration.getGame().isNetworkMultiplayer || !Players.get(lord)?.isTurnActive) return;
  for (const subject of Players.getAliveMajorIds()) {
    if (overlordOf(subject) !== lord) continue;
    for (const name of ['GOLD', 'SCIENCE', 'CULTURE', 'DIPLOMACY', 'HAPPINESS', 'FOOD', 'PRODUCTION']) {
      const type = YieldTypes[`YIELD_${name}`];
      const receipt = Database.makeHash(`AnthroSubjectTribute_v1_${lord}_${subject}_${name}`);
      const stamp = `${Game.age}:${Game.turn}`;
      if (GameTutorial.getProperty(receipt) === stamp) continue;
      const income = Players.get(subject).Stats.getNetYield(type);
      if (!Number.isFinite(income)) throw new Error(`Subjugation: ${name} income is unavailable for ${subject}.`);
      if (income > 0) Players.grantYield(lord, type, income * 0.05);
      GameTutorial.setProperty(receipt, stamp);
    }
  }
}
