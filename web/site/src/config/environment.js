/**
 * Emplacement du build Unity WebGL et noms des objets C# appelés par le pont JavaScript.
 * Les chemins sont ceux de `web-dist/` : le Worker Cloudflare y réassemble le fichier `.data` découpé.
 */
import { deepFreeze } from '../shared/utils/deepFreeze.js';

const BUILD_URL = 'Build';

export const UNITY = deepFreeze({
  loaderUrl: `${BUILD_URL}/WebGL.loader.js`,
  config: {
    dataUrl: `${BUILD_URL}/WebGL.data.unityweb`,
    frameworkUrl: `${BUILD_URL}/WebGL.framework.js.unityweb`,
    codeUrl: `${BUILD_URL}/WebGL.wasm.unityweb`,
    streamingAssetsUrl: 'StreamingAssets',
    companyName: 'DefaultCompany',
    productName: 'ICX8',
    productVersion: '0.1.0'
  },
  /** GameObject de la scène qui porte ForestExperienceManager et ExperimentBridge. */
  receiver: 'ExperienceManager',
  methods: {
    setGroup: 'SetExperimentalGroup',
    start: 'StartExperiment',
    end: 'EndExperiment',
    playerDistance: 'UpdatePlayerDistance',
    trustZoneExit: 'RegisterTrustZoneExit'
  },
  approximateDownloadMb: 240
});
