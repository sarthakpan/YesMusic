const https = require('https');

(async () => {
  console.log('=== GET USER LIBRARY & LIKED SONGS BROWSE IDS ===');
  const ids = ['FEhistory', 'FEsubscriptions', 'FEplaylist_aggregation'];

  for (const id of ids) {
    const data = JSON.stringify({
      context: { client: { clientName: 'WEB_REMIX', clientVersion: '1.20231201.01.00', hl: 'en', gl: 'US' } },
      browseId: id
    });
    await new Promise(res => {
      const req = https.request('https://music.youtube.com/youtubei/v1/browse?prettyPrint=false', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json', 'Origin': 'https://music.youtube.com' }
      }, r => {
        let d = '';
        r.on('data', c => d += c);
        r.on('end', () => {
          try {
            const j = JSON.parse(d);
            console.log(`\n--- ${id} (Status ${r.statusCode}) ---`);
            if (j.error) {
              console.log('Error:', j.error.message);
            } else if (j.contents) {
              console.log('Has contents! Keys:', Object.keys(j.contents));
              const secLists = j.contents.singleColumnBrowseResultsRenderer?.tabs?.[0]?.tabRenderer?.content?.sectionListRenderer?.contents || [];
              console.log('SectionList count:', secLists.length);
              for (const s of secLists.slice(0, 2)) {
                const carousel = s.musicCarouselShelfRenderer;
                if (carousel) {
                  const t = carousel.header?.musicCarouselShelfBasicHeaderRenderer?.title?.runs?.[0]?.text;
                  console.log('  Shelf title:', t || 'Untitled', 'items:', carousel.contents?.length || 0);
                }
              }
            } else {
              console.log('No contents');
            }
          } catch (e) {
            console.log('Parse error:', e.message);
          }
          res();
        });
      });
      req.write(data);
      req.end();
    });
  }
})();
