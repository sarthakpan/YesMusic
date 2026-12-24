const https = require('https');
const fs = require('fs');

const headers = {
  'User-Agent': 'Mozilla/5.0 (X11; Linux x86_64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/130.0 Safari/537.36',
  'Accept-Language': 'en-US'
};

function get(url, hdrs) {
  return new Promise(res => {
    https.get(url, {headers: hdrs}, r => {
      let b = '';
      r.on('data', d => b += d);
      r.on('end', () => res({s: r.statusCode, body: b, headers: r.headers}));
    }).on('error', e => res({s: 0, body: e.message}));
  });
}

function post(url, body, hdrs) {
  return new Promise(res => {
    const h = { 'Content-Type': 'application/json', ...hdrs };
    const req = https.request(url, { method: 'POST', headers: h }, r => {
      let data = '';
      r.on('data', d => data += d);
      r.on('end', () => {
        try { res({s: r.statusCode, j: JSON.parse(data)}); }
        catch(e) { res({s: r.statusCode, body: data}); }
      });
    });
    req.write(JSON.stringify(body));
    req.end();
  });
}

(async () => {
  console.log('[1] Fetch VISITOR_DATA and client version from music.youtube.com');
  const musicRes = await get('https://music.youtube.com/', headers);
  let visitor = '';
  let mver = '1.20231201.01.00';
  const m = musicRes.body.match(/"VISITOR_DATA":"([^"]+)"/);
  if (m) visitor = m[1];
  const v = musicRes.body.match(/"INNERTUBE_CLIENT_VERSION":"([^"]+)"/);
  if (v) mver = v[1];
  console.log('Visitor len:', visitor.length, 'version:', mver);

  console.log('[2] Fetch visitor data from www.youtube.com as in OmegaTube core');
  const ytRes = await get('https://www.youtube.com/', headers);
  const yt = ytRes.body.match(/"VISITOR_DATA":"([^"]+)"/);
  const ytVer = ytRes.body.match(/"INNERTUBE_CLIENT_VERSION":"([^"]+)"/);
  console.log('YT visitor len:', yt ? yt[1].length : 0, 'version:', ytVer ? ytVer[1] : 'none');

  console.log('[3] Try WEB_REMIX browse FEmusic_home with visitorData');
  const apiHeaders = {
    'User-Agent': 'Mozilla/5.0 (X11; Linux x86_64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/130.0 Safari/537.36',
    'Origin': 'https://music.youtube.com',
    'Referer': 'https://music.youtube.com/',
    'X-YouTube-Client-Name': '67',
    'X-YouTube-Client-Version': mver,
    'X-Goog-Visitor-Id': visitor
  };
  const browse = await post('https://music.youtube.com/youtubei/v1/browse?prettyPrint=false', {
    context: { client: { clientName: 'WEB_REMIX', clientVersion: mver, hl: 'en', gl: 'US', visitorData: visitor } },
    browseId: 'FEmusic_home'
  }, apiHeaders);
  console.log('browse status', browse.s);
  const shelves = browse.j?.contents?.singleColumnBrowseResultsRenderer?.tabs?.[0]?.tabRenderer?.content?.sectionListRenderer?.contents || [];
  console.log('shelves count:', shelves.length);
  for (const s of shelves.slice(0,5)) {
    const c = s.musicCarouselShelfRenderer;
    if (c) {
      const title = c.header?.musicCarouselShelfBasicHeaderRenderer?.title?.runs?.[0]?.text;
      const items = c.contents?.length || 0;
      let sample = '';
      if (c.contents?.[0]) {
        const it = c.contents[0].musicTwoRowItemRenderer || c.contents[0].musicResponsiveListItemRenderer;
        if (it) {
          sample = JSON.stringify(it).slice(0, 200);
        }
      }
      console.log(`  - Shelf "${title}": ${items} items. Sample: ${sample}`);
    }
  }

  console.log('[4] Try signed-in library via OAuth Authorization Header');
  const token = 'A.ya94.EXIVATE_SAMPLER';
  const libHeaders = { ...apiHeaders, Authorization: 'Bearer ' + token, Origin: 'https://www.youtube.com', Referer: 'https://www.youtube.com/' };
  const libBrowse = await post('https://www.youtube.com/youtubei/v1/browse?prettyPrint=false', {
    context: { client: { clientName: 'TVHTML5', clientVersion: '5.20260707', hl: 'en', gl: 'US' } },
    browseId: 'FEplaylist_aggregation'
  }, libHeaders);
  console.log('TV FEplaylist_aggregation status', libBrowse.s, JSON.stringify(libBrowse.j).slice(0, 200));
})();
