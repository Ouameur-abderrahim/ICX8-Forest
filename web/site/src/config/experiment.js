/**
 * Paramètres communs aux trois conditions. Ce fichier ne dépend d'aucun groupe :
 * c'est la garantie que G1, G2 et G3 partagent exactement le même protocole.
 *
 * Les valeurs du robot reflètent `Assets/ForestExperience/ForestExperienceSettings.asset`
 * (source de vérité côté Unity) ; elles servent ici à l'affichage, à la simulation et aux tests.
 */
import { deepFreeze } from '../utils/deepFreeze.js';

export const EXPERIMENT = deepFreeze({
  name: 'Forest Guide XR',
  version: '0.2.0',
  sessionCodePrefix: 'FGR',

  trustZone: {
    /** À cette distance ou moins, l'utilisateur est dans la zone : le robot avance. */
    radiusMeters: 3,
    /** Au-delà, l'utilisateur est sorti : le robot s'arrête. Entre les deux, il ralentit. */
    stopMeters: 3.5
  },

  robot: {
    /** Écart de guidage : au-delà, le robot ralentit pour rester à environ 2 m devant, en vue (ExperienceSettings.followDistance). */
    followMeters: 2,
    normalSpeed: 1.8,
    slowSpeed: 0.8
  },

  timeline: {
    explorationSeconds: 30,
    duskSeconds: 30
  },

  /** Champs exportés pour chaque session, dans cet ordre (JSON et CSV). */
  resultFields: [
    'sessionId',
    'sessionCode',
    'group',
    'lightMode',
    'startedAt',
    'endedAt',
    'totalDurationSeconds',
    'trustZoneExitCount',
    'completed'
  ]
});
