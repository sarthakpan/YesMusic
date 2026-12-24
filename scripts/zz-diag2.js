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

  // 1) What does FElibrary look like signed-out? Walk every section.
  let r = await post('https://music.youtube.com/youtubei/v1/browse?prettyPrint=false', { ...base, browseId: 'FElibrary' }, hdrs);
  const secs = r.j?.contents?.singleColumnBrowseResultsRenderer?.tabs?.[0]?.tabRenderer?.content?.sectionListRenderer?.contents || [];
  console.log('FElibrary sections:', secs.length);
  secs.forEach((s, i) => {
    console.log(` sec[${i}] keys=${Object.keys(s)}`);
    const sh = s.musicShelfRenderer;
    if (sh) console.log(`   musicShelf title=${sh.title?.runs?.[0]?.text} contents=${sh.contents?.length}`);
    const car = s.musicCarouselShelfRenderer;
    if (car) console.log(`   carousel title=${car.header?.musicCarouselShelfBasicHeaderRenderer?.title?.runs?.[0]?.text} contents=${car.contents?.length}`);
    const pl = s.musicPlaylistShelfRenderer;
    if (pl) console.log(`   playlistShelf contents=${pl.contents?.length}`);
    const it = s.itemSectionRenderer;
    if (it) console.log(`   itemSection contents=${it.contents?.length}`);
    if (!sh && !car && !pl && !it) console.log('   RAW:', JSON.stringify(s).slice(0, 600));
  });

  // 2) FEplaylist_aggregation on WEB_REMIX (library "playlists" browseId on YouTube Music web)
  for (const id of ['FEplaylist_aggregation', 'FElibrary_music']) {
    let r2 = await post('https://music.youtube.com/youtubei/v1/browse?prettyPrint=false', { ...base, browseId: id }, hdrs);
    console.log(id, 'status', r2.s, 'error', r2.j?.error?.message?.slice(0, 100));
    const s2 = r2.j?.contents?.singleColumnBrowseResultsRenderer?.tabs?.[0]?.tabRenderer?.content?.sectionListRenderer?.contents || [];
    console.log(' sections:', s2.length);
    s2.slice(0, 3).forEach((s, i) => console.log(`  [${i}] ${Object.keys(s)}`, s.musicShelfRenderer?.contents?.length || s.itemSectionRenderer?.contents?.length || ''));
  }

  // 3) Does WEB_REMIX accept the TV OAuth Bearer token? (needs a real token; env or none)
  const tok = process.env.YT_OAUTH_TOKEN || '';
  if (tok) {
    const ah = { ...hdrs, 'Authorization': 'Bearer ' + tok, 'Origin': 'https://www.youtube.com', 'Referer': 'https://www.youtube.com/' };
    // WEB_REMIX + bearer, music host
    let rt = await post('https://music.youtube.com/youtubei/v1/browse?prettyPrint=false', { ...base, browseId: 'FElibrary' }, ah);
    console.log('WEB_REMIX+bearer FElibrary status', rt.s, 'error', rt.j?.error?.message?.slice(0, 120));
    // TV client + bearer on www host (what native core does)
    const tvbase = { context: { client: { clientName: 'TVHTML5', clientVersion: '7.20260707.07.00', hl: 'en', gl: 'US' } } };
    let rv = await post('https://www.youtube.com/youtubei/v1/browse?prettyPrint=false', { ...tvbase, browseId: 'FElibrary' }, ah);
    console.log('TVHTML5+bearer FElibrary status', rv.s, 'error', rv.j?.error?.message?.slice(0, 120), 'contents', rv.j?.contents ? Object.keys(rv.j.contents) : null);
    let rw = await post('https://www.youtube.com/youtubei/v1/browse?prettyPrint=false', { ...tvbase, browseId: 'FEplaylist_aggregation' }, ah);
    console.log('TVHTML5+bearer FEplaylist_aggregation status', rw.s, 'error', rw.j?.error?.message?.slice(0, 120), 'contents', rw.j?.contents ? Object.keys(rw.j.contents) : null);
  } else console.log('(skip bearer tests: no YT_OAUTH_TOKEN)');
})();
