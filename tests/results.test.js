import assert from 'node:assert/strict';
import { test } from 'node:test';
import { StorageService } from '../web/site/src/core/StorageService.js';
import { ResultsManager } from '../web/site/src/experiment/ResultsManager.js';
import { csvCell, toCSV, toJSON, toSummaryText } from '../web/site/src/utils/exportResults.js';

/** Stockage Web en mémoire, même interface que localStorage. */
class MemoryStorage {
  #map = new Map();
  getItem(key) { return this.#map.has(key) ? this.#map.get(key) : null; }
  setItem(key, value) { this.#map.set(key, String(value)); }
  removeItem(key) { this.#map.delete(key); }
}

const sample = (overrides = {}) => ({
  sessionId: '2f1c7a0e-8b4d-4c1e-9f00-000000000001',
  sessionCode: 'FGR-2026-001',
  group: 'G3',
  lightMode: 'colored',
  startedAt: '2026-12-06T10:00:00.000Z',
  endedAt: '2026-12-06T10:04:37.000Z',
  totalDurationSeconds: 277,
  trustZoneExitCount: 3,
  completed: true,
  ...overrides
});

test('les résultats persistent entre deux instances (rafraîchissement)', () => {
  const storage = new MemoryStorage();
  new ResultsManager(new StorageService(storage)).save(sample());
  const reloaded = new ResultsManager(new StorageService(storage));
  assert.deepEqual(reloaded.get(sample().sessionId), sample());
  assert.deepEqual(reloaded.latest(), sample());
});

test('save remplace une session existante au lieu de la dupliquer', () => {
  const results = new ResultsManager(new StorageService(new MemoryStorage()));
  results.save(sample());
  results.save(sample({ trustZoneExitCount: 4 }));
  assert.equal(results.list().length, 1);
  assert.equal(results.latest().trustZoneExitCount, 4);
});

test('les entrées corrompues sont ignorées et les résultats invalides refusés', () => {
  const storage = new MemoryStorage();
  storage.setItem('forestGuide.results', JSON.stringify([{ foo: 1 }, sample()]));
  const results = new ResultsManager(new StorageService(storage));
  assert.equal(results.list().length, 1);
  assert.throws(() => results.save({ group: 'G9' }), TypeError);
  storage.setItem('forestGuide.results', '{not json');
  assert.deepEqual(results.list(), []);
});

test('codes de session séquentiels par année', () => {
  const results = new ResultsManager(new StorageService(new MemoryStorage()));
  assert.equal(results.nextSessionCode(new Date('2026-03-01')), 'FGR-2026-001');
  assert.equal(results.nextSessionCode(new Date('2026-03-02')), 'FGR-2026-002');
  assert.equal(results.nextSessionCode(new Date('2027-01-01')), 'FGR-2027-001');
});

test('stockage indisponible : repli en mémoire signalé', () => {
  const broken = { setItem() { throw new Error('quota'); }, getItem() { return null; }, removeItem() {} };
  const storage = new StorageService(broken);
  assert.equal(storage.persistent, false);
  storage.set('k', { a: 1 });
  assert.deepEqual(storage.get('k', null), { a: 1 });
});

test('export JSON relisible', () => {
  assert.deepEqual(JSON.parse(toJSON(sample())), sample());
});

test('export CSV : en-tête fixe, une ligne par session', () => {
  const lines = toCSV([sample(), sample({ group: 'G1', lightMode: 'none', completed: false })]).trim().split('\r\n');
  assert.equal(lines[0], 'sessionId,sessionCode,group,lightMode,startedAt,endedAt,totalDurationSeconds,trustZoneExitCount,completed');
  assert.equal(lines.length, 3);
  assert.ok(lines[1].endsWith(',277,3,true'));
  assert.ok(lines[2].includes(',G1,none,'));
});

test('CSV : échappement et neutralisation des formules', () => {
  assert.equal(csvCell('a,b'), '"a,b"');
  assert.equal(csvCell('il a dit "ok"'), '"il a dit ""ok"""');
  assert.equal(csvCell('=HYPERLINK("x")'), '"\'=HYPERLINK(""x"")"');
  assert.equal(csvCell(null), '');
});

test('résumé texte pour « Copier les résultats »', () => {
  const text = toSummaryText(sample());
  assert.match(text, /Session : FGR-2026-001/);
  assert.match(text, /Groupe : G3 — Lumière colorée/);
  assert.match(text, /Temps total : 04 min 37 s/);
  assert.match(text, /Sorties de la zone de confiance : 3/);
  assert.match(text, /Sortie trouvée : Oui/);
});
