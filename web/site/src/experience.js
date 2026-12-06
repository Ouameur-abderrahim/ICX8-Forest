/**
 * Page d'expérience (experience.html?group=G1|G2|G3).
 *
 * 1. Valide le paramètre `group` ; s'il est invalide, Unity n'est jamais chargé.
 * 2. Mémorise la condition dans sessionStorage et l'affiche.
 * 3. Charge le build Unity et lui transmet la condition (UnityBridge).
 * 4. Démarre le chronomètre au signal « expérience commencée » de Unity.
 * 5. À la sortie, fige les mesures, les enregistre et ouvre l'écran de résultats.
 *
 * `&simulate=1` remplace Unity par un curseur de distance (démonstration et recette).
 */
import { EXPERIMENT } from './config/experiment.js';
import { getGroup, signalForRobotState } from './config/groups.js';
import { UNITY } from './config/environment.js';
import { createButton } from './components/Button.js';
import { createMetricCard } from './components/MetricCard.js';
import { confirmDialog } from './components/Modal.js';
import { createStatusBadge } from './components/StatusBadge.js';
import { showToast } from './components/Toast.js';
import { LIGHT_MODE_ICON } from './components/icons.js';
import { EventBus } from './core/EventBus.js';
import { getParam, navigate, resultsUrl } from './core/Router.js';
import { StorageService } from './core/StorageService.js';
import { ExperimentSession } from './experiment/ExperimentSession.js';
import { ResultsManager } from './experiment/ResultsManager.js';
import { TrustZoneTracker, ZONE } from './experiment/TrustZoneTracker.js';
import { UnityBridge } from './experiment/UnityBridge.js';
import { isMobileDevice, supportsWebGL2 } from './utils/browserSupport.js';
import { EVENTS, ROBOT_SIGNAL, SESSION_STATES, STORAGE_KEYS } from './utils/constants.js';
import { $ } from './utils/dom.js';
import { parseGroupId } from './utils/validators.js';
import { formatClock } from './utils/formatTime.js';

const REDIRECT_DELAY_MS = 6000;
const meters = (value) => `${value.toLocaleString('fr-FR')} m`;
const BRIDGE_TIMEOUT_MS = 8000;

const STATUS_VIEW = {
  [SESSION_STATES.idle]: ['Préparation', 'neutral', 'info'],
  [SESSION_STATES.loading]: ['Chargement', 'info', 'loader'],
  [SESSION_STATES.ready]: ['Prêt — en attente du départ', 'info', 'clock'],
  [SESSION_STATES.running]: ['Expérience en cours', 'success', 'play'],
  [SESSION_STATES.completed]: ['Terminée', 'success', 'check'],
  [SESSION_STATES.error]: ['Erreur', 'danger', 'alert']
};

const ZONE_SHORT = { [ZONE.inside]: 'dans la zone', [ZONE.slowdown]: 'ralentit', [ZONE.outside]: 'hors zone' };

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

/** Cartes de mesures du panneau facilitateur. */
function mountMetrics(group) {
  const metrics = {
    session: createMetricCard({ label: 'Session', value: '—', iconName: 'info' }),
    time: createMetricCard({ label: 'Temps', value: '00:00', iconName: 'clock' }),
    exits: createMetricCard({ label: 'Sorties de zone', value: '0', iconName: 'exit', hint: `Rayon ${meters(EXPERIMENT.trustZone.radiusMeters)}, arrêt au-delà de ${meters(EXPERIMENT.trustZone.stopMeters)}` }),
    signal: createMetricCard({ label: 'Signal du robot', value: group.robotLightEnabled ? 'En attente' : 'Lumière désactivée', iconName: LIGHT_MODE_ICON[group.lightMode] }),
    distance: createMetricCard({ label: 'Distance au robot', value: '—', iconName: 'exit' }),
    bridge: createMetricCard({ label: 'Liaison Unity', value: '—', iconName: 'info' })
  };
  $('#metrics').replaceChildren(...Object.values(metrics));
  return metrics;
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
  $('#facilitator').hidden = false;

  const results = new ResultsManager(new StorageService(globalThis.localStorage));
  const bus = new EventBus();
  const session = new ExperimentSession({ groupId: group.id, sessionCode: results.nextSessionCode(), bus });
  const statusBadge = mountStatusBar(group);
  const metrics = mountMetrics(group);
  metrics.session.setValue(session.toResult().sessionCode);
  if (!results.persistent) showToast('Stockage local indisponible : exportez les résultats avant de fermer la page.', { tone: 'error', duration: 8000 });

  const simulate = getParam('simulate') === '1';
  const bridge = simulate ? null : new UnityBridge({ canvas: $('#unity-canvas'), bus, groupId: group.id, results });

  wireSessionView({ bus, session, statusBadge, metrics });
  wireExperimentEvents({ bus, session, group, metrics, results, bridge });
  mountActions({ bus, session, bridge });
  guardNavigation(session);

  if (simulate) startSimulation({ bus, session, metrics });
  else loadUnity({ bus, session, bridge, group, metrics });
}

/** Met à jour l'état visible et le chronomètre à chaque changement de session. */
function wireSessionView({ bus, session, statusBadge, metrics }) {
  let ticker = 0;
  bus.on(EVENTS.sessionStateChanged, ({ state }) => {
    statusBadge.update(...STATUS_VIEW[state]);
    document.body.dataset.sessionState = state;
    clearInterval(ticker);
    if (state === SESSION_STATES.running) ticker = setInterval(() => metrics.time.setValue(formatClock(session.elapsedMs)), 250);
    metrics.time.setValue(formatClock(session.elapsedMs));
  });
  bus.on(EVENTS.sessionUpdated, (data) => metrics.exits.setValue(String(data.trustZoneExitCount)));
}

/** Événements de l'expérience, qu'ils viennent de Unity, du facilitateur ou de la simulation. */
function wireExperimentEvents({ bus, session, group, metrics, results, bridge }) {
  bus.on(EVENTS.experimentStarted, ({ source } = {}) => {
    if (session.start()) showToast(source === 'unity' ? 'Départ détecté : chronomètre lancé.' : 'Chronomètre lancé manuellement.', { tone: 'success' });
  });
  bus.on(EVENTS.trustZoneExit, ({ count } = {}) => session.recordTrustZoneExit(count));
  // Même règle que ForestExperienceManager.CurrentSignal : hors zone de confiance → signal « outside ».
  // Comme Unity, la règle « hors zone » ne s'applique qu'une fois la visite guidée commencée.
  let robotState = 'Hidden';
  let outside = false;
  let guidanceStarted = false;
  const showSignal = () => metrics.signal.setValue(!group.robotLightEnabled ? 'Lumière désactivée'
    : outside && guidanceStarted && !['Hidden', 'Success'].includes(robotState) ? group.signals[ROBOT_SIGNAL.outside].label
    : signalForRobotState(group.id, robotState).label);
  bus.on(EVENTS.robotStateChanged, ({ state }) => {
    robotState = state;
    guidanceStarted ||= state === 'Guiding';
    showSignal();
  });
  bus.on(EVENTS.trustZoneChanged, ({ isOutside }) => { outside = isOutside; showSignal(); });
  bus.on(EVENTS.experimentCompleted, (payload = {}) => {
    const result = session.complete({ exitFound: payload.exitFound !== false });
    if (!result) return;
    if (bridge) bridge.saveResults(result);
    else results.save(result);
    showCompletion(result);
  });
  bus.on(EVENTS.unityWarning, ({ message, type }) => {
    if (type === 'error') session.fail(String(message));
  });
  bus.on(EVENTS.unityError, ({ message }) => showLoadError(message));
}

/** Écran de fin puis redirection vers l'écran de résultats persistant. */
function showCompletion(result) {
  const url = resultsUrl(result.sessionId);
  $('#completion-link').href = url;
  $('#completion-title').textContent = result.completed ? 'Expérience terminée' : 'Expérience interrompue';
  $('#completion').hidden = false;
  $('#completion-link').focus();
  setTimeout(() => navigate(url, { replace: true }), REDIRECT_DELAY_MS);
}

/** Commandes du facilitateur (barre supérieure et panneau). */
function mountActions({ bus, session, bridge }) {
  const start = createButton({ label: 'Démarrer le chronomètre', variant: 'secondary', iconName: 'play', onClick: () => {
    bridge?.startExperiment();
    bus.emit(EVENTS.experimentStarted, { source: 'facilitator' });
  } });
  const finish = createButton({ label: 'Sortie atteinte', variant: 'primary', iconName: 'check', onClick: () => {
    bridge?.endExperiment();
    bus.emit(EVENTS.experimentCompleted, { exitFound: true });
  } });
  const abort = createButton({ label: 'Interrompre', variant: 'danger', iconName: 'alert', onClick: async () => {
    const confirmed = await confirmDialog({ title: 'Interrompre la session ?', message: 'La session sera enregistrée comme non terminée (sortie non trouvée).', confirmLabel: 'Interrompre' });
    if (confirmed) bus.emit(EVENTS.experimentCompleted, { exitFound: false });
  } });
  $('#facilitator-actions').replaceChildren(start, finish, abort);

  const sync = () => {
    start.disabled = session.state !== SESSION_STATES.ready;
    finish.disabled = abort.disabled = session.state !== SESSION_STATES.running;
  };
  bus.on(EVENTS.sessionStateChanged, sync);
  sync();

  if (bridge) {
    $('#bar-actions').append(createButton({ label: 'Plein écran', variant: 'ghost', iconName: 'expand', onClick: () => bridge.setFullscreen() }));
  }
}

/** Empêche de quitter une session en cours par erreur. */
function guardNavigation(session) {
  window.addEventListener('beforeunload', (event) => {
    if (session.state === SESSION_STATES.running) event.preventDefault();
  });
  $('#quit-link').addEventListener('click', async (event) => {
    if (session.state !== SESSION_STATES.running) return;
    event.preventDefault();
    const confirmed = await confirmDialog({ title: 'Quitter l’expérience ?', message: 'La session en cours ne sera pas enregistrée.', confirmLabel: 'Quitter' });
    if (confirmed) {
      session.fail('Session quittée par le facilitateur.');
      navigate('index.html');
    }
  });
}

/** Charge Unity et suit la liaison avec ExperimentBridge.cs. */
function loadUnity({ bus, session, bridge, group, metrics }) {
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
  bus.on(EVENTS.bridgeReady, () => metrics.bridge.setValue('Connectée'));
  // Affichage seulement : les sorties sont comptées par Unity (TrustZoneTracker.cs), même algorithme.
  const zoneView = new TrustZoneTracker();
  bus.on(EVENTS.playerDistance, ({ distance }) => {
    const { zone } = zoneView.update(distance);
    bus.emit(EVENTS.trustZoneChanged, { isOutside: zoneView.isOutside });
    metrics.distance.setValue(`${meters(Math.round(distance * 10) / 10)} · ${ZONE_SHORT[zone]}`);
  });
  bus.on(EVENTS.unityReady, () => {
    $('#loader').hidden = true;
    session.markReady();
    metrics.bridge.setValue(bridge.bridgeReady ? 'Connectée' : 'En attente…');
    setTimeout(() => {
      if (!bridge.bridgeReady) metrics.bridge.setValue('Non détectée : départ manuel');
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
function startSimulation({ bus, session, metrics }) {
  $('#stage').classList.add('stage--simulation');
  $('#simulation').hidden = false;
  $('details.facilitator__details').open = true;
  metrics.bridge.setValue('Simulation');
  const tracker = new TrustZoneTracker({ onExit: (count) => bus.emit(EVENTS.trustZoneExit, { count }) });
  const input = /** @type {HTMLInputElement} */ ($('#distance-input'));
  const robotStates = { [ZONE.inside]: 'Guiding', [ZONE.slowdown]: 'Guiding', [ZONE.outside]: 'Lost' };

  const update = () => {
    const distance = Number(input.value);
    metrics.distance.setValue(meters(distance));
    $('#distance-output').textContent = meters(distance);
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
