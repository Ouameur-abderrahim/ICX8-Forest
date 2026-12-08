// Copies web/site into web-dist without rebuilding or re-chunking the Unity export.
// Use after changing the web interface only: npm run site:sync
import { createHash } from 'node:crypto';
import { mkdirSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { dirname, join, resolve } from 'node:path';
import { isUnityAsset, root, siteFiles, siteSource } from './lib/site.mjs';

const output = resolve(root, 'web-dist');
const infoPath = resolve(root, 'web/build-info.json');
const info = JSON.parse(readFileSync(infoPath, 'utf8'));
const hash = (bytes) => createHash('sha256').update(bytes).digest('hex');

// Remove the previously published interface (former launcher included), keep every Unity asset.
for (const name of Object.keys(info.files)) {
  if (isUnityAsset(name)) continue;
  rmSync(join(output, name), { force: true });
  delete info.files[name];
}
for (const name of siteFiles()) {
  if (isUnityAsset(name)) throw new Error(`web/site/${name} would overwrite a Unity asset.`);
  const bytes = readFileSync(join(siteSource, name));
  const destination = join(output, name);
  mkdirSync(dirname(destination), { recursive: true });
  writeFileSync(destination, bytes);
  info.files[name] = { size: bytes.length, sha256: hash(bytes) };
}
info.files = Object.fromEntries(Object.entries(info.files).sort(([a], [b]) => a.localeCompare(b)));
info.siteSyncedAt = new Date().toISOString();
writeFileSync(infoPath, JSON.stringify(info, null, 2) + '\n');
console.log(`Synchronised ${siteFiles().length} interface files into web-dist.`);
await import('./validate-web.mjs');
