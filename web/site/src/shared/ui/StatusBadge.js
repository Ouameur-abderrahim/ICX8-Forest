import { el } from '../utils/dom.js';
import { icon } from './icons.js';

/** @typedef {'neutral' | 'info' | 'success' | 'warning' | 'danger'} Tone */

/**
 * Badge d'état : couleur + icône + texte (la couleur n'est jamais la seule information).
 * @param {{ label: string, tone?: Tone, iconName?: string, live?: boolean }} options
 *   `live` annonce les changements aux lecteurs d'écran.
 * @returns {HTMLElement & { update: (label: string, tone?: Tone, iconName?: string) => void }}
 */
export function createStatusBadge({ label, tone = 'neutral', iconName = 'info', live = false }) {
  const text = el('span', { text: label });
  const badge = el('span', { className: `badge badge--${tone}`, role: live ? 'status' : undefined }, [icon(iconName), text]);
  return Object.assign(badge, {
    update(nextLabel, nextTone = tone, nextIcon = iconName) {
      badge.className = `badge badge--${nextTone}`;
      badge.firstElementChild.replaceWith(icon(nextIcon));
      text.textContent = nextLabel;
    }
  });
}
