using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using YesMusic.Util;

namespace YesMusic.Data
{
    public sealed class LyricWord
    {
        public string Text;
        public long StartMs;
        public long EndMs;
        public bool IsEmphasis;
    }

    public sealed class LyricLine
    {
        public long StartMs;
        public long EndMs;
        public string Text;
        public LyricWord[] Words;
    }

    public sealed class LyricsData
    {
        public List<LyricLine> Lines = new List<LyricLine>();
        public bool IsSynced;
        public string Source = "";
        public int MatchedDurationSec;
    }

    /// <summary>
    /// Music-video and multi-language aware lyrics pipeline:
    /// 1. Protects against non-English dub captions on English songs &amp; keeps clean original-language text
    /// 2. Matches exact-duration LRCLIB synced lyrics OR aligns LRCLIB across MV acting intros/dialogue/cuts using YouTube cues &amp; SponsorBlock
    /// 3. Uses anchored bilingual DP when YouTube provides English-translated manual captions on non-English MV cuts
    /// 4. Falls back to SponsorBlock/ASR vocal-window aligned plain lyrics (YTM / LRCLIB / Lyrics.ovh), then cleaned ASR as last resort
    /// 5. Guarantees clean ASCII Romanized output (no HTML tags, no English meaning translations) across Hindi, Punjabi, Bengali, etc.
    /// </summary>
    public static class LyricsService
    {
        private static readonly HttpClient Http = new HttpClient { Timeout = TimeSpan.FromSeconds(8) };
        private static readonly object CacheLock = new object();
        private static readonly Dictionary<string, LyricsData> Cache = new Dictionary<string, LyricsData>(StringComparer.OrdinalIgnoreCase);

        private static readonly Regex LrcTagRegex = new Regex(@"\[(\d{1,3}):(\d{2})(?:[.:](\d{1,3}))?\]", RegexOptions.Compiled);
        private static readonly Regex VowelRegex = new Regex("[aeiouyAEIOUY]", RegexOptions.Compiled);
        private static readonly Regex NoiseStageRegex = new Regex(
            @"^\s*[\[\(·•]*\s*(music|upbeat music|music begins playing|music playing|applause|laughter|cheering|instrumental|singing|संगीत|ताली|गाना गाने की आवाज़|ਗੀਤ ਗਾਉਣਾ|ਸੰਗੀਤ|♪+)\s*[\]\)\.·•]*\s*$",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex MusicLabelRegex = new Regex(
            @"(?i)\b(t-?series(\s*apna\s*punjab)?|sony\s*music(\s*india)?|saregama(\s*(bengali|punjabi|carvaan))?|zee\s*music(\s*company)?|yrf|yash\s*raj|tips(\s*(official|music))?|speed\s*records|desi\s*music\s*factory|white\s*hill|geet\s*mp3|eros\s*now|shemaroo|ultra\s*bollywood|warner\s*music|universal\s*music|republic\s*records|atlantic\s*records|columbia\s*records|interscope|svf(\s*music)?|jass\s*records|dm\s*-\s*desi\s*melodies|times\s*music|saga\s*hits)\b",
            RegexOptions.Compiled);
        private static readonly Regex HinglishCueRegex = new Regex(
            @"(?i)\b(tu|tera|teri|mere|mera|dil|jaan|ishq|pyaar|pyar|kya|hai|hain|nahi|nahin|main|mein|tum|hum|aaja|woh|yeh|kaise|kahan|zindagi|mohabbat|aankhon|chaand|taare|raat|sukun|sukoon)\b",
            RegexOptions.Compiled);

        private static readonly HashSet<string> StopWords = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "the", "and", "you", "for", "are", "with", "this", "that", "from", "your", "have", "not",
            "but", "all", "can", "just", "when", "will", "what", "its", "out", "now", "like", "know"
        };

        static LyricsService()
        {
            Http.DefaultRequestHeaders.UserAgent.ParseAdd("YesMusic/" + BugReport.AppVersion + " (https://github.com/sarthakpan/YesMusic)");
        }

        public static LyricsData TryGetCached(string videoId, long knownDurationMs = 0)
        {
            if (string.IsNullOrEmpty(videoId)) return null;
            lock (CacheLock)
            {
                if (!Cache.TryGetValue(videoId, out LyricsData d)) return null;
                if (knownDurationMs > 15000 && d.MatchedDurationSec > 0)
                {
                    int knownSec = (int)Math.Round(knownDurationMs / 1000.0);
                    if (Math.Abs(knownSec - d.MatchedDurationSec) > 8) return null;
                }
                return d;
            }
        }

        public static void ClearCache()
        {
            lock (CacheLock) Cache.Clear();
        }

        public static async Task<LyricsData> FetchLyricsAsync(
            VideoItem item, long durationMs, string lyricsBrowseId = null,
            string titleOverride = null, string artistOverride = null,
            List<CaptionTrack> youtubeCaptions = null, bool bypassCache = false,
            List<SkipSegment> sponsorSegments = null)
        {
            if (item == null || string.IsNullOrEmpty(item.Id)) return null;
            if (!bypassCache)
            {
                LyricsData cached = TryGetCached(item.Id, durationMs);
                if (cached != null && (cached.IsSynced || youtubeCaptions == null || youtubeCaptions.Count == 0))
                {
                    return cached;
                }
            }

            string rawTitle = !string.IsNullOrWhiteSpace(titleOverride) ? titleOverride : (item.Title ?? "");
            string rawArtist = !string.IsNullOrWhiteSpace(artistOverride) ? artistOverride : (item.Channel ?? "");
            var meta = CleanMetadata(rawTitle, rawArtist);
            int durSec = durationMs > 0 ? (int)Math.Round(durationMs / 1000.0) : 0;

            CaptionTrack asrTrack = youtubeCaptions?.Find(c => c.Auto);
            CaptionTrack manualEn = youtubeCaptions?.Find(c => !c.Auto && c.Lang != null && c.Lang.StartsWith("en", StringComparison.OrdinalIgnoreCase));
            CaptionTrack manualOrig = PickOriginalManualCaption(youtubeCaptions, asrTrack, manualEn);

            LyricsData result = null;

            // Step 1: If a genuine non-English original creator caption exists (and isn't part of an English VEVO dub set), use it.
            if (manualOrig != null)
            {
                result = await FetchFromYouTubeCaptionsAsync(manualOrig, durationMs, "YouTube");
            }

            // Step 2: Fetch YouTube timing cues (manualEn / ASR), LRCLIB bundle (single-pass!), and SponsorBlock in parallel!
            Task<List<(long Start, long End, string Text)>> manualEnTask =
                (result == null && manualEn != null) ? FetchCleanedYouTubeCuesAsync(manualEn) : Task.FromResult<List<(long Start, long End, string Text)>>(null);

            CaptionTrack timingAuto = (result == null && youtubeCaptions != null && youtubeCaptions.Count > 0)
                ? PickBestAutoTrack(youtubeCaptions)
                : null;
            Task<List<(long Start, long End, string Text)>> asrTask =
                timingAuto != null ? FetchCleanedYouTubeCuesAsync(timingAuto) : Task.FromResult<List<(long Start, long End, string Text)>>(null);

            Task<LrcLibBundle> lrcTask = (result == null || !result.IsSynced)
                ? FetchLrcLibBundleAsync(meta, durSec, durationMs)
                : Task.FromResult(new LrcLibBundle());

            Task<List<SkipSegment>> sbTask = (sponsorSegments != null && sponsorSegments.Count > 0)
                ? Task.FromResult(sponsorSegments)
                : (result == null ? FetchSponsorSegmentsSafeAsync(item.Id) : Task.FromResult<List<SkipSegment>>(null));

            await Task.WhenAll(manualEnTask, asrTask, lrcTask, sbTask);

            List<(long Start, long End, string Text)> manualEnCues = manualEnTask.Result;
            List<(long Start, long End, string Text)> asrCues = asrTask.Result;
            LrcLibBundle lrcBundle = lrcTask.Result ?? new LrcLibBundle();
            LyricsData lrcExact = lrcBundle.ExactSynced;
            List<SkipSegment> sbSegments = sbTask.Result;

            var timingRefCues = manualEnCues ?? asrCues;

            // Step 3: If we have manualEn captions:
            //   - Original English song -> manualEn IS accurate (unless incomplete -> use lrcExact)
            //   - English translation of Hindi/Punjabi/Bengali MV -> align original lyrics onto manualEn via DP!
            if (result == null && manualEnCues != null && manualEnCues.Count >= 4)
            {
                List<string> origLines = ExtractLines(lrcExact) ?? ExtractLines(lrcBundle.AnySynced);
                if (origLines == null || origLines.Count < 4)
                {
                    origLines = await TryFetchPlainSongLinesAsync(item, meta, lrcBundle, lyricsBrowseId);
                }

                if (origLines != null && origLines.Count >= 4 && LooksLikeTranslationForOriginal(manualEnCues, origLines))
                {
                    if (lrcExact != null && lrcExact.Lines.Count >= 4 && durSec > 0 && Math.Abs(durSec - lrcExact.MatchedDurationSec) <= 6)
                    {
                        await CalibrateLrcWithCuesAsync(lrcExact, manualEnCues, sbSegments, durationMs, cuesAreTranslatedEnglish: true);
                        result = lrcExact;
                    }
                    else
                    {
                        result = await AlignOriginalOntoManualEnAsync(origLines, manualEnCues, sbSegments, durationMs);
                    }
                }
                else
                {
                    // Genuine English song with manual English captions!
                    result = BuildFromCleanedCues(FilterNonLyricSponsorCues(manualEnCues, sbSegments), durationMs, "YouTube");
                }
            }

            // Step 4: Exact-duration LRCLIB synced (+-10s), calibrated against YouTube cues if present (handles MV intro offset or wrong LRC intro)
            if (result == null && lrcExact != null && lrcExact.Lines.Count > 0 && lrcExact.IsSynced)
            {
                if (timingRefCues != null && timingRefCues.Count > 0)
                {
                    await CalibrateLrcWithCuesAsync(lrcExact, timingRefCues, sbSegments, durationMs, cuesAreTranslatedEnglish: manualEnCues != null);
                }
                bool overflowsVideo = durationMs > 15000 && lrcExact.Lines.Count >= 5 &&
                                      lrcExact.Lines[lrcExact.Lines.Count - 1].StartMs > durationMs + 10000;
                if (!overflowsVideo)
                {
                    result = lrcExact;
                }
            }

            // Step 5: MV with extended intro dialogue or different edit duration -> relaxed LRCLIB synced calibrated via ASR + SponsorBlock
            if (result == null && lrcBundle.AnySynced != null && lrcBundle.AnySynced.Lines.Count >= 4 && lrcBundle.AnySynced.IsSynced)
            {
                LyricsData lrcAnySynced = lrcBundle.AnySynced;
                if (timingRefCues != null && timingRefCues.Count >= 3)
                {
                    bool calibrated = await CalibrateLrcWithCuesAsync(lrcAnySynced, timingRefCues, sbSegments, durationMs, cuesAreTranslatedEnglish: manualEnCues != null);
                    if (calibrated)
                    {
                        result = lrcAnySynced;
                    }
                }
                else if (sbSegments != null && sbSegments.Count > 0 && durSec > 0 && lrcAnySynced.MatchedDurationSec > 0)
                {
                    long nonMusicIntroMs = ComputeIntroNonMusicMs(sbSegments);
                    long totalNonMusicMs = ComputeTotalNonMusicMs(sbSegments);
                    int estSongDur = (int)Math.Round(durSec - totalNonMusicMs / 1000.0);
                    if (nonMusicIntroMs > 2000 && Math.Abs(estSongDur - lrcAnySynced.MatchedDurationSec) <= 15)
                    {
                        ShiftLyrics(lrcAnySynced, nonMusicIntroMs, durationMs);
                        result = lrcAnySynced;
                    }
                }
            }

            // Step 6: Accurate human plain lyrics (YouTube Music / LRCLIB plain / Lyrics.ovh) aligned onto SponsorBlock+ASR vocal windows
            if (result == null || !result.IsSynced)
            {
                string humanPlain = null;
                string plainSrc = "";

                try
                {
                    if (string.IsNullOrEmpty(lyricsBrowseId))
                    {
                        var (_, browseId) = await YouTube.NextMusicAsync(item.Id, item.PlaylistId);
                        lyricsBrowseId = browseId;
                    }
                    if (!string.IsNullOrEmpty(lyricsBrowseId))
                    {
                        string ytPlain = await YouTube.GetLyricsAsync(lyricsBrowseId);
                        if (!string.IsNullOrWhiteSpace(ytPlain))
                        {
                            humanPlain = ytPlain;
                            plainSrc = "YouTube Music";
                        }
                    }
                }
                catch { }

                if (string.IsNullOrWhiteSpace(humanPlain) && lrcBundle.BestPlain != null && lrcBundle.BestPlain.Lines.Count > 0)
                {
                    var sb = new StringBuilder();
                    foreach (var l in lrcBundle.BestPlain.Lines) sb.AppendLine(l.Text);
                    humanPlain = sb.ToString();
                    plainSrc = "LRCLIB";
                }

                if (string.IsNullOrWhiteSpace(humanPlain))
                {
                    humanPlain = await FetchFromLyricsOvhAsync(meta);
                    if (!string.IsNullOrWhiteSpace(humanPlain)) plainSrc = "LyricsOVH";
                }

                if (!string.IsNullOrWhiteSpace(humanPlain))
                {
                    result = BuildAlignedPlainLyrics(humanPlain, durationMs, asrCues, sbSegments, plainSrc);
                }
            }

            // Step 7: Cleaned YouTube ASR transcript ONLY when no human lyrics exist anywhere
            if ((result == null || result.Lines.Count == 0) && asrCues != null && asrCues.Count > 0)
            {
                result = BuildFromCleanedCues(FilterNonLyricSponsorCues(asrCues, sbSegments), durationMs, "YouTube Transcript");
            }

            if (result != null && result.Lines.Count > 0)
            {
                await EnsureRomanizedAsync(result);

                lock (CacheLock)
                {
                    if (Cache.Count > 40) Cache.Clear();
                    Cache[item.Id] = result;
                }
            }
            return result;
        }

        private static List<string> ExtractLines(LyricsData d)
        {
            if (d == null || d.Lines.Count == 0) return null;
            var list = new List<string>(d.Lines.Count);
            foreach (var ln in d.Lines)
            {
                if (!string.IsNullOrWhiteSpace(ln.Text)) list.Add(ln.Text);
            }
            return list;
        }

        private static async Task<List<string>> TryFetchPlainSongLinesAsync(
            VideoItem item, CleanMeta meta, LrcLibBundle lrcBundle, string lyricsBrowseId)
        {
            if (lrcBundle?.BestPlain != null && lrcBundle.BestPlain.Lines.Count >= 4)
            {
                return ExtractLines(lrcBundle.BestPlain);
            }

            string plain = null;
            try
            {
                if (string.IsNullOrEmpty(lyricsBrowseId))
                {
                    var (_, browseId) = await YouTube.NextMusicAsync(item.Id, item.PlaylistId);
                    lyricsBrowseId = browseId;
                }
                if (!string.IsNullOrEmpty(lyricsBrowseId)) plain = await YouTube.GetLyricsAsync(lyricsBrowseId);
            }
            catch { }

            if (string.IsNullOrWhiteSpace(plain)) plain = await FetchFromLyricsOvhAsync(meta);
            if (string.IsNullOrWhiteSpace(plain)) return null;

            var list = new List<string>();
            foreach (string raw in plain.Replace("\r\n", "\n").Split('\n'))
            {
                string s = StripHtmlAndNoise(raw);
                if (s.Length == 0 || (s.StartsWith("[") && s.EndsWith("]")) || NoiseStageRegex.IsMatch(s)) continue;
                list.Add(s);
            }
            return list;
        }

        private static bool LooksLikeTranslationForOriginal(List<(long Start, long End, string Text)> ytCues, List<string> origLines)
        {
            int nonLatinOrig = 0, hinglishOrig = 0, hinglishYt = 0;
            foreach (string o in origLines)
            {
                if (ContainsNonLatinLetters(o)) nonLatinOrig++;
                else if (HinglishCueRegex.IsMatch(o)) hinglishOrig++;
            }
            foreach (var c in ytCues)
            {
                if (HinglishCueRegex.IsMatch(c.Text)) hinglishYt++;
            }
            return (nonLatinOrig >= 2) || (hinglishOrig >= 4 && hinglishYt <= 1);
        }

        /// <summary>
        /// Anchored monotone dynamic programming aligning English-translated YouTube manual cues
        /// onto the true Romanized original-language lines, skipping MV acting/ads and jumping over MV cuts.
        /// </summary>
        private static async Task<LyricsData> AlignOriginalOntoManualEnAsync(
            List<string> origLines, List<(long Start, long End, string Text)> ytCues,
            List<SkipSegment> sbSegments, long durationMs)
        {
            int n = ytCues.Count;
            int m = origLines.Count;

            var (origRom, origEn) = await BatchTranslateBothAsync(origLines);
            for (int j = 0; j < m; j++)
            {
                string cand = CleanRomanAscii(!string.IsNullOrWhiteSpace(origRom[j]) ? origRom[j] : PhoneticIndicToLatin(origLines[j]));
                if (!HasMeaningfulLetters(cand, origLines[j]))
                {
                    cand = CleanRomanAscii(PhoneticIndicToLatin(origLines[j]));
                }
                origRom[j] = !string.IsNullOrWhiteSpace(cand) ? cand : origLines[j];
                if (string.IsNullOrWhiteSpace(origEn[j])) origEn[j] = origRom[j];
            }

            bool[] inSponsorAd = new bool[n];
            bool[] inOfftopic = new bool[n];
            bool[] isQuotedSong = new bool[n];
            for (int i = 0; i < n; i++)
            {
                long mid = (ytCues[i].Start + ytCues[i].End) / 2;
                inSponsorAd[i] = OverlapsCategory(mid, sbSegments, true, false);
                inOfftopic[i] = OverlapsCategory(mid, sbSegments, false, true);
                string raw = (ytCues[i].Text ?? "").Trim();
                isQuotedSong[i] = raw.StartsWith("\"") || raw.EndsWith("\"");
            }

            double[,] dp = new double[n + 1, m + 1];
            int[,] parent = new int[n + 1, m + 1];
            for (int j = 0; j <= m; j++)
            {
                dp[0, j] = (j == 0 ? 0.0 : -0.45);
                parent[0, j] = 0;
            }

            for (int i = 1; i <= n; i++)
            {
                string cueClean = StripOuterQuotes(ytCues[i - 1].Text);
                long ytGap = (i >= 2) ? (ytCues[i - 1].Start - ytCues[i - 2].End) : 0;
                bool longPause = ytGap >= 7000;
                bool hardAd = inSponsorAd[i - 1];
                bool likelyDialogue = inOfftopic[i - 1];

                for (int j = 0; j <= m; j++)
                {
                    double skipPen = (hardAd || likelyDialogue) ? 0.02 : -0.14;
                    double best = dp[i - 1, j] + skipPen;
                    int bestPrev = j;

                    if (j > 0 && !hardAd)
                    {
                        double sim = ComputeCrossLineSimilarity(cueClean, origEn[j - 1], cueClean, origRom[j - 1]);
                        if (likelyDialogue && sim < 0.48) sim -= 0.40;
                        if (isQuotedSong[i - 1] && sim > 0.12) sim += 0.08;

                        for (int k = 0; k < j; k++)
                        {
                            int step = j - k;
                            double gapPen = step == 1 ? 0.0
                                : longPause ? Math.Min(0.18, 0.02 * step)
                                : (step <= 3 ? 0.16 * (step - 1) : 0.60 + 0.025 * step);
                            double cand = dp[i - 1, k] + sim * 2.35 - gapPen;
                            if (cand > best)
                            {
                                best = cand;
                                bestPrev = k;
                            }
                        }

                        // Merge consecutive YouTube cues onto one multi-clause original line
                        double mergeCand = dp[i - 1, j] + sim * 1.35 - 0.25;
                        if (mergeCand > best)
                        {
                            best = mergeCand;
                            bestPrev = j;
                        }
                    }

                    dp[i, j] = best;
                    parent[i, j] = bestPrev;
                }
            }

            int endJ = 0;
            for (int j = 1; j <= m; j++)
            {
                if (dp[n, j] > dp[n, endJ]) endJ = j;
            }

            int[] matched = new int[n];
            for (int i = 0; i < n; i++) matched[i] = -1;

            int curJ = endJ;
            for (int i = n; i >= 1; i--)
            {
                int prevJ = parent[i, curJ];
                if (curJ > 0 && prevJ != curJ)
                {
                    matched[i - 1] = curJ - 1;
                }
                else if (curJ > 0 && !inSponsorAd[i - 1])
                {
                    string cueClean = StripOuterQuotes(ytCues[i - 1].Text);
                    double sim = ComputeCrossLineSimilarity(cueClean, origEn[curJ - 1], cueClean, origRom[curJ - 1]);
                    if (sim >= 0.22) matched[i - 1] = curJ - 1;
                }
                curJ = prevJ;
            }

            var lines = new List<LyricLine>();
            int prevMappedIdx = -1;
            for (int i = 0; i < n; i++)
            {
                int idx = matched[i];
                if (idx < 0)
                {
                    // Skip dialogue/sponsor/outro cues cleanly
                    if (inSponsorAd[i] || inOfftopic[i]) continue;
                    // If English phrase directly (e.g. an ad-lib inside song), keep only if no surrounding line merges it
                    continue;
                }

                long startMs = ytCues[i].Start;
                long endMs = ytCues[i].End;
                if (i + 1 < n && ytCues[i + 1].Start > startMs)
                {
                    endMs = Math.Min(Math.Max(endMs, startMs + 2800), ytCues[i + 1].Start);
                }
                if (endMs - startMs > 7000) endMs = startMs + 6000;
                if (endMs <= startMs + 350) endMs = startMs + 1800;

                if (idx == prevMappedIdx && lines.Count > 0)
                {
                    var last = lines[lines.Count - 1];
                    long combinedEnd = Math.Max(last.EndMs, Math.Min(last.StartMs + 7500, endMs));
                    lines[lines.Count - 1] = MakeLine(last.StartMs, combinedEnd, origRom[idx]);
                }
                else
                {
                    lines.Add(MakeLine(startMs, endMs, origRom[idx]));
                    prevMappedIdx = idx;
                }
            }

            if (lines.Count < 3)
            {
                // Safety fallback: never return nearly-empty lyrics if alignment rejected too much
                return BuildFromCleanedCues(FilterNonLyricSponsorCues(ytCues, sbSegments), durationMs, "YouTube");
            }

            return new LyricsData
            {
                Lines = lines,
                IsSynced = true,
                Source = "YouTube+Original",
                MatchedDurationSec = durationMs > 0 ? (int)Math.Round(durationMs / 1000.0) : 0
            };
        }

        /// <summary>
        /// Calibrates synced LRC timestamps against YouTube cues using Romanized/phonetic line matching
        /// (handles both small MV logo shifts and +75s acting/dialogue intros like 295 MV, or minus shifts).
        /// </summary>
        private static async Task<bool> CalibrateLrcWithCuesAsync(
            LyricsData lrc, List<(long Start, long End, string Text)> ytCues,
            List<SkipSegment> sbSegments, long durationMs, bool cuesAreTranslatedEnglish)
        {
            if (lrc == null || lrc.Lines.Count < 3 || ytCues == null || ytCues.Count < 3) return false;

            int lrcLimit = Math.Min(45, lrc.Lines.Count);
            int ytLimit = Math.Min(65, ytCues.Count);

            var lrcTexts = new List<string>(lrcLimit);
            for (int j = 0; j < lrcLimit; j++) lrcTexts.Add(lrc.Lines[j].Text);

            var ytTexts = new List<string>(ytLimit);
            for (int i = 0; i < ytLimit; i++) ytTexts.Add(StripOuterQuotes(ytCues[i].Text));

            string[] lrcComp = cuesAreTranslatedEnglish
                ? await BatchTranslateAsync(lrcTexts, "t")
                : await BatchTranslateAsync(lrcTexts, "rm");
            for (int j = 0; j < lrcLimit; j++)
            {
                lrcComp[j] = CleanRomanAscii(!string.IsNullOrWhiteSpace(lrcComp[j]) ? lrcComp[j] : PhoneticIndicToLatin(lrcTexts[j]));
            }

            string[] ytComp = cuesAreTranslatedEnglish
                ? ytTexts.ToArray()
                : await BatchTranslateAsync(ytTexts, "rm");
            for (int i = 0; i < ytLimit; i++)
            {
                ytComp[i] = CleanRomanAscii(!string.IsNullOrWhiteSpace(ytComp[i]) ? ytComp[i] : PhoneticIndicToLatin(ytTexts[i]));
            }

            var candidateDeltas = new List<(long Delta, double Weight)>();
            for (int i = 0; i < ytLimit; i++)
            {
                long mid = (ytCues[i].Start + ytCues[i].End) / 2;
                if (OverlapsCategory(mid, sbSegments, true, true)) continue;
                if (string.IsNullOrWhiteSpace(ytComp[i]) || ytComp[i].Length < 5) continue;

                for (int j = 0; j < lrcLimit; j++)
                {
                    if (string.IsNullOrWhiteSpace(lrcComp[j]) || lrcComp[j].Length < 5) continue;
                    double sim = ComputeCrossLineSimilarity(ytComp[i], lrcComp[j], ytComp[i], lrcComp[j]);
                    if (sim < 0.34 && !cuesAreTranslatedEnglish)
                    {
                        sim = Math.Max(sim, ComputePhoneticSimilarity(ytComp[i], lrcComp[j]));
                    }
                    if (sim >= 0.34)
                    {
                        long d = ytCues[i].Start - lrc.Lines[j].StartMs;
                        if (Math.Abs(d) <= 140000)
                        {
                            candidateDeltas.Add((d, sim));
                        }
                    }
                }
            }

            if (candidateDeltas.Count >= 2)
            {
                // Cluster deltas within +-2500ms windows
                double bestClusterScore = 0;
                int bestClusterCount = 0;
                long bestMedianDelta = 0;

                foreach (var anchor in candidateDeltas)
                {
                    var group = new List<long>();
                    double wSum = 0;
                    foreach (var cand in candidateDeltas)
                    {
                        if (Math.Abs(cand.Delta - anchor.Delta) <= 2500)
                        {
                            group.Add(cand.Delta);
                            wSum += cand.Weight;
                        }
                    }
                    if (wSum > bestClusterScore)
                    {
                        bestClusterScore = wSum;
                        bestClusterCount = group.Count;
                        group.Sort();
                        bestMedianDelta = group[group.Count / 2];
                    }
                }

                if (bestClusterCount >= 2 && bestClusterScore >= 0.85)
                {
                    if (Math.Abs(bestMedianDelta) >= 900)
                    {
                        ShiftLyrics(lrc, bestMedianDelta, durationMs);
                    }
                    return true;
                }
            }

            // Special fallback for same/shorter MV edits with wrong LRC intro silence (e.g. LRC starts at 38.75s,
            // while YouTube proves singing is already active from 0s with NO SponsorBlock non-music intro!)
            int videoDurSec = durationMs > 0 ? (int)Math.Round(durationMs / 1000.0) : 0;
            if (videoDurSec > 0 && lrc.MatchedDurationSec > 0 && Math.Abs(videoDurSec - lrc.MatchedDurationSec) <= 10)
            {
                long sbIntro = ComputeIntroNonMusicMs(sbSegments);
                long ytFirstVocal = ytCues[0].Start;
                long lrcFirst = lrc.Lines[0].StartMs;
                if (sbIntro == 0 && ytFirstVocal <= 5000 && lrcFirst >= 20000)
                {
                    int earlyCues = 0;
                    foreach (var c in ytCues)
                    {
                        if (c.Start < lrcFirst - 4000) earlyCues++;
                    }
                    if (earlyCues >= 2)
                    {
                        ShiftLyrics(lrc, ytFirstVocal - lrcFirst, durationMs);
                    }
                }
                return true;
            }

            return false;
        }

        private static void ShiftLyrics(LyricsData lrc, long deltaMs, long durationMs)
        {
            if (lrc == null || deltaMs == 0) return;
            var kept = new List<LyricLine>(lrc.Lines.Count);
            foreach (var line in lrc.Lines)
            {
                long ns = line.StartMs + deltaMs;
                long ne = line.EndMs + deltaMs;
                if (ne <= 200) continue;
                if (durationMs > 0 && ns > durationMs - 400) continue;
                ns = Math.Max(0, ns);
                ne = Math.Max(ns + 400, ne);
                if (durationMs > 0 && ne > durationMs) ne = durationMs;

                line.StartMs = ns;
                line.EndMs = ne;
                if (line.Words != null)
                {
                    foreach (var w in line.Words)
                    {
                        w.StartMs = Math.Max(ns, w.StartMs + deltaMs);
                        w.EndMs = Math.Min(ne, Math.Max(w.StartMs + 100, w.EndMs + deltaMs));
                    }
                }
                kept.Add(line);
            }
            if (kept.Count > 0) lrc.Lines = kept;
        }

        private static readonly string[] TranslateClients = { "dict-chrome-ex", "at", "gtx" };
        private const string BrowserUa = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36";

        private static async Task<string[]> BatchTranslateAsync(List<string> lines, string dt)
        {
            var (rom, en) = await BatchTranslateBothAsync(lines);
            return dt == "rm" ? rom : en;
        }

        private static async Task<(string[] Rom, string[] En)> BatchTranslateBothAsync(List<string> lines)
        {
            var romOut = new string[lines.Count];
            var enOut = new string[lines.Count];
            var targetIdx = new List<int>();
            for (int i = 0; i < lines.Count; i++)
            {
                if (ContainsNonLatinLetters(lines[i]))
                {
                    targetIdx.Add(i);
                }
                else
                {
                    romOut[i] = lines[i];
                    enOut[i] = lines[i];
                }
            }
            if (targetIdx.Count == 0) return (romOut, enOut);

            const int ChunkSize = 35;
            bool aborted = false;
            for (int start = 0; start < targetIdx.Count && !aborted; start += ChunkSize)
            {
                int count = Math.Min(ChunkSize, targetIdx.Count - start);
                var subIdx = targetIdx.GetRange(start, count);
                aborted = await FillBatchBothSliceAsync(lines, subIdx, romOut, enOut, depth: 0);
            }
            return (romOut, enOut);
        }

        private static async Task<bool> FillBatchBothSliceAsync(
            List<string> lines, List<int> indices, string[] romOut, string[] enOut, int depth)
        {
            var sb = new StringBuilder();
            for (int k = 0; k < indices.Count; k++)
            {
                if (k > 0) sb.Append('\n');
                sb.Append(lines[indices[k]]);
            }

            bool rateLimited = false;
            try
            {
                var res = await FetchGoogleBothAsync(sb.ToString());
                rateLimited = res.RateLimited;
                if (!rateLimited && !string.IsNullOrEmpty(res.Rom))
                {
                    string[] rmSplit = res.Rom.Replace("\r\n", "\n").Split('\n');
                    string[] enSplit = (res.En ?? "").Replace("\r\n", "\n").Split('\n');
                    if (rmSplit.Length == indices.Count)
                    {
                        bool allGood = true;
                        for (int k = 0; k < indices.Count; k++)
                        {
                            if (!HasMeaningfulLetters(rmSplit[k].Trim(), lines[indices[k]]))
                            {
                                allGood = false;
                                break;
                            }
                        }
                        if (allGood)
                        {
                            for (int k = 0; k < indices.Count; k++)
                            {
                                romOut[indices[k]] = rmSplit[k].Trim();
                                if (enSplit.Length == indices.Count && !string.IsNullOrWhiteSpace(enSplit[k]))
                                {
                                    enOut[indices[k]] = enSplit[k].Trim();
                                }
                            }
                            return false;
                        }
                    }
                }
            }
            catch { }

            if (rateLimited) return true; // Do NOT hammer endpoint when rate-limited; use local phonetic fallback immediately

            if (indices.Count > 6 && depth < 2)
            {
                int half = indices.Count / 2;
                if (await FillBatchBothSliceAsync(lines, indices.GetRange(0, half), romOut, enOut, depth + 1)) return true;
                if (await FillBatchBothSliceAsync(lines, indices.GetRange(half, indices.Count - half), romOut, enOut, depth + 1)) return true;
            }
            return false;
        }

        private static bool HasMeaningfulLetters(string cand, string orig)
        {
            if (string.IsNullOrWhiteSpace(cand)) return false;
            int candLet = 0, origLet = 0;
            foreach (char c in cand) if (char.IsLetterOrDigit(c)) candLet++;
            foreach (char c in orig ?? "") if (char.IsLetterOrDigit(c)) origLet++;
            return origLet < 3 || candLet >= 2;
        }

        private static async Task<(string Rom, string En, bool RateLimited)> FetchGoogleBothAsync(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return ("", "", false);
            bool saw429 = false;
            foreach (string client in TranslateClients)
            {
                try
                {
                    string url = $"https://translate.googleapis.com/translate_a/single?client={client}&sl=auto&tl=en&dt=rm&dt=t&q=" + Uri.EscapeDataString(text);
                    using (var req = new HttpRequestMessage(HttpMethod.Get, url))
                    {
                        req.Headers.Add("User-Agent", BrowserUa);
                        var resp = await Http.SendAsync(req);
                        if ((int)resp.StatusCode == 429 || (int)resp.StatusCode == 403)
                        {
                            saw429 = true;
                            continue;
                        }
                        if (!resp.IsSuccessStatusCode) continue;

                        object root = Json.Parse(await resp.Content.ReadAsStringAsync());
                        var arr0 = root as List<object>;
                        if (arr0 == null || arr0.Count == 0) continue;
                        var segments = arr0[0] as List<object>;
                        if (segments == null) continue;

                        var rmSb = new StringBuilder();
                        var enSb = new StringBuilder();
                        foreach (object segObj in segments)
                        {
                            var seg = segObj as List<object>;
                            if (seg == null) continue;
                            if (seg.Count >= 4 && seg[3] is string rm && !string.IsNullOrEmpty(rm)) rmSb.Append(rm);
                            if (seg.Count >= 1 && seg[0] is string tr && !string.IsNullOrEmpty(tr)) enSb.Append(tr);
                        }
                        string r = rmSb.ToString();
                        string e = enSb.ToString();
                        if (!string.IsNullOrWhiteSpace(r) || !string.IsNullOrWhiteSpace(e))
                        {
                            return (r, e, false);
                        }
                    }
                }
                catch { }
            }
            return (null, null, saw429);
        }

        private static double ComputeCrossLineSimilarity(string aEn, string bEn, string aRom, string bRom)
        {
            var ta = ContentTokens(aEn);
            var tb = ContentTokens(bEn);
            int inter = 0;
            foreach (string w in ta) if (tb.Contains(w)) inter++;
            int union = ta.Count + tb.Count - inter;
            double jaccard = union > 0 ? (double)inter / union : 0.0;

            var ao = ContentTokens(aRom);
            var bo = ContentTokens(bRom);
            int direct = 0;
            foreach (string w in ao) if (bo.Contains(w)) direct++;
            if (direct >= 2 && ao.Count > 0)
            {
                jaccard += 0.45 * ((double)direct / Math.Max(1, Math.Min(ao.Count, bo.Count)));
            }

            string na = NormalizeSimple(aRom);
            string nb = NormalizeSimple(bRom);
            if (na.Length >= 6 && nb.Length >= 6 && (na.Contains(nb) || nb.Contains(na)))
            {
                jaccard += 0.75;
            }
            return jaccard;
        }

        private static double ComputePhoneticSimilarity(string a, string b)
        {
            string sa = ConsonantSkeleton(a);
            string sb = ConsonantSkeleton(b);
            if (sa.Length < 4 || sb.Length < 4) return 0.0;
            var ta = Trigrams(sa);
            var tb = Trigrams(sb);
            int hit = 0;
            foreach (string t in ta) if (tb.Contains(t)) hit++;
            int union = ta.Count + tb.Count - hit;
            return union > 0 ? (double)hit / union : 0.0;
        }

        private static string ConsonantSkeleton(string s)
        {
            string clean = NormalizeSimple(s);
            var sb = new StringBuilder(clean.Length);
            char prev = '\0';
            foreach (char c in clean)
            {
                if (c < 'a' || c > 'z') continue;
                char mapped = c switch
                {
                    'a' or 'e' or 'i' or 'o' or 'u' or 'y' or 'h' => '\0',
                    'w' => 'v',
                    'q' or 'c' => 'k',
                    'z' => 'j',
                    'x' => 's',
                    _ => c
                };
                if (mapped != '\0' && mapped != prev)
                {
                    sb.Append(mapped);
                    prev = mapped;
                }
            }
            return sb.ToString();
        }

        private static HashSet<string> Trigrams(string s)
        {
            var set = new HashSet<string>();
            for (int i = 0; i <= s.Length - 3; i++) set.Add(s.Substring(i, 3));
            return set;
        }

        private static HashSet<string> ContentTokens(string s)
        {
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrEmpty(s)) return set;
            foreach (string w in Regex.Replace(s.ToLowerInvariant(), @"[^a-z0-9\s]", " ").Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                if (w.Length >= 2 && !StopWords.Contains(w)) set.Add(w);
            }
            return set;
        }

        private static string NormalizeSimple(string s)
        {
            return Regex.Replace((s ?? "").ToLowerInvariant(), @"[^a-z0-9\s]", " ").Trim();
        }

        private static async Task<List<SkipSegment>> FetchSponsorSegmentsSafeAsync(string videoId)
        {
            try
            {
                byte[] hash;
                using (var sha = SHA256.Create())
                {
                    hash = sha.ComputeHash(Encoding.UTF8.GetBytes(videoId));
                }
                string prefix = BitConverter.ToString(hash, 0, 2).Replace("-", "").ToLowerInvariant();
                string url = "https://sponsor.ajay.app/api/skipSegments/" + prefix +
                             "?categories=%5B%22sponsor%22,%22selfpromo%22,%22interaction%22,%22intro%22,%22outro%22,%22preview%22,%22music_offtopic%22,%22filler%22%5D";
                var resp = await Http.GetAsync(url);
                if (!resp.IsSuccessStatusCode) return null;
                var list = new List<SkipSegment>();
                var videos = Json.Parse(await resp.Content.ReadAsStringAsync()) as List<object>;
                if (videos == null) return list;
                foreach (object v in videos)
                {
                    if (!string.Equals(Json.Str(v, "videoID"), videoId, StringComparison.Ordinal)) continue;
                    foreach (object seg in Json.Arr(v, "segments") ?? new List<object>())
                    {
                        var pair = Json.Arr(seg, "segment");
                        if (pair == null || pair.Count < 2) continue;
                        list.Add(new SkipSegment
                        {
                            Category = Json.Str(seg, "category"),
                            StartMs = (long)(Convert.ToDouble(pair[0], CultureInfo.InvariantCulture) * 1000.0),
                            EndMs = (long)(Convert.ToDouble(pair[1], CultureInfo.InvariantCulture) * 1000.0),
                        });
                    }
                }
                list.Sort((a, b) => a.StartMs.CompareTo(b.StartMs));
                return list;
            }
            catch { return null; }
        }

        private static bool OverlapsCategory(long ms, List<SkipSegment> segs, bool includeAds, bool includeOfftopic)
        {
            if (segs == null || segs.Count == 0) return false;
            foreach (var s in segs)
            {
                if (ms < s.StartMs || ms > s.EndMs) continue;
                bool isAd = s.Category == "sponsor" || s.Category == "selfpromo" || s.Category == "interaction" || s.Category == "filler";
                bool isOff = s.Category == "music_offtopic" || s.Category == "intro" || s.Category == "outro" || s.Category == "preview";
                if ((includeAds && isAd) || (includeOfftopic && isOff)) return true;
            }
            return false;
        }

        private static long ComputeIntroNonMusicMs(List<SkipSegment> segs)
        {
            if (segs == null) return 0;
            long maxEnd = 0;
            foreach (var s in segs)
            {
                if (s.StartMs <= 3000 && (s.Category == "music_offtopic" || s.Category == "intro" || s.Category == "preview" || s.Category == "sponsor"))
                {
                    if (s.EndMs > maxEnd) maxEnd = s.EndMs;
                }
            }
            return maxEnd;
        }

        private static long ComputeTotalNonMusicMs(List<SkipSegment> segs)
        {
            if (segs == null) return 0;
            long total = 0;
            foreach (var s in segs)
            {
                if (s.Category == "music_offtopic" || s.Category == "intro" || s.Category == "outro" || s.Category == "preview" || s.Category == "sponsor")
                {
                    total += Math.Max(0, s.EndMs - s.StartMs);
                }
            }
            return total;
        }

        private static List<(long Start, long End, string Text)> FilterNonLyricSponsorCues(
            List<(long Start, long End, string Text)> cues, List<SkipSegment> sbSegments)
        {
            if (cues == null || sbSegments == null || sbSegments.Count == 0) return cues;
            var filtered = new List<(long Start, long End, string Text)>(cues.Count);
            foreach (var c in cues)
            {
                long mid = (c.Start + c.End) / 2;
                if (OverlapsCategory(mid, sbSegments, true, true)) continue;
                filtered.Add(c);
            }
            return filtered.Count >= 4 ? filtered : cues;
        }

        private static CaptionTrack PickOriginalManualCaption(
            List<CaptionTrack> tracks, CaptionTrack asrTrack, CaptionTrack manualEn)
        {
            if (tracks == null || tracks.Count == 0) return null;
            var origTagged = tracks.Find(c => !c.Auto && c.Name != null && c.Name.IndexOf("Original", StringComparison.OrdinalIgnoreCase) >= 0);
            if (origTagged != null) return origTagged;

            int manualCount = 0;
            foreach (var t in tracks) if (!t.Auto) manualCount++;

            // Match audio ASR language if available and non-English (never pick translated Chinese/Dutch on English songs!)
            if (asrTrack != null && !string.IsNullOrEmpty(asrTrack.Lang) &&
                !asrTrack.Lang.StartsWith("en", StringComparison.OrdinalIgnoreCase))
            {
                var asrMatch = tracks.Find(c => !c.Auto && c.Lang != null && c.Lang.StartsWith(asrTrack.Lang.Split('-')[0], StringComparison.OrdinalIgnoreCase));
                if (asrMatch != null) return asrMatch;
            }

            // If VEVO / multi-language dub pack (>=4 manual langs including en), do NOT pick zh-HK/nl over en
            if (manualEn != null && manualCount >= 4) return null;
            if (manualEn != null) return null;

            return tracks.Find(c => !c.Auto && c.Lang != null && !c.Lang.StartsWith("en", StringComparison.OrdinalIgnoreCase));
        }

        private static CaptionTrack PickBestAutoTrack(List<CaptionTrack> tracks)
        {
            if (tracks == null || tracks.Count == 0) return null;
            return tracks.Find(c => c.Auto && c.Lang != null && !c.Lang.StartsWith("en", StringComparison.OrdinalIgnoreCase))
                ?? tracks.Find(c => c.Auto);
        }

        private static async Task<List<(long Start, long End, string Text)>> FetchCleanedYouTubeCuesAsync(CaptionTrack track)
        {
            if (track == null || string.IsNullOrEmpty(track.Url)) return null;
            try
            {
                List<CaptionCue> cues = await YouTube.Captions(track.Url, "");
                if (cues == null || cues.Count == 0) return null;

                var cleaned = new List<(long Start, long End, string Text)>();
                string prevTxt = "";
                foreach (CaptionCue cue in cues)
                {
                    string txt = StripHtmlAndNoise((cue.Text ?? "").Replace('\n', ' ').Replace("♪", " ").Replace(">>", " "));
                    if (txt.Length == 0 || NoiseStageRegex.IsMatch(txt) || !Regex.IsMatch(txt, @"[\p{L}0-9]")) continue;
                    if (string.Equals(txt, prevTxt, StringComparison.OrdinalIgnoreCase)) continue;
                    prevTxt = txt;

                    long s = Math.Max(0, cue.StartMs);
                    long e = Math.Max(s + 500, cue.EndMs);
                    cleaned.Add((s, e, txt));
                }
                return cleaned;
            }
            catch (Exception ex)
            {
                LogWarn("YouTube cues fetch error: " + ex.Message);
                return null;
            }
        }

        private static async Task<LyricsData> FetchFromYouTubeCaptionsAsync(CaptionTrack track, long durationMs, string sourceLabel)
        {
            var cleaned = await FetchCleanedYouTubeCuesAsync(track);
            return BuildFromCleanedCues(cleaned, durationMs, sourceLabel);
        }

        private static LyricsData BuildFromCleanedCues(List<(long Start, long End, string Text)> cleaned, long durationMs, string sourceLabel)
        {
            if (cleaned == null || cleaned.Count == 0) return null;

            var grouped = new List<(long Start, long End, string Text)>();
            for (int i = 0; i < cleaned.Count; i++)
            {
                var cur = cleaned[i];
                string curClean = StripOuterQuotes(cur.Text);
                if (string.IsNullOrWhiteSpace(curClean)) continue;

                if (grouped.Count > 0)
                {
                    var last = grouped[grouped.Count - 1];
                    long gap = cur.Start - last.End;
                    int lastWords = last.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length;
                    int curWords = curClean.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length;
                    if (gap <= 350 && lastWords + curWords <= 7 && (cur.End - last.Start) <= 3600)
                    {
                        grouped[grouped.Count - 1] = (last.Start, cur.End, last.Text + " " + curClean);
                        continue;
                    }
                }
                grouped.Add((cur.Start, cur.End, curClean));
            }

            var lines = new List<LyricLine>();
            for (int i = 0; i < grouped.Count; i++)
            {
                long startMs = grouped[i].Start;
                long endMs = grouped[i].End;
                if (i + 1 < grouped.Count && grouped[i + 1].Start > startMs)
                {
                    endMs = Math.Min(Math.Max(endMs, startMs + 2800), grouped[i + 1].Start);
                }
                if (endMs - startMs > 7000) endMs = startMs + 6000;
                if (endMs <= startMs + 350) endMs = startMs + 1800;
                lines.Add(MakeLine(startMs, endMs, grouped[i].Text));
            }

            int durSec = durationMs > 0 ? (int)Math.Round(durationMs / 1000.0) : 0;
            return new LyricsData
            {
                Lines = lines,
                IsSynced = true,
                Source = sourceLabel,
                MatchedDurationSec = durSec
            };
        }

        private sealed class LrcLibBundle
        {
            public LyricsData ExactSynced;
            public LyricsData AnySynced;
            public LyricsData BestPlain;
        }

        private static async Task<LrcLibBundle> FetchLrcLibBundleAsync(CleanMeta meta, int durSec, long durationMs)
        {
            var bundle = new LrcLibBundle();
            if (string.IsNullOrWhiteSpace(meta.Title)) return bundle;

            string primaryTitle = !string.IsNullOrWhiteSpace(meta.NoColonTitle) ? meta.NoColonTitle : meta.Title;

            // 1. Fast exact /api/get when artist & duration are known
            if (!string.IsNullOrWhiteSpace(meta.Artist) && durSec > 0)
            {
                try
                {
                    string getUrl = "https://lrclib.net/api/get?track_name=" + Uri.EscapeDataString(meta.BareNoColon) +
                                    "&artist_name=" + Uri.EscapeDataString(meta.Artist) +
                                    "&duration=" + durSec;
                    var exactRes = await Http.GetAsync(getUrl);
                    if (exactRes.IsSuccessStatusCode)
                    {
                        object obj = Json.Parse(await exactRes.Content.ReadAsStringAsync());
                        int recDur = (int)Json.Num(obj, "duration", durSec);
                        if (recDur == 0 || Math.Abs(recDur - durSec) <= 8)
                        {
                            var parsed = ParseLrcLibRecord(obj, durationMs, recDur);
                            if (parsed != null && parsed.Lines.Count > 0 && parsed.IsSynced)
                            {
                                bundle.ExactSynced = parsed;
                                bundle.AnySynced = parsed;
                                return bundle;
                            }
                        }
                    }
                }
                catch { }
            }

            // 2. Single-pass ranked /api/search capped at <= 4 high-signal queries
            var queries = new List<string>();
            void AddQ(string q)
            {
                string c = (q ?? "").Trim();
                if (c.Length >= 2 && !queries.Contains(c) && queries.Count < 4) queries.Add(c);
            }

            if (!string.IsNullOrWhiteSpace(meta.Artist)) AddQ(meta.Artist + " " + meta.BareNoColon);
            AddQ(meta.BareNoColon);
            AddQ(primaryTitle);
            string hindiAlt = Regex.Replace(meta.BareNoColon, @"(?i)jaye\b", "jaaye");
            hindiAlt = Regex.Replace(hindiAlt, @"(?i)paye\b", "paaye");
            AddQ(hindiAlt);
            foreach (string ea in meta.ExtraArtists) AddQ(ea + " " + meta.BareNoColon);

            object bestExact = null; int bestExactScore = int.MinValue;
            object bestAnySynced = null; int bestAnySyncedScore = int.MinValue;
            object bestPlain = null; int bestPlainScore = int.MinValue;

            string bareCompare = NormalizeSimple(!string.IsNullOrWhiteSpace(meta.BareNoColon) ? meta.BareNoColon : meta.BareTitle);

            foreach (string q in queries)
            {
                try
                {
                    string searchUrl = "https://lrclib.net/api/search?q=" + Uri.EscapeDataString(q);
                    var sRes = await Http.GetAsync(searchUrl);
                    if (!sRes.IsSuccessStatusCode) continue;
                    var arr = Json.Parse(await sRes.Content.ReadAsStringAsync()) as List<object>;
                    if (arr == null || arr.Count == 0) continue;

                    foreach (object candidate in arr)
                    {
                        string synced = Json.Str(candidate, "syncedLyrics");
                        string plain = Json.Str(candidate, "plainLyrics");
                        bool hasSynced = !string.IsNullOrWhiteSpace(synced);
                        bool hasPlain = !string.IsNullOrWhiteSpace(plain);
                        if (!hasSynced && !hasPlain) continue;

                        int cDur = (int)Json.Num(candidate, "duration", 0);
                        int metaScore = 0;
                        string cTitle = NormalizeSimple(Json.Str(candidate, "trackName"));
                        string cArtist = Json.Str(candidate, "artistName");

                        if (!string.IsNullOrEmpty(bareCompare) && !string.IsNullOrEmpty(cTitle))
                        {
                            if (cTitle == bareCompare) metaScore += 160;
                            else if (cTitle.Contains(bareCompare) || bareCompare.Contains(cTitle)) metaScore += 100;
                        }
                        if (!string.IsNullOrEmpty(meta.Artist) && !string.IsNullOrEmpty(cArtist) &&
                            cArtist.IndexOf(meta.Artist, StringComparison.OrdinalIgnoreCase) >= 0) metaScore += 90;
                        foreach (string ea in meta.ExtraArtists)
                        {
                            if (!string.IsNullOrEmpty(cArtist) && cArtist.IndexOf(ea, StringComparison.OrdinalIgnoreCase) >= 0)
                            {
                                metaScore += 80;
                                break;
                            }
                        }

                        if (hasSynced)
                        {
                            int durBonus = 0;
                            if (durSec > 0 && cDur > 0)
                            {
                                int diff = Math.Abs(cDur - durSec);
                                if (diff <= 2) durBonus = 500;
                                else if (diff <= 5) durBonus = 360;
                                else if (diff <= 10) durBonus = 180;
                                else if (diff <= 45) durBonus = 50;
                            }
                            int latinBonus = !ContainsNonLatinLetters(synced) ? 40 : 0;
                            int anyScore = 1000 + metaScore + durBonus + latinBonus;
                            if (anyScore > bestAnySyncedScore)
                            {
                                bestAnySyncedScore = anyScore;
                                bestAnySynced = candidate;
                            }

                            if (durSec == 0 || cDur == 0 || Math.Abs(cDur - durSec) <= 10)
                            {
                                if (anyScore > bestExactScore)
                                {
                                    bestExactScore = anyScore;
                                    bestExact = candidate;
                                }
                            }
                        }

                        int plainScore = 100 + metaScore + (durSec > 0 && cDur > 0 && Math.Abs(cDur - durSec) <= 10 ? 200 : 0);
                        if (plainScore > bestPlainScore)
                        {
                            bestPlainScore = plainScore;
                            bestPlain = candidate;
                        }
                    }

                    if (bestExactScore >= 1450) break;
                }
                catch { }
            }

            if (bestExact != null)
            {
                int recDur = (int)Json.Num(bestExact, "duration", durSec);
                bundle.ExactSynced = ParseLrcLibRecord(bestExact, durationMs, recDur);
            }
            if (bestAnySynced != null && bestAnySyncedScore >= 1120)
            {
                if (bestAnySynced == bestExact) bundle.AnySynced = bundle.ExactSynced;
                else
                {
                    int recDur = (int)Json.Num(bestAnySynced, "duration", durSec);
                    bundle.AnySynced = ParseLrcLibRecord(bestAnySynced, durationMs, recDur);
                }
            }
            if (bestPlain != null)
            {
                int recDur = (int)Json.Num(bestPlain, "duration", durSec);
                bundle.BestPlain = ParseLrcLibRecord(bestPlain, durationMs, recDur);
            }
            return bundle;
        }

        private static LyricsData ParseLrcLibRecord(object obj, long durationMs, int matchedDurSec)
        {
            if (obj == null) return null;
            string synced = Json.Str(obj, "syncedLyrics");
            if (!string.IsNullOrWhiteSpace(synced))
            {
                var lines = ParseLrc(synced, durationMs);
                if (lines.Count > 0)
                {
                    return new LyricsData
                    {
                        Lines = lines,
                        IsSynced = true,
                        Source = "LRCLIB",
                        MatchedDurationSec = matchedDurSec
                    };
                }
            }
            string plain = Json.Str(obj, "plainLyrics");
            if (!string.IsNullOrWhiteSpace(plain))
            {
                return BuildAlignedPlainLyrics(plain, durationMs, null, null, "LRCLIB");
            }
            return null;
        }

        private static List<LyricLine> ParseLrc(string rawLrc, long durationMs)
        {
            var rawLines = new List<(long Ms, string Text)>();
            foreach (string rawLine in rawLrc.Replace("\r\n", "\n").Split('\n'))
            {
                var matches = LrcTagRegex.Matches(rawLine);
                if (matches.Count == 0) continue;

                string text = StripHtmlAndNoise(LrcTagRegex.Replace(rawLine, ""));
                foreach (Match m in matches)
                {
                    int min = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
                    int sec = int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
                    int ms = 0;
                    if (m.Groups[3].Success)
                    {
                        string frac = m.Groups[3].Value;
                        if (frac.Length == 1) ms = int.Parse(frac, CultureInfo.InvariantCulture) * 100;
                        else if (frac.Length == 2) ms = int.Parse(frac, CultureInfo.InvariantCulture) * 10;
                        else ms = int.Parse(frac.Substring(0, 3), CultureInfo.InvariantCulture);
                    }
                    long totalMs = min * 60000L + sec * 1000L + ms;
                    rawLines.Add((totalMs, text));
                }
            }

            rawLines.Sort((a, b) => a.Ms.CompareTo(b.Ms));
            var result = new List<LyricLine>();
            long fallbackDur = durationMs > 0 ? durationMs : (rawLines.Count > 0 ? rawLines[rawLines.Count - 1].Ms + 5000 : 210000);

            for (int i = 0; i < rawLines.Count; i++)
            {
                string txt = rawLines[i].Text;
                if (string.IsNullOrWhiteSpace(txt)) continue;
                long startMs = rawLines[i].Ms;
                long endMs = (i + 1 < rawLines.Count) ? rawLines[i + 1].Ms : Math.Max(startMs + 4000, fallbackDur);
                if (endMs - startMs > 8000) endMs = startMs + 6500;
                if (endMs <= startMs + 350) endMs = startMs + 2200;
                result.Add(MakeLine(startMs, endMs, txt));
            }
            return result;
        }

        private static async Task<string> FetchFromLyricsOvhAsync(CleanMeta meta)
        {
            var artistTry = new List<string>();
            if (!string.IsNullOrWhiteSpace(meta.Artist)) artistTry.Add(meta.Artist);
            foreach (string ea in meta.ExtraArtists) if (!artistTry.Contains(ea)) artistTry.Add(ea);

            var titleTry = new List<string>();
            foreach (string t in new[] { meta.BareNoColon, meta.NoColonTitle, meta.BareTitle, meta.Title })
            {
                if (!string.IsNullOrWhiteSpace(t) && !titleTry.Contains(t)) titleTry.Add(t);
            }

            foreach (string a in artistTry)
            {
                foreach (string t in titleTry)
                {
                    try
                    {
                        string u = "https://api.lyrics.ovh/v1/" + Uri.EscapeDataString(a) + "/" + Uri.EscapeDataString(t);
                        var resp = await Http.GetAsync(u);
                        if (!resp.IsSuccessStatusCode) continue;
                        object obj = Json.Parse(await resp.Content.ReadAsStringAsync());
                        string lyr = Json.Str(obj, "lyrics");
                        if (!string.IsNullOrWhiteSpace(lyr)) return lyr;
                    }
                    catch { }
                }
            }
            return null;
        }

        private static LyricsData BuildAlignedPlainLyrics(
            string plainText, long durationMs,
            List<(long Start, long End, string Text)> asrCues,
            List<SkipSegment> sbSegments, string source)
        {
            var raw = new List<string>();
            foreach (string line in plainText.Replace("\r\n", "\n").Split('\n'))
            {
                string s = StripHtmlAndNoise(line);
                if (s.Length == 0 || (s.StartsWith("[") && s.EndsWith("]")) || NoiseStageRegex.IsMatch(s)) continue;
                raw.Add(s);
            }
            var data = new LyricsData
            {
                IsSynced = (asrCues != null && asrCues.Count >= 4),
                Source = source,
                MatchedDurationSec = durationMs > 0 ? (int)Math.Round(durationMs / 1000.0) : 0
            };
            if (raw.Count == 0) return data;

            var vocalWindows = new List<(long Start, long End)>();
            if (asrCues != null && asrCues.Count >= 3)
            {
                foreach (var c in asrCues)
                {
                    long mid = (c.Start + c.End) / 2;
                    if (OverlapsCategory(mid, sbSegments, true, true)) continue;

                    if (vocalWindows.Count > 0 && (c.Start - vocalWindows[vocalWindows.Count - 1].End) <= 4500)
                    {
                        var last = vocalWindows[vocalWindows.Count - 1];
                        vocalWindows[vocalWindows.Count - 1] = (last.Start, Math.Max(last.End, c.End));
                    }
                    else
                    {
                        vocalWindows.Add((c.Start, c.End));
                    }
                }
            }

            if (vocalWindows.Count == 0)
            {
                long total = durationMs > 15000 ? durationMs : Math.Max(60000, raw.Count * 3500L);
                long sbStart = ComputeIntroNonMusicMs(sbSegments);
                long startAt = Math.Max(sbStart, (long)(total * 0.05));
                long endAt = (long)(total * 0.94);
                if (sbSegments != null)
                {
                    foreach (var s in sbSegments)
                    {
                        if (s.Category == "outro" || s.Category == "music_offtopic")
                        {
                            if (s.StartMs > total * 0.65 && s.StartMs < endAt) endAt = s.StartMs;
                        }
                    }
                }
                if (endAt <= startAt + 10000) endAt = total - 2000;
                vocalWindows.Add((startAt, Math.Max(startAt + 5000, endAt)));
            }

            long totalVocalMs = 0;
            foreach (var vw in vocalWindows) totalVocalMs += Math.Max(1000, vw.End - vw.Start);

            int totalChars = 0;
            foreach (string s in raw) totalChars += Math.Max(6, s.Length);

            int wIdx = 0;
            long cursorInWin = vocalWindows[0].Start;
            for (int i = 0; i < raw.Count; i++)
            {
                int ch = Math.Max(6, raw[i].Length);
                long wantSpan = (long)Math.Max(1100.0, (double)totalVocalMs * ch / Math.Max(1, totalChars));
                while (wIdx + 1 < vocalWindows.Count && cursorInWin >= vocalWindows[wIdx].End - 400)
                {
                    wIdx++;
                    cursorInWin = vocalWindows[wIdx].Start;
                }

                long winEnd = vocalWindows[wIdx].End;
                long startMs = cursorInWin;
                long endMs = (i == raw.Count - 1) ? winEnd : Math.Min(winEnd, startMs + wantSpan);
                if (endMs <= startMs + 500) endMs = startMs + 1400;

                data.Lines.Add(MakeLine(startMs, endMs, raw[i]));
                cursorInWin = endMs;
            }
            return data;
        }

        private static string StripHtmlAndNoise(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return "";
            string s = WebUtility.HtmlDecode(text);
            s = Regex.Replace(s, @"<[^>]+>", " ");
            s = Regex.Replace(s, @"\[[^\]]+\]", " ");
            s = Regex.Replace(s, @"(?i)\(\s*(?:(?:upbeat\s+)?music(?:\s+playing)?|instrumental|singing|applause|laughter|cheering)\s*\)", " ");
            return Regex.Replace(s, @"\s+", " ").Trim();
        }

        private static string StripOuterQuotes(string text)
        {
            string s = (text ?? "").Trim();
            while (s.Length >= 2 &&
                   ((s.StartsWith("\"") && s.EndsWith("\"")) ||
                    (s.StartsWith("“") && s.EndsWith("”")) ||
                    (s.StartsWith("'") && s.EndsWith("'"))))
            {
                s = s.Substring(1, s.Length - 2).Trim();
            }
            return s;
        }

        private static LyricLine MakeLine(long startMs, long endMs, string text)
        {
            string clean = StripHtmlAndNoise(text);
            string[] rawWords = clean.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var words = new LyricWord[rawWords.Length];

            if (rawWords.Length > 0)
            {
                long gapMs = Math.Max(450, endMs - startMs);
                double[] weights = new double[rawWords.Length];
                double totalW = 0;
                int totalVowels = 0;
                int maxIdx = 0;
                double maxScore = -1;

                for (int i = 0; i < rawWords.Length; i++)
                {
                    string w = rawWords[i];
                    int vowels = Math.Max(1, VowelRegex.Matches(w).Count);
                    totalVowels += vowels;
                    weights[i] = 0.6 * vowels + 0.4 * (w.Length / 3.0);
                    totalW += weights[i];

                    double emp = w.Length + (i == rawWords.Length - 1 ? 3.0 : 0) + (w.EndsWith("!") || w.EndsWith("?") ? 4.0 : 0);
                    if (emp > maxScore)
                    {
                        maxScore = emp;
                        maxIdx = i;
                    }
                }
                if (totalW <= 0) totalW = 1.0;

                long naturalVocalMs = Math.Max(650, rawWords.Length * 380L + totalVowels * 85L);
                long activeSpan = Math.Min(Math.Max(380, gapMs - 120), naturalVocalMs);

                double cur = startMs;
                for (int i = 0; i < rawWords.Length; i++)
                {
                    double dur = Math.Max(110.0, (weights[i] / totalW) * activeSpan);
                    long wStart = (long)Math.Round(cur);
                    long wEnd = (i == rawWords.Length - 1) ? endMs : (long)Math.Round(cur + dur);
                    if (wEnd <= wStart) wEnd = wStart + 120;
                    words[i] = new LyricWord
                    {
                        Text = rawWords[i],
                        StartMs = wStart,
                        EndMs = wEnd,
                        IsEmphasis = (i == maxIdx && rawWords.Length >= 2)
                    };
                    cur += dur;
                }
            }

            return new LyricLine
            {
                StartMs = startMs,
                EndMs = endMs,
                Text = clean,
                Words = words
            };
        }

        private static async Task EnsureRomanizedAsync(LyricsData data)
        {
            if (data == null || data.Lines.Count == 0) return;

            var origTexts = new List<string>(data.Lines.Count);
            bool anyNonLatin = false;
            foreach (var ln in data.Lines)
            {
                origTexts.Add(ln.Text ?? "");
                if (ContainsNonLatinLetters(ln.Text)) anyNonLatin = true;
            }
            if (!anyNonLatin) return;

            string[] romTexts = await BatchTranslateAsync(origTexts, "rm");
            for (int i = 0; i < data.Lines.Count; i++)
            {
                if (!ContainsNonLatinLetters(data.Lines[i].Text)) continue;
                string raw = !string.IsNullOrWhiteSpace(romTexts[i]) ? romTexts[i] : PhoneticIndicToLatin(data.Lines[i].Text);
                string ascii = CleanRomanAscii(raw);
                if (string.IsNullOrWhiteSpace(ascii)) ascii = PhoneticIndicToLatin(data.Lines[i].Text);
                if (!string.IsNullOrWhiteSpace(ascii))
                {
                    data.Lines[i] = MakeLine(data.Lines[i].StartMs, data.Lines[i].EndMs, ascii);
                }
            }
        }

        private static string CleanRomanAscii(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return "";
            // Replace composed palatal/retroflex chars BEFORE FormD strips diacritics!
            string pre = s
                .Replace("ś", "sh").Replace("ṣ", "sh")
                .Replace("Ś", "Sh").Replace("Ṣ", "Sh")
                .Replace("ṇ", "n").Replace("ñ", "n").Replace("ṅ", "n")
                .Replace("Ṇ", "N").Replace("Ñ", "N").Replace("Ṅ", "N")
                .Replace("ḍ", "d").Replace("Ḍ", "D")
                .Replace("ṭ", "t").Replace("Ṭ", "T")
                .Replace("ṛ", "r").Replace("Ṛ", "R")
                .Replace("ḷ", "l").Replace("Ḷ", "L")
                .Replace("ḻ", "l").Replace("Ḻ", "L")
                .Replace("ṁ", "n").Replace("ṃ", "n")
                .Replace("Ṁ", "N").Replace("Ṃ", "N");
            // Remove stray apostrophes Google inserts between transliterated Punjabi/Hindi vowels (e.g. meri'an -> merian)
            pre = Regex.Replace(pre, @"(?i)([aeiouīūēōā])['’‘]([aeiouīūēōāṁṃn])", "$1$2");

            string norm = pre.Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder(norm.Length);
            foreach (char ch in norm)
            {
                UnicodeCategory cat = CharUnicodeInfo.GetUnicodeCategory(ch);
                if (cat == UnicodeCategory.NonSpacingMark) continue;
                if (ch == '’' || ch == '‘' || ch == 'ʼ') sb.Append('\'');
                else if (ch <= 0x007F) sb.Append(ch);
            }
            return Regex.Replace(sb.ToString(), @"\s+", " ").Trim();
        }

        private static string PhoneticIndicToLatin(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;
            if (!ContainsNonLatinLetters(text)) return CleanRomanAscii(text);

            var sb = new StringBuilder(text.Length * 2);
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c <= 0x007F) { sb.Append(c); continue; }
                // Normalize Gurmukhi (0x0A00..0x0A7F) or Bengali (0x0980..0x09FF) onto Devanagari block offsets
                int code = (c >= 0x0A00 && c <= 0x0A7F) ? (c - 0x0100)
                         : (c >= 0x0980 && c <= 0x09FF) ? (c - 0x0080)
                         : c;
                string cons = MapDevanagariConsonant(code);
                if (cons != null)
                {
                    sb.Append(cons);
                    int next = (i + 1 < text.Length) ? text[i + 1] : 0;
                    int nextNorm = (next >= 0x0A00 && next <= 0x0A7F) ? (next - 0x0100)
                                 : (next >= 0x0980 && next <= 0x09FF) ? (next - 0x0080)
                                 : next;
                    if (nextNorm == 0x094D) { i++; continue; }
                    string matra = MapDevanagariMatra(nextNorm);
                    if (matra != null) { sb.Append(matra); i++; }
                    else if (i + 1 < text.Length && !char.IsWhiteSpace(text[i + 1])) sb.Append('a');
                    continue;
                }
                string vowel = MapDevanagariVowel(code);
                if (vowel != null) sb.Append(vowel);
            }
            return Regex.Replace(sb.ToString(), @"\s+", " ").Trim();
        }

        private static string MapDevanagariConsonant(int c) => c switch
        {
            0x0915 or 0x0958 => "k",
            0x0916 or 0x0959 => "kh",
            0x0917 or 0x095A => "g",
            0x0918 => "gh",
            0x091A => "ch",
            0x091B => "chh",
            0x091C => "j",
            0x095B => "z",
            0x091D => "jh",
            0x091F or 0x0924 => "t",
            0x0920 or 0x0925 => "th",
            0x0921 or 0x0926 => "d",
            0x0922 or 0x0927 => "dh",
            0x095C => "r",
            0x095D => "rh",
            0x0923 or 0x0928 => "n",
            0x092A => "p",
            0x092B => "ph",
            0x095E => "f",
            0x092C => "b",
            0x092D => "bh",
            0x092E => "m",
            0x092F or 0x095F => "y",
            0x0930 => "r",
            0x0932 => "l",
            0x0935 => "v",
            0x0936 or 0x0937 => "sh",
            0x0938 => "s",
            0x0939 => "h",
            _ => null
        };

        private static string MapDevanagariMatra(int c) => c switch
        {
            0x093E => "aa",
            0x093F => "i",
            0x0940 => "ee",
            0x0941 => "u",
            0x0942 => "oo",
            0x0947 or 0x0948 => "e",
            0x094B => "o",
            0x094C => "au",
            0x0902 or 0x0901 or 0x0903 => "n",
            0x093C => "",
            _ => null
        };

        private static string MapDevanagariVowel(int c) => c switch
        {
            0x0905 => "a",
            0x0906 => "aa",
            0x0907 => "i",
            0x0908 => "ee",
            0x0909 => "u",
            0x090A => "oo",
            0x090F => "e",
            0x0910 => "ai",
            0x0913 => "o",
            0x0914 => "au",
            0x0902 or 0x0901 => "n",
            _ => null
        };

        private sealed class CleanMeta
        {
            public string Title;
            public string NoColonTitle;
            public string BareTitle;
            public string BareNoColon;
            public string Artist;
            public List<string> ExtraArtists;
        }

        private static CleanMeta CleanMetadata(string rawTitle, string rawChannel)
        {
            string title = rawTitle ?? "";
            string ch = Regex.Replace(rawChannel ?? "", @"(?i)\s*-\s*topic$|\s*vevo$|\s*official$", "").Trim();
            string artist = MusicLabelRegex.IsMatch(ch) ? "" : ch;
            var extras = new List<string>();

            if (title.Contains("|") || title.Contains("//"))
            {
                string[] parts = title.Split(new[] { "|", "//" }, StringSplitOptions.RemoveEmptyEntries);
                var useful = new List<string>();
                foreach (string p in parts)
                {
                    string t = p.Trim();
                    if (t.Length == 0) continue;
                    if (MusicLabelRegex.IsMatch(t) ||
                        Regex.IsMatch(t, @"(?i)^(coke studio|season \d+|official.*|full\s*(video|audio|song)|lyrical.*|title\s*track|latest\s*.*songs?.*|\d{4})$"))
                    {
                        continue;
                    }
                    useful.Add(t);
                }
                if (useful.Count >= 1) title = useful[0];
                for (int u = 1; u < useful.Count; u++)
                {
                    foreach (string sub in useful[u].Split(new[] { ",", "&", " x ", " feat.", " ft." }, StringSplitOptions.RemoveEmptyEntries))
                    {
                        string tok = sub.Trim();
                        if (tok.Length >= 3 && !extras.Contains(tok)) extras.Add(tok);
                    }
                }
                if (string.IsNullOrWhiteSpace(artist) && extras.Count > 0)
                {
                    artist = useful.Count >= 3 ? useful[useful.Count - 1].Split(',')[0].Trim() : extras[0];
                }
            }

            title = Regex.Replace(title, @"(?i)\s*[\(\[]\s*(official\s*(music\s*)?(video|audio|lyric\s*video|visualizer)|lyrics?|lyrical|hd|4k|1080p|hq|uhd|full\s*(song|video|audio)|audio\s*(only|visualizer)|music\s*video|from\s*""[^""]*""|feat\.?[^\)\]]*|ft\.?[^\)\]]*|featuring\s+[^\)\]]*)[\)\]]", " ");
            title = Regex.Replace(title, @"(?i)\b(4k|1080p|720p|uhd)\b", " ");

            string[] delims = { " - ", " – ", " — ", " : " };
            foreach (string d in delims)
            {
                int sep = title.IndexOf(d, StringComparison.Ordinal);
                if (sep > 1 && sep < title.Length - d.Length - 1)
                {
                    string left = title.Substring(0, sep).Trim(" \t\"'".ToCharArray());
                    string right = title.Substring(sep + d.Length).Trim(" \t\"'".ToCharArray());
                    if (!string.IsNullOrEmpty(artist) && artist.IndexOf(left, StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        title = right;
                    }
                    else if ((rawChannel ?? "").EndsWith("- Topic", StringComparison.OrdinalIgnoreCase) || (rawChannel ?? "").IndexOf("VEVO", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        title = right;
                    }
                    else if (string.IsNullOrWhiteSpace(artist))
                    {
                        artist = left;
                        title = right;
                    }
                    break;
                }
            }

            title = Regex.Replace(title, @"(?i)\s+(feat|ft|featuring)\.?\s+.*$", "");
            title = Regex.Replace(title, @"\s+", " ").Trim(" \t-\"'“”".ToCharArray());

            string noColonTitle = title;
            var cm = Regex.Match(title, @"^([^:]{2,35}):\s+(.+)$");
            if (cm.Success)
            {
                string prefix = cm.Groups[1].Value.Trim();
                noColonTitle = cm.Groups[2].Value.Trim();
                if (!string.IsNullOrEmpty(artist) && artist.IndexOf(prefix, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    title = noColonTitle;
                }
            }

            int comma = artist.IndexOf(',');
            if (comma > 1) artist = artist.Substring(0, comma).Trim();
            int amp = artist.IndexOf(" & ", StringComparison.Ordinal);
            if (amp > 1) artist = artist.Substring(0, amp).Trim();
            int xIdx = artist.IndexOf(" x ", StringComparison.OrdinalIgnoreCase);
            if (xIdx > 1) artist = artist.Substring(0, xIdx).Trim();

            string bareTitle = Regex.Replace(title, @"\s*\([^)]*\)\s*", " ").Trim();
            string bareNoColon = Regex.Replace(noColonTitle, @"\s*\([^)]*\)\s*", " ").Trim();

            return new CleanMeta
            {
                Title = title,
                NoColonTitle = noColonTitle,
                BareTitle = bareTitle,
                BareNoColon = bareNoColon,
                Artist = artist,
                ExtraArtists = extras
            };
        }

        private static bool ContainsNonLatinLetters(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            foreach (char c in s)
            {
                if (char.IsLetter(c) && c > 0x024F) return true;
            }
            return false;
        }

        private static void LogWarn(string msg)
        {
            try { Tizen.Log.Error("YesMusic", msg); } catch { }
        }
    }
}
