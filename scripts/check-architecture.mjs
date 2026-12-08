import { existsSync, readFileSync, readdirSync } from 'node:fs';
import { dirname, relative, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { execFileSync } from 'node:child_process';

const root = fileURLToPath(new URL('../', import.meta.url));
const source = resolve(root, 'web/site/src');
function filesIn(directory) {
  return readdirSync(directory, { withFileTypes: true }).flatMap((entry) => {
    const path = resolve(directory, entry.name);
    return entry.isDirectory() ? filesIn(path) : [path];
  });
}
const graph = new Map();
const failures = [];
for (const path of filesIn(source).filter((path) => path.endsWith('.js'))) {
  const name = relative(source, path);
  const text = readFileSync(path, 'utf8');
  execFileSync(process.execPath, ['--check', path], { stdio: 'pipe' });
  const dependencies = [...text.matchAll(/(?:from\s+|import\s*\()(['"])(\.[^'"]+)\1/g)]
    .map((match) => resolve(dirname(path), match[2]));
  graph.set(path, dependencies);
  for (const dependency of dependencies) {
    const target = relative(source, dependency);
    if (!existsSync(dependency)) failures.push(`${name} : import absent ${target}`);
    if (target.startsWith('pages/')) failures.push(`${name} : une page ne doit pas être importée par un module`);
    if (name.startsWith('shared/') && /^(features|integrations)\//.test(target)) failures.push(`${name} : le code partagé dépend de ${target}`);
  }
}
const visited = new Set();
function visit(path, stack = new Set()) {
  if (stack.has(path)) { failures.push(`Dépendance circulaire : ${relative(source, path)}`); return; }
  if (visited.has(path)) return;
  const next = new Set([...stack, path]);
  for (const dependency of graph.get(path) ?? []) visit(dependency, next);
  visited.add(path);
}
for (const path of graph.keys()) visit(path);
for (const path of filesIn(resolve(root, 'web/site')).filter((path) => path.endsWith('.html'))) {
  for (const [, target] of readFileSync(path, 'utf8').matchAll(/(?:src|href)="([^"?#]+)(?:[?#][^"]*)?"/g)) {
    if (/^(https?:|data:|\/)/.test(target)) continue;
    if (!existsSync(resolve(dirname(path), target))) failures.push(`${relative(root, path)} : fichier absent ${target}`);
  }
}
if (failures.length) throw new Error(failures.join('\n'));
console.log(`Architecture vérifiée : ${graph.size} modules, imports et liens valides, aucune dépendance circulaire.`);
