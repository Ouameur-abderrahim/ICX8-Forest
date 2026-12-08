import { UNITY } from '../../config/environment.js';
import { EVENTS } from '../../shared/utils/constants.js';
import { parseDistance } from '../../shared/utils/validators.js';

/** Erreurs du navigateur sans effet sur l'expérience (le jeu continue). */
const BENIGN_ERROR = /pointer ?lock|fullscreen/i;

/**
 * Pont entre la page web et le build Unity WebGL.
 *
 * JS → Unity : `SendMessage("ExperienceManager", <méthode>, <valeur>)`.
 * Unity → JS : le plugin `ForestExperiment.jslib` appelle `window.ForestExperiment.*`.
 *
 * Les messages vers Unity sont mis en file d'attente jusqu'à `onBridgeReady()`, émis par
 * `ExperimentBridge.cs` au démarrage de la scène. Un build sans ce composant ne reçoit donc
 * aucun SendMessage (pas d'erreur « no receiver ») et la page reste utilisable en mode manuel.
 */
export class UnityBridge {
  #canvas;
  #bus;
  #groupId;
  #unity;
  #results;
  #instance = null;
  #bridgeReady = false;
  /** @type {Array<[string, string | number | undefined]>} */
  #queue = [];

  /**
   * @param {object} options
   * @param {HTMLCanvasElement} options.canvas
   * @param {import('../../shared/core/EventBus.js').EventBus} options.bus
   * @param {string} options.groupId Groupe déjà validé.
   * @param {import('../../features/results/ResultsManager.js').ResultsManager} [options.results]
   * @param {typeof UNITY} [options.unity]
   */
  constructor({ canvas, bus, groupId, results, unity = UNITY }) {
    this.#canvas = canvas;
    this.#bus = bus;
    this.#groupId = groupId;
    this.#results = results;
    this.#unity = unity;
  }

  /** `true` lorsque la scène Unity a confirmé la présence d'ExperimentBridge. */
  get bridgeReady() {
    return this.#bridgeReady;
  }

  /**
   * Expose l'API appelée par Unity. À installer avant le chargement du build.
   */
  installJsApi() {
    const bus = this.#bus;
    window.ForestExperiment = Object.freeze({
      /** Lu par Unity au démarrage (repli si SendMessage arrive trop tard). */
      getExperimentalGroup: () => this.#groupId,
      onBridgeReady: () => this.#handleBridgeReady(),
      onExperimentStarted: () => bus.emit(EVENTS.experimentStarted, { source: 'unity' }),
      onTrustZoneExit: (count) => bus.emit(EVENTS.trustZoneExit, { count: Number.parseInt(count, 10) }),
      onExperimentCompleted: (payload) => bus.emit(EVENTS.experimentCompleted, UnityBridge.#parsePayload(payload)),
      onRobotStateChanged: (state) => bus.emit(EVENTS.robotStateChanged, { state: String(state) }),
      onPlayerDistance: (value) => {
        const distance = parseDistance(value);
        if (distance !== null) bus.emit(EVENTS.playerDistance, { distance });
      }
    });
  }

  /**
   * Télécharge le chargeur Unity puis instancie le build dans le canvas.
   * @returns {Promise<void>}
   */
  async load() {
    await this.#injectLoader();
    if (typeof window.createUnityInstance !== 'function') throw new Error('Chargeur Unity invalide.');
    this.#instance = await window.createUnityInstance(
      this.#canvas,
      {
        ...this.#unity.config,
        showBanner: (message, type) => this.#bus.emit(EVENTS.unityWarning, { message, type }),
        // Refus de verrouillage du pointeur ou du plein écran (onglet en arrière-plan, clic trop tôt…) :
        // sans gestionnaire, le chargeur Unity ouvre une alert() bloquante. Erreurs bénignes : on les journalise.
        errorHandler: (message) => {
          if (!BENIGN_ERROR.test(String(message))) return false;
          console.warn('[Forest/Unity] Ignoré :', message);
          return true;
        }
      },
      (progress) => this.#bus.emit(EVENTS.unityProgress, { progress })
    );
    this.#bus.emit(EVENTS.unityReady);
    this.#flush();
  }

  /** @param {string} groupId */
  setExperimentalGroup(groupId) {
    this.#send(this.#unity.methods.setGroup, groupId);
  }

  startExperiment() {
    this.#send(this.#unity.methods.start);
  }

  endExperiment() {
    this.#send(this.#unity.methods.end);
  }

  /**
   * Transmet une distance mesurée hors Unity (capteur externe ou simulation).
   * @param {number} distance
   */
  updatePlayerDistance(distance) {
    const value = parseDistance(distance);
    if (value !== null) this.#send(this.#unity.methods.playerDistance, value);
  }

  registerTrustZoneExit() {
    this.#send(this.#unity.methods.trustZoneExit);
  }

  /**
   * Enregistre un résultat de session dans le stockage du navigateur.
   * @param {object} data
   * @returns {boolean}
   */
  saveResults(data) {
    return this.#results ? this.#results.save(data) : false;
  }

  setFullscreen() {
    this.#instance?.SetFullscreen(1);
  }

  #handleBridgeReady() {
    if (this.#bridgeReady) return;
    this.#bridgeReady = true;
    this.#queue.unshift([this.#unity.methods.setGroup, this.#groupId]);
    this.#bus.emit(EVENTS.bridgeReady);
    this.#flush();
  }

  #send(method, value) {
    this.#queue.push([method, value]);
    this.#flush();
  }

  #flush() {
    if (!this.#instance || !this.#bridgeReady) return;
    while (this.#queue.length) {
      const [method, value] = this.#queue.shift();
      try {
        if (value === undefined) this.#instance.SendMessage(this.#unity.receiver, method);
        else this.#instance.SendMessage(this.#unity.receiver, method, value);
      } catch (error) {
        console.error(`[UnityBridge] ${method} a échoué`, error);
      }
    }
  }

  #injectLoader() {
    return new Promise((resolve, reject) => {
      const script = document.createElement('script');
      script.src = this.#unity.loaderUrl;
      script.async = true;
      script.onload = () => resolve();
      script.onerror = () => reject(new Error('Le chargeur Unity est introuvable.'));
      document.head.append(script);
    });
  }

  static #parsePayload(payload) {
    if (!payload) return {};
    if (typeof payload === 'object') return payload;
    try {
      return JSON.parse(payload);
    } catch {
      return {};
    }
  }
}
