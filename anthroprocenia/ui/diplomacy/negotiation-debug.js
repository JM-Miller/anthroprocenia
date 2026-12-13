const debugKey = () => Database.makeHash('AnthroNegotiationDebug_v1');

export function negotiationDebugEnabled() {
  return !Configuration.getGame().isNetworkMultiplayer &&
    typeof GameTutorial !== 'undefined' && GameTutorial.getProperty(debugKey()) === true;
}

export function syncNegotiationDebugButton(container, document) {
  if (Configuration.getGame().isNetworkMultiplayer) return;
  let button = container.querySelector('#anthroprocenia-negotiation-debug');
  if (!button) {
    button = document.createElement('fxs-button');
    button.id = 'anthroprocenia-negotiation-debug';
    button.style.cssText = 'position:fixed;bottom:1rem;left:1rem;min-width:12rem;pointer-events:auto;';
    button.classList.add('border', 'border-secondary', 'font-title-sm');
    const seal = document.createElement('span');
    seal.classList.add('absolute', 'left-2', 'self-center', 'size-6', 'pointer-events-none');
    seal.innerHTML = uiGlyph('treaty');
    button.appendChild(seal);
    button.setAttribute('data-tooltip-content', 'LOC_ANTHRO_DEBUG_HELP');
    button.addEventListener('action-activate', () => {
      const enabled = !negotiationDebugEnabled();
      GameTutorial.setProperty(debugKey(), enabled);
      if (negotiationDebugEnabled() !== enabled) throw new Error('Negotiation debug setting could not be saved.');
      button.setAttribute('caption', enabled ? 'LOC_ANTHRO_DEBUG_DISABLE' : 'LOC_ANTHRO_DEBUG_ENABLE');
    });
    container.appendChild(button);
  }
  button.setAttribute('caption', negotiationDebugEnabled() ? 'LOC_ANTHRO_DEBUG_DISABLE' : 'LOC_ANTHRO_DEBUG_ENABLE');
  return button;
}
import { uiGlyph } from '../map/anthroprocenia-ui.js';

