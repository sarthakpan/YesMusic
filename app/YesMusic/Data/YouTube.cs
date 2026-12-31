using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using YesMusic.Util;

namespace YesMusic.Data
{
    public class VideoItem
    {
        public string Id, Title, Channel, Duration, Views, Published, Thumbnail;
        public bool Live;
        public int WatchedPercent;
        public string PlaylistId = "";
        public string Kind = "video";
        public bool IsList => Kind == "playlist" || Kind == "album" || Kind == "mix";

        public bool HasValidVideoId
        {
            get
            {
                if (string.IsNullOrEmpty(Id) || Id.Length != 11) return false;
                for (int i = 0; i < Id.Length; i++)
                {
                    char c = Id[i];
                    bool ok = (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '_' || c == '-';
                    if (!ok) return false;
                }
                return true;
            }
        }

        public bool IsPlayableTrack =>
            !IsList &&
            (string.IsNullOrEmpty(Kind) || Kind == "video" || Kind == "song") &&
            HasValidVideoId;
    }

    public class SkipSegment
    {
        public string Category;
        public long StartMs, EndMs;
        public bool Done;
    }

    public class VideoQuality
    {
        public int Width, Height, Fps;
        public string Codec;
    }

    public class AudioTrack
    {
        public string Id, Name;
        public bool Default;
    }

    public class CaptionTrack
    {
        public string Url, Lang, Name;
        public bool Auto, Translatable;
    }

    public class CaptionCue
    {
        public long StartMs, EndMs;
        public string Text;
    }

    public class PlaybackInfo
    {
        public List<VideoQuality> Qualities = new List<VideoQuality>();
        public VideoQuality Current;
        public bool Live;
        public string Title = "", Author = "", Description = "", Views = "", ChannelId = "";
        public List<AudioTrack> AudioTracks = new List<AudioTrack>();
        public string AudioTrack = "";
        public List<CaptionTrack> Captions = new List<CaptionTrack>();
        public Dictionary<string, string> Translations = new Dictionary<string, string>();
    }

    public class VideoDetails
    {
        public string ChannelId = "", Channel = "", ChannelAvatar = "", Subscribers = "", Date = "";
        public long Likes = -1, Dislikes = -1;
        public string LikeStatus = "";
        public int Subscribed = -1;
        public string Error;
    }

    public class AccountInfo
    {
        public string Name, Handle, Photo, Error;
    }

    public class PlayError
    {
        public string Kind = "other";
        public string Status = "";
        public string Reason = "";
        public string Detail = "";
        public bool SignedIn;
    }

    public class FeedPage
    {
        public List<VideoItem> Items = new List<VideoItem>();
        public List<VideoItem> Highlights = new List<VideoItem>();
        public string Continuation = "";
        public string Title = "";
        public string Avatar = "", Subscribers = "";
        public List<Shelf> Shelves = new List<Shelf>();
        public List<(string Name, string Params)> Chips = new List<(string Name, string Params)>();
        public string Error;
    }

    public class Shelf
    {
        public string Title = "";
        public List<VideoItem> Items = new List<VideoItem>();
        public string Continuation = "";
    }

    public static class YouTube
    {
        private static readonly HttpClient HttpClient = new HttpClient();
        public static string Region { get; set; } = "IN";
        public static string Language { get; set; } = "en";
        public static string DataDir { get; set; } = "";
        private static string _cachedVisitorData = null;
        private static string _cachedClientVersion = null;
        private static readonly object _visitorLock = new object();
        public static string UpgradeThumb(string url, string fallbackVideoId = null, int sizePx = 720)
        {
            if (string.IsNullOrEmpty(url))
            {
                return !string.IsNullOrEmpty(fallbackVideoId)
                    ? $"https://i.ytimg.com/vi/{fallbackVideoId}/hqdefault.jpg"
                    : "";
            }
            if (url.StartsWith("//")) url = "https:" + url;
            if (url.Contains("googleusercontent.com/") || url.Contains("ggpht.com/"))
            {
                // Upgrade low-res googleusercontent/ggpht square art (=w120-h120 / =w226-h226 / =s88) cleanly to crisp HD.
                string upgraded = System.Text.RegularExpressions.Regex.Replace(
                    url,
                    @"=w\d+-h\d+[^\s""]*",
                    $"=w{sizePx}-h{sizePx}-l90-rj");
                if (upgraded == url)
                {
                    upgraded = System.Text.RegularExpressions.Regex.Replace(
                        url,
                        @"=s\d+[^\s""]*",
                        $"=s{sizePx}-c-k-c0x00ffffff-no-rj");
                }
                return upgraded;
            }
            if (url.Contains("i.ytimg.com/vi/") || url.Contains("img.youtube.com/vi/"))
            {
                url = url.Replace("/default.jpg", "/hqdefault.jpg").Replace("/mqdefault.jpg", "/hqdefault.jpg");
            }
            return url;
        }

        private static readonly object _accountLock = new object();
        private static AccountInfo _cachedAccount;
        private static string _cachedAccessToken;
        private static DateTime _tokenExpiresAt = DateTime.MinValue;
        private static FeedPage _cachedSignedInHome;
        private static DateTime _cachedSignedInHomeAt = DateTime.MinValue;
        public static event Action OnAccountChanged;

        public static AccountInfo GetCachedAccount()
        {
            lock (_accountLock) return _cachedAccount;
        }

        public static void InvalidateHomeCache()
        {
            lock (_accountLock)
            {
                _cachedSignedInHome = null;
                _cachedSignedInHomeAt = DateTime.MinValue;
            }
        }

        public static void ClearAuthCache()
        {
            lock (_accountLock)
            {
                _cachedAccount = null;
                _cachedAccessToken = null;
                _tokenExpiresAt = DateTime.MinValue;
                _cachedSignedInHome = null;
                _cachedSignedInHomeAt = DateTime.MinValue;
            }
            LocalStore.ClearFeeds();
            OnAccountChanged?.Invoke();
        }

        public static async Task<string> GetAccessTokenAsync()
        {
            lock (_accountLock)
            {
                if (!string.IsNullOrEmpty(_cachedAccessToken) && DateTime.UtcNow < _tokenExpiresAt)
                {
                    return _cachedAccessToken;
                }
            }
            try
            {
                if (string.IsNullOrEmpty(DataDir)) return "";
                string authPath = System.IO.Path.Combine(DataDir, "auth.json");
                if (!System.IO.File.Exists(authPath)) return "";

                object j = Json.Parse(System.IO.File.ReadAllText(authPath));
                string refresh = Json.Str(j, "refresh_token");
                string clientId = Json.Str(j, "client_id");
                string clientSecret = Json.Str(j, "client_secret");
                if (string.IsNullOrEmpty(refresh)) return "";

                if (string.IsNullOrEmpty(clientId) || string.IsNullOrEmpty(clientSecret))
                {
                    string cfgPath = System.IO.Path.Combine(DataDir, "remote-config.json");
                    if (System.IO.File.Exists(cfgPath))
                    {
                        object rc = Json.Parse(System.IO.File.ReadAllText(cfgPath));
                        object oa = Json.Obj(rc, "oauth");
                        if (string.IsNullOrEmpty(clientId)) clientId = Json.Str(oa, "fallbackClientId");
                        if (string.IsNullOrEmpty(clientSecret)) clientSecret = Json.Str(oa, "fallbackClientSecret");
                    }
                }
                if (string.IsNullOrEmpty(clientId) || string.IsNullOrEmpty(clientSecret)) return "";

                var pairs = new List<KeyValuePair<string, string>>
                {
                    new KeyValuePair<string, string>("client_id", clientId),
                    new KeyValuePair<string, string>("client_secret", clientSecret),
                    new KeyValuePair<string, string>("refresh_token", refresh),
                    new KeyValuePair<string, string>("grant_type", "refresh_token"),
                };
                using (var form = new FormUrlEncodedContent(pairs))
                {
                    var res = await HttpClient.PostAsync("https://oauth2.googleapis.com/token", form);
                    string body = await res.Content.ReadAsStringAsync();
                    if (res.IsSuccessStatusCode)
                    {
                        object tr = Json.Parse(body);
                        string token = Json.Str(tr, "access_token");
                        int exp = (int)Json.Num(tr, "expires_in", 3600);
                        if (!string.IsNullOrEmpty(token))
                        {
                            lock (_accountLock)
                            {
                                _cachedAccessToken = token;
                                _tokenExpiresAt = DateTime.UtcNow.AddSeconds(Math.Max(60, exp - 60));
                            }
                            return token;
                        }
                    }
                    else
                    {
                        Tizen.Log.Error("YesMusic", $"Token refresh failed {res.StatusCode}: {body}");
                    }
                }
            }
            catch (Exception ex)
            {
                Tizen.Log.Error("YesMusic", "GetAccessTokenAsync: " + ex.Message);
            }
            return "";
        }

        public static string GetAccessTokenFromNative() => "";

        public static async Task<(string VisitorData, string ClientVersion)> EnsureVisitorDataAsync()
        {
            lock (_visitorLock)
            {
                if (!string.IsNullOrEmpty(_cachedVisitorData) && !string.IsNullOrEmpty(_cachedClientVersion))
                {
                    return (_cachedVisitorData, _cachedClientVersion);
                }
            }

            try
            {
                var req = new HttpRequestMessage(HttpMethod.Get, "https://music.youtube.com/");
                req.Headers.Add("User-Agent", "Mozilla/5.0 (X11; Linux x86_64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/130.0 Safari/537.36");
                req.Headers.Add("Accept-Language", "en-US");

                using (var res = await HttpClient.SendAsync(req))
                {
                    if (res.IsSuccessStatusCode)
                    {
                        string body = await res.Content.ReadAsStringAsync();
                        string visitor = null;
                        int idx = body.IndexOf("\"VISITOR_DATA\":\"");
                        if (idx >= 0)
                        {
                            idx += "\"VISITOR_DATA\":\"".Length;
                            int end = body.IndexOf("\"", idx);
                            if (end > idx) visitor = body.Substring(idx, end - idx);
                        }

                        string version = null;
                        int vIdx = body.IndexOf("\"INNERTUBE_CLIENT_VERSION\":\"");
                        if (vIdx >= 0)
                        {
                            vIdx += "\"INNERTUBE_CLIENT_VERSION\":\"".Length;
                            int vEnd = body.IndexOf("\"", vIdx);
                            if (vEnd > vIdx) version = body.Substring(vIdx, vEnd - vIdx);
                        }

                        if (!string.IsNullOrEmpty(visitor) && !string.IsNullOrEmpty(version))
                        {
                            _cachedVisitorData = visitor;
                            _cachedClientVersion = version;
                            return (_cachedVisitorData, _cachedClientVersion);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Tizen.Log.Error("YesMusic", "EnsureVisitorData: " + ex.Message);
            }

            return ("", "1.20231201.01.00");
        }

        public static Task<FeedPage> SearchMusicAsync(string query) => SearchMusicAsync(query, null, null);

        public static async Task<FeedPage> SearchMusicAsync(string query, string searchParams, string continuation = null)
        {
            Tizen.Log.Info("YesMusic", $"SearchMusicAsync: query={query}, params={searchParams}, cont={(continuation?.Length ?? 0)}");
            try
            {
                var (visitor, version) = await EnsureVisitorDataAsync();
                var req = new Dictionary<string, object>
                {
                    ["context"] = new Dictionary<string, object>
                    {
                        ["client"] = new Dictionary<string, object>
                        {
                            ["clientName"] = "WEB_REMIX",
                            ["clientVersion"] = version,
                            ["hl"] = Language ?? "en",
                            ["gl"] = Region ?? "IN",
                            ["visitorData"] = visitor
                        }
                    }
                };
                if (!string.IsNullOrEmpty(continuation))
                {
                    req["continuation"] = continuation;
                }
                else
                {
                    req["query"] = query ?? "top songs";
                    if (!string.IsNullOrEmpty(searchParams))
                    {
                        req["params"] = searchParams;
                    }
                }

                string body = Json.Write(req);
                using (var content = new StringContent(body, Encoding.UTF8, "application/json"))
                {
                    var request = new HttpRequestMessage(HttpMethod.Post, "https://music.youtube.com/youtubei/v1/search?prettyPrint=false");
                    request.Headers.Add("User-Agent", "Mozilla/5.0 (X11; Linux x86_64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/130.0 Safari/537.36");
                    request.Headers.Add("Origin", "https://music.youtube.com");
                    request.Headers.Add("Referer", "https://music.youtube.com/");
                    request.Headers.Add("X-YouTube-Client-Version", version);
                    if (!string.IsNullOrEmpty(visitor))
                    {
                        request.Headers.Add("X-Goog-Visitor-Id", visitor);
                    }
                    request.Content = content;

                    var res = await HttpClient.SendAsync(request);
                    Tizen.Log.Info("YesMusic", $"SearchMusicAsync: status={res.StatusCode}");
                    if (res.IsSuccessStatusCode)
                    {
                        string raw = await res.Content.ReadAsStringAsync();
                        Tizen.Log.Info("YesMusic", $"SearchMusicAsync: response length={raw.Length}");
                        object root = Json.Parse(raw);
                        var page = ParseMusicSearch(root);
                        Tizen.Log.Info("YesMusic", $"SearchMusicAsync: parsed Items={page.Items.Count}, Chips={page.Chips.Count}, HasCont={!string.IsNullOrEmpty(page.Continuation)}");
                        return page;
                    }
                    else
                    {
                        string err = await res.Content.ReadAsStringAsync();
                        Tizen.Log.Error("YesMusic", $"SearchMusicAsync: error {res.StatusCode} - {err}");
                        return new FeedPage { Error = $"HTTP {(int)res.StatusCode}" };
                    }
                }
            }
            catch (Exception ex)
            {
                Tizen.Log.Error("YesMusic", "SearchMusic: " + ex.Message);
                return new FeedPage { Error = ex.Message };
            }
        }

        public static async Task<FeedPage> BrowseMusicAsync(string browseId, string browseParams = null, string continuation = null)
        {
            Tizen.Log.Info("YesMusic", $"BrowseMusicAsync: browseId={browseId}, params={browseParams}, cont={continuation}");
            try
            {
                var (visitor, version) = await EnsureVisitorDataAsync();
                var req = new Dictionary<string, object>
                {
                    ["context"] = new Dictionary<string, object>
                    {
                        ["client"] = new Dictionary<string, object>
                        {
                            ["clientName"] = "WEB_REMIX",
                            ["clientVersion"] = version,
                            ["hl"] = Language ?? "en",
                            ["gl"] = Region ?? "IN",
                            ["visitorData"] = visitor
                        }
                    }
                };
                string url = "https://music.youtube.com/youtubei/v1/browse?prettyPrint=false";
                if (!string.IsNullOrEmpty(continuation))
                {
                    req["continuation"] = continuation;
                    url = "https://music.youtube.com/youtubei/v1/browse?continuation=" + Uri.EscapeDataString(continuation) + "&prettyPrint=false";
                }
                else
                {
                    req["browseId"] = browseId ?? "FEmusic_home";
                    if (!string.IsNullOrEmpty(browseParams))
                    {
                        req["params"] = browseParams;
                    }
                }

                string body = Json.Write(req);
                using (var content = new StringContent(body, Encoding.UTF8, "application/json"))
                {
                    var request = new HttpRequestMessage(HttpMethod.Post, url);
                    request.Headers.Add("User-Agent", "Mozilla/5.0 (X11; Linux x86_64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/130.0 Safari/537.36");
                    request.Headers.Add("Origin", "https://music.youtube.com");
                    request.Headers.Add("Referer", "https://music.youtube.com/");
                    request.Headers.Add("X-YouTube-Client-Version", version);
                    if (!string.IsNullOrEmpty(visitor))
                    {
                        request.Headers.Add("X-Goog-Visitor-Id", visitor);
                    }
                    request.Content = content;

                    var res = await HttpClient.SendAsync(request);
                    Tizen.Log.Info("YesMusic", $"BrowseMusicAsync: status={res.StatusCode}");
                    if (res.IsSuccessStatusCode)
                    {
                        string raw = await res.Content.ReadAsStringAsync();
                        Tizen.Log.Info("YesMusic", $"BrowseMusicAsync: response length={raw.Length}");
                        object root = Json.Parse(raw);
                        var page = ParseMusicBrowse(root);
                        Tizen.Log.Info("YesMusic", $"BrowseMusicAsync: parsed page - Items={page.Items.Count}, Shelves={page.Shelves.Count}, Chips={page.Chips.Count}");
                        if (page != null && (page.Shelves.Count > 0 || page.Items.Count > 0)) return page;
                    }
                    else
                    {
                        string err = await res.Content.ReadAsStringAsync();
                        Tizen.Log.Error("YesMusic", $"BrowseMusicAsync: error {res.StatusCode} - {err}");
                    }
                }
            }
            catch (Exception ex)
            {
                Tizen.Log.Error("YesMusic", "BrowseMusic: " + ex.Message);
            }
            return null;
        }

        public static async Task<FeedPage> BrowseMusicFeedAsync(string chipParams)
        {
            var feedPage = new FeedPage { Title = "Home" };
            var seenTitles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                var page = await BrowseMusicAsync("FEmusic_home", chipParams, null);
                if (page != null)
                {
                    foreach (var s in page.Shelves)
                    {
                        if (s.Items.Count > 0 && seenTitles.Add(s.Title))
                            feedPage.Shelves.Add(s);
                    }
                    if (feedPage.Shelves.Count == 0 && page.Items.Count > 0)
                    {
                        feedPage.Shelves.Add(new Shelf { Title = "Featured", Items = page.Items });
                    }
                }
            }
            catch (Exception ex)
            {
                Tizen.Log.Error("YesMusic", "BrowseMusicFeedAsync: " + ex.Message);
            }
            return feedPage;
        }

        public static async Task<FeedPage> BrowseHistoryAsync()
        {
            var histPage = new FeedPage { Title = "History" };
            var seenTitles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            if (SignedIn())
            {
                try
                {
                    FeedPage nativeHist = await Task.Run(() => ToPage(Call(NativeCore.YtBrowse("FEhistory", ""))));
                    if (nativeHist != null)
                    {
                        var cloudItems = FilterPlayableTracks(nativeHist.Items);
                        if (cloudItems.Count > 0 && seenTitles.Add("YouTube Watch History"))
                        {
                            histPage.Shelves.Add(new Shelf { Title = "YouTube Watch History", Items = cloudItems });
                        }
                        foreach (var s in nativeHist.Shelves)
                        {
                            var items = FilterPlayableTracks(s.Items);
                            if (items.Count > 0 && seenTitles.Add(s.Title))
                            {
                                histPage.Shelves.Add(new Shelf { Title = s.Title, Items = items });
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    Tizen.Log.Error("YesMusic", "BrowseHistoryAsync native: " + ex.Message);
                }
            }

            // Always include or fallback to local played history
            try
            {
                var localItems = LocalStore.LoadHistory();
                if (localItems != null && localItems.Count > 0 && seenTitles.Add("Recently Played"))
                {
                    histPage.Shelves.Insert(0, new Shelf { Title = "Recently Played", Items = localItems });
                }
            }
            catch (Exception ex)
            {
                Tizen.Log.Error("YesMusic", "BrowseHistoryAsync local: " + ex.Message);
            }

            return histPage;
        }

        private static List<VideoItem> FilterPlayableTracks(List<VideoItem> source)
        {
            var result = new List<VideoItem>();
            if (source == null) return result;
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var it in source)
            {
                if (it != null && it.IsPlayableTrack && seen.Add(it.Id))
                {
                    result.Add(it);
                }
            }
            return result;
        }

        private static Task<FeedPage> BrowseTvMusicHomeAsync(string continuation = "") =>
            BrowseTvBrowseAsync("FEtopics_music", continuation);

        private static async Task<FeedPage> BrowseTvBrowseAsync(string browseId, string continuation = "")
        {
            try
            {
                string tok = await GetAccessTokenAsync();
                if (string.IsNullOrEmpty(tok)) return null;

                string tvVer = "7.20260707.12.00";
                string tvUa = "Mozilla/5.0 (SMART-TV; Linux; Tizen 6.5) AppleWebKit/537.36 (KHTML, like Gecko) SamsungBrowser/4.0 TV Safari/537.36";
                try
                {
                    string cfgPath = System.IO.Path.Combine(DataDir ?? "", "remote-config.json");
                    if (System.IO.File.Exists(cfgPath))
                    {
                        object rc = Json.Parse(System.IO.File.ReadAllText(cfgPath));
                        object bc = Json.Obj(Json.Obj(rc, "innertube"), "browse");
                        if (!string.IsNullOrEmpty(Json.Str(bc, "clientVersion"))) tvVer = Json.Str(bc, "clientVersion");
                        if (!string.IsNullOrEmpty(Json.Str(bc, "userAgent"))) tvUa = Json.Str(bc, "userAgent");
                    }
                }
                catch { }

                var payload = new Dictionary<string, object>
                {
                    ["context"] = new Dictionary<string, object>
                    {
                        ["client"] = new Dictionary<string, object>
                        {
                            ["clientName"] = "TVHTML5",
                            ["clientVersion"] = tvVer,
                            ["hl"] = Language ?? "en",
                            ["gl"] = Region ?? "IN"
                        }
                    }
                };
                if (!string.IsNullOrEmpty(continuation)) payload["continuation"] = continuation;
                else payload["browseId"] = browseId ?? "FEtopics_music";

                var msg = new HttpRequestMessage(HttpMethod.Post, "https://www.youtube.com/youtubei/v1/browse?prettyPrint=false");
                msg.Headers.TryAddWithoutValidation("User-Agent", tvUa);
                msg.Headers.TryAddWithoutValidation("Origin", "https://www.youtube.com");
                msg.Headers.TryAddWithoutValidation("Authorization", "Bearer " + tok);
                msg.Content = new StringContent(Json.Write(payload), Encoding.UTF8, "application/json");
                var res = await HttpClient.SendAsync(msg);
                if (!res.IsSuccessStatusCode) return null;

                string raw = await res.Content.ReadAsStringAsync();
                return ParseTvMusicBrowse(Json.Parse(raw));
            }
            catch (Exception ex)
            {
                Tizen.Log.Error("YesMusic", $"BrowseTvBrowseAsync({browseId}): " + ex.Message);
                return null;
            }
        }

        private static string TvRunsText(object obj)
        {
            if (obj == null) return "";
            string s = Json.Str(obj, "simpleText");
            if (!string.IsNullOrEmpty(s)) return s;
            var runs = Json.Arr(obj, "runs");
            if (runs == null || runs.Count == 0) return "";
            var sb = new StringBuilder();
            foreach (object r in runs) sb.Append(Json.Str(r, "text"));
            return sb.ToString();
        }

        private static string FindNestedString(object node, string targetKey)
        {
            if (node == null) return "";
            if (node is Dictionary<string, object> d)
            {
                if (d.TryGetValue(targetKey, out object v) && v is string str && !string.IsNullOrEmpty(str)) return str;
                foreach (var kv in d)
                {
                    string found = FindNestedString(kv.Value, targetKey);
                    if (!string.IsNullOrEmpty(found)) return found;
                }
            }
            else if (node is System.Collections.IList list)
            {
                foreach (object el in list)
                {
                    string found = FindNestedString(el, targetKey);
                    if (!string.IsNullOrEmpty(found)) return found;
                }
            }
            return "";
        }

        private static VideoItem ParseTvTile(object tile)
        {
            if (tile == null) return null;
            object cmd = Json.Obj(tile, "onSelectCommand");
            object watch = Json.Obj(cmd, "watchEndpoint");
            object watchPl = Json.Obj(cmd, "watchPlaylistEndpoint");
            object browseEp = Json.Obj(cmd, "browseEndpoint");

            string vid = Json.Str(watch, "videoId");
            string plId = Json.Str(watch, "playlistId");
            if (string.IsNullOrEmpty(plId)) plId = Json.Str(watchPl, "playlistId");
            string browseId = Json.Str(browseEp, "browseId");
            if (string.IsNullOrEmpty(plId) && !string.IsNullOrEmpty(browseId) &&
                (browseId.StartsWith("VL") || browseId.StartsWith("PL") || browseId.StartsWith("MPRE") || browseId.StartsWith("OLAK") || browseId == "LM" || browseId == "LL"))
            {
                plId = browseId;
            }
            if (string.IsNullOrEmpty(vid) && string.IsNullOrEmpty(plId)) return null;

            object meta = Json.Obj(Json.Obj(tile, "metadata"), "tileMetadataRenderer");
            string title = TvRunsText(Json.Obj(meta, "title"));
            if (string.IsNullOrEmpty(title)) return null;

            var parts = new List<string>();
            var lines = Json.Arr(meta, "lines");
            if (lines != null)
            {
                foreach (object ln in lines)
                {
                    var lItems = Json.Arr(Json.Obj(ln, "lineRenderer"), "items");
                    if (lItems == null) continue;
                    foreach (object li in lItems)
                    {
                        string txt = TvRunsText(Json.Obj(Json.Obj(li, "lineItemRenderer"), "text")).Trim();
                        if (!string.IsNullOrEmpty(txt) && txt != "•") parts.Add(txt);
                    }
                }
            }

            object header = Json.Obj(Json.Obj(tile, "header"), "tileHeaderRenderer");
            string thumb = "";
            var thumbs = Json.Arr(Json.Obj(header, "thumbnail"), "thumbnails");
            if (thumbs != null && thumbs.Count > 0) thumb = Json.Str(thumbs[thumbs.Count - 1], "url");

            string duration = "";
            bool isLive = false;
            var overlays = Json.Arr(header, "thumbnailOverlays");
            if (overlays != null)
            {
                foreach (object ov in overlays)
                {
                    object ts = Json.Obj(ov, "thumbnailOverlayTimeStatusRenderer");
                    if (ts == null) continue;
                    duration = TvRunsText(Json.Obj(ts, "text"));
                    if (Json.Str(ts, "style") == "LIVE") isLive = true;
                    break;
                }
            }

            string contentType = Json.Str(tile, "contentType");
            string tileStyle = Json.Str(tile, "style");
            bool isAlbumTile = !string.IsNullOrEmpty(plId) &&
                               (plId.StartsWith("MPRE") || plId.StartsWith("OLAK") || plId.StartsWith("VLMPRE") || plId.StartsWith("VLOLAK"));
            bool isNamedMix = !string.IsNullOrEmpty(plId) && plId.StartsWith("RD") &&
                              plId != ("RD" + vid) && plId != ("RDAMVM" + vid);
            bool isPlaylistTile = contentType == "TILE_CONTENT_TYPE_PLAYLIST" || string.IsNullOrEmpty(vid) ||
                                  isAlbumTile || isNamedMix ||
                                  (!string.IsNullOrEmpty(plId) && (plId.StartsWith("PL") || plId.StartsWith("VL")));

            string kind = "video";
            if (isAlbumTile)
            {
                kind = "album";
            }
            else if (isNamedMix && !plId.StartsWith("RDCLAK"))
            {
                kind = "mix";
            }
            else if (isPlaylistTile)
            {
                kind = "playlist";
            }
            if (!string.IsNullOrEmpty(plId) && plId.StartsWith("RD") && !plId.StartsWith("RDCLAK") && string.IsNullOrEmpty(duration))
            {
                duration = "MIX";
            }

            return new VideoItem
            {
                Id = kind == "video" ? vid : (!string.IsNullOrEmpty(plId) ? plId : vid),
                PlaylistId = !string.IsNullOrEmpty(plId) ? plId : "",
                Title = title,
                Channel = parts.Count > 0 ? parts[0] : (tileStyle == "TILE_STYLE_YTLR_SQUARE" ? "Mix & Playlist" : ""),
                Views = parts.Count > 1 ? parts[1] : "",
                Published = parts.Count > 2 ? parts[2] : "",
                Duration = duration,
                Live = isLive,
                Thumbnail = UpgradeThumb(thumb, vid),
                Kind = kind,
            };
        }

        private static FeedPage ParseTvMusicBrowse(object root)
        {
            var page = new FeedPage();
            if (root == null) return page;

            void CollectTvTiles(object node, List<VideoItem> outItems, HashSet<string> seenIds)
            {
                if (node == null) return;
                if (node is Dictionary<string, object> d)
                {
                    if (d.TryGetValue("tileRenderer", out object tile))
                    {
                        var item = ParseTvTile(tile);
                        if (item != null)
                        {
                            string key = (item.Id ?? "") + "|" + (item.PlaylistId ?? "");
                            if (seenIds.Add(key)) outItems.Add(item);
                        }
                        return;
                    }
                    foreach (var kv in d)
                    {
                        if (kv.Key == "adSlotRenderer") continue;
                        CollectTvTiles(kv.Value, outItems, seenIds);
                    }
                }
                else if (node is System.Collections.IList arr)
                {
                    foreach (object el in arr) CollectTvTiles(el, outItems, seenIds);
                }
            }

            void WalkShelves(object node)
            {
                if (node == null) return;
                if (node is Dictionary<string, object> d)
                {
                    if (d.TryGetValue("shelfRenderer", out object shObj) && shObj is Dictionary<string, object> shDict)
                    {
                        if (Json.Str(shDict, "tvhtml5ShelfRendererType") == "TVHTML5_SHELF_RENDERER_TYPE_SHORTS") return;
                        object headerRenderer = Json.Obj(shDict, "headerRenderer");
                        string title = TvRunsText(Json.Obj(Json.Obj(headerRenderer, "shelfHeaderRenderer"), "title"));
                        if (string.IsNullOrEmpty(title)) title = TvRunsText(Json.Obj(headerRenderer, "title"));
                        if (string.IsNullOrEmpty(title)) title = FindNestedString(headerRenderer, "text");
                        title = (title ?? "").Trim();
                        if (string.Equals(title, "Similar to", StringComparison.OrdinalIgnoreCase))
                        {
                            string sub = TvRunsText(Json.Obj(Json.Obj(headerRenderer, "shelfHeaderRenderer"), "subtitle")).Trim();
                            title = !string.IsNullOrEmpty(sub) ? $"Similar to {sub}" : "More Like What You Play";
                        }

                        var items = new List<VideoItem>();
                        var seen = new HashSet<string>();
                        CollectTvTiles(Json.Obj(shDict, "content"), items, seen);
                        if (items.Count > 0)
                        {
                            page.Shelves.Add(new Shelf { Title = !string.IsNullOrEmpty(title) ? title : "For You", Items = items });
                        }
                        return;
                    }
                    if (d.TryGetValue("nextContinuationData", out object ncd) && string.IsNullOrEmpty(page.Continuation))
                    {
                        string tok = Json.Str(ncd, "continuation");
                        if (!string.IsNullOrEmpty(tok)) page.Continuation = tok;
                    }
                    foreach (var kv in d)
                    {
                        if (kv.Key == "adSlotRenderer") continue;
                        WalkShelves(kv.Value);
                    }
                }
                else if (node is System.Collections.IList arr)
                {
                    foreach (object el in arr) WalkShelves(el);
                }
            }

            WalkShelves(root);
            return page;
        }

        private static int SignedInHomeShelfPriority(string title)
        {
            if (string.IsNullOrEmpty(title)) return 90;
            string t = title.ToLowerInvariant();
            if (t.Contains("recently played")) return 0;
            if (t.Contains("listen again")) return 1;
            if (t.Contains("mixed for you")) return 2;
            if (t.Contains("new release")) return 3;
            if (t.Contains("artist mixes")) return 4;
            if (t.Contains("mood and genre")) return 5;
            if (t.Contains("from your library")) return 6;
            if (t.Contains("forgotten favorites")) return 7;
            if (t.Contains("recommended albums")) return 8;
            if (t.Contains("recommended playlists")) return 9;
            return 20;
        }

        public static async Task<FeedPage> BrowseHomeRichAsync(string continuation = "")
        {
            var homePage = new FeedPage { Title = "Home" };
            var seenTitles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            try
            {
                // Pagination for signed-in TV Music feed
                if (!string.IsNullOrEmpty(continuation) && continuation.StartsWith("tv:"))
                {
                    var tvNext = await BrowseTvMusicHomeAsync(continuation.Substring(3));
                    if (tvNext != null)
                    {
                        foreach (var s in tvNext.Shelves)
                        {
                            if (s.Items.Count > 0 && seenTitles.Add(s.Title + "|" + (s.Items[0].Id ?? "")))
                            {
                                homePage.Shelves.Add(s);
                            }
                        }
                        if (!string.IsNullOrEmpty(tvNext.Continuation)) homePage.Continuation = "tv:" + tvNext.Continuation;
                    }
                    return homePage;
                }

                // Signed-in user: load personalized TV Music shelves across initial pages so
                // Mixed for you (New Release Mix, Supermix), New releases, Artist mixes, and Library all appear on Home
                if (string.IsNullOrEmpty(continuation) && SignedIn())
                {
                    lock (_accountLock)
                    {
                        if (_cachedSignedInHome != null && _cachedSignedInHome.Shelves.Count > 0 &&
                            (DateTime.UtcNow - _cachedSignedInHomeAt) < TimeSpan.FromMinutes(10))
                        {
                            return _cachedSignedInHome;
                        }
                    }

                    var tvTask = BrowseTvMusicHomeAsync();
                    var chipsTask = BrowseMusicAsync("FEmusic_home");
                    await Task.WhenAll(tvTask, chipsTask);

                    var pubPage = chipsTask.Result;
                    if (pubPage != null) homePage.Chips.AddRange(pubPage.Chips);

                    var collected = new List<Shelf>();
                    var seenShelfKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    var curPage = tvTask.Result;
                    string lastCont = "";

                    for (int pageNum = 0; pageNum < 5 && curPage != null; pageNum++)
                    {
                        foreach (var s in curPage.Shelves)
                        {
                            if (s.Items.Count == 0) continue;
                            bool genericTitle = string.Equals(s.Title, "For You", StringComparison.OrdinalIgnoreCase) ||
                                                s.Title.StartsWith("More Like", StringComparison.OrdinalIgnoreCase) ||
                                                s.Title.StartsWith("Similar to", StringComparison.OrdinalIgnoreCase);
                            string key = genericTitle ? (s.Title + "|" + (s.Items[0].Id ?? "")) : s.Title;
                            if (seenShelfKeys.Add(key))
                            {
                                collected.Add(s);
                            }
                        }
                        lastCont = curPage.Continuation ?? "";
                        if (string.IsNullOrEmpty(lastCont) || pageNum >= 4) break;
                        curPage = await BrowseTvMusicHomeAsync(lastCont);
                    }

                    if (collected.Count > 0)
                    {
                        collected.Sort((a, b) => SignedInHomeShelfPriority(a.Title).CompareTo(SignedInHomeShelfPriority(b.Title)));
                        homePage.Shelves.AddRange(collected);
                        if (!string.IsNullOrEmpty(lastCont))
                        {
                            homePage.Continuation = "tv:" + lastCont;
                        }
                        lock (_accountLock)
                        {
                            _cachedSignedInHome = homePage;
                            _cachedSignedInHomeAt = DateTime.UtcNow;
                        }
                        return homePage;
                    }
                }

                // Guest / signed-out Home (or continuation of public feed)
                var basePage = await BrowseMusicAsync("FEmusic_home", null, string.IsNullOrEmpty(continuation) ? null : continuation);
                if (basePage != null)
                {
                    homePage.Chips.AddRange(basePage.Chips);
                    foreach (var s in basePage.Shelves)
                    {
                        if (s.Items.Count > 0 && seenTitles.Add(s.Title))
                            homePage.Shelves.Add(s);
                    }
                    homePage.Continuation = basePage.Continuation;
                }

                // Initial FEmusic_home only returns 2 shelves; fetch first continuation page immediately for a rich Home view
                if (string.IsNullOrEmpty(continuation) && homePage.Shelves.Count < 5 && !string.IsNullOrEmpty(homePage.Continuation))
                {
                    var nextPage = await BrowseMusicAsync("FEmusic_home", null, homePage.Continuation);
                    if (nextPage != null)
                    {
                        foreach (var s in nextPage.Shelves)
                        {
                            if (s.Items.Count > 0 && seenTitles.Add(s.Title))
                                homePage.Shelves.Add(s);
                        }
                        homePage.Continuation = nextPage.Continuation;
                    }
                }
            }
            catch (Exception ex)
            {
                Tizen.Log.Error("YesMusic", "BrowseHomeRichAsync: " + ex.Message);
            }

            return homePage;
        }

        public static async Task<FeedPage> BrowseChartsRichAsync()
        {
            var chartsPage = new FeedPage { Title = "Charts" };
            var seenTitles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            try
            {
                var baseCharts = await BrowseMusicAsync("FEmusic_charts");
                if (baseCharts != null)
                {
                    foreach (var s in baseCharts.Shelves)
                    {
                        if (s.Items.Count > 0 && seenTitles.Add(s.Title))
                            chartsPage.Shelves.Add(s);
                    }
                }
            }
            catch (Exception ex)
            {
                Tizen.Log.Error("YesMusic", "BrowseChartsRichAsync: " + ex.Message);
            }

            return chartsPage;
        }

        public static async Task<FeedPage> BrowseExploreRichAsync()
        {
            var explorePage = new FeedPage { Title = "Explore" };
            var seenTitles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            try
            {
                var baseExplore = await BrowseMusicAsync("FEmusic_explore");
                if (baseExplore != null)
                {
                    foreach (var s in baseExplore.Shelves)
                    {
                        if (s.Items.Count > 0 && seenTitles.Add(s.Title))
                            explorePage.Shelves.Add(s);
                    }
                }

                var newReleases = await BrowseMusicAsync("FEmusic_new_releases");
                if (newReleases != null)
                {
                    foreach (var s in newReleases.Shelves)
                    {
                        if (s.Items.Count > 0 && seenTitles.Add(s.Title))
                            explorePage.Shelves.Add(s);
                    }
                }
            }
            catch (Exception ex)
            {
                Tizen.Log.Error("YesMusic", "BrowseExploreRichAsync: " + ex.Message);
            }

            return explorePage;
        }

        private static FeedPage ParseMusicBrowse(object root)
        {
            var page = new FeedPage();
            if (root == null) return page;

            var listsToCheck = new List<object>();

            object cont = Json.Obj(root, "continuationContents");
            if (cont != null)
            {
                object secCont = Json.Obj(cont, "sectionListContinuation");
                if (secCont != null)
                {
                    var conts = Json.Arr(secCont, "continuations");
                    if (conts != null && conts.Count > 0)
                    {
                        object ncd = Json.Obj(conts[0], "nextContinuationData");
                        if (ncd != null) page.Continuation = Json.Str(ncd, "continuation");
                    }
                    listsToCheck.Add(secCont);
                }
                else
                {
                    object pShelfCont = Json.Obj(cont, "musicPlaylistShelfContinuation");
                    if (pShelfCont != null)
                    {
                        var arr = Json.Arr(pShelfCont, "contents");
                        if (arr != null)
                        {
                            foreach (object o in arr)
                            {
                                var item = ParseMusicItem(o);
                                if (item != null) page.Items.Add(item);
                            }
                        }
                        var conts = Json.Arr(pShelfCont, "continuations");
                        if (conts != null && conts.Count > 0)
                        {
                            object ncd = Json.Obj(conts[0], "nextContinuationData");
                            if (ncd != null) page.Continuation = Json.Str(ncd, "continuation");
                        }
                        return page;
                    }
                    object mShelfCont = Json.Obj(cont, "musicShelfContinuation");
                    if (mShelfCont != null)
                    {
                        var arr = Json.Arr(mShelfCont, "contents");
                        if (arr != null)
                        {
                            foreach (object o in arr)
                            {
                                var item = ParseMusicItem(o);
                                if (item != null) page.Items.Add(item);
                            }
                        }
                        var conts = Json.Arr(mShelfCont, "continuations");
                        if (conts != null && conts.Count > 0)
                        {
                            object ncd = Json.Obj(conts[0], "nextContinuationData");
                            if (ncd != null) page.Continuation = Json.Str(ncd, "continuation");
                        }
                        return page;
                    }
                }
            }

            object rootHeader = Json.Obj(root, "header");
            if (rootHeader != null)
            {
                object hObj = Json.Obj(rootHeader, "musicImmersiveHeaderRenderer")
                           ?? Json.Obj(rootHeader, "musicVisualHeaderRenderer")
                           ?? Json.Obj(rootHeader, "musicDetailHeaderRenderer");
                if (hObj != null)
                {
                    var hTitleRuns = Json.Arr(Json.Obj(hObj, "title"), "runs");
                    if (hTitleRuns != null && hTitleRuns.Count > 0) page.Title = Json.Str(hTitleRuns[0], "text");
                    var hSubRuns = Json.Arr(Json.Obj(hObj, "subtitle"), "runs");
                    if (hSubRuns != null && hSubRuns.Count > 0) page.Subscribers = Json.Str(hSubRuns[0], "text");
                    var subBtnRuns = Json.Arr(Json.Obj(Json.Obj(Json.Obj(hObj, "subscriptionButton"), "subscribeButtonRenderer"), "subscriberCountText"), "runs");
                    if (subBtnRuns != null && subBtnRuns.Count > 0 && string.IsNullOrEmpty(page.Subscribers))
                        page.Subscribers = Json.Str(subBtnRuns[0], "text");
                    var thumbs = Json.Arr(Json.Obj(Json.Obj(Json.Obj(hObj, "thumbnail"), "musicThumbnailRenderer"), "thumbnail"), "thumbnails")
                              ?? Json.Arr(Json.Obj(Json.Obj(Json.Obj(hObj, "foregroundThumbnail"), "musicThumbnailRenderer"), "thumbnail"), "thumbnails");
                    if (thumbs != null && thumbs.Count > 0) page.Avatar = Json.Str(thumbs[thumbs.Count - 1], "url");
                }
            }

            object contents = Json.Obj(root, "contents");

            object singleCol = Json.Obj(contents, "singleColumnBrowseResultsRenderer");
            if (singleCol != null)
            {
                var tabsIndices = Json.Arr(singleCol, "tabs");
                if (tabsIndices != null && tabsIndices.Count > 0)
                {
                    object tab = Json.Obj(tabsIndices[0], "tabRenderer");
                    object secList = Json.Obj(Json.Obj(tab, "content"), "sectionListRenderer");
                    if (secList != null)
                    {
                        var secConts = Json.Arr(secList, "continuations");
                        if (secConts != null && secConts.Count > 0 && string.IsNullOrEmpty(page.Continuation))
                        {
                            object ncd = Json.Obj(secConts[0], "nextContinuationData");
                            if (ncd != null) page.Continuation = Json.Str(ncd, "continuation");
                        }
                        // Extract chips dynamically
                        object chipCloud = Json.Obj(Json.Obj(secList, "header"), "chipCloudRenderer");
                        var rawChips = Json.Arr(chipCloud, "chips");
                        if (rawChips != null)
                        {
                            foreach (object c in rawChips)
                            {
                                object cr = Json.Obj(c, "chipCloudChipRenderer");
                                if (cr != null)
                                {
                                    var textRuns = Json.Arr(Json.Obj(cr, "text"), "runs");
                                    string chipName = (textRuns != null && textRuns.Count > 0) ? Json.Str(textRuns[0], "text") : "";
                                    string chipParams = Json.Str(Json.Obj(Json.Obj(cr, "navigationEndpoint"), "browseEndpoint"), "params");
                                    if (!string.IsNullOrEmpty(chipName) && !string.IsNullOrEmpty(chipParams))
                                    {
                                        page.Chips.Add((chipName, chipParams));
                                    }
                                }
                            }
                        }
                        listsToCheck.Add(secList);
                    }
                }
            }
            object twoCol = Json.Obj(contents, "twoColumnBrowseResultsRenderer");
            if (twoCol != null)
            {
                var tabsIndices = Json.Arr(twoCol, "tabs");
                if (tabsIndices != null && tabsIndices.Count > 0)
                {
                    object tab = Json.Obj(tabsIndices[0], "tabRenderer");
                    object secList = Json.Obj(Json.Obj(tab, "content"), "sectionListRenderer");
                    if (secList != null)
                    {
                        var secContents = Json.Arr(secList, "contents");
                        if (secContents != null && secContents.Count > 0)
                        {
                            object headerObj = Json.Obj(secContents[0], "musicResponsiveHeaderRenderer");
                            if (headerObj != null)
                            {
                                var hTitleRuns = Json.Arr(Json.Obj(headerObj, "title"), "runs");
                                if (hTitleRuns != null && hTitleRuns.Count > 0)
                                {
                                    page.Title = Json.Str(hTitleRuns[0], "text");
                                }
                                var straplineRuns = Json.Arr(Json.Obj(headerObj, "straplineTextOne"), "runs");
                                if (straplineRuns != null && straplineRuns.Count > 0)
                                {
                                    page.Subscribers = Json.Str(straplineRuns[0], "text");
                                }
                                var subRuns = Json.Arr(Json.Obj(headerObj, "subtitle"), "runs");
                                if (subRuns != null && subRuns.Count > 0 && string.IsNullOrEmpty(page.Subscribers))
                                {
                                    page.Subscribers = Json.Str(subRuns[0], "text");
                                }
                                var thumbs = Json.Arr(Json.Obj(Json.Obj(Json.Obj(headerObj, "thumbnail"), "musicThumbnailRenderer"), "thumbnail"), "thumbnails");
                                if (thumbs != null && thumbs.Count > 0)
                                {
                                    page.Avatar = Json.Str(thumbs[thumbs.Count - 1], "url");
                                }
                            }
                        }
                        listsToCheck.Add(secList);
                    }
                }
                var secondary = Json.Obj(twoCol, "secondaryContents");
                var secList2 = Json.Obj(secondary, "sectionListRenderer");
                if (secList2 != null) listsToCheck.Add(secList2);
            }
            if (listsToCheck.Count == 0)
            {
                object md = Json.Obj(contents, "musicBrowseRenderer") ?? Json.Obj(contents, "musicAndPodcastHomeListRenderer");
                if (md != null) listsToCheck.Add(md);
            }

            foreach (object sectionListObj in listsToCheck)
            {
                var sections = Json.Arr(sectionListObj, "contents");
                if (sections == null) continue;
                foreach (object sec in sections)
                {
                    object carousel = Json.Obj(sec, "musicCarouselShelfRenderer") ?? Json.Obj(sec, "gridRenderer") ?? Json.Obj(sec, "musicCardShelfRenderer");
                    if (carousel != null)
                    {
                        string title = "";
                        object header = Json.Obj(carousel, "header");
                        object basicHeader = Json.Obj(header, "musicCarouselShelfBasicHeaderRenderer");
                        var titleRuns = Json.Arr(Json.Obj(basicHeader, "title"), "runs");
                        if (titleRuns != null && titleRuns.Count > 0) title = Json.Str(titleRuns[0], "text");
                        if (string.IsNullOrEmpty(title)) title = Json.Str(Json.Obj(basicHeader, "title"), "simpleText");
                        if (string.IsNullOrEmpty(title))
                        {
                            var strap = Json.Arr(Json.Obj(basicHeader, "strapline"), "runs");
                            if (strap != null && strap.Count > 0) title = Json.Str(strap[0], "text");
                        }
                        if (string.IsNullOrEmpty(title)) title = "Featured Music";

                        var shelf = new Shelf { Title = title };
                        var arr = Json.Arr(carousel, "contents");
                        if (arr != null)
                        {
                            foreach (object o in arr)
                            {
                                var item = ParseMusicItem(o);
                                if (item != null) shelf.Items.Add(item);
                            }
                        }
                        if (shelf.Items.Count > 0) page.Shelves.Add(shelf);
                        continue;
                    }

                    object shelfRenderer = Json.Obj(sec, "musicShelfRenderer");
                    if (shelfRenderer != null)
                    {
                        var titleRuns = Json.Arr(Json.Obj(shelfRenderer, "title"), "runs");
                        string title = (titleRuns != null && titleRuns.Count > 0) ? Json.Str(titleRuns[0], "text") : Json.Str(Json.Obj(shelfRenderer, "title"), "simpleText");
                        var shelf = new Shelf { Title = string.IsNullOrEmpty(title) ? "Music" : title };
                        var arr = Json.Arr(shelfRenderer, "contents");
                        if (arr != null) foreach (object o in arr) { var item = ParseMusicItem(o); if (item != null) shelf.Items.Add(item); }
                        if (shelf.Items.Count > 0) page.Shelves.Add(shelf);
                        continue;
                    }

                    object playlistShelf = Json.Obj(sec, "musicPlaylistShelfRenderer");
                    if (playlistShelf != null)
                    {
                        Tizen.Log.Info("YesMusic", "ParseMusicBrowse: found musicPlaylistShelfRenderer");
                        var arr = Json.Arr(playlistShelf, "contents");
                        if (arr != null)
                        {
                            Tizen.Log.Info("YesMusic", $"ParseMusicBrowse: musicPlaylistShelfRenderer has {arr.Count} items");
                            foreach (object o in arr)
                            {
                                var item = ParseMusicItem(o);
                                if (item != null) page.Items.Add(item);
                            }
                        }
                        var conts = Json.Arr(playlistShelf, "continuations");
                        if (conts != null && conts.Count > 0)
                        {
                            object ncd = Json.Obj(conts[0], "nextContinuationData");
                            if (ncd != null) page.Continuation = Json.Str(ncd, "continuation");
                        }
                        continue;
                    }

                    object itemSection = Json.Obj(sec, "itemSectionRenderer");
                    if (itemSection != null)
                    {
                        var itemsArr = Json.Arr(itemSection, "contents");
                        if (itemsArr != null)
                        {
                            foreach (object subSec in itemsArr)
                            {
                                object grid = Json.Obj(subSec, "gridRenderer");
                                if (grid != null)
                                {
                                    string gridTitle = "";
                                    object header = Json.Obj(grid, "header");
                                    object bHeader = Json.Obj(header, "gridHeaderRenderer");
                                    var titleRuns = Json.Arr(Json.Obj(bHeader, "title"), "runs");
                                    if (titleRuns != null && titleRuns.Count > 0) gridTitle = Json.Str(titleRuns[0], "text");
                                    if (string.IsNullOrEmpty(gridTitle)) gridTitle = "Playlists";

                                    var shelf = new Shelf { Title = gridTitle };
                                    var gridItems = Json.Arr(grid, "items");
                                    if (gridItems != null)
                                    {
                                        foreach (object gi in gridItems)
                                        {
                                            var item = ParseMusicItem(gi);
                                            if (item != null)
                                            {
                                                shelf.Items.Add(item);
                                                page.Items.Add(item);
                                            }
                                        }
                                    }
                                    if (shelf.Items.Count > 0) page.Shelves.Add(shelf);
                                    continue;
                                }

                                object msr = Json.Obj(subSec, "musicShelfRenderer") ?? Json.Obj(subSec, "musicPlaylistShelfRenderer");
                                if (msr != null)
                                {
                                    var titleRuns = Json.Arr(Json.Obj(msr, "title"), "runs");
                                    string msrTitle = (titleRuns != null && titleRuns.Count > 0) ? Json.Str(titleRuns[0], "text") : "Music";
                                    var shelf = new Shelf { Title = msrTitle };
                                    var contentsArr = Json.Arr(msr, "contents");
                                    if (contentsArr != null)
                                    {
                                        foreach (object co in contentsArr)
                                        {
                                            var item = ParseMusicItem(co);
                                            if (item != null)
                                            {
                                                shelf.Items.Add(item);
                                                page.Items.Add(item);
                                            }
                                        }
                                    }
                                    if (shelf.Items.Count > 0) page.Shelves.Add(shelf);
                                    continue;
                                }

                                var direct = ParseMusicItem(subSec);
                                if (direct != null) page.Items.Add(direct);
                            }
                        }
                        continue;
                    }

                    object directItem = Json.Obj(sec, "musicResponsiveListItemRenderer") ?? Json.Obj(sec, "musicTwoRowItemRenderer");
                    if (directItem != null)
                    {
                        var item = ParseMusicItem(sec);
                        if (item != null) page.Items.Add(item);
                        continue;
                    }

                    var nestedItems = CollectNestedItems(sec);
                    if (nestedItems != null && nestedItems.Count > 0)
                    {
                        page.Items.AddRange(nestedItems);
                    }
                }
            }
            return page;
        }

        private static List<object> GetAllRenderers(object obj)
        {
            var list = new List<object>();
            if (obj == null) return list;
            if (obj is System.Collections.IList arr)
            {
                foreach (object o in arr) list.AddRange(GetAllRenderers(o));
            }
            else if (obj is System.Collections.IDictionary dict)
            {
                foreach (System.Collections.DictionaryEntry e in dict)
                {
                    if (e.Value is System.Collections.IDictionary || e.Value is System.Collections.IList) list.AddRange(GetAllRenderers(e.Value));
                }
            }
            return list;
        }

        private static List<VideoItem> CollectNestedItems(object obj)
        {
            var list = new List<VideoItem>();
            if (obj == null) return list;
            if (obj is System.Collections.IList arr)
            {
                foreach (object o in arr)
                {
                    var item = ParseMusicItem(o);
                    if (item != null) list.Add(item);
                    else list.AddRange(CollectNestedItems(o));
                }
            }
            else if (obj is System.Collections.IDictionary dict)
            {
                foreach (System.Collections.DictionaryEntry e in dict)
                {
                    list.AddRange(CollectNestedItems(e.Value));
                }
            }
            return list;
        }

        private static string ExtractSearchContinuation(object container)
        {
            var conts = Json.Arr(container, "continuations");
            if (conts == null || conts.Count == 0) return "";
            object ncd = Json.Obj(conts[0], "nextContinuationData");
            return ncd != null ? Json.Str(ncd, "continuation") : "";
        }

        private static FeedPage ParseMusicSearch(object root)
        {
            var page = new FeedPage();
            if (root == null) return page;

            object contWrap = Json.Obj(root, "continuationContents");
            if (contWrap != null)
            {
                object shelfCont = Json.Obj(contWrap, "musicShelfContinuation");
                if (shelfCont != null)
                {
                    var itemsArr = Json.Arr(shelfCont, "contents");
                    if (itemsArr != null)
                    {
                        foreach (object o in itemsArr)
                        {
                            var item = ParseMusicItem(o);
                            if (item != null) page.Items.Add(item);
                        }
                    }
                    page.Continuation = ExtractSearchContinuation(shelfCont);
                    return page;
                }

                object secListCont = Json.Obj(contWrap, "sectionListContinuation");
                if (secListCont != null)
                {
                    ParseSearchSectionList(secListCont, page);
                    if (string.IsNullOrEmpty(page.Continuation))
                    {
                        page.Continuation = ExtractSearchContinuation(secListCont);
                    }
                    return page;
                }
            }

            object contents = Json.Obj(root, "contents");
            object tabbed = Json.Obj(contents, "tabbedSearchResultsRenderer");
            var tabs = Json.Arr(tabbed, "tabs");
            if (tabs == null || tabs.Count == 0) return page;

            object tab = Json.Obj(tabs[0], "tabRenderer");
            object tabContent = Json.Obj(tab, "content");
            object sectionList = Json.Obj(tabContent, "sectionListRenderer");
            if (sectionList == null) return page;

            object chipCloud = Json.Obj(Json.Obj(sectionList, "header"), "chipCloudRenderer");
            var rawChips = Json.Arr(chipCloud, "chips");
            if (rawChips != null)
            {
                foreach (object c in rawChips)
                {
                    object cr = Json.Obj(c, "chipCloudChipRenderer");
                    if (cr == null) continue;
                    var textRuns = Json.Arr(Json.Obj(cr, "text"), "runs");
                    string chipName = "";
                    if (textRuns != null && textRuns.Count > 0)
                    {
                        var sb = new StringBuilder();
                        foreach (object tr in textRuns) sb.Append(Json.Str(tr, "text"));
                        chipName = sb.ToString();
                    }
                    if (string.IsNullOrEmpty(chipName)) chipName = Json.Str(Json.Obj(cr, "text"), "simpleText");
                    string chipParams = Json.Str(Json.Obj(Json.Obj(cr, "navigationEndpoint"), "searchEndpoint"), "params");
                    if (!string.IsNullOrEmpty(chipName) && !string.IsNullOrEmpty(chipParams))
                    {
                        page.Chips.Add((chipName, chipParams));
                    }
                }
            }

            ParseSearchSectionList(sectionList, page);
            if (string.IsNullOrEmpty(page.Continuation))
            {
                page.Continuation = ExtractSearchContinuation(sectionList);
            }
            return page;
        }

        private static void ParseSearchSectionList(object sectionList, FeedPage page)
        {
            var sections = Json.Arr(sectionList, "contents");
            if (sections == null) return;

            foreach (object sec in sections)
            {
                // 1. Top result / artist card + featured tracks
                object cardShelf = Json.Obj(sec, "musicCardShelfRenderer");
                if (cardShelf != null)
                {
                    var hero = ParseMusicItem(cardShelf);
                    if (hero != null) page.Items.Add(hero);
                    var cardContents = Json.Arr(cardShelf, "contents");
                    if (cardContents != null)
                    {
                        foreach (object o in cardContents)
                        {
                            var item = ParseMusicItem(o);
                            if (item != null) page.Items.Add(item);
                        }
                    }
                }

                // 2. musicShelfRenderer (category tabs also store continuation right here)
                object shelf = Json.Obj(sec, "musicShelfRenderer");
                if (shelf != null)
                {
                    var secArr = Json.Arr(shelf, "contents");
                    if (secArr != null)
                    {
                        foreach (object o in secArr)
                        {
                            var item = ParseMusicItem(o);
                            if (item != null) page.Items.Add(item);
                        }
                    }
                    if (string.IsNullOrEmpty(page.Continuation))
                    {
                        page.Continuation = ExtractSearchContinuation(shelf);
                    }
                }

                // 3. itemSectionRenderer
                object itemSec = Json.Obj(sec, "itemSectionRenderer");
                if (itemSec != null)
                {
                    var itemsArr = Json.Arr(itemSec, "contents");
                    if (itemsArr != null)
                    {
                        foreach (object o in itemsArr)
                        {
                            var item = ParseMusicItem(o);
                            if (item != null)
                            {
                                page.Items.Add(item);
                            }
                            else
                            {
                                object innerShelf = Json.Obj(o, "musicShelfRenderer");
                                if (innerShelf != null)
                                {
                                    var innerArr = Json.Arr(innerShelf, "contents");
                                    if (innerArr != null)
                                    {
                                        foreach (object io in innerArr)
                                        {
                                            var iItem = ParseMusicItem(io);
                                            if (iItem != null) page.Items.Add(iItem);
                                        }
                                    }
                                    if (string.IsNullOrEmpty(page.Continuation))
                                    {
                                        page.Continuation = ExtractSearchContinuation(innerShelf);
                                    }
                                }
                            }
                        }
                    }
                }

                // 4. Direct item
                var direct = ParseMusicItem(sec);
                if (direct != null) page.Items.Add(direct);
            }
        }

        private static VideoItem ParseMusicItem(object obj)
        {
            if (obj == null) return null;
            var lockupItem = ParseLockupOrPlaylist(obj);
            if (lockupItem != null) return lockupItem;

            object r = Json.Obj(obj, "musicResponsiveListItemRenderer") ?? Json.Obj(obj, "musicTwoRowItemRenderer") ?? Json.Obj(obj, "compactVideoRenderer") ?? Json.Obj(obj, "musicMultiRowListItemRenderer") ?? obj;

            string title = "";
            var titleRuns = Json.Arr(Json.Obj(r, "title"), "runs");
            if (titleRuns != null && titleRuns.Count > 0)
            {
                var sb = new StringBuilder();
                foreach (object tr in titleRuns) sb.Append(Json.Str(tr, "text"));
                title = sb.ToString();
            }
            if (string.IsNullOrEmpty(title)) title = Json.Str(Json.Obj(r, "title"), "simpleText");
            if (string.IsNullOrEmpty(title))
            {
                var flexCols = Json.Arr(r, "flexColumns");
                if (flexCols != null && flexCols.Count > 0)
                {
                    var colRuns = Json.Arr(Json.Obj(Json.Obj(flexCols[0], "musicResponsiveListItemFlexColumnRenderer"), "text"), "runs");
                    if (colRuns != null && colRuns.Count > 0)
                    {
                        var sb = new StringBuilder();
                        foreach (object cr in colRuns) sb.Append(Json.Str(cr, "text"));
                        title = sb.ToString();
                    }
                }
            }
            if (string.IsNullOrEmpty(title)) return null;

            string artist = "";
            var subRuns = Json.Arr(Json.Obj(r, "subtitle"), "runs");
            if (subRuns != null && subRuns.Count > 0)
            {
                var sb = new StringBuilder();
                foreach (object s in subRuns) sb.Append(Json.Str(s, "text"));
                artist = sb.ToString();
            }
            if (string.IsNullOrEmpty(artist))
            {
                var flexCols = Json.Arr(r, "flexColumns");
                if (flexCols != null && flexCols.Count > 1)
                {
                    var colRuns = Json.Arr(Json.Obj(Json.Obj(flexCols[1], "musicResponsiveListItemFlexColumnRenderer"), "text"), "runs");
                    if (colRuns != null && colRuns.Count > 0)
                    {
                        var sb = new StringBuilder();
                        foreach (object s in colRuns) sb.Append(Json.Str(s, "text"));
                        artist = sb.ToString();
                    }
                }
            }

            string duration = "";
            var flexColsList = Json.Arr(r, "flexColumns");
            if (flexColsList != null && flexColsList.Count > 2)
            {
                var durRuns = Json.Arr(Json.Obj(Json.Obj(flexColsList[2], "musicResponsiveListItemFlexColumnRenderer"), "text"), "runs");
                if (durRuns != null && durRuns.Count > 0) duration = Json.Str(durRuns[0], "text");
            }

            object nav = Json.Obj(r, "navigationEndpoint") ?? Json.Obj(r, "onTap");
            if (nav == null && titleRuns != null && titleRuns.Count > 0)
            {
                nav = Json.Obj(titleRuns[0], "navigationEndpoint");
            }
            string vid = Json.Str(Json.Obj(nav, "watchEndpoint"), "videoId");
            string plId = Json.Str(Json.Obj(nav, "watchPlaylistEndpoint"), "playlistId");
            if (string.IsNullOrEmpty(plId)) plId = Json.Str(Json.Obj(nav, "watchEndpoint"), "playlistId");
            if (string.IsNullOrEmpty(plId)) plId = Json.Str(Json.Obj(nav, "browseEndpoint"), "browseId");

            object overlay = Json.Obj(Json.Obj(Json.Obj(r, "thumbnailOverlay"), "musicItemThumbnailOverlayRenderer"), "content");
            object playNav = Json.Obj(Json.Obj(overlay, "musicPlayButtonRenderer"), "playNavigationEndpoint");
            if (string.IsNullOrEmpty(vid)) vid = Json.Str(Json.Obj(playNav, "watchEndpoint"), "videoId");
            if (string.IsNullOrEmpty(plId)) plId = Json.Str(Json.Obj(playNav, "watchPlaylistEndpoint"), "playlistId");
            if (string.IsNullOrEmpty(plId)) plId = Json.Str(Json.Obj(playNav, "watchEndpoint"), "playlistId");
            if (string.IsNullOrEmpty(plId)) plId = Json.Str(Json.Obj(nav, "browseEndpoint"), "browseId");

            if (string.IsNullOrEmpty(vid))
            {
                if (flexColsList != null && flexColsList.Count > 0)
                {
                    var colRuns = Json.Arr(Json.Obj(Json.Obj(flexColsList[0], "musicResponsiveListItemFlexColumnRenderer"), "text"), "runs");
                    if (colRuns != null && colRuns.Count > 0)
                    {
                        object runNav = Json.Obj(colRuns[0], "navigationEndpoint");
                        vid = Json.Str(Json.Obj(runNav, "watchEndpoint"), "videoId");
                        if (string.IsNullOrEmpty(plId)) plId = Json.Str(Json.Obj(runNav, "watchPlaylistEndpoint"), "playlistId");
                        if (string.IsNullOrEmpty(plId)) plId = Json.Str(Json.Obj(runNav, "watchEndpoint"), "playlistId");
                        if (string.IsNullOrEmpty(plId)) plId = Json.Str(Json.Obj(runNav, "browseEndpoint"), "browseId");
                    }
                }
            }
            if (string.IsNullOrEmpty(vid))
            {
                object plData = Json.Obj(r, "playlistItemData");
                if (plData != null) vid = Json.Str(plData, "videoId");
            }
            if (string.IsNullOrEmpty(vid))
            {
                object altOverlay = Json.Obj(Json.Obj(Json.Obj(r, "overlay"), "musicItemThumbnailOverlayRenderer"), "content");
                object altPlayNav = Json.Obj(Json.Obj(altOverlay, "musicPlayButtonRenderer"), "playNavigationEndpoint");
                vid = Json.Str(Json.Obj(altPlayNav, "watchEndpoint"), "videoId");
                if (string.IsNullOrEmpty(plId)) plId = Json.Str(Json.Obj(altPlayNav, "watchPlaylistEndpoint"), "playlistId");
                if (string.IsNullOrEmpty(plId)) plId = Json.Str(Json.Obj(altPlayNav, "watchEndpoint"), "playlistId");
            }

            if (string.IsNullOrEmpty(vid) && string.IsNullOrEmpty(plId)) return null;

            string browsePageType = Json.Str(Json.Obj(Json.Obj(Json.Obj(nav, "browseEndpoint"), "browseEndpointContextSupportedConfigs"), "browseEndpointContextMusicConfig"), "pageType");
            string videoType = Json.Str(Json.Obj(Json.Obj(Json.Obj(nav, "watchEndpoint"), "watchEndpointMusicSupportedConfigs"), "watchEndpointMusicConfig"), "musicVideoType");
            if (string.IsNullOrEmpty(videoType))
            {
                videoType = Json.Str(Json.Obj(Json.Obj(Json.Obj(playNav, "watchEndpoint"), "watchEndpointMusicSupportedConfigs"), "watchEndpointMusicConfig"), "musicVideoType");
            }

            string thumb = "";
            object thumbRenderer = Json.Obj(r, "thumbnailRenderer") ?? Json.Obj(r, "thumbnail");
            object mThumb = Json.Obj(thumbRenderer, "musicThumbnailRenderer") ?? thumbRenderer;
            var thumbs = Json.Arr(Json.Obj(mThumb, "thumbnail"), "thumbnails") ?? Json.Arr(mThumb, "thumbnails");
            if (thumbs != null && thumbs.Count > 0) thumb = Json.Str(thumbs[thumbs.Count - 1], "url");
            thumb = UpgradeThumb(thumb, vid);

            bool hasChannelPrefix = artist.StartsWith("Artist \u2022", StringComparison.OrdinalIgnoreCase) ||
                                    artist.StartsWith("Artist •", StringComparison.OrdinalIgnoreCase) ||
                                    artist.StartsWith("Profile \u2022", StringComparison.OrdinalIgnoreCase) ||
                                    artist.StartsWith("Profile •", StringComparison.OrdinalIgnoreCase) ||
                                    string.Equals(artist, "Artist", StringComparison.OrdinalIgnoreCase) ||
                                    string.Equals(artist, "Profile", StringComparison.OrdinalIgnoreCase);

            bool hasEpisodePrefix = artist.StartsWith("Episode \u2022", StringComparison.OrdinalIgnoreCase) ||
                                    artist.StartsWith("Episode •", StringComparison.OrdinalIgnoreCase) ||
                                    string.Equals(artist, "Episode", StringComparison.OrdinalIgnoreCase);

            bool hasPodcastPrefix = artist.StartsWith("Podcast \u2022", StringComparison.OrdinalIgnoreCase) ||
                                    artist.StartsWith("Podcast •", StringComparison.OrdinalIgnoreCase) ||
                                    string.Equals(artist, "Podcast", StringComparison.OrdinalIgnoreCase);

            bool hasPlaylistPrefix = artist.StartsWith("Playlist \u2022", StringComparison.OrdinalIgnoreCase) ||
                                     artist.StartsWith("Playlist •", StringComparison.OrdinalIgnoreCase);

            bool hasAlbumPrefix = artist.StartsWith("Album \u2022", StringComparison.OrdinalIgnoreCase) ||
                                  artist.StartsWith("Album •", StringComparison.OrdinalIgnoreCase);

            bool isTrackItem = !string.IsNullOrEmpty(vid) && Json.Obj(r, "playlistItemData") != null;
            bool hasBrowse = Json.Obj(nav, "browseEndpoint") != null;

            bool isChannel = !isTrackItem && (browsePageType == "MUSIC_PAGE_TYPE_ARTIST" ||
                                              browsePageType == "MUSIC_PAGE_TYPE_USER_CHANNEL" ||
                                              ((hasBrowse || string.IsNullOrEmpty(vid)) && !string.IsNullOrEmpty(plId) && plId.StartsWith("UC")) ||
                                              hasChannelPrefix);

            bool isEpisode = !isTrackItem && !isChannel && (browsePageType == "MUSIC_PAGE_TYPE_NON_MUSIC_AUDIO_TRACK_PAGE" ||
                                                            videoType == "MUSIC_VIDEO_TYPE_PODCAST_EPISODE" ||
                                                            Json.Obj(obj, "musicMultiRowListItemRenderer") != null ||
                                                            (!string.IsNullOrEmpty(plId) && plId.StartsWith("MPED")) ||
                                                            hasEpisodePrefix);

            bool isPodcast = !isTrackItem && !isChannel && !isEpisode && (browsePageType == "MUSIC_PAGE_TYPE_PODCAST_SHOW_DETAIL_PAGE" ||
                                                                          (!string.IsNullOrEmpty(plId) && plId.StartsWith("MPSP")) ||
                                                                          hasPodcastPrefix);

            bool isAlbum = !isTrackItem && !isChannel && !isEpisode && !isPodcast &&
                           (browsePageType == "MUSIC_PAGE_TYPE_ALBUM" ||
                            hasAlbumPrefix ||
                            ((hasBrowse || string.IsNullOrEmpty(vid)) && !string.IsNullOrEmpty(plId) && (plId.StartsWith("MPREb_") || plId.StartsWith("OLAK"))));

            bool isPlaylist = !isTrackItem && !isChannel && !isEpisode && !isPodcast && !isAlbum &&
                              (browsePageType == "MUSIC_PAGE_TYPE_PLAYLIST" ||
                               string.IsNullOrEmpty(vid) ||
                               hasPlaylistPrefix ||
                               (hasBrowse && !string.IsNullOrEmpty(plId) && (plId.StartsWith("PL") || plId.StartsWith("VL") || plId.StartsWith("RDCLAK") || plId.StartsWith("FE"))));

            string kind = isChannel ? "channel"
                        : isEpisode ? "episode"
                        : isPodcast ? "podcast"
                        : isAlbum ? "album"
                        : isPlaylist ? "playlist"
                        : "video";

            string resolvedId = (kind == "video") ? (!string.IsNullOrEmpty(vid) ? vid : plId)
                                                  : (!string.IsNullOrEmpty(plId) ? plId : vid);

            var item = new VideoItem
            {
                Id = resolvedId,
                Title = title,
                Channel = artist,
                Duration = duration,
                Thumbnail = thumb,
                Kind = kind,
                PlaylistId = !isChannel && !string.IsNullOrEmpty(plId) ? plId : null,
            };
            return item;
        }

        public static Task<FeedPage> Search(string query, string continuation = "")
        {
            return Task.Run(async () =>
            {
                var page = await SearchMusicAsync(query, null, continuation);
                if (page != null && page.Items.Count > 0) return page;
                return new FeedPage { Items = new List<VideoItem>() };
            });
        }

        public static Task<FeedPage> Playlist(string videoId, string playlistId)
        {
            return Task.Run(async () =>
            {
                if (!string.IsNullOrEmpty(playlistId))
                {
                    string bid = playlistId.StartsWith("VL") || playlistId.StartsWith("MPREb_") || playlistId == "LM" ? playlistId.StartsWith("VL") || playlistId.StartsWith("MPREb_") ? playlistId : "VL" + playlistId : "VL" + playlistId;
                    var page = await BrowseMusicAsync(bid);
                    if (page != null && page.Items.Count > 0) return page;
                    if (page != null && page.Shelves.Count > 0)
                    {
                        var page2 = new FeedPage();
                        foreach (var sh in page.Shelves) page2.Items.AddRange(sh.Items);
                        if (page2.Items.Count > 0) return page2;
                    }
                }
                return new FeedPage { Items = new List<VideoItem>() };
            });
        }

        public static Task<FeedPage> PlaylistPage(string playlistId, string continuation = "")
        {
            return Task.Run(async () =>
            {
                if (string.IsNullOrEmpty(playlistId) && string.IsNullOrEmpty(continuation)) return new FeedPage();

                if (!string.IsNullOrEmpty(continuation))
                {
                    var contPage = await BrowseMusicAsync(null, null, continuation);
                    if (contPage != null && contPage.Items.Count > 0)
                    {
                        foreach (var it in contPage.Items)
                        {
                            it.Kind = "video";
                            it.PlaylistId = playlistId;
                        }
                        return contPage;
                    }
                }

                string bid;
                if (playlistId == "LM")
                {
                    bid = "VLLM";
                }
                else if (playlistId.StartsWith("VL") || playlistId.StartsWith("MPREb_") || playlistId.StartsWith("FE"))
                {
                    bid = playlistId;
                }
                else
                {
                    bid = "VL" + playlistId;
                }

                Tizen.Log.Info("YesMusic", $"PlaylistPage: playlistId={playlistId}, bid={bid}");

                var page = await BrowseMusicAsync(bid);
                if ((page == null || (page.Items.Count == 0 && page.Shelves.Count == 0)) && bid.StartsWith("VL"))
                {
                    page = await BrowseMusicAsync(bid.Substring(2));
                }
                if (page != null && (page.Items.Count > 0 || page.Shelves.Count > 0))
                {
                    var result = new FeedPage
                    {
                        Title = page.Title,
                        Avatar = page.Avatar,
                        Subscribers = page.Subscribers,
                        Continuation = page.Continuation
                    };

                    if (page.Items.Count > 0)
                    {
                        foreach (var it in page.Items)
                        {
                            it.Kind = "video";
                            it.PlaylistId = playlistId;
                            result.Items.Add(it);
                        }
                    }
                    else
                    {
                        foreach (var sh in page.Shelves)
                        {
                            foreach (var it in sh.Items)
                            {
                                it.Kind = "video";
                                it.PlaylistId = playlistId;
                                result.Items.Add(it);
                            }
                        }
                    }

                    if (result.Items.Count > 0)
                    {
                        Tizen.Log.Info("YesMusic", $"PlaylistPage: returning {result.Items.Count} tracks for {bid}");
                        return result;
                    }
                }

                // If browse returned nothing and playlistId is a mix/radio (starts with RD), fetch queue
                if (playlistId.StartsWith("RD") || playlistId.Contains("RD"))
                {
                    try
                    {
                        var (queue, _) = await NextMusicAsync("", playlistId);
                        if (queue != null && queue.Count > 0)
                        {
                            var mixPage = new FeedPage
                            {
                                Title = "Mix",
                                Items = queue
                            };
                            foreach (var it in queue) { it.Kind = "video"; it.PlaylistId = playlistId; }
                            return mixPage;
                        }
                    }
                    catch { }
                }

                // If browse returned nothing and user is signed in or it's a TV playlist, try native core:
                try
                {
                    string rawId = playlistId.StartsWith("VL") ? playlistId.Substring(2) : playlistId;
                    if (rawId == "LM")
                    {
                        object vllmObj = Call(NativeCore.YtBrowse("VLLM", continuation ?? ""));
                        var vllmPage = ToPage(vllmObj);
                        if (vllmPage != null && (vllmPage.Items.Count > 0 || vllmPage.Shelves.Count > 0))
                        {
                            if (vllmPage.Items.Count == 0 && vllmPage.Shelves.Count > 0)
                            {
                                foreach (var sh in vllmPage.Shelves) vllmPage.Items.AddRange(sh.Items);
                            }
                            foreach (var it in vllmPage.Items) { it.Kind = "video"; it.PlaylistId = playlistId; }
                            return vllmPage;
                        }
                    }

                    object nativeObj = Call(NativeCore.YtPlaylistPage(rawId, continuation ?? ""));
                    var nativePage = ToPage(nativeObj);
                    if (nativePage != null && (nativePage.Items.Count > 0 || nativePage.Shelves.Count > 0))
                    {
                        if (nativePage.Items.Count == 0 && nativePage.Shelves.Count > 0)
                        {
                            foreach (var sh in nativePage.Shelves) nativePage.Items.AddRange(sh.Items);
                        }
                        foreach (var it in nativePage.Items) { it.Kind = "video"; it.PlaylistId = playlistId; }
                        return nativePage;
                    }

                    if (rawId == "LM")
                    {
                        object llObj = Call(NativeCore.YtPlaylistPage("LL", continuation ?? ""));
                        var llPage = ToPage(llObj);
                        if (llPage != null && (llPage.Items.Count > 0 || llPage.Shelves.Count > 0))
                        {
                            if (llPage.Items.Count == 0 && llPage.Shelves.Count > 0)
                            {
                                foreach (var sh in llPage.Shelves) llPage.Items.AddRange(sh.Items);
                            }
                            foreach (var it in llPage.Items) { it.Kind = "video"; it.PlaylistId = playlistId; }
                            return llPage;
                        }
                    }
                }
                catch (Exception ex)
                {
                    Tizen.Log.Error("YesMusic", "PlaylistPage native fallback: " + ex.Message);
                }

                try
                {
                    object nativeBrowse = Call(NativeCore.YtBrowse(bid, continuation ?? ""));
                    var nbPage = ToPage(nativeBrowse);
                    if (nbPage != null && (nbPage.Items.Count > 0 || nbPage.Shelves.Count > 0))
                    {
                        if (nbPage.Items.Count == 0 && nbPage.Shelves.Count > 0)
                        {
                            foreach (var sh in nbPage.Shelves) nbPage.Items.AddRange(sh.Items);
                        }
                        foreach (var it in nbPage.Items) { it.Kind = "video"; it.PlaylistId = playlistId; }
                        return nbPage;
                    }

                    if (bid == "VLLM")
                    {
                        object llBrowse = Call(NativeCore.YtBrowse("VLLL", continuation ?? ""));
                        var llbPage = ToPage(llBrowse);
                        if (llbPage != null && (llbPage.Items.Count > 0 || llbPage.Shelves.Count > 0))
                        {
                            if (llbPage.Items.Count == 0 && llbPage.Shelves.Count > 0)
                            {
                                foreach (var sh in llbPage.Shelves) llbPage.Items.AddRange(sh.Items);
                            }
                            foreach (var it in llbPage.Items) { it.Kind = "video"; it.PlaylistId = playlistId; }
                            return llbPage;
                        }
                    }
                }
                catch (Exception ex)
                {
                    Tizen.Log.Error("YesMusic", "PlaylistPage native browse fallback: " + ex.Message);
                }

                Tizen.Log.Error("YesMusic", $"PlaylistPage: no items found for {bid}");
                return new FeedPage { Items = new List<VideoItem>() };
            });
        }

        public static Task<FeedPage> Channel(string channelId, string continuation = "")
        {
            return Task.Run(async () =>
            {
                var page = await BrowseMusicAsync(channelId);
                if (page != null && (page.Items.Count > 0 || page.Shelves.Count > 0))
                {
                    if (page.Items.Count == 0 && page.Shelves.Count > 0)
                    {
                        foreach (var sh in page.Shelves) page.Items.AddRange(sh.Items);
                    }
                    return page;
                }
                return new FeedPage { Items = new List<VideoItem>() };
            });
        }

        public static Task<FeedPage> Related(string videoId)
        {
            return Task.Run(async () =>
            {
                var page = await BrowseMusicAsync("RD" + videoId);
                if (page != null && (page.Items.Count > 0 || page.Shelves.Count > 0))
                {
                    if (page.Items.Count == 0 && page.Shelves.Count > 0)
                    {
                        foreach (var sh in page.Shelves) page.Items.AddRange(sh.Items);
                    }
                    return page;
                }
                return new FeedPage { Items = new List<VideoItem>() };
            });
        }

        public static Task<FeedPage> Browse(string browseId, string continuation = "")
        {
            return Task.Run(async () =>
            {
                string target = browseId;
                if (string.IsNullOrEmpty(target) || target == "FEwhat_to_watch") target = "FEmusic_home";
                var page = await BrowseMusicAsync(string.IsNullOrEmpty(continuation) ? target : null, null, continuation);
                if (page != null && (page.Shelves.Count > 0 || page.Items.Count > 0)) return page;
                return new FeedPage { Shelves = new List<Shelf>() };
            });
        }

        public static async Task<List<VideoItem>> FetchChannelPlaylistsAsync(string channelId)
        {
            var list = new List<VideoItem>();
            try
            {
                var req = new Dictionary<string, object>
                {
                    ["context"] = new Dictionary<string, object>
                    {
                        ["client"] = new Dictionary<string, object>
                        {
                            ["clientName"] = "WEB",
                            ["clientVersion"] = "2.20241028.01.00",
                            ["hl"] = Language ?? "en",
                            ["gl"] = Region ?? "IN"
                        }
                    },
                    ["browseId"] = channelId,
                    ["params"] = "EglwbGF5bGlzdHPyBgoKCEIGCgIQaCIA"
                };
                string body = Json.Write(req);
                using (var content = new StringContent(body, Encoding.UTF8, "application/json"))
                {
                    var request = new HttpRequestMessage(HttpMethod.Post, "https://www.youtube.com/youtubei/v1/browse?prettyPrint=false");
                    request.Headers.Add("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64)");
                    request.Content = content;

                    var res = await HttpClient.SendAsync(request);
                    if (res.IsSuccessStatusCode)
                    {
                        string raw = await res.Content.ReadAsStringAsync();
                        object root = Json.Parse(raw);
                        object tabbed = Json.Obj(Json.Obj(root, "contents"), "twoColumnBrowseResultsRenderer");
                        var tabs = Json.Arr(tabbed, "tabs");
                        if (tabs != null)
                        {
                            foreach (object t in tabs)
                            {
                                object tab = Json.Obj(t, "tabRenderer");
                                string tabTitle = Json.Str(tab, "title");
                                bool isSel = false;
                                if (tab is Dictionary<string, object> td && td.TryGetValue("selected", out object selObj) && selObj is bool sb) isSel = sb;
                                if (tabTitle == "Playlists" || isSel)
                                {
                                    object sectionList = Json.Obj(Json.Obj(tab, "content"), "sectionListRenderer");
                                    var contents = Json.Arr(sectionList, "contents");
                                    if (contents != null)
                                    {
                                        foreach (object c in contents)
                                        {
                                            object itemSec = Json.Obj(c, "itemSectionRenderer");
                                            var isContents = Json.Arr(itemSec, "contents");
                                            if (isContents != null)
                                            {
                                                foreach (object isc in isContents)
                                                {
                                                    object grid = Json.Obj(isc, "gridRenderer");
                                                    var gItems = Json.Arr(grid, "items");
                                                    if (gItems != null)
                                                    {
                                                        foreach (object gi in gItems)
                                                        {
                                                            var plItem = ParseLockupOrPlaylist(gi);
                                                            if (plItem != null) list.Add(plItem);
                                                        }
                                                    }
                                                }
                                            }
                                        }
                                    }
                                }
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Tizen.Log.Error("YesMusic", "FetchChannelPlaylistsAsync: " + ex.Message);
            }
            return list;
        }

        private static VideoItem ParseLockupOrPlaylist(object obj)
        {
            if (obj == null) return null;
            object lockup = Json.Obj(obj, "lockupViewModel");
            if (lockup != null)
            {
                string cId = Json.Str(lockup, "contentId");
                string cType = Json.Str(lockup, "contentType");
                object metaObj = Json.Obj(Json.Obj(lockup, "metadata"), "lockupMetadataViewModel");
                string title = Json.Str(Json.Obj(metaObj, "title"), "content");
                string thumb = "";
                object cImage = Json.Obj(lockup, "contentImage");
                object primaryThumb = Json.Obj(Json.Obj(cImage, "collectionThumbnailViewModel"), "primaryThumbnail");
                object tvm = Json.Obj(primaryThumb, "thumbnailViewModel") ?? Json.Obj(cImage, "thumbnailViewModel") ?? primaryThumb;
                object img = Json.Obj(tvm, "image") ?? Json.Obj(Json.Obj(tvm, "thumbnailViewModel"), "image");
                var sources = Json.Arr(img, "sources");
                if (sources != null && sources.Count > 0) thumb = Json.Str(sources[sources.Count - 1], "url");
                if (string.IsNullOrEmpty(thumb) && !string.IsNullOrEmpty(cId)) thumb = "https://i.ytimg.com/vi/" + cId + "/hqdefault.jpg";

                string subtitle = "Playlist";
                var rows = Json.Arr(Json.Obj(Json.Obj(metaObj, "metadata"), "contentMetadataViewModel"), "metadataRows");
                if (rows != null && rows.Count > 0)
                {
                    var parts = Json.Arr(rows[0], "metadataParts");
                    if (parts != null && parts.Count > 0)
                    {
                        string txt = Json.Str(Json.Obj(parts[0], "text"), "content");
                        if (!string.IsNullOrEmpty(txt)) subtitle = txt;
                    }
                }

                if (!string.IsNullOrEmpty(cId))
                {
                    return new VideoItem
                    {
                        Id = cId,
                        PlaylistId = cId,
                        Kind = "playlist",
                        Title = title ?? "Playlist",
                        Channel = subtitle,
                        Thumbnail = thumb
                    };
                }
            }

            object gpl = Json.Obj(obj, "gridPlaylistRenderer") ?? Json.Obj(obj, "playlistRenderer");
            if (gpl != null)
            {
                string pId = Json.Str(gpl, "playlistId");
                string pTitle = "";
                var pRuns = Json.Arr(Json.Obj(gpl, "title"), "runs");
                if (pRuns != null && pRuns.Count > 0) pTitle = Json.Str(pRuns[0], "text");
                if (string.IsNullOrEmpty(pTitle)) pTitle = Json.Str(Json.Obj(gpl, "title"), "simpleText");
                string pThumb = "";
                var pThumbs = Json.Arr(Json.Obj(gpl, "thumbnail"), "thumbnails");
                if (pThumbs != null && pThumbs.Count > 0) pThumb = Json.Str(pThumbs[pThumbs.Count - 1], "url");
                string countText = Json.Str(Json.Obj(gpl, "videoCountShortText"), "simpleText");

                return new VideoItem
                {
                    Id = pId,
                    PlaylistId = pId,
                    Kind = "playlist",
                    Title = pTitle ?? "Playlist",
                    Channel = !string.IsNullOrEmpty(countText) ? countText : "Playlist",
                    Thumbnail = pThumb
                };
            }

            return null;
        }

        private static async Task<(List<VideoItem> Playlists, List<Shelf> ExtraShelves)> CollectSignedInPlaylistsAsync()
        {
            var userPlaylists = new List<VideoItem>();
            var extraShelves = new List<Shelf>();
            var seenPlIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            void AddPlaylist(VideoItem pl)
            {
                if (pl == null || string.IsNullOrEmpty(pl.Id)) return;
                string norm = pl.Id.StartsWith("VL", StringComparison.OrdinalIgnoreCase) ? pl.Id.Substring(2) : pl.Id;
                if (seenPlIds.Add(norm))
                {
                    userPlaylists.Add(pl);
                }
            }

            if (!SignedIn()) return (userPlaylists, extraShelves);

            // Query authenticated TV library & playlist shelves for whoever is currently signed in.
            foreach (string browseId in new[] { "FEplaylist_aggregation", "FElibrary" })
            {
                try
                {
                    var tvLib = await BrowseTvBrowseAsync(browseId);
                    if (tvLib != null)
                    {
                        foreach (var s in tvLib.Shelves)
                        {
                            foreach (var it in s.Items)
                            {
                                if (it.IsList) AddPlaylist(it);
                            }
                            if (s.Items.Count > 0 && browseId == "FElibrary")
                            {
                                extraShelves.Add(s);
                            }
                        }
                    }
                }
                catch { }
            }

            try
            {
                FeedPage nativeLib = await Task.Run(() => ToPage(Call(NativeCore.YtBrowse("FElibrary", ""))));
                if (nativeLib != null)
                {
                    foreach (var s in nativeLib.Shelves)
                    {
                        foreach (var it in s.Items)
                        {
                            if (it.IsList) AddPlaylist(it);
                        }
                    }
                    foreach (var it in nativeLib.Items)
                    {
                        if (it.IsList) AddPlaylist(it);
                    }
                }
            }
            catch (Exception ex)
            {
                Tizen.Log.Error("YesMusic", "CollectSignedInPlaylists nativeLib: " + ex.Message);
            }

            // Include "Liked Music" card for the signed-in account if not already returned above.
            if (!seenPlIds.Contains("LM") && !seenPlIds.Contains("LL"))
            {
                AddPlaylist(new VideoItem
                {
                    Id = "LM",
                    PlaylistId = "LM",
                    Kind = "playlist",
                    Title = "Liked Music",
                    Channel = "Auto playlist",
                    Thumbnail = "https://www.gstatic.com/youtube/media/ytm/images/pvl/liked-music-@576.png"
                });
            }

            return (userPlaylists, extraShelves);
        }

        public static async Task<FeedPage> BrowsePlaylistsAsync()
        {
            var page = new FeedPage { Title = "Playlists" };
            var seenTitles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            if (SignedIn())
            {
                try
                {
                    var tvHome = await BrowseHomeRichAsync();
                    if (tvHome != null)
                    {
                        foreach (var s in tvHome.Shelves)
                        {
                            string tLower = (s.Title ?? "").ToLowerInvariant();
                            if (tLower.Contains("mixed for you") || tLower.Contains("artist mixes") ||
                                tLower.Contains("mood and genre") || tLower.Contains("from your library") ||
                                tLower.Contains("new release") || tLower.Contains("recommended playlists"))
                            {
                                var listItems = s.Items.FindAll(x => x.IsList);
                                if (listItems.Count > 0 && seenTitles.Add(s.Title))
                                {
                                    page.Shelves.Add(new Shelf { Title = s.Title, Items = listItems });
                                }
                            }
                        }
                    }
                }
                catch { }

                try
                {
                    var (userPlaylists, _) = await CollectSignedInPlaylistsAsync();
                    if (userPlaylists.Count > 0 && seenTitles.Add("Your Playlists"))
                    {
                        page.Shelves.Add(new Shelf { Title = "Your Playlists", Items = userPlaylists });
                    }
                }
                catch { }
            }

            try
            {
                var moodsPage = await BrowseMusicAsync("FEmusic_home");
                if (moodsPage != null)
                {
                    foreach (var s in moodsPage.Shelves)
                    {
                        var playlistsOnly = s.Items.FindAll(x => x.IsList);
                        if (playlistsOnly.Count >= 2 && seenTitles.Add(s.Title))
                        {
                            page.Shelves.Add(new Shelf { Title = s.Title, Items = playlistsOnly });
                        }
                    }
                }
            }
            catch { }

            try
            {
                var featured = await SearchMusicAsync("featured music playlists");
                if (featured != null && featured.Items.Count > 0)
                {
                    var plOnly = featured.Items.FindAll(x => x.IsList);
                    if (plOnly.Count > 0 && seenTitles.Add("Community & Featured Playlists"))
                    {
                        page.Shelves.Add(new Shelf { Title = "Community & Featured Playlists", Items = plOnly });
                    }
                }
            }
            catch { }

            return page;
        }

        public static async Task<FeedPage> BrowseLibraryAsync()
        {
            var libPage = new FeedPage { Title = "Library" };
            var seenTitles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            // 1. Recently Played local history (specific to this TV device)
            try
            {
                var localItems = LocalStore.LoadHistory();
                if (localItems != null && localItems.Count > 0 && seenTitles.Add("Recently Played"))
                {
                    libPage.Shelves.Add(new Shelf { Title = "Recently Played", Items = localItems });
                }
            }
            catch (Exception ex)
            {
                Tizen.Log.Error("YesMusic", "BrowseLibraryAsync history: " + ex.Message);
            }

            if (!SignedIn())
            {
                return libPage;
            }

            // 2. Signed-in user's YouTube Watch History
            try
            {
                var cloudHist = await BrowseHistoryAsync();
                if (cloudHist != null)
                {
                    foreach (var s in cloudHist.Shelves)
                    {
                        if (!string.Equals(s.Title, "Recently Played", StringComparison.OrdinalIgnoreCase) &&
                            s.Items.Count > 0 && seenTitles.Add(s.Title))
                        {
                            libPage.Shelves.Add(s);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Tizen.Log.Error("YesMusic", "BrowseLibraryAsync cloud history: " + ex.Message);
            }

            // 3. Signed-in user's own Playlists & Library shelves (strictly scoped to active OAuth account)
            try
            {
                var (userPlaylists, extraShelves) = await CollectSignedInPlaylistsAsync();
                if (userPlaylists.Count > 0 && seenTitles.Add("Saved Playlists"))
                {
                    libPage.Shelves.Insert(0, new Shelf
                    {
                        Title = "Saved Playlists",
                        Items = userPlaylists
                    });
                }
                foreach (var s in extraShelves)
                {
                    if (s.Items.Count > 0 && seenTitles.Add(s.Title))
                    {
                        libPage.Shelves.Add(s);
                    }
                }
            }
            catch (Exception ex)
            {
                Tizen.Log.Error("YesMusic", "BrowseLibraryAsync signed-in playlists: " + ex.Message);
            }

            // 4. Signed-in user's Liked Songs ("LM" / "VLLM" / "LL")
            try
            {
                var lmPage = await PlaylistPage("LM");
                if (lmPage != null && lmPage.Items.Count > 0 && seenTitles.Add("Liked Songs"))
                {
                    libPage.Shelves.Add(new Shelf { Title = "Liked Songs", Items = lmPage.Items });
                }
            }
            catch (Exception ex)
            {
                Tizen.Log.Error("YesMusic", "BrowseLibraryAsync lmPage: " + ex.Message);
            }

            return libPage;
        }

        public static async Task<List<string>> SuggestMusicAsync(string query)
        {
            var list = new List<string>();
            if (string.IsNullOrWhiteSpace(query)) return list;
            try
            {
                var (visitor, version) = await EnsureVisitorDataAsync();
                var req = new Dictionary<string, object>
                {
                    ["context"] = new Dictionary<string, object>
                    {
                        ["client"] = new Dictionary<string, object>
                        {
                            ["clientName"] = "WEB_REMIX",
                            ["clientVersion"] = version,
                            ["hl"] = Language ?? "en",
                            ["gl"] = Region ?? "IN",
                            ["visitorData"] = visitor
                        }
                    },
                    ["input"] = query
                };
                string body = Json.Write(req);
                using (var content = new StringContent(body, Encoding.UTF8, "application/json"))
                {
                    var request = new HttpRequestMessage(HttpMethod.Post, "https://music.youtube.com/youtubei/v1/music/get_search_suggestions?prettyPrint=false");
                    request.Headers.Add("User-Agent", "Mozilla/5.0 (X11; Linux x86_64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/130.0 Safari/537.36");
                    request.Headers.Add("Origin", "https://music.youtube.com");
                    request.Headers.Add("Referer", "https://music.youtube.com/");
                    request.Headers.Add("X-YouTube-Client-Version", version);
                    if (!string.IsNullOrEmpty(visitor)) request.Headers.Add("X-Goog-Visitor-Id", visitor);
                    request.Content = content;

                    var res = await HttpClient.SendAsync(request);
                    if (res.IsSuccessStatusCode)
                    {
                        string raw = await res.Content.ReadAsStringAsync();
                        object root = Json.Parse(raw);
                        var contents = Json.Arr(root, "contents");
                        if (contents != null && contents.Count > 0)
                        {
                            var sugSec = Json.Obj(contents[0], "searchSuggestionsSectionRenderer");
                            var itemsArr = Json.Arr(sugSec, "contents");
                            if (itemsArr != null)
                            {
                                foreach (object o in itemsArr)
                                {
                                    object sug = Json.Obj(o, "searchSuggestionRenderer");
                                    var runs = Json.Arr(Json.Obj(sug, "suggestion"), "runs");
                                    if (runs != null && runs.Count > 0)
                                    {
                                        var sb = new StringBuilder();
                                        foreach (object r in runs) sb.Append(Json.Str(r, "text"));
                                        string text = sb.ToString();
                                        if (!string.IsNullOrEmpty(text) && !list.Contains(text)) list.Add(text);
                                    }
                                }
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Tizen.Log.Error("YesMusic", "SuggestMusicAsync: " + ex.Message);
            }
            return list;
        }

        private static void CollectTvPlaylistPanelItems(object node, List<VideoItem> outItems, HashSet<string> seenIds, string fallbackPlaylistId)
        {
            if (node == null) return;
            if (node is Dictionary<string, object> d)
            {
                if (d.TryGetValue("playlistPanelVideoRenderer", out object vr) && vr != null)
                {
                    string vId = Json.Str(vr, "videoId");
                    if (!string.IsNullOrEmpty(vId) && seenIds.Add(vId))
                    {
                        string vTitle = TvRunsText(Json.Obj(vr, "title"));
                        if (string.IsNullOrEmpty(vTitle)) vTitle = "Song";
                        string vArtist = TvRunsText(Json.Obj(vr, "shortBylineText"));
                        if (string.IsNullOrEmpty(vArtist)) vArtist = TvRunsText(Json.Obj(vr, "longBylineText"));
                        string vDur = TvRunsText(Json.Obj(vr, "lengthText"));
                        string vThumb = "";
                        var thumbs = Json.Arr(Json.Obj(vr, "thumbnail"), "thumbnails");
                        if (thumbs != null && thumbs.Count > 0) vThumb = Json.Str(thumbs[thumbs.Count - 1], "url");
                        var item = new VideoItem
                        {
                            Id = vId,
                            PlaylistId = fallbackPlaylistId ?? "",
                            Title = vTitle,
                            Channel = vArtist,
                            Duration = vDur,
                            Thumbnail = UpgradeThumb(vThumb, vId),
                            Kind = "video"
                        };
                        if (item.IsPlayableTrack) outItems.Add(item);
                    }
                    return;
                }
                foreach (var kv in d) CollectTvPlaylistPanelItems(kv.Value, outItems, seenIds, fallbackPlaylistId);
            }
            else if (node is System.Collections.IList arr)
            {
                foreach (object el in arr) CollectTvPlaylistPanelItems(el, outItems, seenIds, fallbackPlaylistId);
            }
        }

        public static async Task<(List<VideoItem> Queue, string LyricsBrowseId)> NextMusicAsync(string videoId, string playlistId = null)
        {
            var queue = new List<VideoItem>();
            string lyricsBrowseId = null;
            string cleanPlaylistId = (!string.IsNullOrEmpty(playlistId) && playlistId.StartsWith("VL")) ? playlistId.Substring(2) : playlistId;
            if (string.IsNullOrEmpty(videoId) && string.IsNullOrEmpty(cleanPlaylistId)) return (queue, null);

            try
            {
                var (visitor, version) = await EnsureVisitorDataAsync();
                var req = new Dictionary<string, object>
                {
                    ["context"] = new Dictionary<string, object>
                    {
                        ["client"] = new Dictionary<string, object>
                        {
                            ["clientName"] = "WEB_REMIX",
                            ["clientVersion"] = version,
                            ["hl"] = Language ?? "en",
                            ["gl"] = Region ?? "IN",
                            ["visitorData"] = visitor
                        }
                    }
                };
                if (!string.IsNullOrEmpty(videoId))
                {
                    req["videoId"] = videoId;
                }
                req["playlistId"] = !string.IsNullOrEmpty(cleanPlaylistId) ? cleanPlaylistId : ("RDAMVM" + videoId);

                string body = Json.Write(req);
                using (var content = new StringContent(body, Encoding.UTF8, "application/json"))
                {
                    var request = new HttpRequestMessage(HttpMethod.Post, "https://music.youtube.com/youtubei/v1/next?prettyPrint=false");
                    request.Headers.Add("User-Agent", "Mozilla/5.0 (X11; Linux x86_64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/130.0 Safari/537.36");
                    request.Headers.Add("Origin", "https://music.youtube.com");
                    request.Headers.Add("Referer", "https://music.youtube.com/");
                    request.Headers.Add("X-YouTube-Client-Version", version);
                    if (!string.IsNullOrEmpty(visitor)) request.Headers.Add("X-Goog-Visitor-Id", visitor);
                    request.Content = content;

                    var res = await HttpClient.SendAsync(request);
                    if (res.IsSuccessStatusCode)
                    {
                        string raw = await res.Content.ReadAsStringAsync();
                        object root = Json.Parse(raw);
                        object contents = Json.Obj(root, "contents");
                        object watchNext = Json.Obj(contents, "singleColumnMusicWatchNextResultsRenderer");
                        object tabbed = Json.Obj(Json.Obj(watchNext, "tabbedRenderer"), "watchNextTabbedResultsRenderer");
                        var tabs = Json.Arr(tabbed, "tabs");
                        if (tabs != null)
                        {
                            foreach (object t in tabs)
                            {
                                object tr = Json.Obj(t, "tabRenderer");
                                string tabTitle = Json.Str(tr, "title");
                                if (tabTitle == "Up next" || string.IsNullOrEmpty(tabTitle))
                                {
                                    object queueRenderer = Json.Obj(Json.Obj(tr, "content"), "musicQueueRenderer");
                                    object panelRenderer = Json.Obj(Json.Obj(queueRenderer, "content"), "playlistPanelRenderer");
                                    var panelContents = Json.Arr(panelRenderer, "contents");
                                    if (panelContents != null)
                                    {
                                        foreach (object pItem in panelContents)
                                        {
                                            object vr = Json.Obj(pItem, "playlistPanelVideoRenderer");
                                            if (vr == null) continue;
                                            if (Json.Obj(vr, "unplayableText") != null) continue;
                                            string vId = Json.Str(vr, "videoId");
                                            if (string.IsNullOrEmpty(vId)) continue;
                                            string vType = Json.Str(Json.Obj(Json.Obj(Json.Obj(Json.Obj(vr, "navigationEndpoint"), "watchEndpoint"), "watchEndpointMusicSupportedConfigs"), "watchEndpointMusicConfig"), "musicVideoType");
                                            if (vType == "MUSIC_VIDEO_TYPE_PODCAST_EPISODE") continue;
                                            var tRuns = Json.Arr(Json.Obj(vr, "title"), "runs");
                                            string vTitle = (tRuns != null && tRuns.Count > 0) ? Json.Str(tRuns[0], "text") : "Song";
                                            var aRuns = Json.Arr(Json.Obj(vr, "shortBylineText"), "runs");
                                            string vArtist = (aRuns != null && aRuns.Count > 0) ? Json.Str(aRuns[0], "text") : "Artist";
                                            var dRuns = Json.Arr(Json.Obj(vr, "lengthText"), "runs");
                                            string vDur = (dRuns != null && dRuns.Count > 0) ? Json.Str(dRuns[0], "text") : "";
                                            string vThumb = "";
                                            var thumbs = Json.Arr(Json.Obj(vr, "thumbnail"), "thumbnails");
                                            if (thumbs != null && thumbs.Count > 0) vThumb = Json.Str(thumbs[thumbs.Count - 1], "url");
                                            if (string.IsNullOrEmpty(vThumb)) vThumb = "https://i.ytimg.com/vi/" + vId + "/hqdefault.jpg";

                                            var qEntry = new VideoItem
                                            {
                                                Id = vId,
                                                Title = vTitle,
                                                Channel = vArtist,
                                                Duration = vDur,
                                                Thumbnail = vThumb,
                                                Kind = "video"
                                            };
                                            if (qEntry.IsPlayableTrack) queue.Add(qEntry);
                                        }
                                    }
                                }
                                else if (tabTitle == "Lyrics")
                                {
                                    object endpoint = Json.Obj(tr, "endpoint");
                                    lyricsBrowseId = Json.Str(Json.Obj(endpoint, "browseEndpoint"), "browseId");
                                }
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Tizen.Log.Error("YesMusic", "NextMusicAsync: " + ex.Message);
            }

            // Fallback for signed-in personal mixes (RDEM / RDGMEM / RDTMAK) via TVHTML5 /next
            if (queue.Count == 0 && !string.IsNullOrEmpty(cleanPlaylistId) && SignedIn())
            {
                try
                {
                    string tok = await GetAccessTokenAsync();
                    if (!string.IsNullOrEmpty(tok))
                    {
                        var tvReq = new Dictionary<string, object>
                        {
                            ["context"] = new Dictionary<string, object>
                            {
                                ["client"] = new Dictionary<string, object>
                                {
                                    ["clientName"] = "TVHTML5",
                                    ["clientVersion"] = "7.20260707.12.00",
                                    ["hl"] = Language ?? "en",
                                    ["gl"] = Region ?? "IN"
                                }
                            },
                            ["playlistId"] = cleanPlaylistId
                        };
                        if (!string.IsNullOrEmpty(videoId)) tvReq["videoId"] = videoId;

                        var tvMsg = new HttpRequestMessage(HttpMethod.Post, "https://www.youtube.com/youtubei/v1/next?prettyPrint=false");
                        tvMsg.Headers.TryAddWithoutValidation("User-Agent", "Mozilla/5.0 (SMART-TV; Linux; Tizen 6.5) AppleWebKit/537.36 (KHTML, like Gecko) SamsungBrowser/4.0 TV Safari/537.36");
                        tvMsg.Headers.TryAddWithoutValidation("Origin", "https://www.youtube.com");
                        tvMsg.Headers.TryAddWithoutValidation("Authorization", "Bearer " + tok);
                        tvMsg.Content = new StringContent(Json.Write(tvReq), Encoding.UTF8, "application/json");
                        var tvRes = await HttpClient.SendAsync(tvMsg);
                        if (tvRes.IsSuccessStatusCode)
                        {
                            string tvRaw = await tvRes.Content.ReadAsStringAsync();
                            CollectTvPlaylistPanelItems(Json.Parse(tvRaw), queue, new HashSet<string>(), cleanPlaylistId);
                        }
                    }
                }
                catch (Exception ex)
                {
                    Tizen.Log.Error("YesMusic", "NextMusicAsync TV fallback: " + ex.Message);
                }
            }
            return (queue, lyricsBrowseId);
        }

        public static async Task<string> GetLyricsAsync(string lyricsBrowseId)
        {
            if (string.IsNullOrEmpty(lyricsBrowseId)) return null;
            try
            {
                var (visitor, version) = await EnsureVisitorDataAsync();
                var req = new Dictionary<string, object>
                {
                    ["context"] = new Dictionary<string, object>
                    {
                        ["client"] = new Dictionary<string, object>
                        {
                            ["clientName"] = "WEB_REMIX",
                            ["clientVersion"] = version,
                            ["hl"] = Language ?? "en",
                            ["gl"] = Region ?? "IN",
                            ["visitorData"] = visitor
                        }
                    },
                    ["browseId"] = lyricsBrowseId
                };
                string body = Json.Write(req);
                using (var content = new StringContent(body, Encoding.UTF8, "application/json"))
                {
                    var request = new HttpRequestMessage(HttpMethod.Post, "https://music.youtube.com/youtubei/v1/browse?prettyPrint=false");
                    request.Headers.Add("User-Agent", "Mozilla/5.0 (X11; Linux x86_64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/130.0 Safari/537.36");
                    request.Headers.Add("Origin", "https://music.youtube.com");
                    request.Headers.Add("Referer", "https://music.youtube.com/");
                    request.Headers.Add("X-YouTube-Client-Version", version);
                    if (!string.IsNullOrEmpty(visitor)) request.Headers.Add("X-Goog-Visitor-Id", visitor);
                    request.Content = content;

                    var res = await HttpClient.SendAsync(request);
                    if (res.IsSuccessStatusCode)
                    {
                        string raw = await res.Content.ReadAsStringAsync();
                        object root = Json.Parse(raw);
                        object contents = Json.Obj(root, "contents");
                        object secList = Json.Obj(contents, "sectionListRenderer");
                        var secArr = Json.Arr(secList, "contents");
                        if (secArr != null && secArr.Count > 0)
                        {
                            object descShelf = Json.Obj(secArr[0], "musicDescriptionShelfRenderer");
                            var descRuns = Json.Arr(Json.Obj(descShelf, "description"), "runs");
                            if (descRuns != null && descRuns.Count > 0)
                            {
                                var sb = new StringBuilder();
                                foreach (object r in descRuns) sb.Append(Json.Str(r, "text"));
                                return sb.ToString();
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Tizen.Log.Error("YesMusic", "GetLyricsAsync: " + ex.Message);
            }
            return null;
        }

        public static Task<VideoDetails> Details(string videoId)
        {
            return Task.Run(() =>
            {
                try
                {
                    object root = Call(NativeCore.YtDetails(videoId));
                    if (root != null)
                    {
                        return new VideoDetails
                        {
                            ChannelId = Json.Str(root, "channelId"), Channel = Json.Str(root, "channel"),
                            ChannelAvatar = Json.Str(root, "channelAvatar"), Subscribers = Json.Str(root, "subscribers"),
                            Date = Json.Str(root, "date"), Likes = (long)Json.Num(root, "likes", -1),
                            Dislikes = (long)Json.Num(root, "dislikes", -1), LikeStatus = Json.Str(root, "likeStatus"),
                            Subscribed = (int)Json.Num(root, "subscribed", -1), Error = Json.Str(root, "error", null),
                        };
                    }
                }
                catch (Exception) { }
                return new VideoDetails { Channel = "Music Artist", Likes = 0, Dislikes = 0, LikeStatus = "INDIFFERENT" };
            });
        }

        public static Task<string> Rate(string videoId, string rating) =>
            Task.Run(() => { try { return Json.Str(Call(NativeCore.YtRate(videoId, rating)), "error", null); } catch { return null; } });

        public static Task<string> Subscribe(string channelId, bool subscribe) =>
            Task.Run(() => { try { return Json.Str(Call(NativeCore.YtSubscribe(channelId, subscribe)), "error", null); } catch { return null; } });

        private static FeedPage ToPage(object root)
        {
            var page = new FeedPage();
            page.Error = Json.Str(root, "error", null);
            page.Items = ToItems(root, "items");
            page.Highlights = ToItems(root, "highlights");
            page.Continuation = Json.Str(root, "continuation");
            page.Title = Json.Str(root, "title");
            page.Avatar = Json.Str(root, "avatar");
            page.Subscribers = Json.Str(root, "subscribers");

            foreach (object s in Json.Arr(root, "shelves") ?? new List<object>())
            {
                string title = Json.Str(s, "title");
                string lower = (title ?? "").ToLowerInvariant();

                // Filter out non-music shelves
                if (lower.Contains("news") || lower.Contains("gaming") || lower.Contains("sport") ||
                    lower.Contains("politics") || lower.Contains("live news"))
                {
                    continue;
                }

                var items = ToItems(s, "items");
                if (items.Count > 0)
                {
                    page.Shelves.Add(new Shelf { Title = title, Items = items, Continuation = Json.Str(s, "continuation") });
                }
            }
            return page;
        }

        public static List<VideoItem> ToItems(object root, string key)
        {
            var items = new List<VideoItem>();
            foreach (object o in Json.Arr(root, key) ?? new List<object>())
            {
                string id = Json.Str(o, "id");
                string thumb = UpgradeThumb(Json.Str(o, "thumbnail"), id);

                string title = Json.Str(o, "title");
                string channel = Json.Str(o, "channel");
                string kind = Json.Str(o, "kind", "video");

                items.Add(new VideoItem
                {
                    Id = id,
                    Title = title,
                    Channel = channel,
                    Duration = Json.Str(o, "duration"),
                    Views = Json.Str(o, "views"),
                    Published = Json.Str(o, "published"),
                    Thumbnail = thumb,
                    Live = Json.Bool(o, "live"),
                    WatchedPercent = (int)Json.Num(o, "watched"),
                    PlaylistId = Json.Str(o, "playlistId"),
                    Kind = kind,
                });
            }
            return items;
        }

        public static Task<List<string>> Suggest(string query)
        {
            return Task.Run(async () =>
            {
                var musicSug = await SuggestMusicAsync(query);
                if (musicSug != null && musicSug.Count > 0) return musicSug;
                try
                {
                    var list = new List<string>();
                    foreach (object o in Json.Arr(Call(NativeCore.YtSuggest(query)), "suggestions") ?? new List<object>())
                    {
                        if (o is string s) list.Add(s);
                    }
                    if (list.Count > 0) return list;
                }
                catch (Exception) { }
                return new List<string> { query + " songs", query + " remix", query + " live", query + " official audio", query + " album" };
            });
        }

        public static Task<List<SkipSegment>> SponsorSegments(string videoId)
        {
            return Task.Run(() =>
            {
                var list = new List<SkipSegment>();
                try
                {
                    foreach (object o in Json.Arr(Call(NativeCore.SbSegments(videoId)), "segments") ?? new List<object>())
                    {
                        list.Add(new SkipSegment
                        {
                            Category = Json.Str(o, "category"),
                            StartMs = (long)(Json.Num(o, "start") * 1000),
                            EndMs = (long)(Json.Num(o, "end") * 1000),
                        });
                    }
                }
                catch (Exception) { }
                list.Sort((a, b) => a.StartMs.CompareTo(b.StartMs));
                return list;
            });
        }

        public static bool SignedIn()
        {
            try { return Json.Bool(Call(NativeCore.AuthStatus()), "signedIn"); }
            catch { return false; }
        }

        public static Task<object> BeginSignIn() => Task.Run(() => { try { return Call(NativeCore.AuthBegin()); } catch { return (object)new Dictionary<string, object> { ["error"] = "offline" }; } });

        public static Task<string> PollSignIn(string deviceCode) =>
            Task.Run(() =>
            {
                try
                {
                    string status = Json.Str(Call(NativeCore.AuthPoll(deviceCode)), "status", "failed");
                    if (status == "done" || status == "ok")
                    {
                        ClearAuthCache();
                    }
                    return status;
                }
                catch { return "failed"; }
            });

        public static void SignOut() { try { ClearAuthCache(); NativeCore.AuthSignOut(); } catch { } }

        public static List<string> Qr(string text)
        {
            var rows = new List<string>();
            try
            {
                foreach (object o in Json.Arr(Call(NativeCore.QrEncode(text)), "rows") ?? new List<object>())
                {
                    rows.Add(o as string ?? "");
                }
            }
            catch (Exception) { }
            return rows;
        }

        public static PlayError LastPlayError()
        {
            try
            {
                object root = Call(NativeCore.PlayerLastError());
                return new PlayError
                {
                    Kind = Json.Str(root, "kind", "other"), Status = Json.Str(root, "status"), Reason = Json.Str(root, "reason"),
                    Detail = Json.Str(root, "detail"), SignedIn = Json.Bool(root, "signedIn"),
                };
            }
            catch (Exception) { return new PlayError(); }
        }

        public static PlaybackInfo Playback(IntPtr player)
        {
            try
            {
                object root = Call(NativeCore.PlayerFormats(player));
                var info = new PlaybackInfo
                {
                    Live = Json.Bool(root, "live", false),
                    Title = Json.Str(root, "title"),
                    Author = Json.Str(root, "author"),
                    Description = Json.Str(root, "description"),
                    Views = Json.Str(root, "views"),
                    ChannelId = Json.Str(root, "channelId"),
                    AudioTrack = Json.Str(root, "audioTrack"),
                };
                object cur = Json.Obj(root, "current");
                info.Current = cur != null ? ToQuality(cur) : null;
                foreach (object o in Json.Arr(root, "available") ?? new List<object>())
                {
                    info.Qualities.Add(ToQuality(o));
                }
                foreach (object o in Json.Arr(root, "audioTracks") ?? new List<object>())
                {
                    info.AudioTracks.Add(new AudioTrack { Id = Json.Str(o, "id"), Name = Json.Str(o, "name"), Default = Json.Bool(o, "default") });
                }
                foreach (object o in Json.Arr(root, "captions") ?? new List<object>())
                {
                    info.Captions.Add(new CaptionTrack
                    {
                        Url = Json.Str(o, "url"), Lang = Json.Str(o, "lang"), Name = Json.Str(o, "name"),
                        Auto = Json.Bool(o, "auto"), Translatable = Json.Bool(o, "translatable"),
                    });
                }
                foreach (object o in Json.Arr(root, "translations") ?? new List<object>())
                {
                    info.Translations[Json.Str(o, "code")] = Json.Str(o, "name");
                }
                return info;
            }
            catch (Exception) { return new PlaybackInfo(); }
        }

        public static Task<List<CaptionCue>> Captions(string url, string translateTo = "")
        {
            return Task.Run(() =>
            {
                try
                {
                    object root = Call(NativeCore.YtCaptions(url, translateTo ?? ""));
                    if (Json.Str(root, "error", null) != null) return null;
                    var list = new List<CaptionCue>();
                    foreach (object o in Json.Arr(root, "cues") ?? new List<object>())
                    {
                        list.Add(new CaptionCue { StartMs = (long)Json.Num(o, "start"), EndMs = (long)Json.Num(o, "end"), Text = Json.Str(o, "text") });
                    }
                    list.Sort((a, b) => a.StartMs.CompareTo(b.StartMs));
                    return list;
                }
                catch (Exception) { return null; }
            });
        }

        public static Task<AccountInfo> Account()
        {
            return Task.Run(() =>
            {
                lock (_accountLock)
                {
                    if (_cachedAccount != null) return _cachedAccount;
                }
                try
                {
                    object root = Call(NativeCore.AuthAccount());
                    var info = new AccountInfo
                    {
                        Name = Json.Str(root, "name"), Handle = Json.Str(root, "handle"), Photo = Json.Str(root, "photo"),
                        Error = Json.Str(root, "error", null),
                    };
                    if (string.IsNullOrEmpty(info.Error) && !string.IsNullOrEmpty(info.Name))
                    {
                        lock (_accountLock) _cachedAccount = info;
                        OnAccountChanged?.Invoke();
                    }
                    return info;
                }
                catch (Exception) { return new AccountInfo { Error = "Not signed in" }; }
            });
        }

        private static VideoQuality ToQuality(object o)
        {
            return new VideoQuality { Width = (int)Json.Num(o, "width"), Height = (int)Json.Num(o, "height"), Fps = (int)Json.Num(o, "fps"), Codec = Json.Str(o, "codec") };
        }

        /// <summary>
        /// Ensures played tracks sync reliably to YouTube / YouTube Music cloud Watch History
        /// using an auto-refreshed OAuth Bearer token whenever native playback reporting lags or fails.
        /// </summary>
        public sealed class WatchSyncSession
        {
            private const string TvClientName = "TVHTML5";
            private const string TvClientVersion = "7.20260707.12.00";
            private const string TvUserAgent = "Mozilla/5.0 (SMART-TV; Linux; Tizen 6.5) AppleWebKit/537.36 (KHTML, like Gecko) SamsungBrowser/4.0 TV Safari/537.36";
            private const string MusicClientName = "WEB_REMIX";
            private const string MusicClientVersion = "1.20261213.16.00";
            private const string MusicUserAgent = "Mozilla/5.0 (X11; Linux x86_64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/130.0.0.0 Safari/537.36";

            private readonly string _videoId;
            private readonly string _playlistId;
            private readonly bool _canSync;
            private readonly string _cpn;
            private readonly string _musicCpn;
            private readonly DateTime _startedUtc;
            private bool _checkedNative;
            private bool _nativeConfirmed;
            private bool _fallbackActive;
            private bool _fallbackInFlight;
            private int _finished;
            private DateTime _lastWatchtimeAt;
            private double _lastReportedSec;
            private long _lastPosMs;
            private long _lastDurMs;
            private string _pbBaseUrl;
            private string _wtBaseUrl;
            private string _musicPbBaseUrl;
            private string _musicWtBaseUrl;

            public WatchSyncSession(VideoItem item)
            {
                _videoId = item?.Id ?? "";
                _playlistId = item?.PlaylistId ?? "";
                _canSync = item != null && item.IsPlayableTrack && !string.IsNullOrEmpty(_videoId);
                _cpn = MakeCpn();
                _musicCpn = MakeCpn();
                _startedUtc = DateTime.UtcNow;
                _lastWatchtimeAt = _startedUtc;
            }

            public void OnTick(long positionMs, long durationMs, bool isPlaying)
            {
                if (System.Threading.Volatile.Read(ref _finished) != 0 || !_canSync || !SignedIn()) return;
                _lastPosMs = Math.Max(0, positionMs);
                _lastDurMs = Math.Max(0, durationMs);
                DateTime now = DateTime.UtcNow;

                if (!_checkedNative && (now - _startedUtc).TotalSeconds >= 5.5)
                {
                    _checkedNative = true;
                    _nativeConfirmed = NativeSyncSucceeded(_videoId);
                    _fallbackActive = true;
                    _lastWatchtimeAt = now;
                    _fallbackInFlight = true;
                    long p = _lastPosMs, d = _lastDurMs;
                    _ = Task.Run(async () =>
                    {
                        try
                        {
                            if (!_nativeConfirmed)
                            {
                                await StartFallbackAndPingAsync(p, d, isPlaying, isFinal: false);
                            }
                            await SyncMusicStartAsync(p, d, isPlaying, isFinal: false);
                        }
                        finally { _fallbackInFlight = false; }
                    });
                    return;
                }

                if (_fallbackActive && !_fallbackInFlight && isPlaying && (now - _lastWatchtimeAt).TotalSeconds >= 15.0)
                {
                    _lastWatchtimeAt = now;
                    double endSec = _lastPosMs / 1000.0;
                    double startSec = Math.Min(_lastReportedSec, endSec);
                    double lenSec = _lastDurMs > 0 ? _lastDurMs / 1000.0 : 0;
                    _lastReportedSec = endSec;
                    _ = Task.Run(async () =>
                    {
                        if (!_nativeConfirmed)
                        {
                            await SendWatchtimeAsync(startSec, endSec, lenSec, paused: false, isFinal: false);
                        }
                        await SendMusicWatchtimeAsync(startSec, endSec, lenSec, paused: false, isFinal: false);
                    });
                }
            }

            public void Finish(long positionMs, long durationMs, bool eos)
            {
                if (System.Threading.Interlocked.Exchange(ref _finished, 1) != 0) return;
                if (!_canSync || !SignedIn()) return;

                long finalPos = eos && durationMs > 0 ? durationMs : Math.Max(_lastPosMs, positionMs);
                long finalDur = Math.Max(_lastDurMs, durationMs);
                _ = Task.Run(async () =>
                {
                    try
                    {
                        double endSec = finalPos / 1000.0;
                        double lenSec = finalDur > 0 ? finalDur / 1000.0 : 0;
                        double startSec = Math.Min(_lastReportedSec, endSec);

                        if (!_nativeConfirmed && !NativeSyncSucceeded(_videoId))
                        {
                            if (string.IsNullOrEmpty(_pbBaseUrl))
                                await StartFallbackAndPingAsync(finalPos, finalDur, isPlaying: !eos, isFinal: true);
                            else
                                await SendWatchtimeAsync(startSec, endSec, lenSec, paused: true, isFinal: true);
                        }

                        if (string.IsNullOrEmpty(_musicPbBaseUrl))
                            await SyncMusicStartAsync(finalPos, finalDur, isPlaying: !eos, isFinal: true);
                        else
                            await SendMusicWatchtimeAsync(startSec, endSec, lenSec, paused: true, isFinal: true);
                    }
                    catch (Exception ex)
                    {
                        Tizen.Log.Error("YesMusic", "WatchSync Finish: " + ex.Message);
                    }
                });
            }

            private static bool NativeSyncSucceeded(string videoId)
            {
                try
                {
                    string recent = NativeCore.RecentLog(60) ?? "";
                    bool hasPbOk = recent.Contains("history: playback ping " + videoId + " -> ok");
                    bool hasWtOk = recent.Contains("watchtime " + videoId + " ") && recent.Contains(" -> ok");
                    bool hasErr = recent.Contains("no tracking URLs for " + videoId) ||
                                  recent.Contains("playback ping " + videoId + " -> failed") ||
                                  (recent.Contains("watchtime " + videoId + " ") && recent.Contains(" -> failed"));
                    return hasPbOk && hasWtOk && !hasErr;
                }
                catch { return false; }
            }

            private async Task SyncMusicStartAsync(long posMs, long durMs, bool isPlaying, bool isFinal)
            {
                string tok = await GetAccessTokenAsync();
                if (string.IsNullOrEmpty(tok)) return;

                if (string.IsNullOrEmpty(_musicPbBaseUrl))
                {
                    var reqObj = new Dictionary<string, object>
                    {
                        ["context"] = new Dictionary<string, object>
                        {
                            ["client"] = new Dictionary<string, object>
                            {
                                ["clientName"] = TvClientName,
                                ["clientVersion"] = TvClientVersion,
                                ["hl"] = Language ?? "en",
                                ["gl"] = Region ?? "IN"
                            }
                        },
                        ["videoId"] = _videoId,
                        ["contentCheckOk"] = true,
                        ["racyCheckOk"] = true
                    };
                    if (!string.IsNullOrEmpty(_playlistId)) reqObj["playlistId"] = _playlistId;

                    using var msg = new HttpRequestMessage(HttpMethod.Post, "https://music.youtube.com/youtubei/v1/player?prettyPrint=false");
                    msg.Headers.TryAddWithoutValidation("User-Agent", TvUserAgent);
                    msg.Headers.TryAddWithoutValidation("Origin", "https://music.youtube.com");
                    msg.Headers.TryAddWithoutValidation("Authorization", "Bearer " + tok);
                    msg.Content = new StringContent(Json.Write(reqObj), Encoding.UTF8, "application/json");
                    var res = await HttpClient.SendAsync(msg);
                    if (!res.IsSuccessStatusCode) return;

                    object pj = Json.Parse(await res.Content.ReadAsStringAsync());
                    object pt = Json.Obj(pj, "playbackTracking");
                    _musicPbBaseUrl = NormalizeMusicStatsUrl(Json.Str(Json.Obj(pt, "videostatsPlaybackUrl"), "baseUrl"));
                    _musicWtBaseUrl = NormalizeMusicStatsUrl(Json.Str(Json.Obj(pt, "videostatsWatchtimeUrl"), "baseUrl"));
                }

                double cmtSec = Math.Max(0.1, posMs / 1000.0);
                double lenSec = durMs > 0 ? durMs / 1000.0 : 0;
                double rtSec = Math.Max(0.1, (DateTime.UtcNow - _startedUtc).TotalSeconds);

                if (!string.IsNullOrEmpty(_musicPbBaseUrl))
                {
                    string pbUrl = AppendStatsParams(_musicPbBaseUrl, new Dictionary<string, string>
                    {
                        ["el"] = "detailpage",
                        ["ver"] = "2",
                        ["cpn"] = _musicCpn,
                        ["cmt"] = FmtSec(cmtSec),
                        ["rt"] = FmtSec(rtSec),
                        ["fs"] = "0",
                        ["muted"] = "0",
                        ["volume"] = "100",
                        ["c"] = MusicClientName,
                        ["cver"] = MusicClientVersion,
                        ["cplayer"] = "UNIPLAYER",
                        ["cplatform"] = "DESKTOP",
                        ["hl"] = "en_US",
                        ["cr"] = Region ?? "IN",
                        ["referrer"] = "https://music.youtube.com/watch?v=" + _videoId
                    }, overwrite: true);
                    await SendMusicStatsPostAsync(pbUrl, tok);
                }

                _lastReportedSec = Math.Max(_lastReportedSec, cmtSec);
                await SendMusicWatchtimeAsync(0, cmtSec, lenSec, paused: !isPlaying || isFinal, isFinal: isFinal);
            }

            private async Task SendMusicWatchtimeAsync(double startSec, double endSec, double lenSec, bool paused, bool isFinal)
            {
                if (string.IsNullOrEmpty(_musicWtBaseUrl)) return;
                string tok = await GetAccessTokenAsync();
                if (string.IsNullOrEmpty(tok)) return;

                double rtSec = Math.Max(0.1, (DateTime.UtcNow - _startedUtc).TotalSeconds);
                var p = new Dictionary<string, string>
                {
                    ["el"] = "detailpage",
                    ["ver"] = "2",
                    ["cpn"] = _musicCpn,
                    ["st"] = FmtSec(startSec),
                    ["et"] = FmtSec(endSec),
                    ["cmt"] = FmtSec(endSec),
                    ["state"] = paused ? "paused" : "playing",
                    ["rt"] = FmtSec(rtSec),
                    ["muted"] = "0",
                    ["volume"] = "100",
                    ["c"] = MusicClientName,
                    ["cver"] = MusicClientVersion,
                    ["cplayer"] = "UNIPLAYER",
                    ["cplatform"] = "DESKTOP",
                    ["hl"] = "en_US",
                    ["cr"] = Region ?? "IN",
                    ["referrer"] = "https://music.youtube.com/watch?v=" + _videoId
                };
                if (lenSec > 0) p["len"] = FmtSec(lenSec);
                if (isFinal) p["final"] = "1";

                await SendMusicStatsPostAsync(AppendStatsParams(_musicWtBaseUrl, p, overwrite: true), tok);
            }

            private static async Task SendMusicStatsPostAsync(string url, string token)
            {
                try
                {
                    using var req = new HttpRequestMessage(HttpMethod.Post, url);
                    req.Headers.TryAddWithoutValidation("User-Agent", MusicUserAgent);
                    req.Headers.TryAddWithoutValidation("Origin", "https://music.youtube.com");
                    req.Headers.TryAddWithoutValidation("Referer", "https://music.youtube.com/");
                    req.Headers.TryAddWithoutValidation("Authorization", "Bearer " + token);
                    await HttpClient.SendAsync(req);
                }
                catch (Exception ex)
                {
                    Tizen.Log.Error("YesMusic", "MusicStats POST: " + ex.Message);
                }
            }

            private static string NormalizeMusicStatsUrl(string u)
            {
                u = NormalizeStatsUrl(u);
                if (u.StartsWith("https://s.youtube.com/", StringComparison.OrdinalIgnoreCase))
                    return "https://music.youtube.com/" + u.Substring("https://s.youtube.com/".Length);
                return u;
            }

            private async Task StartFallbackAndPingAsync(long posMs, long durMs, bool isPlaying, bool isFinal)
            {
                string tok = await GetAccessTokenAsync();
                if (string.IsNullOrEmpty(tok)) return;

                if (string.IsNullOrEmpty(_pbBaseUrl))
                {
                    var reqObj = new Dictionary<string, object>
                    {
                        ["context"] = new Dictionary<string, object>
                        {
                            ["client"] = new Dictionary<string, object>
                            {
                                ["clientName"] = TvClientName,
                                ["clientVersion"] = TvClientVersion,
                                ["hl"] = Language ?? "en",
                                ["gl"] = Region ?? "IN"
                            }
                        },
                        ["videoId"] = _videoId,
                        ["contentCheckOk"] = true,
                        ["racyCheckOk"] = true
                    };
                    if (!string.IsNullOrEmpty(_playlistId)) reqObj["playlistId"] = _playlistId;

                    using var msg = new HttpRequestMessage(HttpMethod.Post, "https://www.youtube.com/youtubei/v1/player?prettyPrint=false");
                    msg.Headers.TryAddWithoutValidation("User-Agent", TvUserAgent);
                    msg.Headers.TryAddWithoutValidation("Origin", "https://www.youtube.com");
                    msg.Headers.TryAddWithoutValidation("Authorization", "Bearer " + tok);
                    msg.Content = new StringContent(Json.Write(reqObj), Encoding.UTF8, "application/json");
                    var res = await HttpClient.SendAsync(msg);
                    if (!res.IsSuccessStatusCode) return;

                    object pj = Json.Parse(await res.Content.ReadAsStringAsync());
                    object pt = Json.Obj(pj, "playbackTracking");
                    _pbBaseUrl = NormalizeStatsUrl(Json.Str(Json.Obj(pt, "videostatsPlaybackUrl"), "baseUrl"));
                    _wtBaseUrl = NormalizeStatsUrl(Json.Str(Json.Obj(pt, "videostatsWatchtimeUrl"), "baseUrl"));
                }

                double cmtSec = Math.Max(0, posMs / 1000.0);
                double lenSec = durMs > 0 ? durMs / 1000.0 : 0;
                double rtSec = Math.Max(0.1, (DateTime.UtcNow - _startedUtc).TotalSeconds);

                if (!string.IsNullOrEmpty(_pbBaseUrl))
                {
                    string pbUrl = AppendStatsParams(_pbBaseUrl, new Dictionary<string, string>
                    {
                        ["ver"] = "2",
                        ["cpn"] = _cpn,
                        ["cmt"] = FmtSec(cmtSec),
                        ["rt"] = FmtSec(rtSec),
                        ["fs"] = "0",
                        ["muted"] = "0",
                        ["volume"] = "100",
                        ["c"] = TvClientName,
                        ["cver"] = TvClientVersion,
                        ["cplayer"] = "UNIPLAYER",
                        ["cplatform"] = "TV",
                        ["hl"] = Language ?? "en",
                        ["gl"] = Region ?? "IN"
                    });
                    await SendStatsGetAsync(pbUrl, tok);
                }

                _lastReportedSec = cmtSec;
                await SendWatchtimeAsync(0, cmtSec, lenSec, paused: !isPlaying || isFinal, isFinal: isFinal);
            }

            private async Task SendWatchtimeAsync(double startSec, double endSec, double lenSec, bool paused, bool isFinal)
            {
                if (string.IsNullOrEmpty(_wtBaseUrl)) return;
                string tok = await GetAccessTokenAsync();
                if (string.IsNullOrEmpty(tok)) return;

                double rtSec = Math.Max(0.1, (DateTime.UtcNow - _startedUtc).TotalSeconds);
                var p = new Dictionary<string, string>
                {
                    ["ver"] = "2",
                    ["cpn"] = _cpn,
                    ["st"] = FmtSec(startSec),
                    ["et"] = FmtSec(endSec),
                    ["cmt"] = FmtSec(endSec),
                    ["state"] = paused ? "paused" : "playing",
                    ["rt"] = FmtSec(rtSec),
                    ["muted"] = "0",
                    ["volume"] = "100",
                    ["c"] = TvClientName,
                    ["cver"] = TvClientVersion,
                    ["cplayer"] = "UNIPLAYER",
                    ["cplatform"] = "TV",
                    ["hl"] = Language ?? "en",
                    ["gl"] = Region ?? "IN"
                };
                if (lenSec > 0) p["len"] = FmtSec(lenSec);
                if (isFinal) p["final"] = "1";

                await SendStatsGetAsync(AppendStatsParams(_wtBaseUrl, p), tok);
            }

            private static async Task SendStatsGetAsync(string url, string token)
            {
                try
                {
                    using var req = new HttpRequestMessage(HttpMethod.Get, url);
                    req.Headers.TryAddWithoutValidation("User-Agent", TvUserAgent);
                    req.Headers.TryAddWithoutValidation("Authorization", "Bearer " + token);
                    var res = await HttpClient.SendAsync(req);
                    NativeCore.Log($"app: history sync {(url.Contains("watchtime") ? "watchtime" : "playback")} -> {(int)res.StatusCode}");
                }
                catch (Exception ex)
                {
                    Tizen.Log.Error("YesMusic", "WatchSync GET: " + ex.Message);
                }
            }

            private static string NormalizeStatsUrl(string u)
            {
                if (string.IsNullOrEmpty(u)) return "";
                if (u.StartsWith("//", StringComparison.Ordinal)) return "https:" + u;
                return u;
            }

            private static string AppendStatsParams(string baseUrl, Dictionary<string, string> extra, bool overwrite = false)
            {
                int q = baseUrl.IndexOf('?');
                var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                var order = new List<string>();
                string prefix = q >= 0 ? baseUrl.Substring(0, q) : baseUrl;
                if (q >= 0 && q + 1 < baseUrl.Length)
                {
                    foreach (string part in baseUrl.Substring(q + 1).Split('&'))
                    {
                        if (string.IsNullOrEmpty(part)) continue;
                        int eq = part.IndexOf('=');
                        string k = eq >= 0 ? Uri.UnescapeDataString(part.Substring(0, eq)) : Uri.UnescapeDataString(part);
                        string v = eq >= 0 ? Uri.UnescapeDataString(part.Substring(eq + 1)) : "";
                        if (!map.ContainsKey(k)) order.Add(k);
                        map[k] = v;
                    }
                }
                foreach (var kv in extra)
                {
                    if (!map.ContainsKey(kv.Key))
                    {
                        order.Add(kv.Key);
                        map[kv.Key] = kv.Value ?? "";
                    }
                    else if (overwrite)
                    {
                        map[kv.Key] = kv.Value ?? "";
                    }
                }
                var sb = new StringBuilder(prefix);
                for (int i = 0; i < order.Count; i++)
                {
                    string k = order[i];
                    sb.Append(i == 0 ? '?' : '&');
                    sb.Append(Uri.EscapeDataString(k)).Append('=').Append(Uri.EscapeDataString(map[k] ?? ""));
                }
                return sb.ToString();
            }

            private static string FmtSec(double sec) => Math.Max(0, sec).ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);

            private static string MakeCpn()
            {
                const string chars = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789-_";
                byte[] buf = new byte[16];
                System.Security.Cryptography.RandomNumberGenerator.Fill(buf);
                var arr = new char[16];
                for (int i = 0; i < 16; i++) arr[i] = chars[buf[i] & 63];
                return new string(arr);
            }
        }

        public static object Call(IntPtr json)
        {
            try
            {
                return Json.Parse(NativeCore.Utf8(json));
            }
            catch (Exception e)
            {
                return new Dictionary<string, object> { ["error"] = e.Message };
            }
            finally
            {
                try { NativeCore.Free(json); } catch { }
            }
        }
    }
}
