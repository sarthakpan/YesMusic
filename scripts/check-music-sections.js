const https = require('https');

// Test authenticated library access (without token - shows public playlists)
// Test with a sample token (will 401 if invalid, but shows endpoint shape without token)
async function getVisitor() {
  return new Promise(res => {
    const opt = {
      headers: { 'User-Agent': 'Mozilla/5.0' }
    };
    https.get('https://music.youtube.com/', opt, r => {
      let data = '';
      r.on('data', d => data += d);
      r.on('end', () => {
        const m = data.match(/"VISITOR_DATA":"([^"]+)"/);
        const v = data.match(/"INNERTUBE_CLIENT_VERSION":"([^"]+)"/);
        res({ visitor: m ? m[1] : '', version: v ? v[1] : '1.20231201.01.00' });
      });
    });
  });
}

function post(url, body, headers) {
  return new Promise(res => {
    const h = { 'Content-Type': 'application/json', 'Origin': 'https://music.youtube.com', 'Referer': 'https://music.youtube.com/', ...headers };
    const req = https.request(url, { method: 'POST', headers: h }, r => {
      let d = '';
      r.on('data', c => d += c);
      r.on('end', () => {
        try { res({ s: r.statusCode, j: JSON.parse(d) }); }
        catch (e) { res({ s: r.statusCode, b: d }); }
      });
    });
    req.write(JSON.stringify(body));
    req.end();
  });
}

(async () => {
  console.log('=== MUSIC.YOUTUBE.COM SECTION AUDIT (with visitorData) ===');
  const v = await getVisitor();
  console.log('Visitor length:', v.visitor.length, 'Version:', v.version);

  const base = {
    context: {
      client: {
        clientName: 'WEB_REMIX',
        clientVersion: v.version,
        hl: 'en',
        gl: 'US',
        visitorData: v.visitor
      }
    }
  };
  const hdrs = {
    'User-Agent': 'Mozilla/5.0',
    'Origin': 'https://music.youtube.com',
    'Referer': 'https://music.youtube.com/',
    'X-Goog-Visitor-Id': v.visitor,
    'X-YouTube-Client-Version': v.version
  };

  const ids = [
    'FEmusic_home',
    'FEmusic_explore',
    'FEmusic_charts',
    'FElibrary_music',
  ];

  for (const id of ids) {
    const r = await post('https://music.youtube.com/youtubei/v1/browse?prettyPrint=false', { ...base, browseId: id }, hdrs);
    const generated = new Date().toISOString();
    console.log(`\n--- ${id} @ ${generated} ---`);
    console.log('Status:', r.s);
    if (r.j && r.j.error) {
      console.log('Error:', JSON.stringify(r.j.error).slice(0, 300));
    } else if (r.j && r.j.contents) {
      const secs = r.j.contents.singleColumnBrowseResultsRenderer?.tabs?.[0]?.tabRenderer?.content?.sectionListRenderer?.contents || [];
      console.log('Sections count:', secs.length);
      for (const s of secs.slice(0, 4)) {
        const c = s.musicCarouselShelfRenderer;
        if (c) {
          const title = c.header?.musicCarouselShelfBasicHeaderRenderer?.title?.runs?.[0]?.text;
          const count = c.contents?.length || 0;
          const first = c.contents?.[0]?.musicTwoRowItemRenderer;
          const firstTitle = first?.title?.runs?.[0]?.text || 'Unknown';
          console.log(`  Shelf "${title}": ${count} items. First: "${firstTitle}"`);
        }
      }
    } else {
      console.log('Response:', JSON.stringify(r.j || r.b).slice(0, 400));
    }
  }
})();
