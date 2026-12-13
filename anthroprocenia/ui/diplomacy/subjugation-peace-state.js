import { eligibleSubjugationPartners, recordPeaceSubjugation, announceSubjugationChange, overlordOf, releaseSubject } from './subjugation-state.js';
import { negotiationDebugEnabled } from './negotiation-debug.js';

const peacePendingKey = player => Database.makeHash(`AnthroSubjugationPeace_v1_${player}`);
const peaceEnabled = () => !Configuration.getGame().isNetworkMultiplayer &&
  typeof GameTutorial !== 'undefined' && typeof GameTutorial.getProperty === 'function' &&
  typeof GameTutorial.setProperty === 'function';
const peaceBetween = (event, a, b) => event.initialPlayer === a && event.targetPlayer === b ||
  event.initialPlayer === b && event.targetPlayer === a;

export function subjugationWar(lord, subject) {
  if (!peaceEnabled() || !Players.get(subject)?.Diplomacy.isAtWarWith(lord)) return null;
  const war = Game.Diplomacy.getPlayerEvents(lord).find(event =>
    event.actionTypeName === 'DIPLOMACY_ACTION_DECLARE_WAR' && peaceBetween(event, lord, subject));
  return Number.isInteger(war?.uniqueID) ? war.uniqueID : null;
}

export function peaceWorkingItems(id) {
  const deal = Game.DiplomacyDeals.getWorkingDeal(id);
  if (!deal) throw new Error('Subjugation: native working peace deal is unavailable.');
  return deal.itemIds.map(item => {
    const value = Game.DiplomacyDeals.getWorkingDealItem(id, item);
    if (!value) throw new Error('Subjugation: native peace deal item is unavailable.');
    return value;
  });
}

export function peaceTermFingerprint(items) {
  return JSON.stringify(items.map(item => {
    const peace = item.type === DiplomacyDealItemTypes.AGREEMENTS &&
      [DiplomacyDealItemAgreementTypes.MAKE_PEACE, DiplomacyDealItemAgreementTypes.OPEN_BORDERS].includes(item.subType);
    const city = item.type === DiplomacyDealItemTypes.CITIES;
    return [item.type, item.subType, peace ? null : item.from, peace ? null : item.to,
      city || peace ? null : item.amount ?? null, city ? item.cityId?.id ?? null : null];
  }).map(item => JSON.stringify(item)).sort());
}

export function eligiblePeaceSubjugation(lord, subject, items, independence = false) {
  if (!peaceEnabled() || !(independence ? overlordOf(subject) === lord : eligibleSubjugationPartners(lord, subject)) ||
      unaffordablePeaceCurrency(items) !== null) return false;
  const cities = id => Players.get(id).Cities.getCityIds().map(cityId => {
    const city = Cities.get(cityId);
    if (!city) throw new Error('Subjugation: native settlement is unavailable.');
    return city;
  });
  const ours = cities(lord), theirs = cities(subject);
  let lordCount = ours.length, subjectCount = theirs.length;
  for (const item of items) {
    if (item.type !== DiplomacyDealItemTypes.CITIES) continue;
    const city = Cities.get(item.cityId);
    if (!city) throw new Error('Subjugation: settlement in the peace deal is unavailable.');
    if (city.owner === item.to) continue;
    if (city.owner === lord) lordCount--;
    if (city.owner === subject) subjectCount--;
    if (item.to === lord) lordCount++;
    if (item.to === subject) subjectCount++;
  }
  return subjectCount > 0 && lordCount > 0;
}

export function subjugationCityValue(city) {
  if (!city || !Number.isFinite(city.population) || city.population < 0)
    throw new Error('Subjugation: native settlement population is unavailable.');
  return 100 * Math.max(1, city.population);
}

export const INFLUENCE_GOLD_VALUE = 3;
export function subjugationBalance(lord, subject, items, independence = false) {
  let value = 0;
  const price = Players.get(subject).Cities.getCityIds().reduce((sum, id) =>
    sum + subjugationCityValue(Cities.get(id)), 0) / 2;
  for (const item of items) {
    let worth;
    if (item.type === DiplomacyDealItemTypes.CITIES) worth = subjugationCityValue(Cities.get(item.cityId));
    else if (item.type === DiplomacyDealItemTypes.GOLD || item.type === DiplomacyDealItemTypes.INFLUENCE) {
      if (!Number.isFinite(item.amount) || item.amount < 0)
        throw new Error('Subjugation: invalid negotiated treasury amount.');
      worth = item.amount * (item.type === DiplomacyDealItemTypes.INFLUENCE ? INFLUENCE_GOLD_VALUE : 1);
    } else continue;
    if (item.from === lord && item.to === subject) value += worth;
    else if (item.from === subject && item.to === lord) value -= worth;
    else throw new Error('Subjugation: negotiated concession has unrelated participants.');
  }
  return { price, value: independence ? -value : value };
}

function peaceCurrencyBalance(player, type) {
  const owner = Players.get(player);
  const value = type === DiplomacyDealItemTypes.GOLD ?
    owner?.Treasury?.goldBalance : owner?.DiplomacyTreasury?.diplomacyBalance;
  if (!Number.isFinite(value)) throw new Error('Subjugation: negotiated treasury balance is unavailable.');
  return value;
}

export function unaffordablePeaceCurrency(items) {
  const amounts = new Map();
  for (const item of items) {
    if (item.type !== DiplomacyDealItemTypes.GOLD && item.type !== DiplomacyDealItemTypes.INFLUENCE) continue;
    if (!Number.isFinite(item.amount) || item.amount < 0)
      throw new Error('Subjugation: invalid negotiated treasury amount.');
    const key = `${item.from}:${item.type}`, amount = (amounts.get(key) ?? 0) + item.amount;
    amounts.set(key, amount);
    if (amount > peaceCurrencyBalance(item.from, item.type)) return item.type;
  }
  return null;
}

function peaceTransfers(items) {
  const currencies = new Map(), cities = [];
  for (const item of items) {
    if (item.type === DiplomacyDealItemTypes.CITIES) cities.push({ id: item.cityId.id, to: item.to });
    else if (item.type === DiplomacyDealItemTypes.GOLD || item.type === DiplomacyDealItemTypes.INFLUENCE) {
      for (const [player, delta] of [[item.from, -item.amount], [item.to, item.amount]]) {
        const key = `${player}:${item.type}`;
        if (!currencies.has(key)) currencies.set(key, {
          player, type: item.type, before: peaceCurrencyBalance(player, item.type), delta: 0
        });
        currencies.get(key).delta += delta;
      }
    }
  }
  return { currencies: [...currencies.values()].filter(value => value.delta !== 0), cities };
}

function peaceTransfersDelivered(transfers) {
  if (!transfers || !transfers.currencies.length && !transfers.cities.length) return false;
  return transfers.currencies.every(value =>
    Math.abs(peaceCurrencyBalance(value.player, value.type) - value.before - value.delta) < 0.0001) &&
    transfers.cities.every(value => Players.get(value.to).Cities.getCityIds().some(city => city.id === value.id));
}

export function addSubjectOpenBorders(id) {
  const agreement = DiplomacyDealItemAgreementTypes.OPEN_BORDERS;
  if (peaceWorkingItems(id).some(item => item.type === DiplomacyDealItemTypes.AGREEMENTS && item.subType === agreement)) return;
  const baseDuration = GameInfo.DiplomacyActions.lookup('DIPLOMACY_ACTION_OPEN_BORDERS')?.BaseDuration;
  const duration = Game.Diplomacy.modifyByGameSpeed(baseDuration);
  if (!Number.isFinite(duration) || duration <= 0) throw new Error('Subjugation: open-borders duration is unavailable.');
  Game.DiplomacyDeals.addItemToWorkingDeal(id, {
    type: DiplomacyDealItemTypes.AGREEMENTS, agreementType: agreement, duration
  });
  if (!peaceWorkingItems(id).some(item => item.type === DiplomacyDealItemTypes.AGREEMENTS &&
      item.subType === agreement && item.isValid !== false))
    throw new Error('Subjugation: native open-borders agreement could not be added.');
}

const borderChecks = new Map();
export function renewSubjectOpenBorders(lord, subject) {
  const pair = `${lord}:${subject}`, stamp = `${Game.age}:${Game.turn}`;
  if (borderChecks.get(pair) === stamp) return;
  borderChecks.set(pair, stamp);
  for (const id of Game.DiplomacyDeals.getDealIds(lord)) {
    const deal = Game.DiplomacyDeals.getDeal(id);
    if (!deal?.isEnacted || deal.isExpired || !peaceBetween({
      initialPlayer: deal.player1, targetPlayer: deal.player2
    }, lord, subject)) continue;
    if (deal.itemIds.some(item => {
      const value = Game.DiplomacyDeals.getDealItem(id, item);
      return value?.type === DiplomacyDealItemTypes.AGREEMENTS &&
        value.subType === DiplomacyDealItemAgreementTypes.OPEN_BORDERS;
    })) return;
  }
  const id = { direction: DiplomacyDealDirection.OUTGOING, player1: lord, player2: subject };
  if (peaceWorkingItems(id).length) {
    console.error(`Subjugation: open borders ${lord}->${subject} await completion of an existing negotiation.`);
    return;
  }
  addSubjectOpenBorders(id);
  Game.DiplomacyDeals.sendWorkingDeal(id, DiplomacyDealProposalActions.ACCEPTED);
}

export function readPeacePending(player) {
  const stored = GameTutorial.getProperty(peacePendingKey(player));
  if (!stored) return null;
  const pending = JSON.parse(stored);
  if (!pending || !Number.isInteger(pending.lord) || !Number.isInteger(pending.subject) ||
      !(pending.war === null || Number.isInteger(pending.war)) ||
      !(pending.session === null || Number.isInteger(pending.session)) ||
      !Array.isArray(pending.existingDeals) || typeof pending.terms !== 'string')
    throw new Error('Subjugation: invalid saved peace negotiation.');
  if (pending.age !== Game.age) { clearPeaceSubjugation(player); return null; }
  return pending;
}

export function clearPeaceSubjugation(player = GameContext.localPlayerID) {
  if (peaceEnabled()) GameTutorial.setProperty(peacePendingKey(player), '');
}

export function invalidatePeaceSubjugation(event) {
  if (!peaceEnabled()) return;
  for (const [subject, lord] of [[event.actingPlayer, event.reactingPlayer], [event.reactingPlayer, event.actingPlayer]]) {
    const stored = GameTutorial.getProperty(Database.makeHash(`AnthroSubjugation_v1_${subject}`));
    if (typeof stored === 'string' && stored.startsWith(`${Game.age}:${lord}:`))
      GameTutorial.setProperty(Database.makeHash(`AnthroSubjugation_v1_${subject}`), '');
  }
  for (const player of peacePendingPlayers()) {
    const pending = readPeacePending(player);
    if (pending && peaceBetween({ initialPlayer: event.actingPlayer, targetPlayer: event.reactingPlayer }, pending.lord, pending.subject))
      clearPeaceSubjugation(player);
  }
  announceSubjugationChange();
}

export function stagePeaceSubjugation(id, lord, subject, session, scripted = false, player = GameContext.localPlayerID, independence = false) {
  let items = peaceWorkingItems(id);
  const war = subjugationWar(lord, subject);
  if (!(session === null || Number.isInteger(session)) || !eligiblePeaceSubjugation(lord, subject, items, independence) ||
      war !== null && !items.some(item => item.type === DiplomacyDealItemTypes.AGREEMENTS &&
        item.subType === DiplomacyDealItemAgreementTypes.MAKE_PEACE))
    throw new Error('Subjugation: the selected peace term is no longer available.');
  const balance = subjugationBalance(lord, subject, items, independence);
  const other = lord === player ? subject : lord;
  const debug = player === GameContext.localPlayerID && Players.get(other)?.isHuman === false && negotiationDebugEnabled();
  if (scripted && !debug && balance.value < balance.price) throw new Error('Subjugation: offered concessions do not meet the treaty value.');
  // Border agreements are renewed after peace takes effect, not while the rulers are still at war.
  if (!independence && !Players.get(subject).Diplomacy.isAtWarWith(lord)) addSubjectOpenBorders(id);
  items = peaceWorkingItems(id);
  GameTutorial.setProperty(peacePendingKey(player), JSON.stringify({
    age: Game.age, lord, subject, war, session, accepted: scripted, independence,
    workingId: { ...id },
    transfers: peaceTransfers(items), enacted: false,
    existingDeals: Game.DiplomacyDeals.getDealIds(lord).filter(deal => Game.DiplomacyDeals.getDeal(deal)?.isEnacted),
    terms: peaceTermFingerprint(items)
  }));
  console.log(`Subjugation: submitted ${lord}->${subject}, session=${session}, value=${balance.value}/${balance.price}.`);
}

function enactSubjectStatus(pending) {
  if (pending.independence) releaseSubject(pending.lord, pending.subject);
  else recordPeaceSubjugation(pending.lord, pending.subject, pending.war);
}

export function peaceSubjugationEnacted(data) {
  if (!peaceEnabled()) return;
  for (const player of peacePendingPlayers()) observePeaceSubjugationEnacted(player, data);
}
function peacePendingPlayers() {
  return new Set([GameContext.localPlayerID, ...Players.getAliveMajorIds()]);
}
function observePeaceSubjugationEnacted(player, data) {
  const pending = readPeacePending(player);
  if (!pending || !data || !peaceBetween({ initialPlayer: data.player1, targetPlayer: data.player2 },
      pending.lord, pending.subject)) return;
  const id = pending.workingId ?? { direction: DiplomacyDealDirection.OUTGOING, player1: player,
    player2: pending.lord === player ? pending.subject : pending.lord };
  const working = Game.DiplomacyDeals.getWorkingDeal(id);
  if (working?.itemIds.length && peaceTermFingerprint(peaceWorkingItems(id)) !== pending.terms) {
    clearPeaceSubjugation(player);
    console.error('Subjugation: enacted treaty differs from the submitted terms; no subject treaty was applied.');
    return;
  }
  pending.enacted = true;
  GameTutorial.setProperty(peacePendingKey(player), JSON.stringify(pending));
  reconcilePeaceSubjugation(false, player);
}

export function peaceSubjugationResponse(data) {
  if (!peaceEnabled() || data.values?.RespondingToDealAction === DiplomacyDealProposalActions.INSPECT) return;
  const player = GameContext.localPlayerID, pending = readPeacePending(player);
  if (!pending || data.sessionId !== pending.session ||
      data.values?.FromPlayer !== (pending.lord === player ? pending.subject : pending.lord)) return;
  if (data.values.DealAction === DiplomacyDealProposalActions.ACCEPTED) {
    pending.accepted = true;
    GameTutorial.setProperty(peacePendingKey(player), JSON.stringify(pending));
    reconcilePeaceSubjugation();
  } else if ([DiplomacyDealProposalActions.REJECTED, DiplomacyDealProposalActions.ADJUSTED,
    DiplomacyDealProposalActions.PROPOSED].includes(data.values.DealAction)) clearPeaceSubjugation(player);
}

export function reconcileAllPeaceSubjugations(reportUndelivered = false) {
  if (!peaceEnabled()) return;
  for (const player of peacePendingPlayers()) reconcilePeaceSubjugation(reportUndelivered === true, player);
}

export function reconcilePeaceSubjugation(reportUndelivered = false, player = GameContext.localPlayerID) {
  if (!peaceEnabled()) return;
  const pending = readPeacePending(player);
  if (!pending) return;
  const war = subjugationWar(pending.lord, pending.subject);
  if (Players.get(pending.subject)?.Diplomacy.isAtWarWith(pending.lord)) {
    if (war !== null && war !== pending.war) clearPeaceSubjugation(player);
    return;
  }
  if (pending.enacted && peaceTransfersDelivered(pending.transfers)) {
    clearPeaceSubjugation(player);
    enactSubjectStatus(pending);
    console.log(`Subjugation: enacted ${pending.lord}->${pending.subject}; native concessions verified.`);
    return;
  }
  for (const id of Game.DiplomacyDeals.getDealIds(pending.lord)) {
    if (pending.existingDeals.includes(id)) continue;
    const deal = Game.DiplomacyDeals.getDeal(id);
    if (!deal?.isEnacted || !peaceBetween({ initialPlayer: deal.player1, targetPlayer: deal.player2 }, pending.lord, pending.subject)) continue;
    const items = deal.itemIds.map(itemId => {
      const item = Game.DiplomacyDeals.getDealItem(id, itemId);
      if (!item) throw new Error('Subjugation: enacted peace deal item is unavailable.');
      return item;
    });
    if (peaceTermFingerprint(items) !== pending.terms) {
      if (pending.enacted) continue;
      clearPeaceSubjugation(player);
      console.error('Subjugation: enacted peace differs from the accepted terms; no subject treaty was applied.');
      return;
    }
    clearPeaceSubjugation(player);
    enactSubjectStatus(pending);
    console.log(`Subjugation: enacted ${pending.lord}->${pending.subject} with deal ${id}.`);
    return;
  }
  if (reportUndelivered === true && pending.enacted && !pending.deliveryReported) {
    pending.deliveryReported = true;
    GameTutorial.setProperty(peacePendingKey(player), JSON.stringify(pending));
    console.error(`Subjugation: native enactment was observed for ${pending.lord}->${pending.subject}, ` +
      `but the negotiated concessions are not yet verified: ${JSON.stringify(pending.transfers)}.`);
  }
}
