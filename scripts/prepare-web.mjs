import { createHash } from 'node:crypto';
import { execFileSync } from 'node:child_process';
import { existsSync, mkdirSync, readFileSync, readdirSync, rmSync, writeFileSync } from 'node:fs';
import { dirname, join, relative, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { isUnityAsset, siteFiles, siteSource } from './lib/site.mjs';

const root = fileURLToPath(new URL('../', import.meta.url));
const source = resolve(root, process.env.ICX8_WEB_OUTPUT ?? 'Build/WebGL');
const output = resolve(root, 'web-dist');
const chunkSize = 20 * 1024 * 1024; // Below Cloudflare's 25 MiB per asset limit.
const hash = (bytes) => createHash('sha256').update(bytes).digest('hex');
const index = join(source, 'index.html');
if (!existsSync(index) || !readFileSync(index, 'utf8').includes('createUnityInstance'))
  throw new Error('No playable Unity Web export found. Run npm run web:build first.');

function* files(directory) {
  for (const entry of readdirSync(directory, { withFileTypes: true }).sort((a, b) => a.name.localeCompare(b.name))) {
    const path = join(directory, entry.name);
    if (entry.isDirectory()) yield* files(path);
    else if (entry.isFile()) yield path;
    else throw new Error(`Unsupported file: ${path}`);
  }
}
const inputs = [...files(source)];
if (!inputs.some((path) => /\.wasm(?:\.unityweb)?$/.test(path)) ||
    !inputs.some((path) => /\.data(?:\.unityweb)?$/.test(path)))
  throw new Error('Unity export is incomplete: missing .wasm or .data.');

rmSync(output, { recursive: true, force: true });
mkdirSync(output, { recursive: true });
const manifest = {};
const inventory = {};
function save(path, bytes) {
  const destination = join(output, path);
  mkdirSync(dirname(destination), { recursive: true });
  writeFileSync(destination, bytes);
  inventory[path] = { size: bytes.length, sha256: hash(bytes) };
}
for (const path of inputs) {
  let name = relative(source, path).split('\\').join('/');
  if (name === 'index.html') name = 'play.html'; // Unity's own player page; index.html is the group selection.
  const bytes = readFileSync(path);
  if (bytes.length <= chunkSize) {
    save(name, bytes);
    continue;
  }
  const sha256 = hash(bytes);
  if (Math.ceil(bytes.length / chunkSize) > 50)
    throw new Error(`${name} exceeds 50 chunks. Reduce the Unity build size or host this asset in R2.`);
  const parts = [];
  for (let offset = 0; offset < bytes.length; offset += chunkSize) {
    const part = bytes.subarray(offset, offset + chunkSize);
    const partPath = `_chunks/${sha256}/${parts.length}.bin`;
    save(partPath, part);
    parts.push({ path: '/' + partPath, ...inventory[partPath] });
  }
  manifest['/' + name] = {
    size: bytes.length, sha256, parts,
    contentType: name.endsWith('.wasm') ? 'application/wasm' :
      name.endsWith('.js') ? 'application/javascript' : 'application/octet-stream'
  };
  console.log(`${name}: ${(bytes.length / 1024 / 1024).toFixed(1)} MiB, ${parts.length} parts`);
}
// Web interface (index.html, experience.html, results.html, src/, styles/, assets/).
for (const name of siteFiles()) {
  if (isUnityAsset(name)) throw new Error(`web/site/${name} would overwrite a Unity asset.`);
  save(name, readFileSync(join(siteSource, name)));
}
save('_headers', Buffer.from('/_chunks/*\n  Cache-Control: public, max-age=31536000, immutable\n'));
mkdirSync(resolve(root, 'web'), { recursive: true });
writeFileSync(resolve(root, 'web/asset-manifest.json'), JSON.stringify(manifest, null, 2) + '\n');
writeFileSync(resolve(root, 'web/build-info.json'), JSON.stringify({
  sourceCommit: execFileSync('git', ['rev-parse', 'HEAD'], { cwd: root, encoding: 'utf8' }).trim(),
  builtAt: new Date().toISOString(),
  files: inventory
}, null, 2) + '\n');
console.log(`Prepared ${Object.keys(inventory).length} files for Cloudflare.`);
await import('./validate-web.mjs');
