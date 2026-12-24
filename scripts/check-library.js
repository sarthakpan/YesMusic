const https = require('https');

async function getVisitor() {
  return new Promise(res => {
    https.get('https://music.youtube.com/', { headers: { 'User-Agent': 'Mozilla/5.0' } }, r => {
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

function post(url, body, hdrs) {
  return new Promise(res => {
    const h = { 'Content-Type': 'application/json', ...hdrs };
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
  console.log('=== MUSIC.YOUTUBE.COM LIBRARY DISCOVERY ===');
  const v = await getVisitor();
  console.log('Visitor len:', v.visitor.length, 'Version:', v.version);

  const hdrs = {
    'User-Agent': 'Mozilla/5.0',
    'Origin': 'https://music.youtube.com',
    'Referer': 'https://music.youtube.com/',
    'X-Goog-Visitor-Id': v.visitor,
    'X-YouTube-Client-Version': v.version
  };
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

  const ids = [
    'FEmusic_home',
    'FElibrary',
    'FElibrary_music',
  ];

  for (const id of ids) {
    console.log(`\n--- BROWSE ID: ${id} ---`);
    const r = await post('https://music.youtube.com/youtubei/v1/browse?prettyPrint=false', { ...base, browseId: id }, hdrs);
    console.log('Status:', r.s);
    if (r.j && r.j.error) {
      console.log('Error:', JSON.stringify(r.j.error).slice(0, 300));
      continue;
    }
    if (!r.j) {
      console.log('Response len:', r.b ? r.b.length : 0);
      continue;
    }

    let secs = [];
    let singleCol = r.j.contents?.singleColumnBrowseResultsRenderer?.tabs?.[0]?.tabRenderer?.content?.sectionListRenderer?.contents;
    let twoCol = r.j.contents?.twoColumnBrowseResultsRenderer?.tabs?.[0]?.tabRenderer?.content?.sectionListRenderer?.contents;
    let cbsCol = r.j.contents?.musicBrowseRenderer?.tabs?.[0]?.tabRenderer?.content?.sectionListRenderer?.contents;
    secs = singleCol || twoCol || cbsCol;
    console.log('Total Sections:', secs ? secs.length : 0);

    if (secs) {
      for (const s of secs.slice(0, 5)) {
        const c = s.musicCarouselShelfRenderer || s.gridRenderer || s.musicCardShelfRenderer;
        if (c) {
          const t = c.header?.musicCarouselShelfBasicHeaderRenderer?.title?.runs?.[0]?.text || 'No Title';
          console.log(`  Shelf "${t}" : ${c.contents ? c.contents.length : 0} items`);
        } else {
          const directKeys = Object.keys(s);
          console.log('  Direct Sec keys:', directKeys.slice(0, 3));
        }
      }
    }
  }
})();
