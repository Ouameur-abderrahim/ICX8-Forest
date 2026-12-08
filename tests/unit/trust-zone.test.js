import assert from 'node:assert/strict';
import { test } from 'node:test';
import { ExperimentSession } from '../../web/site/src/features/experiment/ExperimentSession.js';
import { ROBOT_COMMAND, TrustZoneTracker, ZONE } from '../../web/site/src/features/experiment/TrustZoneTracker.js';

/** L'algorithme est testé avec des rayons fixes (3 / 3,5 m), indépendants de la configuration. */
const zone = (options = {}) => new TrustZoneTracker({ radiusMeters: 3, stopMeters: 3.5, ...options });

const runningSession = () => {
  const session = new ExperimentSession({ groupId: 'G1', sessionCode: 'T', monotonicNow: () => 0 });
  session.markReady();
  session.start();
  return session;
};

test('paliers : avancer ≤ 3 m, ralentir > 3 m, arrêt > 3,5 m', () => {
  const tracker = zone();
  assert.deepEqual(tracker.update(3), { zone: ZONE.inside, command: ROBOT_COMMAND.advance, exited: false });
  assert.deepEqual(tracker.update(3.2), { zone: ZONE.slowdown, command: ROBOT_COMMAND.slow, exited: false });
  assert.deepEqual(tracker.update(3.5), { zone: ZONE.slowdown, command: ROBOT_COMMAND.slow, exited: false });
  assert.deepEqual(tracker.update(3.51), { zone: ZONE.outside, command: ROBOT_COMMAND.stop, exited: true });
});

test('hystérésis : le robot reste arrêté entre 3 et 3,5 m jusqu’au retour sous 3 m', () => {
  const tracker = zone();
  tracker.update(4);
  assert.equal(tracker.update(3.3).command, ROBOT_COMMAND.stop);
  assert.equal(tracker.update(3.01).command, ROBOT_COMMAND.stop);
  assert.equal(tracker.update(3).command, ROBOT_COMMAND.advance);
});

test('une sortie n’est comptée qu’au passage intérieur → extérieur', () => {
  const tracker = zone();
  for (const d of [1, 2, 3.6, 5, 8, 3.4, 3.6, 4, 3.45, 3.9]) tracker.update(d);
  assert.equal(tracker.exitCount, 1, 'osciller dehors autour de 3,5 m ne compte pas de nouvelle sortie');
  tracker.update(2.9);
  tracker.update(3.7);
  assert.equal(tracker.exitCount, 2);
});

test('registerTrustZoneExit ignore une sortie déjà en cours', () => {
  const exits = [];
  const tracker = zone({ onExit: (count) => exits.push(count) });
  assert.equal(tracker.registerTrustZoneExit(), true);
  assert.equal(tracker.registerTrustZoneExit(), false);
  assert.deepEqual(exits, [1]);
});

test('rayons par défaut = configuration (10 m, sortie au-delà de 10,5 m)', () => {
  const tracker = new TrustZoneTracker();
  assert.equal(tracker.update(10).zone, ZONE.inside);
  assert.equal(tracker.update(10.5).zone, ZONE.slowdown);
  assert.equal(tracker.update(10.6).exited, true);
});

test('rayons configurables mais cohérents', () => {
  assert.throws(() => new TrustZoneTracker({ radiusMeters: 3, stopMeters: 3 }), RangeError);
});

test('session : un compteur cumulé reçu deux fois de Unity ne compte qu’une fois', () => {
  const session = runningSession();
  assert.equal(session.recordTrustZoneExit(1), true);
  assert.equal(session.recordTrustZoneExit(1), false);
  assert.equal(session.recordTrustZoneExit(2), true);
  assert.equal(session.trustZoneExitCount, 2);
});

test('session : aucune sortie comptée hors de la phase en cours', () => {
  const session = new ExperimentSession({ groupId: 'G2', sessionCode: 'T', monotonicNow: () => 0 });
  session.markReady();
  assert.equal(session.recordTrustZoneExit(), false);
  session.start();
  session.recordTrustZoneExit();
  session.complete();
  assert.equal(session.recordTrustZoneExit(), false);
  assert.equal(session.toResult().trustZoneExitCount, 1);
});

test('le comptage est identique dans les trois groupes', () => {
  const distances = [1, 4, 2, 5, 3.4, 6, 1];
  const counts = ['G1', 'G2', 'G3'].map((groupId) => {
    const session = new ExperimentSession({ groupId, sessionCode: 'T', monotonicNow: () => 0 });
    const tracker = zone({ onExit: (count) => session.recordTrustZoneExit(count) });
    session.markReady();
    session.start();
    distances.forEach((d) => tracker.update(d));
    return session.trustZoneExitCount;
  });
  assert.deepEqual(counts, [2, 2, 2]);
});
