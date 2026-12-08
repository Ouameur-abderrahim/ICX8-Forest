import { BEFORE, AFTER } from '../questionnaire/questions.js';
import { validRating } from '../questionnaire/validation.js';

export const mean = (values) => {
  const valid = values.filter((value) => typeof value === 'number' && Number.isFinite(value));
  return valid.length ? valid.reduce((sum, value) => sum + value, 0) / valid.length : null;
};
export function trustScore(session) {
  const values = AFTER.map(([id]) => session.after?.answers?.[id]);
  return values.every(validRating) ? mean(values) : null;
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

/** Calcul descriptif sur la sélection, indépendant de la page et du stockage. */
export function calculateMetric(sessions, metric = 'trust', operation = 'mean') {
  const values = sessions.map((session) => {
    if (metric === 'trust') return trustScore(session);
    if (!session.endedAt) return null;
    return metric === 'duration' ? session.totalDurationSeconds : session.trustZoneExitCount;
  }).filter((value) => typeof value === 'number' && Number.isFinite(value)).sort((a, b) => a - b);

  if (!values.length) return { value: null, count: 0 };
  const middle = Math.floor(values.length / 2);
  let value;
  switch (operation) {
    case 'median': value = values.length % 2 ? values[middle] : (values[middle - 1] + values[middle]) / 2; break;
    case 'sum': value = values.reduce((sum, item) => sum + item, 0); break;
    case 'min': value = values[0]; break;
    case 'max': value = values.at(-1); break;
    default: value = mean(values);
  }
  return { value, count: values.length };
}
