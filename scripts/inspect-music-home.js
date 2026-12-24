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
      console.log('=== All Sections in FEmusic_home ===');
      for (const s of secs) {
        const carousel = s.musicCarouselShelfRenderer || s.gridRenderer;
        const title = carousel?.header?.musicCarouselShelfBasicHeaderRenderer?.title?.runs?.[0]?.text || 'No Title';
        console.log('Section Title:', title, 'Items:', (carousel?.contents || []).length);
        if (carousel && carousel.contents && carousel.contents.length > 0) {
          const first = carousel.contents[0];
          console.log('  First Item Keys:', Object.keys(first));
          const item = first.musicTwoRowItemRenderer || first.musicResponsiveListItemRenderer;
          if (item) {
            console.log('  Title:', item.title?.runs?.[0]?.text);
            console.log('  Subtitle:', item.subtitle?.runs?.map(r=>r.text).join(' '));
            console.log('  Nav Browse:', item.navigationEndpoint?.browseEndpoint?.browseId);
            console.log('  Overlay Video:', item.thumbnailOverlay?.musicItemThumbnailOverlayRenderer?.content?.musicPlayButtonRenderer?.playNavigationEndpoint?.watchEndpoint?.videoId);
            console.log('  Overlay Playlist:', item.thumbnailOverlay?.musicItemThumbnailOverlayRenderer?.content?.musicPlayButtonRenderer?.playNavigationEndpoint?.watchPlaylistEndpoint?.playlistId);
          }
        }
      }
    });
  });
  req.write(data);
  req.end();
})();
