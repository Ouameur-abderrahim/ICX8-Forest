import { BEFORE, AFTER, mean, summarize, trustScore } from './config/questionnaire.js';
import { ResultsManager } from './experiment/ResultsManager.js';
import { StorageService } from './core/StorageService.js';
import { visitUrl, afterUrl } from './experiment/SurveyFlow.js';
import { $, el } from './utils/dom.js';
import { formatDuration, formatDateTime } from './utils/formatTime.js';
import { downloadFile, toCSV, toJSON } from './utils/exportResults.js';
const results = new ResultsManager(new StorageService(globalThis.localStorage));
const number = (n) => n === null || n === undefined ? '—' : n.toLocaleString('fr-FR', { maximumFractionDigits: 2 });
const status = (s) => !s.before ? 'legacy' : s.after ? 'done' : s.endedAt ? 'after' : 'before';
const labels = { legacy: 'Ancien résultat', done: 'Complet', after: 'Après à remplir', before: 'Visite à faire' };
let visible = [];
function card(label, value, note = '') { return el('div', { className: 'stat-card' }, [el('p', { text: label }), el('strong', { text: value }), el('small', { text: note })]); }
function link(label, href) { return el('a', { href, className: 'table__link', text: label }); }
function render() {
  const query = $('#search').value.trim().toLocaleLowerCase('fr');
  visible = results.list().filter((s) =>
    (!s.simulation || $('#include-simulation').checked) &&
    (!$('#group-filter').value || s.group === $('#group-filter').value) &&
    (!$('#status-filter').value || status(s) === $('#status-filter').value) &&
    `${s.visitorName ?? ''} ${s.sessionCode ?? ''} ${s.sessionId}`.toLocaleLowerCase('fr').includes(query));
  visible.sort((a,b) => $('#sort').value === 'name' ? (a.visitorName ?? '').localeCompare(b.visitorName ?? '', 'fr') : $('#sort').value === 'score' ? (trustScore(b) ?? -1) - (trustScore(a) ?? -1) : String(b.before?.submittedAt ?? b.startedAt).localeCompare(String(a.before?.submittedAt ?? a.startedAt)));
  const stats = summarize(visible);
  $('#stats').replaceChildren(card('Visites collectées', String(stats.count), 'Dans la sélection'), card('Questionnaires après', String(stats.afterCount), `${stats.count ? Math.round(stats.afterCount / stats.count * 100) : 0} % des visites sélectionnées`), card('Confiance après', `${number(stats.trust)} /5`, `Moyenne B1–B7 · n = ${stats.afterCount}`), card('Sortie trouvée', stats.success === null ? '—' : `${number(stats.success)} %`, 'Parmi les visites avec une fin enregistrée'));
  $('#row-count').textContent = `${visible.length} visite(s) affichée(s) sur ${results.list().length} enregistrée(s) sur ce poste.`;
  $('#history-body').replaceChildren(...visible.map((s) => el('tr', {}, [
    el('th', { scope: 'row' }, [el('strong', { text: s.visitorName ?? 'Visiteur non renseigné' }), el('small', { className: 'row-subtitle', text: `${s.sessionCode ?? s.sessionId}${s.simulation ? ' · SIMULATION' : ''}` })]),
    el('td', {}, [el('span', { className: 'group-chip', text: s.group })]),
    el('td', {}, [el('span', { className: `stage-chip stage-chip--${status(s)}`, text: labels[status(s)] })]),
    el('td', { text: number(s.before?.answers.A5) }), el('td', { text: number(trustScore(s)) }),
    el('td', { text: s.endedAt ? formatDuration(s.totalDurationSeconds) : '—' }), el('td', { text: s.endedAt ? String(s.trustZoneExitCount) : '—' }),
    el('td', { text: s.endedAt ? s.completed ? 'Oui' : 'Non' : '—' }),
    el('td', {}, [link('Détail', `results.html?session=${encodeURIComponent(s.sessionId)}#result`), ...(status(s) === 'after' ? [link('Répondre après →', afterUrl(s.sessionId))] : status(s) === 'before' ? [link('Lancer la visite →', visitUrl(s))] : [])])
  ])));
  if (!visible.length) $('#history-body').append(el('tr', {}, [el('td', { colspan: 9, className: 'empty-data', text: results.list().length ? 'Aucune visite ne correspond à ces filtres.' : 'Votre première visite apparaîtra ici après le questionnaire avant.' })]));
  $('#table-summary').replaceChildren(el('tr', {}, [el('th', { scope: 'row', colspan: 3, text: `Moyennes · ${visible.length} visite(s)` }), el('td', { text: number(stats.questions.A5.mean) }), el('td', { text: number(stats.trust) }), el('td', { text: stats.duration === null ? '—' : formatDuration(stats.duration) }), el('td', { text: number(stats.exits) }), el('td', { text: stats.success === null ? '—' : `${number(stats.success)} %` }), el('td')]));
  $('#group-stats').replaceChildren(...['G1','G2','G3'].map((group) => { const s = summarize(visible.filter((v) => v.group === group)); return card(group, `${number(s.trust)} /5`, `${s.count} visite(s) · ${s.afterCount} questionnaire(s) après`); }));
  $('#question-stats').replaceChildren(...[...BEFORE, ...AFTER].map(([id, title]) => { const q = stats.questions[id]; return el('div', { className: 'question-stat' }, [el('span', { className: 'question-code', text: id.toUpperCase() }), el('span', { text: title }), el('meter', { min: 0, max: 5, value: q.mean ?? 0, 'aria-label': title }), el('strong', { text: `${number(q.mean)} /5` }), el('small', { text: `n = ${q.n}` })]); }));
  calculate();
}
function calculate() {
  const metric = $('#metric').value;
  const values = visible.map((s) => metric === 'trust' ? trustScore(s) : !s.endedAt ? null : metric === 'duration' ? s.totalDurationSeconds : s.trustZoneExitCount).filter((v) => typeof v === 'number' && Number.isFinite(v)).sort((a,b) => a-b);
  const operation = $('#operation').value;
  const mid = Math.floor(values.length / 2);
  const value = !values.length ? null : operation === 'mean' ? mean(values) : operation === 'median' ? values.length % 2 ? values[mid] : (values[mid-1]+values[mid])/2 : operation === 'sum' ? values.reduce((a,b) => a+b, 0) : operation === 'min' ? values[0] : values.at(-1);
  $('#calculation').textContent = `${number(value)}${metric === 'duration' ? ' s' : ''} · n = ${values.length}`;
}
function detail(session) {
  $('#result').hidden = false;
  $('#result-title').textContent = `${session.visitorName ?? 'Visiteur non renseigné'} · ${session.sessionCode ?? session.sessionId}`;
  const rows = [['Identifiant', session.sessionId], ['Groupe', session.group], ['Avancement', labels[status(session)]], ['Mode', session.simulation ? 'Simulation' : 'Visite Unity'], ['Questionnaire avant', formatDateTime(session.before?.submittedAt)], ['Début de la visite', formatDateTime(session.startedAt)], ['Fin de la visite', formatDateTime(session.endedAt)], ['Questionnaire après', formatDateTime(session.after?.submittedAt)], ['Version questionnaire', session.questionnaireVersion ?? 'Ancien protocole']];
  $('#result-list').replaceChildren(...rows.map(([label, value]) => el('div', { className: 'result-list__row' }, [el('dt', { text: label }), el('dd', { text: value })])));
  $('#answer-detail').replaceChildren(...[['Avant la visite', session.before, BEFORE], ['Après la visite', session.after, AFTER]].map(([label, survey, questions]) => el('section', { className: 'answer-section' }, [el('h3', { text: label }), ...(!survey ? [el('p', { text: 'Questionnaire non renseigné.' })] : [...questions.map(([id,text]) => el('p', {}, [el('strong', { text: `${id.toUpperCase()} · ${survey.answers[id]}/5 — ` }), text])), ...Object.entries({ robot: 'Interaction passée avec un robot', context: 'Contexte', decision: 'Décision de suivre le robot', comments: 'Commentaires' }).filter(([id]) => survey.answers[id]).map(([id,text]) => el('p', {}, [el('strong', { text: `${text} : ` }), survey.answers[id]]))])])));
  $('#result-actions').replaceChildren(...(status(session) === 'after' ? [link('Compléter le questionnaire après →', afterUrl(session.sessionId))] : status(session) === 'before' ? [link('Lancer la visite →', visitUrl(session))] : []));
}
for (const id of ['search','group-filter','status-filter','sort','include-simulation']) $(`#${id}`).addEventListener(id === 'search' ? 'input' : 'change', render);
for (const id of ['metric','operation']) $(`#${id}`).addEventListener('change', calculate);
$('#history-actions').replaceChildren(...['CSV','JSON'].map((format) => el('button', { type: 'button', className: 'button button--secondary', text: `Exporter ${format}`, onclick: () => downloadFile(`forest-guide-selection.${format.toLowerCase()}`, format === 'CSV' ? toCSV(visible) : toJSON(visible), format === 'CSV' ? 'text/csv' : 'application/json') })));
const params = new URLSearchParams(location.search);
const current = results.get(params.get('session'));
if (current?.simulation) $('#include-simulation').checked = true;
if (current) detail(current);
$('#saved-message').hidden = !(current?.after && params.get('saved') === '1');
render();
window.addEventListener('storage', () => { render(); const updated = results.get(params.get('session')); if (updated) detail(updated); });
