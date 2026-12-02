import { existsSync, mkdirSync, readFileSync } from 'node:fs';
import { spawnSync } from 'node:child_process';
import { resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const root = fileURLToPath(new URL('../', import.meta.url));
const version = readFileSync(resolve(root, 'ProjectSettings/ProjectVersion.txt'), 'utf8')
  .match(/^m_EditorVersion: (.+)$/m)[1].trim();
const editor = process.env.UNITY_EDITOR ??
  `/Applications/Unity/Hub/Editor/${version}/Unity.app/Contents/MacOS/Unity`;
if (!existsSync(editor)) throw new Error('Set UNITY_EDITOR to the Unity executable with Web Build Support installed.');
mkdirSync(resolve(root, 'Logs'), { recursive: true });
const log = resolve(root, 'Logs/WebGLBuild.log');
console.log(`Compiling Unity ${version}. Build log: ${log}`);
const result = spawnSync(editor, [
  '-batchmode', '-nographics', '-quit', '-projectPath', root,
  '-buildTarget', 'WebGL', '-executeMethod', 'ICX8WebBuild.Build', '-logFile', log
], { cwd: root, stdio: 'inherit' });
if (result.error) throw result.error;
if (result.status !== 0) throw new Error(`Unity build failed. See ${log}`);
await import('./prepare-web.mjs');
