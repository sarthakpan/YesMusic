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
  // Fetch same playlist as home quick pick
  const j = await post('https://music.youtube.com/youtubei/v1/browse?prettyPrint=false', {...base, browseId:'VLRDCLAK5uy_kCicKSTh7ylcZSwvrN0vV4dI3eqEpXR4A'});
  console.log('=== VLRD... response top keys ===');
  console.log(Object.keys(j?.contents || {}));
  if (j.contents?.singleColumnBrowseResultsRenderer) {
    const tabs = j.contents.singleColumnBrowseResultsRenderer.tabs || [];
    console.log('singleColumn tabs:', tabs.length);
    for (const t of tabs) {
      const title = t.tabRenderer?.title;
      const secs = t.tabRenderer?.content?.sectionListRenderer?.contents || [];
      console.log(' Tab:', title, 'Sections:', secs.length);
      for (const s of secs.slice(0,3)) {
        console.log('  Sec keys:', Object.keys(s));
        const car = s.musicCarouselShelfRenderer || s.gridRenderer;
        if (car) console.log('   carousel items:', (car.contents||[]).length);
        const sh = s.musicShelfRenderer;
        if (sh) console.log('   musicShelf items:', (sh.contents||[]).length);
        const itemSec = s.itemSectionRenderer;
        if (itemSec) {
          console.log('   itemSectionRenderer count:', (itemSec.contents||[]).length);
          const first = itemSec.contents?.[0];
          if (first) {
            console.log('   first keys:', Object.keys(first));
            const r = first.musicResponsiveListItemRenderer || first.musicTwoRowItemRenderer;
            if (r) {
              console.log('   title run:', JSON.stringify(r.title?.runs?.[0]?.text || r.flexColumns?.[0]?.musicResponsiveListItemFlexColumnRenderer?.text?.runs?.[0]?.text));
              console.log('   has flexColumns:', !!r.flexColumns);
              console.log('   has title.runs:', !!r.title?.runs);
            }
          }
        }
      }
    }
  }
  // Try with twoColumn
  if (j.contents?.twoColumnBrowseResultsRenderer) {
    console.log('Has twoColumn!');
    const tabs = j.contents.twoColumnBrowseResultsRenderer.tabs || [];
    console.log('twoColumn tabs:', tabs.length);
    for (const t of tabs) {
      const secs = t.tabRenderer?.content?.sectionListRenderer?.contents || [];
      console.log('Tab sessions:', secs.length);
      for (const s of secs.slice(0,3)) {
        console.log('  Sec keys:', Object.keys(s));
        const itemSec = s.itemSectionRenderer;
        if (itemSec) {
          console.log('  itemSectionRenderer count:', (itemSec.contents||[]).length);
          const first = itemSec.contents?.[0];
          if (first) {
            console.log('   first keys:', Object.keys(first));
            const r = first.musicResponsiveListItemRenderer || first.musicTwoRowItemRenderer;
            if (r) {
              console.log('   title run:', JSON.stringify(r.title?.runs?.[0]?.text || r.flexColumns?.[0]?.musicResponsiveListItemFlexColumnRenderer?.text?.runs?.[0]?.text));
              console.log('   has flexColumns:', !!r.flexColumns);
              console.log('   has title.runs:', !!r.title?.runs);
              console.log('   subtitle runs:', JSON.stringify(r.subtitle?.runs).slice(0,200));
              console.log('   playlistItemData:', JSON.stringify(r.playlistItemData).slice(0,200));
              console.log('   nav endpoint:', JSON.stringify(r.navigationEndpoint).slice(0,300));
            }
          }
        }
        const car = s.musicCarouselShelfRenderer || s.gridRenderer;
        if (car) console.log('  carousel items:', (car.contents||[]).length);
      }
    }
  }
  // Search for tabbedSearchResultsRenderer? No, browse returns singleOperator / twoColumn
  // Dump full structure under tabs to find content type
  // Also try POST with different browse context
  console.log('\n=== Try browsing PL... (without VL prefix) ===');
  const j2 = await post('https://music.youtube.com/youtubei/v1/browse?prettyPrint=false', {...base, browseId:'PLRDCLAK5uy_kCicKSTh7ylcZSwvrN0vV4dI3eqEpXR4A'});
  console.log('PL... sections:', (j2.contents?.singleColumnBrowseResultsRenderer?.tabs?.[0]?.tabRenderer?.content?.sectionListRenderer?.contents||[]).length);
})();
