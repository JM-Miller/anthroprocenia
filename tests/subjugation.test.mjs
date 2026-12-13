import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFile } from 'node:fs/promises';
import { runInNewContext } from 'node:vm';
import { allianceColors } from '../anthroprocenia/ui/map/anthroprocenia-diplomatic-map.js';
import { civilizationColors, civilizationColorIndex, packCountryColor } from '../anthroprocenia/ui/map/anthroprocenia-country-colors.js';

test('a subject outside its overlord’s mutually allied color group still uses its overlord’s exact shade', () => {
  const relationships = new Map([['0,2', 3], ['1,2', 3]]);
  const subject = []; subject[12] = 2;
  const ids = new Map([[0, []], [1, subject], [2, []]]);
  const colors = allianceColors(relationships, ids);
  assert.deepEqual(colors.get(1), colors.get(2));
  assert.notDeepEqual(colors.get(0), colors.get(2));
  relationships.set('1,2', 2);
  assert.deepEqual(allianceColors(relationships, ids).get(1), allianceColors(relationships, ids).get(2));
  relationships.set('1,2', 4);
  assert.equal(allianceColors(relationships, ids).has(1), false);
});

const source = await Promise.all(['subjugation-state', 'subjugation'].map(async name =>
  (await readFile(new URL(`../anthroprocenia/ui/diplomacy/${name}.js`, import.meta.url), 'utf8'))
    .replace(/^import .*;\r?$/gm, '').replace(/^export /gm, '')));
const peaceSource = await Promise.all(['subjugation-peace-state', 'subjugation-peace'].map(async name =>
  (await readFile(new URL(`../anthroprocenia/ui/diplomacy/${name}.js`, import.meta.url), 'utf8'))
    .replace(/^import .*;\r?$/gm, '').replace(/^export /gm, '')));
const defenseSource = (await readFile(new URL('../anthroprocenia/ui/units/anthroprocenia-settlement-defenses.js', import.meta.url), 'utf8'))
  .replace(/^export /gm, '');
const aiSource = (await readFile(new URL('../anthroprocenia/ui/diplomacy/subjugation-ai.js', import.meta.url), 'utf8'))
  .replace(/^import .*;\r?$/gm, '').replace(/^export /gm, '');
const custom = 'DIPLOMACY_ACTION_ANTHRO_SUBJUGATION';
const debugSource = (await readFile(new URL('../anthroprocenia/ui/diplomacy/negotiation-debug.js', import.meta.url), 'utf8'))
  .replace(/^import .*;\r?$/gm, '').replace(/^export /gm, '');
function scenario() {
  class ActionsPanel {
    updateSelectedPlayerElements() {}
    onDetach() {}
    populateAvailableActions() {}
  }
  const alliance = { actionTypeName: 'DIPLOMACY_ACTION_FORM_ALLIANCE', uniqueID: 13, initialPlayer: 1, targetPlayer: 0 };
  const proposal = { actionTypeName: custom, initialPlayer: 0, targetPlayer: 1, uniqueID: 15, actionType: 8 };
  const events = [alliance], requests = [], forcedWars = [], handlers = {}, properties = new Map(), wars = new Set(['0:2']);
  const projects = [8, 20, 21, 22, 23].map(type => ({ actionType: type, operationType: 100 + type, projectStatus: 2,
    actionGroup: type === 8 ? 1 : 7, targetList1: [{ targetID: 1 }], targetList2: type === 22 ? [{}] : [], target1Type: 4 }));
  let selectedPlayerID = 1;
  const manager = { get selectedPlayerID() { return selectedPlayerID; },
    raiseDiplomacyHub(player) { selectedPlayerID = player; },
    closeCurrentDiplomacyDeal() { this.currentDiplomacyDealData = null; },
    populateDiplomacyActions() { this.diplomacyActions = [{ action: 2 }, { action: 0, available: true }]; },
    confirmDeclareWar(enemy) { requests.push(['voluntary-war', enemy]); },
    queryAvailableProjectData() { this.availableEndeavors = [...projects]; this.availableProjects = [...projects]; } };
  const players = [0, 1, 2].map((id) => ({ isMajor: true, isAlive: true, isTurnActive: true, isHuman: id === 0,
    Stats: { getNetYield: () => 0 }, Units: { getUnitIds: () => [] },
    Cities: { getCityIds: () => Array(id === 0 ? 3 : 1).fill(1) },
    Diplomacy: { hasAllied: other => id < 2 && other < 2 && other !== id,
      isAtWarWith: other => wars.has(`${id}:${other}`),
      forceDeclareWar: other => forcedWars.push([id, other]) } }));
  const ctx = { GameContext: { localPlayerID: 0 }, Configuration: { getGame: () => ({ getValue: () => 17 }) }, GameTutorial: {
    getProperty: k => properties.get(k), setProperty: (k,v) => properties.set(k,v) },
    Database: { makeHash: x => x.startsWith('AnthroAiDecision:') ? 4294967295 : x },
    Players: { get: id => players[id], getAliveMajorIds: () => [0,1,2], getWasEverAliveIds: () => [0,1,2], grantYield() {} }, DiplomacyManager: manager,
    YieldTypes: Object.fromEntries(['GOLD', 'SCIENCE', 'CULTURE', 'DIPLOMACY', 'HAPPINESS', 'FOOD', 'PRODUCTION'].map((name, i) => [`YIELD_${name}`, i])),
    Game: { age: 2, Diplomacy: { getPlayerEvents: id => events.filter(e => [e.targetPlayer, e.initialPlayer].includes(id)),
      getDiplomaticEventData: id => events.find(e => e.uniqueID === id), getProjectDataForUI: () => projects },
      PlayerOperations: { canStart: (_, op) => ({ Success: op !== 123 }), sendRequest: (from,op,args) => requests.push([from,op,args]) } },
    GameInfo: { Civilizations: { lookup: () => null },
      DiplomacyActions: { lookup: type => type === custom ? { $hash: 8 } : { BaseDuration: type === 21 ? 0 : 15 } } },
    DiplomacyProjectStatus: { PROJECT_AVAILABLE: 2 }, DiplomacyActionTargetTypes: { DIPLOMACY_TARGET_PLAYER: 4 },
    DiplomaticResponseTypes: { DIPLOMACY_RESPONSE_ACCEPT: 1 }, TempDiplomacyActionType: { DECLARE_WAR: 0, FORM_ALLIANCE: 2 },
    DiplomacyActionGroups: { DIPLOMACY_ACTION_GROUP_ENDEAVOR: 7, DIPLOMACY_ACTION_GROUP_SANCTION: 9,
      DIPLOMACY_ACTION_GROUP_ESPIONAGE: 10 }, DiplomacyActionTypes: { DIPLOMACY_ACTION_DECLARE_WAR: 77 },
    PlayerOperationTypes: { DECLARE_WAR: 37, RESPOND_DIPLOMATIC_ACTION: 38 }, Locale: { compose: x => x },
    DialogBoxAction: { Confirm: 3 }, DialogBoxManager: { createDialog_ConfirmCancel({callback}) { callback(3); } },
    openSubjugationNegotiation: (lord, subject) => requests.push(['negotiation', lord, subject]),
    renewSubjectOpenBorders() {},
    proposeAiSubjugations() {},
    civilizationColors, civilizationColorIndex, packCountryColor,
    LensManager: { layers: new Map() }, UI: { Player: {
      getPrimaryColorValueAsHex: owner => owner + 1, getSecondaryColorValueAsHex: owner => owner + 10 } },
    DiplomacyActionPanel: ActionsPanel,
    console: { log() {}, error() {} },
    engine: { on(name, f) { const previous = handlers[name]; handlers[name] = previous ?
      (...args) => { previous(...args); f(...args); } : f; } } };
  runInNewContext(debugSource + '\n' + source.join('\n'), ctx);
  return { ctx, manager, events, requests, forcedWars, wars, handlers, proposal, alliance, properties, players };
}
test('a request, a pending event and a rejection confer no title; consent is bound to this alliance', () => {
  const { ctx, manager, events, requests, handlers, proposal, alliance } = scenario();
  manager.populateDiplomacyActions();
  const button = manager.diplomacyActions[1];
  assert.equal(button.available, true);
  assert.equal(button.actionString, 'LOC_ANTHRO_SUBJUGATION');
  button.Callback();
  assert.deepEqual(requests[0], ['negotiation', 0, 1]);
  assert.equal(ctx.overlordOf(1), null);
  events.push(proposal);
  manager.populateDiplomacyActions();
  assert.equal(manager.diplomacyActions[1].available, true, 'the treaty entry remains available while an old alliance proposal is pending');
  handlers.DiplomacyEventResponse({ response: 0, actionID: 15, targetPlayer: 1 });
  handlers.DiplomacyEventResponse({ response: 1, actionID: 15, targetPlayer: 2 });
  assert.equal(ctx.overlordOf(1), null);
  handlers.DiplomacyEventResponse({ response: 1, actionID: 15, targetPlayer: 1 });
  assert.equal(ctx.overlordOf(1), 0);
  alliance.uniqueID++;
  assert.equal(ctx.overlordOf(1), null);
});
test('AI subjects join their overlord’s wars without local-player control and do not redeclare existing wars', () => {
  const { ctx, events, forcedWars, wars, handlers, proposal, players } = scenario();
  events.push(proposal);
  handlers.DiplomacyEventResponse({ response: 1, actionID: 15, targetPlayer: 1 });
  players[0].isTurnActive = false;
  handlers.PlayerTurnActivated({ player: 1 });
  assert.deepEqual(forcedWars, [[1, 2]]);
  forcedWars.length = 0;
  handlers.DiplomacyDeclareWar({ actingPlayer: 2, reactingPlayer: 0 });
  assert.deepEqual(forcedWars, [[1, 2]]);
  wars.add('1:2');
  handlers.PlayerTurnActivated({ player: 1 });
  assert.equal(forcedWars.length, 1);
  wars.delete('1:2');
  ctx.Configuration.getGame = () => ({ isNetworkMultiplayer: true });
  handlers.PlayerTurnActivated({ player: 1 });
  handlers.DiplomacyDeclareWar({ actingPlayer: 0, reactingPlayer: 2 });
  assert.equal(forcedWars.length, 1);
});
test('only the controlling player requests eligible obligations, without starting gifts or unrelated wars', () => {
  const { ctx, manager, events, requests, handlers, proposal } = scenario();
  events.push(proposal);
  handlers.DiplomacyEventResponse({ response: 1, actionID: 15, targetPlayer: 1 });
  handlers.LocalPlayerTurnBegin();
  assert.deepEqual(requests.map(([from,op]) => [from,op]), [[0,120]]);
  ctx.GameContext.localPlayerID = 1;
  events.push({ actionGroup: 7, initialPlayer: 0, targetPlayer: 1, actionType: 20, uniqueID: 17 });
  handlers.LocalPlayerTurnBegin();
  assert.deepEqual(requests.slice(1).map(([from,op]) => [from,op]), [[1,37], [1,38]]);
  assert.equal(requests[1][2].Player2, 2);
  assert.equal(requests[2][2].ID, 17);
  manager.confirmDeclareWar(0);
  assert.equal(requests.length, 3);
  manager.raiseDiplomacyHub(0);
  manager.queryAvailableProjectData();
  assert.ok(manager.availableEndeavors.some(p => p.actionGroup === 7), 'positive endeavors with the overlord stay available');
  for (const [actingPlayer, reactingPlayer] of [[0, 2], [2, 0]]) {
    handlers.DiplomacyDeclareWar({ actingPlayer, reactingPlayer });
    assert.equal(requests.pop()[2].Player2, 2);
  }
});

test('AI overlords initiate and AI subjects accept eligible positive endeavors only on their own active turns', () => {
  const { ctx,events,requests,handlers,proposal,players } = scenario();
  events.push(proposal);
  handlers.DiplomacyEventResponse({ response:1,actionID:15,targetPlayer:1 });
  ctx.GameContext.localPlayerID = 2;
  players[0].isHuman = false;
  players[2].isTurnActive = false;
  const actors = [];
  ctx.Game.PlayerOperations.canStart = (actor,op) => { actors.push(actor); return { Success:op !== 123 }; };
  handlers.PlayerTurnActivated({ player:0 });
  assert.deepEqual(requests.map(([from,op]) => [from,op]),[[0,120]]);
  assert.ok(actors.every(actor => actor === 0),'legality queries use the AI actor, never the inactive local player');
  events.push({ actionGroup:7,initialPlayer:0,targetPlayer:1,actionType:20,uniqueID:17 });
  players[1].isTurnActive = false;
  handlers.PlayerTurnActivated({ player:1 });
  assert.equal(requests.length,1,'inactive subjects cannot send responses');
  players[1].isTurnActive = true;
  handlers.PlayerTurnActivated({ player:1 });
  assert.deepEqual(requests.slice(1).map(([from,op]) => [from,op]),[[1,38]]);
  assert.equal(requests[1][2].ID,17);
  ctx.Configuration.getGame = () => ({ isNetworkMultiplayer:true });
  handlers.PlayerTurnActivated({ player:0 });
  handlers.PlayerTurnActivated({ player:1 });
  assert.equal(requests.length,2,'network games are untouched');
});

class PeaceElement {
  constructor() {
    const classes = new Set();
    this.classList = { add: (...values) => values.forEach(value => classes.add(value)),
      remove: (...values) => values.forEach(value => classes.delete(value)), contains: value => classes.has(value),
      toggle: (value, on) => on ? classes.add(value) : classes.delete(value) };
    this.children = []; this.attributes = new Map(); this.listeners = {};
    this.style = {};
  }
  appendChild(child) { child.remove(); this.children.push(child); child.parent = this; child.parentElement = this; }
  remove() { if (this.parent) this.parent.children.splice(this.parent.children.indexOf(this), 1); this.parent = null; }
  setAttribute(name, value) { this.attributes.set(name, value); }
  removeAttribute(name) { this.attributes.delete(name); }
  addEventListener(name, callback) { this.listeners[name] = callback; }
  querySelectorAll(selector) {
    return this.children.flatMap(child => [...((selector.startsWith('#') ?
      child.id === selector.slice(1) : child.classList.contains(selector.slice(1))) ? [child] : []),
      ...child.querySelectorAll(selector)]);
  }
  querySelector(selector) { return this.querySelectorAll(selector)[0] || null; }
}
function peaceScenario() {
  const setup = scenario(), { ctx, players, events, wars, handlers } = setup;
  const cities = new Map(), districts = new Map(), health = new Map(), walls = new Set();
  function addDistrict(cityId, id, { current = 100, maximum = 100, walled = false, type = 'URBAN' } = {}) {
    const city = cities.get(cityId);
    districts.set(id, { id: { owner: city.owner, id }, owner: city.owner, cityId: city.id, type, location: { x: id, y: 0 } });
    health.set(id, { current, maximum });
    if (walled) walls.add(id);
  }
  function addCity(id, owner) {
    const city = { id: { id, owner }, owner, population: 1, originalOwner: id === 10 ? 1 : owner, mostRecentTranseferType: 1,
      Districts: { cityCenter: { id, owner }, getIds: () =>
        [...districts.values()].filter(district => district.cityId.id === id).map(district => district.id) } };
    cities.set(id, city);
    addDistrict(id, id, { type: 'CENTER' });
    return city;
  }
  for (const [owner, ids] of [[0, [10, 11, 12]], [1, [20]], [2, [30]]]) {
    players[owner].Treasury = { goldBalance: 5000 };
    players[owner].DiplomacyTreasury = { diplomacyBalance: 5000 };
    players[owner].Cities.getCityIds = () => ids.map(id => ({ id, owner }));
    for (const id of ids) addCity(id, owner);
    players[owner].Districts = { getDistrictHealth: location => health.get(location.x).current,
      getDistrictMaxHealth: location => health.get(location.x).maximum };
  }
  ctx.Cities = { get: id => cities.get(id.id) };
  ctx.Districts = { get: id => districts.get(id?.id) };
  ctx.MapConstructibles = { getConstructibles: x => walls.has(x) ? [x] : [] };
  ctx.Constructibles = { getByComponentID: () => ({ type: 'WALL' }) };
  ctx.GameInfo.Constructibles = { lookup: () => ({ DistrictDefense: true }) };
  ctx.CityTransferTypes = { BY_INCORPORATE_CITY_STATE: 5 };
  ctx.DiplomacyDealItemTypes = { AGREEMENTS: 100, GOLD: 101, CITIES: 102, INFLUENCE: 103 };
  ctx.DiplomacyDealDirection = { OUTGOING: 0 };
  ctx.DiplomacyDealItemAgreementTypes = { MAKE_PEACE: 200, OPEN_BORDERS: 201 };
  ctx.DiplomacyDealProposalActions = { PROPOSED: 1, ADJUSTED: 2, INSPECT: 3, ACCEPTED: 4, REJECTED: 5 };
  const items = [{ id: 1, type: 100, subType: 200, duration: 0 },
    { id: 2, type: 101, subType: 201, from: 0, to: 1, amount: 50, duration: 0 }];
  const deals = new Map([[30, { player1: 0, player2: 1, isEnacted: true, items: structuredClone(items) }]]);
  ctx.Game.DiplomacyDeals = {
    getWorkingDeal: () => ({ itemIds: items.map(item => item.id) }),
    getWorkingDealItem: (_, id) => items.find(item => item.id === id),
    getDealIds: () => [...deals.keys()],
    getDeal: id => ({ ...deals.get(id), itemIds: deals.get(id).items.map(item => item.id) }),
    getDealItem: (id, item) => deals.get(id).items.find(value => value.id === item),
    getPossibleWorkingDealItems: () => [],
    removeItemFromWorkingDeal: (_, id) => {
      const index = items.findIndex(item => item.id === id);
      if (index >= 0) items.splice(index, 1);
    },
    clearWorkingDeal: () => items.splice(0),
    addItemToWorkingDeal: (_, item) => items.push({ ...item, subType: item.agreementType ?? item.subType, id: Math.max(0, ...items.map(value => value.id)) + 1 }),
    sendWorkingDeal: (_, action) => submissions.push(action === 4 ? 'scripted acceptance' : action)
  };
  events.push({ actionTypeName: 'DIPLOMACY_ACTION_DECLARE_WAR', uniqueID: 80, initialPlayer: 0, targetPlayer: 1 });
  ctx.Game.Diplomacy.modifyByGameSpeed = duration => duration * 3;
  wars.add('0:1'); wars.add('1:0');
  ctx.document = { createElement: () => new PeaceElement() };
  ctx.Icon = { getCivSymbolFromCivilizationType: () => 'emblem.png' };
  ctx.uiGlyph = () => '<svg></svg>';
  const notices = [], submissions = [];
  ctx.console = { log() {}, error: message => notices.push(message) };
  ctx.InterfaceMode = { switchTo: name => submissions.push(name) };
  ctx.DialogBoxManager.createDialog_Confirm = params => notices.push(params.body);
  ctx.DiplomacyManager.handleDealStatement = () => 'native response';
  class Panel {
    constructor() {
      this.Root = new PeaceElement();
      for (const name of ['ourYourDealItemsContainer', 'theirTheirDealItemsContainer', 'ourTheirDealItemsContainer',
        'theirYourDealItemsContainer', 'localPlayerReceivesTitleWrapper', 'otherPlayerReceivesTitleWrapper', 'proposeButton'])
        this.Root.appendChild(this[name] = new PeaceElement());
      this.currentWorkingDealID = { direction: 0, player1: 0, player2: 1 };
      this.dealSessionID = 90; this.pendingDealAdditions = []; this.pendingDealRemovals = [];
      this.isNewDeal = true;
      for (const name of ['peace-deal__war-name', 'peace-deal__other-player-receives-title',
        'peace-deal__title', 'peace-deal__to-end', 'peace-deal__select-settlements']) {
        const element = new PeaceElement(); element.classList.add(name); this.Root.appendChild(element);
      }
    }
    populatePeaceDeal() {
      for (const element of this.Root.querySelectorAll('.anthro-peace-subjugation')) element.remove();
      return 'native populate';
    }
    onAttach() { return 'native attach'; }
    updateButtonStates() {}
    setWorkingDealID(id) { this.currentWorkingDealID = id; }
    realizePlayerVisuals() {}
    populateGoldInfluenceItems() {}
    createGoldInfluenceDealItem() { return new PeaceElement(); }
    closeCurrentDeal() { this.closed = true; this.closedAsNewDeal = this.isNewDeal; }
    closeDealWithoutResponse() { this.closeCurrentDeal(); }
    onRequestClose() { this.closeCurrentDeal(); }
    inspectCurrentDeal(human) { assert.equal(human, true); items.push(...this.pendingDealAdditions); this.pendingDealAdditions = []; }
    clickProposeButton() { submissions.push(this.dealHasBeenModified ? 'propose' : 'accept'); return 'native submit'; }
    cancelDeal() { return 'native cancel'; }
    rejectDeal() { return 'native reject'; }
  }
  ctx.Controls = { getDefinition: () => ({ createInstance: Panel }) };
  runInNewContext(defenseSource + '\n' + peaceSource.join('\n'), ctx);
  const panel = new Panel();
  const select = (subject = 1) => {
    panel.populatePeaceDeal();
    const container = subject === 1 ? panel.theirTheirDealItemsContainer : panel.ourYourDealItemsContainer;
    container.children[0].listeners['action-activate']();
  };
  const respond = (action = 4, extra = {}) => ctx.DiplomacyManager.handleDealStatement({
    sessionId: 90, values: { FromPlayer: 1, DealAction: action, ...extra.values }, ...extra
  });
  const enact = (extra = {}) => {
    wars.delete('0:1'); wars.delete('1:0');
    deals.set(31, { player1: 0, player2: 1, isEnacted: true, items: structuredClone(items), ...extra });
    handlers.DiplomacyDealEnacted({ player1: 0, player2: extra.player2 ?? 1 });
    ctx.reconcilePeaceSubjugation();
  };
  return { ...setup, cities, districts, health, walls, addCity, addDistrict, items, deals, panel, select, respond, enact, submissions, notices };
}
test('peace term selection is reversible, retains ordinary items and does not grant consent on inspection or submission', () => {
  const { ctx, panel, select, items, respond, submissions } = peaceScenario();
  const before = structuredClone(items);
  select();
  assert.equal(panel.ourTheirDealItemsContainer.children.length, 1);
  assert.equal(ctx.overlordOf(1), null);
  assert.equal(panel.onAttach(), 'native attach');
  panel.populatePeaceDeal();
  assert.equal(panel.ourTheirDealItemsContainer.children.length, 0, 'reopened negotiations discard the previous selection');
  select();
  panel.inspectCurrentDeal(false);
  panel.ourTheirDealItemsContainer.children[0].listeners['action-activate']();
  assert.equal(panel.theirTheirDealItemsContainer.children.length, 1);
  select();
  panel.pendingDealAdditions.push({ id: 3, type: 101, subType: 202, from: 0, to: 1, amount: 50 });
  panel.clickProposeButton();
  assert.deepEqual(items.slice(0, 2), before);
  assert.equal(items.length, 3);
  assert.deepEqual(submissions, ['scripted acceptance']);
  respond(4, { values: { FromPlayer: 1, DealAction: 4, RespondingToDealAction: 3 } });
  assert.equal(ctx.overlordOf(1), null);
});
test('submission is selectable without military or size gates while both realms must survive all concessions', () => {
  const { ctx, cities, addCity, items, panel, select, notices, submissions, players } = peaceScenario();
  const eligible = () => ctx.eligiblePeaceSubjugation(0, 1, items);
  assert.equal(eligible(), true);
  cities.get(10).originalOwner = 0;
  assert.equal(eligible(), true);
  players[1].isHuman = true;
  assert.equal(eligible(), true, 'a smaller human realm may offer voluntary submission');
  players[1].isHuman = false;
  cities.get(10).originalOwner = 1;
  cities.get(10).mostRecentTranseferType = 5;
  assert.equal(eligible(), true, 'occupation is no longer an eligibility gate');
  cities.get(10).mostRecentTranseferType = 1;
  cities.get(20).originalOwner = 0;
  assert.equal(eligible(), true);
  cities.get(20).originalOwner = 1;
  addCity(21, 1);
  players[1].Cities.getCityIds = () => [20, 21].map(id => ({ id, owner: 1 }));
  cities.get(11).originalOwner = 1;
  assert.equal(eligible(), true);
  addCity(13, 0);
  players[0].Cities.getCityIds = () => [10, 11, 12, 13].map(id => ({ id, owner: 0 }));
  assert.equal(eligible(), true, 'the 2:1 settlement and half-occupied thresholds are inclusive');
  players[1].Cities.getCityIds = () => [{ id: 20, owner: 1 }];
  cities.get(11).originalOwner = 0;
  players[0].Cities.getCityIds = () => [{ id: 10, owner: 0 }];
  assert.equal(eligible(), true, 'an equal target can be selected');
  players[0].Cities.getCityIds = () => [10, 11, 12].map(id => ({ id, owner: 0 }));
  select();
  items.push({ id: 3, type: 102, subType: 203, from: 1, to: 0, cityId: { id: 20, owner: 1 } });
  assert.equal(eligible(), false, 'cannot eliminate the proposed subject');
  panel.clickProposeButton();
  assert.equal(submissions.length, 0);
  assert.equal(panel.proposeButton.attributes.get('aria-disabled'), 'true');
  assert.match(panel.proposeButton.attributes.get('data-tooltip-content'), /INELIGIBLE/);
  assert.equal(notices.length, 0, 'requirements are a tooltip, not a blocking popup');
});
test('actual matching enactment grants subjugation without a separate acceptance statement, including after reload', () => {
  const { ctx, panel, select, respond, enact, deals, items } = peaceScenario();
  select(); panel.clickProposeButton();
  assert.equal(respond(4, { sessionId: 999 }), 'native response');
  enact();
  assert.equal(ctx.overlordOf(1), 0, 'native enactment is authoritative even when the acknowledgement is absent');
  respond();
  assert.equal(ctx.overlordOf(1), 0);
  assert.equal(ctx.GameTutorial.getProperty('AnthroSubjugationPeace_v1_0'), '');
  const second = peaceScenario();
  second.select(); second.panel.clickProposeButton(); second.respond();
  assert.equal(second.ctx.overlordOf(1), null, 'acceptance without enactment is insufficient');
  const reloaded = { ...second.ctx };
  runInNewContext([source[0], defenseSource, peaceSource[0]].join('\n'), reloaded);
  second.wars.delete('0:1'); second.wars.delete('1:0');
  reloaded.reconcilePeaceSubjugation();
  assert.equal(reloaded.overlordOf(1), null, 'an old identical peace deal is not evidence of enactment');
  second.deals.set(31, { player1: 1, player2: 0, isEnacted: false, items: structuredClone(second.items).reverse() });
  reloaded.reconcilePeaceSubjugation();
  assert.equal(reloaded.overlordOf(1), null, 'a new but unenacted deal is insufficient');
  second.deals.get(31).isEnacted = true;
  reloaded.reconcilePeaceSubjugation();
  assert.equal(reloaded.overlordOf(1), 0);
  assert.equal(deals.size, 2);
  assert.equal(items.length, 2);
});
test('rejections, counteroffers, cancellation, mismatched terms and other participants cannot confer subjugation', () => {
  for (const action of [1, 2, 5, 'cancel', 'reject', 'terms', 'players']) {
    const { ctx, panel, select, respond, enact, items } = peaceScenario();
    select(); panel.clickProposeButton();
    if (action === 'cancel') panel.cancelDeal();
    else if (action === 'reject') panel.rejectDeal();
    else if (typeof action === 'number') respond(action);
    else respond();
    if (action === 'terms') items[1].amount++;
    enact(action === 'players' ? { player2: 2 } : {});
    respond();
    assert.equal(ctx.overlordOf(1), null, String(action));
  }
});
test('peace subjects need no alliance and new war or Age permanently ends the treaty', () => {
  const { ctx, panel, select, respond, enact, events, handlers, wars } = peaceScenario();
  select(); panel.clickProposeButton(); respond(); enact();
  events.splice(events.findIndex(event => event.actionTypeName === 'DIPLOMACY_ACTION_FORM_ALLIANCE'), 1);
  assert.equal(ctx.overlordOf(1), 0);
  handlers.DiplomacyDeclareWar({ actingPlayer: 1, reactingPlayer: 0 });
  assert.equal(ctx.overlordOf(1), null);
  wars.delete('0:1'); wars.delete('1:0');
  assert.equal(ctx.overlordOf(1), null);
  const next = peaceScenario();
  next.select(); next.panel.clickProposeButton(); next.respond(); next.enact();
  next.ctx.Game.age++;
  assert.equal(next.ctx.overlordOf(1), null);
});
test('network games preserve native peace negotiation without offering or recording the extra term', () => {
  const { ctx, panel, submissions } = peaceScenario();
  ctx.Configuration.getGame = () => ({ isNetworkMultiplayer: true });
  panel.populatePeaceDeal();
  assert.equal(panel.Root.querySelectorAll('.anthro-peace-subjugation').length, 0);
  panel.clickProposeButton();
  assert.deepEqual(submissions, ['accept']);
  assert.equal(ctx.eligiblePeaceSubjugation(0, 1, []), false);
});
test('healthy equal or larger targets remain selectable, but insufficient scripted concessions are declined', () => {
  const { ctx, players, health, addCity, addDistrict, items, panel, select, respond, enact, submissions } = peaceScenario();
  players[0].Cities.getCityIds = () => [{ id: 10, owner: 0 }];
  const eligible = () => ctx.eligiblePeaceSubjugation(0, 1, items);
  assert.equal(eligible(), true, 'healthy settlements no longer prevent a proposal');
  health.get(20).current = 0;
  assert.equal(eligible(), true, 'an equal realm may surrender after its center falls');
  assert.equal(ctx.eligiblePartners(0, 1), false, 'allied proposals still require a smaller partner');
  addCity(21, 1);
  players[1].Cities.getCityIds = () => [20, 21].map(id => ({ id, owner: 1 }));
  assert.equal(eligible(), true);
  health.get(21).current = 0;
  assert.equal(eligible(), true, 'a larger defeated realm is eligible');
  addDistrict(21, 121, { walled: true, current: 1 });
  assert.equal(eligible(), true);
  health.get(121).current = 0;
  health.get(21).current = 100;
  assert.equal(eligible(), true, 'a walled settlement is judged by its wall districts');
  addDistrict(21, 122, { walled: true, current: 1 });
  assert.equal(eligible(), true);
  health.get(122).current = 0;
  addDistrict(21, 123, { current: 100, type: 'RURAL' });
  ctx.GameplayMap = { getPlotEffects: () => { throw new Error('Do not count field fortifications.'); } };
  assert.equal(eligible(), true, 'healthy field-fortified rural tiles are not settlement defenses');
  items.push({ id: 3, type: 102, subType: 203, from: 0, to: 1, cityId: { id: 10, owner: 0 } });
  assert.equal(eligible(), false, 'the defeated-defense route cannot eliminate the overlord either');
  items.pop();
  select();
  health.get(20).current = 1;
  panel.clickProposeButton();
  assert.equal(submissions.length, 0, 'the offer is worth only half the larger target’s required concessions');
  health.get(20).current = 0;
  items[1].amount = 100;
  panel.clickProposeButton(); respond(); enact();
  assert.equal(ctx.overlordOf(1), 0, 'larger peace subjects persist after enactment');
});
test('only one direction can be selected and the disabled opposite retains its text and icons', () => {
  const { panel } = peaceScenario();
  panel.populatePeaceDeal();
  panel.theirTheirDealItemsContainer.children[0].listeners['action-activate']();
  const item = panel.ourYourDealItemsContainer.children[0];
  assert.equal(item.attributes.get('disabled'), 'true');
  assert.equal(item.listeners['action-activate'], undefined);
  assert.equal(item.classList.contains('opacity-30'), false, 'do not fade the entire already-dimmed chooser');
  const contents = item.children[0];
  assert.ok(contents.classList.contains('relative') && contents.classList.contains('z-1'),
    'content must paint above the native absolute disabled overlay');
  assert.equal(contents.children[0].style.backgroundImage, 'url(emblem.png)');
  assert.equal(contents.children[1].textContent, 'LOC_ANTHRO_SUBJUGATION_PEACE');
  assert.match(contents.children[2].innerHTML, /<svg/);
});
test('an inspected deal already known before submission can activate when that same deal becomes enacted', () => {
  const { ctx, panel, select, deals, wars, items } = peaceScenario();
  deals.get(30).isEnacted = false;
  select(); panel.clickProposeButton();
  wars.delete('0:1'); wars.delete('1:0');
  deals.get(30).isEnacted = true;
  deals.get(30).items = structuredClone(items);
  deals.get(30).items[0].cityId = { owner: -1, id: -1 };
  deals.get(30).items[0].duration = -1;
  ctx.reconcilePeaceSubjugation();
  assert.equal(ctx.overlordOf(1), 0);
});
test('enactment waits for the actual war flag to clear even if the native war event disappears first', () => {
  const { ctx, panel, select, deals, wars, events, items } = peaceScenario();
  select(); panel.clickProposeButton();
  events.splice(events.findIndex(event => event.actionTypeName === 'DIPLOMACY_ACTION_DECLARE_WAR'), 1);
  deals.set(31, { player1: 0, player2: 1, isEnacted: true, items: structuredClone(items) });
  assert.doesNotThrow(() => ctx.reconcilePeaceSubjugation());
  assert.equal(ctx.overlordOf(1), null);
  wars.delete('0:1'); wars.delete('1:0');
  ctx.reconcilePeaceSubjugation();
  assert.equal(ctx.overlordOf(1), 0);
});
test('scripted value is half combined settlement worth, including fractional single-city worth and net bilateral concessions', () => {
  const { ctx, cities, players, addCity, items } = peaceScenario();
  cities.get(20).population = 3;
  assert.deepEqual({ ...ctx.subjugationBalance(0, 1, items) }, { price: 150, value: 50 });
  items.push({ id: 3, type: 103, subType: 203, from: 0, to: 1, amount: 10 });
  assert.deepEqual({ ...ctx.subjugationBalance(0, 1, items) }, { price: 150, value: 80 });
  addCity(21, 1).population = 5;
  players[1].Cities.getCityIds = () => [20, 21].map(id => ({ id, owner: 1 }));
  assert.equal(ctx.subjugationBalance(0, 1, items).price, 400);
  items.push({ id: 4, type: 102, from: 0, to: 1, cityId: { id: 11, owner: 0 } });
  assert.equal(ctx.subjugationBalance(0, 1, items).value, 180);
  cities.get(20).population = NaN;
  assert.throws(() => ctx.subjugationBalance(0, 1, items), /population/);
});
test('diplomacy uses native player selection and opens a removable subjugation term without war wording', () => {
  const { ctx, panel, wars, submissions } = peaceScenario();
  wars.delete('0:1'); wars.delete('1:0');
  ctx.DiplomacyManager.raiseDiplomacyHub(2);
  ctx.openSubjugationNegotiation(0, 1);
  assert.equal(ctx.DiplomacyManager.selectedPlayerID, 1);
  assert.deepEqual(submissions, ['INTERFACEMODE_PEACE_DEAL']);
  panel.onAttach();
  panel.populatePeaceDeal();
  assert.equal(panel.anthroPeaceSubject, null);
  assert.equal(panel.ourTheirDealItemsContainer.children.length, 0, 'Propose Deal starts without submission');
  panel.theirTheirDealItemsContainer.children[0].listeners['action-activate']();
  panel.populatePeaceDeal();
  const selected = panel.ourTheirDealItemsContainer.children[0];
  assert.equal(selected.attributes.get('selected'), 'true');
  assert.equal(selected.attributes.get('disabled'), undefined);
  assert.equal(panel.ourYourDealItemsContainer.children[0].attributes.get('disabled'), 'true');
  assert.equal(panel.Root.querySelector('.peace-deal__title').textContent, 'LOC_ANTHRO_SUBJUGATION_NEGOTIATION');
  assert.equal(panel.Root.querySelector('.peace-deal__to-end').classList.contains('hidden'), true);
  assert.equal(panel.Root.querySelector('.peace-deal__war-name').classList.contains('hidden'), true);
  selected.listeners['action-activate']();
  panel.populatePeaceDeal();
  assert.equal(panel.anthroPeaceSubject, null, 'redrawing must not re-add a withdrawn term');
  panel.clickProposeButton();
  assert.equal(submissions.at(-1), 'propose', 'ordinary peacetime deals use native submission without fealty');
  panel.closeCurrentDeal();
  wars.add('0:1'); wars.add('1:0');
  panel.populatePeaceDeal();
  assert.equal(panel.Root.querySelector('.peace-deal__title').textContent, 'LOC_DIPLOMACY_DEAL_PEACE_TITLE');
  assert.equal(panel.Root.querySelector('.peace-deal__war-name').classList.contains('hidden'), false,
    'a reused panel restores its actual-war heading');
  assert.equal(panel.Root.querySelector('.peace-deal__to-end').classList.contains('hidden'), false);
});
test('subject diplomacy retains positive endeavors with the overlord but removes sanctions and espionage in either direction', () => {
  const { ctx, manager, events, handlers, proposal } = scenario();
  events.push(proposal);
  handlers.DiplomacyEventResponse({ response: 1, actionID: 15, targetPlayer: 1 });
  const nativeQuery = manager.queryAvailableProjectData;
  manager.queryAvailableProjectData = function (...args) {
    this.availableSanctions = [{ actionGroup: 9 }]; this.availableEspionage = [{ actionGroup: 10 }];
    return nativeQuery.apply(this, args);
  };
  manager.queryAvailableProjectData(1);
  assert.equal(manager.availableSanctions.length, 0);
  assert.equal(manager.availableEspionage.length, 0);
  ctx.GameContext.localPlayerID = 1;
  manager.queryAvailableProjectData(0);
  assert.ok(manager.availableEndeavors.some(project => project.actionGroup === 7));
});
test('subject territory and newly created city borders inherit the overlord colors and restore independent colors on release', () => {
  const { ctx, events, handlers, proposal, alliance } = scenario();
  const groups = new Map(), overlay = { setDefaultStyle(style) { this.style = style; } };
  const layer = { borderOverlayMap: new Map([[1, overlay]]),
    initLayer() { overlay.setDefaultStyle({ primaryColor: 2 }); return 'city'; },
    createBorderOverlay() { return { setDefaultStyle(style) { this.style = style; } }; } };
  ctx.LensManager.layers.set('fxs-city-borders-layer', layer);
  const culture = { initLayer() { groups.set(1, { primaryColor: 2 }); return 'culture'; }, cultureBorderOverlay: {
    setGroupStyle: (owner, style) => groups.set(owner, style) } };
  ctx.LensManager.layers.set('fxs-culture-borders-layer', culture);
  ctx.GameplayMap = { getLocationFromIndex: x => ({ x, y: 0 }), getOwner: () => 1 };
  events.push(proposal);
  handlers.DiplomacyEventResponse({ response: 1, actionID: 15, targetPlayer: 1 });
  ctx.syncSubjectTerritoryColors();
  assert.equal(groups.get(1).primaryColor, groups.get(0).primaryColor);
  assert.equal(overlay.style.primaryColor, groups.get(0).primaryColor);
  assert.equal(layer.createBorderOverlay(2).style.primaryColor, groups.get(0).primaryColor);
  assert.equal(layer.initLayer(), 'city');
  assert.equal(overlay.style.primaryColor, groups.get(0).primaryColor);
  assert.equal(culture.initLayer(), 'culture');
  assert.equal(groups.get(1).primaryColor, groups.get(0).primaryColor);
  alliance.uniqueID++;
  ctx.syncSubjectTerritoryColors();
  assert.equal(overlay.style.primaryColor, 2);
});
test('a panel attached before opening the draft initializes a fresh working deal and every cancel path can close it', () => {
  for (const method of ['closeDealWithoutResponse', 'onRequestClose', 'cancelDeal', 'rejectDeal']) {
    const { ctx, panel, wars } = peaceScenario();
    panel.onAttach();
    panel.isNewDeal = false; panel.currentWorkingDealID = null;
    wars.delete('0:1'); wars.delete('1:0');
    ctx.openSubjugationNegotiation(0, 1);
    panel.populatePeaceDeal();
    assert.equal(panel.anthroDraftSubject, 1);
    assert.equal(panel.currentWorkingDealID.player2, 1);
    panel[method]();
    assert.equal(panel.closed, true, method);
    assert.equal(panel.anthroDraftSubject, null);
  }
  const { ctx, panel } = peaceScenario();
  panel.currentWorkingDealID = null;
  ctx.openSubjugationNegotiation(0, 1);
  panel.closeDealWithoutResponse();
  assert.equal(panel.closed, true, 'closing before queued population must work too');
});
test('requirements disable the propose button, update on pending concessions, and never open a requirements dialog', () => {
  const { ctx, panel, select, items, notices, submissions } = peaceScenario();
  items[1].amount = 0;
  select();
  assert.equal(panel.proposeButton.classList.contains('disabled'), true);
  assert.match(panel.proposeButton.attributes.get('data-tooltip-content'), /SUBJUGATION_VALUE/);
  panel.clickProposeButton();
  assert.equal(notices.length, 0); assert.equal(submissions.length, 0);
  panel.pendingDealAdditions.push({ id: 8, type: ctx.DiplomacyDealItemTypes.GOLD, from: 0, to: 1, amount: 50 });
  panel.updateButtonStates();
  assert.equal(panel.proposeButton.classList.contains('disabled'), false);
  panel.pendingDealAdditions = []; panel.updateButtonStates();
  assert.equal(panel.proposeButton.classList.contains('disabled'), true);
});
test('war hides the proposal; a subject has a confirmed Release Subject action rather than Form Alliance', () => {
  const { ctx, manager, wars } = scenario();
  wars.add('0:1');
  manager.populateDiplomacyActions();
  assert.ok(!manager.diplomacyActions.some(action => action.actionString === 'LOC_ANTHRO_SUBJUGATION'));
  wars.delete('0:1');
  ctx.recordPeaceSubjugation(0, 1, null);
  let confirm;
  ctx.DialogBoxManager.createDialog_ConfirmCancel = data => { confirm = data.callback; };
  manager.populateDiplomacyActions();
  assert.ok(!manager.diplomacyActions.some(action => action.action === 2));
  const release = manager.diplomacyActions.find(action => action.actionString === 'LOC_ANTHRO_SUBJUGATION_RELEASE');
  release.Callback();
  assert.equal(ctx.overlordOf(1), 0);
  confirm(0); assert.equal(ctx.overlordOf(1), 0, 'cancel leaves the subject unchanged');
  release.Callback(); confirm(3); assert.equal(ctx.overlordOf(1), null);
  manager.populateDiplomacyActions();
  assert.ok(manager.diplomacyActions.some(action => action.actionString === 'LOC_ANTHRO_SUBJUGATION'));
});
test('live subject identities apply and release immediately without editing recorded identity arrays', () => {
  const { ctx } = scenario(), recorded = new Map([[0, ['Rome']], [1, ['Gaul']]]);
  ctx.recordPeaceSubjugation(0, 1, null);
  const live = ctx.subjectIdentitySnapshot(recorded);
  assert.equal(live.get(1)[12], 0);
  assert.equal(recorded.get(1).length, 1);
  ctx.releaseSubject(0, 1);
  assert.equal(ctx.subjectIdentitySnapshot(live).get(1)[12], undefined);
  assert.equal(live.get(1)[12], 0);
});
test('new subjects seek a native alliance and ongoing endeavors immediately, including acceptance by an inactive AI subject', () => {
  const { ctx, events, players, requests } = scenario();
  events.length = 0;
  const levels = new Map();
  for (const player of players) {
    player.Diplomacy.hasAllied = () => false;
    player.Diplomacy.getRelationshipLevel = other => levels.get(`${players.indexOf(player)}:${other}`) ?? 10;
    player.Diplomacy.changeRelationshipLevel = (other, delta) =>
      levels.set(`${players.indexOf(player)}:${other}`, player.Diplomacy.getRelationshipLevel(other) + delta);
  }
  ctx.GameInfo.DiplomacyPlayerRelationships = { lookup: () => ({ MaxRelationship: 2 }) };
  ctx.PlayerOperationTypes.FORM_ALLIANCE = 39;
  ctx.DiplomacyActionTypes.DIPLOMACY_ACTION_FORM_ALLIANCE = 78;
  ctx.Game.PlayerOperations.canStart = (actor, op, args) => ({ Success: op !== 123 &&
    (op !== 39 || players[actor].Diplomacy.getRelationshipLevel(args.Player2) > 60) });
  players[1].isTurnActive = false;
  ctx.recordPeaceSubjugation(0, 1, null);
  ctx.settleSubjectBonds();
  assert.ok(requests.some(([actor, op]) => actor === 0 && op === 39));
  assert.ok(requests.some(([actor, op]) => actor === 0 && op === 120));
  assert.ok(levels.get('0:1') > 60); assert.ok(levels.get('1:0') > 60);
  events.push({ actionTypeName: 'DIPLOMACY_ACTION_FORM_ALLIANCE', initialPlayer: 0, targetPlayer: 1, uniqueID: 91 });
  events.push({ actionGroup: 7, initialPlayer: 0, targetPlayer: 1, actionType: 20, uniqueID: 92 });
  requests.length = 0;
  ctx.settleSubjectBonds();
  assert.ok(requests.some(([actor, op, args]) => actor === 1 && op === 38 && args.ID === 91));
  assert.ok(requests.some(([actor, op, args]) => actor === 1 && op === 38 && args.ID === 92));
  assert.ok(!requests.some(([, op]) => op === 39), 'a pending alliance is not proposed again');
});
test('the diplomacy header shows the selected civilization’s overlord and hides it on release', () => {
  const { ctx, players } = scenario();
  ctx.document = { createElement: () => new PeaceElement() }; ctx.uiGlyph = () => '<svg></svg>';
  players[0].civilizationFullName = 'Rome';
  ctx.Locale.compose = (key, value) => value ? `${key}:${value}` : key;
  const parent = new PeaceElement(), header = new PeaceElement();
  parent.appendChild(header);
  const panel = { mementosHeaderElement: header };
  ctx.recordPeaceSubjugation(0, 1, null);
  ctx.syncDiplomacySubjectStatus(panel, 1);
  assert.equal(panel.anthroSubjectStatusLabel.textContent, 'LOC_ANTHRO_SUBJUGATION_SUBJECT_OF:Rome');
  ctx.releaseSubject(0, 1); ctx.syncDiplomacySubjectStatus(panel, 1);
  assert.equal(panel.anthroSubjectStatus.classList.contains('hidden'), true);
});
test('immediate subject activation callbacks cannot reapply the same pending treaty', () => {
  const { ctx, panel, select, enact } = peaceScenario();
  select(); panel.clickProposeButton();
  ctx.CustomEvent = class { constructor(type) { this.type = type; } };
  ctx.window = { dispatchEvent: () => ctx.reconcilePeaceSubjugation() };
  assert.doesNotThrow(() => enact());
  assert.equal(ctx.overlordOf(1), 0);
});
test('a blocked treaty alliance reports native failure reasons without repeating within the same turn', () => {
  const { ctx, events, players } = scenario(), errors = [];
  events.length = 0;
  for (const player of players) {
    player.Diplomacy.hasAllied = () => false;
    player.Diplomacy.getRelationshipLevel = () => 80;
  }
  ctx.GameInfo.DiplomacyPlayerRelationships = { lookup: () => ({ MaxRelationship: 2 }) };
  ctx.PlayerOperationTypes.FORM_ALLIANCE = 39;
  ctx.DiplomacyActionTypes.DIPLOMACY_ACTION_FORM_ALLIANCE = 78;
  ctx.Game.PlayerOperations.canStart = () => ({ Success: false, FailureReasons: ['ALLIANCE_BLOCKED'] });
  ctx.console.error = message => errors.push(message);
  ctx.Game.turn = 10;
  ctx.recordPeaceSubjugation(0, 1, null);
  ctx.settleSubjectBonds(); ctx.settleSubjectBonds();
  assert.equal(errors.length, 1);
  assert.match(errors[0], /ALLIANCE_BLOCKED/);
  ctx.Game.turn++;
  ctx.settleSubjectBonds();
  assert.equal(errors.length, 2);
});
test('native enactment activates war and voluntary submission after instant terms and reused deal IDs disappear', () => {
  for (const peacetime of [false, true]) {
    const { ctx, panel, select, items, deals, wars, players, handlers } = peaceScenario();
    if (peacetime) {
      wars.clear();
      ctx.openSubjugationNegotiation(0, 1);
      panel.populatePeaceDeal();
      panel.theirTheirDealItemsContainer.children[0].listeners['action-activate']();
      items.push({ id: 2, type: 101, from: 0, to: 1, amount: 50 });
    } else select();
    items.push({ id: 3, type: 103, from: 0, to: 1, amount: 5 },
      { id: 4, type: 102, from: 0, to: 1, cityId: { id: 11, owner: 0 } });
    panel.clickProposeButton();
    assert.equal(panel.closedAsNewDeal, false, 'accepted scripted deals return to the world so native events can play');
    items.length = 0;
    deals.clear();
    wars.clear();
    players[0].Treasury.goldBalance -= 50; players[1].Treasury.goldBalance += 50;
    players[0].DiplomacyTreasury.diplomacyBalance -= 5; players[1].DiplomacyTreasury.diplomacyBalance += 5;
    players[0].Cities.getCityIds = () => [{ id: 10, owner: 0 }, { id: 12, owner: 0 }];
    players[1].Cities.getCityIds = () => [{ id: 20, owner: 1 }, { id: 11, owner: 1 }];
    handlers.DiplomacyDealEnacted({ player1: 0, player2: 1 });
    assert.equal(ctx.overlordOf(1), 0);
    assert.doesNotThrow(() => handlers.DiplomacyDealEnacted({ player1: 0, player2: 1 }),
      'the native engine emits this event more than once for the same deal');
  }
});
test('instant-deal receipts require the correct pair and delivered concessions, and survive delayed playback or reload', () => {
  const { ctx, panel, select, items, deals, wars, players, handlers } = peaceScenario();
  select(); panel.clickProposeButton();
  items.length = 0; deals.clear(); wars.clear();
  handlers.DiplomacyDealEnacted({ player1: 0, player2: 2 });
  players[0].Treasury.goldBalance -= 50; players[1].Treasury.goldBalance += 50;
  ctx.reconcilePeaceSubjugation();
  assert.equal(ctx.overlordOf(1), null, 'money movement alone cannot authorize subject status');
  players[0].Treasury.goldBalance += 50; players[1].Treasury.goldBalance -= 50;
  handlers.DiplomacyDealEnacted({ player1: 1, player2: 0 });
  ctx.reconcilePeaceSubjugation();
  assert.equal(ctx.overlordOf(1), null, 'an enactment event alone does not stand in for delivered concessions');
  const reloaded = { ...ctx };
  runInNewContext([source[0], peaceSource[0]].join('\n'), reloaded);
  players[0].Treasury.goldBalance -= 50; players[1].Treasury.goldBalance += 50;
  reloaded.reconcilePeaceSubjugation();
  assert.equal(reloaded.overlordOf(1), 0);
});
test('scripted acceptance cannot spend an unaffordable combination of individually affordable treasury items', () => {
  for (const type of [101, 103]) {
    const { ctx, panel, select, items, players, submissions } = peaceScenario();
    items.splice(1, 1, { id: 2, type, from: 0, to: 1, amount: 40 });
    if (type === 101) players[0].Treasury.goldBalance = 70;
    else players[0].DiplomacyTreasury.diplomacyBalance = 70;
    select();
    panel.pendingDealAdditions.push({ id: 3, type, from: 0, to: 1, amount: 40 });
    panel.updateButtonStates();
    assert.equal(panel.proposeButton.classList.contains('disabled'), true);
    assert.match(panel.proposeButton.attributes.get('data-tooltip-content'),
      type === 101 ? /INSUFFICIENT_GOLD/ : /INSUFFICIENT_INFLUENCE/);
    panel.clickProposeButton();
    assert.equal(submissions.length, 0);
    items.push(...panel.pendingDealAdditions);
    panel.pendingDealAdditions = [];
    assert.throws(() => ctx.stagePeaceSubjugation(panel.currentWorkingDealID, 0, 1, null, true),
      /no longer available|treaty value/);
  }
});

test('submission includes native mutual open borders and renews expired access without overwriting negotiations', () => {
  const { ctx, panel, select, items, deals, submissions, notices, wars } = peaceScenario();
  select(); wars.clear(); panel.clickProposeButton();
  const borders = items.filter(item => item.type === 100 && item.subType === 201);
  assert.equal(borders.length, 1);
  assert.equal(borders[0].duration, 45, 'uses the native duration and game speed');
  ctx.addSubjectOpenBorders(panel.currentWorkingDealID);
  assert.equal(items.filter(item => item.type === 100 && item.subType === 201).length, 1);
  ctx.Game.turn = 1;
  ctx.renewSubjectOpenBorders(0, 1); ctx.renewSubjectOpenBorders(0, 1);
  assert.equal(notices.length, 1, 'a working negotiation is preserved and reported only once per turn');
  const before = submissions.length;
  items.length = 0; ctx.Game.turn++;
  ctx.renewSubjectOpenBorders(0, 1); ctx.renewSubjectOpenBorders(0, 1);
  assert.equal(submissions.length, before + 1);
  deals.set(31, { player1: 1, player2: 0, isEnacted: true, items: structuredClone(items) });
  items.length = 0; ctx.Game.turn++;
  ctx.renewSubjectOpenBorders(0, 1);
  assert.equal(submissions.length, before + 1, 'an active reciprocal agreement is not duplicated');
  deals.get(31).isExpired = true; ctx.Game.turn++;
  ctx.renewSubjectOpenBorders(0, 1);
  assert.equal(submissions.length, before + 2, 'expired agreements are renewed');
});

test('retained open borders do not invalidate an instant-concession receipt while treasury playback catches up', () => {
  const { ctx, panel, select, items, deals, players, wars, handlers } = peaceScenario();
  select(); wars.clear(); panel.clickProposeButton();
  deals.set(31, { player1: 0, player2: 1, isEnacted: true,
    items: structuredClone(items.filter(item => item.type === 100 && item.subType === 201)) });
  items.length = 0; wars.clear();
  handlers.DiplomacyDealEnacted({ player1: 0, player2: 1 });
  assert.equal(ctx.overlordOf(1), null);
  assert.ok(ctx.GameTutorial.getProperty('AnthroSubjugationPeace_v1_0'));
  players[0].Treasury.goldBalance -= 50; players[1].Treasury.goldBalance += 50;
  handlers.GameCoreEventPlaybackComplete();
  assert.equal(ctx.overlordOf(1), 0);
});

test('wartime submission establishes border access only after the native peace is enacted', () => {
  const { ctx, panel, select, items, enact } = peaceScenario();
  select(); panel.clickProposeButton();
  assert.equal(items.some(item => item.type === 100 && item.subType === 201), false);
  enact();
  assert.equal(ctx.overlordOf(1), 0);
  items.length = 0;
  ctx.settleSubjectBonds();
  assert.equal(items.filter(item => item.type === 100 && item.subType === 201).length, 1);
});

test('native territory uses the shared Paradox pair and restores the subject country palette on release', () => {
  const { ctx, players } = scenario(), styles = new Map();
  ctx.GameInfo.Civilizations.lookup = type => ({ CivilizationType: type });
  players[0].civilizationType = 'CIVILIZATION_PRUSSIA';
  players[1].civilizationType = 'CIVILIZATION_ANTHRO_AZTEC';
  ctx.LensManager.layers.set('fxs-culture-borders-layer', { initLayer() {},
    cultureBorderOverlay: { setGroupStyle: (owner, style) => styles.set(owner, style) } });
  ctx.syncSubjectTerritoryColors();
  assert.equal(styles.get(0).primaryColor, packCountryColor([0, 49, 83]));
  assert.equal(styles.get(1).primaryColor, packCountryColor([0, 133, 22]));
  ctx.recordPeaceSubjugation(0, 1, null); ctx.syncSubjectTerritoryColors();
  assert.deepEqual(styles.get(1), styles.get(0));
  ctx.releaseSubject(0, 1); ctx.syncSubjectTerritoryColors();
  assert.equal(styles.get(1).primaryColor, packCountryColor([0, 133, 22]));
});

test('diplomacy footer grows and wraps ornate native buttons, including newly populated actions', () => {
  const { ctx, panel } = peaceScenario();
  panel.majorActionsSlot = new PeaceElement();
  ctx.fitDiplomacyActionFooter(panel);
  const count = panel.Root.children.length;
  assert.equal(panel.majorActionsSlot.style.flexWrap, 'wrap');
  assert.equal(panel.majorActionsSlot.style.height, 'auto');
  assert.equal(panel.majorActionsSlot.style.maxWidth, '100%');
  assert.match(panel.anthroFooterStyle.textContent, /> fxs-button/);
  assert.match(panel.anthroFooterStyle.textContent, /min-width:0;max-width:100%/);
  ctx.fitDiplomacyActionFooter(panel);
  assert.equal(panel.Root.children.length, count, 'repopulation reuses the scoped layout rather than adding styles');
});

function aiScenario(humanTarget = false) {
  const setup = peaceScenario(), { ctx, players, items, wars, addCity } = setup;
  const sent = [], dialogs = [];
  items.length = 0; wars.clear(); ctx.Game.turn = 1;
  ctx.Configuration.getGame = () => ({ getValue: () => 17 });
  let draw = 0, responseDraw = 4294967295;
  ctx.Database.makeHash = text => text.startsWith('AnthroAiDecision:') ?
    text.endsWith(':proposal') ? draw : responseDraw : text;
  for (const player of players) {
    player.Diplomacy.hasMet = () => true;
    player.Diplomacy.canMakePeaceWith = () => ({ Success: true });
  }
  players[humanTarget ? 2 : 0].isMajor = false;
  players[2].Cities.getCityIds = () => [{ id: 30, owner: 2 }];
  players[2].Treasury = { goldBalance: 0 };
  players[2].DiplomacyTreasury = { diplomacyBalance: 0 };
  addCity(30, 2).population = 4;
  ctx.Game.DiplomacyDeals.getPossibleWorkingDealItems = (id, from, type) =>
    type === 102 ? [] : [{ id: 0, type, subType: 0, from, to: from === id.player1 ? id.player2 : id.player1, amount: 0, duration: 0 }];
  ctx.Game.DiplomacyDeals.sendWorkingDeal = (id, action) => sent.push({ id: { ...id }, action, items: structuredClone(items) });
  ctx.DialogBoxManager.createDialog_ConfirmCancel = dialog => dialogs.push(dialog);
  ctx.INFLUENCE_GOLD_VALUE = runInNewContext('INFLUENCE_GOLD_VALUE', ctx);
  runInNewContext(aiSource, ctx);
  return { ...setup, sent, dialogs, setDraw: value => { draw = value; },
    setResponseDraw: value => { responseDraw = value; } };
}

test('AI proposals use affordable native concessions and actor-specific enactment receipts, never instant subject status', () => {
  const { ctx, players, sent, items, deals, handlers } = aiScenario();
  players[1].Treasury.goldBalance = 100;
  players[1].DiplomacyTreasury.diplomacyBalance = 34;
  ctx.proposeAiSubjugations(1);
  assert.equal(sent.length, 1);
  assert.deepEqual(sent[0].id, { direction: 0, player1: 1, player2: 2 });
  assert.deepEqual(sent[0].items.filter(item => item.type !== 100).map(item => [item.type, item.amount]), [[101, 100], [103, 34]]);
  assert.equal(ctx.overlordOf(2), null);
  assert.equal(ctx.readPeacePending(0), null, 'AI does not overwrite the local player negotiation');
  assert.equal(ctx.readPeacePending(1).subject, 2);
  ctx.proposeAiSubjugations(1);
  assert.equal(sent.length, 1, 'a pending enactment cannot be resubmitted or overspend the treasury');
  players[1].Treasury.goldBalance -= 100; players[2].Treasury.goldBalance += 100;
  players[1].DiplomacyTreasury.diplomacyBalance -= 34; players[2].DiplomacyTreasury.diplomacyBalance += 34;
  items.length = 0; deals.clear();
  handlers.DiplomacyDealEnacted({ player1: 1, player2: 2 });
  assert.equal(ctx.overlordOf(2), 1);
  assert.equal(ctx.readPeacePending(1), null);
});

test('AI rolls happen once per eligible opponent per turn and persist through UI reload', () => {
  const { ctx, sent, setDraw } = aiScenario();
  setDraw(4294967295);
  ctx.proposeAiSubjugations(1); ctx.proposeAiSubjugations(1);
  assert.equal(sent.length, 0);
  setDraw(0);
  const reloaded = { ...ctx };
  runInNewContext(aiSource, reloaded);
  reloaded.proposeAiSubjugations(1);
  assert.equal(sent.length, 0, 'loading cannot reroll a declined opportunity');
  ctx.Game.turn++;
  reloaded.proposeAiSubjugations(1);
  assert.equal(sent.length, 1, 'the next turn receives its own opportunity');
});

test('AI opens the diplomacy negotiation and human rejection prevents another offer for exactly 50 turns', () => {
  const { ctx, sent, panel, players, submissions, items } = aiScenario(true);
  ctx.proposeAiSubjugations(1);
  assert.ok(submissions.includes('INTERFACEMODE_PEACE_DEAL'));
  panel.populatePeaceDeal();
  assert.equal(panel.anthroDraftSubject, 0);
  assert.ok(items.some(item => item.from === 1 && item.to === 0 && item.amount === 150));
  assert.equal(sent.length, 0);
  assert.equal(ctx.overlordOf(0), null);
  panel.cancelDeal();
  ctx.proposeAiSubjugations(1);
  for (let turn = 2; turn < 51; turn++) {
    ctx.Game.turn = turn;
    ctx.proposeAiSubjugations(1);
  }
  assert.equal(submissions.filter(name => name === 'INTERFACEMODE_PEACE_DEAL').length, 1);
  ctx.Game.turn = 51; ctx.proposeAiSubjugations(1);
  assert.equal(submissions.filter(name => name === 'INTERFACEMODE_PEACE_DEAL').length, 2);
  panel.populatePeaceDeal();
  players[1].isTurnActive = false;
  panel.clickProposeButton();
  assert.equal(sent.length, 1, 'explicit consent sends the real paid deal, even after the proposing AI turn ends');
  assert.equal(ctx.overlordOf(0), null, 'acceptance still awaits native enactment');
  assert.equal(panel.closedAsNewDeal, false, 'returning to the world releases native concession playback');
});

test('AI does not propose unaffordable, unmet, illegal wartime or multiplayer treaties', () => {
  for (const reason of ['funds', 'unmet', 'war', 'network']) {
    const { ctx, players, wars, sent, dialogs } = aiScenario();
    if (reason === 'funds') { players[1].Treasury.goldBalance = 0; players[1].DiplomacyTreasury.diplomacyBalance = 0; }
    if (reason === 'unmet') players[1].Diplomacy.hasMet = () => false;
    if (reason === 'war') {
      wars.add('1:2'); wars.add('2:1');
      players[1].Diplomacy.canMakePeaceWith = () => ({ Success: false });
    }
    if (reason === 'network') ctx.Configuration.getGame = () => ({ isNetworkMultiplayer: true });
    ctx.proposeAiSubjugations(1);
    assert.equal(sent.length, 0, reason); assert.equal(dialogs.length, 0, reason);
  }
});

test('AI proposal threshold is exactly 25 percent of the deterministic hash range', () => {
  for (const [hash, expected] of [[1073741823, 1], [1073741824, 0]]) {
    const { ctx, setDraw, sent } = aiScenario();
    setDraw(hash); ctx.proposeAiSubjugations(1);
    assert.equal(sent.length, expected);
  }
});

test('a human accepts the exact offered concessions, not a recalculated mixture of currencies', () => {
  const { ctx, players, panel, sent } = aiScenario(true);
  players[1].Treasury.goldBalance = 100;
  players[1].DiplomacyTreasury.diplomacyBalance = 17;
  ctx.proposeAiSubjugations(1);
  players[1].Treasury.goldBalance = 5000;
  panel.populatePeaceDeal(); panel.clickProposeButton();
  assert.deepEqual(sent[0].items.filter(item => item.type !== 100).map(item => [item.type, item.amount]), [[101, 100], [103, 17]]);
});

test('a stale or altered human offer cannot authorize a different AI treaty', () => {
  for (const reason of ['price', 'funds', 'altered']) {
    const { ctx, players, cities, panel, sent, items } = aiScenario(true);
    ctx.proposeAiSubjugations(1);
    panel.populatePeaceDeal();
    if (reason === 'price') cities.get(10).population++;
    else if (reason === 'funds') players[1].Treasury.goldBalance = 0;
    else items.find(item => item.type === 101).amount++;
    panel.clickProposeButton();
    assert.equal(sent.length, 0, reason);
    assert.equal(ctx.overlordOf(0), null, reason);
    assert.equal(panel.proposeButton.classList.contains('disabled'), true, reason);
  }
});

test('tribute grants exactly five percent of each positive subject yield once per overlord turn, including after reload', () => {
  const { ctx, players, events, handlers } = scenario(), paid = [];
  events.length = 0;
  ctx.Game.turn = 7;
  ctx.recordPeaceSubjugation(0, 1, null);
  players[1].Stats.getNetYield = type => [123, 7.5, 100, -10, 0, 11, 42][type];
  ctx.Players.grantYield = (...args) => paid.push(args);
  ctx.grantSubjectTribute(0); ctx.grantSubjectTribute(0);
  assert.deepEqual(paid, [[0, 0, 6.15], [0, 1, 0.375], [0, 2, 5], [0, 5, 0.55], [0, 6, 2.1]]);
  const reloaded = { ...ctx };
  runInNewContext(source[0], reloaded);
  reloaded.grantSubjectTribute(0);
  assert.equal(paid.length, 5);
  ctx.Game.turn++;
  handlers.LocalPlayerTurnBegin();
  assert.equal(paid.length, 10);
  ctx.releaseSubject(0, 1); ctx.Game.turn++; ctx.grantSubjectTribute(0);
  assert.equal(paid.length, 10, 'release immediately ends tribute');
});

test('AI rejection is fifty percent for equal forces and responds to relative military strength', () => {
  const { ctx, players, setResponseDraw, sent } = aiScenario();
  const power = [100, 100, 100];
  ctx.Units = { get: id => ({ Combat: { getMeleeStrength: () => power[id],
    rangedStrength: 0, bombardStrength: 0 } }) };
  players.forEach((player, id) => { player.Units.getUnitIds = () => [id]; });
  assert.equal(ctx.treatyRejectionChance(1, 2), 0.5);
  power[2] = 300;
  assert.equal(ctx.treatyRejectionChance(1, 2), 0.75);
  assert.equal(ctx.treatyRejectionChance(2, 1), 0.25);
  power[2] = 100;
  setResponseDraw(2147483647);
  ctx.proposeAiSubjugations(1);
  assert.equal(sent.length, 0);
  assert.equal(ctx.subjugationOnCooldown(1, 2), true);
  assert.equal(ctx.subjugationOnCooldown(2, 1), false, 'cooldowns are directed');
  ctx.Game.turn += 49; ctx.proposeAiSubjugations(1);
  assert.equal(sent.length, 0);
  ctx.Game.turn++; setResponseDraw(2147483648); ctx.proposeAiSubjugations(1);
  assert.equal(sent.length, 1);
});

test('independence uses a single locked grant on the subject receiving side and applies only after paid enactment', () => {
  const { ctx, panel, wars, items, players, handlers, deals } = peaceScenario();
  wars.clear(); ctx.recordPeaceSubjugation(1, 0, null);
  ctx.openIndependenceNegotiation(0, 1);
  panel.populatePeaceDeal();
  assert.equal(panel.anthroIndependence, true);
  const rows = panel.Root.querySelectorAll('.anthro-peace-subjugation');
  assert.equal(rows.length, 1);
  assert.equal(rows[0].attributes.get('disabled'), 'true');
  assert.equal(rows[0].parent, panel.ourTheirDealItemsContainer);
  items.push({ id: 2, type: 101, subType: 201, from: 0, to: 1, amount: 150 });
  panel.clickProposeButton();
  assert.equal(ctx.overlordOf(0), 1);
  assert.equal(ctx.readPeacePending(0).independence, true);
  players[0].Treasury.goldBalance -= 150; players[1].Treasury.goldBalance += 150;
  items.length = 0; deals.clear();
  handlers.DiplomacyDealEnacted({ player1: 0, player2: 1 });
  assert.equal(ctx.overlordOf(0), null);
});

test('refused independence requests formal war, while canceling an unsubmitted demand never does', () => {
  for (const submit of [false, true]) {
    const { ctx, panel, wars, items, requests, players } = peaceScenario();
    wars.clear(); ctx.recordPeaceSubjugation(1, 0, null);
    ctx.Game.turn = 4;
    ctx.Database.makeHash = text => text.startsWith('AnthroAiDecision:') ? 0 : text;
    ctx.DiplomacyActionTypes.DIPLOMACY_ACTION_DECLARE_FORMAL_WAR = 99;
    ctx.openIndependenceNegotiation(0, 1); panel.populatePeaceDeal();
    items.push({ id: 2, type: 101, from: 0, to: 1, amount: 150 });
    if (submit) panel.clickProposeButton();
    else panel.cancelDeal();
    assert.equal(requests.filter(([, operation, args]) => operation === 37 && args.Type === 99).length, submit ? 1 : 0);
    assert.equal(players[0].Treasury.goldBalance, 5000, 'a refusal or cancellation spends no concessions');
  }
});

test('exact currency editing preserves other terms and delivers arbitrary whole-number gold and influence', () => {
  const { ctx, panel, items } = peaceScenario();
  ctx.Game.DiplomacyDeals.getPossibleWorkingDealItems = (id, from, type) =>
    [{ type, subType: 0, from, to: 1 - from, amount: 0 }];
  ctx.setNegotiatedCurrency(panel, panel.currentWorkingDealID, 0, 101, 137);
  assert.equal(items.find(item => item.type === 101).amount, 137);
  assert.ok(items.some(item => item.type === 100 && item.subType === 200));
  ctx.setNegotiatedCurrency(panel, panel.currentWorkingDealID, 1, 103, 3);
  assert.equal(items.find(item => item.type === 103).amount, 3);
  ctx.setNegotiatedCurrency(panel, panel.currentWorkingDealID, 0, 101, 0);
  assert.equal(items.some(item => item.type === 101), false);
  for (const invalid of [-1, 0.5, 5001, NaN])
    assert.throws(() => ctx.setNegotiatedCurrency(panel, panel.currentWorkingDealID, 0, 101, invalid), /whole amount/);
});

test('exact currency editing restores previous terms when native insertion throws after mutation', () => {
  const { ctx, panel, items } = peaceScenario();
  items.find(item => item.type === 101).amount = 40;
  const add = ctx.Game.DiplomacyDeals.addItemToWorkingDeal;
  let fail = true;
  ctx.Game.DiplomacyDeals.addItemToWorkingDeal = (...args) => {
    add(...args);
    if (fail) { fail = false; throw new Error('native insertion failed'); }
  };
  assert.throws(() => ctx.setNegotiatedCurrency(panel, panel.currentWorkingDealID, 0, 101, 137),
    /native insertion failed/);
  assert.deepEqual(items.filter(item => item.type === 101).map(item => item.amount), [40]);
  assert.ok(items.some(item => item.type === 100 && item.subType === 200));
});

test('native textbox edits and Confirm apply exact amounts; invalid text preserves the treasury terms', () => {
  const { ctx, panel, items, notices } = peaceScenario();
  ctx.Game.DiplomacyDeals.getPossibleWorkingDealItems = (id, from, type) =>
    [{ type, subType: 0, from, to: 1 - from, amount: 0 }];
  const container = new PeaceElement();
  panel.populateGoldInfluenceItems(panel.currentWorkingDealID, {}, 0, container);
  const [input, confirm] = container.children[0].children;
  input.listeners['text-changed']({ detail: { newStr: '137' } });
  confirm.listeners['action-activate']({ stopPropagation() {} });
  assert.equal(items.find(item => item.type === 101).amount, 137);
  input.listeners['text-changed']({ detail: { newStr: '42' } });
  input.listeners['text-edit-stop']({ detail: { confirmed: false } });
  assert.equal(items.find(item => item.type === 101).amount, 137);
  input.listeners['text-edit-stop']({ detail: { confirmed: true } });
  assert.equal(items.find(item => item.type === 101).amount, 42);
  for (const invalid of ['1.5', '-2', '', '5001']) {
    input.listeners['text-changed']({ detail: { newStr: invalid } });
    confirm.listeners['action-activate']({ stopPropagation() {} });
    assert.equal(items.find(item => item.type === 101).amount, 42);
  }
  assert.equal(notices.filter(value => value === 'LOC_ANTHRO_TREATY_AMOUNT_INVALID').length, 4);
});

test('pause debug toggles one saved button and never enables in multiplayer', () => {
  const { ctx } = peaceScenario(), container = new PeaceElement();
  const button = ctx.syncNegotiationDebugButton(container, ctx.document);
  assert.equal(button.attributes.get('caption'), 'LOC_ANTHRO_DEBUG_ENABLE');
  button.listeners['action-activate']();
  assert.equal(ctx.negotiationDebugEnabled(), true);
  assert.equal(button.attributes.get('caption'), 'LOC_ANTHRO_DEBUG_DISABLE');
  assert.equal(ctx.syncNegotiationDebugButton(container, ctx.document), button);
  assert.equal(container.children.length, 1);
  button.listeners['action-activate']();
  assert.equal(ctx.negotiationDebugEnabled(), false);
  ctx.GameTutorial.setProperty('AnthroNegotiationDebug_v1', true);
  ctx.Configuration.getGame = () => ({ isNetworkMultiplayer: true });
  assert.equal(ctx.negotiationDebugEnabled(), false);
});

test('debug accepts low-value local AI treaties but preserves affordability, enactment and actor boundaries', () => {
  const { ctx, panel, select, items, enact, submissions, players } = peaceScenario();
  ctx.GameTutorial.setProperty('AnthroNegotiationDebug_v1', true);
  ctx.Database.makeHash = value => value.startsWith('AnthroAiDecision:') ? 0 : value;
  assert.equal(ctx.aiRejectsTreaty(0, 1, 'submission'), false);
  assert.equal(ctx.aiRejectsTreaty(1, 0, 'submission'), true);
  items.splice(1);
  select();
  panel.clickProposeButton();
  assert.deepEqual(submissions, ['scripted acceptance']);
  assert.equal(ctx.overlordOf(1), null);
  enact();
  assert.equal(ctx.overlordOf(1), 0);
  const second = peaceScenario();
  second.ctx.GameTutorial.setProperty('AnthroNegotiationDebug_v1', true);
  second.select();
  second.items[1].amount = 5001;
  second.panel.clickProposeButton();
  assert.equal(second.submissions.length, 0);
  second.items[1].amount = 50;
  second.items[1].isValid = false;
  second.panel.clickProposeButton();
  assert.equal(second.submissions.length, 0, 'debug does not authorize an invalid native term');
  assert.equal(players[0].Treasury.goldBalance, 5000);
  const ordinary = peaceScenario();
  ordinary.ctx.GameTutorial.setProperty('AnthroNegotiationDebug_v1', true);
  ordinary.panel.clickProposeButton();
  assert.deepEqual(ordinary.submissions, ['scripted acceptance']);
});

test('subject obligations include instantaneous Trade Maps once per direction per Age', () => {
  const { ctx, handlers, requests, players, events } = scenario();
  ctx.DiplomacyActionTypes.DIPLOMACY_ACTION_TRADE_MAP = 21;
  requests.length = 0;
  ctx.recordPeaceSubjugation(0, 1, null);
  handlers.LocalPlayerTurnBegin();
  handlers.LocalPlayerTurnBegin();
  assert.equal(requests.filter(([, operation]) => operation === 121).length, 1);
  events.push({ actionGroup: 7, initialPlayer: 0, targetPlayer: 1, actionType: 21, uniqueID: 55 });
  players[1].isTurnActive = true;
  handlers.PlayerTurnActivated({ player: 1 });
  assert.ok(requests.some(([from, operation, args]) => from === 1 && operation === 38 && args.ID === 55));
});
