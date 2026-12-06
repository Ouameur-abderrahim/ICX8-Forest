export const TIMER_STATES = Object.freeze({ idle: 'idle', running: 'running', paused: 'paused', stopped: 'stopped' });

/**
 * Chronomètre monotone de l'expérience.
 * Une pause gèle le temps sans le remettre à zéro ; un chronomètre arrêté ne redémarre pas.
 * L'horloge est injectable pour les tests.
 */
export class GameTimer {
  #now;
  #state = TIMER_STATES.idle;
  #accumulated = 0;
  #segmentStart = 0;

  /** @param {{ now?: () => number }} [options] Horloge en millisecondes (monotone de préférence). */
  constructor({ now = () => performance.now() } = {}) {
    this.#now = now;
  }

  get state() {
    return this.#state;
  }

  get isRunning() {
    return this.#state === TIMER_STATES.running;
  }

  /** Temps écoulé en millisecondes, pauses exclues. */
  get elapsedMs() {
    return this.#accumulated + (this.isRunning ? this.#now() - this.#segmentStart : 0);
  }

  get elapsedSeconds() {
    return this.elapsedMs / 1000;
  }

  /** Démarre le chronomètre. Sans effet s'il a déjà démarré. @returns {boolean} */
  start() {
    if (this.#state !== TIMER_STATES.idle) return false;
    this.#run();
    return true;
  }

  /** @returns {boolean} */
  pause() {
    if (!this.isRunning) return false;
    this.#accumulated = this.elapsedMs;
    this.#state = TIMER_STATES.paused;
    return true;
  }

  /** @returns {boolean} */
  resume() {
    if (this.#state !== TIMER_STATES.paused) return false;
    this.#run();
    return true;
  }

  /**
   * Arrête définitivement le chronomètre.
   * @returns {number} Temps final en millisecondes.
   */
  stop() {
    if (this.#state === TIMER_STATES.running || this.#state === TIMER_STATES.paused) {
      this.#accumulated = this.elapsedMs;
      this.#state = TIMER_STATES.stopped;
    }
    return this.#accumulated;
  }

  #run() {
    this.#segmentStart = this.#now();
    this.#state = TIMER_STATES.running;
  }
}
