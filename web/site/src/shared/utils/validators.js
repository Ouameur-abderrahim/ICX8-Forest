import { GROUP_IDS } from '../../config/groups.js';

/**
 * Valide le paramètre d'URL `group`. Tolère la casse et les espaces, refuse tout le reste.
 * @param {unknown} value
 * @returns {'G1' | 'G2' | 'G3' | null}
 */
export function parseGroupId(value) {
  if (typeof value !== 'string') return null;
  const id = value.trim().toUpperCase();
  return GROUP_IDS.includes(id) ? /** @type {'G1'|'G2'|'G3'} */ (id) : null;
}

/**
 * Vérifie qu'un objet lu depuis le stockage a bien la forme d'un résultat de session.
 * @param {unknown} value
 * @returns {boolean}
 */
export function isSessionResult(value) {
  if (!value || typeof value !== 'object') return false;
  const session = /** @type {Record<string, unknown>} */ (value);
  return typeof session.sessionId === 'string'
    && parseGroupId(session.group) !== null
    && Number.isFinite(session.totalDurationSeconds)
    && Number.isInteger(session.trustZoneExitCount)
    && typeof session.completed === 'boolean';
}

/**
 * Convertit une valeur reçue de Unity (chaîne ou nombre) en distance finie et positive.
 * @param {unknown} value
 * @returns {number | null}
 */
export function parseDistance(value) {
  const distance = typeof value === 'string' ? Number.parseFloat(value) : value;
  return typeof distance === 'number' && Number.isFinite(distance) && distance >= 0 ? distance : null;
}
