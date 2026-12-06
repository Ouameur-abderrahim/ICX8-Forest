import { el } from '../utils/dom.js';
import { icon } from './icons.js';

/**
 * Bouton accessible (élément <button> natif : Entrée et Espace fonctionnent sans script).
 * @param {object} options
 * @param {string} options.label Intitulé visible et explicite.
 * @param {'primary' | 'secondary' | 'ghost' | 'danger'} [options.variant]
 * @param {string} [options.iconName]
 * @param {(event: MouseEvent) => void} [options.onClick]
 * @param {string} [options.ariaLabel] Seulement si l'intitulé visible ne suffit pas.
 * @param {'button' | 'submit'} [options.type]
 * @returns {HTMLButtonElement}
 */
export function createButton({ label, variant = 'primary', iconName, onClick, ariaLabel, type = 'button' }) {
  return /** @type {HTMLButtonElement} */ (el('button', {
    type,
    className: `button button--${variant}`,
    'aria-label': ariaLabel,
    onClick
  }, [iconName ? icon(iconName) : null, el('span', { text: label })]));
}
