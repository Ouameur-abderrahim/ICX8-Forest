import { BEFORE, AFTER } from '../questionnaire/questions.js';
import { summarize, trustScore } from './statistics.js';
import { sessionStatus } from './selectors.js';
import { visitUrl, afterUrl, resultsUrl } from '../../shared/core/Router.js';
import { $, el } from '../../shared/utils/dom.js';
import { formatDuration, formatDateTime } from '../../shared/utils/formatTime.js';

const STATUS_LABELS = {
  legacy: 'Ancien résultat',
  done: 'Complet',
  after: 'Après à remplir',
  before: 'Visite à faire'
};

export function formatNumber(value) {
  return value == null ? '—' : value.toLocaleString('fr-FR', { maximumFractionDigits: 2 });
}

function card(label, value, note = '') {
  return el('div', { className: 'stat-card' }, [
    el('p', { text: label }),
    el('strong', { text: value }),
    el('small', { text: note })
  ]);
}

function link(label, href) {
  return el('a', { href, className: 'table__link', text: label });
}

function nextAction(session) {
  switch (sessionStatus(session)) {
    case 'after': return [link('Répondre après →', afterUrl(session.sessionId))];
    case 'before': return [link('Lancer la visite →', visitUrl(session))];
    default: return [];
  }
}

function sessionRow(session) {
  const status = sessionStatus(session);
  return el('tr', {}, [
    el('th', { scope: 'row' }, [
      el('strong', { text: session.visitorName ?? 'Visiteur non renseigné' }),
      el('small', {
        className: 'row-subtitle',
        text: `${session.sessionCode ?? session.sessionId}${session.simulation ? ' · SIMULATION' : ''}`
      })
    ]),
    el('td', {}, [el('span', { className: 'group-chip', text: session.group })]),
    el('td', {}, [el('span', { className: `stage-chip stage-chip--${status}`, text: STATUS_LABELS[status] })]),
    el('td', { text: formatNumber(session.before?.answers.A5) }),
    el('td', { text: formatNumber(trustScore(session)) }),
    el('td', { text: session.endedAt ? formatDuration(session.totalDurationSeconds) : '—' }),
    el('td', { text: session.endedAt ? String(session.trustZoneExitCount) : '—' }),
    el('td', { text: session.endedAt ? session.completed ? 'Oui' : 'Non' : '—' }),
    el('td', {}, [link('Détail', `${resultsUrl(session.sessionId)}#result`), ...nextAction(session)])
  ]);
}

function renderMetrics(stats) {
  const completionRate = stats.count ? Math.round(stats.afterCount / stats.count * 100) : 0;
  $('#stats').replaceChildren(
    card('Visites collectées', String(stats.count), 'Dans la sélection'),
    card('Questionnaires après', String(stats.afterCount), `${completionRate} % des visites sélectionnées`),
    card('Confiance après', `${formatNumber(stats.trust)} /5`, `Moyenne B1–B7 · n = ${stats.afterCount}`),
    card('Sortie trouvée', stats.success === null ? '—' : `${formatNumber(stats.success)} %`, 'Parmi les visites avec une fin enregistrée')
  );
}

function renderTable(sessions, stats, totalCount) {
  $('#row-count').textContent = `${sessions.length} visite(s) affichée(s) sur ${totalCount} enregistrée(s) sur ce poste.`;
  $('#history-body').replaceChildren(...sessions.map(sessionRow));
  if (!sessions.length) {
    const message = totalCount
      ? 'Aucune visite ne correspond à ces filtres.'
      : 'Votre première visite apparaîtra ici après le questionnaire avant.';
    $('#history-body').append(el('tr', {}, [
      el('td', { colspan: 9, className: 'empty-data', text: message })
    ]));
  }
  $('#table-summary').replaceChildren(el('tr', {}, [
    el('th', { scope: 'row', colspan: 3, text: `Moyennes · ${sessions.length} visite(s)` }),
    el('td', { text: formatNumber(stats.questions.A5.mean) }),
    el('td', { text: formatNumber(stats.trust) }),
    el('td', { text: stats.duration === null ? '—' : formatDuration(stats.duration) }),
    el('td', { text: formatNumber(stats.exits) }),
    el('td', { text: stats.success === null ? '—' : `${formatNumber(stats.success)} %` }),
    el('td')
  ]));
}

function renderComparisons(sessions, stats) {
  $('#group-stats').replaceChildren(...['G1', 'G2', 'G3'].map((group) => {
    const groupStats = summarize(sessions.filter((session) => session.group === group));
    return card(group, `${formatNumber(groupStats.trust)} /5`,
      `${groupStats.count} visite(s) · ${groupStats.afterCount} questionnaire(s) après`);
  }));
  $('#question-stats').replaceChildren(...[...BEFORE, ...AFTER].map(([id, title]) => {
    const question = stats.questions[id];
    return el('div', { className: 'question-stat' }, [
      el('span', { className: 'question-code', text: id.toUpperCase() }),
      el('span', { text: title }),
      el('meter', { min: 0, max: 5, value: question.mean ?? 0, 'aria-label': title }),
      el('strong', { text: `${formatNumber(question.mean)} /5` }),
      el('small', { text: `n = ${question.n}` })
    ]);
  }));
}

export function renderDashboard(sessions, totalCount) {
  const stats = summarize(sessions);
  renderMetrics(stats);
  renderTable(sessions, stats, totalCount);
  renderComparisons(sessions, stats);
}

function answerSection(label, survey, questions) {
  const section = el('section', { className: 'answer-section' }, [el('h3', { text: label })]);
  if (!survey) {
    section.append(el('p', { text: 'Questionnaire non renseigné.' }));
    return section;
  }
  section.append(...questions.map(([id, text]) => el('p', {}, [
    el('strong', { text: `${id.toUpperCase()} · ${survey.answers[id]}/5 — ` }), text
  ])));
  const freeAnswers = {
    robot: 'Interaction passée avec un robot',
    context: 'Contexte',
    decision: 'Décision de suivre le robot',
    comments: 'Commentaires'
  };
  for (const [id, text] of Object.entries(freeAnswers)) {
    if (survey.answers[id]) section.append(el('p', {}, [
      el('strong', { text: `${text} : ` }), survey.answers[id]
    ]));
  }
  return section;
}

export function renderSessionDetail(session) {
  $('#result').hidden = false;
  $('#result-title').textContent = `${session.visitorName ?? 'Visiteur non renseigné'} · ${session.sessionCode ?? session.sessionId}`;
  const rows = [
    ['Identifiant', session.sessionId],
    ['Groupe', session.group],
    ['Avancement', STATUS_LABELS[sessionStatus(session)]],
    ['Mode', session.simulation ? 'Simulation' : 'Visite Unity'],
    ['Questionnaire avant', formatDateTime(session.before?.submittedAt)],
    ['Début de la visite', formatDateTime(session.startedAt)],
    ['Fin de la visite', formatDateTime(session.endedAt)],
    ['Questionnaire après', formatDateTime(session.after?.submittedAt)],
    ['Version questionnaire', session.questionnaireVersion ?? 'Ancien protocole']
  ];
  $('#result-list').replaceChildren(...rows.map(([label, value]) => el('div', {
    className: 'result-list__row'
  }, [el('dt', { text: label }), el('dd', { text: value })])));
  $('#answer-detail').replaceChildren(
    answerSection('Avant la visite', session.before, BEFORE),
    answerSection('Après la visite', session.after, AFTER)
  );
  $('#result-actions').replaceChildren(...nextAction(session));
}
