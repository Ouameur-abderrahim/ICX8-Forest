import assert from 'node:assert/strict';
import { test } from 'node:test';
import { ExperimentSession } from '../../web/site/src/features/experiment/ExperimentSession.js';
import { GameTimer, TIMER_STATES } from '../../web/site/src/features/experiment/GameTimer.js';
import { formatClock, formatDuration } from '../../web/site/src/shared/utils/formatTime.js';

const fakeClock = (start = 0) => {
  let now = start;
  return { now: () => now, advance: (ms) => { now += ms; } };
};

test('le chronomètre ne tourne qu’après start()', () => {
  const clock = fakeClock();
  const timer = new GameTimer({ now: clock.now });
  clock.advance(5000);
  assert.equal(timer.elapsedMs, 0);
  assert.equal(timer.start(), true);
  clock.advance(1500);
  assert.equal(timer.elapsedMs, 1500);
});

test('une pause gèle le temps sans le réinitialiser', () => {
  const clock = fakeClock();
  const timer = new GameTimer({ now: clock.now });
  timer.start();
  clock.advance(10_000);
  timer.pause();
  clock.advance(60_000);
  assert.equal(timer.elapsedMs, 10_000);
  timer.resume();
  clock.advance(2_000);
  assert.equal(timer.elapsedMs, 12_000);
});

test('stop() fige le temps et un second start() est sans effet', () => {
  const clock = fakeClock();
  const timer = new GameTimer({ now: clock.now });
  timer.start();
  clock.advance(3_000);
  assert.equal(timer.stop(), 3_000);
  clock.advance(9_000);
  assert.equal(timer.start(), false);
  assert.equal(timer.state, TIMER_STATES.stopped);
  assert.equal(timer.elapsedMs, 3_000);
});

test('formats minutes / secondes', () => {
  assert.equal(formatDuration(277), '04 min 37 s');
  assert.equal(formatDuration(0), '00 min 00 s');
  assert.equal(formatDuration(-4), '00 min 00 s');
  assert.equal(formatClock(277_900), '04:37');
});

test('la session mesure du départ réel jusqu’à la sortie', () => {
  const clock = fakeClock();
  let wall = Date.parse('2026-12-06T10:00:00Z');
  const session = new ExperimentSession({
    groupId: 'G3', sessionCode: 'FGR-2026-001', monotonicNow: clock.now, wallClock: () => new Date(wall)
  });
  assert.equal(session.start(), false, 'refuse de démarrer avant que Unity soit prêt');
  session.markLoading();
  clock.advance(40_000); // chargement : non compté
  session.markReady();
  assert.equal(session.start(), true);
  clock.advance(277_000);
  wall += 277_000;
  const result = session.complete({ exitFound: true });

  assert.equal(result.totalDurationSeconds, 277);
  assert.equal(result.group, 'G3');
  assert.equal(result.lightMode, 'colored');
  assert.equal(result.completed, true);
  assert.equal(result.startedAt, '2026-12-06T10:00:00.000Z');
  assert.equal(result.endedAt, '2026-12-06T10:04:37.000Z');
  assert.match(result.sessionId, /^[0-9a-f-]{36}$/);
  assert.equal(session.complete(), null, 'une session ne se termine qu’une fois');
});
