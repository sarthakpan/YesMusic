const https = require('https');

const playlistIds = ['LM', 'PLS8VDMFKRdAoK3D_cGnhVqjfDXfjXqqi0'];

async function fetchPlaylist(plId) {
  return new Promise(res => {
    const data = JSON.stringify({
      context: {
        client: {
          clientName: 'WEB_REMIX',
          clientVersion: '1.20231201.01.00',
          hl: 'en',
          gl: 'US'
        }
      },
      browseId: 'VL' + plId
    });
    const req = https.request('https://music.youtube.com/youtubei/v1/browse?prettyPrint=false', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json', 'Origin': 'https://music.youtube.com' }
    }, r => {
      let d = '';
      r.on('data', c => d += c);
      r.on('end', () => {
        try { res(JSON.parse(d)); } catch(e) { res(null); }
      });
    });
    req.write(data);
    req.end();
  });
}

(async () => {
  for (const pl of playlistIds) {
    console.log(`\n=== FETCH PLAYLIST VL${pl} ===`);
    const j = await fetchPlaylist(pl);
    if (!j) {
      console.log('No response');
      continue;
    }
    const secs = j.contents?.singleColumnBrowseResultsRenderer?.tabs?.[0]?.tabRenderer?.content?.sectionListRenderer?.contents;
    if (!secs) {
      if (j.error) console.log('Error:', JSON.stringify(j.error).slice(0, 200));
      else console.log('No sectionListRenderer');
      continue;
    }
    console.log('Sections count:', secs.length);
    for (const s of secs.slice(0, 3)) {
      console.log('  Section keys:', Object.keys(s));
      const c = s.musicCarouselShelfRenderer || s.gridRenderer;
      if (c) {
        const t = c.header?.musicCarouselShelfBasicHeaderRenderer?.title?.runs?.[0]?.text;
        console.log(`    Title: "${t}" : items count ${c.contents?.length || 0}`);
      }
      const shelf = s.musicShelfRenderer;
      if (shelf) {
        console.log(`    MusicShelf items: ${shelf.contents?.length || 0}`);
        if (shelf.contents && shelf.contents[0]) {
          const first = shelf.contents[0].musicResponsiveListItemRenderer;
          if (first) {
            console.log('    First Item Title:', first.flexColumns?.[0]?.musicResponsiveListItemFlexColumnRenderer?.text?.runs?.[0]?.text);
          }
        }
      }
    }
  }

  console.log('\n=== CHECK HOME SECTION STRUCTURE FOR LIKED MUSIC ===');
  const homeData = JSON.stringify({
    context: { client: { clientName: 'WEB_REMIX', clientVersion: '1.20231201.01.00', hl: 'en', gl: 'US' } },
    browseId: 'FEmusic_home'
  });
  const req = https.request('https://music.youtube.com/youtubei/v1/browse?prettyPrint=false', {
    method: 'POST',
    headers: { 'Content-Type': 'application/json', 'Origin': 'https://music.youtube.com' }
  }, r => {
    let d = '';
    r.on('data', c => d += c);
    r.on('end', () => {
      const j = JSON.parse(d);
      const secs = j.contents?.singleColumnBrowseResultsRenderer?.tabs?.[0]?.tabRenderer?.content?.sectionListRenderer?.contents || [];
      console.log('Home Sections:', secs.length);
      for (const s of secs) {
        const title = s.musicCarouselShelfRenderer?.header?.musicCarouselShelfBasicHeaderRenderer?.title?.runs?.[0]?.text;
        console.log('Shelf:', title, 'Items:', s.musicCarouselShelfRenderer?.contents?.length);
      }
    });
  });
  req.write(homeData);
  req.end();
})();
