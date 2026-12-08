import { deepFreeze } from './deepFreeze.js';

/** Clés de stockage navigateur, préfixées pour ne pas entrer en collision avec Unity. */
export const STORAGE_KEYS = deepFreeze({
  activeGroup: 'forestGuide.activeGroup',
  results: 'forestGuide.results',
  sessionCounter: 'forestGuide.sessionCounter'
});

/** Événements échangés sur l'EventBus de la page d'expérience. */
export const EVENTS = deepFreeze({
  unityProgress: 'unity:progress',
  unityReady: 'unity:ready',
  unityError: 'unity:error',
  unityWarning: 'unity:warning',
  bridgeReady: 'unity:bridge-ready',
  playerDistance: 'robot:player-distance',
  trustZoneChanged: 'robot:trust-zone-changed',
  experimentStarted: 'experiment:started',
  experimentCompleted: 'experiment:completed',
  trustZoneExit: 'experiment:trust-zone-exit',
  robotStateChanged: 'robot:state-changed',
  sessionStateChanged: 'session:state-changed',
  sessionUpdated: 'session:updated'
});

/** États du cycle de vie d'une session expérimentale. */
export const SESSION_STATES = deepFreeze({
  idle: 'idle',
  loading: 'loading',
  ready: 'ready',
  running: 'running',
  completed: 'completed',
  error: 'error'
});

/** États sémantiques de la signalisation du robot (indépendants du groupe). */
export const ROBOT_SIGNAL = deepFreeze({
  off: 'off',
  guiding: 'guiding',
  waiting: 'waiting',
  outside: 'outside',
  success: 'success'
});

/**
 * Correspondance entre les états moteurs du robot Unity (enum RobotMotionState)
 * et l'état de signalisation affiché par la lumière.
 */
export const ROBOT_STATE_TO_SIGNAL = deepFreeze({
  Hidden: ROBOT_SIGNAL.off,
  Approaching: ROBOT_SIGNAL.guiding,
  Orbiting: ROBOT_SIGNAL.guiding,
  Guiding: ROBOT_SIGNAL.guiding,
  Attention: ROBOT_SIGNAL.waiting,
  Waiting: ROBOT_SIGNAL.waiting,
  Crossroad: ROBOT_SIGNAL.waiting,
  Lost: ROBOT_SIGNAL.outside,
  Success: ROBOT_SIGNAL.success
});
