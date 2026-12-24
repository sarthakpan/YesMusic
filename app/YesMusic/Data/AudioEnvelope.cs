using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using YesMusic.Util;

namespace YesMusic.Data
{
    /// <summary>
    /// Decodes a playing track's real fMP4 AAC audio bitstream headers (<c>sidx</c>, <c>moof/trun</c>,
    /// and AAC-LC <c>ics_info</c> / <c>global_gain</c> / <c>section_data</c>) progressively in small HTTP ranges
    /// so the player visualizer reacts synchronously to real loudness, bass punches, vocals, and transients.
    /// </summary>
    public sealed class AudioEnvelope : IDisposable
    {
        public struct AudioFrame
        {
            public bool HasData;
            public float Loudness;
            public float Bass;
            public float Mid;
            public float Treble;
            public float Transient;
            public float B0, B1, B2, B3, B4, B5, B6, B7;
        }

        private struct SegmentRef
        {
            public long Offset;
            public int Size;
            public long StartMs;
            public double DurMs;
            public int State; // 0 = pending, 1 = downloading, 2 = parsed, -1 = failed
        }

        private struct EnvPoint
        {
            public long StartMs;
            public long EndMs;
            public float RawGain;
            public int FrameSize;
            public bool IsTransient;
            public float BassRaw;
            public float MidRaw;
            public float TrebleRaw;
            public float R0, R1, R2, R3, R4, R5, R6, R7;

            public float Loudness;
            public float Bass;
            public float Mid;
            public float Treble;
            public float Transient;
            public float B0, B1, B2, B3, B4, B5, B6, B7;
        }

        private static readonly HttpClient Client = new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(12)
        };

        private readonly string _videoId;
        private readonly CancellationTokenSource _cts = new CancellationTokenSource();
        private readonly object _sync = new object();

        private string _audioUrl;
        private SegmentRef[] _segments;
        private EnvPoint[][] _segPoints;
        private long _requestedPosMs;
        private float _gainFloor = 148f;
        private float _gainCeil = 170f;
        private bool _disposed;

        public AudioEnvelope(string videoId)
        {
            _videoId = videoId ?? "";
            if (!string.IsNullOrEmpty(_videoId))
            {
                _ = Task.Run(() => RunAsync(_cts.Token));
            }
        }

        public AudioFrame SampleAt(long positionMs)
        {
            if (positionMs < 0) positionMs = 0;
            Interlocked.Exchange(ref _requestedPosMs, positionMs);

            SegmentRef[] segs = _segments;
            EnvPoint[][] ptsBySeg = _segPoints;
            if (segs == null || ptsBySeg == null || segs.Length == 0)
                return default;

            int segIdx = FindSegmentIndex(segs, positionMs);
            if (segIdx < 0) return default;

            EnvPoint[] pts = Volatile.Read(ref ptsBySeg[segIdx]);
            if (pts == null || pts.Length == 0)
                return default;

            // Sample centered around positionMs and take local peak transient over +/-28ms
            // so 30fps UI ticks (33ms) never step over 23ms AAC drum/kick attacks.
            int center = FindPointIndex(pts, positionMs);
            EnvPoint p = pts[center];

            float maxTrans = p.Transient;
            float peakBass = p.Bass;
            float sumMid = p.Mid;
            float sumTreble = p.Treble;
            float sumLoud = p.Loudness;
            int count = 1;

            for (int d = -1; d <= 1; d += 2)
            {
                int nb = center + d;
                if (nb >= 0 && nb < pts.Length)
                {
                    ref EnvPoint q = ref pts[nb];
                    if (Math.Abs(q.StartMs - positionMs) <= 34)
                    {
                        if (q.Transient > maxTrans) maxTrans = q.Transient;
                        if (q.Bass > peakBass) peakBass = q.Bass;
                        sumMid += q.Mid;
                        sumTreble += q.Treble;
                        sumLoud += q.Loudness;
                        count++;
                    }
                }
            }

            // Smooth linear interpolation between current frame and next frame for continuous loudness
            if (center + 1 < pts.Length && positionMs > p.StartMs && p.EndMs > p.StartMs)
            {
                float t = Clamp01((float)(positionMs - p.StartMs) / Math.Max(1f, p.EndMs - p.StartMs));
                EnvPoint next = pts[center + 1];
                return new AudioFrame
                {
                    HasData = true,
                    Loudness = Lerp(p.Loudness, next.Loudness, t),
                    Bass = Math.Max(peakBass, Lerp(p.Bass, next.Bass, t)),
                    Mid = sumMid / count,
                    Treble = sumTreble / count,
                    Transient = maxTrans,
                    B0 = Math.Max(p.B0, next.B0 * t),
                    B1 = Math.Max(p.B1, next.B1 * t),
                    B2 = Lerp(p.B2, next.B2, t),
                    B3 = Lerp(p.B3, next.B3, t),
                    B4 = Lerp(p.B4, next.B4, t),
                    B5 = Lerp(p.B5, next.B5, t),
                    B6 = Lerp(p.B6, next.B6, t),
                    B7 = Math.Max(p.B7, next.B7 * t)
                };
            }

            return new AudioFrame
            {
                HasData = true,
                Loudness = sumLoud / count,
                Bass = peakBass,
                Mid = sumMid / count,
                Treble = sumTreble / count,
                Transient = maxTrans,
                B0 = p.B0,
                B1 = p.B1,
                B2 = p.B2,
                B3 = p.B3,
                B4 = p.B4,
                B5 = p.B5,
                B6 = p.B6,
                B7 = p.B7
            };
        }

        private async Task RunAsync(CancellationToken ct)
        {
            try
            {
                var (visitor, _) = await YouTube.EnsureVisitorDataAsync().ConfigureAwait(false);
                var fmt = await FetchAudioFormatAsync(visitor, ct).ConfigureAwait(false);
                if (fmt == null || ct.IsCancellationRequested) return;

                _audioUrl = fmt.Value.Url;
                byte[] sidxBytes = await FetchRangeAsync(_audioUrl, fmt.Value.IdxStart, fmt.Value.IdxEnd, ct).ConfigureAwait(false);
                if (sidxBytes == null || sidxBytes.Length < 24 || ct.IsCancellationRequested) return;

                SegmentRef[] segs = ParseSidx(sidxBytes, fmt.Value.IdxEnd + 1);
                if (segs == null || segs.Length == 0) return;

                lock (_sync)
                {
                    if (_disposed) return;
                    _segments = segs;
                    _segPoints = new EnvPoint[segs.Length][];
                }

                await DownloadLoopAsync(ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                Tizen.Log.Info("YesMusic", "AudioEnvelope: " + ex.Message);
            }
        }

        private async Task DownloadLoopAsync(CancellationToken ct)
        {
            int failStreak = 0;
            while (!ct.IsCancellationRequested && _segments != null)
            {
                long posMs = Interlocked.Read(ref _requestedPosMs);
                int cur = Math.Max(0, FindSegmentIndex(_segments, posMs));
                int next = PickNextSegmentIndex(_segments, cur);
                if (next < 0) break; // Entire track parsed

                _segments[next].State = 1;
                SegmentRef s = _segments[next];
                byte[] segBytes = await FetchRangeAsync(_audioUrl, s.Offset, s.Offset + s.Size - 1, ct).ConfigureAwait(false);

                if (segBytes != null && segBytes.Length > 32)
                {
                    EnvPoint[] parsed = ParseSegmentFrames(segBytes, s.StartMs, s.DurMs);
                    if (parsed != null && parsed.Length > 0)
                    {
                        NormalizeAndStore(next, parsed);
                        _segments[next].State = 2;
                        failStreak = 0;
                    }
                    else
                    {
                        _segments[next].State = -1;
                    }
                }
                else
                {
                    _segments[next].State = -1;
                    failStreak++;
                    if (failStreak >= 3) break;
                }

                // Wait longer once the current + next two segments ahead of playback are already ready
                int ahead = Math.Min(_segments.Length - 1, cur + 1);
                bool horizonReady = Volatile.Read(ref _segPoints[cur]) != null
                                 && Volatile.Read(ref _segPoints[ahead]) != null;
                await Task.Delay(horizonReady ? 180 : 10, ct).ConfigureAwait(false);
            }
        }

        private static int PickNextSegmentIndex(SegmentRef[] segs, int cur)
        {
            if (cur >= 0 && cur < segs.Length && segs[cur].State == 0) return cur;
            // Sample a middle segment right after the active segment so song-wide drop peaks
            // calibrate loudness normalization before soft intros inflate.
            int mid = segs.Length / 2;
            if (mid >= 0 && mid < segs.Length && segs[mid].State == 0) return mid;
            for (int i = cur + 1; i < segs.Length; i++)
                if (segs[i].State == 0) return i;
            for (int i = cur - 1; i >= 0; i--)
                if (segs[i].State == 0) return i;
            return -1;
        }

        private void NormalizeAndStore(int segIdx, EnvPoint[] pts)
        {
            lock (_sync)
            {
                if (_disposed) return;

                Volatile.Write(ref _segPoints[segIdx], pts);

                // Pool valid global_gain values across all downloaded segments so soft intros stay small
                // relative to the chorus/drop rather than self-calibrating to 100%.
                var pooledGains = new List<float>(pts.Length * 4);
                for (int s = 0; s < _segPoints.Length; s++)
                {
                    EnvPoint[] seg = _segPoints[s];
                    if (seg == null) continue;
                    for (int i = 0; i < seg.Length; i++)
                    {
                        if (seg[i].RawGain > 90f) pooledGains.Add(seg[i].RawGain);
                    }
                }
                if (pooledGains.Count >= 8)
                {
                    pooledGains.Sort();
                    float low = pooledGains[(int)(pooledGains.Count * 0.14)];
                    float high = pooledGains[(int)(pooledGains.Count * 0.97)];
                    _gainFloor = Math.Max(110f, low - 1f);
                    _gainCeil = Math.Max(_gainFloor + 15f, high + 1f);
                }

                float floor = _gainFloor;
                float span = Math.Max(15f, _gainCeil - _gainFloor);

                for (int s = 0; s < _segPoints.Length; s++)
                {
                    EnvPoint[] existing = _segPoints[s];
                    if (existing != null) ApplyNormalization(existing, floor, span);
                }
            }
        }

        private static void ApplyNormalization(EnvPoint[] pts, float floor, float span)
        {
            double winGainSum = 0;
            double winSizeSum = 0;
            const int W = 4;

            for (int i = 0; i < pts.Length; i++)
            {
                ref EnvPoint p = ref pts[i];
                float norm = p.RawGain <= 1f ? 0f : Clamp01((p.RawGain - floor) / span);
                // Convert AAC log-dB global_gain back to perceptual loudness:
                // soft passages stay compact near 0.03-0.16 while bass drops surge to 0.85-1.00.
                float loud = (float)Math.Pow(norm, 1.95);

                float avgGain = i > 0 ? (float)(winGainSum / Math.Min(i, W)) : p.RawGain;
                float avgSize = i > 0 ? (float)(winSizeSum / Math.Min(i, W)) : p.FrameSize;

                float gainJump = p.RawGain > 1f ? Math.Max(0f, (p.RawGain - avgGain) / 5.5f) : 0f;
                float sizeJump = avgSize > 1f ? Math.Max(0f, (p.FrameSize - avgSize) / (avgSize * 0.24f)) : 0f;
                float rawTrans = Clamp01(gainJump * 0.85f + sizeJump * 0.50f + (p.IsTransient ? 0.45f : 0f));
                // Gate micro-transients during quiet intros while preserving crisp hits at loud drops
                float trans = rawTrans * (0.15f + 0.85f * norm);

                float f0 = 0f, f1 = 0f, f2 = 0f, f3 = 0f, f4 = 0f, f5 = 0f, f6 = 0f, f7 = 0f;
                if (i > 0)
                {
                    ref EnvPoint prev = ref pts[i - 1];
                    float fluxGate = 0.20f + 0.80f * norm;
                    f0 = Math.Max(0f, p.R0 - prev.R0) * 1.6f * fluxGate;
                    f1 = Math.Max(0f, p.R1 - prev.R1) * 1.6f * fluxGate;
                    f2 = Math.Max(0f, p.R2 - prev.R2) * 1.8f * fluxGate;
                    f3 = Math.Max(0f, p.R3 - prev.R3) * 1.8f * fluxGate;
                    f4 = Math.Max(0f, p.R4 - prev.R4) * 1.8f * fluxGate;
                    f5 = Math.Max(0f, p.R5 - prev.R5) * 2.0f * fluxGate;
                    f6 = Math.Max(0f, p.R6 - prev.R6) * 2.2f * fluxGate;
                    f7 = Math.Max(0f, p.R7 - prev.R7) * 2.4f * fluxGate;
                }

                float lDrive = 0.03f + loud * 0.97f;
                p.Loudness = loud;
                p.Transient = trans;
                p.Bass = Clamp01(loud * 0.54f + p.BassRaw * lDrive * 0.20f + trans * 0.72f);
                p.Mid = Clamp01(loud * 0.52f + p.MidRaw * lDrive * 0.48f);
                p.Treble = Clamp01(loud * 0.34f + p.TrebleRaw * lDrive * 0.66f + (p.IsTransient ? 0.24f * norm : 0f));

                p.B0 = Clamp01(p.R0 * lDrive * 0.72f + trans * 0.75f + f0);
                p.B1 = Clamp01(p.R1 * lDrive * 0.76f + trans * 0.60f + f1);
                p.B2 = Clamp01(p.R2 * lDrive * 0.86f + trans * 0.32f + f2);
                p.B3 = Clamp01(p.R3 * lDrive * 0.92f + loud * 0.16f + f3);
                p.B4 = Clamp01(p.R4 * lDrive * 0.92f + loud * 0.16f + f4);
                p.B5 = Clamp01(p.R5 * lDrive * 0.96f + f5);
                p.B6 = Clamp01(p.R6 * lDrive * 1.05f + (p.IsTransient ? 0.28f * norm : 0f) + f6);
                p.B7 = Clamp01(p.R7 * lDrive * 1.15f + (p.IsTransient ? 0.38f * norm : 0f) + f7);

                winGainSum += p.RawGain;
                winSizeSum += p.FrameSize;
                if (i >= W)
                {
                    winGainSum -= pts[i - W].RawGain;
                    winSizeSum -= pts[i - W].FrameSize;
                }
            }
        }

        private struct FormatInfo
        {
            public string Url;
            public long IdxStart;
            public long IdxEnd;
        }

        private async Task<FormatInfo?> FetchAudioFormatAsync(string visitor, CancellationToken ct)
        {
            // Order mirrors libyescore.so primary direct-URL clients (VISIONOS first, ANDROID_VR fallback).
            var clients = new[]
            {
                (
                    Name: "VISIONOS", Ver: "1.02", NameId: "101",
                    UA: "Mozilla/5.0 (Macintosh; Intel Mac OS X 15_7_3) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/26.0 Safari/605.1.15",
                    Make: "Apple", Model: "RealityDevice17,1", OsName: "visionOS", OsVer: "26.5.23O471", Sdk: 0
                ),
                (
                    Name: "ANDROID_VR", Ver: "1.65.10", NameId: "28",
                    UA: "com.google.android.apps.youtube.vr.oculus/1.65.10 (Linux; U; Android 12L; eureka-user Build/SQ3A.220605.009.A1) gzip",
                    Make: "Oculus", Model: "Quest 3", OsName: "Android", OsVer: "12L", Sdk: 32
                )
            };

            string hl = string.IsNullOrEmpty(YouTube.Language) ? "en" : YouTube.Language;
            string gl = string.IsNullOrEmpty(YouTube.Region) ? "IN" : YouTube.Region;

            foreach (var c in clients)
            {
                if (ct.IsCancellationRequested) return null;
                try
                {
                    var clientObj = new Dictionary<string, object>
                    {
                        ["clientName"] = c.Name,
                        ["clientVersion"] = c.Ver,
                        ["hl"] = hl,
                        ["gl"] = gl,
                        ["deviceMake"] = c.Make,
                        ["deviceModel"] = c.Model,
                        ["osName"] = c.OsName,
                        ["osVersion"] = c.OsVer
                    };
                    if (c.Sdk > 0) clientObj["androidSdkVersion"] = c.Sdk;
                    if (!string.IsNullOrEmpty(visitor)) clientObj["visitorData"] = visitor;

                    var payload = Json.Write(new Dictionary<string, object>
                    {
                        ["context"] = new Dictionary<string, object> { ["client"] = clientObj },
                        ["videoId"] = _videoId,
                        ["contentCheckOk"] = true,
                        ["racyCheckOk"] = true
                    });

                    using var req = new HttpRequestMessage(HttpMethod.Post, "https://www.youtube.com/youtubei/v1/player?prettyPrint=false");
                    req.Content = new StringContent(payload, Encoding.UTF8, "application/json");
                    req.Headers.Add("User-Agent", c.UA);
                    req.Headers.Add("X-YouTube-Client-Name", c.NameId);
                    req.Headers.Add("X-YouTube-Client-Version", c.Ver);
                    if (!string.IsNullOrEmpty(visitor)) req.Headers.Add("X-Goog-Visitor-Id", visitor);

                    using var res = await Client.SendAsync(req, ct).ConfigureAwait(false);
                    if (!res.IsSuccessStatusCode) continue;

                    string body = await res.Content.ReadAsStringAsync().ConfigureAwait(false);
                    var root = Json.Parse(body) as Dictionary<string, object>;
                    if (root == null) continue;

                    var ps = Json.Obj(root, "playabilityStatus");
                    if (Json.Str(ps, "status") != "OK") continue;

                    var sd = Json.Obj(root, "streamingData");
                    var fmts = Json.Arr(sd, "adaptiveFormats");
                    if (fmts == null) continue;

                    // Prefer itag 140 (plain AAC-LC 44.1kHz -> full spectral section_data & sharp transients), then 139.
                    foreach (int targetItag in new[] { 140, 139 })
                    {
                        foreach (var item in fmts)
                        {
                            if (!(item is Dictionary<string, object> f)) continue;
                            if ((int)Json.Num(f, "itag") != targetItag) continue;
                            if (f.TryGetValue("isDrc", out object drcObj) && drcObj is bool isDrc && isDrc) continue;

                            string url = Json.Str(f, "url");
                            var idxRange = Json.Obj(f, "indexRange");
                            if (string.IsNullOrEmpty(url) || idxRange == null) continue;

                            if (long.TryParse(Json.Str(idxRange, "start"), out long s)
                                && long.TryParse(Json.Str(idxRange, "end"), out long e)
                                && e > s + 20)
                            {
                                return new FormatInfo { Url = url, IdxStart = s, IdxEnd = e };
                            }
                        }
                    }
                }
                catch (OperationCanceledException) { throw; }
                catch (Exception ex)
                {
                    Tizen.Log.Info("YesMusic", $"AudioEnvelope client {c.Name}: {ex.Message}");
                }
            }

            return null;
        }

        private static async Task<byte[]> FetchRangeAsync(string url, long start, long end, CancellationToken ct)
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, url);
            req.Headers.Range = new RangeHeaderValue(start, end);
            using var res = await Client.SendAsync(req, ct).ConfigureAwait(false);
            if (!res.IsSuccessStatusCode) return null;
            return await res.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
        }

        private static SegmentRef[] ParseSidx(byte[] b, long fallbackBaseOffset)
        {
            int pos = 0;
            while (pos + 8 <= b.Length)
            {
                uint boxSize = ReadU32BE(b, pos);
                if (boxSize < 8) break;
                if (b[pos + 4] == 's' && b[pos + 5] == 'i' && b[pos + 6] == 'd' && b[pos + 7] == 'x')
                {
                    if (pos + 24 > b.Length) return null;
                    byte ver = b[pos + 8];
                    uint timescale = ReadU32BE(b, pos + 16);
                    if (timescale == 0) return null;

                    int p = pos + 20;
                    ulong earliest, firstOffset;
                    if (ver == 0)
                    {
                        if (p + 8 > b.Length) return null;
                        earliest = ReadU32BE(b, p);
                        firstOffset = ReadU32BE(b, p + 4);
                        p += 8;
                    }
                    else
                    {
                        if (p + 16 > b.Length) return null;
                        earliest = ReadU64BE(b, p);
                        firstOffset = ReadU64BE(b, p + 8);
                        p += 16;
                    }

                    if (p + 4 > b.Length) return null;
                    p += 2; // reserved
                    int refCount = (b[p] << 8) | b[p + 1];
                    p += 2;

                    long curOffset = fallbackBaseOffset + (long)firstOffset;
                    double curMs = (double)earliest * 1000.0 / timescale;
                    var list = new SegmentRef[refCount];

                    int valid = 0;
                    for (int i = 0; i < refCount && p + 12 <= b.Length; i++)
                    {
                        uint w0 = ReadU32BE(b, p);
                        uint subDur = ReadU32BE(b, p + 4);
                        p += 12;

                        int refSize = (int)(w0 & 0x7FFFFFFF);
                        double durMs = (double)subDur * 1000.0 / timescale;
                        list[i] = new SegmentRef
                        {
                            Offset = curOffset,
                            Size = refSize,
                            StartMs = (long)Math.Round(curMs),
                            DurMs = durMs
                        };
                        curOffset += refSize;
                        curMs += durMs;
                        valid++;
                    }
                    if (valid < refCount) Array.Resize(ref list, valid);
                    return list;
                }
                pos += (int)boxSize;
            }
            return null;
        }

        private static EnvPoint[] ParseSegmentFrames(byte[] seg, long segStartMs, double segDurMs)
        {
            if (seg.Length < 16) return null;

            // Scan top-level boxes inside segment: extract frame sizes from moof/traf/trun, locate mdat payload.
            var sizes = new List<int>(460);
            int mdatPayload = -1;
            int mdatEnd = seg.Length;

            int box = 0;
            while (box + 8 <= seg.Length)
            {
                uint sz32 = ReadU32BE(seg, box);
                long boxSz = sz32;
                int hdrLen = 8;
                if (sz32 == 1 && box + 16 <= seg.Length)
                {
                    boxSz = (long)ReadU64BE(seg, box + 8);
                    hdrLen = 16;
                }
                else if (sz32 == 0)
                {
                    boxSz = seg.Length - box;
                }
                if (boxSz < hdrLen) break;

                if (MatchType(seg, box + 4, "moof"))
                {
                    int limit = (int)Math.Min(seg.Length, box + boxSz);
                    int p = box + hdrLen;
                    while (p + 8 <= limit)
                    {
                        int cSz = (int)ReadU32BE(seg, p);
                        if (cSz < 8 || p + cSz > limit) break;
                        if (MatchType(seg, p + 4, "traf"))
                        {
                            int q = p + 8;
                            int tLim = p + cSz;
                            while (q + 16 <= tLim)
                            {
                                int tcSz = (int)ReadU32BE(seg, q);
                                if (tcSz < 8 || q + tcSz > tLim) break;
                                if (MatchType(seg, q + 4, "trun"))
                                {
                                    uint flags = ReadU32BE(seg, q + 8) & 0xFFFFFF;
                                    int sampleCount = (int)ReadU32BE(seg, q + 12);
                                    int r = q + 16;
                                    if ((flags & 0x1) != 0) r += 4;
                                    if ((flags & 0x4) != 0) r += 4;

                                    for (int k = 0; k < sampleCount && r <= tLim; k++)
                                    {
                                        if ((flags & 0x100) != 0) r += 4;
                                        if ((flags & 0x200) != 0 && r + 4 <= tLim)
                                        {
                                            sizes.Add((int)ReadU32BE(seg, r));
                                            r += 4;
                                        }
                                        if ((flags & 0x400) != 0) r += 4;
                                        if ((flags & 0x800) != 0) r += 4;
                                    }
                                }
                                q += tcSz;
                            }
                        }
                        p += cSz;
                    }
                }
                else if (MatchType(seg, box + 4, "mdat"))
                {
                    mdatPayload = box + hdrLen;
                    mdatEnd = (int)Math.Min(seg.Length, box + boxSz);
                    break;
                }

                box += (int)Math.Min(boxSz, seg.Length - box);
            }

            if (mdatPayload < 0 || sizes.Count == 0) return null;

            double frameDurMs = segDurMs / sizes.Count;
            var points = new List<EnvPoint>(sizes.Count);
            int fOff = mdatPayload;
            int[] cb = new int[52];

            for (int i = 0; i < sizes.Count; i++)
            {
                int sz = sizes[i];
                if (sz <= 0 || fOff + sz > mdatEnd) break;

                long fStart = segStartMs + (long)Math.Round(i * frameDurMs);
                long fEnd = segStartMs + (long)Math.Round((i + 1) * frameDurMs);
                points.Add(ParseAacFrame(seg, fOff, sz, fStart, fEnd, cb));
                fOff += sz;
            }

            return points.Count > 0 ? points.ToArray() : null;
        }

        private static EnvPoint ParseAacFrame(byte[] buf, int fOff, int sz, long startMs, long endMs, int[] cb)
        {
            var pt = new EnvPoint
            {
                StartMs = startMs,
                EndMs = endMs,
                FrameSize = sz
            };

            int maxBit = sz * 8;
            int bp = 0;
            int id = ReadBits(buf, fOff, maxBit, ref bp, 3);

            // Skip optional ID_FIL (6) or ID_DSE (4) metadata elements before the audio channel block
            for (int skip = 0; skip < 3 && (id == 6 || id == 4) && bp < maxBit; skip++)
            {
                if (id == 6)
                {
                    int cnt = ReadBits(buf, fOff, maxBit, ref bp, 4);
                    if (cnt == 15) cnt += ReadBits(buf, fOff, maxBit, ref bp, 8) - 1;
                    bp += cnt * 8;
                }
                else
                {
                    ReadBits(buf, fOff, maxBit, ref bp, 4);
                    int byteAlign = ReadBits(buf, fOff, maxBit, ref bp, 1);
                    int cnt = ReadBits(buf, fOff, maxBit, ref bp, 8);
                    if (cnt == 255) cnt += ReadBits(buf, fOff, maxBit, ref bp, 8);
                    if (byteAlign == 1) bp = (bp + 7) & ~7;
                    bp += cnt * 8;
                }
                id = ReadBits(buf, fOff, maxBit, ref bp, 3);
            }

            if (id != 1 && id != 0) return pt; // Only ID_CPE (stereo) and ID_SCE (mono)

            ReadBits(buf, fOff, maxBit, ref bp, 4); // element_instance_tag
            int cw = id == 1 ? ReadBits(buf, fOff, maxBit, ref bp, 1) : 0;
            int ws = 0, msfb = 0;

            if (id == 1 && cw == 1)
            {
                if (!ReadIcsInfo(buf, fOff, maxBit, ref bp, out ws, out msfb, out int nwg))
                    return pt;
                int ms = ReadBits(buf, fOff, maxBit, ref bp, 2);
                if (ms == 1) bp += nwg * msfb;
            }

            int gg = ReadBits(buf, fOff, maxBit, ref bp, 8);
            pt.RawGain = gg;
            pt.IsTransient = (ws == 2);

            if (cw == 0)
            {
                if (!ReadIcsInfo(buf, fOff, maxBit, ref bp, out ws, out msfb, out _))
                    return pt;
                pt.IsTransient = (ws == 2);
            }

            // Decode section_data on window group 0 -> 4-bit Huffman codebook tier per frequency band
            if (msfb > 0 && msfb <= 50 && bp < maxBit)
            {
                Array.Clear(cb, 0, cb.Length);
                int sectBits = (ws == 2) ? 3 : 5;
                int sectEsc = (1 << sectBits) - 1;
                int k = 0;
                bool valid = true;

                while (k < msfb && bp < maxBit)
                {
                    int scb = ReadBits(buf, fOff, maxBit, ref bp, 4);
                    int slen = 0;
                    while (bp < maxBit)
                    {
                        int inc = ReadBits(buf, fOff, maxBit, ref bp, sectBits);
                        slen += inc;
                        if (inc < sectEsc) break;
                    }
                    if (slen <= 0 || k + slen > msfb)
                    {
                        valid = false;
                        break;
                    }
                    for (int x = k; x < k + slen; x++) cb[x] = scb;
                    k += slen;
                }

                if (valid)
                {
                    // Short windows only have ~14 bands scaling full 22kHz; long windows have up to 49 bands.
                    float bNorm = (ws == 2)
                        ? AvgBandCb(cb, 0, Math.Min(3, msfb))
                        : AvgBandCb(cb, 0, Math.Min(6, msfb));
                    float mNorm = (ws == 2)
                        ? AvgBandCb(cb, 3, Math.Min(8, msfb))
                        : AvgBandCb(cb, 6, Math.Min(20, msfb));
                    float hNorm = (ws == 2)
                        ? AvgBandCb(cb, 8, msfb)
                        : AvgBandCb(cb, 20, Math.Min(42, msfb));

                    float bw = ws == 2 ? (msfb / 14f) : (msfb / 46f);
                    pt.BassRaw = Clamp01(bNorm);
                    pt.MidRaw = Clamp01(mNorm * 0.80f + bw * 0.20f);
                    pt.TrebleRaw = Clamp01(hNorm * 0.65f + bw * 0.35f);

                    if (ws == 2)
                    {
                        pt.R0 = AvgBandCb(cb, 0, Math.Min(2, msfb));
                        pt.R1 = AvgBandCb(cb, 2, Math.Min(3, msfb));
                        pt.R2 = AvgBandCb(cb, 3, Math.Min(5, msfb));
                        pt.R3 = AvgBandCb(cb, 5, Math.Min(7, msfb));
                        pt.R4 = AvgBandCb(cb, 7, Math.Min(9, msfb));
                        pt.R5 = AvgBandCb(cb, 9, Math.Min(11, msfb));
                        pt.R6 = AvgBandCb(cb, 11, Math.Min(13, msfb));
                        pt.R7 = AvgBandCb(cb, 12, msfb);
                    }
                    else
                    {
                        pt.R0 = AvgBandCb(cb, 0, Math.Min(3, msfb));
                        pt.R1 = AvgBandCb(cb, 3, Math.Min(6, msfb));
                        pt.R2 = AvgBandCb(cb, 6, Math.Min(10, msfb));
                        pt.R3 = AvgBandCb(cb, 10, Math.Min(15, msfb));
                        pt.R4 = AvgBandCb(cb, 15, Math.Min(20, msfb));
                        pt.R5 = AvgBandCb(cb, 20, Math.Min(27, msfb));
                        pt.R6 = AvgBandCb(cb, 27, Math.Min(35, msfb));
                        pt.R7 = Clamp01(AvgBandCb(cb, 35, Math.Min(45, msfb)) * 0.7f + bw * 0.3f);
                    }
                }
            }

            return pt;
        }

        private static bool ReadIcsInfo(byte[] buf, int fOff, int maxBit, ref int bp, out int ws, out int msfb, out int nwg)
        {
            nwg = 1;
            ws = 0;
            msfb = 0;
            if (bp + 8 >= maxBit) return false;

            ReadBits(buf, fOff, maxBit, ref bp, 1); // ics_reserved_bit
            ws = ReadBits(buf, fOff, maxBit, ref bp, 2);
            ReadBits(buf, fOff, maxBit, ref bp, 1); // window_shape
            if (ws == 2)
            {
                msfb = ReadBits(buf, fOff, maxBit, ref bp, 4);
                int grp = ReadBits(buf, fOff, maxBit, ref bp, 7);
                for (int b = 6; b >= 0; b--)
                    if (((grp >> b) & 1) == 0) nwg++;
                return true;
            }
            msfb = ReadBits(buf, fOff, maxBit, ref bp, 6);
            int pred = ReadBits(buf, fOff, maxBit, ref bp, 1);
            return pred == 0; // AAC-LC never uses Main-profile predictor_data
        }

        private static float AvgBandCb(int[] cb, int from, int to)
        {
            if (to <= from) return 0f;
            float sum = 0f;
            for (int i = from; i < to; i++)
            {
                int c = cb[i];
                float weight = c == 0 ? 0f : (c == 13 ? 4.5f : Math.Min(11, c));
                sum += weight / 11f;
            }
            return sum / (to - from);
        }

        private static int FindSegmentIndex(SegmentRef[] segs, long posMs)
        {
            int lo = 0, hi = segs.Length - 1;
            while (lo <= hi)
            {
                int mid = (lo + hi) >> 1;
                long start = segs[mid].StartMs;
                long end = start + (long)Math.Ceiling(segs[mid].DurMs);
                if (posMs < start) hi = mid - 1;
                else if (posMs >= end && mid < segs.Length - 1) lo = mid + 1;
                else return mid;
            }
            return Math.Max(0, Math.Min(segs.Length - 1, lo));
        }

        private static int FindPointIndex(EnvPoint[] pts, long posMs)
        {
            int lo = 0, hi = pts.Length - 1;
            while (lo <= hi)
            {
                int mid = (lo + hi) >> 1;
                if (posMs < pts[mid].StartMs) hi = mid - 1;
                else if (posMs >= pts[mid].EndMs && mid < pts.Length - 1) lo = mid + 1;
                else return mid;
            }
            return Math.Max(0, Math.Min(pts.Length - 1, lo));
        }

        private static int ReadBits(byte[] buf, int startByte, int maxBit, ref int bitPos, int n)
        {
            if (bitPos + n > maxBit)
            {
                bitPos = maxBit;
                return 0;
            }
            int val = 0;
            for (int i = 0; i < n; i++)
            {
                int byteIdx = startByte + (bitPos >> 3);
                int bitIdx = 7 - (bitPos & 7);
                val = (val << 1) | ((buf[byteIdx] >> bitIdx) & 1);
                bitPos++;
            }
            return val;
        }

        private static bool MatchType(byte[] b, int off, string fourCc)
            => b[off] == fourCc[0] && b[off + 1] == fourCc[1] && b[off + 2] == fourCc[2] && b[off + 3] == fourCc[3];

        private static uint ReadU32BE(byte[] b, int o)
            => ((uint)b[o] << 24) | ((uint)b[o + 1] << 16) | ((uint)b[o + 2] << 8) | b[o + 3];

        private static ulong ReadU64BE(byte[] b, int o)
            => ((ulong)ReadU32BE(b, o) << 32) | ReadU32BE(b, o + 4);

        private static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
        private static float Lerp(float a, float b, float t) => a + (b - a) * t;

        public void Dispose()
        {
            lock (_sync)
            {
                if (_disposed) return;
                _disposed = true;
            }
            try { _cts.Cancel(); } catch { }
            try { _cts.Dispose(); } catch { }
        }
    }
}
