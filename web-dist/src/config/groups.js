/**
 * Conditions expérimentales G1, G2 et G3.
 *
 * Seule la signalisation lumineuse du robot varie d'un groupe à l'autre.
 * Trajectoire, vitesses, zone de confiance, sons, durée, carrefours et données
 * enregistrées sont définis une seule fois dans `experiment.js` et partagés.
 */
import { deepFreeze } from '../shared/utils/deepFreeze.js';
import { ROBOT_SIGNAL, ROBOT_STATE_TO_SIGNAL } from '../shared/utils/constants.js';

export const LIGHT_COLORS = deepFreeze({
  white: '#FFFFFF',
  green: '#42CF83',
  orange: '#F3BB3F',
  red: '#E85C5C'
});

/** @typedef {'off' | 'steady' | 'pulse' | 'blink'} LightPattern */
/** @typedef {{ color: string | null, colorName: string, pattern: LightPattern, label: string }} LightSignal */

const OFF = { color: null, colorName: 'aucune', pattern: 'off', label: 'Lumière éteinte' };

const COLOR_NAMES = { white: 'blanc', green: 'vert', orange: 'orange', red: 'rouge' };

const light = (color, pattern, label) => ({ color: LIGHT_COLORS[color], colorName: COLOR_NAMES[color], pattern, label });

export const GROUPS = deepFreeze({
  G1: {
    id: 'G1',
    label: 'Groupe 1',
    title: 'Sans lumière',
    lightMode: 'none',
    description: 'Sans retour lumineux',
    cardDescription: 'Condition basée sur le mouvement et le retour sonore du robot.',
    robotLightEnabled: false,
    allowedColors: [],
    signals: {
      [ROBOT_SIGNAL.off]: OFF,
      [ROBOT_SIGNAL.guiding]: OFF,
      [ROBOT_SIGNAL.waiting]: OFF,
      [ROBOT_SIGNAL.outside]: OFF,
      [ROBOT_SIGNAL.success]: OFF
    }
  },
  G2: {
    id: 'G2',
    label: 'Groupe 2',
    title: 'Lumière blanche',
    lightMode: 'white',
    description: 'Lumière blanche',
    cardDescription: 'Condition avec un retour lumineux blanc, continu ou clignotant.',
    robotLightEnabled: true,
    allowedColors: [LIGHT_COLORS.white],
    signals: {
      [ROBOT_SIGNAL.off]: OFF,
      [ROBOT_SIGNAL.guiding]: light('white', 'steady', 'Blanc continu'),
      [ROBOT_SIGNAL.waiting]: light('white', 'pulse', 'Blanc pulsé'),
      [ROBOT_SIGNAL.outside]: light('white', 'blink', 'Blanc clignotant'),
      [ROBOT_SIGNAL.success]: light('white', 'steady', 'Blanc continu')
    }
  },
  G3: {
    id: 'G3',
    label: 'Groupe 3',
    title: 'Lumière colorée',
    lightMode: 'colored',
    description: 'Lumière colorée',
    cardDescription: 'Condition avec un code lumineux vert, orange et rouge.',
    robotLightEnabled: true,
    allowedColors: [LIGHT_COLORS.green, LIGHT_COLORS.orange, LIGHT_COLORS.red],
    signals: {
      [ROBOT_SIGNAL.off]: OFF,
      [ROBOT_SIGNAL.guiding]: light('green', 'steady', 'Vert : déplacement normal'),
      [ROBOT_SIGNAL.waiting]: light('orange', 'pulse', 'Orange : attente ou rappel'),
      [ROBOT_SIGNAL.outside]: light('red', 'blink', 'Rouge : hors zone de confiance'),
      [ROBOT_SIGNAL.success]: light('green', 'steady', 'Vert : sortie trouvée')
    }
  }
});

export const GROUP_IDS = Object.freeze(Object.keys(GROUPS));

/**
 * Retourne la configuration d'un groupe.
 * @param {string} groupId
 * @returns {typeof GROUPS[keyof typeof GROUPS] | null}
 */
export function getGroup(groupId) {
  return Object.hasOwn(GROUPS, groupId) ? GROUPS[groupId] : null;
}

/**
 * Signal lumineux qu'un groupe affiche pour un état moteur du robot Unity.
 * @param {string} groupId
 * @param {string} robotState Valeur de l'enum Unity RobotMotionState (ex. « Guiding »).
 * @returns {LightSignal}
 */
export function signalForRobotState(groupId, robotState) {
  const group = getGroup(groupId);
  const signal = ROBOT_STATE_TO_SIGNAL[robotState] ?? ROBOT_SIGNAL.off;
  return group ? group.signals[signal] : OFF;
}
