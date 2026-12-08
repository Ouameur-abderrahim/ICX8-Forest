import manifest from '../asset-manifest.json';
import { serveAsset } from './serve-asset.mjs';

export default {
  fetch(request, env) {
    return serveAsset(request, env.ASSETS, manifest);
  }
};
