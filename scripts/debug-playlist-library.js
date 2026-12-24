const https = require('https');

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

function post(url, body, hdrs = {}) {
  return new Promise(res => {
    const h = { 'Content-Type': 'application/json', ...hdrs };
    const req = https.request(url, { method: 'POST', headers: h }, r => {
      let d = ''; r.on('data', c => d += c); r.on('end', () => { try { res({ s: r.statusCode, j: JSON.parse(d) }); } catch(e) { res({ s: r.statusCode, b: d }); } });
    });
    req.write(JSON.stringify(body)); req.end();
  });
}

(async () => {
  const v = await getVisitor();
  console.log('Visitor:', v.visitor.slice(0,25), 'Version:', v.version);
  const hdrs = { 'User-Agent': 'Mozilla/5.0', 'Origin': 'https://music.youtube.com', 'Referer': 'https://music.youtube.com/', 'X-Goog-Visitor-Id': v.visitor, 'X-YouTube-Client-Version': v.version };
  const base = { context: { client: { clientName: 'WEB_REMIX', clientVersion: v.version, hl: 'en', gl: 'US', visitorData: v.visitor } } };

  console.log('\n=== 1 whispered — Browse public playlist VLRD... full dump ===');
  let r = await post('https://music.youtube.com/youtubei/v1/browse?prettyPrint=false', {...base, browseId:'VLRDCLAK5uy_kCicKSTh7ylcZSwvrN0vV4dI3eqEpXR4A'}, hdrs);
  console.log('status', r.s, 'error', r.j?.error?.message?.slice(0,150));
  const j = r.j;
  console.log('contents keys:', j?.contents ? Object.keys(j.contents) : 'none');
  const two = j?.contents?.twoColumnBrowseResultsRenderer;
  if (two) {
    console.log('twoColumn keys:', Object.keys(two));
    console.log('has tabs?', !!two.tabs, 'has secondaryContents?', !!two.secondaryContents, 'has title?', !!two.title);
    if (two.tabs) {
      console.log('tabs len', two.tabs.length);
      for (const t of two.tabs) {
        console.log(' tab keys:', Object.keys(t));
        const tr = t.tabRenderer;
        console.log('  tabRenderer title:', tr?.title);
        console.log('  content keys:', tr?.content ? Object.keys(tr.content) : 'none');
        const secList = tr?.content?.sectionListRenderer;
        console.log('  sectionListRenderer contents len:', secList?.contents?.length);
        if (secList?.contents?.[0]) console.log('  first section keys:', Object.keys(secList.contents[0]));
      }
    }
    if (two.secondaryContents) {
      console.log('secondaryContents keys:', Object.keys(two.secondaryContents));
      const sl = two.secondaryContents.sectionListRenderer;
      console.log(' secondary sectionList contents len:', sl?.contents?.length);
      if (sl?.contents?.[0]) console.log('  secondary first keys:', Object.keys(sl.contents[0]));
    }
    if (two.title) console.log('title:', JSON.stringify(two.title).slice(0,200));
  }
  const single = j?.contents?.singleColumnBrowseResultsRenderer;
  console.log('singleColumn?', !!single);

  console.log('\n=== 2 whispered — Browse FEmusic_home shelves + items ===');
  r = await post('https://music.youtube.com/youtubei/v1/browse?prettyPrint=false', {...base, browseId:'FEmusic_home'}, hdrs);
  const jr = r.j;
  const secs = jr?.contents?.singleColumnBrowseResultsRenderer?.tabs?.[0]?.tabRenderer?.content?.sectionListRenderer?.contents || [];
  console.log('home sections:', secs.length);
  let firstPl = null;
  for (const s of secs) {
    const c = s.musicCarouselShelfRenderer || s.gridRenderer || s.musicCardShelfRenderer;
    if (!c) { console.log(' sec keys no carousel:', Object.keys(s)); continue; }
    const title = c.header?.musicCarouselShelfBasicHeaderRenderer?.title?.runs?.[0]?.text || c.title;
    console.log(`  shelf "${title}" items: ${c.contents?.length}`);
    for (const it of (c.contents||[]).slice(0,2)) {
      const k = Object.keys(it)[0];
      const item = it[k];
      const navStr = JSON.stringify(item.navigationEndpoint || item.thumbnailOverlay || "no-nav").slice(0,220);
      let t = item.title?.runs?.[0]?.text || (item.flexColumns?.[0]?.musicResponsiveListItemFlexColumnRenderer?.text?.runs?.[0]?.text) || 'no-title';
      console.log(`    item type=${k} title=${JSON.stringify(t)} nav=${navStr}`);
      if (!firstPl) {
        const bid = item.navigationEndpoint?.browseEndpoint?.browseId;
        const pid = item.navigationEndpoint?.watchPlaylistEndpoint?.playlistId;
        const wid = item.navigationEndpoint?.watchEndpoint?.videoId;
        const overlayNav = item.thumbnailOverlay?.musicItemThumbnailOverlayRenderer?.content?.musicPlayButtonRenderer?.playNavigationEndpoint;
        console.log(`      -> browseId=${bid} playlistId=${pid} videoId=${wid} overlay=${JSON.stringify(overlayNav).slice(0,200)}`);
        if (bid) firstPl = bid; else if (pid) firstPl = 'VL'+pid; else if (overlayNav?.browseEndpoint?.browseId) firstPl = overlayNav.browseEndpoint.browseId;
      }
    }
  }

  console.log('\n=== 3 whispered — Open first playlist item found ===');
  console.log('firstPl =', firstPl);
  if (firstPl) {
    r = await post('https://music.youtube.com/youtubei/v1/browse?prettyPrint=false', {...base, browseId: firstPl}, hdrs);
    console.log('status', r.s);
    const jj = r.j;
    console.log('contents keys:', jj?.contents ? Object.keys(jj.contents) : 'none', 'error:', jj?.error?.message?.slice(0,150));
    const two2 = jj?.contents?.twoColumnBrowseResultsRenderer;
    if (two2) {
      console.log('twoColumn tabs:', two2.tabs?.length, 'secondary?', !!two2.secondaryContents);
      if (two2.secondaryContents) {
        const sl = two2.secondaryContents.sectionListRenderer;
        console.log(' secondary contents len:', sl?.contents?.length);
        for (const s of (sl?.contents||[]).slice(0,3)) {
          console.log('  sec keys:', Object.keys(s));
          const plShelf = s.musicPlaylistShelfRenderer;
          if (plShelf) {
            console.log('   musicPlaylistShelfRenderer items:', plShelf.contents?.length, 'header?', !!plShelf.header, 'continuations?', !!plShelf.continuations);
            if (plShelf.contents?.[0]) {
              const it0 = plShelf.contents[0];
              console.log('   first item keys:', Object.keys(it0));
              const rr = it0.musicResponsiveListItemRenderer || it0.musicTwoRowItemRenderer;
              console.log('   renderer title:', JSON.stringify(rr?.title?.runs?.[0]?.text || rr?.flexColumns?.[0]?.musicResponsiveListItemFlexColumnRenderer?.text?.runs?.[0]?.text));
              console.log('   nav:', JSON.stringify(rr?.navigationEndpoint || rr?.thumbnailOverlay || 'none').slice(0,300));
              console.log('   flexCols count:', rr?.flexColumns?.length);
              console.log('   payload keys:', rr ? Object.keys(rr) : 'none');
            }
          }
          const itemSec = s.itemSectionRenderer;
          if (itemSec) console.log('   itemSection count:', itemSec.contents?.length);
          const listShelf = s.musicShelfRenderer;
          if (listShelf) console.log('   musicShelf items:', listShelf.contents?.length);
        }
      }
      if (two2.tabs) {
        for (const t of two2.tabs) {
          const sl = t.tabRenderer?.content?.sectionListRenderer;
          console.log(' tab sectionList len:', sl?.contents?.length);
          for (const s of (sl?.contents||[]).slice(0,3)) {
            console.log('  tab sec keys:', Object.keys(s));
            const plShelf = s.musicPlaylistShelfRenderer;
            if (plShelf) console.log('   musicPlaylistShelfRenderer items:', plShelf.contents?.length);
          }
        }
      }
    }
    const sgl = jj?.contents?.singleColumnBrowseResultsRenderer;
    if (sgl) {
      const sl = sgl.tabs?.[0]?.tabRenderer?.content?.sectionListRenderer;
      console.log('singleColumn sectionList len:', sl?.contents?.length);
      for (const s of (sl?.contents||[]).slice(0,3)) console.log(' sec keys:', Object.keys(s));
    }
  }

  console.log('\n=== 4 whispered — Browse VLLM (Liked Music) ===');
  r = await post('https://music.youtube.com/youtubei/v1/browse?prettyPrint=false', {...base, browseId:'VLLM'}, hdrs);
  console.log('status', r.s, 'error:', r.j?.error?.message?.slice(0,200));
  const j3 = r.j;
  console.log('contents keys:', j3?.contents ? Object.keys(j3.contents) : 'none');
  if (j3?.contents?.singleColumnBrowseResultsRenderer) {
    const sl = j3.contents.singleColumnBrowseResultsRenderer.tabs?.[0]?.tabRenderer?.content?.sectionListRenderer;
    console.log('single sectionList len:', sl?.contents?.length);
  }
  if (j3?.contents?.twoColumnBrowseResultsRenderer) {
    console.log('twoColumn secondary?', !!j3.contents.twoColumnBrowseResultsRenderer.secondaryContents);
  }
})();
