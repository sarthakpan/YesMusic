const https = require('https');
const fs = require('fs');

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
  console.log('=== MUSIC.YOUTUBE.COM LIBRARY DISCOVERY (VISITOR + ACCOUNT STATE) ===');
  const v = await getVisitor();
  console.log('Visitor:', v.visitor.slice(0, 20) + '...', 'Version:', v.version);

  // 1. Test browsing FEhistory with WEB_REMIX (requires account Authorization header, otherwise 401)
  console.log('\n[1] Test FEhistory with WEB_REMIX (without account)');
  const base = {
    context: { client: { clientName: 'WEB_REMIX', clientVersion: v.version, hl: 'en', gl: 'US', visitorData: v.visitor } }
  };
  const hdrs = {
    'User-Agent': 'Mozilla/5.0',
    'Origin': 'https://music.youtube.com',
    'Referer': 'https://music.youtube.com/',
    'X-Goog-Visitor-Id': v.visitor,
    'X-YouTube-Client-Version': v.version
  };

  let res = await post('https://music.youtube.com/youtubei/v1/browse?prettyPrint=false', { ...base, browseId: 'FEhistory' }, hdrs);
  console.log('FEhistory status:', res && (res.error ? 'ERROR: ' + res.error.message : 'SUCCESS'));

  // 2. Test browsing FElibrary (personal library aggregate) - requires OAuth token
  console.log('\n[2] Test FElibrary aggregation with WEB_REMIX');
  res = await post('https://music.youtube.com/youtubei/v1/browse?prettyPrint=false', { ...base, browseId: 'FElibrary' }, hdrs);
  console.log('FElibrary status:', res && (res.error ? 'ERROR: ' + res.error.message : 'SUCCESS'));

  // 3. Test home with WEB_REMIX - should show public music recommendations
  console.log('\n[3] Test FEmusic_home with WEB_REMIX');
  res = await post('https://music.youtube.com/youtubei/v1/browse?prettyPrint=false', { ...base, browseId: 'FEmusic_home' }, hdrs);
  if (res && res.contents) {
    const secs = res.contents.singleColumnBrowseResultsRenderer?.tabs?.[0]?.tabRenderer?.content?.sectionListRenderer?.contents || [];
    console.log('Home sections:', secs.length);
    for (const s of secs) {
      const c = s.musicCarouselShelfRenderer || s.musicShelfRenderer || s.gridRenderer;
      if (c) {
        const title = c.header?.musicCarouselShelfBasicHeaderRenderer?.title?.runs?.[0]?.text;
        const items = c.contents?.length || 0;
        console.log(`  Shelf "${title}": ${items} items`);
      }
    }
  } else {
    console.log('Home error:', res && res.error ? res.error.message : 'No contents');
  }

  // 4. Test known user playlist ID 'LM' (Liked Music) without account - should be public but requires permission check
  console.log('\n[4] Test VLLM (LikED Music auto-playlist) browse');
  res = await post('https://music.youtube.com/youtubei/v1/browse?prettyPrint=false', { ...base, browseId: 'VLLM' }, hdrs);
  console.log('VLLM status:', res && (res.error ? 'ERROR: ' + res.error.message : 'SUCCESS'));
  if (res && res.contents) {
    const secs = res.contents.singleColumnBrowseResultsRenderer?.tabs?.[0]?.tabRenderer?.content?.sectionListRenderer?.contents || [];
    console.log('  Sections for VLLM:', secs.length);
    if (secs[0]) console.log('  First section keys:', Object.keys(secs[0]));
  }

  console.log('\n=== CONCLUSION ===');
  console.log('Library (FEhistory, FElibrary) requires OAuth access token.');
  console.log('Without a valid Authorization: Bearer <token> header, music.youtube.com returns 401.');
  console.log('Our current NativeCore.AuthGetToken() is not exporting a valid token, so requests fail with 401.');
  console.log('Solution: Expose access token via omega_auth_access_token native function or use TVHTML5 account-aware browse.');
})();
