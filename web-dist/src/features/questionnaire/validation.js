import { BEFORE, AFTER } from './questions.js';

export const validRating = (value) => Number.isInteger(value) && value >= 1 && value <= 5;
export function validateAnswers(phase, answers) {
  const questions = phase === 'before' ? BEFORE : AFTER;
  if (!answers || !questions.every(([id]) => validRating(answers[id]))) return false;
  if (phase === 'before') return ['oui', 'non'].includes(answers.robot) && (answers.robot !== 'oui' || Boolean(answers.context?.trim()));
  return Boolean(answers.decision?.trim());
}
