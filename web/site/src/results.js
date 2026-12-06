/**
 * Écran de résultats (results.html?session=<id>) et historique des sessions du poste.
 * Les données viennent de localStorage : elles survivent au rafraîchissement.
 */
import { getGroup } from './config/groups.js';
import { createButton } from './components/Button.js';
import { confirmDialog } from './components/Modal.js';
import { createStatusBadge } from './components/StatusBadge.js';
import { showToast } from './components/Toast.js';
import { getParam, resultsUrl } from './core/Router.js';
import { StorageService } from './core/StorageService.js';
import { ResultsManager } from './experiment/ResultsManager.js';
import { $, el } from './utils/dom.js';
import { downloadFile, toCSV, toJSON, toSummaryText } from './utils/exportResults.js';
import { formatDateTime, formatDuration } from './utils/formatTime.js';

const results = new ResultsManager(new StorageService(globalThis.localStorage));

const groupLabel = (session) => `${session.group} — ${getGroup(session.group)?.title ?? ''}`;
const exitBadge = (found) => createStatusBadge(found
  ? { label: 'Oui', tone: 'success', iconName: 'check' }
  : { label: 'Non', tone: 'warning', iconName: 'alert' });
const fileStem = (suffix) => `forest-guide-${suffix}`;

/** Copie le résumé texte dans le presse-papiers. */
async function copySummary(session) {
  try {
    await navigator.clipboard.writeText(toSummaryText(session));
    showToast('Résultats copiés dans le presse-papiers.', { tone: 'success' });
  } catch {
    showToast('Copie impossible : utilisez l’export JSON ou CSV.', { tone: 'error' });
  }
}

/** Détail d'une session. */
function renderResult(session) {
  $('#result-title').textContent = session.completed ? 'Expérience terminée' : 'Expérience interrompue';
  const rows = [
    ['Session', session.sessionCode ?? '—'],
    ['Identifiant', session.sessionId],
    ['Groupe testé', groupLabel(session)],
    ['Mode lumineux', session.lightMode],
    ['Début', formatDateTime(session.startedAt)],
    ['Fin', formatDateTime(session.endedAt)],
    ['Temps total', formatDuration(session.totalDurationSeconds)],
    ['Sorties de la zone de confiance', String(session.trustZoneExitCount)],
    ['Sortie trouvée', exitBadge(session.completed)]
  ];
  $('#result-list').replaceChildren(...rows.map(([term, value]) => el('div', { className: 'result-list__row' }, [
    el('dt', { text: term }),
    el('dd', {}, [value])
  ])));

  const stem = fileStem(session.sessionCode ?? session.sessionId);
  $('#result-actions').replaceChildren(
    createButton({ label: 'Copier les résultats', variant: 'secondary', iconName: 'copy', onClick: () => copySummary(session) }),
    createButton({ label: 'Exporter en JSON', variant: 'secondary', iconName: 'download', onClick: () => downloadFile(`${stem}.json`, toJSON(session), 'application/json') }),
    createButton({ label: 'Exporter en CSV', variant: 'secondary', iconName: 'download', onClick: () => downloadFile(`${stem}.csv`, toCSV([session]), 'text/csv') }),
    el('a', { className: 'button button--primary', href: 'index.html' }, [el('span', { text: 'Retour aux groupes' })])
  );
  $('#result').hidden = false;
}

/** Tableau de toutes les sessions du poste, la plus récente en premier. */
function renderHistory(sessions, currentId) {
  $('#history-body').replaceChildren(...[...sessions].reverse().map((session) => el('tr', {
    'aria-current': session.sessionId === currentId ? 'true' : undefined
  }, [
    el('th', { scope: 'row', text: session.sessionCode ?? session.sessionId.slice(0, 8) }),
    el('td', { text: groupLabel(session) }),
    el('td', { text: formatDateTime(session.endedAt ?? session.startedAt) }),
    el('td', { text: formatDuration(session.totalDurationSeconds) }),
    el('td', { text: String(session.trustZoneExitCount) }),
    el('td', {}, [exitBadge(session.completed)]),
    el('td', {}, [el('a', { className: 'table__link', href: resultsUrl(session.sessionId), text: 'Voir', 'aria-label': `Voir la session ${session.sessionCode ?? session.sessionId}` })])
  ])));

  $('#history-actions').replaceChildren(
    createButton({ label: 'Tout exporter (CSV)', variant: 'secondary', iconName: 'download', onClick: () => downloadFile(`${fileStem('sessions')}.csv`, toCSV(results.list()), 'text/csv') }),
    createButton({ label: 'Tout exporter (JSON)', variant: 'secondary', iconName: 'download', onClick: () => downloadFile(`${fileStem('sessions')}.json`, toJSON(results.list()), 'application/json') }),
    createButton({ label: 'Effacer l’historique', variant: 'ghost', iconName: 'alert', onClick: clearHistory })
  );
  $('#history').hidden = false;
}

async function clearHistory() {
  const confirmed = await confirmDialog({
    title: 'Effacer l’historique ?',
    message: 'Toutes les sessions enregistrées sur ce poste seront supprimées. Exportez-les d’abord si nécessaire.',
    confirmLabel: 'Effacer'
  });
  if (!confirmed) return;
  results.clear();
  window.location.assign('results.html');
}

function init() {
  const sessions = results.list();
  const requestedId = getParam('session');
  const session = requestedId ? results.get(requestedId) : results.latest();

  if (session) renderResult(session);
  else {
    if (requestedId) $('#empty-message').textContent = 'Cette session est introuvable sur ce poste. Les résultats sont stockés localement dans le navigateur qui a servi à l’expérience.';
    $('#empty').hidden = false;
  }
  if (sessions.length) renderHistory(sessions, session?.sessionId);
}

init();
