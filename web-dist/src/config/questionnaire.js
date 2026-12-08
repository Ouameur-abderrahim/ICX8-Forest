// Transcription du PDF « Classifications des articles (1) », pages 1–2.
export const QUESTIONNAIRE_VERSION = 'pdf-2026-12-test-1';
export const BEFORE = [
  ['A1', 'Dans votre vie quotidienne, à quelle fréquence interagissez-vous avec des robots ou des systèmes d’IA ?'],
  ['A2', 'De manière générale, quelle est votre impression ou attitude envers les robots et l’intelligence artificielle ?'],
  ['A3', 'Dans un environnement inconnu, quelle est votre disposition à vous fier aux indications d’un robot ou d’un système automatisé ?'],
  ['A4', 'Avant d’entrer dans la forêt virtuelle, quel est votre état d’esprit actuel ?'],
  ['A5', 'Je fais confiance aux robots en général.'],
  ['usage', 'Dans quelle mesure utilisez-vous des assistants vocaux, des applications d’intelligence artificielle ou des objets connectés ?', 'Jamais', 'Tous les jours'],
  ['vr', 'Quelle est votre expérience de la réalité virtuelle ?', 'Aucune', 'Très régulière']
];
export const AFTER = [
  ['B1', 'J’ai fait confiance au robot pour me guider hors de la forêt.'],
  ['B2', 'Le robot était fiable.'],
  ['B3', 'Le robot semblait savoir où il allait.'],
  ['B4', 'J’ai eu confiance dans les indications du robot aux carrefours.'],
  ['B5', 'Je me suis senti(e) en sécurité en suivant le robot.'],
  ['B6', 'Les actions du robot étaient prévisibles.'],
  ['B7', 'Je suis prêt(e) à suivre à nouveau ce robot dans une autre forêt.']
];
export const validRating = (value) => Number.isInteger(value) && value >= 1 && value <= 5;
export const mean = (values) => {
  const valid = values.filter((value) => typeof value === 'number' && Number.isFinite(value));
  return valid.length ? valid.reduce((sum, value) => sum + value, 0) / valid.length : null;
};
export function trustScore(session) {
  const values = AFTER.map(([id]) => session.after?.answers?.[id]);
  return values.every(validRating) ? mean(values) : null;
}
export function validateAnswers(phase, answers) {
  const questions = phase === 'before' ? BEFORE : AFTER;
  if (!answers || !questions.every(([id]) => validRating(answers[id]))) return false;
  if (phase === 'before') return ['oui', 'non'].includes(answers.robot) && (answers.robot !== 'oui' || Boolean(answers.context?.trim()));
  return Boolean(answers.decision?.trim());
}
export function summarize(sessions) {
  const visited = sessions.filter((s) => s.endedAt);
  return {
    count: sessions.length,
    afterCount: sessions.filter((s) => trustScore(s) !== null).length,
    trust: mean(sessions.map(trustScore)),
    duration: mean(visited.map((s) => s.totalDurationSeconds)),
    exits: mean(visited.map((s) => s.trustZoneExitCount)),
    success: visited.length ? visited.filter((s) => s.completed).length / visited.length * 100 : null,
    questions: Object.fromEntries([...BEFORE, ...AFTER].map(([id]) => {
      const values = sessions.map((s) => (id.startsWith('B') ? s.after : s.before)?.answers?.[id]).filter(validRating);
      return [id, { n: values.length, mean: mean(values) }];
    }))
  };
}
