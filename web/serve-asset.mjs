// Stream consecutive static chunks instead of buffering the complete Unity data file in a Worker.
export async function serveAsset(request, binding, manifest) {
  const url = new URL(request.url);
  let pathname;
  try { pathname = decodeURIComponent(url.pathname); }
  catch { return new Response('Invalid URL', { status: 400 }); }
  if (!Object.hasOwn(manifest, pathname)) return binding.fetch(request);
  if (request.method !== 'GET' && request.method !== 'HEAD')
    return new Response('Method not allowed', { status: 405, headers: { Allow: 'GET, HEAD' } });

  const asset = manifest[pathname];
  const etag = '"' + asset.sha256 + '"';
  const headers = new Headers({
    'Content-Type': asset.contentType,
    'Content-Length': String(asset.size),
    'Cache-Control': 'public, max-age=0, must-revalidate',
    'ETag': etag,
    'X-Content-Type-Options': 'nosniff'
  });
  if ((request.headers.get('If-None-Match') ?? '').split(',').some((value) =>
    value.trim() === '*' || value.trim().replace(/^W\//, '') === etag)) {
    headers.delete('Content-Length');
    return new Response(null, { status: 304, headers });
  }
  if (request.method === 'HEAD') return new Response(null, { headers });

  async function fetchPart(part) {
    const response = await binding.fetch(new Request(new URL(part.path, url.origin)));
    if (!response.ok || !response.body) throw new Error(`Missing build chunk: ${part.path}`);
    return response;
  }
  let first;
  try { first = await fetchPart(asset.parts[0]); }
  catch { return new Response('Web build asset unavailable', { status: 502 }); }
  // Cloudflare's native stream preserves Content-Length and avoids a JS loop per network packet.
  const { readable, writable } = typeof FixedLengthStream === 'function'
    ? new FixedLengthStream(asset.size) : new TransformStream();
  async function pump() {
    for (let i = 0; i < asset.parts.length; i++) {
      const response = i === 0 ? first : await fetchPart(asset.parts[i]);
      await response.body.pipeTo(writable, { preventClose: true });
    }
    await writable.close();
  }
  void pump().catch(async (error) => {
    try { await writable.abort(error); } catch { /* The client may have cancelled already. */ }
  });
  return new Response(readable, { headers });
}
