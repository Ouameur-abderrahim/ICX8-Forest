import assert from 'node:assert/strict';
import { test } from 'node:test';
import { readdirSync } from 'node:fs';
import { fileURLToPath, pathToFileURL } from 'node:url';
import { join } from 'node:path';

const source = fileURLToPath(new URL('../../web/site/src/', import.meta.url));
function modules(directory) {
  return readdirSync(directory, { withFileTypes: true }).flatMap((entry) => {
    if (entry.name === 'pages') return [];
    const path = join(directory, entry.name);
    return entry.isDirectory() ? modules(path) : path.endsWith('.js') ? [path] : [];
  });
}

test('les modules réutilisables se chargent sans navigateur ni initialisation de page', async () => {
  const paths = modules(source);
  assert.ok(paths.length > 0);
  for (const path of paths) await import(pathToFileURL(path).href);
});
