// Shared description of the web interface published next to the Unity export.
import { readdirSync } from 'node:fs';
import { join, relative, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

export const root = fileURLToPath(new URL('../../', import.meta.url));
export const siteSource = resolve(root, 'web/site');

/** Paths produced by the Unity export (never touched when the site is synchronised). */
export const isUnityAsset = (name) =>
  name === 'play.html' || name === '_headers' || /^(Build|TemplateData|StreamingAssets|_chunks)\//.test(name);

/** Site files as POSIX paths relative to web/site, dotfiles excluded, sorted. */
export function siteFiles(directory = siteSource) {
  const out = [];
  for (const entry of readdirSync(directory, { withFileTypes: true }).sort((a, b) => a.name.localeCompare(b.name))) {
    if (entry.name.startsWith('.')) continue;
    const path = join(directory, entry.name);
    if (entry.isDirectory()) out.push(...siteFiles(path));
    else if (entry.isFile()) out.push(relative(siteSource, path).split('\\').join('/'));
  }
  return out;
}
