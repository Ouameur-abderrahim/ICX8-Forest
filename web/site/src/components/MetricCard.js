import { el } from '../utils/dom.js';
import { icon } from './icons.js';

/**
 * Carte de mesure (libellé, valeur, précision facultative), en liste de définitions sémantique.
 * @param {{ label: string, value: string, hint?: string, iconName?: string }} options
 * @returns {HTMLElement & { setValue: (value: string) => void }}
 */
export function createMetricCard({ label, value, hint, iconName }) {
  const valueNode = el('dd', { className: 'metric__value', text: value });
  const card = el('div', { className: 'metric' }, [
    el('dt', { className: 'metric__label' }, [iconName ? icon(iconName) : null, el('span', { text: label })]),
    valueNode,
    hint ? el('dd', { className: 'metric__hint', text: hint }) : null
  ]);
  return Object.assign(card, {
    setValue(next) {
      valueNode.textContent = next;
    }
  });
}
