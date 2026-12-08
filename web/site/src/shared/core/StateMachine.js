/**
 * Machine à états finis à transitions déclarées : toute transition non prévue est refusée.
 */
export class StateMachine {
  #state;
  #transitions;
  #onChange;

  /**
   * @param {object} options
   * @param {string} options.initial État de départ.
   * @param {Record<string, string[]>} options.transitions États atteignables depuis chaque état.
   * @param {(next: string, previous: string) => void} [options.onChange]
   */
  constructor({ initial, transitions, onChange }) {
    if (!Object.hasOwn(transitions, initial)) throw new Error(`État initial inconnu : ${initial}`);
    this.#state = initial;
    this.#transitions = transitions;
    this.#onChange = onChange;
  }

  get state() {
    return this.#state;
  }

  /**
   * @param {string} next
   * @returns {boolean}
   */
  can(next) {
    return this.#transitions[this.#state]?.includes(next) ?? false;
  }

  /**
   * Passe à l'état demandé s'il est autorisé.
   * @param {string} next
   * @returns {boolean} `true` si la transition a eu lieu.
   */
  transition(next) {
    if (!this.can(next)) return false;
    const previous = this.#state;
    this.#state = next;
    this.#onChange?.(next, previous);
    return true;
  }
}
