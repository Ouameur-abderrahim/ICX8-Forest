import { el } from '../utils/dom.js';
import { icon } from './icons.js';

const ICONS = { success: 'check', error: 'alert', info: 'info' };
let region = null;

function getRegion() {
  if (!region || !region.isConnected) {
    region = el('div', { className: 'toast-region', role: 'status', 'aria-live': 'polite' });
    document.body.append(region);
  }
  return region;
}

/**
 * Message éphémère annoncé aux lecteurs d'écran (région live polie).
 * @param {string} message
 * @param {{ tone?: 'success' | 'error' | 'info', duration?: number }} [options]
 */
export function showToast(message, { tone = 'info', duration = 4000 } = {}) {
  const toast = el('div', { className: `toast toast--${tone}` }, [icon(ICONS[tone]), el('span', { text: message })]);
  getRegion().append(toast);
  setTimeout(() => toast.remove(), duration);
}
