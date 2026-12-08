import { BEFORE, AFTER, trustScore } from '../config/questionnaire.js';
import { EXPERIMENT } from '../config/experiment.js';
import { getGroup } from '../config/groups.js';
import { formatDuration } from './formatTime.js';

export const FIELDS = [...EXPERIMENT.resultFields, 'visitorName', 'studyVersion', 'questionnaireVersion', 'simulation', 'beforeSubmittedAt', 'afterSubmittedAt', ...BEFORE.map(([id]) => id), 'robot', 'context', ...AFTER.map(([id]) => id), 'decision', 'comments', 'trustScore'];
function flatten(session) {
  return { ...session, ...session.before?.answers, ...session.after?.answers, beforeSubmittedAt: session.before?.submittedAt, afterSubmittedAt: session.after?.submittedAt, trustScore: trustScore(session) };
}

/**
 * Sérialise une ou plusieurs sessions en JSON lisible.
 * @param {object | object[]} sessions
 * @returns {string}
 */
export function toJSON(sessions) {
  return JSON.stringify(sessions, null, 2) + '\n';
}

/**
 * Échappe une cellule CSV (RFC 4180) et neutralise les formules pour Excel/Sheets.
 * @param {unknown} value
 * @returns {string}
 */
export function csvCell(value) {
  let text = value === null || value === undefined ? '' : String(value);
  if (/^[=+\-@\t\r]/.test(text)) text = `'${text}`;
  return /[",\n\r;]/.test(text) ? `"${text.replace(/"/g, '""')}"` : text;
}

/**
 * Sérialise des sessions en CSV (une ligne par session, colonnes fixes).
 * @param {object[]} sessions
 * @returns {string}
 */
export function toCSV(sessions) {
  const rows = sessions.map(flatten).map((session) => FIELDS.map((field) => csvCell(session[field])).join(','));
  return [FIELDS.join(','), ...rows].join('\r\n') + '\r\n';
}

/**
 * Résumé texte d'une session, prêt à coller dans un e-mail ou un carnet de bord.
 * @param {object} session
 * @returns {string}
 */
export function toSummaryText(session) {
  const group = getGroup(session.group);
  return [
    'Forest Guide XR — Expérience terminée',
    `Session : ${session.sessionCode ?? session.sessionId}`,
    `Identifiant : ${session.sessionId}`,
    `Groupe : ${session.group} — ${group?.title ?? ''}`,
    `Mode lumineux : ${session.lightMode}`,
    `Temps total : ${formatDuration(session.totalDurationSeconds)}`,
    `Sorties de la zone de confiance : ${session.trustZoneExitCount}`,
    `Sortie trouvée : ${session.completed ? 'Oui' : 'Non'}`
  ].join('\n');
}

/**
 * Propose le téléchargement d'un fichier généré dans le navigateur.
 * @param {string} filename
 * @param {string} content
 * @param {string} mimeType
 */
export function downloadFile(filename, content, mimeType) {
  const url = URL.createObjectURL(new Blob([content], { type: `${mimeType};charset=utf-8` }));
  const link = Object.assign(document.createElement('a'), { href: url, download: filename });
  document.body.append(link);
  link.click();
  link.remove();
  setTimeout(() => URL.revokeObjectURL(url), 0);
}
