import { EXPERIMENT } from '../../config/experiment.js';
import { STORAGE_KEYS } from '../../shared/utils/constants.js';
import { isSessionResult } from '../../shared/utils/validators.js';

/**
 * Persistance des résultats de session dans localStorage (survit au rafraîchissement).
 */
export class ResultsManager {
  #storage;

  /** @param {import('../../shared/storage/StorageService.js').StorageService} storage */
  constructor(storage) {
    this.#storage = storage;
  }

  get persistent() {
    return this.#storage.persistent;
  }

  /** Sessions valides, de la plus ancienne à la plus récente. @returns {object[]} */
  list() {
    const value = this.#storage.get(STORAGE_KEYS.results, []);
    return Array.isArray(value) ? value.filter(isSessionResult) : [];
  }

  /**
   * Ajoute ou remplace une session (clé : sessionId).
   * @param {object} session
   * @returns {boolean}
   */
  save(session) {
    if (!isSessionResult(session)) throw new TypeError('Résultat de session invalide.');
    const others = this.list().filter((item) => item.sessionId !== session.sessionId);
    return this.#storage.set(STORAGE_KEYS.results, [...others, session]);
  }

  /** @param {string} sessionId */
  get(sessionId) {
    return this.list().find((item) => item.sessionId === sessionId) ?? null;
  }

  latest() {
    return this.list().at(-1) ?? null;
  }

  clear() {
    this.#storage.remove(STORAGE_KEYS.results);
  }

  /**
   * Code lisible et séquentiel pour le facilitateur : « FGR-2026-001 ».
   * @param {Date} [date]
   * @returns {string}
   */
  nextSessionCode(date = new Date()) {
    const year = date.getFullYear();
    const counter = this.#storage.get(STORAGE_KEYS.sessionCounter, {});
    const next = (counter.year === year ? counter.value : 0) + 1;
    this.#storage.set(STORAGE_KEYS.sessionCounter, { year, value: next });
    return `${EXPERIMENT.sessionCodePrefix}-${year}-${String(next).padStart(3, '0')}`;
  }
}
