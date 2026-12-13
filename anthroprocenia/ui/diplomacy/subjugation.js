import DiplomacyManager, { TempDiplomacyActionType } from '/base-standard/ui/diplomacy/diplomacy-manager.js';
import { recordResponse, overlordOf, canJoinWar, releaseSubject, grantSubjectTribute } from './subjugation-state.js';
import { openSubjugationNegotiation, openIndependenceNegotiation } from './subjugation-peace.js';
import { renewSubjectOpenBorders } from './subjugation-peace-state.js';
import { proposeAiSubjugations } from './subjugation-ai.js';
import { DiplomacyActionPanel } from '/base-standard/ui/diplomacy-actions/panel-diplomacy-actions.js';
import { DialogBoxManager } from '/core/ui/dialog-box/manager-dialog-box.js';
import { DialogBoxAction } from '/core/ui/dialog-box/model-dialog-box.js';
import { uiGlyph } from '../map/anthroprocenia-ui.js';
import { civilizationColors, civilizationColorIndex, packCountryColor } from '../map/anthroprocenia-country-colors.js';
import LensManager from '/core/ui/lenses/lens-manager.js';
import '/base-standard/ui/lenses/layer/culture-borders-layer.js';
import '/base-standard/ui/lenses/layer/city-borders-layer.js';

const local = () => GameContext.localPlayerID;
const active = () => Players.get(local())?.isTurnActive === true && !Configuration.getGame().isNetworkMultiplayer;
const projects = (from, to) => Game.Diplomacy.getProjectDataForUI(from, to, DiplomacyActionTargetTypes.NO_DIPLOMACY_TARGET,
  DiplomacyActionGroups.NO_DIPLOMACY_ACTION_GROUP, -1, DiplomacyActionTargetTypes.NO_DIPLOMACY_TARGET);
const argsFor = (from, to, type) => ({ Player1: from, Player2: to, ID: to, Type: type, Amount: 1 });
function legal(operation, args, actor = local(), settling = false) {
  const player = Players.get(actor);
  const controlled = actor === local() ? active() :
    !Configuration.getGame().isNetworkMultiplayer && player?.isHuman === false && (player.isTurnActive === true || settling);
  return controlled && operation != null && Game.PlayerOperations.canStart(actor, operation, args, false)?.Success === true;
}
function request(operation, args, actor = local(), settling = false) {
  if (!legal(operation, args, actor, settling)) return false;
  Game.PlayerOperations.sendRequest(actor, operation, args);
  return true;
}
const populate = DiplomacyManager.populateDiplomacyActions;
DiplomacyManager.populateDiplomacyActions = function (...args) {
  const result = populate.apply(this, args);
  if (Configuration.getGame().isNetworkMultiplayer) return result;
  const lord = local(), subject = this.selectedPlayerID, actions = this.diplomacyActions;
  const war = actions.find(a => a.action === TempDiplomacyActionType.DECLARE_WAR);
  if (war && !canJoinWar(lord, subject)) {
    war.available = false;
    war.disabledTooltip = Locale.compose('LOC_ANTHRO_SUBJUGATION_WAR');
  }
  const alliance = actions.findIndex(a => a.action === TempDiplomacyActionType.FORM_ALLIANCE);
  const ourSubject = overlordOf(subject) === lord;
  const ourOverlord = overlordOf(lord) === subject;
  if (ourSubject && alliance >= 0) actions.splice(alliance, 1);
  if (subject !== lord && Players.get(subject)?.isMajor && Players.get(subject).isAlive &&
      !Players.get(lord).Diplomacy.isAtWarWith(subject)) {
    actions.splice(alliance >= 0 ? alliance + 1 : actions.length, 0, {
      actionString: Locale.compose(ourOverlord ? 'LOC_ANTHRO_INDEPENDENCE_DEMAND' :
        ourSubject ? 'LOC_ANTHRO_SUBJUGATION_RELEASE' : 'LOC_ANTHRO_SUBJUGATION'), available: true,
      Callback() {
        if (DiplomacyManager.selectedPlayerID !== subject) return;
        if (ourOverlord) { openIndependenceNegotiation(lord, subject); return; }
        if (!ourSubject) { openSubjugationNegotiation(lord, subject); return; }
        DialogBoxManager.createDialog_ConfirmCancel({ title: 'LOC_ANTHRO_SUBJUGATION_RELEASE',
          body: Locale.compose('LOC_ANTHRO_SUBJUGATION_RELEASE_CONFIRM', Players.get(subject).civilizationFullName),
          callback(action) { if (action === DialogBoxAction.Confirm) releaseSubject(lord, subject); } });
      }
    });
  }
  return result;
};
const declare = DiplomacyManager.confirmDeclareWar;
DiplomacyManager.confirmDeclareWar = function (enemy, ...args) {
  if (canJoinWar(local(), enemy)) return declare.call(this, enemy, ...args);
};
const query = DiplomacyManager.queryAvailableProjectData;
DiplomacyManager.queryAvailableProjectData = function (...args) {
  const result = query.apply(this, args);
  const me = local(), partner = args[0] ?? this.selectedPlayerID, lord = overlordOf(me);
  const bonded = lord === partner || overlordOf(partner) === me;
  for (const list of [this.availableEndeavors, this.availableSanctions, this.availableEspionage, this.availableProjects]) {
    if (!list) continue;
    for (let i = list.length - 1; i >= 0; i--) {
      const project = list[i], group = project.actionGroup;
      const hostile = group === DiplomacyActionGroups.DIPLOMACY_ACTION_GROUP_SANCTION ||
        group === DiplomacyActionGroups.DIPLOMACY_ACTION_GROUP_ESPIONAGE;
      const positive = group === DiplomacyActionGroups.DIPLOMACY_ACTION_GROUP_ENDEAVOR;
      if (bonded && hostile || lord !== null && positive && partner !== lord) list.splice(i, 1);
    }
  }
  return result;
};

function joinIfOwed(me, lord, enemy) {
  if (enemy === me || enemy === lord || !Players.get(lord).Diplomacy.isAtWarWith(enemy) ||
      Players.get(me).Diplomacy.isAtWarWith(enemy)) return;
  if (me !== local() && Players.get(me).isHuman === false) {
    const diplomacy = Players.get(me).Diplomacy;
    if (typeof diplomacy.forceDeclareWar !== 'function') {
      throw new Error(`Subjugation: native war declaration is unavailable for subject ${me}.`);
    }
    diplomacy.forceDeclareWar(enemy);
    return;
  }
  request(PlayerOperationTypes.DECLARE_WAR, { Player1: me, Player2: enemy, Type: DiplomacyActionTypes.DIPLOMACY_ACTION_DECLARE_WAR });
}
const allianceWarnings = new Map();
// Helpful requires more than 60 points; relationship-table bounds are not point scores.
const helpfulRelationshipFloor = 61;
function reconcilePlayer(me, settling = false) {
  const player = Players.get(me);
  if (Configuration.getGame().isNetworkMultiplayer || !player || !player.isTurnActive && !settling ||
      (me === local() ? !active() : player.isHuman !== false)) return;
  const lord = overlordOf(me), ids = Players.getAliveMajorIds();
  if (lord !== null) {
    for (const enemy of ids) joinIfOwed(me, lord, enemy);
  }
  for (const partner of ids) {
    if (partner !== lord && overlordOf(partner) !== me) continue;
    if (partner !== lord) renewSubjectOpenBorders(me, partner);
    const allied = player.Diplomacy.hasAllied(partner);
    if (!allied) {
      const level = player.Diplomacy.getRelationshipLevel(partner);
      if (!Number.isFinite(level)) throw new Error('Subjugation: native relationship level is unavailable.');
      if (level < helpfulRelationshipFloor) player.Diplomacy.changeRelationshipLevel(partner, helpfulRelationshipFloor - level);
    }
    let alliancePending = false;
    for (const event of Game.Diplomacy.getPlayerEvents(me)) {
      const alliance = event.actionTypeName === 'DIPLOMACY_ACTION_FORM_ALLIANCE';
      if (alliance && (event.initialPlayer === me && event.targetPlayer === partner ||
          event.initialPlayer === partner && event.targetPlayer === me)) alliancePending = true;
      if (event.initialPlayer === partner && event.targetPlayer === me &&
          (alliance && !allied || event.actionGroup === DiplomacyActionGroups.DIPLOMACY_ACTION_GROUP_ENDEAVOR &&
          (GameInfo.DiplomacyActions.lookup(event.actionType)?.BaseDuration > 0 ||
            event.actionType === DiplomacyActionTypes.DIPLOMACY_ACTION_TRADE_MAP))) {
        request(PlayerOperationTypes.RESPOND_DIPLOMATIC_ACTION,
          { ID: event.uniqueID, Type: DiplomaticResponseTypes.DIPLOMACY_RESPONSE_ACCEPT }, me, settling);
      }
    }
    if (!allied && !alliancePending && partner !== lord) {
      const args = { Player1: me, Player2: partner, Type: DiplomacyActionTypes.DIPLOMACY_ACTION_FORM_ALLIANCE };
      if (!request(PlayerOperationTypes.FORM_ALLIANCE, args, me, settling)) {
        const key = `${me}:${partner}`, stamp = `${Game.age}:${Game.turn}`;
        if (allianceWarnings.get(key) !== stamp) {
          allianceWarnings.set(key, stamp);
          const result = Game.PlayerOperations.canStart(me, PlayerOperationTypes.FORM_ALLIANCE, args, false);
          console.error(`Subjugation: native alliance ${me}->${partner} is blocked: ${JSON.stringify(result)}.`);
        }
      }
    }
    if (partner !== lord) for (const enemy of ids) joinIfOwed(partner, me, enemy);
    for (const p of projects(me, partner)) {
      if (p.projectStatus !== DiplomacyProjectStatus.PROJECT_AVAILABLE || p.target1Type !== DiplomacyActionTargetTypes.DIPLOMACY_TARGET_PLAYER ||
          p.targetList2.length || (p.targetList1.length && !p.targetList1.some(t => t.targetID === partner))) continue;
      const def = GameInfo.DiplomacyActions.lookup(p.actionType);
      const maps = p.actionType === DiplomacyActionTypes.DIPLOMACY_ACTION_TRADE_MAP;
      if (p.actionGroup !== DiplomacyActionGroups.DIPLOMACY_ACTION_GROUP_ENDEAVOR || !(def?.BaseDuration > 0 || maps)) continue;
      const mapsKey = maps ? Database.makeHash(`AnthroSubjectMaps_v1_${me}_${partner}`) : null;
      if (maps && GameTutorial.getProperty(mapsKey) === String(Game.age)) continue;
      if (request(p.operationType, argsFor(me, partner, p.actionType), me, settling) && maps)
        GameTutorial.setProperty(mapsKey, String(Game.age));
    }
  }
}
const subjectBorderLayers = new WeakSet();
function liveCountryColorIdentities() {
  return new Map(Players.getWasEverAliveIds().filter(owner => Players.get(owner)?.isMajor).map(owner => [owner,
    [null, null, null, null, null, GameInfo.Civilizations.lookup(Players.get(owner).civilizationType)?.CivilizationType]]));
}
function subjectTerritoryStyle(subject, identities = liveCountryColorIdentities()) {
  const owner = overlordOf(subject) ?? subject;
  const type = identities.get(owner)?.[5];
  const colors = civilizationColors(type, civilizationColorIndex(owner, type, identities));
  return { style: 'CultureBorder_Closed',
    primaryColor: colors ? packCountryColor(colors.primary) : UI.Player.getPrimaryColorValueAsHex(owner),
    secondaryColor: colors ? packCountryColor(colors.secondary) : UI.Player.getSecondaryColorValueAsHex(owner) };
}
export function syncSubjectTerritoryColors() {
  const culture = LensManager.layers.get('fxs-culture-borders-layer');
  const cities = LensManager.layers.get('fxs-city-borders-layer');
  for (const layer of [culture, cities]) if (layer && !subjectBorderLayers.has(layer)) {
    const init = layer.initLayer;
    layer.initLayer = function (...args) {
      const result = init.apply(this, args);
      syncSubjectTerritoryColors();
      return result;
    };
  }
  if (cities && !subjectBorderLayers.has(cities)) {
    const create = cities.createBorderOverlay;
    cities.createBorderOverlay = function (plot, ...args) {
      const overlay = create.call(this, plot, ...args), location = GameplayMap.getLocationFromIndex(plot);
      const owner = GameplayMap.getOwner(location.x, location.y);
      if (overlay && Players.get(owner)?.isMajor) overlay.setDefaultStyle(subjectTerritoryStyle(owner));
      return overlay;
    };
    subjectBorderLayers.add(cities);
  }
  if (culture) subjectBorderLayers.add(culture);
  const styles = new Map(), identities = liveCountryColorIdentities();
  for (const subject of Players.getAliveMajorIds()) {
    const style = subjectTerritoryStyle(subject, identities);
    styles.set(subject, style);
    culture?.cultureBorderOverlay?.setGroupStyle(subject, style);
  }
  if (cities?.borderOverlayMap) for (const [plot, overlay] of cities.borderOverlayMap) {
    const location = GameplayMap.getLocationFromIndex(plot);
    const style = styles.get(GameplayMap.getOwner(location.x, location.y));
    if (style) overlay.setDefaultStyle(style);
  }
}
function reconcile() { reconcilePlayer(local()); }
function settleSubjectBonds() {
  if (Configuration.getGame().isNetworkMultiplayer) return;
  const actors = new Set();
  for (const subject of Players.getAliveMajorIds()) {
    const lord = overlordOf(subject);
    if (lord !== null) { actors.add(lord); actors.add(subject); }
  }
  for (const actor of actors) reconcilePlayer(actor, true);
}
const subjectStatusPanels = new Set();
function fitDiplomacyActionFooter(panel) {
  const slot = panel.majorActionsSlot;
  if (!slot || !panel.Root || panel.anthroFooterStyle) return;
  slot.classList.add('anthro-diplomacy-action-footer');
  Object.assign(slot.style, { display: 'flex', flexWrap: 'wrap', width: '100%', maxWidth: '100%',
    height: 'auto', flexShrink: '0', justifyContent: 'center', alignSelf: 'stretch', padding: '0 0.5rem 0.75rem' });
  const style = document.createElement('style');
  style.textContent = '.anthro-diplomacy-action-footer > fxs-button {' +
    'flex:1 1 12rem;width:auto;min-width:0;max-width:100%;margin-right:0.25rem;margin-left:0.25rem;' +
    'height:auto;min-height:2rem;white-space:normal;box-sizing:border-box;}';
  panel.Root.appendChild(style);
  panel.anthroFooterStyle = style;
}
function syncDiplomacySubjectStatus(panel, playerID) {
  fitDiplomacyActionFooter(panel);
  const lord = overlordOf(playerID), header = panel.mementosHeaderElement;
  if (!header?.parentElement) return;
  if (!panel.anthroSubjectStatus) {
    const status = document.createElement('div'), label = document.createElement('span');
    status.classList.add('anthro-subject-status', 'flex', 'items-center', 'justify-center', 'font-title-sm',
      'text-secondary', 'border', 'border-secondary', 'p-2', 'mb-2');
    const seal = document.createElement('span');
    seal.classList.add('mr-2'); seal.innerHTML = uiGlyph('treaty');
    status.appendChild(seal); status.appendChild(label); header.parentElement.appendChild(status);
    panel.anthroSubjectStatus = status; panel.anthroSubjectStatusLabel = label;
  }
  panel.anthroSubjectStatus.classList.toggle('hidden', lord === null);
  if (lord !== null) panel.anthroSubjectStatusLabel.textContent =
    Locale.compose('LOC_ANTHRO_SUBJUGATION_SUBJECT_OF', Locale.compose(Players.get(lord).civilizationFullName));
}
const actionsPrototype = DiplomacyActionPanel.prototype;
const renderActions = actionsPrototype.render;
actionsPrototype.render = function (...args) {
  this.anthroFooterStyle = null;
  const result = renderActions.apply(this, args);
  fitDiplomacyActionFooter(this);
  return result;
};
const updateSelectedPlayer = actionsPrototype.updateSelectedPlayerElements;
actionsPrototype.updateSelectedPlayerElements = function (playerID, ...args) {
  const result = updateSelectedPlayer.call(this, playerID, ...args);
  subjectStatusPanels.add(this);
  syncDiplomacySubjectStatus(this, playerID);
  return result;
};
const detachActions = actionsPrototype.onDetach;
actionsPrototype.onDetach = function (...args) {
  subjectStatusPanels.delete(this);
  return detachActions.apply(this, args);
};
engine.on('DiplomacyEventResponse', recordResponse);
engine.on('LocalPlayerTurnBegin', reconcile);
engine.on('LocalPlayerTurnBegin', () => grantSubjectTribute(local()));
engine.on('LocalPlayerTurnBegin', syncSubjectTerritoryColors);
engine.on('GameStarted', syncSubjectTerritoryColors);
engine.on('LoadComplete', syncSubjectTerritoryColors);
engine.on('GameCoreEventPlaybackComplete', settleSubjectBonds);
engine.on('LoadComplete', settleSubjectBonds);
if (typeof window !== 'undefined') window.addEventListener('anthroprocenia-subjugation-changed', () => {
  syncSubjectTerritoryColors();
  settleSubjectBonds();
  DiplomacyManager.populateDiplomacyActions();
  for (const panel of subjectStatusPanels) {
    syncDiplomacySubjectStatus(panel, DiplomacyManager.selectedPlayerID);
    panel.populateAvailableActions();
  }
});
syncSubjectTerritoryColors();
engine.on('PlayerTurnActivated', data => {
  grantSubjectTribute(data.player);
  if (Configuration.getGame().isNetworkMultiplayer || Players.get(data.player)?.isHuman !== false) return;
  reconcilePlayer(data.player);
  proposeAiSubjugations(data.player);
});
engine.on('DiplomacyDeclareWar', ({ actingPlayer, reactingPlayer }) => {
  if (Configuration.getGame().isNetworkMultiplayer) return;
  for (const subject of Players.getAliveMajorIds()) {
    const lord = overlordOf(subject);
    if (lord !== null && (actingPlayer === lord || reactingPlayer === lord)) {
      joinIfOwed(subject, lord, actingPlayer === lord ? reactingPlayer : actingPlayer);
    }
  }
});

