import assert from 'node:assert/strict';
import { test } from 'node:test';
import { EXPERIMENT } from '../../web/site/src/config/experiment.js';
import { GROUP_IDS, GROUPS, LIGHT_COLORS, getGroup, signalForRobotState } from '../../web/site/src/config/groups.js';
import { experienceUrl } from '../../web/site/src/shared/core/Router.js';
import { ROBOT_STATE_TO_SIGNAL } from '../../web/site/src/shared/utils/constants.js';
import { parseGroupId } from '../../web/site/src/shared/utils/validators.js';

const ROBOT_STATES = Object.keys(ROBOT_STATE_TO_SIGNAL);
const litColors = (groupId) => ROBOT_STATES.map((state) => signalForRobotState(groupId, state).color).filter(Boolean);

test('exactement trois conditions G1, G2, G3', () => {
  assert.deepEqual(GROUP_IDS, ['G1', 'G2', 'G3']);
  for (const id of GROUP_IDS) assert.equal(getGroup(id).id, id);
});

test('les champs du protocole sont présents et conformes', () => {
  assert.deepEqual(
    GROUP_IDS.map((id) => [GROUPS[id].label, GROUPS[id].lightMode, GROUPS[id].robotLightEnabled]),
    [['Groupe 1', 'none', false], ['Groupe 2', 'white', true], ['Groupe 3', 'colored', true]]
  );
  assert.equal(GROUPS.G1.description, 'Sans retour lumineux');
  assert.equal(GROUPS.G2.description, 'Lumière blanche');
  assert.equal(GROUPS.G3.description, 'Lumière colorée');
});

test('G1 désactive toute lumière du robot, dans tous les états', () => {
  assert.deepEqual(litColors('G1'), []);
  for (const state of ROBOT_STATES) assert.equal(signalForRobotState('G1', state).pattern, 'off');
});

test('G2 utilise uniquement du blanc, continu ou clignotant', () => {
  const colors = litColors('G2');
  assert.ok(colors.length > 0);
  assert.ok(colors.every((color) => color === LIGHT_COLORS.white));
  const patterns = new Set(ROBOT_STATES.map((state) => signalForRobotState('G2', state).pattern));
  assert.ok(patterns.has('steady') && (patterns.has('blink') || patterns.has('pulse')));
  for (const forbidden of [LIGHT_COLORS.green, LIGHT_COLORS.orange, LIGHT_COLORS.red]) assert.ok(!colors.includes(forbidden));
});

test('G3 : vert en déplacement, orange en attente, rouge hors zone', () => {
  assert.equal(signalForRobotState('G3', 'Guiding').color, LIGHT_COLORS.green);
  assert.equal(signalForRobotState('G3', 'Waiting').color, LIGHT_COLORS.orange);
  assert.equal(signalForRobotState('G3', 'Crossroad').color, LIGHT_COLORS.orange);
  assert.equal(signalForRobotState('G3', 'Lost').color, LIGHT_COLORS.red);
  assert.ok(litColors('G3').every((color) => GROUPS.G3.allowedColors.includes(color)));
});

test('chaque signal allumé a un libellé textuel (la couleur n’est jamais seule)', () => {
  for (const id of GROUP_IDS) {
    for (const signal of Object.values(GROUPS[id].signals)) assert.ok(signal.label.length > 3);
  }
});

test('les groupes ne contiennent aucun paramètre de comportement du robot', () => {
  const lightOnlyKeys = ['id', 'label', 'title', 'lightMode', 'description', 'cardDescription', 'robotLightEnabled', 'allowedColors', 'signals'];
  for (const id of GROUP_IDS) assert.deepEqual(Object.keys(GROUPS[id]).sort(), [...lightOnlyKeys].sort());
  assert.deepEqual(EXPERIMENT.trustZone, { radiusMeters: 10, stopMeters: 10.5 });
  assert.equal(EXPERIMENT.robot.followMeters, 5);
});

test('la configuration est immuable', () => {
  assert.throws(() => { GROUPS.G1.robotLightEnabled = true; }, TypeError);
  assert.throws(() => { EXPERIMENT.trustZone.radiusMeters = 5; }, TypeError);
});

test('trois URL de lancement distinctes', () => {
  const urls = GROUP_IDS.map(experienceUrl);
  assert.deepEqual(urls, ['experience.html?group=G1', 'experience.html?group=G2', 'experience.html?group=G3']);
});

test('un paramètre de groupe invalide est refusé', () => {
  assert.equal(parseGroupId('G2'), 'G2');
  assert.equal(parseGroupId(' g3 '), 'G3');
  for (const value of [null, undefined, '', 'G4', 'G', 'G1;', '<script>', 'toString', '__proto__', 42]) {
    assert.equal(parseGroupId(value), null, String(value));
  }
  assert.equal(getGroup('toString'), null);
});
