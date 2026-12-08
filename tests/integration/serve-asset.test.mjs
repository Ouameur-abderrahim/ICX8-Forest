import assert from 'node:assert/strict';
import { createHash } from 'node:crypto';
import test from 'node:test';
import { serveAsset } from '../../web/server/serve-asset.mjs';

const parts = ['first-', 'second-', 'third'];
const expected = parts.join('');
const sha256 = createHash('sha256').update(expected).digest('hex');
const manifest = {
  '/Build/forest.data.unityweb': {
    size: expected.length, sha256, contentType: 'application/octet-stream',
    parts: parts.map((part, i) => ({ path: `/_chunks/test/${i}.bin`, size: part.length }))
  }
};
function fixture(failAt = -1) {
  const calls = [];
  return {
    calls,
    binding: { async fetch(request) {
      const path = new URL(request.url).pathname;
      calls.push(path);
      const index = Number(path.match(/\/(\d+)\.bin$/)?.[1]);
      return Number.isNaN(index) || index === failAt
        ? new Response('Not found', { status: 404 }) : new Response(parts[index]);
    } }
  };
}
const request = (options = {}) => new Request('https://forest.example/Build/forest.data.unityweb', options);

test('streams all chunks in order with the original content length and hash', async () => {
  const { binding, calls } = fixture();
  const response = await serveAsset(request(), binding, manifest);
  assert.equal(response.status, 200);
  assert.equal(response.headers.get('Content-Length'), String(expected.length));
  assert.equal(response.headers.get('Content-Type'), 'application/octet-stream');
  assert.equal(response.headers.get('ETag'), `"${sha256}"`);
  assert.equal(response.headers.get('Content-Encoding'), null); // Unity handles decompression.
  assert.equal(calls.length, 1); // Later chunks are fetched only while consuming the stream.
  assert.equal(await response.text(), expected);
  assert.deepEqual(calls, manifest['/Build/forest.data.unityweb'].parts.map((part) => part.path));
});

test('HEAD and conditional requests do not download data', async () => {
  const { binding, calls } = fixture();
  const head = await serveAsset(request({ method: 'HEAD' }), binding, manifest);
  assert.equal(head.status, 200);
  assert.equal(await head.text(), '');
  const cached = await serveAsset(request({ headers: { 'If-None-Match': `W/"${sha256}"` } }), binding, manifest);
  assert.equal(cached.status, 304);
  assert.equal(cached.headers.get('Content-Length'), null);
  assert.deepEqual(calls, []);
});

test('missing first chunk returns an error instead of HTML with a success status', async () => {
  const { binding } = fixture(0);
  const response = await serveAsset(request(), binding, manifest);
  assert.equal(response.status, 502);
});

test('missing later chunk fails the response stream', async () => {
  const { binding } = fixture(1);
  const response = await serveAsset(request(), binding, manifest);
  await assert.rejects(response.arrayBuffer(), /Missing build chunk/);
});

test('ordinary assets and missing paths are delegated to static assets', async () => {
  const { binding, calls } = fixture();
  const response = await serveAsset(new Request('https://forest.example/missing.wasm'), binding, manifest);
  assert.equal(response.status, 404);
  assert.deepEqual(calls, ['/missing.wasm']);
});

test('rejects invalid URLs and unsupported methods', async () => {
  const { binding, calls } = fixture();
  assert.equal((await serveAsset(new Request('https://forest.example/%ZZ'), binding, manifest)).status, 400);
  assert.equal((await serveAsset(request({ method: 'POST' }), binding, manifest)).status, 405);
  assert.deepEqual(calls, []);
});

test('ignores a Range request with a complete 200 response, as permitted by HTTP', async () => {
  const { binding } = fixture();
  const response = await serveAsset(request({ headers: { Range: 'bytes=2-5' } }), binding, manifest);
  assert.equal(response.status, 200);
  assert.equal(await response.text(), expected);
});
