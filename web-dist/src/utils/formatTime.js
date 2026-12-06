const pad = (value) => String(value).padStart(2, '0');

/**
 * Formate une durée pour l'écran de résultats : « 04 min 37 s ».
 * @param {number} totalSeconds
 * @returns {string}
 */
export function formatDuration(totalSeconds) {
  const seconds = Math.max(0, Math.floor(Number(totalSeconds) || 0));
  return `${pad(Math.floor(seconds / 60))} min ${pad(seconds % 60)} s`;
}

/**
 * Formate une durée en millisecondes pour un chronomètre : « 04:37 ».
 * @param {number} milliseconds
 * @returns {string}
 */
export function formatClock(milliseconds) {
  const seconds = Math.max(0, Math.floor((Number(milliseconds) || 0) / 1000));
  return `${pad(Math.floor(seconds / 60))}:${pad(seconds % 60)}`;
}

/**
 * Date lisible en français, ou tiret si absente.
 * @param {string | null | undefined} iso
 * @returns {string}
 */
export function formatDateTime(iso) {
  if (!iso) return '—';
  const date = new Date(iso);
  return Number.isNaN(date.getTime())
    ? '—'
    : date.toLocaleString('fr-FR', { dateStyle: 'short', timeStyle: 'medium' });
}
