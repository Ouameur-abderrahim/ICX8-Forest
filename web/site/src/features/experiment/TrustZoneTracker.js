import { EXPERIMENT } from '../../config/experiment.js';

export const ZONE = Object.freeze({ inside: 'inside', slowdown: 'slowdown', outside: 'outside' });
export const ROBOT_COMMAND = Object.freeze({ advance: 'advance', slow: 'slow', stop: 'stop' });

/**
 * Zone de confiance autour du robot, avec hystérésis.
 *
 * - distance ≤ 10 m          : intérieur, le robot avance ;
 * - 10 m < distance ≤ 10,5 m : ralentissement (l'utilisateur est encore « intérieur ») ;
 * - distance > 10,5 m        : extérieur, le robot s'arrête, une sortie est comptée ;
 * - retour à ≤ 10 m          : intérieur de nouveau, le robot reprend.
 *
 * Une fois dehors, l'utilisateur doit revenir sous 10 m pour réarmer le compteur :
 * osciller autour de 10,5 m ne compte qu'une seule sortie.
 * Le même algorithme est implémenté côté Unity (TrustZoneTracker.cs).
 */
export class TrustZoneTracker {
  #radius;
  #stop;
  #outside = false;
  #exitCount = 0;
  #onExit;

  /**
   * @param {object} [options]
   * @param {number} [options.radiusMeters]
   * @param {number} [options.stopMeters]
   * @param {(exitCount: number) => void} [options.onExit]
   */
  constructor({
    radiusMeters = EXPERIMENT.trustZone.radiusMeters,
    stopMeters = EXPERIMENT.trustZone.stopMeters,
    onExit
  } = {}) {
    if (!(stopMeters > radiusMeters)) throw new RangeError('stopMeters doit être supérieur à radiusMeters.');
    this.#radius = radiusMeters;
    this.#stop = stopMeters;
    this.#onExit = onExit;
  }

  get exitCount() {
    return this.#exitCount;
  }

  get isOutside() {
    return this.#outside;
  }

  /**
   * Met à jour l'état à partir de la distance robot–utilisateur.
   * @param {number} distance Distance au sol en mètres.
   * @returns {{ zone: string, command: string, exited: boolean }}
   */
  update(distance) {
    let exited = false;
    if (!this.#outside && distance > this.#stop) exited = this.registerTrustZoneExit();
    else if (this.#outside && distance <= this.#radius) this.#outside = false;

    const zone = this.#outside ? ZONE.outside : distance > this.#radius ? ZONE.slowdown : ZONE.inside;
    const command = zone === ZONE.outside ? ROBOT_COMMAND.stop
      : zone === ZONE.slowdown ? ROBOT_COMMAND.slow : ROBOT_COMMAND.advance;
    return { zone, command, exited };
  }

  /**
   * Enregistre une sortie de la zone de confiance.
   * Une sortie est comptée uniquement lors du passage inside vers outside.
   * @returns {boolean} `true` si la sortie a été comptée, `false` si l'utilisateur était déjà dehors.
   */
  registerTrustZoneExit() {
    if (this.#outside) return false;
    this.#outside = true;
    this.#exitCount += 1;
    this.#onExit?.(this.#exitCount);
    return true;
  }

  reset() {
    this.#outside = false;
    this.#exitCount = 0;
  }
}
