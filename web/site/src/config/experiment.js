/**
 * Paramètres communs aux trois conditions. Ce fichier ne dépend d'aucun groupe :
 * c'est la garantie que G1, G2 et G3 partagent exactement le même protocole.
 *
 * Les valeurs du robot reflètent `Assets/ForestExperience/ForestExperienceSettings.asset`
 * (source de vérité côté Unity) ; elles servent ici à l'affichage, à la simulation et aux tests.
 */
import { deepFreeze } from '../shared/utils/deepFreeze.js';

export const EXPERIMENT = deepFreeze({
  name: 'Forest Guide XR',
  version: '0.3.0',
  sessionCodePrefix: 'FGR',

  trustZone: {
    /** À cette distance ou moins, l'utilisateur est dans la zone : le robot avance. */
    radiusMeters: 10,
    /** Au-delà, l'utilisateur est sorti : le robot s'arrête. Entre les deux, il ralentit. */
    stopMeters: 10.5
  },

  robot: {
    /** Écart maximal de guidage : le robot ne s'éloigne jamais à plus de 5 m devant le visiteur (ExperienceSettings.followDistance). */
    followMeters: 5,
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
