import { eligibleSubjugationPartners, aiSubjugationDraw, aiRejectsTreaty, subjugationOnCooldown, recordSubjugationRejection } from './subjugation-state.js';
import { openSubjugationNegotiation } from './subjugation-peace.js';
import { INFLUENCE_GOLD_VALUE, peaceWorkingItems, readPeacePending, stagePeaceSubjugation, clearPeaceSubjugation, subjugationBalance, eligiblePeaceSubjugation } from './subjugation-peace-state.js';

const actors = new Set();
const aiKey = actor => Database.makeHash(`AnthroSubjugationAI_v1_${actor}`);
let offeringToHuman = false, processing = false, restored = false;

function readAiState(actor) {
  const raw = GameTutorial.getProperty(aiKey(actor));
  if (!raw) return null;
  const value = JSON.parse(raw);
  if (!value || !Number.isInteger(value.age) || !Number.isInteger(value.turn) ||
      typeof value.finished !== 'boolean' || !Array.isArray(value.tried) ||
      value.tried.some(id => !Number.isInteger(id)) ||
      value.offer && (!Number.isInteger(value.offer.subject) || !Array.isArray(value.offer.items)))
    throw new Error('Subjugation: invalid saved AI proposal state.');
  return value;
}
const saveAiState = (actor, state) => GameTutorial.setProperty(aiKey(actor), JSON.stringify(state));

function aiOffer(actor, subject) {
  const player = Players.get(actor);
  if (player?.isHuman !== false || subjugationOnCooldown(actor, subject) ||
      !eligibleSubjugationPartners(actor, subject) || !player.Diplomacy.hasMet(subject) ||
      player.Diplomacy.isAtWarWith(subject) && !player.Diplomacy.canMakePeaceWith(subject).Success) return null;
  const gold = player.Treasury.goldBalance, influence = player.DiplomacyTreasury.diplomacyBalance;
  if (!Number.isFinite(gold) || !Number.isFinite(influence))
    throw new Error('Subjugation: AI treasury balances are unavailable.');
  const { price } = subjugationBalance(actor, subject, []);
  const offeredGold = Math.min(Math.max(0, Math.floor(gold)), Math.ceil(price));
  const offeredInfluence = Math.ceil(Math.max(0, price - offeredGold) / INFLUENCE_GOLD_VALUE);
  if (offeredInfluence > Math.max(0, Math.floor(influence))) return null;
  const id = { direction: DiplomacyDealDirection.OUTGOING, player1: actor, player2: subject };
  if (peaceWorkingItems(id).length) return null;
  const items = [];
  for (const [type, amount] of [[DiplomacyDealItemTypes.GOLD, offeredGold], [DiplomacyDealItemTypes.INFLUENCE, offeredInfluence]]) {
    if (!amount) continue;
    const available = Game.DiplomacyDeals.getPossibleWorkingDealItems(id, actor, type)
      .find(item => item.from === actor && item.to === subject);
    if (!available) return null;
    const item = { ...available, amount };
    delete item.isValid;
    items.push(item);
  }
  return { id, items, gold: offeredGold, influence: offeredInfluence };
}

function enactAiOffer(actor, subject) {
  const offer = aiOffer(actor, subject);
  const balance = offer && subjugationBalance(actor, subject, offer.items);
  if (!offer || !eligiblePeaceSubjugation(actor, subject, offer.items) || balance.value < balance.price) {
    console.error(`Subjugation: proposed AI treaty ${actor}->${subject} is no longer affordable or eligible.`);
    return false;
  }
  try {
    if (Players.get(actor).Diplomacy.isAtWarWith(subject)) Game.DiplomacyDeals.addItemToWorkingDeal(offer.id, {
      type: DiplomacyDealItemTypes.AGREEMENTS, agreementType: DiplomacyDealItemAgreementTypes.MAKE_PEACE
    });
    for (const item of offer.items) Game.DiplomacyDeals.addItemToWorkingDeal(offer.id, item);
    stagePeaceSubjugation(offer.id, actor, subject, null, true, actor);
    Game.DiplomacyDeals.sendWorkingDeal(offer.id, DiplomacyDealProposalActions.ACCEPTED);
    return true;
  } catch (error) {
    clearPeaceSubjugation(actor);
    Game.DiplomacyDeals.clearWorkingDeal(offer.id);
    throw error;
  }
}

export function proposeAiSubjugations(actor) {
  if (Configuration.getGame().isNetworkMultiplayer || Players.get(actor)?.isHuman !== false ||
      !Players.get(actor).isTurnActive) return;
  const previous = readAiState(actor);
  if (!previous || previous.age !== Game.age || previous.turn !== Game.turn && !previous.offer)
    saveAiState(actor, { age: Game.age, turn: Game.turn, tried: [], finished: false });
  if (!readAiState(actor).finished) actors.add(actor);
  tickAiSubjugations();
}

function showHumanOffer(actor, subject, offer, state) {
  state.offer = { subject, items: offer.items };
  saveAiState(actor, state);
  offeringToHuman = true;
  openSubjugationNegotiation(actor, subject, { items: offer.items,
    onResolve(accepted) {
      offeringToHuman = false;
      delete state.offer;
      saveAiState(actor, state);
      if (!accepted) recordSubjugationRejection(actor, subject);
      tickAiSubjugations();
    } });
}

export function tickAiSubjugations() {
  if (processing || offeringToHuman || Configuration.getGame().isNetworkMultiplayer) return;
  if (!restored) {
    restored = true;
    for (const actor of Players.getAliveMajorIds()) {
      const state = readAiState(actor);
      if (Players.get(actor).isHuman === false && state?.age === Game.age && !state.finished) actors.add(actor);
    }
  }
  if (!actors.size || [GameContext.localPlayerID, ...Players.getAliveMajorIds()].some(actor => readPeacePending(actor))) return;
  processing = true;
  try {
    for (const actor of actors) {
      const state = readAiState(actor);
      if (!Players.get(actor)?.isAlive || Players.get(actor).isHuman !== false ||
          state.age !== Game.age) { actors.delete(actor); continue; }
      if (state.offer) {
        const { subject, items } = state.offer;
        if (aiOffer(actor, subject) && Players.get(subject)?.isHuman === true) {
          showHumanOffer(actor, subject, { items }, state);
          return;
        }
        delete state.offer;
        saveAiState(actor, state);
        console.error(`Subjugation: saved offer from ${actor} is no longer eligible.`);
      }
      if (state.turn !== Game.turn) { actors.delete(actor); continue; }
      const seed = Configuration.getGame().getValue('RandomSeed');
      if (!Number.isFinite(seed)) throw new Error('Subjugation: game seed is unavailable.');
      for (const subject of Players.getAliveMajorIds()) {
        if (state.tried.includes(subject)) continue;
        const offer = aiOffer(actor, subject);
        if (!offer) continue;
        state.tried.push(subject); saveAiState(actor, state);
        if (aiSubjugationDraw(seed, state.age, state.turn, actor, subject) >= 0.25) continue;
        if (Players.get(subject).isHuman) {
          showHumanOffer(actor, subject, offer, state);
        } else if (aiRejectsTreaty(actor, subject)) recordSubjugationRejection(actor, subject);
        else enactAiOffer(actor, subject);
        return;
      }
      state.finished = true; saveAiState(actor, state); actors.delete(actor);
    }
  } finally { processing = false; }
}

engine.on('GameCoreEventPlaybackComplete', tickAiSubjugations);
