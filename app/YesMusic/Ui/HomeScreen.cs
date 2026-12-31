using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using YesMusic.Config;
using YesMusic.Data;
using Tizen.NUI;
using Tizen.NUI.BaseComponents;
using static YesMusic.I18n;

namespace YesMusic.Ui
{
    // YesMusic native TV experience:
    // Top bar: Horizontal TopNav (Logo, Tabs: Home, Explore, Charts, Playlists, Library, Search, Clock, Profile, Settings)
    // Left column: Vertical category pills ("Quick Picks", "Feel Good", "Romance", "Relax", "Energize", "Party", "Workout", "Focus")
    // Center / Right content: Shelves / FeedGrid with 3px glowing remote focus borders
    // Bottom-Right: Dedicated "Now Playing" mini player remote dock
    public class HomeScreen : Screen
    {
        private class Section
        {
            public string Key, Title, Icon, CacheKey, EmptyText;
            public Func<string, Task<FeedPage>> Loader;
            public bool Shelves;
            public bool RefreshOnOpen;
            public Func<Screen> Embed = null;
        }

        private const int ContentX = 200;
        private const int ContentTop = 90;
        private const int OpenDelayMs = 350;
        private const float EmbedScale = (1920f - 200) / 1920f;
        private static readonly TimeSpan StaleAfter = TimeSpan.FromMinutes(5);
        private const int PrewarmIdleMs = 1500;

        private readonly List<Section> sections = new List<Section>();
        private readonly Dictionary<string, Screen> embedded = new Dictionary<string, Screen>();
        private readonly Dictionary<string, View> feeds = new Dictionary<string, View>();
        private readonly Dictionary<string, DateTime> loadedAt = new Dictionary<string, DateTime>();
        private readonly View feedHost;
        private View feedView;
        private readonly View embedHost;
        private TopNav topNav;
        private MiniPlayerDock miniDock;
        private Screen shown;
        private Timer prewarmTimer;
        private string signature;
        private int current;
        private enum MiniReturn { None, Feed, Chips, TopNav }
        private bool inTopNav = false;
        private bool inMiniPlayer = false;
        private bool inChips = false;
        private MiniReturn miniReturn = MiniReturn.None;
        private bool dirty = true;

        private class MoodChip
        {
            public string Name;
            public string Params;
            public View View;
            public TextLabel Label;
            public View Border;
        }

        private readonly List<MoodChip> moodChips = new List<MoodChip>();
        private View chipClipView, chipContainer;
        private int chipFocusIndex = 0;
        private int activeChipIndex = 0;
        private bool hasChips => moodChips.Count > 0 && current == 0;
        private FeedPage homeBasePage;
        private readonly Dictionary<string, FeedPage> moodFeedCache = new Dictionary<string, FeedPage>();

        public HomeScreen(App app) : base(app)
        {
            Root.BackgroundColor = Theme.Background;

            feedHost = new View { Position = new Position(0, 0), Size = new Size(1920, 1080) };
            Root.Add(feedHost);

            embedHost = new View
            {
                Position = new Position(ContentX, ContentTop),
                Size = new Size(1920 - ContentX, 1080 - ContentTop),
                ClippingMode = ClippingModeType.ClipChildren
            };
            embedHost.Hide();
            Root.Add(embedHost);

            // Reusable Top Navigation Bar
            topNav = new TopNav(0);
            topNav.TabSelected += idx => App.NavigateTab(idx);
            topNav.ProfileClicked += () => App.OpenAccount();
            topNav.SettingsClicked += () => App.OpenSettings();
            Root.Add(topNav);

            // Bottom-Right "Now Playing" remote dock (Mockup 6)
            miniDock = new MiniPlayerDock();
            miniDock.ExpandRequested += () => App.ExpandPlayer();
            miniDock.PlayPauseRequested += () => { App.MinimizedPlayer?.TogglePlayPause(); SyncMiniPlayer(); };
            miniDock.PrevRequested += () => { App.MinimizedPlayer?.SkipPrevious(); SyncMiniPlayer(); };
            miniDock.NextRequested += () => { App.MinimizedPlayer?.SkipNext(); SyncMiniPlayer(); };
            Root.Add(miniDock);

            Theme.OnThemeChanged += OnThemeUpdated;
        }

        public override void SyncMiniPlayer()
        {
            miniDock?.Sync();
            if (miniDock != null && !miniDock.Visibility && inMiniPlayer)
            {
                inMiniPlayer = false;
                UpdateFocus();
            }
        }

        public void NavigateToTab(int index)
        {
            if (index >= 0 && index <= 4)
            {
                topNav?.SetActive(index);
                ShowSection(index);
                UpdateFocus();
            }
        }

        private void OnThemeUpdated()
        {
            Root.BackgroundColor = Theme.Background;
            InvalidateRows();
            ApplyPending(reloadFeed: true);
            UpdateFocus();
        }

        public void ShowUpdate(string version, string url)
        {
            if (embedded.TryGetValue("settings", out Screen settings) && settings != shown)
            {
                DropEmbedded("settings");
            }
        }

        private IFeedView Feed => feedView as IFeedView;

        public bool HasContent => Feed == null || Feed.Count > 0;

        private void DropEmbedded(string key)
        {
            if (embedded.TryGetValue(key, out Screen s))
            {
                embedHost.Remove(s.Root);
                s.Root.Dispose();
                embedded.Remove(key);
            }
        }

        public void InvalidateRows()
        {
            dirty = true;
            homeBasePage = null;
            YouTube.InvalidateHomeCache();
        }

        public void ReplaceEmbedded(Screen old, Screen replacement)
        {
            foreach (KeyValuePair<string, Screen> e in embedded)
            {
                if (e.Value != old)
                {
                    continue;
                }
                old.OnHide();
                embedHost.Remove(old.Root);
                old.Root.Dispose();
                embedded[e.Key] = replacement;
                Host(replacement);
                if (shown == old)
                {
                    shown = replacement;
                    replacement.OnShow();
                }
                else
                {
                    replacement.Root.Hide();
                }
                return;
            }
        }

        public override void OnShow()
        {
            topNav?.SetActive(current);
            topNav?.RefreshAccount();
            if (dirty)
            {
                ApplyPending(reloadFeed: true);
            }
            else
            {
                if (current < sections.Count && sections[current].Key == "library")
                {
                    loadedAt.Remove("library");
                    ShowSection(current);
                }
                Feed?.RefreshProgress();
                shown?.OnShow();
            }
            SyncMiniPlayer();
            UpdateFocus();
            StartPrewarm();
        }

        public override void OnHide()
        {
            prewarmTimer?.Stop();
            prewarmTimer = null;
            shown?.OnHide();
        }

        public override void OnPause()
        {
            shown?.OnPause();
        }

        private void ApplyPending(bool reloadFeed)
        {
            if (!dirty)
            {
                return;
            }
            dirty = false;
            if (!Rebuild() && reloadFeed)
            {
                loadedAt.Clear();
                if (current < sections.Count && sections[current].Embed == null)
                {
                    ShowSection(current);
                }
            }
        }

        private List<Section> BuildSections()
        {
            return new List<Section>
            {
                new Section
                {
                    Key = "listen_now", Title = T("Home"), Icon = "home",
                    CacheKey = YouTube.SignedIn() ? "music-home-auth" : "music-home",
                    Shelves = true, RefreshOnOpen = true,
                    Loader = async c =>
                    {
                        if (!string.IsNullOrEmpty(c))
                        {
                            return await YouTube.BrowseHomeRichAsync(c);
                        }
                        var p = await YouTube.BrowseHomeRichAsync();
                        if (p != null)
                        {
                            homeBasePage = p;
                            if (p.Chips != null && p.Chips.Count > 0)
                            {
                                UiGuard.Post("HomeScreen.SetupChips", () => SetupChips(p.Chips));
                            }
                        }
                        return p ?? new FeedPage();
                    },
                    EmptyText = T("Your personalized music recommendations are loading..."),
                },
                new Section
                {
                    Key = "explore", Title = T("Explore"), Icon = "view_list", CacheKey = "music-explore", Shelves = true,
                    Loader = c => YouTube.BrowseExploreRichAsync(),
                    EmptyText = T("Explore new music releases, albums, singles, and moods & genres."),
                },
                new Section
                {
                    Key = "charts", Title = T("Charts"), Icon = "trending", CacheKey = "music-charts", Shelves = true,
                    Loader = c => YouTube.BrowseChartsRichAsync(),
                    EmptyText = T("Explore Top 100 Charts, Trending Hits, and Top Artists..."),
                },
                new Section
                {
                    Key = "playlists", Title = T("Playlists"), Icon = "view_list",
                    CacheKey = YouTube.SignedIn() ? "music-playlists-v2-auth" : "music-playlists-v2",
                    Shelves = true, RefreshOnOpen = true,
                    Loader = c => YouTube.BrowsePlaylistsAsync(),
                    EmptyText = T("Your YouTube Music playlists and curated mixes."),
                },
                new Section
                {
                    Key = "library", Title = T("Library"), Icon = "music",
                    CacheKey = YouTube.SignedIn() ? "music-library-v2-auth" : "music-library-v2",
                    Shelves = true, RefreshOnOpen = true,
                    Loader = c => YouTube.BrowseLibraryAsync(),
                    EmptyText = T("Your library, liked songs, and recently played history."),
                },
            };
        }

        private bool Rebuild()
        {
            List<Section> next = BuildSections();
            var sig = new System.Text.StringBuilder();
            foreach (Section s in next)
            {
                sig.Append(s.Key).Append('|').Append(s.Title).Append('|').Append(s.Icon).Append('|').Append(s.CacheKey).Append('|').Append(s.Loader != null).Append('\n');
            }
            if (signature != null && sig.ToString() == signature)
            {
                return false;
            }
            signature = sig.ToString();
            string currentKey = current < sections.Count ? sections[current].Key : null;
            sections.Clear();
            sections.AddRange(next);

            foreach (string key in new List<string>(embedded.Keys))
            {
                if (embedded[key] != shown)
                {
                    DropEmbedded(key);
                }
            }

            foreach (View v in feeds.Values)
            {
                feedHost.Remove(v);
                v.Dispose();
            }
            feeds.Clear();
            loadedAt.Clear();
            feedView = null;

            int index = currentKey != null ? sections.FindIndex(s => s.Key == currentKey) : 0;
            if (index < 0) index = 0;
            ShowSection(index);
            return true;
        }

        private void Host(Screen screen)
        {
            View r = screen.Root;
            r.WidthResizePolicy = ResizePolicyType.Fixed;
            r.HeightResizePolicy = ResizePolicyType.Fixed;
            r.Size = new Size(1920, 1080);
            r.ParentOrigin = Tizen.NUI.ParentOrigin.TopLeft;
            r.PivotPoint = Tizen.NUI.PivotPoint.TopLeft;
            r.PositionUsesPivotPoint = true;
            r.Scale = new Vector3(EmbedScale, EmbedScale, 1f);
            r.Position = new Position(0, (1080 - 1080 * EmbedScale) / 2);
            embedHost.Add(r);
        }

        private void ShowSection(int index)
        {
            if (index < 0 || index >= sections.Count) return;
            current = index;
            Section s = sections[index];

            if (chipClipView != null)
            {
                if (index == 0) chipClipView.Show();
                else chipClipView.Hide();
            }

            if (s.Embed != null)
            {
                Screen screen = EmbeddedFor(s);
                ShowFeed(null);
                if (shown != screen)
                {
                    HideEmbedded();
                    shown = screen;
                    screen.Root.Show();
                    screen.OnShow();
                }
                embedHost.Show();
                return;
            }

            HideEmbedded();
            embedHost.Hide();

            bool built = feeds.ContainsKey(s.Key);
            View v = FeedFor(s);
            ShowFeed(v);
            if (built && Feed != null)
            {
                Feed.RefreshProgress();
                bool skipMoodClobber = s.Key == "listen_now" && activeChipIndex > 0;
                if (!skipMoodClobber && (s.RefreshOnOpen || !loadedAt.TryGetValue(s.Key, out DateTime at) || DateTime.Now - at > StaleAfter))
                {
                    loadedAt[s.Key] = DateTime.Now;
                    Feed.Refresh();
                }
            }
        }

        private void ShowFeed(View v)
        {
            if (feedView == v) return;
            if (feedView != null)
            {
                Feed?.SetFocused(false);
                feedView.Hide();
            }
            feedView = v;
            if (v != null)
            {
                v.Show();
                Feed?.Wake();
            }
        }

        private View FeedFor(Section s)
        {
            if (feeds.TryGetValue(s.Key, out View v))
            {
                return v;
            }
            int top = ContentTop;
            int x = s.Key == "listen_now" ? ContentX : 40;
            int w = s.Key == "listen_now" ? (1920 - ContentX) : 1840;
            if (s.Shelves && s.Loader != null)
            {
                var list = new ShelfList(w, 1080 - top) { Position = new Position(x, top) };
                list.Show(s.Loader, s.CacheKey);
                v = list;
            }
            else
            {
                var grid = new FeedGrid(w, 1080 - top) { Position = new Position(x, top) };
                grid.Show(s.Loader, s.CacheKey, s.EmptyText);
                v = grid;
            }
            v.Hide();
            feedHost.Add(v);
            feeds[s.Key] = v;
            loadedAt[s.Key] = DateTime.Now;
            return v;
        }

        private Screen EmbeddedFor(Section s)
        {
            if (!embedded.TryGetValue(s.Key, out Screen screen))
            {
                screen = s.Embed();
                embedded[s.Key] = screen;
                Host(screen);
                screen.Root.Hide();
            }
            return screen;
        }

        private void StartPrewarm()
        {
            if (prewarmTimer != null) return;
            prewarmTimer = new Timer(500);
            prewarmTimer.Tick += (sender, e) => UiGuard.Tick("HomeScreen.prewarm", () =>
            {
                if (!UiWork.IdleFor(PrewarmIdleMs)) return true;
                foreach (Section s in sections)
                {
                    if (s.Embed != null && !embedded.ContainsKey(s.Key))
                    {
                        EmbeddedFor(s);
                        return true;
                    }
                }
                foreach (Section s in sections)
                {
                    if (s.Embed == null && s.Loader != null && !s.Key.StartsWith("search:") && !feeds.ContainsKey(s.Key))
                    {
                        FeedFor(s);
                        return true;
                    }
                }
                prewarmTimer = null;
                return false;
            });
            prewarmTimer.Start();
        }

        private void HideEmbedded()
        {
            if (shown != null)
            {
                shown.OnHide();
                shown.Root.Hide();
                shown = null;
            }
        }

        private bool ContentFocusable()
        {
            if (current < 0 || current >= sections.Count) return false;
            Section s = sections[current];
            if (s.Embed != null) return true;
            return Feed != null && Feed.Count > 0;
        }

        private void UpdateFocus()
        {
            topNav?.SetFocused(inTopNav);
            miniDock?.SetFocused(inMiniPlayer);

            for (int i = 0; i < moodChips.Count; i++)
            {
                bool isFocused = inChips && i == chipFocusIndex;
                bool isActive = (i == activeChipIndex);
                var c = moodChips[i];

                if (c.Border != null)
                {
                    if (isFocused) c.Border.Show();
                    else c.Border.Hide();
                }

                if (isFocused)
                {
                    c.View.BackgroundColor = Theme.SurfaceFocused;
                    c.Label.TextColor = Theme.FocusRingCyan;
                }
                else if (isActive)
                {
                    c.View.BackgroundColor = Theme.AccentPink;
                    c.Label.TextColor = Color.White;
                }
                else
                {
                    c.View.BackgroundColor = Theme.Surface;
                    c.Label.TextColor = Theme.TextDim;
                }
            }

            Feed?.SetFocused(!inTopNav && !inMiniPlayer && !inChips && shown == null);
            UpdateChipsVisual();
        }

        // Left vertical category pills (Mockup 6) - dynamically populated from YouTube
        private void SetupChips(List<(string Name, string Params)> chips)
        {
            if (chips == null || chips.Count == 0)
            {
                foreach (var c in moodChips)
                {
                    if (c.View != null)
                    {
                        chipContainer?.Remove(c.View);
                        c.View.Dispose();
                    }
                }
                moodChips.Clear();
                chipClipView?.Hide();
                return;
            }

            var list = new List<(string Name, string Params)> { (T("All"), "") };
            list.AddRange(chips);

            if (chipClipView == null)
            {
                chipClipView = new View
                {
                    Position = new Position(18, 92),
                    Size = new Size(172, 956),
                    ClippingMode = ClippingModeType.ClipChildren
                };
                Root.Add(chipClipView);

                chipContainer = new View { Position = new Position(0, 0), Size = new Size(172, 2000) };
                chipClipView.Add(chipContainer);
            }

            foreach (var c in moodChips)
            {
                if (c.View != null)
                {
                    chipContainer.Remove(c.View);
                    c.View.Dispose();
                }
            }
            moodChips.Clear();

            int curY = 6;
            for (int i = 0; i < list.Count; i++)
            {
                var item = list[i];
                int pillW = 152;
                int pillH = 44;

                var pill = Widgets.Rounded(i == activeChipIndex ? Theme.AccentPink : Theme.Surface, pillW, pillH, 22);
                pill.Position = new Position(10, curY);
                pill.PivotPoint = Tizen.NUI.PivotPoint.Center;
                pill.PositionUsesPivotPoint = false;

                var border = Widgets.CreateFocusBorder(pillW, pillH, 22, Theme.FocusRingCyan, Theme.SurfaceFocused);
                border.Hide();
                pill.Add(border);

                var label = Widgets.Label(item.Name, Theme.SmallSize + 1, i == activeChipIndex ? Color.White : Theme.TextDim, pillW - 20, pillH, ellipsis: false);
                label.Position = new Position(10, 0);
                label.HorizontalAlignment = HorizontalAlignment.Center;
                label.VerticalAlignment = VerticalAlignment.Center;
                pill.Add(label);

                chipContainer.Add(pill);
                moodChips.Add(new MoodChip { Name = item.Name, Params = item.Params, View = pill, Label = label, Border = border });

                curY += pillH + 12;
            }
            chipContainer.SizeHeight = curY + 60;
            UpdateChipsVisual();
        }

        private void UpdateChipsVisual()
        {
            if (moodChips.Count == 0) return;

            if (inChips && chipFocusIndex >= 0 && chipFocusIndex < moodChips.Count && chipClipView != null)
            {
                var target = moodChips[chipFocusIndex];
                float chipY = target.View.PositionY;
                float chipH = target.View.SizeHeight;
                float clipH = chipClipView.SizeHeight;
                float contY = chipContainer.PositionY;

                if (chipY + contY + chipH > clipH - 40)
                {
                    chipContainer.PositionY = -(chipY + chipH - clipH + 60);
                }
                else if (chipY + contY < 40)
                {
                    chipContainer.PositionY = Math.Min(0, -(chipY - 40));
                }
            }
        }

        private void SelectChip(int index)
        {
            if (index < 0 || index >= moodChips.Count) return;
            activeChipIndex = index;
            UpdateFocus();
            var chip = moodChips[index];

            if (feeds.TryGetValue("listen_now", out View v) && v is ShelfList sl)
            {
                if (index == 0 || string.IsNullOrEmpty(chip.Params) || chip.Params == "FEmusic_home")
                {
                    sl.Show(async c =>
                    {
                        if (!string.IsNullOrEmpty(c))
                        {
                            return await YouTube.BrowseHomeRichAsync(c);
                        }
                        if (homeBasePage != null && homeBasePage.Shelves.Count > 0)
                            return homeBasePage;
                        var fresh = await YouTube.BrowseHomeRichAsync();
                        if (fresh != null && fresh.Shelves.Count > 0)
                            homeBasePage = fresh;
                        return homeBasePage ?? new FeedPage();
                    }, YouTube.SignedIn() ? "music-home-auth" : "music-home");
                }
                else
                {
                    if (moodFeedCache.TryGetValue(chip.Params, out FeedPage cached) && cached.Shelves.Count > 0)
                    {
                        sl.Show(c => Task.FromResult(cached), "chip-" + chip.Name);
                    }
                    else
                    {
                        sl.Show(async c =>
                        {
                            try
                            {
                                var page = await YouTube.BrowseMusicFeedAsync(chip.Params);
                                if (page != null && page.Shelves.Count > 0)
                                {
                                    moodFeedCache[chip.Params] = page;
                                    return page;
                                }
                            }
                            catch (Exception ex)
                            {
                                Tizen.Log.Error("YesMusic", "SelectChip error: " + ex.Message);
                            }
                            return homeBasePage ?? new FeedPage();
                        }, "chip-" + chip.Name);
                    }
                }
            }
        }

        public override bool OnKey(string key)
        {
            bool back = key == "XF86Back" || key == "Escape";

            // Direct Remote Play/Pause button: jump focus straight into Mini-Player first,
            // then toggle Play/Pause on subsequent presses from inside Mini-Player.
            if (MiniPlayerDock.IsPlayPauseKey(key))
            {
                if (!inMiniPlayer)
                {
                    if (miniDock != null && miniDock.Visibility)
                    {
                        miniReturn = inTopNav ? MiniReturn.TopNav : inChips ? MiniReturn.Chips : MiniReturn.Feed;
                        inTopNav = false;
                        inChips = false;
                        inMiniPlayer = true;
                        UpdateFocus();
                    }
                    return true;
                }
                miniDock?.HandleKey(key);
                SyncMiniPlayer();
                return true;
            }

            // In TopNav
            if (inTopNav)
            {
                if (back || key == "Down")
                {
                    inTopNav = false;
                    topNav.SetFocused(false);
                    if (!ContentFocusable() && hasChips)
                    {
                        inChips = true;
                        chipFocusIndex = activeChipIndex;
                    }
                    UpdateFocus();
                    return true;
                }
                if (topNav.HandleKey(key))
                {
                    return true;
                }
                return true;
            }

            // In Mini Player Dock
            if (inMiniPlayer)
            {
                if (key == "Up" || back)
                {
                    inMiniPlayer = false;
                    miniDock?.SetFocused(false);
                    if (miniReturn == MiniReturn.Chips && hasChips)
                    {
                        inChips = true;
                    }
                    else if (miniReturn == MiniReturn.TopNav)
                    {
                        inTopNav = true;
                    }
                    miniReturn = MiniReturn.None;
                    UpdateFocus();
                    return true;
                }
                if (miniDock.HandleKey(key))
                {
                    return true;
                }
                return true;
            }

            // In Category Pills
            if (inChips)
            {
                switch (key)
                {
                    case "Up":
                        if (chipFocusIndex > 0)
                        {
                            chipFocusIndex--;
                            UpdateFocus();
                        }
                        else
                        {
                            inChips = false;
                            inTopNav = true;
                            UpdateFocus();
                        }
                        return true;

                    case "Down":
                        if (chipFocusIndex < moodChips.Count - 1)
                        {
                            chipFocusIndex++;
                            UpdateFocus();
                        }
                        else if (miniDock != null && miniDock.Visibility)
                        {
                            miniReturn = MiniReturn.Chips;
                            inChips = false;
                            inMiniPlayer = true;
                            UpdateFocus();
                        }
                        return true;

                    case "Right":
                        if (ContentFocusable())
                        {
                            inChips = false;
                            UpdateFocus();
                        }
                        return true;

                    case "Return":
                        SelectChip(chipFocusIndex);
                        return true;

                    default:
                        if (back)
                        {
                            return false; // Exit app from leftmost root
                        }
                        return true;
                }
            }

            // In Hosted Screens
            if (shown != null)
            {
                if (!shown.OnKey(key))
                {
                    if (key == "Up")
                    {
                        inTopNav = true;
                        UpdateFocus();
                        return true;
                    }
                    if (back || key == "Left")
                    {
                        inChips = true;
                        chipFocusIndex = activeChipIndex;
                        UpdateFocus();
                        return true;
                    }
                }
                ApplyPending(reloadFeed: false);
                return true;
            }

            if (back)
            {
                if (hasChips && !inChips)
                {
                    inChips = true;
                    chipFocusIndex = activeChipIndex;
                    UpdateFocus();
                    return true;
                }
                return false;
            }

            if (key == "Return")
            {
                VideoItem item = Feed?.FocusedItem;
                if (item != null)
                {
                    if (item.IsList)
                    {
                        App.Play(item);
                    }
                    else
                    {
                        var (upcoming, history) = Feed?.GetCurrentQueue() ?? (null, null);
                        App.Play(item, upcoming, history);
                    }
                }
                return true;
            }

            // In Content Feed
            if (Feed != null)
            {
                bool moved = Feed.Count > 0 && Feed.Move(key);
                if (!moved)
                {
                    if (key == "Left")
                    {
                        if (hasChips)
                        {
                            inChips = true;
                            chipFocusIndex = activeChipIndex;
                        }
                    }
                    else if (key == "Up")
                    {
                        inTopNav = true;
                    }
                    else if (key == "Down")
                    {
                        if (miniDock != null && miniDock.Visibility)
                        {
                            miniReturn = MiniReturn.Feed;
                            inMiniPlayer = true;
                        }
                    }
                }
            }

            UpdateFocus();
            return true;
        }

        // Mini Player Dock controls
        public void ShowMiniPlayer(VideoItem item, bool isPlaying)
        {
            if (miniDock == null) return;
            miniDock.Bind(item, isPlaying);
            miniDock.Show();
        }

        public void HideMiniPlayer()
        {
            inMiniPlayer = false;
            miniDock?.Hide();
            UpdateFocus();
        }
    }
}
