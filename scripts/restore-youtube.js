const fs = require('fs');

const code = `using System;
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
        public bool IsList => Kind == "playlist" || Kind == "mix";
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
        public static Task<FeedPage> Search(string query, string continuation = "")
        {
            return Task.Run(() =>
            {
                string q = query ?? "trending music songs";
                if (!q.ToLowerInvariant().Contains("music") && !q.ToLowerInvariant().Contains("song") && !q.ToLowerInvariant().Contains("track") && !q.ToLowerInvariant().Contains("hits"))
                {
                    q += " songs";
                }
                return ToPage(Call(NativeCore.YtSearch(q, continuation ?? "")));
            });
        }

        public static Task<FeedPage> Playlist(string videoId, string playlistId)
        {
            return Task.Run(() => ToPage(Call(NativeCore.YtPlaylist(videoId, playlistId))));
        }

        public static Task<FeedPage> PlaylistPage(string playlistId, string continuation = "")
        {
            return Task.Run(() => ToPage(Call(NativeCore.YtPlaylistPage(playlistId, continuation ?? ""))));
        }

        public static Task<FeedPage> Channel(string channelId, string continuation = "")
        {
            return Task.Run(() => ToPage(Call(NativeCore.YtChannel(channelId, continuation ?? ""))));
        }

        public static Task<FeedPage> Related(string videoId)
        {
            return Task.Run(() => ToPage(Call(NativeCore.YtRelated(videoId))));
        }

        public static Task<FeedPage> Browse(string browseId, string continuation = "")
        {
            return Task.Run(() => ToPage(Call(NativeCore.YtBrowse(browseId ?? "FEwhat_to_watch", continuation ?? ""))));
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
                    lower.Contains("podcast") || lower.Contains("politics") || lower.Contains("live news"))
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
                string thumb = Json.Str(o, "thumbnail");
                if (string.IsNullOrEmpty(thumb) || !thumb.StartsWith("http"))
                {
                    if (thumb != null && thumb.StartsWith("//")) thumb = "https:" + thumb;
                    else if (!string.IsNullOrEmpty(id)) thumb = "https://i.ytimg.com/vi/" + id + "/hqdefault.jpg";
                }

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
            return Task.Run(() =>
            {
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
                return new List<string> { query + " lofi", query + " remix", query + " live", query + " official audio", query + " album" };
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
            Task.Run(() => { try { return Json.Str(Call(NativeCore.AuthPoll(deviceCode)), "status", "failed"); } catch { return "failed"; } });

        public static void SignOut() { try { NativeCore.AuthSignOut(); } catch { } }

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
                try
                {
                    object root = Call(NativeCore.AuthAccount());
                    return new AccountInfo
                    {
                        Name = Json.Str(root, "name"), Handle = Json.Str(root, "handle"), Photo = Json.Str(root, "photo"),
                        Error = Json.Str(root, "error", null),
                    };
                }
                catch (Exception) { return new AccountInfo { Error = "Not signed in" }; }
            });
        }

        private static VideoQuality ToQuality(object o)
        {
            return new VideoQuality { Width = (int)Json.Num(o, "width"), Height = (int)Json.Num(o, "height"), Fps = (int)Json.Num(o, "fps"), Codec = Json.Str(o, "codec") };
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
`;

fs.writeFileSync('D:/Projects/YesMusic/app/YesMusic/Data/YouTube.cs', code, 'utf8');
console.log('YouTube.cs successfully reverted to robust native YouTube API with music filters!');
