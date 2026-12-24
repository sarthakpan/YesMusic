const https = require('https');

async function getVisitor() {
  return new Promise(res => {
    https.get('https://music.youtube.com/', { headers: { 'User-Agent': 'Mozilla/5.0' } }, r => {
      let d = '';
      r.on('data', c => d += c);
      r.on('end', () => {
        const m = d.match(/"VISITOR_DATA":"([^"]+)"/);
        const v = d.match(/"INNERTUBE_CLIENT_VERSION":"([^"]+)"/);
        res({ visitor: m ? m[1] : '', version: v ? v[1] : '1.20231201.01.00' });
      });
    });
  });
}

function post(url, body, hdrs = {}) {
  return new Promise(res => {
    const h = { 'Content-Type': 'application/json', ...hdrs };
    const req = https.request(url, { method: 'POST', headers: h }, r => {
      let d = ''; r.on('data', c => d += c); r.on('end', () => { try { res({ s: r.statusCode, j: JSON.parse(d) }); } catch(e) { res({ s: r.statusCode, b: d }); } });
    });
    req.write(JSON.stringify(body)); req.end();
  });
}

(async () => {
  const v = await getVisitor();
  const hdrs = { 'User-Agent': 'Mozilla/5.0', 'Origin': 'https://music.youtube.com', 'Referer': 'https://music.youtube.com/', 'X-Goog-Visitor-Id': v.visitor, 'X-YouTube-Client-Version': v.version };
  const base = { context: { client: { clientName: 'WEB_REMIX', clientVersion: v.version, hl: 'en', gl: 'US', visitorData: v.visitor } } };

  console.log('=== DUMP FULL PLAYLIST ITEM ===');
  let r = await post('https://music.youtube.com/youtubei/v1/browse?prettyPrint=false', {...base, browseId:'VLRDCLAK5uy_kCicKSTh7ylcZSwvrN0vV4dI3eqEpXR4A'}, hdrs);
  const sl = r.j.contents.twoColumnBrowseResultsRenderer.secondaryContents.sectionListRenderer;
  const plShelf = sl.contents[0].musicPlaylistShelfRenderer;
  const firstItem = plShelf.contents[0].musicResponsiveListItemRenderer;
  console.log(JSON.stringify(firstItem, null, 2).slice(0, 8000));

  console.log('\n=== Dump second item too (check consistency) ===');
  const secondItem = plShelf.contents[1].musicResponsiveListItemRenderer;
  console.log(JSON.stringify(secondItem, null, 2).slice(0, 4000));

  console.log('\n=== FElibrary full contents dump (no auth - guest view) ===');
  r = await post('https://music.youtube.com/youtubei/v1/browse?prettyPrint=false', {...base, browseId:'FElibrary'}, hdrs);
  console.log('status', r.s, 'error', r.j?.error?.message?.slice(0,200));
  console.log(JSON.stringify(r.j.contents, null, 2).slice(0, 6000));

  console.log('\n=== FEmusic_explore dump ===');
  r = await post('https://music.youtube.com/youtubei/v1/browse?prettyPrint=false', {...base, browseId:'FEmusic_explore'}, hdrs);
  const secs = r.j.contents?.singleColumnBrowseResultsRenderer?.tabs?.[0]?.tabRenderer?.content?.sectionListRenderer?.contents || [];
  console.log('explore sections:', secs.length);
  for (const s of secs.slice(0,5)) {
    const c = s.musicCarouselShelfRenderer || s.gridRenderer || s.musicCardShelfRenderer;
    console.log(' sec keys:', Object.keys(s), ' carousel?', !!c, ' title:', c?.header?.musicCarouselShelfBasicHeaderRenderer?.title?.runs?.[0]?.text, ' items:', c?.contents?.length);
  }

  console.log('\n=== VLLM dump ===');
  r = await post('https://music.youtube.com/youtubei/v1/browse?prettyPrint=false', {...base, browseId:'VLLM'}, hdrs);
  const j3 = r.j;
  console.log('contents keys:', j3?.contents ? Object.keys(j3.contents) : 'none');
  if (j3?.contents?.singleColumnBrowseResultsRenderer) {
    const sl3 = j3.contents.singleColumnBrowseResultsRenderer.tabs?.[0]?.tabRenderer?.content?.sectionListRenderer;
    console.log('single len', sl3?.contents?.length);
    for (const s of sl3.contents) {
      console.log(' sec keys:', Object.keys(s));
      const itemSec = s.itemSectionRenderer;
      if (itemSec) {
        console.log('  itemSection count', itemSec.contents?.length);
      }
    }
  }
})();
