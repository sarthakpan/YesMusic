const https = require('https');

async function post(url, body, hdrs = {}) {
  return new Promise(res => {
    const h = { 'Content-Type': 'application/json', ...hdrs };
    const req = https.request(url, { method: 'POST', headers: h }, r => {
      let d = '';
      r.on('data', c => d += c);
      r.on('end', () => { try { res({ s: r.statusCode, j: JSON.parse(d) }); } catch(e) { res({ s: r.statusCode, b: d }); } });
    });
    req.write(JSON.stringify(body));
    req.end();
  });
}

(async () => {
  console.log('=== TEST SIGNED IN LIBRARY ENDPOINTS ===');
  const hdrs = { 'Origin': 'https://music.youtube.com', 'Referer': 'https://music.youtube.com/', 'User-Agent': 'Mozilla/5.0' };
  const base = { context: { client: { clientName: 'WEB_REMIX', clientVersion: '1.20231201.01.00', hl: 'en', gl: 'US' } } };

  const ids = [
    'FElibrary',
    'FEmusic_library',
    'FEmusic_library_music',
    'VLUSE_YOUR_HISTORY',
    'VLFRv70AqIB9a', // Liked Music auto playlist
    'VL’'
  ];

  for (const id of ['FElibrary', 'FElibrary_music', 'FNFe', 'FEmusic_home']) {
    const r = await post('https://music.youtube.com/youtubei/v1/browse?prettyPrint=false', { ...base, browseId: id }, hdrs);
    console.log(`\n--- ${id} (${
      r.s}) ---`);
    if (r.j && r.j.error) {
      console.log('  Error:', JSON.stringify(r.j.error).slice(0, 300));
    } else if (r.j && r.j.contents) {
      const secs = r.j.contents.singleColumnBrowseResultsRenderer?.tabs?.[0]?.tabRenderer?.content?.sectionListRenderer?.contents || [];
      console.log(`  Sections: ${secs.length}`);
      if (secs.length > 0) {
        console.log(`  First section keys: ${Object.keys(secs[0])}`);
      }
    } else {
      console.log('  Response:', JSON.stringify(r.j || r.b).slice(0, 300));
    }
  }

  console.log('\n=== TEST POPULAR USER PLAYLIST IDS ===');
  const userIds = ['LM', 'PLS8VDMFKRdAoK3D_cGnhVqjfDXfjXqqi0'];
  for (const pl of userIds) {
    const r = await post('https://music.youtube.com/youtubei/v1/browse?prettyPrint=false', { ...base, browseId: 'VL' + pl }, hdrs);
    console.log(`\nVL${pl} Status: ${r.s}`);
    if (r.j && r.j.contents) {
      const secs = r.j.contents.singleColumnBrowseResultsRenderer?.tabs?.[0]?.tabRenderer?.content?.sectionListRenderer?.contents || [];
      console.log(`  Sections: ${secs.length}`);
    } else if (r.j && r.j.error) {
      console.log('  Error:', JSON.stringify(r.j.error).slice(0, 200));
    }
  }
})();
