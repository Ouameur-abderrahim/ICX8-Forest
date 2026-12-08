import { createHash } from 'node:crypto';
import { execFileSync } from 'node:child_process';
import { existsSync, readFileSync, readdirSync } from 'node:fs';
import { join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const root = fileURLToPath(new URL('../', import.meta.url));
const output = resolve(root, 'web-dist');
if (!existsSync(join(output, 'index.html')) || !existsSync(resolve(root, 'web/build-info.json')))
  throw new Error('Missing Unity Web export. On a machine with Unity, run npm run web:build and commit web-dist/ and web/*.json. Cloudflare cannot compile Unity sources.');
const { files } = JSON.parse(readFileSync(resolve(root, 'web/build-info.json'), 'utf8'));
const manifest = JSON.parse(readFileSync(resolve(root, 'web/asset-manifest.json'), 'utf8'));
const hash = (bytes) => createHash('sha256').update(bytes).digest('hex');
const actual = readdirSync(output, { recursive: true, withFileTypes: true }).filter((entry) => entry.isFile());
if (actual.length !== Object.keys(files).length) throw new Error('Unexpected or missing files in web-dist. Run npm run web:prepare.');
for (const [name, expected] of Object.entries(files)) {
  const bytes = readFileSync(join(output, name));
  if (bytes.length > 25 * 1024 * 1024) throw new Error(`Asset exceeds Cloudflare limit: ${name}`);
  if (bytes.length !== expected.size || hash(bytes) !== expected.sha256)
    throw new Error(`Incomplete or modified web asset: ${name}`);
}
for (const [name, asset] of Object.entries(manifest)) {
  let total = 0;
  const combined = createHash('sha256');
  for (const part of asset.parts) {
    const bytes = readFileSync(join(output, part.path.slice(1)));
    if (bytes.length !== part.size || hash(bytes) !== part.sha256) throw new Error(`Invalid chunk: ${part.path}`);
    total += bytes.length;
    combined.update(bytes);
  }
  if (total !== asset.size || combined.digest('hex') !== asset.sha256) throw new Error(`Invalid reconstructed asset: ${name}`);
}
if (!existsSync(join(output, 'play.html')) || !readFileSync(join(output, 'play.html'), 'utf8').includes('createUnityInstance'))
  throw new Error('play.html is not a Unity player.');
const page = (name) => existsSync(join(output, name)) ? readFileSync(join(output, name), 'utf8') : '';
if (!page('index.html').includes('src/pages/home.js') || !page('src/shared/core/Router.js').includes('experience.html'))
  throw new Error('index.html is not the group selection page that opens experience.html.');
if (!page('experience.html').includes('src/pages/experience.js') || !page('results.html').includes('src/pages/dashboard.js') || !page('questionnaire.html').includes('src/pages/questionnaire.js'))
  throw new Error('experience.html, questionnaire.html or results.html is missing. Run npm run site:sync.');
// Validate the browser entrypoints as well as modules exercised by unit tests.
for (const name of Object.keys(files).filter((name) => name.startsWith('src/') && name.endsWith('.js'))) {
  execFileSync(process.execPath, ['--check', join(output, name)], { stdio: 'pipe' });
}
const loader = page('src/config/environment.js').match(/BUILD_URL = '([^']+)'/)?.[1];
if (!loader || !existsSync(join(output, loader, 'WebGL.loader.js')))
  throw new Error('src/config/environment.js does not point to the Unity loader in web-dist.');
console.log(`Web export verified: ${Object.keys(files).length} assets; all within Cloudflare's size limit.`);
