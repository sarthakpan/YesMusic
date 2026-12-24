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
  console.log('music.com status', m.s, 'len', m.b.length, 'VISITOR idx', m.b.indexOf('VISITOR_DATA'));
  const vm = m.b.match(/"VISITOR_DATA":"([^"]+)"/);
  const ve = m.b.match(/"INNERTUBE_CLIENT_VERSION":"([^"]+)"/);
  const visitor = vm ? vm[1] : ''; const version = ve ? ve[1] : '1.20231201.01.00';
  console.log('visitor len', visitor.length, 'version', version);
  const hdrs = { 'User-Agent': UA, 'Origin': 'https://music.youtube.com', 'Referer': 'https://music.youtube.com/', 'X-Goog-Visitor-Id': visitor, 'X-YouTube-Client-Version': version };
  const base = { context: { client: { clientName: 'WEB_REMIX', clientVersion: version, hl: 'en', gl: 'US', visitorData: visitor } } };
  let r = await post('https://music.youtube.com/youtubei/v1/browse?prettyPrint=false', { ...base, browseId: 'VLRDCLAK5uy_kCicKSTh7ylcZSwvrN0vV4dI3eqEpXR4A' }, hdrs);
  console.log('VL status', r.s);
  const shelf = r.j?.contents?.twoColumnBrowseResultsRenderer?.secondaryContents?.sectionListRenderer?.contents?.[0]?.musicPlaylistShelfRenderer;
  console.log('shelf items', shelf?.contents?.length);
  if (shelf?.contents?.[0]) console.log('ITEM0 FULL:', JSON.stringify(shelf.contents[0]).slice(0, 3000));
  // title extraction check
  const hdr = r.j?.contents?.twoColumnBrowseResultsRenderer?.tabs?.[0]?.tabRenderer?.content?.sectionListRenderer?.contents?.[0];
  console.log('HEADER:', JSON.stringify(hdr).slice(0, 1500));
  r = await post('https://music.youtube.com/youtubei/v1/browse?prettyPrint=false', { ...base, browseId: 'FElibrary' }, hdrs);
  console.log('FElibrary status', r.s, 'error', r.j?.error?.message?.slice(0, 150), 'contents', r.j?.contents ? Object.keys(r.j.contents) : null);
  r = await post('https://music.youtube.com/youtubei/v1/browse?prettyPrint=false', { ...base, browseId: 'VLLM' }, hdrs);
  console.log('VLLM status', r.s, 'error', r.j?.error?.message?.slice(0, 150), 'contents', r.j?.contents ? Object.keys(r.j.contents) : null);
  const sc = r.j?.contents?.singleColumnBrowseResultsRenderer?.tabs?.[0]?.tabRenderer?.content?.sectionListRenderer;
  console.log('VLLM sections', sc?.contents?.length, sc?.contents?.[0] ? Object.keys(sc.contents[0]) : null);
  if (sc?.contents?.[0]) console.log('VLLM sec0:', JSON.stringify(sc.contents[0]).slice(0, 1200));
})();
