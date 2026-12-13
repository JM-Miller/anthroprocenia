import '/base-standard/ui/diplomacy-peace-deal/panel-diplomacy-peace-deal.js';
import '/core/ui/components/fxs-textbox.js';
import DiplomacyManager from '/base-standard/ui/diplomacy/diplomacy-manager.js';
import { Icon } from '/core/ui/utilities/utilities-image.js';
import { uiGlyph } from '../map/anthroprocenia-ui.js';
import { InterfaceMode } from '/core/ui/interface-modes/interface-modes.js';
import { DialogBoxManager } from '/core/ui/dialog-box/manager-dialog-box.js';
import { negotiationDebugEnabled } from './negotiation-debug.js';
import { overlordOf, aiRejectsTreaty, recordSubjugationRejection } from './subjugation-state.js';
import { subjugationWar, peaceWorkingItems, peaceTermFingerprint, eligiblePeaceSubjugation, subjugationBalance, unaffordablePeaceCurrency, stagePeaceSubjugation, clearPeaceSubjugation, invalidatePeaceSubjugation, peaceSubjugationResponse, peaceSubjugationEnacted, reconcilePeaceSubjugation, reconcileAllPeaceSubjugations } from './subjugation-peace-state.js';

let submissionDraft = null;
export function openSubjugationNegotiation(lord, subject, offer = null, independence = false) {
  if (Configuration.getGame().isNetworkMultiplayer) return;
  clearPeaceSubjugation();
  DiplomacyManager.closeCurrentDiplomacyDeal(true);
  const other = lord === GameContext.localPlayerID ? subject : lord;
  if (DiplomacyManager.selectedPlayerID !== other) DiplomacyManager.raiseDiplomacyHub(other);
  if (DiplomacyManager.selectedPlayerID !== other)
    throw new Error('Subjugation: diplomacy is still closing; the negotiation target could not be selected.');
  submissionDraft = { lord, subject, offer, independence };
  InterfaceMode.switchTo('INTERFACEMODE_PEACE_DEAL');
}
export function openIndependenceNegotiation(subject, lord) {
  if (overlordOf(subject) !== lord) throw new Error('Subjugation: independence requires the current overlord.');
  openSubjugationNegotiation(lord, subject, null, true);
}
const peacePrototype = Controls.getDefinition('panel-diplomacy-peace-deal').createInstance.prototype;
export function setNegotiatedCurrency(panel, id, from, type, amount) {
  const treasury = type === DiplomacyDealItemTypes.GOLD ?
    Players.get(from).Treasury.goldBalance : Players.get(from).DiplomacyTreasury.diplomacyBalance;
  if (!Number.isInteger(amount) || amount < 0 || amount > Math.floor(treasury))
    throw new Error('Subjugation: negotiated currency must be a whole amount within the treasury balance.');
  panel.inspectCurrentDeal(true);
  const previous = peaceWorkingItems(id).filter(item => item.from === from && item.type === type);
  const template = previous[0] ?? Game.DiplomacyDeals.getPossibleWorkingDealItems(id, from, type)[0];
  if (!template) throw new Error('Subjugation: this currency cannot be offered in the current negotiation.');
  try {
    for (const item of previous) Game.DiplomacyDeals.removeItemFromWorkingDeal(id, item.id);
    if (amount > 0) {
      const item = { ...template, amount };
      delete item.id; delete item.isValid;
      Game.DiplomacyDeals.addItemToWorkingDeal(id, item);
    }
    const delivered = peaceWorkingItems(id).filter(item => item.from === from && item.type === type);
    if (delivered.reduce((sum, item) => sum + item.amount, 0) !== amount)
      throw new Error('Subjugation: the treasury refused the requested exact amount.');
  } catch (error) {
    try {
      for (const item of peaceWorkingItems(id).filter(item => item.from === from && item.type === type))
        Game.DiplomacyDeals.removeItemFromWorkingDeal(id, item.id);
      for (const item of previous) Game.DiplomacyDeals.addItemToWorkingDeal(id, item);
      const restored = peaceWorkingItems(id).filter(item => item.from === from && item.type === type);
      if (peaceTermFingerprint(restored) !== peaceTermFingerprint(previous))
        throw new Error('Subjugation: native currency restoration did not retain the previous terms.');
    } catch (restoreError) {
      throw new Error(`Subjugation: currency editing failed (${error}); restoring previous terms also failed (${restoreError}).`);
    }
    throw error;
  }
  panel.dealHasBeenModified = true;
  panel.populatePeaceDeal();
}
const populateCurrency = peacePrototype.populateGoldInfluenceItems;
peacePrototype.populateGoldInfluenceItems = function (id, working, from, container) {
  const result = populateCurrency.call(this, id, working, from, container);
  if (Configuration.getGame().isNetworkMultiplayer || !container || this.anthroIncomingOffer) return result;
  for (const type of [DiplomacyDealItemTypes.GOLD, DiplomacyDealItemTypes.INFLUENCE]) {
    const possible = Game.DiplomacyDeals.getPossibleWorkingDealItems(id, from, type);
    const current = peaceWorkingItems(id).filter(item => item.from === from && item.type === type);
    const template = current[0] ?? possible[0];
    if (!template) continue;
    const amount = current.reduce((sum, item) => sum + item.amount, 0);
    const row = this.createGoldInfluenceDealItem({ ...template, amount },
      type === DiplomacyDealItemTypes.GOLD ? 'YIELD_GOLD' : 'YIELD_DIPLOMACY');
    const input = document.createElement('fxs-textbox');
    input.setAttribute('type', 'text');
    input.setAttribute('value', String(amount));
    input.setAttribute('max-length', '12');
    input.classList.add('font-body', 'text-secondary', 'bg-primary', 'border', 'border-secondary', 'm-2', 'p-2');
    input.style.width = '7rem';
    input.setAttribute('aria-label', Locale.compose('LOC_ANTHRO_TREATY_EXACT_AMOUNT'));
    for (const event of ['click', 'keydown', 'action-activate'])
      input.addEventListener(event, e => e.stopPropagation());
    let value = String(amount);
    input.addEventListener('text-changed', event => { value = event.detail.newStr; });
    const apply = () => {
      try {
        if (!/^\d+$/.test(value)) throw new Error('Negotiation: enter a whole treasury amount.');
        setNegotiatedCurrency(this, id, from, type, Number(value));
      }
      catch (error) {
        console.error(error);
        input.setAttribute('value', String(amount));
        DialogBoxManager.createDialog_Confirm({ title: 'LOC_ANTHRO_TREATY_EXACT_AMOUNT',
          body: 'LOC_ANTHRO_TREATY_AMOUNT_INVALID' });
      }
    };
    input.addEventListener('text-edit-stop', event => { if (event.detail.confirmed) apply(); });
    const applyButton = document.createElement('fxs-button');
    applyButton.setAttribute('caption', 'LOC_GENERIC_CONFIRM');
    applyButton.addEventListener('action-activate', event => { event.stopPropagation(); apply(); });
    row.appendChild(input);
    row.appendChild(applyButton);
    container.appendChild(row);
  }
  return result;
};
function consumeSubmissionDraft(panel) {
  if (!submissionDraft) return;
  panel.anthroDraftSubject = submissionDraft.subject;
  panel.anthroIndependence = submissionDraft.independence === true;
  panel.anthroIncomingOffer = submissionDraft.offer;
  panel.anthroPeaceSubject = submissionDraft.independence || submissionDraft.offer ? submissionDraft.subject : null;
  panel.anthroPeaceContext = null;
  panel.anthroSubmissionInitialized = false;
  panel.pendingDealAdditions = [];
  panel.pendingDealRemovals = [];
  panel.currentWorkingDealID = null;
  panel.warHeader = null;
  panel.dealHasBeenModified = false;
  panel.isWaitingForStatement = false;
  panel.dealSessionID = undefined;
  panel.isNewDeal = true;
  submissionDraft = null;
}
const attachPeace = peacePrototype.onAttach;
peacePrototype.onAttach = function (...args) {
  this.anthroPeaceSubject = null;
  this.anthroPeaceContext = null;
  this.anthroSubmissionInitialized = false;
  this.anthroDraftSubject = null;
  this.anthroIndependence = false;
  this.anthroIncomingOffer = null;
  return attachPeace.apply(this, args);
};
const inspectPeace = peacePrototype.inspectCurrentDeal;
peacePrototype.inspectCurrentDeal = function (isOtherPlayerHuman, ...args) {
  const scripted = this.anthroDraftSubject != null || this.anthroPeaceSubject != null;
  return inspectPeace.call(this, scripted || negotiationDebugEnabled() ? true : isOtherPlayerHuman, ...args);
};
const updatePeaceButtons = peacePrototype.updateButtonStates;
peacePrototype.updateButtonStates = function (...args) {
  if (this.anthroRequirementsDisabled) {
    this.proposeButton?.classList.remove('disabled');
    this.proposeButton?.removeAttribute('aria-disabled');
    this.anthroRequirementsDisabled = false;
  }
  const result = updatePeaceButtons.apply(this, args);
  if (!this.proposeButton) return result;
  const debug = negotiationDebugEnabled() && Players.get(DiplomacyManager.selectedPlayerID)?.isHuman === false;
  const nativeItems = this.currentWorkingDealID ? peaceWorkingItems(this.currentWorkingDealID) : [];
  if (debug && this.currentWorkingDealID && nativeItems.every(item => item.isValid !== false) &&
      unaffordablePeaceCurrency(nativeItems) === null) {
    this.proposeButton.classList.remove('disabled');
    this.proposeButton.removeAttribute('aria-disabled');
  }
  if (this.anthroPeaceSubject == null || !this.currentWorkingDealID) {
    if (this.anthroRequirementsTooltip) this.proposeButton.removeAttribute('data-tooltip-content');
    this.anthroRequirementsTooltip = false;
    if (this.anthroIncomingOffer && this.anthroPeaceSubject == null) {
      this.proposeButton.classList.add('disabled');
      this.proposeButton.setAttribute('aria-disabled', 'true');
      this.anthroRequirementsDisabled = true;
    }
    return result;
  }
  const subject = this.anthroPeaceSubject, id = this.currentWorkingDealID;
  const lord = subject === id.player1 ? id.player2 : id.player1;
  const removed = new Set(this.pendingDealRemovals.map(item => item.id));
  const items = peaceWorkingItems(id).filter(item => !removed.has(item.id));
  for (const item of this.pendingDealAdditions)
    if (!items.some(existing => item.id > 0 && existing.id === item.id)) items.push(item);
  const eligible = items.every(item => item.isValid !== false) &&
    eligiblePeaceSubjugation(lord, subject, items, this.anthroIndependence) &&
    (!this.anthroIncomingOffer || peaceTermFingerprint(items.filter(item => item.type !== DiplomacyDealItemTypes.AGREEMENTS)) ===
      peaceTermFingerprint(this.anthroIncomingOffer.items));
  const balance = subjugationBalance(lord, subject, items, this.anthroIndependence);
  const text = Locale.compose(this.anthroIndependence ?
    'LOC_ANTHRO_INDEPENDENCE_VALUE' : 'LOC_ANTHRO_SUBJUGATION_VALUE', balance.price, balance.value);
  const unaffordable = unaffordablePeaceCurrency(items);
  const reason = unaffordable === null ? 'LOC_ANTHRO_SUBJUGATION_PEACE_INELIGIBLE' :
    unaffordable === DiplomacyDealItemTypes.GOLD ? 'LOC_DEAL_ITEM_INSUFFICIENT_GOLD' : 'LOC_DEAL_ITEM_INSUFFICIENT_INFLUENCE';
  this.proposeButton.setAttribute('data-tooltip-content', eligible ? text :
    Locale.compose(reason) + '\n' + text);
  this.anthroRequirementsTooltip = true;
  if (!eligible || !debug && balance.value < balance.price) {
    this.proposeButton.classList.add('disabled');
    this.proposeButton.setAttribute('aria-disabled', 'true');
    this.anthroRequirementsDisabled = true;
  }
  return result;
};
function renderPeaceSubjugation(panel) {
  if (Configuration.getGame().isNetworkMultiplayer || !panel.currentWorkingDealID) return;
  panel.Root.querySelectorAll('.anthro-peace-subjugation').forEach(element => element.remove());
  const id = panel.currentWorkingDealID, localPlayer = GameContext.localPlayerID;
  const other = id.player1 === localPlayer ? id.player2 : id.player1;
  const war = subjugationWar(localPlayer, other), context = `${Game.age}:${localPlayer}:${other}:${war}`;
  if (panel.anthroPeaceContext !== context) {
    panel.anthroPeaceContext = context;
    if (panel.anthroDraftSubject == null) panel.anthroPeaceSubject = null;
  }
  if (war === null && panel.anthroDraftSubject == null) return;
  const items = peaceWorkingItems(id);
  for (const subject of [localPlayer, other]) {
    if (panel.anthroIndependence && subject !== panel.anthroDraftSubject) continue;
    const lord = subject === localPlayer ? other : localPlayer;
    const selected = panel.anthroPeaceSubject === subject;
    const available = eligiblePeaceSubjugation(lord, subject, items, panel.anthroIndependence);
    const opposite = panel.anthroPeaceSubject != null && !selected;
    const locked = selected && panel.anthroIndependence;
    const element = document.createElement('chooser-item');
    element.classList.add('anthro-peace-subjugation', 'peace-deal__deal-item', 'chooser-item_unlocked',
      'relative', 'w-full', 'min-h-11', 'flex', 'flex-row', 'pointer-events-auto', 'mt-2', 'border', 'border-secondary');
    element.setAttribute('tabindex', '-1');
    element.setAttribute('data-audio-group-ref', 'peace-deal-item');
    element.setAttribute('data-tooltip-content', Locale.compose(panel.anthroIndependence ?
      'LOC_ANTHRO_INDEPENDENCE_TERMS' : available || selected ?
      'LOC_ANTHRO_SUBJUGATION_PEACE_TERMS' : 'LOC_ANTHRO_SUBJUGATION_PEACE_INELIGIBLE'));
    const contents = document.createElement('div');
    contents.classList.add('relative', 'z-1', 'flex', 'flex-row', 'items-center', 'w-full', 'pointer-events-none');
    const emblem = document.createElement('div');
    emblem.classList.add('relative', 'size-8', 'self-center', 'bg-center', 'bg-no-repeat', 'bg-contain', 'ml-2');
    emblem.style.backgroundImage = `url(${Icon.getCivSymbolFromCivilizationType(Players.get(subject).civilizationType)})`;
    const title = document.createElement('div');
    title.classList.add('font-title-sm', 'tracking-50', 'self-center', 'ml-2', 'text-secondary');
    title.textContent = Locale.compose(panel.anthroIndependence ?
      'LOC_ANTHRO_INDEPENDENCE_GRANT' : 'LOC_ANTHRO_SUBJUGATION_PEACE');
    const seal = document.createElement('span');
    seal.classList.add('self-center', 'ml-2', 'mr-2');
    seal.innerHTML = uiGlyph('treaty');
    contents.appendChild(emblem); contents.appendChild(title); contents.appendChild(seal);
    element.appendChild(contents);
    if (selected) {
      element.classList.add('bg-positive');
      element.setAttribute('selected', 'true');
    }
    if (locked || opposite || !available && !selected) {
      element.setAttribute('disabled', 'true');
      if (!selected) contents.classList.add('opacity-70');
    } else element.addEventListener('action-activate', () => {
      panel.anthroPeaceSubject = selected ? null : subject;
      panel.dealHasBeenModified = true;
      renderPeaceSubjugation(panel);
    });
    const receiver = panel.anthroIndependence ? subject : lord;
    const container = selected ? (receiver === localPlayer ? panel.ourTheirDealItemsContainer : panel.theirYourDealItemsContainer) :
      (subject === localPlayer ? panel.ourYourDealItemsContainer : panel.theirTheirDealItemsContainer);
    container.appendChild(element);
    if (selected) (receiver === localPlayer ? panel.localPlayerReceivesTitleWrapper : panel.otherPlayerReceivesTitleWrapper).classList.remove('hidden');
  }
  panel.updateButtonStates();
  if (panel.anthroPeaceSubject !== null)
    panel.proposeButton.setAttribute('caption', Locale.compose('LOC_DIPLOMACY_DEAL_PROPOSE'));
}
const populatePeace = peacePrototype.populatePeaceDeal;
peacePrototype.populatePeaceDeal = function (...args) {
  consumeSubmissionDraft(this);
  const atPeace = this.anthroDraftSubject != null &&
    !Players.get(GameContext.localPlayerID).Diplomacy.isAtWarWith(DiplomacyManager.selectedPlayerID);
  for (const [selector, key] of [
    ['.peace-deal__title', atPeace ? 'LOC_ANTHRO_SUBJUGATION_NEGOTIATION' : 'LOC_DIPLOMACY_DEAL_PEACE_TITLE'],
    ['.peace-deal__to-end', atPeace ? 'LOC_ANTHRO_SUBJUGATION_NEGOTIATION' : 'LOC_DIPLOMACY_PEACE_DEAL_TO_END'],
    ['.peace-deal__select-settlements', atPeace ? 'LOC_ANTHRO_TREATY_SELECT_TERMS' : 'LOC_DIPLOMACY_PEACE_DEAL_SELECT_SETTLEMENTS']
  ]) {
    const element = this.Root.querySelector(selector);
    if (element) {
      element.setAttribute('data-l10n-id', key);
      element.textContent = Locale.compose(key);
      if (selector === '.peace-deal__to-end') element.classList.toggle('hidden', atPeace);
    }
  }
  if (!atPeace) this.Root.querySelector('.peace-deal__war-name')?.classList.remove('hidden');
  const result = atPeace ? populateSubmissionDeal(this) : populatePeace.apply(this, args);
  renderPeaceSubjugation(this);
  return result;
};
const submitPeace = peacePrototype.clickProposeButton;
peacePrototype.clickProposeButton = function (...args) {
  if (Configuration.getGame().isNetworkMultiplayer) return submitPeace.apply(this, args);
  this.updateButtonStates();
  if (this.proposeButton?.classList.contains('disabled')) return;
  if (this.anthroPeaceSubject == null) {
    clearPeaceSubjugation();
    if (negotiationDebugEnabled() && Players.get(DiplomacyManager.selectedPlayerID)?.isHuman === false) {
      this.inspectCurrentDeal(true);
      const items = peaceWorkingItems(this.currentWorkingDealID);
      if (items.some(item => item.isValid === false) || unaffordablePeaceCurrency(items) !== null)
        throw new Error('Negotiation: the selected terms are invalid or exceed the treasury.');
      Game.DiplomacyDeals.sendWorkingDeal(this.currentWorkingDealID, DiplomacyDealProposalActions.ACCEPTED);
      this.isNewDeal = false;
      return this.closeCurrentDeal();
    }
    return submitPeace.apply(this, args);
  }
  const id = this.currentWorkingDealID, localPlayer = GameContext.localPlayerID, subject = this.anthroPeaceSubject;
  const other = id.player1 === localPlayer ? id.player2 : id.player1, lord = subject === localPlayer ? other : localPlayer;
  const session = DiplomacyManager.currentDiplomacyDealData?.SessionID ?? this.dealSessionID ?? null;
  this.inspectCurrentDeal(true);
  this.updateButtonStates();
  if (this.proposeButton?.classList.contains('disabled')) return;
  const otherHuman = Players.get(other).isHuman;
  if (otherHuman === false && !this.anthroIncomingOffer &&
      aiRejectsTreaty(localPlayer, other, this.anthroIndependence ? 'independence' : 'submission')) {
    recordSubjugationRejection(localPlayer, other);
    if (this.anthroIndependence) {
      const operation = PlayerOperationTypes.DECLARE_WAR;
      const parameters = { Player1: localPlayer, Player2: other,
        Type: DiplomacyActionTypes.DIPLOMACY_ACTION_DECLARE_FORMAL_WAR };
      const legal = Game.PlayerOperations.canStart(localPlayer, operation, parameters, false);
      if (!legal?.Success) {
        console.error(`Subjugation: formal independence war is blocked: ${JSON.stringify(legal)}.`);
        DialogBoxManager.createDialog_Confirm({ title: 'LOC_ANTHRO_INDEPENDENCE_DEMAND',
          body: 'LOC_ANTHRO_INDEPENDENCE_WAR_BLOCKED' });
        return;
      }
      Game.PlayerOperations.sendRequest(localPlayer, operation, parameters);
    }
    DialogBoxManager.createDialog_Confirm({ title: 'LOC_ANTHRO_SUBJUGATION',
      body: this.anthroIndependence ? 'LOC_ANTHRO_INDEPENDENCE_REJECTED' : 'LOC_ANTHRO_SUBJUGATION_REJECTED' });
    Game.DiplomacyDeals.clearWorkingDeal(id);
    this.isNewDeal = false;
    this.closeCurrentDeal();
    return;
  }
  stagePeaceSubjugation(id, lord, subject, session, otherHuman === false, localPlayer, this.anthroIndependence);
  try {
    if (otherHuman !== false) return submitPeace.apply(this, args);
    this.proposeButton?.classList.add('disabled');
    Game.DiplomacyDeals.sendWorkingDeal(id, DiplomacyDealProposalActions.ACCEPTED);
    reconcilePeaceSubjugation();
    this.anthroOfferAccepted = true;
    this.anthroDraftSubject = null;
    this.isNewDeal = false;
    this.closeCurrentDeal();
    return;
  }
  catch (error) { clearPeaceSubjugation(); throw error; }
};
function populateSubmissionDeal(panel) {
  const local = GameContext.localPlayerID, other = DiplomacyManager.selectedPlayerID;
  const id = { direction: DiplomacyDealDirection.OUTGOING, player1: local, player2: other };
  const first = !panel.anthroSubmissionInitialized;
  if (first) {
    panel.setWorkingDealID(id);
    Game.DiplomacyDeals.clearWorkingDeal(id);
    panel.isNewDeal = true;
    panel.anthroSubmissionInitialized = true;
    if (panel.anthroIncomingOffer) for (const item of panel.anthroIncomingOffer.items)
      Game.DiplomacyDeals.addItemToWorkingDeal(id, item);
  }
  for (const container of [panel.ourYourDealItemsContainer, panel.theirTheirDealItemsContainer,
    panel.ourTheirDealItemsContainer, panel.theirYourDealItemsContainer]) container.innerHTML = '';
  panel.realizePlayerVisuals(Players.get(local), Players.get(other));
  const title = panel.Root.querySelector('.peace-deal__war-name');
  if (title) {
    title.classList.toggle('hidden', !panel.anthroIndependence);
    title.textContent = panel.anthroIndependence ? Locale.compose('LOC_ANTHRO_INDEPENDENCE_DEMAND') : '';
  }
  panel.otherPlayerReceivesTitle = panel.Root.querySelector('.peace-deal__other-player-receives-title');
  if (!panel.otherPlayerReceivesTitle) throw new Error('Subjugation: treaty recipient heading is unavailable.');
  panel.otherPlayerReceivesTitle.textContent = Locale.compose(Players.get(other).leaderName) + ' ' +
    Locale.compose('LOC_DIPLOMACY_PEACE_DEAL_RECEIVES');
  panel.selectSettlementText = panel.Root.querySelector('.peace-deal__select-settlements');
  panel.proposeButton?.setAttribute('caption', Locale.compose('LOC_DIPLOMACY_DEAL_PROPOSE'));
  panel.rejectButton?.setAttribute('caption', Locale.compose('LOC_GENERIC_CANCEL'));
  panel.rejectButton?.classList.remove('disabled');
  const working = Game.DiplomacyDeals.getWorkingDeal(id), items = peaceWorkingItems(id);
  for (const from of [local, other]) {
    const container = from === local ? panel.ourYourDealItemsContainer : panel.theirTheirDealItemsContainer;
    panel.populateGoldInfluenceItems(id, working, from, container);
    for (const item of Game.DiplomacyDeals.getPossibleWorkingDealItems(id, from, DiplomacyDealItemTypes.CITIES)) {
      if (item.isValid === false || items.some(existing => existing.type === DiplomacyDealItemTypes.CITIES &&
          existing.cityId?.id === item.cityId?.id)) continue;
      const city = Cities.get(item.cityId);
      if (!city) throw new Error('Subjugation: available treaty settlement is unavailable.');
      const row = panel.createCityDealItem(city, item.cityTransferType);
      row.addEventListener('action-activate', () => panel.moveDealItem(item, from, false, row));
      container.appendChild(row);
    }
  }
  for (const item of items) {
    if (item.type !== DiplomacyDealItemTypes.CITIES) continue;
    const city = Cities.get(item.cityId);
    if (!city) throw new Error('Subjugation: negotiated treaty settlement is unavailable.');
    const row = panel.createCityDealItem(city, item.cityTransferType);
    row.addEventListener('action-activate', () => panel.moveDealItem(item, item.to, true, row));
    (item.to === local ? panel.ourTheirDealItemsContainer : panel.theirYourDealItemsContainer).appendChild(row);
  }
  panel.proposeButton?.classList.remove('disabled');
}
for (const name of ['rejectDeal', 'cancelDeal']) {
  const original = peacePrototype[name];
  peacePrototype[name] = function (...args) {
    consumeSubmissionDraft(this);
    clearPeaceSubjugation();
    this.anthroPeaceSubject = null;
    if (this.anthroDraftSubject != null) {
      if (this.currentWorkingDealID) Game.DiplomacyDeals.clearWorkingDeal(this.currentWorkingDealID);
      this.isNewDeal = true;
      return this.closeCurrentDeal();
    }
    return original.apply(this, args);
  };
}
for (const name of ['closeDealWithoutResponse', 'onRequestClose']) {
  const original = peacePrototype[name];
  peacePrototype[name] = function (...args) {
    if (submissionDraft || this.anthroDraftSubject != null) return this.cancelDeal();
    return original.apply(this, args);
  };
}
const closePeace = peacePrototype.closeCurrentDeal;
peacePrototype.closeCurrentDeal = function (...args) {
  if (this.anthroDraftSubject != null) this.isNewDeal = true;
  try { return closePeace.apply(this, args); }
  finally {
    const offer = this.anthroIncomingOffer, accepted = this.anthroOfferAccepted === true;
    this.anthroIncomingOffer = null;
    this.anthroOfferAccepted = false;
    this.anthroIndependence = false;
    this.anthroDraftSubject = null;
    this.anthroPeaceSubject = null;
    this.anthroSubmissionInitialized = false;
    offer?.onResolve(accepted);
  }
};
const handlePeaceStatement = DiplomacyManager.handleDealStatement;
DiplomacyManager.handleDealStatement = function (data, ...args) {
  const result = handlePeaceStatement.call(this, data, ...args);
  peaceSubjugationResponse(data);
  return result;
};
engine.on('DiplomacyDealEnacted', peaceSubjugationEnacted);
engine.on('GameCoreEventPlaybackComplete', () => reconcileAllPeaceSubjugations(true));
for (const event of ['DiplomacyMakePeace', 'LoadComplete', 'GameStarted'])
  engine.on(event, reconcileAllPeaceSubjugations);
engine.on('DiplomacyDeclareWar', invalidatePeaceSubjugation);

