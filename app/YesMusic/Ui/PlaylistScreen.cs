using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using YesMusic.Data;
using Tizen.NUI;
using Tizen.NUI.BaseComponents;
using static YesMusic.I18n;

namespace YesMusic.Ui
{
    // Native YouTube Music TV Playlist / Album Screen:
    // Left pane: Ambient glow, 380x380 album art, title, metadata, and "Play all" & "Shuffle" buttons.
    // Right pane: Glass panel with scrollable track list, index numbers, thumbnails, titles, artists, and durations.
    // Remote control: D-pad navigation between action buttons and tracks, Return to play, Back to return.
    public class PlaylistScreen : Screen
    {
        private enum FocusArea { PlayAll, Shuffle, Tracks, MiniPlayer }

        private readonly VideoItem list;
        private readonly List<VideoItem> tracks = new List<VideoItem>();
        private readonly List<View> trackRowViews = new List<View>();

        private FocusArea focus = FocusArea.PlayAll;
        private FocusArea focusBeforeMini = FocusArea.PlayAll;
        private int selectedTrackIndex = 0;
        private string continuationToken = "";
        private bool loadingMore = false;

        // Mini Player
        private MiniPlayerDock miniDock;

        // Left Pane Views
        private readonly View leftPane;
        private readonly View albumGlow, coverContainer;
        private readonly ImageView coverImage;
        private readonly TextLabel titleLabel, metaLabel, countLabel;
        private readonly Widgets.PillButton playAllBtn, shuffleBtn;

        // Right Pane Views
        private readonly View rightPane;
        private readonly TextLabel tracksHeader, tracksCountLabel, emptyLabel;
        private readonly View tracksClip, tracksContainer;

        public PlaylistScreen(App app, VideoItem list) : base(app)
        {
            this.list = list;
            Root.BackgroundColor = Theme.Background;

            // Dynamic Ambient Glow backdrop for playlist
            var palette = Theme.GetAmbientPalette((list.Id ?? "") + (list.Title ?? ""));
            var ambientLayer = new View { Size = new Size(1920, 1080) };
            var glow1 = Widgets.Rounded(palette.primary, 800, 800, 400);
            glow1.Position = new Position(20, -100);
            glow1.Opacity = 0.28f;
            ambientLayer.Add(glow1);

            var glow2 = Widgets.Rounded(palette.secondary, 880, 880, 440);
            glow2.Position = new Position(1000, 200);
            glow2.Opacity = 0.22f;
            ambientLayer.Add(glow2);

            var vignette = new View { Size = new Size(1920, 1080), BackgroundColor = new Color(0.02f, 0.025f, 0.038f, 0.65f) };
            ambientLayer.Add(vignette);
            Root.Add(ambientLayer);

            // ---------------- Left Pane (width 500, x=70, y=70, h=940)
            leftPane = new View { Position = new Position(70, 70), Size = new Size(500, 940) };
            Root.Add(leftPane);

            string thumbUrl = YouTube.UpgradeThumb(list.Thumbnail, list.Id);

            albumGlow = Widgets.Rounded(palette.glow, 404, 404, 28);
            albumGlow.Position = new Position(38, 18);
            leftPane.Add(albumGlow);

            coverContainer = Widgets.Rounded(Theme.CardBg, 380, 380, 22);
            coverContainer.Position = new Position(50, 30);
            coverImage = Widgets.Artwork(380, 380, 22);
            coverImage.ResourceUrl = thumbUrl;
            coverContainer.Add(coverImage);
            leftPane.Add(coverContainer);

            titleLabel = Widgets.Label(list.Title ?? "", 34, Theme.Text, 460, 96, ellipsis: false);
            titleLabel.MultiLine = true;
            titleLabel.Position = new Position(20, 435);
            leftPane.Add(titleLabel);

            metaLabel = Widgets.Label(!string.IsNullOrEmpty(list.Channel) ? list.Channel : "YouTube Music", Theme.BodySize, Theme.TextDim, 460, 36, ellipsis: false);
            metaLabel.Position = new Position(20, 536);
            leftPane.Add(metaLabel);

            countLabel = Widgets.Label(T("Loading tracks…"), Theme.SmallSize + 1, Theme.TextDim, 460, 30, ellipsis: false);
            countLabel.Position = new Position(20, 576);
            leftPane.Add(countLabel);

            // Play all & Shuffle action buttons
            playAllBtn = new Widgets.PillButton(T("Play all"), "play", 215, 62);
            playAllBtn.Position = new Position(20, 626);
            leftPane.Add(playAllBtn);

            shuffleBtn = new Widgets.PillButton(T("Shuffle"), "shuffle", 215, 62);
            shuffleBtn.Position = new Position(245, 626);
            leftPane.Add(shuffleBtn);

            // ---------------- Right Pane (width 1240, x=610, y=70, h=940)
            rightPane = Widgets.Rounded(Theme.Panel, 1240, 940, 28);
            rightPane.Position = new Position(610, 70);
            Root.Add(rightPane);

            tracksHeader = Widgets.Label(T("TRACKS"), 22, Theme.Accent, 400, 34, ellipsis: false);
            tracksHeader.Position = new Position(40, 22);
            rightPane.Add(tracksHeader);

            tracksCountLabel = Widgets.Label("", Theme.SmallSize + 2, Theme.TextDim, 400, 34, ellipsis: false);
            tracksCountLabel.Position = new Position(1240 - 40 - 400, 22);
            tracksCountLabel.HorizontalAlignment = HorizontalAlignment.End;
            rightPane.Add(tracksCountLabel);

            var divider = Widgets.Rounded(Theme.Border, 1160, 2, 1);
            divider.Position = new Position(40, 64);
            rightPane.Add(divider);

            tracksClip = new View
            {
                Position = new Position(14, 70),
                Size = new Size(1212, 856),
                ClippingMode = ClippingModeType.ClipChildren
            };
            rightPane.Add(tracksClip);

            tracksContainer = new View
            {
                Position = new Position(0, 0),
                Size = new Size(1212, 856)
            };
            tracksClip.Add(tracksContainer);

            emptyLabel = Widgets.Label(T("Loading tracks…"), 26, Theme.TextDim, 1180, 80);
            emptyLabel.HorizontalAlignment = HorizontalAlignment.Center;
            emptyLabel.Position = new Position(0, 360);
            tracksClip.Add(emptyLabel);

            miniDock = new MiniPlayerDock();
            miniDock.ExpandRequested += () => App.ExpandPlayer();
            miniDock.PlayPauseRequested += () => { App.MinimizedPlayer?.TogglePlayPause(); SyncMiniPlayer(); };
            miniDock.PrevRequested += () => { App.MinimizedPlayer?.SkipPrevious(); SyncMiniPlayer(); };
            miniDock.NextRequested += () => { App.MinimizedPlayer?.SkipNext(); SyncMiniPlayer(); };
            Root.Add(miniDock);

            RefreshFocus();
            UiGuard.Fire("PlaylistScreen.LoadTracks", () => LoadInitialTracks());
        }

        private async Task LoadInitialTracks()
        {
            string plId = !string.IsNullOrEmpty(list.PlaylistId) ? list.PlaylistId : list.Id;
            FeedPage page = await YouTube.PlaylistPage(plId, "");

            if (page != null && page.Items.Count > 0)
            {
                if (!string.IsNullOrEmpty(page.Title) && page.Title != "Mix")
                {
                    titleLabel.Text = page.Title;
                }
                if (!string.IsNullOrEmpty(page.Subscribers))
                {
                    metaLabel.Text = page.Subscribers;
                }
                if (!string.IsNullOrEmpty(page.Avatar) && string.IsNullOrEmpty(coverImage.ResourceUrl))
                {
                    coverImage.ResourceUrl = page.Avatar;
                }
                continuationToken = page.Continuation ?? "";

                tracks.AddRange(page.Items);
                emptyLabel.Hide();
                RenderTracks();

                countLabel.Text = tracks.Count == 1 ? T("{0} track", tracks.Count) : T("{0} tracks", tracks.Count);
                tracksCountLabel.Text = countLabel.Text;

                // Set focus to Play all button
                focus = FocusArea.PlayAll;
                RefreshFocus();
            }
            else
            {
                emptyLabel.Text = T("No tracks found");
                emptyLabel.Show();
                countLabel.Text = T("0 tracks");
                tracksCountLabel.Text = "";
            }
        }

        private async Task LoadMoreTracks()
        {
            if (string.IsNullOrEmpty(continuationToken) || loadingMore) return;
            loadingMore = true;

            string plId = !string.IsNullOrEmpty(list.PlaylistId) ? list.PlaylistId : list.Id;
            FeedPage page = await YouTube.PlaylistPage(plId, continuationToken);
            loadingMore = false;

            if (page != null && page.Items.Count > 0)
            {
                continuationToken = page.Continuation ?? "";
                int startIdx = tracks.Count;
                tracks.AddRange(page.Items);
                AppendTrackRows(startIdx);

                countLabel.Text = tracks.Count == 1 ? T("{0} track", tracks.Count) : T("{0} tracks", tracks.Count);
                tracksCountLabel.Text = countLabel.Text;
            }
        }

        private void RenderTracks()
        {
            foreach (var r in trackRowViews)
            {
                tracksContainer.Remove(r);
                r.Dispose();
            }
            trackRowViews.Clear();
            AppendTrackRows(0);
        }

        private void AppendTrackRows(int startIndex)
        {
            int step = 82;
            int y = 10 + startIndex * step;

            for (int i = startIndex; i < tracks.Count; i++)
            {
                var track = tracks[i];
                var rowView = Widgets.Rounded(Theme.GlassButton, 1160, 74, 16);
                rowView.Position = new Position(26, y);
                rowView.PivotPoint = Tizen.NUI.PivotPoint.Center;
                rowView.PositionUsesPivotPoint = false;

                var border = Widgets.CreateFocusBorder(1160, 74, 16, Theme.FocusRingCyan, Theme.SurfaceHigh);
                border.Hide();
                rowView.Add(border);

                // Track number index
                var idxLabel = Widgets.Label((i + 1).ToString(), 17, Theme.TextDim, 40, 74);
                idxLabel.VerticalAlignment = VerticalAlignment.Center;
                idxLabel.HorizontalAlignment = HorizontalAlignment.Center;
                idxLabel.Position = new Position(12, 0);
                rowView.Add(idxLabel);

                // Track thumbnail
                string tThumb = YouTube.UpgradeThumb(track.Thumbnail, track.Id, 256);
                var thumb = Widgets.Artwork(54, 54, 10);
                thumb.Position = new Position(64, 10);
                thumb.ResourceUrl = tThumb;
                rowView.Add(thumb);

                // Track title
                var tTitle = Widgets.Label(track.Title ?? "Song", Theme.BodySize, Theme.Text, 860, 34, ellipsis: false);
                tTitle.Position = new Position(132, 10);
                rowView.Add(tTitle);

                // Track artist / channel
                var tArtist = Widgets.Label(track.Channel ?? "Artist", Theme.SmallSize - 1, Theme.TextDim, 860, 24, ellipsis: false);
                tArtist.Position = new Position(132, 42);
                rowView.Add(tArtist);

                // Track duration
                var tDur = Widgets.Label(track.Duration ?? "", Theme.SmallSize, Theme.TextDim, 100, 74, ellipsis: false);
                tDur.VerticalAlignment = VerticalAlignment.Center;
                tDur.HorizontalAlignment = HorizontalAlignment.End;
                tDur.Position = new Position(1160 - 120, 0);
                rowView.Add(tDur);

                tracksContainer.Add(rowView);
                trackRowViews.Add(rowView);
                y += step;
            }

            tracksContainer.SizeHeight = Math.Max(856, y + 12);
            RefreshTracksVisual();
        }

        public override void OnShow()
        {
            base.OnShow();
            SyncMiniPlayer();
        }

        public override void SyncMiniPlayer()
        {
            miniDock?.Sync();
            if (miniDock != null && !miniDock.Visibility && focus == FocusArea.MiniPlayer)
            {
                focus = focusBeforeMini;
                RefreshFocus();
            }
        }

        private void RefreshFocus()
        {
            playAllBtn.SetFocused(focus == FocusArea.PlayAll);
            shuffleBtn.SetFocused(focus == FocusArea.Shuffle);
            RefreshTracksVisual();
            miniDock?.SetFocused(focus == FocusArea.MiniPlayer);
        }

        private void RefreshTracksVisual()
        {
            if (trackRowViews.Count == 0) return;

            for (int i = 0; i < trackRowViews.Count; i++)
            {
                bool isSelected = (focus == FocusArea.Tracks && i == selectedTrackIndex);
                var row = trackRowViews[i];
                row.BackgroundColor = isSelected ? Theme.SurfaceHigh : Theme.GlassButton;
                row.Scale = isSelected ? new Vector3(1.015f, 1.015f, 1f) : Vector3.One;

                if (row.ChildCount > 0 && row.GetChildAt(0) is View border)
                {
                    if (isSelected) border.Show(); else border.Hide();
                }

                if (row.ChildCount > 3 && row.GetChildAt(3) is TextLabel title)
                {
                    title.TextColor = isSelected ? Color.White : Theme.Text;
                    Widgets.EnableMarquee(title, isSelected && Widgets.NeedsScroll(title.Text, Theme.BodySize, 850));
                }
                if (row.ChildCount > 4 && row.GetChildAt(4) is TextLabel artist)
                {
                    artist.TextColor = isSelected ? Theme.FocusRingCyan : Theme.TextDim;
                }
            }

            if (focus == FocusArea.Tracks)
            {
                int step = 82;
                int targetOffset = Math.Max(0, (selectedTrackIndex - 3) * step);
                int maxOffset = Math.Max(0, (trackRowViews.Count * step) - 820);
                if (targetOffset > maxOffset) targetOffset = maxOffset;
                tracksContainer.PositionY = -targetOffset;
            }
        }

        private void PlayAll(bool shuffle)
        {
            if (tracks.Count == 0) return;

            List<VideoItem> playList = new List<VideoItem>(tracks);
            if (shuffle)
            {
                var rng = new Random();
                int n = playList.Count;
                while (n > 1)
                {
                    n--;
                    int k = rng.Next(n + 1);
                    var val = playList[k];
                    playList[k] = playList[n];
                    playList[n] = val;
                }
            }

            var first = playList[0];
            var upcoming = new List<VideoItem>();
            for (int i = 1; i < playList.Count; i++) upcoming.Add(playList[i]);

            App.PlayQueue(first, upcoming, null);
        }

        private void PlaySelectedTrack()
        {
            if (selectedTrackIndex < 0 || selectedTrackIndex >= tracks.Count) return;

            var chosen = tracks[selectedTrackIndex];
            var upcoming = new List<VideoItem>();
            for (int i = selectedTrackIndex + 1; i < tracks.Count; i++) upcoming.Add(tracks[i]);

            var history = new List<VideoItem>();
            for (int i = 0; i < selectedTrackIndex; i++) history.Add(tracks[i]);

            App.PlayQueue(chosen, upcoming, history);
        }

        public override bool OnKey(string key)
        {
            // Global Remote Media Keys
            if (MiniPlayerDock.IsPlayPauseKey(key))
            {
                if (focus != FocusArea.MiniPlayer)
                {
                    if (miniDock != null && miniDock.Visibility)
                    {
                        focusBeforeMini = focus;
                        focus = FocusArea.MiniPlayer;
                        RefreshFocus();
                    }
                    return true;
                }
                miniDock?.HandleKey(key);
                SyncMiniPlayer();
                return true;
            }

            if (key == "XF86Back" || key == "Escape")
            {
                if (focus == FocusArea.MiniPlayer)
                {
                    focus = focusBeforeMini;
                    RefreshFocus();
                    return true;
                }
                return false; // Exit back to previous screen
            }

            if (focus == FocusArea.MiniPlayer)
            {
                if (key == "Up")
                {
                    focus = focusBeforeMini;
                    RefreshFocus();
                    return true;
                }
                if (miniDock != null && miniDock.HandleKey(key))
                {
                    return true;
                }
                return true;
            }

            switch (focus)
            {
                case FocusArea.PlayAll:
                    switch (key)
                    {
                        case "Right":
                            focus = FocusArea.Shuffle;
                            RefreshFocus();
                            return true;
                        case "Down":
                            if (trackRowViews.Count > 0)
                            {
                                focus = FocusArea.Tracks;
                                selectedTrackIndex = 0;
                                RefreshFocus();
                            }
                            else if (miniDock != null && miniDock.Visibility)
                            {
                                focusBeforeMini = FocusArea.PlayAll;
                                focus = FocusArea.MiniPlayer;
                                RefreshFocus();
                            }
                            return true;
                        case "Return":
                            PlayAll(false);
                            return true;
                    }
                    return true;

                case FocusArea.Shuffle:
                    switch (key)
                    {
                        case "Left":
                            focus = FocusArea.PlayAll;
                            RefreshFocus();
                            return true;
                        case "Right":
                        case "Down":
                            if (trackRowViews.Count > 0)
                            {
                                focus = FocusArea.Tracks;
                                selectedTrackIndex = 0;
                                RefreshFocus();
                            }
                            else if (miniDock != null && miniDock.Visibility)
                            {
                                focusBeforeMini = FocusArea.Shuffle;
                                focus = FocusArea.MiniPlayer;
                                RefreshFocus();
                            }
                            return true;
                        case "Return":
                            PlayAll(true);
                            return true;
                    }
                    return true;

                case FocusArea.Tracks:
                    switch (key)
                    {
                        case "Up":
                            if (selectedTrackIndex > 0)
                            {
                                selectedTrackIndex--;
                                RefreshTracksVisual();
                            }
                            else
                            {
                                focus = FocusArea.PlayAll;
                                RefreshFocus();
                            }
                            return true;

                        case "Down":
                            if (selectedTrackIndex < trackRowViews.Count - 1)
                            {
                                selectedTrackIndex++;
                                RefreshTracksVisual();

                                if (selectedTrackIndex >= trackRowViews.Count - 4 && !string.IsNullOrEmpty(continuationToken))
                                {
                                    UiGuard.Fire("PlaylistScreen.LoadMoreTracks", () => LoadMoreTracks());
                                }
                            }
                            else if (miniDock != null && miniDock.Visibility)
                            {
                                focusBeforeMini = FocusArea.Tracks;
                                focus = FocusArea.MiniPlayer;
                                RefreshFocus();
                            }
                            return true;

                        case "Left":
                            focus = FocusArea.PlayAll;
                            RefreshFocus();
                            return true;

                        case "Return":
                            PlaySelectedTrack();
                            return true;
                    }
                    return true;
            }

            return false;
        }

        public void ShowMiniPlayer(VideoItem item, bool isPlaying)
        {
            if (miniDock == null) return;
            miniDock.Bind(item, isPlaying);
            miniDock.Show();
        }

        public void HideMiniPlayer()
        {
            if (focus == FocusArea.MiniPlayer) focus = focusBeforeMini;
            miniDock?.Hide();
            RefreshFocus();
        }
    }
}
