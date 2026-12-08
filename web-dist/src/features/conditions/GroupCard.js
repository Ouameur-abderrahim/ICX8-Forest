import { el } from '../../shared/utils/dom.js';
import { createButton } from '../../shared/ui/Button.js';
import { icon, LIGHT_MODE_ICON } from '../../shared/ui/icons.js';

/**
 * Pastilles décrivant les couleurs autorisées d'un groupe, chacune avec son nom en toutes lettres.
 * @param {ReturnType<typeof import('../../config/groups.js').getGroup>} group
 */
function lightSwatches(group) {
  if (!group.robotLightEnabled) return el('p', { className: 'group-card__light-note', text: 'Aucune lumière sur le robot' });
  const names = new Map(Object.values(group.signals).filter((s) => s.color).map((s) => [s.color, s.colorName]));
  return el('ul', { className: 'swatches', 'aria-label': 'Couleurs utilisées' },
    [...names].map(([color, name]) => el('li', { className: 'swatch' }, [
      el('span', { className: 'swatch__dot', style: `--swatch:${color}`, 'aria-hidden': 'true' }),
      el('span', { text: name })
    ])));
}

/**
 * Carte de lancement d'une condition expérimentale.
 * @param {object} options
 * @param {NonNullable<ReturnType<typeof import('../../config/groups.js').getGroup>>} options.group
 * @param {(groupId: string) => void} options.onLaunch
 * @returns {HTMLElement}
 */
export function createGroupCard({ group, onLaunch }) {
  const titleId = `group-${group.id}-title`;
  return el('article', { className: `group-card group-card--${group.id.toLowerCase()}`, 'aria-labelledby': titleId }, [
    el('div', { className: 'group-card__header' }, [
      el('span', { className: 'group-card__icon' }, [icon(LIGHT_MODE_ICON[group.lightMode])]),
      el('span', { className: 'group-card__code', text: group.id })
    ]),
    el('h3', { id: titleId, className: 'group-card__title', text: group.label }),
    el('p', { className: 'group-card__subtitle', text: group.title }),
    el('p', { className: 'group-card__description', text: group.cardDescription }),
    lightSwatches(group),
    createButton({ label: `Préparer la visite ${group.id}`, iconName: 'play', onClick: () => onLaunch(group.id) })
  ]);
}
