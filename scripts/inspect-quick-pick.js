const https = require('https');

(async () => {
  const data = JSON.stringify({
    context: {
      client: {
        clientName: 'WEB_REMIX',
        clientVersion: '1.20231201.01.00',
        hl: 'en',
        gl: 'US'
      }
    },
    browseId: 'FEmusic_home'
  });

  const req = https.request('https://music.youtube.com/youtubei/v1/browse?prettyPrint=false', {
    method: 'POST',
    headers: { 'Content-Type': 'application/json', 'Origin': 'https://music.youtube.com' }
  }, res => {
    let d = '';
    res.on('data', c => d += c);
    res.on('end', () => {
      const j = JSON.parse(d);
      const secs = j.contents?.singleColumnBrowseResultsRenderer?.tabs?.[0]?.tabRenderer?.content?.sectionListRenderer?.contents || [];
      const shelf1 = secs.find(s => s.musicCarouselShelfRenderer);
      if (shelf1) {
        const carousel = shelf1.musicCarouselShelfRenderer;
        const first = carousel.contents[0];
        console.log('=== FULL JSON OF FIRST QUICK PICK ITEM ===');
        console.log(JSON.stringify(first, null, 2).slice(0, 2000));
      }
    });
  });
  req.write(data);
  req.end();
})();
