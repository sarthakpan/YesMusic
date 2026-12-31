using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using YesMusic.Config;
using YesMusic.Data;
using Tizen.NUI;
using Tizen.NUI.BaseComponents;
using static YesMusic.I18n;

namespace YesMusic.Ui
{
    // Full-screen music video and audio player (ESPlayer plane under a transparent UI) with YesMusic TV player controls:
    //  - hidden while playing; OK pauses and shows them, Left/Right seek (focus on the seek bar), any other key shows them;
    //  - title, views + date, a row of actions (channel, subscribe, like / dislike with Return YouTube Dislike
    //    counts), a full-width seek bar with the SponsorBlock segments, and a row of round buttons:
    //    restart, -N s, play/pause, +N s, next | skip segment, subtitles, audio track, speed, quality, loop,
    //    description, stats (the focused one is named in a tooltip above it);
    //  - focus rows, top to bottom: actions / seek bar (Left/Right seek) / buttons / suggestions (Up and Down move between them);
    //    the suggestions row slides the whole block up;
    //  - subtitles are drawn by the app (YouTube json3 tracks), above the controls while they are shown;
    //  - at the end: next in the playlist, (autoplay) the first suggestion after a short countdown, or the
    //    controls stay up on the finished video.
    public class PlayerScreen : Screen
    {
        // Player teardown joins native threads: serialise create/destroy so two players never coexist
        // (the TV has one hardware decoder; a second player would get "resource conflicted").
        private static Task lastTeardown = Task.CompletedTask;
        // Kept across videos for the session, like YouTube.
        private static double sessionSpeed = 1.0;
        private static string loopVideoId;   // loop survives the player restart that replays the video
        private static bool persistentLyricsMode;

        internal static void ResetPersistentLyricsMode() => persistentLyricsMode = false;

        private enum Focus { Hidden, Actions, Timeline, Buttons, Secondary, Suggestions, Panel, Info, UpNext, Queue }
        private enum Social { Channel, Subscribe, Like, Dislike }

        // A pill of the actions row: icon or avatar, then text; sized from its text.
        private class Chip
        {
            public Social Kind;
            public View View;
            public ImageView Image;
            public TextLabel Label;
            public bool Active;      // subscribed / liked / disliked
        }
        private enum Action { Shuffle, Rewind, PlayPause, Forward, Next, Loop, VideoToggle, Lyrics, Audio, Speed, Quality, Info, Stats, Restart, Skip, Like }

        private class Button
        {
            public Action Action;
            public View View;
            public ImageView Icon;
            public View Indicator;    // lit under toggles that are on (loop, stats); none on the skip pill
            public bool Available = true;
        }

        private static readonly double[] Speeds = { 0.5, 0.75, 1.0, 1.25, 1.5, 1.75, 2.0 };
        private static readonly int[] DefaultHeights = { 2160, 1440, 1080, 720, 480, 360 };  // until the core answers
        private const int LeftStageW = 1040;
        private const int ProgressWidth = 740, ProgressX = 150;
        private const int TimelineY = 670, PlayheadY = 673;
        private const int TitleY = 130, MetaY = 220, ActionsY = 320, ChipH = 54;
        private const int TrackY = 400, ButtonsY = 500, ButtonSize = 68;
        private const int SuggestionsY = 1080 + 30;   // the suggestions row, below the screen until revealed
        private const int ChromeLift = 30 + Theme.RowHeight + 40;   // how far the block slides up to show it whole
        private const int UpNextSeconds = 10;

        private class SecondaryPill
        {
            public Action Action;
            public View Root;
            public View Border;
            public ImageView Icon;
            public TextLabel Label;
            public bool Available = true;
        }

        private View queuePanel;
        private View queueClipView, queueContainer;
        private readonly List<View> queueRowViews = new List<View>();
        private readonly List<VideoItem> queueItems = new List<VideoItem>();
        private readonly List<VideoItem> playedHistory = new List<VideoItem>();
        private int queueIndex = 0;
        private bool queueLoading = false;

        private struct StarDot
        {
            public View View;
            public float X, Y, Vx, Vy, Phase, Freq, BaseAlpha;
        }

        private View albumArtContainer;
        private ImageView albumGlow;
        private View ambientContainer;
        private ImageView cosmicStars, vinylRim, albumArt;
        private StarDot[] starDots;
        private float starClock = 0f;
        private WaveVisualizerView waveVisualizer;
        private AudioEnvelope audioEnvelope;
        private float smoothBass = 0f, smoothMid = 0f, smoothTreble = 0f, smoothLoud = 0f, smoothPulse = 0f, waveAngle = 0f;
        private float sb0, sb1, sb2, sb3, sb4, sb5, sb6, sb7;
        private readonly Queue<float> beatHistory = new Queue<float>(24);
        private float beatSum = 0f, beatFlash = 0f;
        private long lastBeatMs = -1000, lastVisStamp = 0;
        private long visAnchorPosMs = -1, visAnchorTick;
        private int visStatPollDiv;
        private Timer visualizerTick;
        private bool videoMode;
        private bool shuffleEnabled;
        private int repeatMode = 0; // 0 = off, 1 = repeat all, 2 = repeat one
        private string lyricsBrowseId;
        private readonly KineticLyricsView kineticLyricsView;
        private readonly View lyricsMinimalBar, lyricsMinimalTrack, lyricsMinimalFill;
        private readonly TextLabel lyricsMinimalTitle, lyricsMinimalTime;
        private readonly View lyricsDrawerBar;
        private readonly List<SecondaryPill> lyricsDrawerPills = new List<SecondaryPill>();
        private SecondaryPill lyricsDrawerPlayPill;
        private bool lyricsMode;
        private bool lyricsDrawerOpen;
        private int lyricsDrawerRow = 1; // 0 = quick action pills, 1 = queue list
        private int lyricsDrawerActionIdx = 0;
        private DateTime lyricsBarUntil;
        private bool initialLyricsApplied;
        private LyricsData currentLyrics;
        private bool lyricsLoading;
        private string lyricsLoadedForId;
        private bool lyricsFetchedWithInfo;
        private double lyricsClockMs;
        private bool lyricsClockPrimed;
        private long lyricsFetchedDurMs;
        private long lyricsOffsetMs;
        private Button shuffleBtn, repeatBtn, likeBtn;
        private readonly View repeatOneBadge;
        private readonly TextLabel queueSubLabel;
        private readonly List<SecondaryPill> secondaryButtons = new List<SecondaryPill>();
        private SecondaryPill videoPill, qualityPill, speedPill, audioPill;
        private int secondaryIndex = 0;
        private Focus returnFocusFromOverlay = Focus.Buttons;

        private readonly VideoItem item;
        private readonly View chrome;          // everything at the bottom; slides up for suggestions
        private readonly TextLabel titleLabel, metaLabel, timeLabel, durationLabel, clockLabel, stateLabel, statsLabel, toast;
        private readonly View clockBadge;
        private readonly TextLabel tooltip;
        private readonly View backdrop;        // opaque while loading: the TV picture must not show through
        private readonly View barA, barB;      // black bars where the video does not cover the screen (4:3, 21:9)
        private readonly View spinner;
        private readonly Animation spin;
        private readonly View track, progressFill, playhead;
        private readonly List<Button> buttons = new List<Button>();
        private readonly List<Button> rightButtons = new List<Button>();  // laid out from the right edge
        private readonly Button playButton;
        private readonly ListPanel panel;
        private readonly List<Chip> chips = new List<Chip>();
        private int chipIndex;
        private VideoDetails details;
        private bool signedIn = false;
        private bool socialBusy;
        private Focus focus = Focus.Hidden;
        private int buttonIndex;
        private Action panelKind;
        private Animation slide;

        // Description panel
        private View infoPanel;
        private TextLabel infoText;
        private float infoScroll;

        // End of video: "up next" card
        private View upNext;
        private TextLabel upNextCountdown;
        private Widgets.PillButton upNextPlay, upNextCancel;
        private int upNextFocus;
        private DateTime upNextAt;
        private VideoItem upNextItem;

        private IntPtr player = IntPtr.Zero;
        private bool closing;
        private bool ended;
        private Timer tick;
        private DateTime chromeUntil;
        private DateTime toastUntil;
        private long pendingSeekMs = -1;   // accumulated target while the user holds Left/Right
        private DateTime pendingSeekAt;
        private NativeCore.PlayerStats stats;
        private List<SkipSegment> segments = new List<SkipSegment>();
        private SkipSegment offered;       // manual segment currently offered with the skip button
        private bool marksDrawn;
        private bool playbackStarted;      // the OSD timeout counts from the first frame, not from the loading screen
        private DateTime noSkipUntil;      // let a just-issued seek settle before checking segments
        private long resumeMs;             // position to start at
        private int maxHeight;
        private string audioTrack;         // requested audio track id / language ("" = original)
        private PlaybackInfo info = new PlaybackInfo();
        private bool live;                 // broadcast: no timeline, no seeking
        private bool InList => !string.IsNullOrEmpty(item.PlaylistId);
        private bool Loop => loopVideoId == item.Id;
        private DateTime lastSave;
        private YouTube.WatchSyncSession watchSync;
        private string lastPlayIcon;
        private int startGen;

        public VideoItem CurrentItem => item;
        public bool IsPlaying => stats.State == 3;
        public long CurrentTimeMs => stats.PositionMs;
        public long DurationMs => stats.DurationMs;

        public PlayerScreen(App app, VideoItem item, long startMs = -1, int maxHeight = 0, List<VideoItem> upcoming = null, List<VideoItem> history = null) : base(app)
        {
            this.item = item;
            if (upcoming != null)
            {
                foreach (var u in upcoming)
                {
                    if (IsPlayableQueueCandidate(u)) queueItems.Add(u);
                }
            }
            if (history != null)
            {
                foreach (var h in history)
                {
                    if (IsPlayableQueueCandidate(h)) playedHistory.Add(h);
                }
            }
            signedIn = YouTube.SignedIn();
            this.maxHeight = maxHeight > 0 ? maxHeight : app.Config.Player.MaxHeight;
            audioTrack = app.Config.Player.AudioLang;
            if (loopVideoId != item.Id)
            {
                loopVideoId = null;
            }
            Root.BackgroundColor = Color.Transparent;
            if (startMs >= 0)
            {
                resumeMs = startMs;
            }
            else
            {
                resumeMs = ResumePoint(item);
            }

            // Dynamic Ambient Backdrop: Abstract reactive vector visualizer with SVG waves & 48 radial frequency rays
            string thumbUrl = YouTube.UpgradeThumb(item.Thumbnail, item.Id, 1080);
            backdrop = new View { Size = new Size(1920, 1080), BackgroundColor = Theme.Background };

            var palette = Theme.GetAmbientPalette((item.Id ?? "") + (item.Title ?? "") + (item.Channel ?? ""));

            ambientContainer = new View { Size = new Size(1920, 1080) };
            backdrop.Add(ambientContainer);

            // 1. Animated deep-space cosmic backdrop + drifting drifting star/dot field
            cosmicStars = new ImageView
            {
                Size = new Size(2120, 1200),
                ResourceUrl = Theme.Image("cosmic_stars.png"),
                ParentOrigin = Tizen.NUI.ParentOrigin.TopLeft,
                PivotPoint = Tizen.NUI.PivotPoint.Center,
                PositionUsesPivotPoint = true,
                Position = new Position(960, 540),
                Opacity = 0.72f,
            };
            ambientContainer.Add(cosmicStars);

            const int StarCount = 38;
            starDots = new StarDot[StarCount];
            var starLayer = new View { Size = new Size(1920, 1080) };
            for (int i = 0; i < StarCount; i++)
            {
                // Deterministic pseudo-random distribution across the 1920x1080 space stage
                uint h = (uint)((i + 1) * 2654435761u);
                float sx = ((h & 0xFFFF) / 65535f) * 1920f;
                float sy = (((h >> 16) & 0xFFFF) / 65535f) * 1080f;
                int sz = (i % 5 == 0) ? 5 : (i % 2 == 0) ? 3 : 2;
                Color dotCol = (i % 3 == 0) ? new Color(0.55f, 0.94f, 1.0f, 1f)
                             : (i % 3 == 1) ? new Color(0.84f, 0.78f, 1.0f, 1f)
                             : Color.White;
                var dot = Widgets.Rounded(dotCol, sz, sz, sz / 2f);
                float alpha = 0.22f + (i % 6) * 0.085f;
                dot.Opacity = alpha;
                dot.Position = new Position(sx, sy);
                starLayer.Add(dot);

                float angle = ((i * 137.5f) % 360f) * (float)(Math.PI / 180.0);
                float spd = 6f + (i % 4) * 4.5f; // pixels/sec gentle space drift
                starDots[i] = new StarDot
                {
                    View = dot,
                    X = sx,
                    Y = sy,
                    Vx = (float)Math.Cos(angle) * spd,
                    Vy = (float)Math.Sin(angle) * spd * 0.65f,
                    Phase = i * 0.73f,
                    Freq = 1.1f + (i % 5) * 0.35f,
                    BaseAlpha = alpha,
                };
            }
            ambientContainer.Add(starLayer);

            int artSize = 246;
            int artY = 141;
            int centerX = LeftStageW / 2; // 520
            int centerY = artY + artSize / 2; // 264

            // 2. 60 FPS GPU Polar Spectral Multi-Ring Wave Visualizer (zero pixelation, per-frequency deformed circle)
            int waveSize = 556;
            waveVisualizer = new WaveVisualizerView(waveSize)
            {
                ParentOrigin = Tizen.NUI.ParentOrigin.TopLeft,
                PivotPoint = Tizen.NUI.PivotPoint.Center,
                PositionUsesPivotPoint = true,
                Position = new Position(centerX, centerY),
            };
            ambientContainer.Add(waveVisualizer);

            Root.Add(backdrop);
            barA = new View { BackgroundColor = Theme.Background };
            barB = new View { BackgroundColor = Theme.Background };
            barA.Hide();
            barB.Hide();
            Root.Add(barA);
            Root.Add(barB);

            spinner = Widgets.Spinner(96, Theme.Text, out spin);
            spinner.Position = new Position(960, 470);
            Root.Add(spinner);
            stateLabel = Widgets.Label(T("Loading…"), Theme.BodySize + 2, Theme.Text, 1920, 80, ellipsis: false);
            stateLabel.HorizontalAlignment = HorizontalAlignment.Center;
            stateLabel.Position = new Position(0, 540);
            Root.Add(stateLabel);

            chrome = new View { Size = new Size(1920, 1080 + ChromeLift) };
            Root.Add(chrome);

            // Soft feathered radial halo bloom behind central disc (zero hard circle edges)
            int glowSize = 460;
            albumGlow = new ImageView
            {
                Size = new Size(glowSize, glowSize),
                ResourceUrl = Theme.Image("glow_aura.png"),
                Color = palette.Primary,
                ParentOrigin = Tizen.NUI.ParentOrigin.TopLeft,
                PivotPoint = Tizen.NUI.PivotPoint.Center,
                PositionUsesPivotPoint = true,
                Position = new Position(centerX, centerY),
                Opacity = 0.48f,
            };
            chrome.Add(albumGlow);

            // Central Circular Album Art Disc (Stationary, upright orientation)
            albumArtContainer = Widgets.Rounded(new Color(0.04f, 0.05f, 0.08f, 1f), artSize, artSize, artSize / 2);
            albumArtContainer.ParentOrigin = Tizen.NUI.ParentOrigin.TopLeft;
            albumArtContainer.PivotPoint = Tizen.NUI.PivotPoint.Center;
            albumArtContainer.PositionUsesPivotPoint = true;
            albumArtContainer.Position = new Position(centerX, centerY);

            albumArt = Widgets.Artwork(artSize, artSize, artSize / 2f);
            albumArt.ResourceUrl = thumbUrl;
            albumArt.ParentOrigin = Tizen.NUI.ParentOrigin.TopLeft;
            albumArt.PivotPoint = Tizen.NUI.PivotPoint.Center;
            albumArt.PositionUsesPivotPoint = true;
            albumArt.Position = new Position(artSize / 2, artSize / 2);
            albumArtContainer.Add(albumArt);

            vinylRim = new ImageView
            {
                Size = new Size(artSize + 6, artSize + 6),
                DesiredWidth = 540,
                DesiredHeight = 540,
                ResourceUrl = Theme.Image("vinyl_rim"),
                ParentOrigin = Tizen.NUI.ParentOrigin.TopLeft,
                PivotPoint = Tizen.NUI.PivotPoint.Center,
                PositionUsesPivotPoint = true,
                Position = new Position(artSize / 2, artSize / 2),
                Opacity = 0.94f,
            };
            albumArtContainer.Add(vinylRim);
            chrome.Add(albumArtContainer);

            // Title: Bold white centered under Album Art
            titleLabel = Widgets.Label(item.Title, 30, Theme.Text, 940, 46, ellipsis: true);
            titleLabel.HorizontalAlignment = HorizontalAlignment.Center;
            titleLabel.Position = new Position((LeftStageW - 940) / 2, 544);
            chrome.Add(titleLabel);

            // Artist: Vibrant Cyan #00F0FF centered under Title
            metaLabel = Widgets.Label(item.Channel ?? "", 22, Theme.AccentCyan, 940, 32, ellipsis: true);
            metaLabel.HorizontalAlignment = HorizontalAlignment.Center;
            metaLabel.Position = new Position((LeftStageW - 940) / 2, 594);
            chrome.Add(metaLabel);

            // Album / Subtitle Info: Dim centered
            var subInfo = Widgets.Label(MetaLine(), 18, Theme.TextDim, 940, 26, ellipsis: true);
            subInfo.HorizontalAlignment = HorizontalAlignment.Center;
            subInfo.Position = new Position((LeftStageW - 940) / 2, 628);
            chrome.Add(subInfo);

            // Timeline: Full-width isolated seekbar
            int trackW = ProgressWidth;
            int trackX = ProgressX;
            int trackY = TimelineY;
            track = Widgets.Rounded(new Color(1f, 1f, 1f, 0.14f), trackW, 6, 3);
            track.Position = new Position(trackX, trackY);
            chrome.Add(track);
            progressFill = Widgets.Rounded(Theme.AccentPink, 0, 6, 3);
            track.Add(progressFill);
            playhead = Widgets.Rounded(Theme.AccentPink, 18, 18, 9);
            playhead.PivotPoint = Tizen.NUI.PivotPoint.Center;
            playhead.PositionUsesPivotPoint = true;
            playhead.Position = new Position(trackX, PlayheadY);
            chrome.Add(playhead);
            timeLabel = Widgets.Label("0:00", 18, Theme.Text, 90, ellipsis: false);
            timeLabel.Position = new Position(trackX - 98, trackY - 8);
            timeLabel.HorizontalAlignment = HorizontalAlignment.End;
            chrome.Add(timeLabel);
            durationLabel = Widgets.Label("0:00", 18, Theme.TextDim, 90, ellipsis: false);
            durationLabel.Position = new Position(trackX + trackW + 12, trackY - 8);
            chrome.Add(durationLabel);

            // Playback Controls Row: Centered with comfortable spacing
            int playSize = 74;
            int standardSize = 56;
            int smallSize = 50;
            int gap = 22;
            int playY = 716;
            int standardY = 725;
            int smallY = 728;

            int totalControlsW = smallSize + gap + standardSize + gap + playSize + gap + standardSize + gap + smallSize + gap + smallSize;
            int startX = (LeftStageW - totalControlsW) / 2;

            shuffleBtn = MakeButton(Action.Shuffle, "shuffle", startX, smallY, smallSize);
            MakeButton(Action.Rewind, "fast_rewind", startX + smallSize + gap, standardY, standardSize);
            playButton = MakeButton(Action.PlayPause, "pause", startX + smallSize + gap + standardSize + gap, playY, playSize);
            int afterPlayX = startX + smallSize + gap + standardSize + gap + playSize + gap;
            MakeButton(Action.Next, "skip_next", afterPlayX, standardY, standardSize);
            repeatBtn = MakeButton(Action.Loop, "repeat", afterPlayX + standardSize + gap, smallY, smallSize);
            repeatOneBadge = Widgets.Rounded(Theme.AccentGold, 20, 20, 10);
            repeatOneBadge.Position = new Position(smallSize - 14, -4);
            var oneLbl = Widgets.Label("1", 12, Color.Black, 20, 20, ellipsis: false);
            oneLbl.HorizontalAlignment = HorizontalAlignment.Center;
            oneLbl.VerticalAlignment = VerticalAlignment.Center;
            repeatOneBadge.Add(oneLbl);
            repeatOneBadge.Hide();
            repeatBtn.View.Add(repeatOneBadge);
            likeBtn = MakeButton(Action.Like, "thumb_up", afterPlayX + standardSize + gap + smallSize + gap, smallY, smallSize);

            // Secondary Action Pills Row (Lyrics first for 1-down/OK quick launch, Video Mode, Quality, Speed, Audio, Info, Stats)
            AddSecondaryPill(Action.Lyrics, "lyrics", T("Lyrics"));
            videoPill = AddSecondaryPill(Action.VideoToggle, "live", T("Video"));
            qualityPill = AddSecondaryPill(Action.Quality, "quality", $"{maxHeight}p");
            speedPill = AddSecondaryPill(Action.Speed, "speed", "1x");
            audioPill = AddSecondaryPill(Action.Audio, "audio_track", T("Audio"));
            audioPill.Available = false;
            AddSecondaryPill(Action.Info, "info_outline", T("Info"));
            AddSecondaryPill(Action.Stats, "stats", T("Stats"));
            LayoutSecondaryPills();

            // Right-Side Playing Next / Queue Panel (shared between Player view and Lyrics Floating Drawer)
            queuePanel = Widgets.Rounded(Theme.Panel, 780, 970, 24);
            queuePanel.Position = new Position(1060, 55);
            Root.Add(queuePanel);

            var queueHeader = Widgets.Label(T("Playing Next"), 28, Theme.Text, 400, 38);
            queueHeader.Position = new Position(36, 24);
            queuePanel.Add(queueHeader);

            queueSubLabel = Widgets.Label(T("Queue & Upcoming Tracks"), 17, Theme.TextDim, 560, 24);
            queueSubLabel.Position = new Position(36, 64);
            queuePanel.Add(queueSubLabel);

            queueClipView = new View { Position = new Position(18, 100), Size = new Size(744, 850), ClippingMode = ClippingModeType.ClipChildren };
            queuePanel.Add(queueClipView);

            queueContainer = new View { Position = new Position(0, 0), Size = new Size(744, 850) };
            queueClipView.Add(queueContainer);

            // Current time badge anchored inside the queue header
            clockBadge = Widgets.Rounded(new Color(0.0f, 0.94f, 1.0f, 0.12f), 116, 36, 12);
            clockBadge.Position = new Position(628, 24);
            clockLabel = Widgets.Label("", 20, Theme.AccentCyan, 116, 36, ellipsis: false);
            clockLabel.HorizontalAlignment = HorizontalAlignment.Center;
            clockLabel.VerticalAlignment = VerticalAlignment.Center;
            clockBadge.Add(clockLabel);
            queuePanel.Add(clockBadge);

            if (queueItems.Count > 0)
            {
                RenderQueueRows();
            }

            tooltip = Widgets.Label("", Theme.SmallSize + 1, Theme.CardTextFocused);
            tooltip.BackgroundColor = Theme.CardInfoFocused;
            Widgets.Round(tooltip, 8);
            tooltip.ParentOrigin = Tizen.NUI.ParentOrigin.TopLeft;
            tooltip.PivotPoint = Tizen.NUI.PivotPoint.TopCenter;
            tooltip.PositionUsesPivotPoint = true;
            tooltip.Hide();
            chrome.Add(tooltip);

            panel = new ListPanel();
            Root.Add(panel);

            statsLabel = Widgets.Label("", Theme.SmallSize, Theme.Text, 820, 270);
            statsLabel.MultiLine = true;
            statsLabel.BackgroundColor = Theme.Scrim;
            Widgets.Round(statsLabel, 10);
            statsLabel.Position = new Position(60, 60);
            Widgets.SetVisible(statsLabel, app.Config.Player.ShowStats);
            Root.Add(statsLabel);

            kineticLyricsView = new KineticLyricsView();
            kineticLyricsView.SetPalette(palette.Primary, palette.Secondary);
            Root.Add(kineticLyricsView);

            // Ultra-minimal top bar shown only in Lyrics Mode (song name + thin progress bar)
            lyricsMinimalBar = new View
            {
                Size = new Size(1920, 56),
                Position = new Position(0, 0),
                BackgroundColor = new Color(0.03f, 0.03f, 0.03f, 0.76f),
            };
            lyricsMinimalTitle = Widgets.Label(FormatMinimalTitle(), 22, new Color(0.922f, 0.906f, 0.839f, 1f), 1560, 36, ellipsis: true);
            lyricsMinimalTitle.Position = new Position(40, 8);
            lyricsMinimalTitle.VerticalAlignment = VerticalAlignment.Center;
            lyricsMinimalBar.Add(lyricsMinimalTitle);

            lyricsMinimalTime = Widgets.Label("0:00 / 0:00", 18, new Color(0.922f, 0.906f, 0.839f, 0.86f), 270, 36, ellipsis: false);
            lyricsMinimalTime.Position = new Position(1610, 8);
            lyricsMinimalTime.HorizontalAlignment = HorizontalAlignment.End;
            lyricsMinimalTime.VerticalAlignment = VerticalAlignment.Center;
            lyricsMinimalBar.Add(lyricsMinimalTime);

            lyricsMinimalTrack = new View
            {
                Position = new Position(0, 52),
                Size = new Size(1920, 4),
                BackgroundColor = new Color(1f, 1f, 1f, 0.16f),
            };
            lyricsMinimalFill = new View
            {
                Position = new Position(0, 0),
                Size = new Size(0, 4),
                BackgroundColor = new Color(0.82f, 0.192f, 0.169f, 0.98f),
            };
            lyricsMinimalTrack.Add(lyricsMinimalFill);
            lyricsMinimalBar.Add(lyricsMinimalTrack);
            lyricsMinimalBar.Hide();
            Root.Add(lyricsMinimalBar);

            // Translucent floating action bar paired with the floating Queue inside Lyrics Mode
            lyricsDrawerBar = Widgets.Rounded(new Color(0.05f, 0.06f, 0.10f, 0.92f), 780, 74, 20);
            lyricsDrawerBar.Position = new Position(1060, 66);
            AddLyricsDrawerPill("arrow_back", T("Player View"), 18);
            lyricsDrawerPlayPill = AddLyricsDrawerPill("pause", T("Pause"), 208);
            AddLyricsDrawerPill("fast_rewind", T("Sync -"), 382);
            AddLyricsDrawerPill("fast_forward", T("Sync +"), 540);
            lyricsDrawerBar.Hide();
            Root.Add(lyricsDrawerBar);

            toast = Widgets.Label("", Theme.TitleSize - 2, Theme.Text, 0, 0);
            toast.BackgroundColor = Theme.Panel;
            Widgets.Round(toast, 12);
            toast.ParentOrigin = Tizen.NUI.ParentOrigin.TopLeft;
            toast.PivotPoint = Tizen.NUI.PivotPoint.TopCenter;
            toast.PositionUsesPivotPoint = true;
            toast.Position = new Position(960, 70);
            toast.Hide();
            Root.Add(toast);
        }

        private SecondaryPill AddSecondaryPill(Action action, string icon, string text)
        {
            int pillH = 42;
            int pillW = Math.Max(104, text.Length * 11 + 52);
            var view = Widgets.Rounded(Theme.GlassButton, pillW, pillH, pillH / 2f);
            view.Position = new Position(0, 822);
            view.PivotPoint = Tizen.NUI.PivotPoint.Center;
            view.PositionUsesPivotPoint = false;

            var border = Widgets.CreateFocusBorder(pillW, pillH, pillH / 2f, Theme.FocusRingCyan, Theme.SurfaceFocused);
            view.Add(border);

            var img = Widgets.Icon(icon, 20, Theme.Text);
            img.Position = new Position(14, 11);
            view.Add(img);

            var lbl = Widgets.Label(text, 15, Theme.Text, pillW - 44, pillH, ellipsis: false);
            lbl.Position = new Position(38, 0);
            lbl.VerticalAlignment = VerticalAlignment.Center;
            view.Add(lbl);

            chrome.Add(view);
            var pill = new SecondaryPill { Action = action, Root = view, Border = border, Icon = img, Label = lbl };
            secondaryButtons.Add(pill);
            return pill;
        }

        private void LayoutSecondaryPills()
        {
            int gap = 12;
            int totalW = 0;
            int visCount = 0;
            foreach (var p in secondaryButtons)
            {
                Widgets.SetVisible(p.Root, p.Available);
                if (p.Available)
                {
                    totalW += (int)p.Root.SizeWidth;
                    visCount++;
                }
            }
            if (visCount > 1) totalW += gap * (visCount - 1);
            int x = (LeftStageW - totalW) / 2;
            foreach (var p in secondaryButtons)
            {
                if (!p.Available) continue;
                p.Root.PositionX = x;
                x += (int)p.Root.SizeWidth + gap;
            }
        }

        private void RefreshSecondaryPills()
        {
            for (int i = 0; i < secondaryButtons.Count; i++)
            {
                var p = secondaryButtons[i];
                if (!p.Available) continue;
                bool f = (focus == Focus.Secondary && i == secondaryIndex);
                bool active = (p.Action == Action.VideoToggle && videoMode) ||
                              (p.Action == Action.Lyrics && lyricsMode) ||
                              (p.Action == Action.Stats && statsLabel != null && statsLabel.Visibility);
                if (f)
                {
                    p.Border.Show();
                    p.Root.BackgroundColor = Theme.SurfaceFocused;
                    p.Label.TextColor = Theme.FocusRingCyan;
                    p.Icon.Color = Theme.FocusRingCyan;
                    p.Root.Scale = new Vector3(1.06f, 1.06f, 1f);
                }
                else
                {
                    p.Border.Hide();
                    p.Root.BackgroundColor = active ? Theme.AccentPink : Theme.GlassButton;
                    p.Label.TextColor = active ? Color.White : Theme.Text;
                    p.Icon.Color = active ? Color.White : Theme.Text;
                    p.Root.Scale = Vector3.One;
                }
            }
        }

        private Button MakeButton(Action action, string icon, int x, int y, int size)
        {
            var view = new View { Position = new Position(x, y), Size = new Size(size, size),
                                  BackgroundColor = action == Action.PlayPause ? Theme.Accent : Theme.GlassButton, PivotPoint = Tizen.NUI.PivotPoint.Center,
                                  PositionUsesPivotPoint = false };
            Widgets.Round(view, size / 2f);
            int iconSize = action == Action.PlayPause ? 36 : 26;
            var img = Widgets.Icon(icon, iconSize, action == Action.PlayPause ? Color.White : Theme.Text);
            img.Position = new Position((size - iconSize) / 2, (size - iconSize) / 2);
            view.Add(img);
            chrome.Add(view);
            View indicator = null;
            if (action == Action.Shuffle || action == Action.Loop || action == Action.Like)
            {
                indicator = Widgets.Rounded(Theme.AccentCyan, 18, 5, 2.5f);
                indicator.Position = new Position(x + (size - 18) / 2, y + size + 6);
                indicator.Hide();
                chrome.Add(indicator);
            }
            var b = new Button { Action = action, View = view, Icon = img, Indicator = indicator };
            buttons.Add(b);
            return b;
        }

        // Right group packed against the right edge; unavailable buttons leave no gap.
        private void LayoutRightButtons()
        {
            int right = ProgressX + ProgressWidth;
            foreach (Button b in rightButtons)
            {
                Widgets.SetVisible(b.View, b.Available);
                if (!b.Available)
                {
                    continue;
                }
                right -= (int)b.View.SizeWidth;
                b.View.PositionX = right;
                right -= 18;
            }
            UpdateIndicators();
        }

        // ---------------------------------------------------------------- lifecycle

        public override void OnShow()
        {
            Window.Instance.BackgroundColor = Color.Transparent;
            buttonIndex = buttons.IndexOf(playButton);
            if (buttonIndex < 0) buttonIndex = 0;
            ShowChrome(Focus.Buttons);
            UpdateIndicators();
            if (tick == null)
            {
                tick = new Timer(250);
                tick.Tick += (s, e) => UiGuard.Tick("PlayerScreen.OnTick", () => { OnTick(); return true; });
                tick.Start();
            }
            if (visualizerTick == null)
            {
                visualizerTick = new Timer(16); // Smooth ~60 FPS GPU visualizer updates
                visualizerTick.Tick += (s, e) => UiGuard.Tick("PlayerScreen.OnVisualizerTick", () => { OnVisualizerTick(); return true; });
                visualizerTick.Start();
            }
            bool wantLyricsEarly = persistentLyricsMode || App.Config.Player.StartInLyricsMode;
            if (wantLyricsEarly && currentLyrics == null && !lyricsLoading && ParseDurationMs(item?.Duration) > 15000)
            {
                UiGuard.Fire("PlayerScreen.LoadLyrics", () => LoadLyricsDataAsync(allowFallback: false));
            }
            if (player == IntPtr.Zero)
            {
                UiGuard.Fire("PlayerScreen.Start", Start);
            }
            else
            {
                UpdateChrome(DateTime.Now);
                ApplyViewMode();
            }
            if (!initialLyricsApplied)
            {
                initialLyricsApplied = true;
                if ((persistentLyricsMode || App.Config.Player.StartInLyricsMode) && App.MinimizedPlayer != this)
                {
                    EnterLyricsMode();
                }
            }
            else if (persistentLyricsMode && App.MinimizedPlayer != this)
            {
                EnterLyricsMode();
            }
        }

        public void StartBackground()
        {
            if (tick == null)
            {
                tick = new Timer(250);
                tick.Tick += (s, e) => UiGuard.Tick("PlayerScreen.OnTick", () => { OnTick(); return true; });
                tick.Start();
            }
            if (player == IntPtr.Zero)
            {
                UiGuard.Fire("PlayerScreen.Start", Start);
            }
        }

        private static float LerpTo(float current, float target, float rate) => current + (target - current) * rate;

        private static float TrackEnv(float current, float target, float attackRate, float releaseRate)
        {
            float rate = target > current ? attackRate : releaseRate;
            return current + (target - current) * Math.Min(1f, rate);
        }

        private bool DetectBeat(float bassRaw, float sensitivity = 0.65f)
        {
            beatHistory.Enqueue(bassRaw);
            beatSum += bassRaw;
            if (beatHistory.Count > 20)
            {
                beatSum -= beatHistory.Dequeue();
            }
            float avg = beatHistory.Count > 0 ? beatSum / beatHistory.Count : 0f;
            float threshold = avg * (1.20f + (1f - sensitivity) * 0.80f);
            long nowMs = System.Diagnostics.Stopwatch.GetTimestamp() * 1000L / System.Diagnostics.Stopwatch.Frequency;
            if (bassRaw > threshold && bassRaw > 0.28f && (nowMs - lastBeatMs) > 200)
            {
                lastBeatMs = nowMs;
                return true;
            }
            return false;
        }

        private void OnVisualizerTick()
        {
            if (closing || (videoMode && !lyricsMode) || waveVisualizer == null) return;

            long nowStamp = System.Diagnostics.Stopwatch.GetTimestamp();
            double rawDtMs = lastVisStamp > 0
                ? (nowStamp - lastVisStamp) * 1000.0 / System.Diagnostics.Stopwatch.Frequency
                : 16.667;
            float dt = (float)Math.Min(3.0, Math.Max(0.25, rawDtMs / 16.667));
            float dtSec = (float)Math.Max(0.004, Math.Min(0.050, rawDtMs / 1000.0));
            lastVisStamp = nowStamp;

            // Poll player clock every 3 frames (~48ms) and interpolate cleanly to 1ms via Stopwatch
            if (player != IntPtr.Zero && (++visStatPollDiv % 3 == 0 || visAnchorPosMs < 0))
            {
                NativeCore.PlayerGetStats(player, out stats);
                if (stats.PositionMs != visAnchorPosMs || stats.State != 3)
                {
                    visAnchorPosMs = stats.PositionMs;
                    visAnchorTick = nowStamp;
                }
            }

            bool isPlaying = (stats.State == 3);
            AudioEnvelope.AudioFrame env = default;
            float bassRaw = 0f, midRaw = 0f, trebleRaw = 0f, overallRaw = 0f;
            long smoothPosMs = Math.Max(0, visAnchorPosMs >= 0 ? visAnchorPosMs : stats.PositionMs);

            if (isPlaying && stats.DurationMs > 0)
            {
                double elapsedMs = visAnchorTick > 0
                    ? (nowStamp - visAnchorTick) * 1000.0 / System.Diagnostics.Stopwatch.Frequency * sessionSpeed
                    : 0.0;
                smoothPosMs = Math.Max(0, (visAnchorPosMs >= 0 ? visAnchorPosMs : stats.PositionMs)
                    + (long)Math.Min(350.0, Math.Max(0.0, elapsedMs)));

                // Monotonic jitter-free clock for Lyrics Mode (never snaps backward during coarse player steps)
                if (pendingSeekMs >= 0)
                {
                    lyricsClockMs = pendingSeekMs;
                    lyricsClockPrimed = true;
                }
                else
                {
                    double stepMs = Math.Min(50.0, Math.Max(1.0, rawDtMs)) * sessionSpeed;
                    if (!lyricsClockPrimed || Math.Abs(stats.PositionMs - lyricsClockMs) > 850.0)
                    {
                        lyricsClockMs = stats.PositionMs;
                        lyricsClockPrimed = true;
                    }
                    else
                    {
                        double prevClock = lyricsClockMs;
                        double adv = lyricsClockMs + stepMs;
                        double drift = stats.PositionMs - adv;
                        if (Math.Abs(drift) > 55.0)
                        {
                            adv += drift * Math.Min(0.20, dtSec * 3.0);
                        }
                        lyricsClockMs = Math.Max(prevClock, adv);
                    }
                }

                env = audioEnvelope != null ? audioEnvelope.SampleAt(smoothPosMs) : default;
                if (env.HasData)
                {
                    bassRaw = Math.Max(env.Bass, env.Transient * 0.85f);
                    midRaw = env.Mid;
                    trebleRaw = env.Treble;
                    overallRaw = env.Loudness;
                }
                else
                {
                    // IUSV idle/fallback harmonic shimmer when initial buffer isn't ready
                    bassRaw = 0.14f;
                    midRaw = 0.12f;
                    trebleRaw = 0.10f;
                    overallRaw = 0.12f;
                }

                // Fast asymmetric envelope tracking: snap straight up onto kicks/drops, glide down smoothly
                float bassAttack = 0.68f * dt;
                float bassRelease = 0.20f * dt;
                float envAttack = 0.55f * dt;
                float envRelease = 0.18f * dt;
                smoothBass = TrackEnv(smoothBass, bassRaw, bassAttack, bassRelease);
                smoothMid = TrackEnv(smoothMid, midRaw, envAttack, envRelease);
                smoothTreble = TrackEnv(smoothTreble, trebleRaw, envAttack, envRelease);
                smoothLoud = TrackEnv(smoothLoud, overallRaw, envAttack, envRelease);
                smoothPulse += (Math.Max(0f, bassRaw - smoothPulse) - smoothPulse) * Math.Min(1f, 0.34f * dt);

                bool beatHit = DetectBeat(bassRaw, 0.65f);
                if (beatHit)
                {
                    beatFlash = 1.0f;
                }
                beatFlash *= (float)Math.Pow(0.76, dt); // Crisp beat flash decay

                waveAngle += (0.020f + smoothLoud * 0.060f + smoothPulse * 0.050f) * dt;

                if (lyricsMode && kineticLyricsView != null)
                {
                    long lyrTime = Math.Max(0, (long)Math.Round(lyricsClockMs) + lyricsOffsetMs);
                    kineticLyricsView.UpdateFrame(lyrTime, dtSec, smoothBass, smoothMid, smoothTreble);
                    return;
                }
            }
            else
            {
                visAnchorTick = nowStamp;
                smoothBass = LerpTo(smoothBass, 0f, 0.15f);
                smoothMid = LerpTo(smoothMid, 0f, 0.15f);
                smoothTreble = LerpTo(smoothTreble, 0f, 0.15f);
                smoothLoud = LerpTo(smoothLoud, 0f, 0.15f);
                smoothPulse = LerpTo(smoothPulse, 0f, 0.20f);
                beatFlash *= 0.75f;
                waveAngle += 0.008f * dt;

                if (lyricsMode && kineticLyricsView != null)
                {
                    long holdMs = pendingSeekMs >= 0 ? pendingSeekMs : (lyricsClockPrimed && stats.PositionMs == 0 ? (long)lyricsClockMs : stats.PositionMs);
                    kineticLyricsView.UpdateFrame(Math.Max(0, holdMs + lyricsOffsetMs), dtSec, smoothBass, smoothMid, smoothTreble);
                    return;
                }
            }

            // Asymmetric per-band tracking so 23ms hits aren't swallowed while decay stays liquid
            float bandAttack = (isPlaying ? 0.68f : 0.22f) * dt;
            float bandRelease = (isPlaying ? 0.20f : 0.18f) * dt;
            sb0 = TrackEnv(sb0, env.HasData ? env.B0 : bassRaw, bandAttack, bandRelease);
            sb1 = TrackEnv(sb1, env.HasData ? env.B1 : bassRaw * 0.9f, bandAttack, bandRelease);
            sb2 = TrackEnv(sb2, env.HasData ? env.B2 : midRaw, bandAttack, bandRelease);
            sb3 = TrackEnv(sb3, env.HasData ? env.B3 : midRaw, bandAttack, bandRelease);
            sb4 = TrackEnv(sb4, env.HasData ? env.B4 : midRaw, bandAttack, bandRelease);
            sb5 = TrackEnv(sb5, env.HasData ? env.B5 : trebleRaw, bandAttack, bandRelease);
            sb6 = TrackEnv(sb6, env.HasData ? env.B6 : trebleRaw, bandAttack, bandRelease);
            sb7 = TrackEnv(sb7, env.HasData ? env.B7 : trebleRaw, bandAttack, bandRelease);

            // 1. Feed energy state + beat flash pulse into existing GPU WaveVisualizerView visuals
            float pulsePeak = Math.Min(1f, Math.Max(smoothPulse * 1.40f, beatFlash * 0.95f));
            waveVisualizer.SetSpectrum(
                sb0, sb1, sb2, sb3,
                sb4, sb5, sb6, sb7,
                smoothLoud, pulsePeak, waveAngle, isPlaying);

            // Ring pulse (IUSV: 1 + bass * ringPulseAmt, bounded above titleLabel at y=544)
            float ringPulse = 1.0f + Math.Min(0.055f, smoothBass * 0.065f);
            waveVisualizer.Scale = new Vector3(ringPulse, ringPulse, 1f);

            // 2. Central Album Art Disc subtle kick pulse (stays upright at 0 deg)
            float discScale = 0.995f + Math.Min(0.055f, smoothBass * 0.032f + beatFlash * 0.025f);
            albumArtContainer.Scale = new Vector3(discScale, discScale, 1f);
            albumArt.Orientation = new Rotation(new Radian(new Degree(0f)), PositionAxis.Z);
            if (vinylRim != null)
            {
                vinylRim.Opacity = 0.64f + Math.Min(0.36f, smoothLoud * 0.22f + beatFlash * 0.22f);
            }

            // 3. Glow bloom synced cleanly to overall energy + beat flash
            if (albumGlow != null)
            {
                float glowAmp = Math.Min(1f, smoothLoud * 0.62f + beatFlash * 0.48f);
                float glowScale = 0.84f + glowAmp * 0.34f;
                albumGlow.Scale = new Vector3(glowScale, glowScale, 1f);
                albumGlow.Opacity = 0.10f + glowAmp * 0.80f;
            }

            // 4. Gentle 60 FPS cosmic space backdrop & drifting starfield
            float sec = dt / 60f;
            starClock += sec * (1f + smoothLoud * 0.65f);
            if (cosmicStars != null)
            {
                cosmicStars.PositionX = 960f + (float)Math.Sin(starClock * 0.14) * 34f;
                cosmicStars.PositionY = 540f + (float)Math.Cos(starClock * 0.11) * 20f;
                cosmicStars.Scale = new Vector3(1.01f + smoothLoud * 0.018f, 1.01f + smoothLoud * 0.018f, 1f);
                cosmicStars.Opacity = 0.66f + (float)Math.Sin(starClock * 0.45) * 0.08f + smoothBass * 0.08f;
            }
            if (starDots != null)
            {
                float driftMult = sec * (1f + smoothLoud * 0.9f);
                for (int i = 0; i < starDots.Length; i++)
                {
                    ref StarDot s = ref starDots[i];
                    s.X += s.Vx * driftMult;
                    s.Y += s.Vy * driftMult;
                    if (s.X < -6f) s.X += 1932f; else if (s.X > 1926f) s.X -= 1932f;
                    if (s.Y < -6f) s.Y += 1092f; else if (s.Y > 1086f) s.Y -= 1092f;
                    s.View.PositionX = s.X;
                    s.View.PositionY = s.Y;
                    float twinkle = 0.48f + 0.52f * (0.5f + 0.5f * (float)Math.Sin(starClock * s.Freq + s.Phase));
                    s.View.Opacity = Math.Min(1f, s.BaseAlpha * twinkle + beatFlash * 0.20f);
                }
            }
        }

        private async Task Start()
        {
            int myGen = ++startGen;
            IntPtr window = App.EcoreWindow;
#pragma warning disable CS0618
            int w = (int)Window.Instance.WindowSize.Width, h = (int)Window.Instance.WindowSize.Height;
#pragma warning restore CS0618
            long start = resumeMs;
            resumeMs = 0;
            if (start > 0)
            {
                Toast(T("Resuming at {0}", Format(start)));
                noSkipUntil = DateTime.Now.AddSeconds(3);
            }
            // Start Song Mode at lightweight <=360p so ESPlayer prepares audio rapidly; Video Mode uses maxHeight.
            int streamHeight = videoMode ? maxHeight : Math.Min(maxHeight, 360);
            string codecs = App.Config.Player.Codecs;
            string audio = audioTrack;
            ShowLoading(T("Loading..."), opaque: !videoMode && !lyricsMode);
            await lastTeardown;
            if (closing || myGen != startGen)
            {
                return;
            }
            IntPtr created = await Task.Run(() => NativeCore.PlayerCreateYouTube(window, w, h, item.Id, streamHeight, codecs, start, audio));
            if (created == IntPtr.Zero && !videoMode && streamHeight < maxHeight && !closing && myGen == startGen)
            {
                created = await Task.Run(() => NativeCore.PlayerCreateYouTube(window, w, h, item.Id, maxHeight, codecs, start, audio));
            }
            if (closing || myGen != startGen)
            {
                Release(created);
                return;
            }
            player = created;
            if (player == IntPtr.Zero)
            {
                ShowError(YouTube.LastPlayError());
                return;
            }
            if (audioEnvelope == null && !string.IsNullOrEmpty(item?.Id))
            {
                audioEnvelope = new AudioEnvelope(item.Id);
            }
            if (App.Config.SponsorBlockEnabled && segments.Count == 0)
            {
                UiGuard.Fire("PlayerScreen.LoadSegments", LoadSegments);
            }
            UiGuard.Fire("PlayerScreen.LoadDetails", LoadDetails);
            UiGuard.Fire("PlayerScreen.LoadSuggestions", LoadSuggestions);
            info = YouTube.Playback(player);
            live = info.Live;
            string finalTitle = !string.IsNullOrEmpty(info.Title) ? info.Title : (item?.Title ?? "");
            if (!string.IsNullOrEmpty(finalTitle))
            {
                titleLabel.Text = finalTitle;
            }
            if (lyricsMinimalTitle != null)
            {
                lyricsMinimalTitle.Text = FormatMinimalTitle();
            }
            kineticLyricsView?.SetTrackInfo(ActiveSongTitle(), MetaLine(), lyricsLoading);
            if (!lyricsLoading && (!lyricsFetchedWithInfo || currentLyrics == null))
            {
                UiGuard.Fire("PlayerScreen.LoadLyricsAfterInfo", () => LoadLyricsDataAsync(allowFallback: true));
            }
            metaLabel.Text = MetaLine();
            if (qualityPill != null)
            {
                int qh = !videoMode ? maxHeight : (info.Current != null ? info.Current.Height : maxHeight);
                qualityPill.Label.Text = qh == 2160 ? "4K" : qh == 1440 ? "2K" : $"{qh}p";
            }
            if (audioPill != null)
            {
                audioPill.Available = info.AudioTracks != null && info.AudioTracks.Count > 1;
                LayoutSecondaryPills();
            }
            LayoutBars();
            if (sessionSpeed != 1.0 && !live)
            {
                IntPtr p = player;
                double s = sessionSpeed;
                _ = Task.Run(async () =>
                {
                    await Task.Delay(1500);  // the rate applies once prepared
                    NativeCore.PlayerSetRate(p, s);
                });
            }
            UiGuard.Fire("PlayerScreen.PrepopulateQueue", () => PrepopulateQueue());
        }

        private async Task PrepopulateQueue()
        {
            if (queueLoading) return;
            if (queueItems.Count > 0 && !string.IsNullOrEmpty(lyricsBrowseId)) return;
            queueLoading = true;
            try
            {
                var (nextQueue, lyricsId) = await YouTube.NextMusicAsync(item.Id, item.PlaylistId);
                if (!string.IsNullOrEmpty(lyricsId))
                {
                    lyricsBrowseId = lyricsId;
                    if (currentLyrics == null && !lyricsLoading)
                    {
                        UiGuard.Fire("PlayerScreen.LoadLyricsFromBrowse", () => LoadLyricsDataAsync(allowFallback: true));
                    }
                }
                if (queueItems.Count == 0 && nextQueue != null && nextQueue.Count > 0)
                {
                    PopulateQueue(nextQueue);
                    return;
                }
            }
            catch (Exception ex)
            {
                Tizen.Log.Error("YesMusic", "PrepopulateQueue NextMusic: " + ex.Message);
            }
            finally
            {
                queueLoading = false;
            }

            if (queueItems.Count == 0 && InList && !string.IsNullOrEmpty(item.PlaylistId))
            {
                try
                {
                    FeedPage page = await YouTube.Playlist(item.Id, item.PlaylistId);
                    if (page != null && page.Items.Count > 0)
                    {
                        PopulateQueue(page.Items);
                        return;
                    }
                }
                catch { }
            }

            if (queueItems.Count == 0)
            {
                try
                {
                    var fallback = await YouTube.SearchMusicAsync("top songs");
                    if (fallback != null && fallback.Items.Count > 0) PopulateQueue(fallback.Items);
                }
                catch { }
            }
        }

        private void ShowError(PlayError e)
        {
            ShowLoading("", opaque: true);
            spin.Stop();
            spinner.Hide();
            stateLabel.MultiLine = true;
            stateLabel.Size = new Size(1600, 440);
            stateLabel.Position = new Position(160, 340);
            var (title, hint) = ErrorTexts(e);
            // YouTube's own message says which case it is (private, members only, bot check...); else the technical one.
            string why = e.Reason.Length > 0 ? e.Reason : e.Kind == "player" || e.Kind == "other" || e.Kind == "formats" ? e.Detail : "";
            var lines = new List<string> { title };
            if (why.Length > 0)
            {
                lines.Add(why);
            }
            if (hint.Length > 0)
            {
                lines.Add(hint);
            }
            lines.Add(T("Back to return"));
            stateLabel.Text = string.Join("\n\n", lines);
        }

        private static (string Title, string Hint) ErrorTexts(PlayError e)
        {
            switch (e.Kind)
            {
                case "login":
                    return e.SignedIn
                        ? (T("YouTube refused this video, even with your account"),
                           T("YouTube may be flagging your network as a bot. Wait a while, or restart your router to get a new IP address."))
                        : (T("YouTube asks you to sign in to watch this video"), T("Sign in from the Account screen, then try again."));
                case "age":
                    return (T("This video is age-restricted"),
                            e.SignedIn ? T("Your YouTube account must be age-verified to watch it.")
                                       : T("Sign in with an age-verified account, then try again."));
                case "upcoming":
                    return (T("This live has not started yet"), "");
                case "unplayable":
                    return (T("YouTube does not allow this video to be played here"), "");
                case "unavailable":
                    return (T("This video is unavailable"), "");
                case "rate_limited":
                    return (T("YouTube is receiving too many requests from your network"), T("Wait a few minutes, then try again."));
                case "http":
                    return (T("YouTube answered with an error ({0})", e.Status.Replace("HTTP_", "")), T("Try again later."));
                case "network":
                    return (T("Cannot reach YouTube"), T("Check the TV's internet connection."));
                case "formats":
                    return (T("No video format this TV can play"), T("Try other video codecs in Settings > Player."));
                case "player":
                    return (T("The TV's player refused this video"), "");
                default:
                    return (T("Cannot play this video"), "");
            }
        }

        private string MetaLine()
        {
            if (details != null && !string.IsNullOrEmpty(details.Channel)) return details.Channel;
            if (!string.IsNullOrEmpty(item.Channel)) return item.Channel;
            return T("Music Track");
        }

        // "Channel  •  1,2 M de vues  •  12 mars 2023" (description panel).
        private string ChannelLine()
        {
            string channel = details != null && details.Channel.Length > 0 ? details.Channel
                           : !string.IsNullOrEmpty(item.Channel) ? item.Channel : info.Author;
            string meta = MetaLine();
            return meta.Length > 0 ? channel + "  •  " + meta : channel;
        }

        // Where to start: the furthest of our own saved position and the account's progress as YouTube reports
        // it on the card (watched on another device); nearly finished or barely started videos start over.
        private static long ResumePoint(VideoItem v)
        {
            long local = LocalStore.ResumePosition(v.Id);
            if (LocalStore.Progress(v.Id) >= 0.99)
            {
                local = 0;
            }
            long duration = ParseDuration(v.Duration);
            long remote = v.WatchedPercent > 0 && v.WatchedPercent < 95 && duration > 0 ? duration * v.WatchedPercent / 100 : 0;
            long start = Math.Max(local, remote);
            return start > 30000 && (duration <= 0 || start < duration - 30000) ? start : 0;
        }

        // "1:02:03" / "12:34" -> ms; 0 when not a duration ("EN DIRECT", "MIX"...).
        private static long ParseDuration(string text)
        {
            long ms = 0;
            foreach (string part in (text ?? "").Split(':'))
            {
                if (!int.TryParse(part, out int n))
                {
                    return 0;
                }
                ms = ms * 60 + n;
            }
            return ms * 1000;
        }

        // ---------------------------------------------------------------- actions row (channel, subscribe, like)

        private Chip AddChip(Social kind, string icon, string text)
        {
            var view = new View { Size = new Size(200, ChipH), Position = new Position(0, ActionsY),
                                  PivotPoint = Tizen.NUI.PivotPoint.Center, PositionUsesPivotPoint = false };
            Widgets.Round(view, ChipH / 2f);
            ImageView image = null;
            if (kind == Social.Channel)
            {
                image = Widgets.Artwork(48, 48, 24, Theme.SurfaceHigh);
                image.Position = new Position(8, 8);
            }
            else if (icon != null)
            {
                image = Widgets.Icon(icon, 36, Theme.Text);
                image.Position = new Position(22, 14);
            }
            if (image != null)
            {
                view.Add(image);
            }
            var label = Widgets.Label(text, Theme.BodySize + 1, Theme.Text, 600, ChipH);
            label.VerticalAlignment = VerticalAlignment.Center;
            label.Position = new Position(image != null ? (kind == Social.Channel ? 70 : 68) : 30, 0);
            view.Add(label);
            chrome.Add(view);
            var chip = new Chip { Kind = kind, View = view, Image = image, Label = label };
            chips.Add(chip);
            return chip;
        }

        // Widths from the text length (a label's natural size is not known before layout), left to right.
        private void LayoutChips()
        {
            int x = ProgressX;
            foreach (Chip c in chips)
            {
                if (!c.View.Visibility)
                {
                    continue;
                }
                string text = c.Label.Text ?? "";
                int width = (int)c.Label.PositionX + Math.Max(40, (int)(text.Length * (Theme.BodySize + 1) * 0.53f)) + 30;
                width = Math.Min(c.Kind == Social.Channel ? 640 : 360, width);
                c.View.SizeWidth = width;
                c.Label.SizeWidth = width - c.Label.PositionX - 24;
                c.View.PositionX = x;
                x += width + 18;
            }
            RefreshChips();
        }

        private void RefreshChips()
        {
            for (int i = 0; i < chips.Count; i++)
            {
                Chip c = chips[i];
                bool f = focus == Focus.Actions && i == chipIndex;
                // Unfocused: glass pills, red "S'abonner" as on YouTube; liked / disliked thumbs turn red.
                c.View.BackgroundColor = f ? Theme.CardInfoFocused
                                       : c.Kind == Social.Subscribe && !c.Active ? Theme.Accent : Theme.GlassButton;
                c.Label.TextColor = f ? Theme.CardTextFocused : Theme.Text;
                if (c.Image != null && c.Kind != Social.Channel)
                {
                    c.Image.Color = c.Active ? Theme.Accent : f ? new Color(0.16f, 0.16f, 0.16f, 1f) : Color.White;
                }
                c.View.Scale = f ? new Vector3(1.06f, 1.06f, 1f) : Vector3.One;
            }
        }

        private Chip ChipOf(Social kind) => chips.Find(c => c.Kind == kind);

        private void MoveChip(int delta)
        {
            int i = chipIndex;
            do
            {
                i += delta;
            }
            while (i >= 0 && i < chips.Count && !chips[i].View.Visibility);
            if (i >= 0 && i < chips.Count)
            {
                chipIndex = i;
            }
            RefreshChips();
        }

        private async Task LoadDetails()
        {
            VideoDetails d = await YouTube.Details(item.Id);
            if (closing || d.Error != null)
            {
                return;
            }
            details = d;
            if (d.ChannelId.Length == 0)
            {
                d.ChannelId = info.ChannelId ?? "";   // videoDetails.channelId from the player answer
            }
            metaLabel.Text = MetaLine();
            Chip channel = ChipOf(Social.Channel);
            if (channel != null)
            {
                if (d.Channel.Length > 0)
                {
                    channel.Label.Text = d.Subscribers.Length > 0 ? d.Channel + "  •  " + d.Subscribers : d.Channel;
                }
                if (d.ChannelAvatar.Length > 0)
                {
                    channel.Image.ResourceUrl = d.ChannelAvatar;
                }
            }
            Chip sub = ChipOf(Social.Subscribe);
            if (sub != null)
            {
                sub.Active = d.Subscribed == 1;
                Widgets.SetVisible(sub.View, d.ChannelId.Length > 0);
            }
            Chip like = ChipOf(Social.Like), dislike = ChipOf(Social.Dislike);
            if (like != null) like.View.Show();
            if (dislike != null) dislike.View.Show();
            if (likeBtn?.Icon != null)
            {
                likeBtn.Icon.Color = d.LikeStatus == "LIKE" ? Theme.Accent : Theme.Text;
            }
            UpdateSocial();
        }

        // Texts and states of the subscribe / like / dislike chips from `details`.
        private void UpdateSocial()
        {
            Chip sub = ChipOf(Social.Subscribe), like = ChipOf(Social.Like), dislike = ChipOf(Social.Dislike);
            if (sub == null || like == null || dislike == null) return;
            sub.Label.Text = sub.Active ? T("Subscribed") : T("Subscribe");
            like.Active = details.LikeStatus == "LIKE";
            dislike.Active = details.LikeStatus == "DISLIKE";
            like.Label.Text = details.Likes >= 0 ? FormatCount(details.Likes) : T("Like");
            dislike.Label.Text = details.Dislikes >= 0 ? FormatCount(details.Dislikes) : T("Dislike");
            if (likeBtn?.Icon != null)
            {
                likeBtn.Icon.Color = details.LikeStatus == "LIKE" ? Theme.Accent : Theme.Text;
            }
            LayoutChips();
        }

        private void ActivateChip(Chip c)
        {
            if (c.Kind == Social.Channel)
            {
                string id = details != null && details.ChannelId.Length > 0 ? details.ChannelId : info.ChannelId;
                if (string.IsNullOrEmpty(id))
                {
                    Toast(T("Channel unavailable"));
                    return;
                }
                string name = details != null && details.Channel.Length > 0 ? details.Channel : item.Channel;
                App.Replace(new ChannelScreen(App, id, name, details?.ChannelAvatar, details?.Subscribed ?? -1));
                return;
            }
            if (!signedIn)
            {
                Toast(c.Kind == Social.Subscribe ? T("Sign in (Account menu) to subscribe") : T("Sign in (Account menu) to rate videos"));
                return;
            }
            if (details == null || socialBusy)
            {
                return;
            }
            UiGuard.Fire("PlayerScreen.social", () => c.Kind == Social.Subscribe ? ToggleSubscribe(c) : Rate(c.Kind == Social.Like ? "LIKE" : "DISLIKE"));
        }

        private async Task ToggleSubscribe(Chip c)
        {
            socialBusy = true;
            bool subscribe = !c.Active;
            c.Active = subscribe;   // optimistic
            UpdateSocial();
            string error = await YouTube.Subscribe(details.ChannelId, subscribe);
            socialBusy = false;
            if (closing)
            {
                return;
            }
            if (error != null)
            {
                c.Active = !subscribe;
                UpdateSocial();
                Toast(T("Subscription failed"));
                return;
            }
            details.Subscribed = subscribe ? 1 : 0;
            App.Home.InvalidateRows();
            Toast(subscribe ? T("Subscription added") : T("Subscription removed"));
        }

        // Pressing the current rating again removes it; counts follow (they are estimates anyway).
        private async Task Rate(string wanted)
        {
            socialBusy = true;
            string before = details.LikeStatus;
            long likes = details.Likes, dislikes = details.Dislikes;
            string next = before == wanted ? "INDIFFERENT" : wanted;
            Adjust(before, -1);
            Adjust(next, +1);
            details.LikeStatus = next;
            UpdateSocial();
            string error = await YouTube.Rate(item.Id, next == "LIKE" ? "like" : next == "DISLIKE" ? "dislike" : "none");
            socialBusy = false;
            if (closing)
            {
                return;
            }
            if (error != null)
            {
                details.LikeStatus = before;
                details.Likes = likes;
                details.Dislikes = dislikes;
                UpdateSocial();
                Toast(T("Failed: {0}", error));
            }
        }

        private void Adjust(string status, int delta)
        {
            if (status == "LIKE" && details.Likes >= 0)
            {
                details.Likes = Math.Max(0, details.Likes + delta);
            }
            else if (status == "DISLIKE" && details.Dislikes >= 0)
            {
                details.Dislikes = Math.Max(0, details.Dislikes + delta);
            }
        }

        private void ShowLoading(string text, bool opaque)
        {
            if (lyricsMode)
            {
                return;
            }
            stateLabel.Text = text;
            stateLabel.Show();
            if (!spinner.Visibility)
            {
                spinner.Show();
                spin.Play();
            }
            if (opaque)
            {
                backdrop.Show();
            }
        }

        private void HideLoading()
        {
            if (videoMode || lyricsMode)
            {
                backdrop?.Hide();
            }
            if (!stateLabel.Visibility)
            {
                return;
            }
            stateLabel.Hide();
            spinner.Hide();
            spin.Stop();
        }

        private async Task LoadSuggestions()
        {
            if (queueLoading) return;
            if (queueItems.Count > 0 && !string.IsNullOrEmpty(lyricsBrowseId)) return;
            queueLoading = true;
            try
            {
                var (nextQueue, lyricsId) = await YouTube.NextMusicAsync(item.Id, item.PlaylistId);
                if (!string.IsNullOrEmpty(lyricsId))
                {
                    lyricsBrowseId = lyricsId;
                    if (currentLyrics == null && !lyricsLoading)
                    {
                        UiGuard.Fire("PlayerScreen.LoadLyricsFromBrowse", () => LoadLyricsDataAsync(allowFallback: true));
                    }
                }
                if (queueItems.Count == 0 && nextQueue != null && nextQueue.Count > 0)
                {
                    PopulateQueue(nextQueue);
                    return;
                }
            }
            catch (Exception) { }
            finally
            {
                queueLoading = false;
            }

            if (queueItems.Count == 0)
            {
                try
                {
                    FeedPage trending = await YouTube.Search("trending music");
                    if (trending != null && trending.Items.Count > 0)
                    {
                        PopulateQueue(trending.Items);
                    }
                }
                catch (Exception) { }
            }
        }

        private bool IsPlayableQueueCandidate(VideoItem itm)
        {
            return itm != null && itm.IsPlayableTrack && itm.Id != item?.Id;
        }

        private void PopulateQueue(List<VideoItem> items)
        {
            if (items == null) return;
            foreach (var itm in items)
            {
                if (IsPlayableQueueCandidate(itm) && !queueItems.Exists(q => q.Id == itm.Id))
                {
                    queueItems.Add(itm);
                }
            }
            RenderQueueRows();
        }

        private void RenderQueueRows()
        {
            if (queueContainer == null) return;
            foreach (var r in queueRowViews)
            {
                queueContainer.Remove(r);
                r.Dispose();
            }
            queueRowViews.Clear();

            int y = 14;
            int count = queueItems.Count;
            for (int i = 0; i < count; i++)
            {
                var qItem = queueItems[i];
                var rowView = Widgets.Rounded(Theme.SurfaceHigh, 684, 82, 16);
                rowView.Position = new Position(24, y);
                rowView.PivotPoint = Tizen.NUI.PivotPoint.Center;
                rowView.PositionUsesPivotPoint = false;

                var border = Widgets.CreateFocusBorder(684, 82, 16, Theme.FocusRingCyan);
                rowView.Add(border);

                string qThumbUrl = YouTube.UpgradeThumb(qItem.Thumbnail, qItem.Id, 544);
                var qThumb = Widgets.Artwork(58, 58, 12);
                qThumb.Position = new Position(12, 12);
                qThumb.ResourceUrl = qThumbUrl;
                rowView.Add(qThumb);

                var qTitle = Widgets.Label(qItem.Title, Theme.BodySize - 2, Theme.Text, 540, 32, ellipsis: false);
                qTitle.Position = new Position(82, 12);
                rowView.Add(qTitle);

                var qArtist = Widgets.Label(qItem.Channel + (string.IsNullOrEmpty(qItem.Duration) ? "" : " • " + qItem.Duration), Theme.SmallSize - 2, Theme.TextDim, 540, 24, ellipsis: false);
                qArtist.Position = new Position(82, 44);
                rowView.Add(qArtist);

                queueContainer.Add(rowView);
                queueRowViews.Add(rowView);
                y += 92;
            }
            queueContainer.SizeHeight = Math.Max(840, y);
            RefreshQueue();
        }

        private void RefreshQueue()
        {
            if (queueRowViews.Count == 0) return;
            for (int i = 0; i < queueRowViews.Count; i++)
            {
                bool f = (focus == Focus.Queue || (lyricsMode && lyricsDrawerOpen && lyricsDrawerRow == 1)) && i == queueIndex;
                queueRowViews[i].BackgroundColor = f ? Theme.SurfaceFocused : Theme.SurfaceHigh;
                queueRowViews[i].Scale = f ? new Vector3(1.02f, 1.02f, 1f) : Vector3.One;
                if (queueRowViews[i].ChildCount > 0 && queueRowViews[i].GetChildAt(0) is View border)
                {
                    if (f) border.Show(); else border.Hide();
                }
                if (queueRowViews[i].ChildCount > 2 && queueRowViews[i].GetChildAt(2) is TextLabel qTitle)
                {
                    qTitle.TextColor = f ? Theme.AccentCyan : Theme.Text;
                    Widgets.EnableMarquee(qTitle, f && Widgets.NeedsScroll(qTitle.Text, Theme.BodySize - 2, 530));
                }
                if (queueRowViews[i].ChildCount > 3 && queueRowViews[i].GetChildAt(3) is TextLabel qArtist)
                {
                    qArtist.TextColor = f ? Color.White : Theme.TextDim;
                }
            }

            if ((focus == Focus.Queue || (lyricsMode && lyricsDrawerOpen && lyricsDrawerRow == 1)) && queueContainer != null)
            {
                int targetOffset = Math.Max(0, (queueIndex - 3) * 92);
                int maxOffset = Math.Max(0, (queueRowViews.Count * 92) - (lyricsDrawerOpen ? 740 : 800));
                if (targetOffset > maxOffset) targetOffset = maxOffset;
                queueContainer.PositionY = -targetOffset;
            }
        }

        private void ToggleVideoMode()
        {
            videoMode = !videoMode;
            ApplyViewMode();
            Toast(videoMode ? T("Video Mode") : T("Song Mode"));
            UpdateIndicators();
            if (videoMode && (info?.Current == null || info.Current.Height < maxHeight))
            {
                Restart();
            }
            else if (!videoMode && player == IntPtr.Zero)
            {
                Restart();
            }
        }

        private void ApplyViewMode()
        {
            if (lyricsMode)
            {
                backdrop?.Hide();
                chrome?.Hide();
                barA?.Hide();
                barB?.Hide();
                if (!lyricsDrawerOpen)
                {
                    queuePanel?.Hide();
                    lyricsDrawerBar?.Hide();
                }
                if (videoPill != null)
                {
                    videoPill.Label.Text = videoMode ? T("Song Mode") : T("Video");
                }
                RefreshSecondaryPills();
                return;
            }
            lyricsDrawerOpen = false;
            lyricsDrawerBar?.Hide();
            if (queuePanel != null)
            {
                queuePanel.Position = new Position(1060, 55);
                queuePanel.SizeHeight = 970;
                queuePanel.BackgroundColor = Theme.Panel;
                if (queueClipView != null) queueClipView.SizeHeight = 850;
            }
            if (videoMode)
            {
                Window.Instance.BackgroundColor = Color.Transparent;
                backdrop?.Hide();
                albumArtContainer?.Hide();
                albumGlow?.Hide();
                ambientContainer?.Hide();
                queuePanel?.Hide();
                if (focus == Focus.Queue) focus = Focus.Buttons;
                chromeUntil = DateTime.Now.AddSeconds(App.Config.Player.OsdTimeoutSeconds);
                LayoutBars();
            }
            else
            {
                barA?.Hide();
                barB?.Hide();
                backdrop?.Show();
                albumArtContainer?.Show();
                albumGlow?.Show();
                ambientContainer?.Show();
                queuePanel?.Show();
                chrome?.Show();
                chromeUntil = DateTime.MaxValue;
            }
            if (videoPill != null)
            {
                videoPill.Label.Text = videoMode ? T("Song Mode") : T("Video");
            }
            RefreshSecondaryPills();
        }

        private void ToggleShuffle()
        {
            shuffleEnabled = !shuffleEnabled;
            if (shuffleEnabled)
            {
                if (queueItems.Count > 1)
                {
                    var rng = new Random();
                    int n = queueItems.Count;
                    while (n > 1)
                    {
                        n--;
                        int k = rng.Next(n + 1);
                        var val = queueItems[k];
                        queueItems[k] = queueItems[n];
                        queueItems[n] = val;
                    }
                    RenderQueueRows();
                }
                Toast(T("Shuffle On"));
            }
            else
            {
                Toast(T("Shuffle Off"));
            }
            UpdateIndicators();
        }

        private void CycleRepeat()
        {
            repeatMode = (repeatMode + 1) % 3;
            if (repeatMode == 0)
            {
                loopVideoId = null;
                Toast(T("Repeat Off"));
            }
            else if (repeatMode == 1)
            {
                loopVideoId = null;
                Toast(T("Repeat All"));
            }
            else
            {
                loopVideoId = item.Id;
                Toast(T("Repeat One"));
            }
            UpdateIndicators();
        }

        private static long ParseDurationMs(string dur)
        {
            if (string.IsNullOrWhiteSpace(dur)) return 0;
            var parts = dur.Trim().Split(':');
            long sec = 0;
            for (int i = 0; i < parts.Length; i++)
            {
                if (!long.TryParse(parts[i], out long v)) return 0;
                sec = sec * 60 + v;
            }
            return sec * 1000L;
        }

        private string ActiveSongTitle()
        {
            if (!string.IsNullOrEmpty(info?.Title)) return info.Title;
            return item?.Title ?? "";
        }

        private string FormatMinimalTitle()
        {
            string t = ActiveSongTitle();
            string a = MetaLine();
            if (!string.IsNullOrEmpty(a) && !string.Equals(t, a, StringComparison.OrdinalIgnoreCase))
            {
                return $"{t}   —   {a}";
            }
            return t;
        }

        private async Task LoadLyricsDataAsync(bool allowFallback)
        {
            if (closing || item == null || lyricsLoading) return;
            long dur = stats.DurationMs > 0 ? stats.DurationMs : ParseDurationMs(item.Duration);
            bool durMismatch = currentLyrics != null && dur > 15000 && currentLyrics.MatchedDurationSec > 0 &&
                               Math.Abs((dur / 1000.0) - currentLyrics.MatchedDurationSec) > 6.0 &&
                               Math.Abs(lyricsFetchedDurMs - dur) > 4000;
            bool hasInfo = player != IntPtr.Zero && info != null &&
                           (!string.IsNullOrEmpty(info.Title) || (info.Captions != null && info.Captions.Count > 0));
            bool canUpgrade = hasInfo && !lyricsFetchedWithInfo;
            if (currentLyrics != null && lyricsLoadedForId == item.Id && !durMismatch && !canUpgrade)
            {
                kineticLyricsView?.SetLyrics(currentLyrics, false);
                return;
            }

            lyricsLoading = true;
            lyricsFetchedDurMs = dur;
            if (hasInfo) lyricsFetchedWithInfo = true;
            kineticLyricsView?.SetTrackInfo(ActiveSongTitle(), MetaLine(), true);
            try
            {
                string titleOverride = ActiveSongTitle();
                string artistOverride = !string.IsNullOrEmpty(info?.Author) ? info.Author : MetaLine();
                var data = await LyricsService.FetchLyricsAsync(
                    item, dur, allowFallback ? lyricsBrowseId : null,
                    titleOverride, artistOverride, info?.Captions, bypassCache: canUpgrade,
                    sponsorSegments: segments);
                if (closing) return;
                if (data != null && data.Lines.Count > 0)
                {
                    currentLyrics = data;
                    lyricsLoadedForId = item.Id;
                    kineticLyricsView?.SetLyrics(currentLyrics, false);
                }
                else
                {
                    kineticLyricsView?.SetLyrics(null, false);
                }
            }
            catch (Exception ex)
            {
                Tizen.Log.Error("YesMusic", "LoadLyricsDataAsync: " + ex.Message);
                if (!closing) kineticLyricsView?.SetLyrics(null, false);
            }
            finally
            {
                lyricsLoading = false;
            }
        }

        private SecondaryPill AddLyricsDrawerPill(string icon, string text, int x)
        {
            int pillH = 44;
            int pillW = Math.Max(130, text.Length * 11 + 52);
            var view = Widgets.Rounded(Theme.GlassButton, pillW, pillH, pillH / 2f);
            view.Position = new Position(x, 15);
            view.PivotPoint = Tizen.NUI.PivotPoint.Center;
            view.PositionUsesPivotPoint = false;

            var border = Widgets.CreateFocusBorder(pillW, pillH, pillH / 2f, Theme.FocusRingCyan, Theme.SurfaceFocused);
            view.Add(border);

            var img = Widgets.Icon(icon, 20, Theme.Text);
            img.Position = new Position(14, 12);
            view.Add(img);

            var lbl = Widgets.Label(text, 16, Theme.Text, pillW - 44, pillH, ellipsis: false);
            lbl.Position = new Position(38, 0);
            lbl.VerticalAlignment = VerticalAlignment.Center;
            view.Add(lbl);

            lyricsDrawerBar.Add(view);
            var pill = new SecondaryPill { Root = view, Border = border, Icon = img, Label = lbl };
            lyricsDrawerPills.Add(pill);
            return pill;
        }

        private void PeekLyricsMinimalBar(double seconds = 3.5)
        {
            if (!lyricsMode || lyricsMinimalBar == null) return;
            lyricsBarUntil = DateTime.Now.AddSeconds(seconds);
            lyricsMinimalBar.Show();
            lyricsMinimalBar.RaiseToTop();
            UpdateMinimalBar();
        }

        private void ToggleLyricsDrawer(bool open)
        {
            lyricsDrawerOpen = open;
            if (!open)
            {
                lyricsDrawerBar?.Hide();
                queuePanel?.Hide();
                PeekLyricsMinimalBar(3.5);
                return;
            }

            if (lyricsDrawerPlayPill != null)
            {
                bool paused = stats.State == 4;
                lyricsDrawerPlayPill.Label.Text = paused ? T("Play") : T("Pause");
                lyricsDrawerPlayPill.Icon.ResourceUrl = Theme.Icon(paused ? "play" : "pause");
            }
            if (lyricsDrawerBar != null)
            {
                lyricsDrawerBar.Show();
                lyricsDrawerBar.RaiseToTop();
            }
            if (queuePanel != null)
            {
                queuePanel.Position = new Position(1060, 152);
                queuePanel.SizeHeight = 874;
                queuePanel.BackgroundColor = new Color(0.05f, 0.06f, 0.10f, 0.92f);
                if (queueClipView != null) queueClipView.SizeHeight = 754;
                queuePanel.Show();
                queuePanel.RaiseToTop();
            }
            lyricsDrawerRow = queueItems.Count > 0 ? 1 : 0;
            if (queueIndex < 0 || queueIndex >= queueItems.Count) queueIndex = 0;
            RefreshLyricsDrawer();
            RefreshQueue();
            PeekLyricsMinimalBar(8.0);
        }

        private void RefreshLyricsDrawer()
        {
            for (int i = 0; i < lyricsDrawerPills.Count; i++)
            {
                var p = lyricsDrawerPills[i];
                bool f = lyricsDrawerOpen && lyricsDrawerRow == 0 && i == lyricsDrawerActionIdx;
                p.Root.BackgroundColor = f ? Theme.SurfaceFocused : Theme.GlassButton;
                p.Root.Scale = f ? new Vector3(1.06f, 1.06f, 1f) : Vector3.One;
                if (f) p.Border.Show(); else p.Border.Hide();
                p.Label.TextColor = f ? Theme.AccentCyan : Theme.Text;
                p.Icon.Color = f ? Theme.FocusRingCyan : Theme.Text;
            }
        }

        private void EnterLyricsMode()
        {
            lyricsMode = true;
            persistentLyricsMode = true;
            lyricsDrawerOpen = false;

            HideLoading();
            backdrop?.Hide();
            chrome?.Hide();
            queuePanel?.Hide();
            lyricsDrawerBar?.Hide();
            barA?.Hide();
            barB?.Hide();
            tooltip?.Hide();
            statsLabel?.Hide();
            infoPanel?.Hide();
            panel?.Hide();
            Window.Instance.BackgroundColor = Color.Black;

            if (lyricsMinimalTitle != null)
            {
                lyricsMinimalTitle.Text = FormatMinimalTitle();
            }

            kineticLyricsView.ResetStage();
            kineticLyricsView.SetTrackInfo(ActiveSongTitle(), MetaLine(), lyricsLoading);
            if (currentLyrics != null)
            {
                kineticLyricsView.SetLyrics(currentLyrics, false);
            }
            else if (!lyricsLoading)
            {
                UiGuard.Fire("PlayerScreen.LoadLyricsEnter", () => LoadLyricsDataAsync(allowFallback: true));
            }

            kineticLyricsView.Show();
            kineticLyricsView.RaiseToTop();
            lyricsClockMs = pendingSeekMs >= 0 ? pendingSeekMs : stats.PositionMs;
            lyricsClockPrimed = (lyricsClockMs > 0 || stats.State == 3);
            kineticLyricsView.UpdateFrame((long)Math.Round(lyricsClockMs), 0.016f, smoothBass, smoothMid, smoothTreble);
            PeekLyricsMinimalBar(4.0);
            toast?.RaiseToTop();
        }

        private void ExitLyricsMode()
        {
            lyricsMode = false;
            persistentLyricsMode = false;
            lyricsDrawerOpen = false;

            lyricsDrawerBar?.Hide();
            kineticLyricsView?.Hide();
            lyricsMinimalBar?.Hide();

            ApplyViewMode();
            buttonIndex = buttons.IndexOf(playButton);
            if (buttonIndex < 0) buttonIndex = 0;
            secondaryIndex = 0;
            ShowChrome(Focus.Secondary);
            UpdateIndicators();
        }

        private void UpdateMinimalBar()
        {
            if (!lyricsMode || lyricsMinimalBar == null) return;
            if (lyricsMinimalTitle != null)
            {
                lyricsMinimalTitle.Text = FormatMinimalTitle();
            }
            if (live)
            {
                if (lyricsMinimalFill != null) lyricsMinimalFill.SizeWidth = 1920f;
                if (lyricsMinimalTime != null) lyricsMinimalTime.Text = stats.State == 4 ? "PAUSED  •  LIVE" : "•  LIVE";
                return;
            }

            long pos = pendingSeekMs >= 0 ? pendingSeekMs : stats.PositionMs;
            long dur = Math.Max(stats.DurationMs, 1);
            float fillW = (float)(1920.0 * Math.Max(0.0, Math.Min(1.0, pos / (double)dur)));
            if (lyricsMinimalFill != null) lyricsMinimalFill.SizeWidth = fillW;
            if (lyricsMinimalTime != null)
            {
                string pausedTag = stats.State == 4 ? "PAUSED   " : "";
                lyricsMinimalTime.Text = stats.DurationMs > 0
                    ? $"{pausedTag}{Format(pos)} / {Format(stats.DurationMs)}"
                    : $"{pausedTag}{Format(pos)}";
            }
        }

        private async Task LoadSegments()
        {
            List<SkipSegment> list = await YouTube.SponsorSegments(item.Id);
            list.RemoveAll(s => App.Config.ModeFor(s.Category) == SkipMode.Off);
            segments = list;
        }

        public override void OnHide()
        {
            if (App.MinimizedPlayer != this)
            {
                Close();
            }
            else
            {
                visualizerTick?.Stop();
                visualizerTick = null;
            }
            Window.Instance.BackgroundColor = Color.Black;
        }

        public override void OnPause()
        {
            persistentLyricsMode = false;
            // Leaving the app (Home button...): give the decoder back, return to the previous screen.
            App.Pop();
        }

        public void Close()
        {
            if (closing)
            {
                return;
            }
            closing = true;
            startGen++;
            watchSync?.Finish(stats.PositionMs, stats.DurationMs, stats.Eos != 0);
            watchSync = null;
            visualizerTick?.Stop();
            visualizerTick = null;
            audioEnvelope?.Dispose();
            audioEnvelope = null;
            tick?.Stop();
            spin.Stop();
            SavePosition();
            Release(player);
            player = IntPtr.Zero;
        }

        private void SavePosition()
        {
            if (player != IntPtr.Zero && stats.DurationMs > 0)
            {
                LocalStore.SavePosition(item.Id, stats.Eos != 0 ? stats.DurationMs : stats.PositionMs, stats.DurationMs);
            }
        }

        private static void Release(IntPtr p)
        {
            if (p != IntPtr.Zero)
            {
                Task previous = lastTeardown;
                lastTeardown = Task.Run(async () =>
                {
                    await previous;
                    NativeCore.PlayerDestroy(p);
                });
            }
        }

        // Quality / audio track change: same video, new player at the current position.
        private void Restart()
        {
            startGen++;
            watchSync?.Finish(stats.PositionMs, stats.DurationMs, false);
            watchSync = null;
            SavePosition();
            long pos = stats.PositionMs;
            Release(player);
            player = IntPtr.Zero;
            resumeMs = pos;
            playbackStarted = false;
            marksDrawn = false;
            UiGuard.Fire("PlayerScreen.Start", Start);
        }

        // ---------------------------------------------------------------- per tick

        private void OnTick()
        {
            DateTime now = DateTime.Now;
            bool isMinimized = (App.MinimizedPlayer == this);
            if (player != IntPtr.Zero)
            {
                NativeCore.PlayerGetStats(player, out stats);
                if (stats.DurationMs > 15000 && !lyricsLoading &&
                    (!lyricsFetchedWithInfo && !string.IsNullOrEmpty(info?.Title) ||
                     (currentLyrics == null && Math.Abs(lyricsFetchedDurMs - stats.DurationMs) > 4000) ||
                     (currentLyrics != null &&
                      currentLyrics.MatchedDurationSec > 0 &&
                      Math.Abs((stats.DurationMs / 1000.0) - currentLyrics.MatchedDurationSec) > 6.0 &&
                      Math.Abs(lyricsFetchedDurMs - stats.DurationMs) > 4000)))
                {
                    UiGuard.Fire("PlayerScreen.RefreshLyricsForDuration", () => LoadLyricsDataAsync(allowFallback: true));
                }
                if (!isMinimized)
                {
                    if (stats.Reconnecting != 0)
                    {
                        ShowLoading(T("Reconnecting..."), opaque: false);   // over the last frame
                    }
                    else if (stats.State == 3 || stats.State == 4)
                    {
                        HideLoading();
                    }
                }
                if (stats.State == 3 && !playbackStarted)
                {
                    playbackStarted = true;
                    LocalStore.SaveHistoryItem(item);
                    watchSync = new YouTube.WatchSyncSession(item);
                    chromeUntil = videoMode ? now.AddSeconds(App.Config.Player.OsdTimeoutSeconds) : DateTime.MaxValue;
                }
                watchSync?.OnTick(stats.PositionMs, stats.DurationMs, stats.State == 3);
                if (stats.State == 3 && (now - lastSave).TotalSeconds > 10)
                {
                    lastSave = now;
                    LocalStore.SavePosition(item.Id, stats.PositionMs, stats.DurationMs);
                }
            }
            if (pendingSeekMs >= 0 && (now - pendingSeekAt).TotalMilliseconds > 600)
            {
                CommitSeek();
            }
            CheckSegments(now);
            if (!isMinimized)
            {
                DrawMarks();
                // Music UI stays visible during playback; auto-hide chrome only in video mode
                if (!lyricsMode && videoMode && playbackStarted && stats.State == 3 && now > chromeUntil && focus != Focus.Hidden && focus != Focus.Panel && focus != Focus.Info && focus != Focus.Queue)
                {
                    HideChrome();
                }
                if (lyricsMode)
                {
                    if (!lyricsDrawerOpen && lyricsMinimalBar != null && lyricsMinimalBar.Visibility && now > lyricsBarUntil)
                    {
                        lyricsMinimalBar.Hide();
                    }
                    else if (lyricsMinimalBar != null && lyricsMinimalBar.Visibility)
                    {
                        UpdateMinimalBar();
                    }
                }
                else
                {
                    UpdateChrome(now);
                }
                if (statsLabel.Visibility && player != IntPtr.Zero)
                {
                    statsLabel.Text =
                        $"  buffer  video {stats.VideoQueuedMs / 1000.0:F1}s  audio {stats.AudioQueuedMs / 1000.0:F1}s\n" +
                        $"  bitrate  video {stats.VideoKbps:F0} kb/s  audio {stats.AudioKbps:F0} kb/s\n" +
                        $"  stalls {stats.Stalls} (max {stats.LongestStallMs} ms)  underruns v{stats.VideoUnderruns}/a{stats.AudioUnderruns}\n" +
                        $"  errors {stats.Errors}   speed {sessionSpeed:0.##}x   max {maxHeight}p" +
                        (info.Current != null ? "   playing " + QualityLabel(info.Current) : "") +
                        (info.AudioTrack.Length > 0 ? "   audio " + info.AudioTrack : "") + "\n" + NativeCore.RecentLog(3);
                }
                if (toast.Visibility && now > toastUntil)
                {
                    toast.Hide();
                }
                if (focus == Focus.UpNext)
                {
                    int left = (int)Math.Ceiling((upNextAt - now).TotalSeconds);
                    upNextCountdown.Text = T("Playing in {0} s", Math.Max(0, left));
                    if (left <= 0)
                    {
                        App.Replace(new PlayerScreen(App, upNextItem));
                    }
                }
            }
            if (stats.Eos != 0 && !closing && !ended)
            {
                ended = true;
                OnEnded();
            }
        }

        private void OnEnded()
        {
            bool isMin = (App.MinimizedPlayer == this);
            if (repeatMode == 2) // Repeat One
            {
                if (isMin)
                {
                    Close();
                    var replay = new PlayerScreen(App, item, 0, maxHeight, queueItems, playedHistory) { repeatMode = repeatMode, shuffleEnabled = shuffleEnabled };
                    App.UpdateMinimizedPlayer(replay);
                    replay.StartBackground();
                }
                else
                {
                    App.Replace(new PlayerScreen(App, item, 0, maxHeight, queueItems, playedHistory) { repeatMode = repeatMode, shuffleEnabled = shuffleEnabled });
                }
            }
            else if (queueItems.Count > 0)
            {
                SkipNext();
            }
            else if (repeatMode == 1 && playedHistory.Count > 0) // Repeat All: loop back to beginning
            {
                var fullHistory = new List<VideoItem>(playedHistory);
                if (item != null) fullHistory.Add(item);
                var firstItem = fullHistory[0];
                fullHistory.RemoveAt(0);

                if (isMin)
                {
                    Close();
                    var loopScreen = new PlayerScreen(App, firstItem, 0, maxHeight, fullHistory, new List<VideoItem>()) { repeatMode = repeatMode, shuffleEnabled = shuffleEnabled };
                    App.UpdateMinimizedPlayer(loopScreen);
                    loopScreen.StartBackground();
                }
                else
                {
                    App.Replace(new PlayerScreen(App, firstItem, 0, maxHeight, fullHistory, new List<VideoItem>()) { repeatMode = repeatMode, shuffleEnabled = shuffleEnabled });
                }
            }
            else if (!isMin)
            {
                buttonIndex = buttons.IndexOf(playButton);
                ShowChrome(Focus.Buttons);
            UpdateIndicators();
            }
        }

        private void UpdateChrome(DateTime now)
        {
            if (!chrome.Visibility)
            {
                return;
            }
            Widgets.SetVisible(clockBadge, App.Config.Player.ShowClock);
            clockLabel.Text = now.ToString("HH:mm");
            string icon = stats.State == 4 || ended ? "play" : "pause";
            if (icon != lastPlayIcon)
            {
                lastPlayIcon = icon;
                playButton.Icon.ResourceUrl = Theme.Icon(icon);
            }
            if (live)
            {
                progressFill.SizeWidth = ProgressWidth;
                playhead.PositionX = ProgressX + ProgressWidth;
                playhead.PositionY = PlayheadY;
                timeLabel.Text = "•  EN DIRECT";
                durationLabel.Text = "";
                return;
            }
            long pos = pendingSeekMs >= 0 ? pendingSeekMs : stats.PositionMs;
            long dur = Math.Max(stats.DurationMs, 1);
            float fill = (float)(ProgressWidth * Math.Min(1.0, pos / (double)dur));
            progressFill.SizeWidth = fill;
            playhead.PositionX = ProgressX + fill;
            playhead.PositionY = PlayheadY;
            timeLabel.Text = pendingSeekMs >= 0 ? $"{Format(pos)}   ({SignedSeconds(pendingSeekMs - stats.PositionMs)})" : Format(pos);
            durationLabel.Text = Format(stats.DurationMs);
            if (focus == Focus.Buttons)
            {
                UpdateTooltip();
            }
        }

        // ---------------------------------------------------------------- SponsorBlock

        // Auto-skips, or offers (skip button) the segment under the playback position.
        private void CheckSegments(DateTime now)
        {
            if (segments.Count == 0 || stats.State != 3 || pendingSeekMs >= 0 || now < noSkipUntil)
            {
                return;
            }
            long pos = stats.PositionMs;
            SkipSegment current = null;
            foreach (SkipSegment s in segments)
            {
                if (pos >= s.EndMs - 300)
                {
                    s.Done |= pos >= s.EndMs;
                }
                else if (!s.Done && pos >= s.StartMs)
                {
                    current = s;
                    break;
                }
            }
            if (current == null)
            {
                if (offered != null && false) { offered = null; }
                return;
            }
            SponsorCategory cat = SponsorCategory.Find(current.Category);
            string label = cat != null ? T(cat.Label) : current.Category;
            if (App.Config.ModeFor(current.Category) == SkipMode.Auto)
            {
                SkipTo(current);
                Toast(T("{0} skipped", label));
            }
            else if (offered != current && focus != Focus.Panel && focus != Focus.Info)
            {
                // Controls up: the focus jumps to "Skip"; otherwise the pill floats alone over the video.
                offered = current;
                LayoutRightButtons();
                if (chrome.Visibility)
                {
                    ShowChrome(Focus.Buttons);
            UpdateIndicators();
                    buttonIndex = buttons.IndexOf(playButton);
                    RefreshButtons();
                }
                }
        }

        private void SkipTo(SkipSegment s)
        {
            s.Done = true;
            offered = null;

            noSkipUntil = DateTime.Now.AddSeconds(1.5);
            long target = Math.Min(s.EndMs, Math.Max(0, stats.DurationMs - 1000));
            Seek(target);
        }

        // Coloured marks for the SponsorBlock segments on the seek bar.
        private void DrawMarks()
        {
            if (marksDrawn || stats.DurationMs <= 0 || segments.Count == 0)
            {
                return;
            }
            marksDrawn = true;
            foreach (SkipSegment s in segments)
            {
                SponsorCategory cat = SponsorCategory.Find(s.Category);
                float x = (float)(ProgressWidth * s.StartMs / (double)stats.DurationMs);
                float w = Math.Max(4f, (float)(ProgressWidth * (s.EndMs - s.StartMs) / (double)stats.DurationMs));
                track.Add(new View { BackgroundColor = cat?.Color ?? Theme.Text, Position = new Position(x, 0), Size = new Size(w, 6) });
            }
            progressFill.RaiseToTop();
        }

        // ---------------------------------------------------------------- chrome & focus

        private void ShowChrome(Focus target)
        {
            chrome.Show();
            chromeUntil = videoMode ? DateTime.Now.AddSeconds(App.Config.Player.OsdTimeoutSeconds) : DateTime.MaxValue;
            if (target != Focus.Hidden)
            {
                focus = target;
            }
            slide = Widgets.Slide(chrome, 0, 0, slide, 220);
            RefreshButtons();
            RefreshSecondaryPills();
            // Focused seek bar: bigger playhead and a thicker track.
            RefreshChips();
            bool onTimeline = focus == Focus.Timeline;
            playhead.Scale = onTimeline ? new Vector3(1.4f, 1.4f, 1f) : Vector3.One;
            track.SizeHeight = onTimeline ? 10 : 6;
            track.PositionY = onTimeline ? (TimelineY - 2) : TimelineY;
            progressFill.SizeHeight = track.SizeHeight;
            UpdateChrome(DateTime.Now);
        }

        private void HideChrome()
        {
            if (!videoMode) return;
            focus = Focus.Hidden;
            chrome.Hide();
            chrome.PositionY = 0;
            tooltip.Hide();
        }

        private void RefreshButtons()
        {
            for (int i = 0; i < buttons.Count; i++)
            {
                Button b = buttons[i];
                bool f = focus == Focus.Buttons && i == buttonIndex;
                bool active = false;
                Color activeColor = Theme.AccentCyan;
                Color activeBg = Theme.GlassButton;

                if (b.Action == Action.Shuffle)
                {
                    active = shuffleEnabled;
                    activeColor = Theme.AccentCyan;
                    activeBg = new Color(0f, 0.94f, 1f, 0.24f);
                }
                else if (b.Action == Action.Loop)
                {
                    if (repeatMode == 2)
                    {
                        active = true;
                        activeColor = Theme.AccentGold;
                        activeBg = new Color(1f, 0.84f, 0f, 0.24f);
                        if (b.Icon != null) b.Icon.ResourceUrl = Theme.Icon("repeat_one");
                    }
                    else if (repeatMode == 1)
                    {
                        active = true;
                        activeColor = Theme.AccentPink;
                        activeBg = new Color(1f, 0.18f, 0.58f, 0.24f);
                        if (b.Icon != null) b.Icon.ResourceUrl = Theme.Icon("repeat");
                    }
                    else
                    {
                        if (b.Icon != null) b.Icon.ResourceUrl = Theme.Icon("repeat");
                    }
                }
                else if (b.Action == Action.Like && details != null && details.LikeStatus == "LIKE")
                {
                    active = true;
                    activeColor = Theme.AccentPink;
                    activeBg = new Color(1f, 0.18f, 0.58f, 0.24f);
                }

                if (b.Action == Action.PlayPause)
                {
                    b.View.BackgroundColor = f ? new Color(1f, 0.38f, 0.68f, 1f) : Theme.AccentPink;
                    if (b.Icon != null) b.Icon.Color = Color.White;
                }
                else if (f)
                {
                    b.View.BackgroundColor = active ? activeColor : Theme.FocusRingCyan;
                    if (b.Icon != null) b.Icon.Color = Color.Black;
                }
                else if (active)
                {
                    b.View.BackgroundColor = activeBg;
                    if (b.Icon != null) b.Icon.Color = activeColor;
                }
                else
                {
                    b.View.BackgroundColor = Theme.GlassButton;
                    if (b.Icon != null) b.Icon.Color = Theme.Text;
                }

                b.View.Scale = f ? new Vector3(1.18f, 1.18f, 1f) : Vector3.One;

                if (b.Indicator != null)
                {
                    if (active)
                    {
                        b.Indicator.BackgroundColor = activeColor;
                        b.Indicator.Show();
                    }
                    else
                    {
                        b.Indicator.Hide();
                    }
                }
            }

            if (repeatOneBadge != null)
            {
                if (repeatMode == 2) repeatOneBadge.Show();
                else repeatOneBadge.Hide();
            }

            tooltip?.Hide();
        }

        private void UpdateIndicators()
        {
            RefreshButtons();
            if (queueSubLabel != null)
            {
                var modes = new List<string>();
                if (shuffleEnabled) modes.Add(T("Shuffle On"));
                if (repeatMode == 2) modes.Add(T("Repeat One"));
                else if (repeatMode == 1) modes.Add(T("Repeat All"));

                if (modes.Count > 0)
                {
                    queueSubLabel.Text = string.Join("  •  ", modes);
                    queueSubLabel.TextColor = repeatMode == 2 ? Theme.AccentGold : (repeatMode == 1 ? Theme.AccentPink : Theme.AccentCyan);
                }
                else
                {
                    queueSubLabel.Text = T("Queue & Upcoming Tracks");
                    queueSubLabel.TextColor = Theme.TextDim;
                }
            }
            if (speedPill != null)
            {
                speedPill.Label.Text = sessionSpeed == 1.0 ? "1x" : SpeedLabel(sessionSpeed);
            }
            RefreshSecondaryPills();
        }

        // Tooltip hint removed for clean Apple Music interface
        private void UpdateTooltip()
        {
            tooltip?.Hide();
        }

        private void MoveSecondary(int delta)
        {
            var avail = new List<int>();
            for (int i = 0; i < secondaryButtons.Count; i++)
            {
                if (secondaryButtons[i].Available) avail.Add(i);
            }
            if (avail.Count == 0) return;
            int at = avail.IndexOf(secondaryIndex);
            at = Math.Max(0, Math.Min(avail.Count - 1, (at < 0 ? 0 : at) + delta));
            secondaryIndex = avail[at];
            RefreshSecondaryPills();
        }

        // Next / previous visible button in screen order.
        private void MoveButton(int delta)
        {
            List<int> order = VisibleOrder();
            int at = order.IndexOf(buttonIndex);
            at = Math.Max(0, Math.Min(order.Count - 1, (at < 0 ? 0 : at) + delta));
            buttonIndex = order[at];
            RefreshButtons();
        }

        private List<int> VisibleOrder()
        {
            var order = new List<int>();
            for (int i = 0; i < buttons.Count; i++)
            {
                if (buttons[i].View.Visibility)
                {
                    order.Add(i);
                }
            }
            order.Sort((a, b) => buttons[a].View.PositionX.CompareTo(buttons[b].View.PositionX));
            return order;
        }

        public override bool OnKey(string key)
        {
            bool back = key == "XF86Back" || key == "Escape";
            if (key.StartsWith("XF86AudioRaise") || key.StartsWith("XF86AudioLower") || key.StartsWith("XF86AudioMute"))
            {
                return true;   // volume: the TV handles it, the controls stay as they are
            }
            if (lyricsMode)
            {
                if (lyricsDrawerOpen)
                {
                    if (back)
                    {
                        ToggleLyricsDrawer(false);
                        return true;
                    }
                    if (MiniPlayerDock.IsPlayPauseKey(key))
                    {
                        TogglePause();
                        ToggleLyricsDrawer(true);
                        return true;
                    }
                    if (key == "Up")
                    {
                        if (lyricsDrawerRow == 1)
                        {
                            if (queueIndex > 0)
                            {
                                queueIndex--;
                                RefreshQueue();
                            }
                            else
                            {
                                lyricsDrawerRow = 0;
                                RefreshLyricsDrawer();
                                RefreshQueue();
                            }
                        }
                        return true;
                    }
                    if (key == "Down")
                    {
                        if (lyricsDrawerRow == 0 && queueItems.Count > 0)
                        {
                            lyricsDrawerRow = 1;
                            queueIndex = Math.Max(0, Math.Min(queueItems.Count - 1, queueIndex));
                            RefreshLyricsDrawer();
                            RefreshQueue();
                        }
                        else if (lyricsDrawerRow == 1 && queueIndex + 1 < queueItems.Count)
                        {
                            queueIndex++;
                            RefreshQueue();
                        }
                        return true;
                    }
                    if (key == "Left" || key == "Right")
                    {
                        if (lyricsDrawerRow == 0 && lyricsDrawerPills.Count > 0)
                        {
                            lyricsDrawerActionIdx = (lyricsDrawerActionIdx + (key == "Right" ? 1 : -1) + lyricsDrawerPills.Count) % lyricsDrawerPills.Count;
                            RefreshLyricsDrawer();
                        }
                        else if (lyricsDrawerRow == 1 && key == "Left")
                        {
                            ToggleLyricsDrawer(false);
                        }
                        return true;
                    }
                    if (key == "Return")
                    {
                        if (lyricsDrawerRow == 0)
                        {
                            if (lyricsDrawerActionIdx == 0)
                            {
                                ExitLyricsMode();
                            }
                            else if (lyricsDrawerActionIdx == 1)
                            {
                                TogglePause();
                                bool paused = stats.State == 4;
                                if (lyricsDrawerPlayPill != null)
                                {
                                    lyricsDrawerPlayPill.Label.Text = paused ? T("Play") : T("Pause");
                                    lyricsDrawerPlayPill.Icon.ResourceUrl = Theme.Icon(paused ? "play" : "pause");
                                }
                            }
                            else
                            {
                                lyricsOffsetMs = Math.Max(-15000, Math.Min(15000, lyricsOffsetMs + (lyricsDrawerActionIdx == 3 ? 250 : -250)));
                                Toast($"Sync: {(lyricsOffsetMs / 1000.0):+0.00;-0.00;0.00}s");
                            }
                        }
                        else if (queueIndex >= 0 && queueIndex < queueItems.Count)
                        {
                            var chosenItem = queueItems[queueIndex];
                            var remaining = new List<VideoItem>();
                            for (int q = queueIndex + 1; q < queueItems.Count; q++) remaining.Add(queueItems[q]);
                            var newHist = new List<VideoItem>(playedHistory);
                            if (item != null) newHist.Add(item);
                            for (int q = 0; q < queueIndex; q++) newHist.Add(queueItems[q]);
                            App.Replace(new PlayerScreen(App, chosenItem, 0, maxHeight, remaining, newHist));
                        }
                        return true;
                    }
                    return true;
                }

                if (back)
                {
                    ExitLyricsMode();
                    return true;
                }
                if (MiniPlayerDock.IsPlayPauseKey(key))
                {
                    TogglePause();
                    PeekLyricsMinimalBar(3.5);
                    return true;
                }
                if (key == "Return" || key == "Down" || key == "XF86Menu" || key == "Menu")
                {
                    ToggleLyricsDrawer(true);
                    return true;
                }
                if (key == "XF86AudioNext")
                {
                    SkipNext();
                    return true;
                }
                if (key == "XF86AudioPrev")
                {
                    SkipPrevious();
                    return true;
                }
                if (key == "Left" || key == "XF86AudioRewind")
                {
                    SeekBy(-1);
                    CommitSeek();
                    PeekLyricsMinimalBar(3.5);
                    return true;
                }
                if (key == "Right" || key == "XF86AudioFastForward")
                {
                    SeekBy(1);
                    CommitSeek();
                    PeekLyricsMinimalBar(3.5);
                    return true;
                }
                if (key == "Up")
                {
                    PeekLyricsMinimalBar(4.0);
                    Toast("[OK / Down] Queue & Player  •  [Play/Pause] Pause  •  [Back] Exit");
                    return true;
                }
                return true;
            }
            // Remote play/pause (Samsung sends XF86PlayBack) works whatever has the focus.
            if (key == "XF86PlayBack" || key == "XF86AudioPlay" || key == "XF86AudioPause")
            {
                TogglePause();
                if (focus == Focus.Hidden)
                {
                    buttonIndex = buttons.IndexOf(playButton);
                    ShowChrome(Focus.Buttons);
            UpdateIndicators();
                }
                else if (focus != Focus.Panel && focus != Focus.Info && focus != Focus.UpNext)
                {
                    ShowChrome(Focus.Hidden);
                }
                return true;
            }
            if (key == "XF86AudioNext")
            {
                SkipNext();
                return true;
            }
            if (key == "XF86AudioPrev")
            {
                SkipPrevious();
                return true;
            }
            if (key == "XF86AudioRewind")
            {
                SeekBy(-1);
                ShowChrome(Focus.Timeline);
                return true;
            }
            if (key == "XF86AudioFastForward")
            {
                SeekBy(1);
                ShowChrome(Focus.Timeline);
                return true;
            }
            switch (focus)
            {
                case Focus.Hidden:
                    if (back)
                    {
                        persistentLyricsMode = false;
                        App.MinimizePlayer(this);
                        return true;
                    }
                    if (key == "Return" && offered != null && false && false)
                    {
                        SkipTo(offered);
                    }
                    else if (key == "Return")
                    {
                        TogglePause();
                        buttonIndex = buttons.IndexOf(playButton);
                        ShowChrome(Focus.Buttons);
            UpdateIndicators();
                    }
                    else if ((key == "Left" || key == "Right") && !live)
                    {
                        SeekBy(key == "Left" ? -1 : 1);
                        ShowChrome(Focus.Timeline);
                    }
                    else if (key == "Down")
                    {
                        ShowChrome(Focus.Timeline);
                    }
                    else
                    {
                        buttonIndex = buttons.IndexOf(playButton);
                        ShowChrome(Focus.Buttons);
            UpdateIndicators();
                    }
                    return true;

                case Focus.Timeline:
                    switch (key)
                    {
                        case "Left":
                        case "Right":
                            SeekBy(key == "Left" ? -1 : 1);
                            break;
                        case "Return":
                            if (pendingSeekMs >= 0)
                            {
                                CommitSeek();
                            }
                            else
                            {
                                TogglePause();
                            }
                            break;
                        case "Down":
                            buttonIndex = buttons.IndexOf(playButton);
                            focus = Focus.Buttons;
                            break;
                        case "Up":
                            if (videoMode)
                            {
                                HideChrome();
                                return true;
                            }
                            EnterLyricsMode();
                            return true;
                        case "XF86Back":
                        case "Escape":
                            if (videoMode)
                            {
                                HideChrome();
                                return true;
                            }
                            persistentLyricsMode = false;
                            App.MinimizePlayer(this);
                            return true;
                    }
                    ShowChrome(Focus.Hidden);
                    return true;

                case Focus.Actions:
                    focus = Focus.Buttons;
                    ShowChrome(Focus.Hidden);
                    return true;

                case Focus.Buttons:
                    switch (key)
                    {
                        case "Left":
                            MoveButton(-1);
                            break;
                        case "Right":
                            if (buttonIndex == buttons.Count - 1 && !videoMode && queueRowViews.Count > 0)
                            {
                                focus = Focus.Queue;
                                queueIndex = 0;
                                RefreshButtons();
                                RefreshQueue();
                                return true;
                            }
                            MoveButton(1);
                            break;
                        case "Return":
                            Activate(buttons[buttonIndex].Action);
                            if (closing || focus != Focus.Buttons)
                            {
                                return true;   // replaced by another video, or a panel took the focus
                            }
                            break;
                        case "Down":
                            if (secondaryButtons.Count > 0)
                            {
                                focus = Focus.Secondary;
                                RefreshButtons();
                                RefreshSecondaryPills();
                                return true;
                            }
                            if (!videoMode && queueRowViews.Count > 0)
                            {
                                focus = Focus.Queue;
                                RefreshButtons();
                                RefreshQueue();
                                return true;
                            }
                            break;
                        case "Up":
                            focus = live ? Focus.Buttons : Focus.Timeline;
                            break;
                        case "XF86Back":
                        case "Escape":
                            if (ended)
                            {
                                return false;
                            }
                            persistentLyricsMode = false;
                            App.MinimizePlayer(this);
                            return true;
                    }
                    ShowChrome(Focus.Hidden);
                    return true;

                case Focus.Secondary:
                    switch (key)
                    {
                        case "Left":
                            MoveSecondary(-1);
                            break;
                        case "Right":
                            var lastAvail = secondaryButtons.FindLastIndex(p => p.Available);
                            if (secondaryIndex == lastAvail && !videoMode && queueRowViews.Count > 0)
                            {
                                focus = Focus.Queue;
                                queueIndex = 0;
                                RefreshSecondaryPills();
                                RefreshQueue();
                                return true;
                            }
                            MoveSecondary(1);
                            break;
                        case "Return":
                            if (secondaryIndex >= 0 && secondaryIndex < secondaryButtons.Count && secondaryButtons[secondaryIndex].Available)
                            {
                                Activate(secondaryButtons[secondaryIndex].Action);
                                if (closing || focus != Focus.Secondary)
                                {
                                    return true;
                                }
                            }
                            break;
                        case "Up":
                            focus = Focus.Buttons;
                            break;
                        case "Down":
                            if (!videoMode && queueRowViews.Count > 0)
                            {
                                focus = Focus.Queue;
                                RefreshSecondaryPills();
                                RefreshQueue();
                                return true;
                            }
                            break;
                        case "XF86Back":
                        case "Escape":
                            if (videoMode)
                            {
                                HideChrome();
                                return true;
                            }
                            persistentLyricsMode = false;
                            App.MinimizePlayer(this);
                            return true;
                    }
                    ShowChrome(Focus.Hidden);
                    return true;

                case Focus.Queue:
                    switch (key)
                    {
                        case "Up":
                        case "Down":
                            queueIndex = Math.Max(0, Math.Min(queueRowViews.Count - 1, queueIndex + (key == "Up" ? -1 : 1)));
                            RefreshQueue();
                            return true;
                        case "Left":
                            focus = Focus.Buttons;
                            buttonIndex = buttons.IndexOf(playButton);
                            if (buttonIndex < 0) buttonIndex = 0;
                            RefreshQueue();
                            RefreshButtons();
                            return true;
                        case "Return":
                            if (queueIndex >= 0 && queueIndex < queueItems.Count)
                            {
                                var chosenItem = queueItems[queueIndex];
                                var remaining = new List<VideoItem>();
                                for (int q = queueIndex + 1; q < queueItems.Count; q++) remaining.Add(queueItems[q]);

                                var newHist = new List<VideoItem>(playedHistory);
                                if (item != null) newHist.Add(item);
                                for (int q = 0; q < queueIndex; q++) newHist.Add(queueItems[q]);

                                App.Replace(new PlayerScreen(App, chosenItem, 0, maxHeight, remaining, newHist));
                            }
                            return true;
                        case "XF86Back":
                        case "Escape":
                            focus = Focus.Buttons;
                            buttonIndex = buttons.IndexOf(playButton);
                            if (buttonIndex < 0) buttonIndex = 0;
                            RefreshQueue();
                            RefreshButtons();
                            return true;
                    }
                    return true;

                case Focus.Panel:
                    PanelKey(key);
                    return true;

                case Focus.Info:
                    InfoKey(key);
                    return true;

                case Focus.UpNext:
                    return UpNextKey(key);
            }
            return true;
        }

        private void Activate(Action action)
        {
            switch (action)
            {
                case Action.Restart:
                    Seek(0);
                    break;
                case Action.Rewind:
                    SkipPrevious();
                    break;
                case Action.Forward:
                    SeekBy(1);
                    break;
                case Action.PlayPause:
                    if (ended)
                    {
                        App.Replace(new PlayerScreen(App, item, 0, maxHeight, queueItems, playedHistory));
                    }
                    else
                    {
                        TogglePause();
                    }
                    break;
                case Action.Next:
                    SkipNext();
                    break;
                case Action.Shuffle:
                    ToggleShuffle();
                    break;
                case Action.Like:
                    if (signedIn)
                    {
                        if (details != null)
                        {
                            UiGuard.Fire("PlayerScreen.social", () => Rate("LIKE"));
                        }
                        else
                        {
                            Toast(T("Loading details…"));
                        }
                    }
                    else
                    {
                        Toast(T("Sign in to like"));
                    }
                    break;
                case Action.VideoToggle:
                    ToggleVideoMode();
                    break;
                case Action.Lyrics:
                    EnterLyricsMode();
                    break;
                case Action.Skip:
                    if (offered != null && false && false)
                    {
                        SkipTo(offered);
                        buttonIndex = buttons.IndexOf(playButton);
                    }
                    break;
                case Action.Audio:
                case Action.Speed:
                case Action.Quality:
                    OpenPanel(action);
                    break;
                case Action.Loop:
                    CycleRepeat();
                    break;
                case Action.Info:
                    OpenInfo();
                    break;
                case Action.Stats:
                    Widgets.SetVisible(statsLabel, !statsLabel.Visibility);
                    UpdateIndicators();
                    break;
            }
        }

        // ---------------------------------------------------------------- option panels

        private void OpenPanel(Action kind)
        {
            panelKind = kind;
            var items = new List<ListPanel.Item>();
            string title = "";
            int width = 560;
            switch (kind)
            {
                case Action.Audio:
                    title = T("Audio track");
                    width = 680;
                    foreach (AudioTrack a in info.AudioTracks)
                    {
                        items.Add(new ListPanel.Item
                        {
                            Text = AudioName(a.Id),
                            Detail = a.Default ? T("Original track") : null,
                            Checked = a.Id == info.AudioTrack,
                        });
                    }
                    break;
                case Action.Speed:
                    title = T("Playback speed");
                    foreach (double s in Speeds)
                    {
                        items.Add(new ListPanel.Item { Text = SpeedLabel(s), Checked = s == sessionSpeed });
                    }
                    break;
                case Action.Quality:
                    title = T("Quality");
                    width = 640;
                    foreach (VideoQuality q in PanelQualities())
                    {
                        items.Add(new ListPanel.Item
                        {
                            Text = QualityLabel(q),
                            Checked = q.Height == (videoMode && info.Current != null ? info.Current.Height : maxHeight),
                        });
                    }
                    break;
            }
            if (items.Count == 0)
            {
                Toast(T("No options available"));
                return;
            }
            tooltip.Hide();
            returnFocusFromOverlay = focus == Focus.Secondary ? Focus.Secondary : Focus.Buttons;
            panel.Open(title, items, 920, 790, width);
            panel.RaiseToTop();
            focus = Focus.Panel;
        }

        private void PanelKey(string key)
        {
            switch (key)
            {
                case "Up":
                    panel.Move(-1);
                    return;
                case "Down":
                    panel.Move(1);
                    return;
                case "Return":
                    PanelChoose(panel.Index);
                    ClosePanel();
                    return;
                case "XF86Back":
                case "Escape":
                    ClosePanel();
                    return;
            }
        }

        private void PanelChoose(int i)
        {
            PlayerOptions p = App.Config.Player;
            switch (panelKind)
            {
                case Action.Audio:
                    AudioTrack a = info.AudioTracks[i];
                    if (a.Id != info.AudioTrack)
                    {
                        audioTrack = a.Id;
                        Toast(T("Audio track: {0}", AudioName(a.Id)));
                        Restart();
                    }
                    break;
                case Action.Speed:
                    sessionSpeed = Speeds[i];
                    if (player != IntPtr.Zero && NativeCore.PlayerSetRate(player, sessionSpeed) != 0 && sessionSpeed != 1.0)
                    {
                        Toast(T("Speed not supported right now"));
                    }
                    else
                    {
                        Toast(sessionSpeed == 1.0 ? T("Normal speed") : T("Speed {0}", SpeedLabel(sessionSpeed)));
                    }
                    break;
                case Action.Quality:
                    VideoQuality q = PanelQualities()[i];
                    if (!videoMode || info.Current == null || q.Height != info.Current.Height)
                    {
                        Toast(T("Quality {0}", QualityLabel(q)));
                        maxHeight = q.Height;
                        if (!videoMode)
                        {
                            videoMode = true;
                            ApplyViewMode();
                            UpdateIndicators();
                        }
                        Restart();
                    }
                    break;
            }
        }

        private void ClosePanel()
        {
            panel.Hide();
            focus = returnFocusFromOverlay;
            ShowChrome(Focus.Hidden);
        }

        // ---------------------------------------------------------------- description

        private void OpenInfo()
        {
            if (infoPanel == null)
            {
                infoPanel = Widgets.Rounded(new Color(0.07f, 0.07f, 0.07f, 0.96f), 1200, 900, Theme.PanelRadius);
                infoPanel.Position = new Position(360, 90);
                var clip = new View { Position = new Position(60, 50), Size = new Size(1080, 760), ClippingMode = ClippingModeType.ClipChildren };
                infoPanel.Add(clip);
                infoText = Widgets.Label("", Theme.BodySize, Theme.Text, 1080, 10000);
                infoText.MultiLine = true;
                infoText.Ellipsis = false;
                infoText.VerticalAlignment = VerticalAlignment.Top;
                clip.Add(infoText);
                var hint = Widgets.Label(T("Up/Down scroll    Back close"), Theme.SmallSize, Theme.TextDim, 1080, 36);
                hint.Position = new Position(60, 840);
                infoPanel.Add(hint);
                Root.Add(infoPanel);
            }
            string title = titleLabel.Text;
            string description = info.Description.Length > 0 ? info.Description : T("No description.");
            infoText.Text = title + "\n" + ChannelLine() + "\n\n" + description;
            infoScroll = 0;
            infoText.PositionY = 0;
            infoPanel.Show();
            infoPanel.RaiseToTop();
            tooltip.Hide();
            chrome.Hide();
            returnFocusFromOverlay = focus == Focus.Secondary ? Focus.Secondary : Focus.Buttons;
            focus = Focus.Info;
        }

        private void InfoKey(string key)
        {
            switch (key)
            {
                case "Up":
                case "Down":
                    // NaturalSize is costly to keep: approximate the text height from its line count.
                    float height = EstimateTextHeight(infoText.Text, 1080, Theme.BodySize);
                    float min = Math.Min(0, 740 - height);
                    infoScroll = Math.Max(min, Math.Min(0, infoScroll + (key == "Up" ? 300 : -300)));
                    infoText.PositionY = infoScroll;
                    break;
                case "Return":
                case "XF86Back":
                case "Escape":
                    infoPanel?.Hide();
                    focus = returnFocusFromOverlay;
                    ShowChrome(Focus.Hidden);
                    break;
            }
        }

        public static float EstimateTextHeight(string text, int width, float pixelSize)
        {
            int perLine = Math.Max(1, (int)(width / (pixelSize * 0.52f)));
            int lines = 0;
            foreach (string l in text.Split('\n'))
            {
                lines += Math.Max(1, (l.Length + perLine - 1) / perLine);
            }
            return lines * pixelSize * 1.35f;
        }

        // ---------------------------------------------------------------- up next

        private void ShowUpNext(VideoItem next)
        {
            upNextItem = next;
            if (upNext == null)
            {
                upNext = Widgets.Rounded(new Color(0.07f, 0.07f, 0.07f, 0.95f), 1180, 400, Theme.PanelRadius + 4);
                upNext.Position = new Position(370, 300);
                Root.Add(upNext);
            }
            foreach (View v in new List<View>(upNext.Children))
            {
                upNext.Remove(v);
                v.Dispose();
            }
            var thumb = Widgets.Round(new ImageView { Size = new Size(480, 270), Position = new Position(40, 40),
                                                      BackgroundColor = Theme.Surface, ResourceUrl = next.Thumbnail }, 14);
            upNext.Add(thumb);
            var heading = Widgets.Label(T("Up next"), Theme.BodySize, Theme.Accent, 600);
            heading.Position = new Position(560, 44);
            upNext.Add(heading);
            var title = Widgets.Label(next.Title, Theme.TitleSize, Theme.Text, 580, 100);
            title.MultiLine = true;
            title.Position = new Position(560, 84);
            upNext.Add(title);
            var channel = Widgets.Label(next.Channel, Theme.BodySize, Theme.TextDim, 580);
            channel.Position = new Position(560, 196);
            upNext.Add(channel);
            upNextCountdown = Widgets.Label("", Theme.BodySize, Theme.Text, 580);
            upNextCountdown.Position = new Position(560, 250);
            upNext.Add(upNextCountdown);
            upNextPlay = new Widgets.PillButton(T("Play now"), "play", 330);
            upNextPlay.Position = new Position(560, 296);
            upNext.Add(upNextPlay);
            upNextCancel = new Widgets.PillButton(T("Cancel"), null, 220);
            upNextCancel.Position = new Position(910, 296);
            upNext.Add(upNextCancel);
            upNextFocus = 0;
            upNextPlay.SetFocused(true);
            upNextAt = DateTime.Now.AddSeconds(UpNextSeconds);
            upNextCountdown.Text = T("Playing in {0} s", UpNextSeconds);
            HideChrome();
            panel.Hide();
            infoPanel?.Hide();
            upNext.Show();
            focus = Focus.UpNext;
        }

        private bool UpNextKey(string key)
        {
            switch (key)
            {
                case "Left":
                case "Right":
                    upNextFocus = key == "Left" ? 0 : 1;
                    upNextPlay.SetFocused(upNextFocus == 0);
                    upNextCancel.SetFocused(upNextFocus == 1);
                    return true;
                case "Return":
                    if (upNextFocus == 0)
                    {
                        App.Replace(new PlayerScreen(App, upNextItem));
                    }
                    else
                    {
                        CancelUpNext();
                    }
                    return true;
                case "XF86Back":
                case "Escape":
                    CancelUpNext();
                    return true;
            }
            return true;
        }

        // Stays on the finished video with the controls (replay, suggestions); Retour leaves.
        private void CancelUpNext()
        {
            upNext.Hide();
            buttonIndex = buttons.IndexOf(playButton);
            ShowChrome(Focus.Buttons);
            UpdateIndicators();
        }

        // ---------------------------------------------------------------- playback helpers

        public void TogglePause()
        {
            if (player != IntPtr.Zero)
            {
                NativeCore.PlayerTogglePause(player);
            }
        }

        public void TogglePlayPause() => TogglePause();

        public void SkipNext()
        {
            if (queueItems.Count > 0)
            {
                var nextItem = queueItems[0];
                var remaining = new List<VideoItem>(queueItems);
                remaining.RemoveAt(0);

                var newHist = new List<VideoItem>(playedHistory);
                if (item != null) newHist.Add(item);

                bool isMin = (App.MinimizedPlayer == this);
                if (isMin)
                {
                    Close();
                    var nextScreen = new PlayerScreen(App, nextItem, 0, maxHeight, remaining, newHist) { repeatMode = repeatMode, shuffleEnabled = shuffleEnabled };
                    App.UpdateMinimizedPlayer(nextScreen);
                    nextScreen.StartBackground();
                }
                else
                {
                    App.Replace(new PlayerScreen(App, nextItem, 0, maxHeight, remaining, newHist) { repeatMode = repeatMode, shuffleEnabled = shuffleEnabled });
                }
            }
        }

        public void SkipPrevious()
        {
            if (stats.PositionMs > 4000 || playedHistory.Count == 0)
            {
                Seek(0);
            }
            else
            {
                int lastIdx = playedHistory.Count - 1;
                var prevItem = playedHistory[lastIdx];
                var newHist = new List<VideoItem>(playedHistory);
                newHist.RemoveAt(lastIdx);

                var newQueue = new List<VideoItem>();
                if (item != null) newQueue.Add(item);
                newQueue.AddRange(queueItems);

                bool isMin = (App.MinimizedPlayer == this);
                if (isMin)
                {
                    Close();
                    var prevScreen = new PlayerScreen(App, prevItem, 0, maxHeight, newQueue, newHist) { repeatMode = repeatMode, shuffleEnabled = shuffleEnabled };
                    App.UpdateMinimizedPlayer(prevScreen);
                    prevScreen.StartBackground();
                }
                else
                {
                    App.Replace(new PlayerScreen(App, prevItem, 0, maxHeight, newQueue, newHist) { repeatMode = repeatMode, shuffleEnabled = shuffleEnabled });
                }
            }
        }

        // Repeated presses accumulate; the seek is issued once the user stops.
        private void SeekBy(int direction)
        {
            if (live)
            {
                Toast(T("Live: no seeking"));
                return;
            }
            if (ended)
            {
                return;
            }
            int step = App.Config.Player.SeekStepSeconds * 1000 * direction;
            long basePos = pendingSeekMs >= 0 ? pendingSeekMs : stats.PositionMs;
            pendingSeekMs = Math.Max(0, Math.Min(basePos + step, Math.Max(0, stats.DurationMs - 1000)));
            pendingSeekAt = DateTime.Now;
            UpdateChrome(DateTime.Now);
        }

        private void CommitSeek()
        {
            long target = pendingSeekMs;
            pendingSeekMs = -1;
            Seek(target);
        }

        private void Seek(long target)
        {
            if (live)
            {
                return;
            }
            lyricsClockMs = target;
            lyricsClockPrimed = true;
            noSkipUntil = DateTime.Now.AddSeconds(1.5);
            IntPtr p = player;
            if (p != IntPtr.Zero)
            {
                Task.Run(() => NativeCore.PlayerSeek(p, target));
            }
        }

        private void Toast(string text)
        {
            toast.Text = "   " + text + "   ";
            toast.Show();
            toast.RaiseToTop();
            toastUntil = DateTime.Now.AddSeconds(2);
        }

        // The video plane is letterboxed and leaves the uncovered area empty: cover it in black.
        private void LayoutBars()
        {
            barA.Hide();
            barB.Hide();
            if (!videoMode)
            {
                return;
            }
            VideoQuality playing = info.Current;
            if (playing == null || playing.Width <= 0 || playing.Height <= 0)
            {
                return;
            }
            double aspect = playing.Width / (double)playing.Height;
            if (Math.Abs(aspect - 16.0 / 9.0) < 0.01)
            {
                return;
            }
            if (aspect < 16.0 / 9.0)
            {
                int side = (int)Math.Ceiling((1920 - 1080 * aspect) / 2);   // pillarbox: left / right
                barA.Size = new Size(side, 1080);
                barA.Position = new Position(0, 0);
                barB.Size = new Size(side, 1080);
                barB.Position = new Position(1920 - side, 0);
            }
            else
            {
                int band = (int)Math.Ceiling((1080 - 1920 / aspect) / 2);   // letterbox: top / bottom
                barA.Size = new Size(1920, band);
                barA.Position = new Position(0, 0);
                barB.Size = new Size(1920, band);
                barB.Position = new Position(0, 1080 - band);
            }
            barA.Show();
            barB.Show();
        }

        private List<VideoQuality> PanelQualities()
        {
            if (info.Qualities.Count > 0)
            {
                return info.Qualities;
            }
            var list = new List<VideoQuality>();
            foreach (int h in DefaultHeights)
            {
                list.Add(new VideoQuality { Height = h });
            }
            return list;
        }

        private string AudioName(string id)
        {
            AudioTrack a = info.AudioTracks.Find(t => t.Id == id);
            if (a != null && !string.IsNullOrEmpty(a.Name))
            {
                return a.Name;
            }
            return string.IsNullOrEmpty(id) ? T("default") : Languages.Name(id);
        }

        private static string SpeedLabel(double s) => s == 1.0 ? T("Normal") : Decimal(s.ToString("0.##", CultureInfo.InvariantCulture)) + "x";

        // "2160p (4K) • 60 fps • VP9"; fps and codec only once the core has listed the formats.
        private static string QualityLabel(VideoQuality q)
        {
            string text = q.Height == 2160 ? "2160p (4K)" : q.Height == 1440 ? "1440p (2K)" : $"{q.Height}p";
            if (q.Fps > 0)
            {
                text += $" • {q.Fps} fps";
            }
            string codec = q.Codec == "avc1" ? "H.264" : q.Codec == "vp9" ? "VP9" : q.Codec == "av01" ? "AV1" : "";
            return codec.Length > 0 ? text + " • " + codec : text;
        }

        // Raw view count -> "1.2M views" / "845 views".
        private static string FormatViews(string raw)
        {
            if (!long.TryParse(raw, out long n) || n <= 0)
            {
                return "";
            }
            return n >= 1_000 ? T("{0} views", FormatCount(n)) : n > 1 ? T("{0} views", n) : T("{0} view", n);
        }

        // 54321 -> "54K" / "54 k", 1234567 -> "1.2M" / "1,2 M" (suffixes and decimal mark from the app language).
        private static string FormatCount(long n)
        {
            string Short(double v) => Decimal(v.ToString(v < 10 ? "0.#" : "0", CultureInfo.InvariantCulture));
            return n >= 1_000_000_000 ? T("{0}B", Short(n / 1e9)) : n >= 1_000_000 ? T("{0}M", Short(n / 1e6))
                 : n >= 1_000 ? T("{0}K", Short(n / 1e3)) : n.ToString();
        }

        private static string Format(long ms)
        {
            var t = TimeSpan.FromMilliseconds(Math.Max(0, ms));
            return t.TotalHours >= 1 ? t.ToString(@"h\:mm\:ss") : t.ToString(@"m\:ss");
        }

        private static string SignedSeconds(long ms) => (ms >= 0 ? "+" : "-") + Format(Math.Abs(ms));
    }
}





