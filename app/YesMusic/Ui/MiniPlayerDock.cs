using System;
using YesMusic.Data;
using Tizen.NUI;
using Tizen.NUI.BaseComponents;

namespace YesMusic.Ui
{
    public class MiniPlayerDock : View
    {
        private const int DockW = 580;
        private const int DockH = 168;
        private const int DockX = 1280;
        private const int DockY = 868;

        private readonly View focusBorder;
        private readonly ImageView thumb;
        private readonly TextLabel titleLabel, artistLabel;
        private readonly TextLabel timeLabel, durationLabel;
        private readonly View trackFill, playhead;
        private readonly View prevBtn, playBtn, nextBtn;
        private readonly ImageView prevIcon, playIcon, nextIcon;
        private readonly TextLabel hintLabel;

        private bool focused = false;
        private int controlFocus = 0; // 0: Whole Card / Expand, 1: Prev, 2: Play/Pause, 3: Next
        private VideoItem currentItem;
        private bool playing = false;
        private Timer syncTimer;

        public event Action ExpandRequested;
        public event Action PlayPauseRequested;
        public event Action PrevRequested;
        public event Action NextRequested;

        public bool IsDockFocused => focused;
        public VideoItem CurrentItem => currentItem;

        public MiniPlayerDock()
        {
            Size = new Size(DockW, DockH);
            Position = new Position(DockX, DockY);
            PivotPoint = Tizen.NUI.PivotPoint.Center;
            PositionUsesPivotPoint = false;
            BackgroundColor = Theme.MiniPlayerBg;
            Widgets.Round(this, 20);

            // 3px Glowing Focus Ring Border
            focusBorder = Widgets.CreateFocusBorder(DockW, DockH, 20, Theme.FocusRingCyan, Theme.MiniPlayerFocused);
            Add(focusBorder);

            // Thumbnail
            thumb = Widgets.Artwork(64, 64, 14, Theme.SurfaceHigh);
            thumb.Position = new Position(18, 18);
            Add(thumb);

            // Title & Artist
            titleLabel = Widgets.Label("", Theme.BodySize - 3, Color.White, 460, 26, ellipsis: false);
            titleLabel.Position = new Position(96, 16);
            titleLabel.EnableAutoScroll = false;
            titleLabel.AutoScrollSpeed = 55;
            titleLabel.AutoScrollLoopCount = -1;
            titleLabel.AutoScrollGap = 48;
            titleLabel.AutoScrollLoopDelay = 1.6f;
            titleLabel.Ellipsis = false;
            Add(titleLabel);

            artistLabel = Widgets.Label("", Theme.SmallSize - 2, Theme.TextDim, 460, 22, ellipsis: false);
            artistLabel.Position = new Position(96, 44);
            artistLabel.EnableAutoScroll = false;
            artistLabel.AutoScrollSpeed = 48;
            artistLabel.AutoScrollLoopCount = -1;
            artistLabel.AutoScrollGap = 48;
            artistLabel.AutoScrollLoopDelay = 2.0f;
            artistLabel.Ellipsis = false;
            Add(artistLabel);

            // Progress Bar & Timestamps
            timeLabel = Widgets.Label("0:00", 15, new Color(0.80f, 0.85f, 0.94f, 1f), 50, 22, ellipsis: false);
            timeLabel.Position = new Position(90, 71);
            Add(timeLabel);

            int trackW = 362;
            var track = Widgets.Rounded(new Color(1f, 1f, 1f, 0.16f), trackW, 4, 2);
            track.Position = new Position(144, 80);
            Add(track);

            trackFill = Widgets.Rounded(Theme.AccentPink, 0, 4, 2);
            track.Add(trackFill);

            playhead = Widgets.Rounded(Theme.AccentPink, 10, 10, 5);
            playhead.PivotPoint = Tizen.NUI.PivotPoint.Center;
            playhead.PositionUsesPivotPoint = true;
            playhead.Position = new Position(144, 82);
            Add(playhead);

            durationLabel = Widgets.Label("0:00", 15, new Color(0.80f, 0.85f, 0.94f, 1f), 52, 22, ellipsis: false);
            durationLabel.Position = new Position(514, 71);
            Add(durationLabel);

            // Controls Row (Prev, Play/Pause, Next)
            int btnY = 105;

            prevBtn = Widgets.Rounded(Theme.GlassButton, 36, 36, 18);
            prevBtn.Position = new Position(215, btnY);
            prevIcon = Widgets.Icon("fast_rewind", 18, Theme.Text);
            prevIcon.Position = new Position(9, 9);
            prevBtn.Add(prevIcon);
            Add(prevBtn);

            playBtn = Widgets.Rounded(Theme.AccentPink, 42, 42, 21);
            playBtn.Position = new Position(265, btnY - 3);
            playIcon = Widgets.Icon("pause", 22, Color.White);
            playIcon.Position = new Position(10, 10);
            playBtn.Add(playIcon);
            Add(playBtn);

            nextBtn = Widgets.Rounded(Theme.GlassButton, 36, 36, 18);
            nextBtn.Position = new Position(320, btnY);
            nextIcon = Widgets.Icon("skip_next", 18, Theme.Text);
            nextIcon.Position = new Position(9, 9);
            nextBtn.Add(nextIcon);
            Add(nextBtn);

            // Hint
            hintLabel = Widgets.Label("[Play/Pause] Quick Control • [▼] Mini-Player • [OK] Open", 14, new Color(0.72f, 0.78f, 0.88f, 0.85f), 548, 22, ellipsis: false);
            hintLabel.HorizontalAlignment = HorizontalAlignment.Center;
            hintLabel.Position = new Position(16, 142);
            Add(hintLabel);

            Hide();
            UpdateVisuals();
        }

        public void Bind(VideoItem item, bool isPlaying)
        {
            if (item == null)
            {
                currentItem = null;
                Hide();
                syncTimer?.Stop();
                return;
            }
            bool itemChanged = currentItem == null || currentItem.Id != item.Id;
            currentItem = item;
            playing = isPlaying;

            if (itemChanged || titleLabel.Text != (item.Title ?? ""))
            {
                titleLabel.Text = item.Title ?? "";
                artistLabel.Text = item.Channel ?? "";
                thumb.ResourceUrl = YouTube.UpgradeThumb(item.Thumbnail, item.Id, 544);
                Widgets.EnableMarquee(titleLabel, Widgets.NeedsScroll(titleLabel.Text, Theme.BodySize - 3, 450));
                Widgets.EnableMarquee(artistLabel, Widgets.NeedsScroll(artistLabel.Text, Theme.SmallSize - 2, 450));
            }
            playIcon.ResourceUrl = Theme.Icon(isPlaying ? "pause" : "play");

            Show();
            EnsureSyncTimer();
            UpdateVisuals();
        }

        private void EnsureSyncTimer()
        {
            if (syncTimer != null)
            {
                if (!syncTimer.IsRunning()) syncTimer.Start();
                return;
            }
            syncTimer = new Timer(500);
            syncTimer.Tick += (s, e) => UiGuard.Tick("MiniPlayerDock.Sync", () =>
            {
                if (!Visibility) return false;
                var app = Tizen.Applications.Application.Current as App;
                var player = app?.MinimizedPlayer;
                if (player == null)
                {
                    Hide();
                    return false;
                }
                if (player.CurrentItem != null && (currentItem == null || currentItem.Id != player.CurrentItem.Id || playing != player.IsPlaying))
                {
                    Bind(player.CurrentItem, player.IsPlaying);
                }
                if (player.DurationMs > 0)
                {
                    UpdateProgress(player.CurrentTimeMs, player.DurationMs);
                }
                return true;
            });
            syncTimer.Start();
        }

        public void Sync()
        {
            var app = Tizen.Applications.Application.Current as App;
            var player = app?.MinimizedPlayer;
            if (player != null && player.CurrentItem != null)
            {
                Bind(player.CurrentItem, player.IsPlaying);
                if (player.DurationMs > 0)
                {
                    UpdateProgress(player.CurrentTimeMs, player.DurationMs);
                }
            }
            else
            {
                focused = false;
                Hide();
                syncTimer?.Stop();
                UpdateVisuals();
            }
        }

        protected override void Dispose(DisposeTypes type)
        {
            syncTimer?.Stop();
            syncTimer = null;
            base.Dispose(type);
        }

        public void UpdateProgress(long posMs, long durMs)
        {
            if (durMs <= 0) return;
            timeLabel.Text = FormatTime(posMs);
            durationLabel.Text = FormatTime(durMs);

            int trackW = 362;
            float progress = Math.Max(0f, Math.Min(1f, (float)posMs / durMs));
            int fillW = (int)(trackW * progress);
            trackFill.SizeWidth = fillW;
            playhead.PositionX = 144 + fillW;
        }

        public static bool IsPlayPauseKey(string key) =>
            key == "MediaPlayPause" || key == "Play" || key == "Pause" ||
            key == "PlayPause" || key == "XF86PlayBack" ||
            key == "XF86AudioPlay" || key == "XF86AudioPause" || key == "XF86AudioPlayPause";

        public void SetFocused(bool isFocused)
        {
            if (isFocused)
            {
                if (!focused) controlFocus = 0;
                focused = true;
            }
            else
            {
                focused = false;
            }
            UpdateVisuals();
        }

        public bool HandleKey(string key)
        {
            if (!focused) return false;

            if (IsPlayPauseKey(key))
            {
                PlayPauseRequested?.Invoke();
                return true;
            }

            if (key == "XF86AudioPrev")
            {
                PrevRequested?.Invoke();
                return true;
            }

            if (key == "XF86AudioNext")
            {
                NextRequested?.Invoke();
                return true;
            }

            switch (key)
            {
                case "Left":
                    if (controlFocus > 0)
                    {
                        controlFocus--;
                        UpdateVisuals();
                        return true;
                    }
                    return false;

                case "Right":
                    if (controlFocus < 3)
                    {
                        controlFocus++;
                        UpdateVisuals();
                        return true;
                    }
                    return false;

                case "Up":
                    SetFocused(false);
                    return false; // let parent move focus back up to content

                case "Return":
                    if (controlFocus == 0)
                    {
                        ExpandRequested?.Invoke();
                    }
                    else if (controlFocus == 1)
                    {
                        PrevRequested?.Invoke();
                    }
                    else if (controlFocus == 2)
                    {
                        PlayPauseRequested?.Invoke();
                    }
                    else if (controlFocus == 3)
                    {
                        NextRequested?.Invoke();
                    }
                    return true;
            }

            return false;
        }

        private void UpdateVisuals()
        {
            if (focused)
            {
                focusBorder.Show();
                BackgroundColor = Theme.MiniPlayerFocused;
                Scale = new Vector3(1.02f, 1.02f, 1f);
                titleLabel.TextColor = (controlFocus == 0) ? Theme.FocusRingCyan : Color.White;
                hintLabel.Text = controlFocus == 0
                    ? "[OK] Full Player • [Play/Pause] Toggle • [◄/►] Controls • [▲] Back"
                    : controlFocus == 2
                        ? "[OK / Play/Pause] Toggle • [◄/►] Open/Prev/Next • [▲] Back"
                        : "[OK] Press • [◄/►] Move • [Play/Pause] Toggle • [▲] Back";
                hintLabel.TextColor = new Color(0.85f, 0.90f, 1.0f, 0.90f);
            }
            else
            {
                focusBorder.Hide();
                BackgroundColor = Theme.MiniPlayerBg;
                Scale = Vector3.One;
                titleLabel.TextColor = Theme.Text;
                hintLabel.Text = "[Play/Pause] Quick Control • [▼] Mini-Player • [OK] Open";
                hintLabel.TextColor = new Color(0.6f, 0.65f, 0.75f, 0.75f);
            }

            bool focusPrev = focused && controlFocus == 1;
            prevBtn.BackgroundColor = focusPrev ? Theme.FocusRingCyan : Theme.GlassButton;
            prevIcon.Color = focusPrev ? Color.Black : Theme.Text;

            bool focusPlay = focused && controlFocus == 2;
            playBtn.BackgroundColor = focusPlay ? new Color(1f, 0.40f, 0.70f, 1f) : Theme.AccentPink;
            playBtn.Scale = focusPlay ? new Vector3(1.12f, 1.12f, 1f) : Vector3.One;

            bool focusNext = focused && controlFocus == 3;
            nextBtn.BackgroundColor = focusNext ? Theme.FocusRingCyan : Theme.GlassButton;
            nextIcon.Color = focusNext ? Color.Black : Theme.Text;
        }

        private static string FormatTime(long ms)
        {
            int totalSeconds = (int)(ms / 1000);
            int m = totalSeconds / 60;
            int s = totalSeconds % 60;
            return $"{m}:{s:D2}";
        }
    }
}
