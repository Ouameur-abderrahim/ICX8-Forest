import { createHash } from 'node:crypto';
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
if (!readFileSync(join(output, 'index.html'), 'utf8').includes('launcher.js') ||
    !readFileSync(join(output, 'launcher.js'), 'utf8').includes('play.html'))
  throw new Error('index.html is not the start screen that opens play.html.');
console.log(`Web export verified: ${Object.keys(files).length} assets; all within Cloudflare's size limit.`);
