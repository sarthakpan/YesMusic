const https = require('https');
function post(url, body) {
  return new Promise(res => {
    const req = https.request(url, { method: 'POST', headers: {'Content-Type':'application/json','Origin':'https://music.youtube.com','Referer':'https://music.youtube.com/','User-Agent':'Mozilla/5.0'}}, r => {
      let d=''; r.on('data',c=>d+=c); r.on('end',()=>{ try{res(JSON.parse(d))}catch(e){res(null)} });
    });
    req.write(JSON.stringify(body)); req.end();
  });
}
const base = { context: { client: { clientName:'WEB_REMIX', clientVersion:'1.20231201.01.00', hl:'en', gl:'US' } } };
(async () => {
  console.log('=== HOME Quick picks raw item ===');
  let j = await post('https://music.youtube.com/youtubei/v1/browse?prettyPrint=false', {...base, browseId:'FEmusic_home'});
  let secs = j.contents?.singleColumnBrowseResultsRenderer?.tabs?.[0]?.tabRenderer?.content?.sectionListRenderer?.contents || [];
  for (const s of secs) {
    const c = s.musicCarouselShelfRenderer || s.gridRenderer || s.musicCardShelfRenderer;
    if (!c) continue;
    const title = c.header?.musicCarouselShelfBasicHeaderRenderer?.title?.runs?.[0]?.text;
    console.log('\nShelf:', title, 'items:', c.contents?.length);
    for (const it of (c.contents||[]).slice(0,3)) {
      const k = Object.keys(it)[0];
      const r = it[k];
      console.log('  type:', k);
      console.log('  title keys:', r.title ? Object.keys(r.title) : 'no title');
      console.log('  title runs:', JSON.stringify(r.title?.runs).slice(0,200));
      console.log('  subtitle runs:', JSON.stringify(r.subtitle?.runs).slice(0,200));
      console.log('  nav:', JSON.stringify(r.navigationEndpoint).slice(0,200));
      console.log('  playlistItemData:', JSON.stringify(r.playlistItemData || null).slice(0,200));
      console.log('  overlay nav:', JSON.stringify(r.thumbnailOverlay?.musicItemThumbnailOverlayRenderer?.content?.musicPlayButtonRenderer?.playNavigationEndpoint).slice(0,200));
      console.log('  flexCols:', r.flexColumns ? r.flexColumns.map(c=>JSON.stringify(c.musicResponsiveListItemFlexColumnRenderer?.text?.runs?.[0]?.text || c.flexColumn?.text?.runs?.[0]?.text || Object.keys(c))).join(' | ') : 'none');
    }
  }

  console.log('\n=== VL PLAYLIST DETAIL (sample from home VLRD...) ===');
  let firstPl = null;
  for (const s of secs) {
    const c = s.musicCarouselShelfRenderer;
    if (c && c.contents) {
      for (const it of c.contents) {
        const r = it.musicTwoRowItemRenderer;
        if (r?.navigationEndpoint?.browseEndpoint?.browseId) { firstPl = r.navigationEndpoint.browseEndpoint.browseId; break; }
        if (r?.navigationEndpoint?.watchPlaylistEndpoint?.playlistId) { firstPl = 'VL' + r.navigationEndpoint.watchPlaylistEndpoint.playlistId; break; }
      }
    }
    if (firstPl) break;
  }
  console.log('Using playlist browseId:', firstPl);
  j = await post('https://music.youtube.com/youtubei/v1/browse?prettyPrint=false', {...base, browseId: firstPl});
  secs = j.contents?.singleColumnBrowseResultsRenderer?.tabs?.[0]?.tabRenderer?.content?.sectionListRenderer?.contents || j.contents?.twoColumnBrowseResultsRenderer?.tabs?.[0]?.tabRenderer?.content?.sectionListRenderer?.contents || [];
  console.log('Playlist detail sections:', secs.length);
  for (const s of secs.slice(0,5)) {
    console.log('  sec keys:', Object.keys(s));
    const itemSec = s.itemSectionRenderer;
    if (itemSec) {
      console.log('  itemSection count:', itemSec.contents?.length);
      const first = itemSec.contents?.[0];
      if (first) {
        console.log('  first item keys:', Object.keys(first));
        const r = first.musicResponsiveListItemRenderer || first.musicTwoRowItemRenderer;
        if (r) {
          console.log('  first title runs:', JSON.stringify(r.title?.runs || r.flexColumns?.map(c=>c.musicResponsiveListItemFlexColumnRenderer?.text)).slice(0,300));
          console.log('  first nav:', JSON.stringify(r.navigationEndpoint).slice(0,300));
          console.log('  first playlistItemData:', JSON.stringify(r.playlistItemData).slice(0,300));
          console.log('  first flex:', JSON.stringify(r.flexColumns).slice(0,600));
        }
      }
    }
    const car = s.musicCarouselShelfRenderer || s.gridRenderer;
    if (car) console.log('  carousel items:', car.contents?.length);
  }
})();
