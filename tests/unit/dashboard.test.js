import assert from 'node:assert/strict';
import { test } from 'node:test';
import { selectSessions, sessionStatus } from '../../web/site/src/features/results/selectors.js';
import { calculateMetric } from '../../web/site/src/features/results/statistics.js';

const sessions = [
  { sessionId: '1', visitorName: 'Zoé', group: 'G1', before: {}, endedAt: '2026-12-08', totalDurationSeconds: 100 },
  { sessionId: '2', visitorName: 'Adam', group: 'G2', before: {}, after: {}, endedAt: '2026-12-08', totalDurationSeconds: 200 },
  { sessionId: '3', visitorName: 'Test', group: 'G1', before: {}, simulation: true },
  { sessionId: '4', visitorName: 'Visite à faire', group: 'G2', before: {}, totalDurationSeconds: 0 }
];

test('la sélection combine recherche, groupe, étape et exclusion des simulations', () => {
  assert.deepEqual(selectSessions(sessions, { query: ' ZOÉ ', group: 'G1', status: 'after' }).map((s) => s.sessionId), ['1']);
  assert.equal(selectSessions(sessions).length, 3);
  assert.equal(selectSessions(sessions, { includeSimulation: true }).length, 4);
  assert.deepEqual(selectSessions(sessions, { group: 'G1', status: 'done' }), []);
});

test('trier la liste ne modifie pas les données sources', () => {
  const copy = structuredClone(sessions);
  assert.equal(selectSessions(sessions, { sort: 'name' })[0].visitorName, 'Adam');
  assert.deepEqual(sessions, copy);
  assert.equal(sessionStatus({}), 'legacy');
  assert.equal(sessionStatus(sessions[3]), 'before');
});

test('le calculateur ignore les visites sans fin et calcule les cinq opérations', () => {
  for (const [operation, expected] of Object.entries({ mean: 150, median: 150, sum: 300, min: 100, max: 200 })) {
    assert.deepEqual(calculateMetric(sessions, 'duration', operation), { value: expected, count: 2 });
  }
  assert.deepEqual(calculateMetric([], 'duration'), { value: null, count: 0 });
  assert.equal(calculateMetric([sessions[0]], 'duration', 'median').value, 100);
});
