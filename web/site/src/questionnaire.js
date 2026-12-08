import { BEFORE, AFTER } from './config/questionnaire.js';
import { StorageService } from './core/StorageService.js';
import { ResultsManager } from './experiment/ResultsManager.js';
import { createParticipant, attachAfter, visitUrl } from './experiment/SurveyFlow.js';
import { $, el } from './utils/dom.js';
import { getGroup } from './config/groups.js';

const params = new URLSearchParams(location.search);
const phase = params.get('phase') === 'after' ? 'after' : 'before';
const results = new ResultsManager(new StorageService(globalThis.localStorage));
const existing = results.get(params.get('session'));
const group = getGroup(phase === 'after' ? existing?.group : params.get('group'));
const form = $('#survey-form');
const error = $('#survey-error');
function fail(message) { error.textContent = message; error.hidden = false; error.focus(); }

function rating([id, text, low = 'Pas du tout d’accord', high = 'Tout à fait d’accord']) {
  return el('fieldset', { className: 'question' }, [
    el('legend', {}, [el('span', { className: 'question-code', text: id.toUpperCase() }), text]),
    el('div', { className: 'rating' }, [1,2,3,4,5].map((value) => el('label', {}, [
      el('input', { type: 'radio', name: id, value, required: true }), el('span', { text: String(value) })
    ]))),
    el('div', { className: 'scale-labels' }, [el('span', { text: `1 · ${low}` }), el('span', { text: `5 · ${high}` })])
  ]);
}
function textField(name, label, required = false) {
  return el('label', { className: 'survey-field' }, [el('span', { text: label }), el('textarea', { name, rows: 3, maxlength: 3000, required })]);
}
function init() {
  if (!group || (phase === 'after' && (!existing?.before || !existing.endedAt))) {
    fail('Cette étape n’est pas disponible. Complétez le questionnaire avant, puis la visite.'); return;
  }
  if (existing?.after) { location.replace(`results.html?session=${encodeURIComponent(existing.sessionId)}`); return; }
  $('#survey-title').textContent = phase === 'before' ? 'Avant d’entrer dans la forêt.' : 'Votre visite, votre ressenti.';
  $('#survey-step').textContent = phase === 'before' ? '01 / 03 — Avant la visite' : '03 / 03 — Après la visite';
  $('#survey-context').textContent = `${group.label} · ${phase === 'after' ? `${existing.visitorName} · ${existing.sessionCode}` : 'Environ 3 minutes'}`;
  if (phase === 'before') {
    form.append(el('label', { className: 'survey-field identity' }, [
      el('span', { text: 'Nom du visiteur' }), el('input', { name: 'visitorName', required: true, maxlength: 100, autocomplete: 'name', placeholder: 'Votre prénom et votre nom' }),
      el('small', { text: 'Votre nom relie les questionnaires et les mesures de votre visite. Les réponses sont nominatives et conservées dans ce navigateur.' })
    ]));
  } else {
    form.append(el('div', { className: 'note', text: 'Il n’y a pas de bonne ni de mauvaise réponse. Répondez selon votre expérience.' }));
  }
  form.append(...(phase === 'before' ? BEFORE.slice(0,5) : AFTER).map(rating));
  if (phase === 'before') {
    form.append(el('fieldset', { className: 'question' }, [
      el('legend', { text: 'Avez-vous déjà interagi avec un robot ?' }),
      ...['non', 'oui'].map((value) => el('label', { className: 'inline-choice' }, [el('input', { type: 'radio', name: 'robot', value, required: true }), value === 'oui' ? ' Oui' : ' Non']))
    ]));
    const context = textField('context', 'Lequel ou dans quel contexte ?');
    context.hidden = true;
    form.append(context, ...BEFORE.slice(5).map(rating));
    form.addEventListener('change', () => {
      const yes = new FormData(form).get('robot') === 'oui';
      context.hidden = !yes; context.querySelector('textarea').required = yes;
    });
  } else {
    form.append(textField('decision', 'Qu’est-ce qui a influencé votre décision de suivre, ou de ne pas suivre, le robot ?', true), textField('comments', 'Avez-vous des commentaires sur l’expérience ? (facultatif)'));
  }
  const submit = el('button', { type: 'submit', className: 'button button--primary', text: phase === 'before' ? 'Enregistrer et commencer la visite →' : 'Enregistrer mes réponses →' });
  form.append(el('div', { className: 'survey-submit' }, [el('p', { text: 'Toutes les questions sont obligatoires, sauf mention facultative.' }), submit]));
  form.hidden = false;
  form.addEventListener('submit', (event) => {
    event.preventDefault();
    if (!results.persistent) return fail('Stockage local indisponible. Autorisez le stockage du navigateur avant de continuer.');
    const data = Object.fromEntries(new FormData(form));
    const answers = {};
    for (const [id] of phase === 'before' ? BEFORE : AFTER) answers[id] = Number(data[id]);
    if (phase === 'before') Object.assign(answers, { robot: data.robot, context: data.robot === 'oui' ? data.context.trim() : '' });
    else Object.assign(answers, { decision: data.decision.trim(), comments: data.comments.trim() });
    try {
      const record = phase === 'before' ? createParticipant({ name: data.visitorName, group: group.id, sessionCode: results.nextSessionCode(), answers, simulation: params.get('simulate') === '1' }) : attachAfter(results.get(existing.sessionId), answers);
      if (!results.save(record)) return fail('Impossible d’enregistrer les réponses. Libérez de l’espace puis réessayez.');
      submit.disabled = true;
      location.assign(phase === 'before' ? visitUrl(record) : `results.html?session=${encodeURIComponent(record.sessionId)}&saved=1`);
    } catch (e) { fail(e.message); }
  });
}
init();
