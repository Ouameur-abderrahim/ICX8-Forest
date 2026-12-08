import { getGroup } from '../../config/groups.js';
import { StateMachine } from '../../shared/core/StateMachine.js';
import { EVENTS, SESSION_STATES as S } from '../../shared/utils/constants.js';
import { GameTimer } from './GameTimer.js';

const TRANSITIONS = {
  [S.idle]: [S.loading, S.ready, S.error],
  [S.loading]: [S.ready, S.error],
  [S.ready]: [S.running, S.error],
  [S.running]: [S.completed, S.error],
  [S.completed]: [],
  [S.error]: []
};

/** @returns {string} */
function createSessionId() {
  if (globalThis.crypto?.randomUUID) return globalThis.crypto.randomUUID();
  const bytes = globalThis.crypto.getRandomValues(new Uint8Array(16));
  bytes[6] = (bytes[6] & 0x0f) | 0x40;
  bytes[8] = (bytes[8] & 0x3f) | 0x80;
  const hex = [...bytes].map((b) => b.toString(16).padStart(2, '0')).join('');
  return `${hex.slice(0, 8)}-${hex.slice(8, 12)}-${hex.slice(12, 16)}-${hex.slice(16, 20)}-${hex.slice(20)}`;
}

/**
 * Une passation : groupe, cycle de vie, chronomètre et compteur de sorties.
 * Les mesures sont identiques pour G1, G2 et G3 : seul le libellé du mode lumineux change.
 */
export class ExperimentSession {
  #bus;
  #machine;
  #timer;
  #clock;
  #data;

  /**
   * @param {object} options
   * @param {string} options.groupId
   * @param {string} options.sessionCode Code lisible (ResultsManager.nextSessionCode).
   * @param {import('../../shared/core/EventBus.js').EventBus} [options.bus]
   * @param {() => number} [options.monotonicNow] Horloge du chronomètre (tests).
   * @param {() => Date} [options.wallClock] Horloge des dates ISO (tests).
   */
  constructor({ groupId, sessionCode, bus, monotonicNow, wallClock = () => new Date(), participant = null }) {
    const group = getGroup(groupId);
    if (!group) throw new RangeError(`Groupe inconnu : ${groupId}`);
    this.#bus = bus;
    this.#clock = wallClock;
    this.#timer = new GameTimer(monotonicNow ? { now: monotonicNow } : undefined);
    this.#machine = new StateMachine({
      initial: S.idle,
      transitions: TRANSITIONS,
      onChange: (state, previous) => this.#bus?.emit(EVENTS.sessionStateChanged, { state, previous })
    });
    this.#data = {
      ...participant,
      sessionId: participant?.sessionId ?? createSessionId(),
      sessionCode,
      group: group.id,
      lightMode: group.lightMode,
      startedAt: null,
      endedAt: null,
      totalDurationSeconds: 0,
      trustZoneExitCount: 0,
      completed: false
    };
  }

  get state() {
    return this.#machine.state;
  }

  get elapsedMs() {
    return this.#timer.elapsedMs;
  }

  get trustZoneExitCount() {
    return this.#data.trustZoneExitCount;
  }

  markLoading() {
    return this.#machine.transition(S.loading);
  }

  markReady() {
    return this.#machine.transition(S.ready);
  }

  /**
   * Démarre la mesure lorsque l'expérience commence réellement (signal Unity ou facilitateur).
   * @returns {boolean} `false` si la session n'était pas prête ou déjà démarrée.
   */
  start() {
    if (!this.#machine.transition(S.running)) return false;
    this.#timer.start();
    this.#data.startedAt = this.#clock().toISOString();
    this.#emitUpdate();
    return true;
  }

  /**
   * Compte une sortie de zone. Avec `reportedCount` (compteur cumulé fourni par Unity),
   * l'opération est idempotente : un même événement reçu deux fois ne compte qu'une fois.
   * @param {number} [reportedCount]
   * @returns {boolean} `true` si le compteur a changé.
   */
  recordTrustZoneExit(reportedCount) {
    if (this.state !== S.running) return false;
    const previous = this.#data.trustZoneExitCount;
    this.#data.trustZoneExitCount = Number.isInteger(reportedCount) && reportedCount >= 0
      ? Math.max(previous, reportedCount)
      : previous + 1;
    if (this.#data.trustZoneExitCount === previous) return false;
    this.#emitUpdate();
    return true;
  }

  pause() {
    return this.#timer.pause();
  }

  resume() {
    return this.#timer.resume();
  }

  /**
   * Termine la session et fige les mesures.
   * @param {{ exitFound?: boolean }} [options] `exitFound` : l'utilisateur a atteint la sortie.
   * @returns {object | null} Résultat final, ou `null` si la session n'était pas en cours.
   */
  complete({ exitFound = true } = {}) {
    if (!this.#machine.transition(S.completed)) return null;
    const elapsed = this.#timer.stop();
    Object.assign(this.#data, {
      endedAt: this.#clock().toISOString(),
      totalDurationSeconds: Math.round(elapsed / 100) / 10,
      completed: Boolean(exitFound)
    });
    this.#emitUpdate();
    return this.toResult();
  }

  /** @param {string} message */
  fail(message) {
    this.#timer.stop();
    if (this.#machine.transition(S.error)) this.#bus?.emit(EVENTS.unityError, { message });
  }

  /** Copie des données de session (forme du protocole). */
  toResult() {
    return { ...this.#data, totalDurationSeconds: this.state === S.completed
      ? this.#data.totalDurationSeconds
      : Math.round(this.#timer.elapsedMs / 100) / 10 };
  }

  #emitUpdate() {
    this.#bus?.emit(EVENTS.sessionUpdated, this.toResult());
  }
}
