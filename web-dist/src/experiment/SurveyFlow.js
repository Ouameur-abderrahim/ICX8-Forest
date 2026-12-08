import { QUESTIONNAIRE_VERSION, validateAnswers } from '../config/questionnaire.js';
export function createParticipant({ name, group, sessionCode, answers, simulation = false }) {
  if (!name?.trim() || name.trim().length > 100 || !['G1', 'G2', 'G3'].includes(group) || !validateAnswers('before', answers)) throw new TypeError('Questionnaire incomplet.');
  return {
    sessionId: crypto.randomUUID(), sessionCode, visitorName: name.trim(), group,
    questionnaireVersion: QUESTIONNAIRE_VERSION, simulation, studyVersion: 'test',
    before: { answers, submittedAt: new Date().toISOString() }, after: null,
    startedAt: null, endedAt: null, totalDurationSeconds: 0, trustZoneExitCount: 0, completed: false
  };
}
export function attachAfter(session, answers) {
  if (!session?.endedAt || !session.before || session.after || !validateAnswers('after', answers)) throw new TypeError('Questionnaire indisponible ou incomplet.');
  return { ...session, after: { answers, submittedAt: new Date().toISOString() } };
}
export function visitUrl(session) {
  return `experience.html?${new URLSearchParams({ group: session.group, participant: session.sessionId, ...(session.simulation ? { simulate: '1' } : {}) })}`;
}
export function afterUrl(id) {
  return `questionnaire.html?${new URLSearchParams({ phase: 'after', session: id })}`;
}
