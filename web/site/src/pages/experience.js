/**
 * Page d'expérience (experience.html?group=G1|G2|G3).
 *
 * 1. Valide le paramètre `group` ; s'il est invalide, Unity n'est jamais chargé.
 * 2. Mémorise la condition dans sessionStorage et l'affiche.
 * 3. Charge le build Unity et lui transmet la condition (UnityBridge).
 * 4. Démarre le chronomètre automatiquement à l'entrée dans la forêt (signal de Unity), sans clic.
 * 5. À la sortie, fige les mesures, les enregistre et affiche le résumé de la visite.
 *
 * Pendant la visite : chronomètre (un clic l'arrête) et distance robot – visiteur.
 *
 * `&simulate=1` remplace Unity par un curseur de distance (démonstration et recette).
 */
import { afterUrl } from '../shared/core/Router.js';
import { validateAnswers } from '../features/questionnaire/validation.js';
import { EXPERIMENT } from '../config/experiment.js';
import { getGroup } from '../config/groups.js';
import { UNITY } from '../config/environment.js';
import { createMetricCard } from '../shared/ui/MetricCard.js';
import { confirmDialog } from '../shared/ui/Modal.js';
import { createStatusBadge } from '../shared/ui/StatusBadge.js';
import { showToast } from '../shared/ui/Toast.js';
import { LIGHT_MODE_ICON } from '../shared/ui/icons.js';
import { icon } from '../shared/ui/icons.js';
import { EventBus } from '../shared/core/EventBus.js';
import { getParam, navigate, resultsUrl } from '../shared/core/Router.js';
import { StorageService } from '../shared/storage/StorageService.js';
import { ExperimentSession } from '../features/experiment/ExperimentSession.js';
import { ResultsManager } from '../features/results/ResultsManager.js';
import { TrustZoneTracker, ZONE } from '../features/experiment/TrustZoneTracker.js';
import { UnityBridge } from '../integrations/unity/UnityBridge.js';
import { isMobileDevice, supportsWebGL2 } from '../shared/utils/browserSupport.js';
import { EVENTS, SESSION_STATES, STORAGE_KEYS } from '../shared/utils/constants.js';
import { $, el } from '../shared/utils/dom.js';
import { parseGroupId } from '../shared/utils/validators.js';
import { formatClock, formatDuration } from '../shared/utils/formatTime.js';

const meters = (value) => `${value.toLocaleString('fr-FR')} m`;
/** Sans liaison Unity, le chronomètre démarre seul après ce délai (le départ réel n'est pas détectable). */
const BRIDGE_TIMEOUT_MS = 8000;

const STATUS_VIEW = {
  [SESSION_STATES.idle]: ['Préparation', 'neutral', 'info'],
  [SESSION_STATES.loading]: ['Chargement', 'info', 'loader'],
  [SESSION_STATES.ready]: ['Prêt — en attente du départ', 'info', 'clock'],
  [SESSION_STATES.running]: ['Expérience en cours', 'success', 'play'],
  [SESSION_STATES.completed]: ['Terminée', 'success', 'check'],
  [SESSION_STATES.error]: ['Erreur', 'danger', 'alert']
};

const ZONE_LABEL = {
  [ZONE.inside]: 'Dans la zone : le robot avance',
  [ZONE.slowdown]: 'Limite de zone : le robot ralentit',
  [ZONE.outside]: 'Hors zone : le robot s’arrête'
};

/** Affiche l'écran d'erreur de paramètre, sans rien charger. */
function showInvalidGroup(rawValue) {
  document.title = 'Condition introuvable — Forest Guide XR';
  if (rawValue) {
    $('#invalid-message').textContent = `La valeur « ${rawValue} » ne correspond à aucune condition. L’expérience n’a pas été lancée.`;
  }
  $('#invalid-state').hidden = false;
}

/** Barre d'en-tête : badge du groupe et badge d'état (annoncé aux lecteurs d'écran). */
function mountStatusBar(group) {
  const groupBadge = createStatusBadge({ label: `${group.id} — ${group.title}`, tone: 'neutral', iconName: LIGHT_MODE_ICON[group.lightMode] });
  const statusBadge = createStatusBadge({ label: STATUS_VIEW.idle[0], live: true });
  $('#group-badge-slot').replaceWith(groupBadge);
  $('#status-badge-slot').replaceWith(statusBadge);
  return statusBadge;
}

/**
 * Distance robot – visiteur, mise à jour par Unity 4 fois par seconde quand le robot est visible.
 * Vert jusqu'à l'écart maximal de guidage (5 m), neutre dans la zone de confiance (10 m), orange hors zone.
 */
function mountDistanceBadge(bus) {
  const badge = createStatusBadge({ label: 'Robot : —', iconName: 'ruler' });
  badge.hidden = true;
  $('#distance-badge-slot').replaceWith(badge);
  const zone = new TrustZoneTracker();
  bus.on(EVENTS.playerDistance, ({ distance }) => {
    const { zone: current } = zone.update(distance);
    const tone = current === ZONE.outside ? 'warning' : distance <= EXPERIMENT.robot.followMeters ? 'success' : 'neutral';
    badge.update(`Robot à ${meters(Math.round(distance * 10) / 10)}`, tone, 'ruler');
    badge.hidden = false;
  });
  return badge;
}

/** Chargement Unity : barre de progression accessible. */
function showProgress(progress) {
  const percent = Math.round(progress * 100);
  const bar = $('#loader-progress');
  bar.setAttribute('aria-valuenow', String(percent));
  bar.style.setProperty('--progress', `${percent}%`);
  $('#loader-percent').textContent = `${percent} %`;
}

function showLoadError(message) {
  $('#loader').hidden = true;
  $('#load-error-message').textContent = message;
  $('#load-error').hidden = false;
  $('#retry-button').focus();
}

function init() {
  const rawGroup = getParam('group');
  const groupId = parseGroupId(rawGroup);
  if (!groupId) return showInvalidGroup(rawGroup);
  const group = getGroup(groupId);

  new StorageService(globalThis.sessionStorage).set(STORAGE_KEYS.activeGroup, group.id);
  document.title = `${group.id} — Expérience — Forest Guide XR`;
  $('#stage').hidden = false;

  const results = new ResultsManager(new StorageService(globalThis.localStorage));
  const participant = results.get(getParam('participant'));
  if (!participant?.before || participant.group !== groupId || !validateAnswers('before', participant.before.answers)) {
    navigate(`questionnaire.html?group=${groupId}${getParam('simulate') === '1' ? '&simulate=1' : ''}`, { replace: true });
    return;
  }
  if (participant.endedAt) {
    navigate(participant.after ? resultsUrl(participant.sessionId) : afterUrl(participant.sessionId), { replace: true });
    return;
  }
  if (!results.persistent) { showLoadError('Le stockage local doit être autorisé pour conserver vos réponses.'); return; }
  const bus = new EventBus();
  const session = new ExperimentSession({ groupId: group.id, sessionCode: participant.sessionCode, participant, bus });
  const statusBadge = mountStatusBar(group);
  mountDistanceBadge(bus);

  const simulate = participant.simulation === true;
  const bridge = simulate ? null : new UnityBridge({ canvas: $('#unity-canvas'), bus, groupId: group.id, results });

  wireSessionView({ bus, statusBadge });
  wireExperimentEvents({ bus, session, group, results, bridge });
  mountChronometer({ bus, session, bridge });
  guardNavigation(session);

  if (simulate) startSimulation({ bus, session });
  else loadUnity({ bus, session, bridge, group });
}

/** Met à jour le badge d'état à chaque changement de session. */
function wireSessionView({ bus, statusBadge }) {
  bus.on(EVENTS.sessionStateChanged, ({ state }) => {
    statusBadge.update(...STATUS_VIEW[state]);
    document.body.dataset.sessionState = state;
  });
}

/** Événements de l'expérience, qu'ils viennent de Unity, du bouton chronomètre ou de la simulation. */
function wireExperimentEvents({ bus, session, group, results, bridge }) {
  bus.on(EVENTS.experimentStarted, ({ source } = {}) => {
    if (session.start()) {
      if (!results.save(session.toResult())) showToast('Le début de la visite n’a pas pu être enregistré. Une nouvelle tentative aura lieu à la fin.', { tone: 'error' });
      showToast(source === 'unity' ? 'Entrée dans la forêt : chronomètre lancé.' : 'Chronomètre lancé automatiquement.', { tone: 'success' });
    }
  });
  bus.on(EVENTS.trustZoneExit, ({ count } = {}) => session.recordTrustZoneExit(count));
  bus.on(EVENTS.experimentCompleted, (payload = {}) => {
    const result = session.complete({ exitFound: payload.exitFound !== false });
    if (!result) return;
    bridge?.endExperiment();
    const saved = results.save(result);
    if (!saved) {
      showLoadError('Enregistrement impossible. Libérez de l’espace, puis réessayez sans fermer cette page.');
      const retry = $('#retry-button');
      const saveButton = retry.cloneNode(true); retry.replaceWith(saveButton);
      saveButton.textContent = 'Réessayer l’enregistrement';
      saveButton.onclick = () => { if (results.save(result)) { $('#load-error').hidden = true; showCompletion(result, group, payload.manual === true); } };
      return;
    }
    showCompletion(result, group, payload.manual === true);
  });
  bus.on(EVENTS.unityWarning, ({ message, type }) => {
    if (type === 'error') session.fail(String(message));
  });
  bus.on(EVENTS.unityError, ({ message }) => showLoadError(message));
}

/** Résumé des indicateurs de la visite (KPI), affiché à la fin sur le rendu figé. */
function showCompletion(result, group, manual) {
  $('#completion-link').href = afterUrl(result.sessionId);
  $('#completion-title').textContent = result.completed ? 'Visite terminée' : 'Visite interrompue';
  $('#completion-subtitle').textContent = `${group.label} — ${group.title} · session ${result.sessionCode}`;
  const exits = result.trustZoneExitCount;
  const kpis = [
    createMetricCard({ label: 'Durée de la visite', value: formatDuration(result.totalDurationSeconds), iconName: 'clock' }),
    createMetricCard({
      label: 'Sorties de la zone de confiance',
      value: String(exits),
      hint: `Au-delà de ${meters(EXPERIMENT.trustZone.stopMeters)} du robot`,
      iconName: 'exit'
    }),
    createMetricCard({
      label: 'Sortie de la forêt',
      value: result.completed ? 'Trouvée' : 'Non trouvée',
      hint: manual ? 'Chronomètre arrêté manuellement' : undefined,
      iconName: result.completed ? 'check' : 'alert'
    }),
    createMetricCard({ label: 'Lumière du robot', value: group.title, iconName: LIGHT_MODE_ICON[group.lightMode] })
  ];
  $('#completion-kpis').replaceChildren(...kpis);
  $('#simulation').hidden = true;
  $('#completion').hidden = false;
  $('#completion-title').focus();
}

/**
 * Chronomètre : démarre seul à l'entrée dans la forêt (aucun clic).
 * Avant → « Départ à l'entrée en forêt » (inactif) ; en cours → temps écoulé, un clic arrête la visite ;
 * terminé → temps final figé.
 */
function mountChronometer({ bus, session, bridge }) {
  const label = el('span', { text: 'Départ à l’entrée en forêt' });
  const time = el('span', { className: 'chrono__time', text: '00:00', hidden: true });
  const button = /** @type {HTMLButtonElement} */ (el('button', { type: 'button', className: 'button button--secondary chrono' }, [icon('clock'), label, time]));
  $('#bar-actions').replaceChildren(button);

  button.addEventListener('click', async () => {
    if (session.state !== SESSION_STATES.running) return;
    // Avec la liaison Unity, la sortie est détectée automatiquement : un arrêt manuel est une interruption.
    // Sans liaison (simulation, build sans pont), l'arrêt marque l'arrivée à la sortie.
    const unityDetectsExit = Boolean(bridge?.bridgeReady);
    const confirmed = await confirmDialog({
      title: 'Arrêter le chronomètre ?',
      message: unityDetectsExit
        ? 'La sortie sera détectée automatiquement. Arrêter maintenant enregistre la visite comme interrompue (sortie non trouvée).'
        : 'La visite sera enregistrée comme terminée, sortie atteinte.',
      confirmLabel: 'Arrêter'
    });
    if (confirmed && session.state === SESSION_STATES.running) {
      bus.emit(EVENTS.experimentCompleted, { exitFound: !unityDetectsExit, manual: true });
    }
  });

  let ticker = 0;
  const render = () => {
    const { state } = session;
    const running = state === SESSION_STATES.running;
    const done = state === SESSION_STATES.completed;
    time.textContent = formatClock(session.elapsedMs);
    time.hidden = !(running || done);
    label.textContent = running ? 'Arrêter' : done ? 'Temps' : 'Départ à l’entrée en forêt';
    button.classList.toggle('is-running', running);
    button.disabled = !running;
  };
  bus.on(EVENTS.sessionStateChanged, ({ state }) => {
    clearInterval(ticker);
    if (state === SESSION_STATES.running) ticker = setInterval(render, 250);
    render();
  });
  render();
}

/** Empêche de quitter une session en cours par erreur. */
function guardNavigation(session) {
  window.addEventListener('beforeunload', (event) => {
    if (session.state === SESSION_STATES.running) event.preventDefault();
  });
  $('#quit-link').addEventListener('click', async (event) => {
    if (session.state !== SESSION_STATES.running) return;
    event.preventDefault();
    const confirmed = await confirmDialog({ title: 'Quitter l’expérience ?', message: 'Le questionnaire avant reste enregistré. La visite en cours sera à recommencer.', confirmLabel: 'Quitter' });
    if (confirmed) {
      session.fail('Session quittée par le facilitateur.');
      navigate('index.html');
    }
  });
}

/** Charge Unity et suit la liaison avec ExperimentBridge.cs. */
function loadUnity({ bus, session, bridge, group }) {
  if (!supportsWebGL2()) {
    session.fail('WebGL 2 indisponible.');
    return showLoadError('Ce navigateur ne prend pas en charge WebGL 2. Ouvrez la page dans Chrome, Edge, Firefox ou Safari récent.');
  }
  $('#loader-group').textContent = `${group.label} — ${group.title}`;
  $('#loader-hint').textContent = isMobileDevice()
    ? `Environ ${UNITY.approximateDownloadMb} Mo au premier lancement : privilégiez le Wi-Fi.`
    : `Environ ${UNITY.approximateDownloadMb} Mo au premier lancement, puis mis en cache.`;
  $('#loader').hidden = false;
  $('#retry-button').addEventListener('click', () => window.location.reload());

  bus.on(EVENTS.unityProgress, ({ progress }) => showProgress(progress));
  bus.on(EVENTS.unityReady, () => {
    $('#loader').hidden = true;
    session.markReady();
    // Build sans ExperimentBridge : l'entrée en forêt n'est pas signalée, le chronomètre démarre seul.
    setTimeout(() => {
      if (!bridge.bridgeReady) bus.emit(EVENTS.experimentStarted, { source: 'auto' });
    }, BRIDGE_TIMEOUT_MS);
  });

  bridge.installJsApi();
  session.markLoading();
  bridge.load().catch((error) => {
    session.fail(error.message);
    showLoadError(`${error.message || 'Erreur inconnue.'} Vérifiez la connexion puis réessayez.`);
  });
}

/** Mode simulation : la distance est pilotée au curseur, la zone de confiance est calculée en JS. */
function startSimulation({ bus, session }) {
  $('#stage').classList.add('stage--simulation');
  $('#simulation').hidden = false;
  const tracker = new TrustZoneTracker({ onExit: (count) => bus.emit(EVENTS.trustZoneExit, { count }) });
  bus.on(EVENTS.sessionStateChanged, ({ state }) => {
    if (state === SESSION_STATES.ready) bus.emit(EVENTS.experimentStarted, { source: 'auto' });
  });
  const input = /** @type {HTMLInputElement} */ ($('#distance-input'));
  const robotStates = { [ZONE.inside]: 'Guiding', [ZONE.slowdown]: 'Guiding', [ZONE.outside]: 'Lost' };

  const update = () => {
    const distance = Number(input.value);
    $('#distance-output').textContent = meters(distance);
    bus.emit(EVENTS.playerDistance, { distance });
    if (session.state !== SESSION_STATES.running) return;
    const { zone } = tracker.update(distance);
    $('#zone-output').textContent = ZONE_LABEL[zone];
    bus.emit(EVENTS.robotStateChanged, { state: robotStates[zone] });
  };
  input.addEventListener('input', update);
  bus.on(EVENTS.sessionStateChanged, ({ state }) => state === SESSION_STATES.running && update());
  session.markReady();
}

init();
