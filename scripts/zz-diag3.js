const https = require('https');
function get(u, h) {
  return new Promise(res => {
    https.get(u, { headers: h }, r => {
      let d = ''; r.on('data', c => d += c);
      r.on('end', () => res({ s: r.statusCode, b: d }));
    }).on('error', e => res({ s: 0, b: e.message }));
  });
}
function post(u, b, h) {
  return new Promise(res => {
    const hh = { 'Content-Type': 'application/json', ...h };
    const q = https.request(u, { method: 'POST', headers: hh }, r => {
      let d = ''; r.on('data', c => d += c);
      r.on('end', () => { try { res({ s: r.statusCode, j: JSON.parse(d) }); } catch (e) { res({ s: r.statusCode, b: d }); } });
    });
    q.write(JSON.stringify(b)); q.end();
    q.on('error', e => res({ s: 0, b: e.message }));
  });
}
(async () => {
  const UA = 'Mozilla/5.0 (X11; Linux x86_64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/130.0 Safari/537.36';
  let m = await get('https://music.youtube.com/', { 'User-Agent': UA });
  const visitor = (m.b.match(/"VISITOR_DATA":"([^"]+)"/) || [])[1] || '';
  const version = (m.b.match(/"INNERTUBE_CLIENT_VERSION":"([^"]+)"/) || [])[1] || '1.20231201.01.00';
  const hdrs = { 'User-Agent': UA, 'Origin': 'https://music.youtube.com', 'Referer': 'https://music.youtube.com/', 'X-Goog-Visitor-Id': visitor, 'X-YouTube-Client-Version': version };
  const base = { context: { client: { clientName: 'WEB_REMIX', clientVersion: version, hl: 'en', gl: 'US', visitorData: visitor } } };

  // 1) Full FElibrary raw body
  let r = await post('https://music.youtube.com/youtubei/v1/browse?prettyPrint=false', { ...base, browseId: 'FElibrary' }, hdrs);
  console.log('FElibrary status', r.s);
  const c = r.j?.contents;
  console.log('top-level contents keys:', c ? Object.keys(c) : null);
  if (c) console.log('renderer types:', Object.values(c).map(x => typeof x === 'object' && x !== null && '_messageRenderer' in x ? 'someObject' : (typeof x === 'object' ? x instanceof Object ? 'has-keys' : 'literal') : typeof x)));
  // Deep dump top-level keys of contents and any shelf renderer anywhere
  console.log('full err', JSON.stringify(r.j?.error).slice(0, 400));
  // Check every key under contents recursively for shelves
  const keys = Object.keys(c);
  for (const k of keys) {
    const v = c[k];
    if (v && typeof v === 'object' && !Array.isArray(v)) {
      const ks = Object.keys(v).filter(x => x === 'contents' || x === 'shelves' || x === 'items');
      console.log(`contents.${k}: keys [${ks.join(',')}]`);
    }
  }

  // 2) Try TVHTML5 client on music host with access_token header only (no context defined) to see if FElibrary needs token at all signed out or field shape
  const ah = { ...hdrs, 'Authorization': 'Bearer Ya94.EXAMPLE_TOKEN_DO_NOT_USE', 'Origin': 'https://www.youtube.com', 'Referer': 'https://www.youtube.com/' };
  const tvbase = { context: { client: { clientName: 'TVHTML5', clientVersion: '7.20260707.07.00', hl: 'en', gl: 'US' } } };
  let rv = await post('https://music.youtube.com/youtubei/v1/browse?prettyPrint=false', { ...tvbase, browseId: 'FElibrary' }, ah);
  console.log('TVHTML5+bearer FElibrary status', rv.s, 'error', rv.j?.error?.message?.slice(0, 160));
})();
