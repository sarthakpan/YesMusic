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

function post(url, body, hdrs) {
  return new Promise(res => {
    const h = { 'Content-Type': 'application/json', ...hdrs };
    const req = https.request(url, { method: 'POST', headers: h }, r => {
      let d = '';
      r.on('data', c => d += c);
      r.on('end', () => { try { res(JSON.parse(d)); } catch(e) { res(null); } });
    });
    req.write(JSON.stringify(body));
    req.end();
  });
}

(async () => {
  console.log('=== AUTHENTICATED LIBRARY ACCESS WITHOUT TOKEN ===');
  const v = await getVisitor();
  const hdrs = {
    'User-Agent': 'Mozilla/5.0',
    'Origin': 'https://music.youtube.com',
    'Referer': 'https://music.youtube.com/',
    'X-Goog-Visitor-Id': v.visitor,
    'X-YouTube-Client-Version': v.version
  };
  const base = {
    context: { client: { clientName: 'WEB_REMIX', clientVersion: v.version, hl: 'en', gl: 'US', visitorData: v.visitor } }
  };

  // 1. Test FElibrary - this should succeed and show user's personal playlists without OAuth? Let's check.
  console.log('\n[1] FElibrary aggregation test (should show personal playlists if we had token)');
  let res = await post('https://music.youtube.com/youtubei/v1/browse?prettyPrint=false', { ...base, browseId: 'FElibrary' }, hdrs);
  console.log('FElibrary raw response sections:', JSON.stringify(res).slice(0, 500));

  // 2. Test FEmusic_home with visitorData - should show public content
  console.log('\n[2] FEmusic_home browse');
  res = await post('https://music.youtube.com/youtubei/v1/browse?prettyPrint=false', { ...base, browseId: 'FEmusic_home' }, hdrs);
  if (res && res.contents) {
    const secs = res.contents.singleColumnBrowseResultsRenderer?.tabs?.[0]?.tabRenderer?.content?.sectionListRenderer?.contents || [];
    console.log('Home sections:', secs.length);
    for (const s of secs.slice(0, 2)) {
      const c = s.musicCarouselShelfRenderer;
      if (c) {
        const t = c.header?.musicCarouselShelfBasicHeaderRenderer?.title?.runs?.[0]?.text;
        console.log(`  Shelf "${t}" items: ${c.contents?.length}`);
      }
    }
  }

  // 3. Test playlist LM - should show liked songs, requires account
  console.log('\n[3] VLLM (Liked Music) test');
  res = await post('https://music.youtube.com/youtubei/v1/browse?prettyPrint=false', { ...base, browseId: 'VLLM' }, hdrs);
  if (res && res.error) {
    console.log('VLLM error:', res.error.code, res.error.message);
  } else if (res && res.contents) {
    console.log('VLLM has contents!');
    const secs = res.contents.singleColumnBrowseResultsRenderer?.tabs?.[0]?.tabRenderer?.content?.sectionListRenderer?.contents || [];
    console.log('Sections for VLLM:', secs.length);
    if (secs[0]) {
      console.log('First section keys:', Object.keys(secs[0]));
      const itemSec = secs[0].itemSectionRenderer;
      if (itemSec) {
        console.log('itemSectionRenderer contents:', itemSec.contents?.length);
      }
    }
  }

  console.log('\n=== SOLUTION ANALYSIS ===');
  console.log('FEhistory and Liked Music (VL...) require OAuth Bearer token from your Google account.');
  console.log('Your account is signed in via NativeCore OAuth (TV client), but that token is for www.youtube.com TVHTML5 client, not WEB_REMIX.');
  console.log('Solution: Use NativeCore.YtBrowse with TVHTML5 client and Authorization header from shared_auth().access_token().');
  console.log('We need to expose native token via omega_auth_access_token() (currently missing from core.h).');
  console.log('Alternative: The Omegatube core already has shared_auth().access_token() - we can add a simple omega_auth_token() C function.');
})();
