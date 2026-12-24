const https = require('https');
function post(url, body, hdrs={}) { return new Promise(res => { const h={'Content-Type':'application/json',...hdrs}; const req=https.request(url,{method:'POST',headers:h},r=>{let d='';r.on('data',c=>d+=c);r.on('end',()=>{try{res({s:r.statusCode,j:JSON.parse(d)})}catch(e){res({s:r.statusCode,b:d})}})}); req.write(JSON.stringify(body)); req.end(); }); }
const base = { context: { client: { clientName:'WEB_REMIX', clientVersion:'1.20231201.01.00', hl:'en', gl:'US' } } };
const hdrs = {'Origin':'https://music.youtube.com','Referer':'https://music.youtube.com/','User-Agent':'Mozilla/5.0'};
(async()=>{
  console.log('=== Playlists that map to browse IDs - what a real user playlist looks like ===');
  // Common user playlist browse: VLPL... is the standard form
  for (const bid of ['VLLM','VLPLvoqC2ztXREI3VwlNdpw8iXAinhNEFMUD','VLPLlLI-kEwLBH7yeVvmGOfB46kwPWMKBVK7']) {
    const r = await post('https://music.youtube.com/youtubei/v1/browse?prettyPrint=false', {...base, browseId:bid}, hdrs);
    console.log(`\n--- ${bid} status=${r.s} ---`);
    const t = r.j?.contents?.twoColumnBrowseResultsRenderer;
    const s = r.j?.contents?.singleColumnBrowseResultsRenderer;
    console.log('  twoColumn:', !!t, 'singleColumn:', !!s, 'error:', r.j?.error?.message?.slice(0,120));
    if (t?.secondaryContents) {
      const sl = t.secondaryContents.sectionListRenderer;
      console.log('  secondary len:', sl?.contents?.length);
      for (const sec of sl.contents) {
        const pl = sec.musicPlaylistShelfRenderer;
        if (pl) console.log('   musicPlaylistShelfRenderer items:', pl.contents?.length, 'first title:', pl.contents?.[0]?.musicResponsiveListItemRenderer?.flexColumns?.[0]?.musicResponsiveListItemFlexColumnRenderer?.text?.runs?.[0]?.text);
      }
    }
    if (s?.tabs?.[0]?.tabRenderer?.content?.sectionListRenderer?.contents?.[0]) {
      const sec = s.tabs[0].tabRenderer.content.sectionListRenderer.contents[0];
      console.log('  single sec keys:', Object.keys(sec));
    }
  }
  console.log('\n=== FEmusic_home musicShelf vs carousel check (already done in debug script) ===');
})();
