/**
 * Accès JSON sécurisé à localStorage / sessionStorage.
 * Si le stockage est indisponible (navigation privée stricte, quota), bascule en mémoire
 * pour que l'expérience continue ; `persistent` permet de prévenir le facilitateur.
 */
export class StorageService {
  #storage;
  #memory = new Map();
  persistent;

  /**
   * @param {Storage | undefined | null} storage Ex. `window.localStorage`.
   */
  constructor(storage) {
    this.#storage = StorageService.#probe(storage) ? storage : null;
    this.persistent = this.#storage !== null;
  }

  static #probe(storage) {
    try {
      const key = '__forestGuide_probe__';
      storage.setItem(key, '1');
      storage.removeItem(key);
      return true;
    } catch {
      return false;
    }
  }

  /**
   * @template T
   * @param {string} key
   * @param {T} fallback Valeur retournée si la clé est absente ou illisible.
   * @returns {T}
   */
  get(key, fallback) {
    const raw = this.#storage ? this.#storage.getItem(key) : this.#memory.get(key);
    if (raw === null || raw === undefined) return fallback;
    try {
      return JSON.parse(raw);
    } catch {
      return fallback;
    }
  }

  /**
   * @param {string} key
   * @param {unknown} value
   * @returns {boolean} `false` si l'écriture a échoué (quota dépassé).
   */
  set(key, value) {
    const raw = JSON.stringify(value);
    try {
      if (this.#storage) this.#storage.setItem(key, raw);
      else this.#memory.set(key, raw);
      return true;
    } catch (error) {
      console.error(`[Storage] Écriture impossible : ${key}`, error);
      return false;
    }
  }

  /** @param {string} key */
  remove(key) {
    if (this.#storage) this.#storage.removeItem(key);
    else this.#memory.delete(key);
  }
}
