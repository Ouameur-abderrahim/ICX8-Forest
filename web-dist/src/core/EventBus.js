/**
 * Bus d'événements minimal : découple Unity, la session et l'interface.
 */
export class EventBus {
  /** @type {Map<string, Set<Function>>} */
  #listeners = new Map();

  /**
   * Abonne une fonction à un événement.
   * @param {string} type
   * @param {(payload: any) => void} listener
   * @returns {() => void} Fonction de désabonnement.
   */
  on(type, listener) {
    if (!this.#listeners.has(type)) this.#listeners.set(type, new Set());
    this.#listeners.get(type).add(listener);
    return () => this.off(type, listener);
  }

  /**
   * @param {string} type
   * @param {(payload: any) => void} listener
   */
  off(type, listener) {
    this.#listeners.get(type)?.delete(listener);
  }

  /**
   * Diffuse un événement. Une erreur dans un abonné n'empêche pas les autres de s'exécuter.
   * @param {string} type
   * @param {any} [payload]
   */
  emit(type, payload) {
    for (const listener of [...(this.#listeners.get(type) ?? [])]) {
      try {
        listener(payload);
      } catch (error) {
        console.error(`[EventBus] Abonné à « ${type} » en échec`, error);
      }
    }
  }
}
