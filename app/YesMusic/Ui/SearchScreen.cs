using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using YesMusic.Data;
using Tizen.NUI;
using Tizen.NUI.BaseComponents;
using static YesMusic.I18n;

namespace YesMusic.Ui
{
    // Search Screen: TV view with QWERTY keyboard including default numbers row,
    // live dynamic search suggestions from YouTube, and real-time search results.
    public class SearchScreen : Screen
    {
        private static readonly string[][] KeyboardLayout =
        {
            new[] { "1", "2", "3", "4", "5", "6", "7", "8", "9", "0" },
            new[] { "Q", "W", "E", "R", "T", "Y", "U", "I", "O", "P" },
            new[] { "A", "S", "D", "F", "G", "H", "J", "K", "L", "-" },
            new[] { "Z", "X", "C", "V", "B", "N", "M", ",", ".", "⌫" }
        };
        private static readonly string[] BottomRow = { "Space", "Backspace", "Clear", "Search" };

        private enum NavZone { TopNav, Keyboard, Suggestions, Genres, FilterTabs, Results, MiniPlayer }

        private class FilterTab
        {
            public string Label;
            public string Params;
            public View Root;
            public View Border;
            public TextLabel Text;
            public int X;
            public int Width;
        }

        private static readonly string[] TabPriority =
        {
            "Songs", "Videos", "Albums", "Artists", "Community playlists",
            "Featured playlists", "Podcasts", "Episodes", "Profiles"
        };

        private readonly TopNav topNav;
        private readonly MiniPlayerDock miniDock;

        private readonly View inputBox;
        private readonly TextLabel queryLabel;
        private readonly List<List<View>> keyViews = new List<List<View>>();
        private readonly List<List<TextLabel>> keyLabels = new List<List<TextLabel>>();
        private readonly List<List<View>> keyBorders = new List<List<View>>();

        private class SuggestionCard
        {
            public View Root;
            public View Border;
            public ImageView Icon;
            public TextLabel Title;
            public string Query;
        }

        private class GenreTag
        {
            public View Root;
            public View Border;
            public TextLabel Label;
            public string Genre;
        }

        private readonly List<SuggestionCard> suggestionCards = new List<SuggestionCard>();
        private readonly List<GenreTag> genreTags = new List<GenreTag>();
        private readonly TextLabel suggTitle, suggEmptyLabel;

        private readonly View filterTabsHost, filterStrip;
        private readonly List<FilterTab> filterTabs = new List<FilterTab>();
        private readonly Dictionary<int, FeedRow> tabRows = new Dictionary<int, FeedRow>();
        private readonly TextLabel resultsCountLabel;
        private Animation filterSlide;

        private readonly View resultsHost;
        private FeedRow resultsRow;

        private string query = "";
        private string activeQuery = "";
        private NavZone zone = NavZone.Keyboard;
        private NavZone zoneBeforeMini = NavZone.Keyboard;
        private int keyR = 1, keyC = 0; // starts on 'Q' (or row 0 '1')
        private int suggIdx = 0;
        private int genreIdx = 0;
        private int filterFocusIdx = 0;
        private int activeTabIdx = 0;
        private int searchGen = 0;
        private Timer suggestDebounce;

        public SearchScreen(App app) : base(app)
        {
            Root.BackgroundColor = Theme.Background;

            topNav = new TopNav(5); // "Search" active
            topNav.TabSelected += idx => { if (idx != 5) App.NavigateTab(idx); };
            topNav.ProfileClicked += () => App.OpenAccount();
            topNav.SettingsClicked += () => App.OpenSettings();
            Root.Add(topNav);

            // Left Pane: Search Input Box
            int leftX = 60;
            inputBox = Widgets.Rounded(Theme.Surface, 820, 56, 16);
            inputBox.Position = new Position(leftX, 88);
            var searchIcon = Widgets.Icon("search", 22, Theme.FocusRingCyan);
            searchIcon.Position = new Position(18, 17);
            inputBox.Add(searchIcon);

            queryLabel = Widgets.Label(T("Search songs, artists, albums, playlists..."), Theme.BodySize - 2, Theme.TextDim, 740, 36, ellipsis: false);
            queryLabel.Position = new Position(54, 10);
            queryLabel.VerticalAlignment = VerticalAlignment.Center;
            inputBox.Add(queryLabel);
            Root.Add(inputBox);

            // TV On-Screen Keyboard with Numbers Row (Row 0)
            int kbY = 154;
            int keyW = 74;
            int keyH = 48;
            int keyGap = 8;

            for (int r = 0; r < KeyboardLayout.Length; r++)
            {
                var rowViews = new List<View>();
                var rowLabels = new List<TextLabel>();
                var rowBorders = new List<View>();

                int curX = leftX;
                for (int c = 0; c < KeyboardLayout[r].Length; c++)
                {
                    string txt = KeyboardLayout[r][c];
                    var kView = Widgets.Rounded(Theme.Surface, keyW, keyH, 12);
                    kView.Position = new Position(curX, kbY + r * (keyH + keyGap));
                    kView.PivotPoint = Tizen.NUI.PivotPoint.Center;
                    kView.PositionUsesPivotPoint = false;

                    var border = Widgets.CreateFocusBorder(keyW, keyH, 12, Theme.FocusRingCyan);
                    border.Hide();
                    kView.Add(border);
                    rowBorders.Add(border);

                    var kLabel = Widgets.Label(txt, 19, Theme.Text, keyW, keyH, ellipsis: false);
                    kLabel.HorizontalAlignment = HorizontalAlignment.Center;
                    kLabel.VerticalAlignment = VerticalAlignment.Center;
                    kView.Add(kLabel);

                    Root.Add(kView);
                    rowViews.Add(kView);
                    rowLabels.Add(kLabel);

                    curX += keyW + keyGap;
                }

                keyViews.Add(rowViews);
                keyLabels.Add(rowLabels);
                keyBorders.Add(rowBorders);
            }

            // Bottom action row: Space, Backspace, Clear, Search
            var botViews = new List<View>();
            var botLabels = new List<TextLabel>();
            var botBorders = new List<View>();

            int botY = kbY + KeyboardLayout.Length * (keyH + keyGap);
            int[] botWidths = { 310, 160, 160, 162 };
            int bX = leftX;

            for (int c = 0; c < BottomRow.Length; c++)
            {
                string txt = BottomRow[c];
                int w = botWidths[c];

                var kView = Widgets.Rounded(c == 3 ? Theme.AccentPink : Theme.Surface, w, keyH, 12);
                kView.Position = new Position(bX, botY);
                kView.PivotPoint = Tizen.NUI.PivotPoint.Center;
                kView.PositionUsesPivotPoint = false;

                var border = Widgets.CreateFocusBorder(w, keyH, 12, Theme.FocusRingCyan);
                border.Hide();
                kView.Add(border);
                botBorders.Add(border);

                var kLabel = Widgets.Label(txt, 16, Color.White, w, keyH, ellipsis: false);
                kLabel.HorizontalAlignment = HorizontalAlignment.Center;
                kLabel.VerticalAlignment = VerticalAlignment.Center;
                kView.Add(kLabel);

                Root.Add(kView);
                botViews.Add(kView);
                botLabels.Add(kLabel);

                bX += w + keyGap;
            }
            keyViews.Add(botViews);
            keyLabels.Add(botLabels);
            keyBorders.Add(botBorders);

            // Right Pane: Recent Searches / Dynamic Live Suggestions
            int rightX = 930;
            suggTitle = Widgets.Label(T("Recent Searches"), 20, Color.White, 460, 28, ellipsis: false);
            suggTitle.Position = new Position(rightX, 88);
            Root.Add(suggTitle);

            suggEmptyLabel = Widgets.Label(T("Your recent searches will appear here"), 15, Theme.TextDim, 460, 44, ellipsis: false);
            suggEmptyLabel.Position = new Position(rightX, 128);
            suggEmptyLabel.Hide();
            Root.Add(suggEmptyLabel);

            int cardW = 460;
            int cardH = 44;
            int sY = 122;

            for (int i = 0; i < 5; i++)
            {
                var sCard = Widgets.Rounded(Theme.Surface, cardW, cardH, 12);
                sCard.Position = new Position(rightX, sY + i * (cardH + 8));
                sCard.PivotPoint = Tizen.NUI.PivotPoint.Center;
                sCard.PositionUsesPivotPoint = false;

                var border = Widgets.CreateFocusBorder(cardW, cardH, 12, Theme.FocusRingCyan);
                border.Hide();
                sCard.Add(border);

                var iconBox = Widgets.Rounded(Theme.SurfaceHigh, 32, 32, 8);
                iconBox.Position = new Position(6, 6);
                var mIcon = Widgets.Icon("search", 16, Theme.FocusRingCyan);
                mIcon.Position = new Position(8, 8);
                iconBox.Add(mIcon);
                sCard.Add(iconBox);

                var tLbl = Widgets.Label("", 15, Color.White, cardW - 56, cardH, ellipsis: true);
                tLbl.Position = new Position(48, 0);
                tLbl.VerticalAlignment = VerticalAlignment.Center;
                sCard.Add(tLbl);

                Root.Add(sCard);
                sCard.Hide();
                suggestionCards.Add(new SuggestionCard { Root = sCard, Border = border, Icon = mIcon, Title = tLbl, Query = "" });
            }

            // Right Pane: Browse by Genre
            int genreY = 384;
            var genreTitle = Widgets.Label(T("Browse by Genre"), 20, Color.White, 460, 28, ellipsis: false);
            genreTitle.Position = new Position(rightX, genreY);
            Root.Add(genreTitle);

            var genres = new[]
            {
                new { Name = "Bollywood", Color = new Color(0.85f, 0.25f, 0.35f, 0.90f) },
                new { Name = "Punjabi", Color = new Color(0.70f, 0.40f, 0.15f, 0.90f) },
                new { Name = "Tamil", Color = new Color(0.15f, 0.55f, 0.65f, 0.90f) },
                new { Name = "Indie", Color = new Color(0.25f, 0.35f, 0.70f, 0.90f) },
                new { Name = "Lofi & Relax", Color = new Color(0.55f, 0.25f, 0.65f, 0.90f) },
                new { Name = "Hip-Hop", Color = new Color(0.18f, 0.35f, 0.60f, 0.90f) },
                new { Name = "Devotional", Color = new Color(0.80f, 0.45f, 0.12f, 0.90f) }
            };

            int gY = genreY + 32;
            int gX = rightX;

            for (int i = 0; i < genres.Length; i++)
            {
                var g = genres[i];
                int gW = Math.Max(104, g.Name.Length * 11 + 26);
                int gH = 40;

                if (gX + gW > 1860)
                {
                    gX = rightX;
                    gY += gH + 8;
                }

                var gCard = Widgets.Rounded(g.Color, gW, gH, 18);
                gCard.Position = new Position(gX, gY);
                gCard.PivotPoint = Tizen.NUI.PivotPoint.Center;
                gCard.PositionUsesPivotPoint = false;

                var border = Widgets.CreateFocusBorder(gW, gH, 18, Theme.FocusRingCyan, g.Color);
                border.Hide();
                gCard.Add(border);

                var gLbl = Widgets.Label(g.Name, 15, Color.White, gW, gH, ellipsis: false);
                gLbl.HorizontalAlignment = HorizontalAlignment.Center;
                gLbl.VerticalAlignment = VerticalAlignment.Center;
                gCard.Add(gLbl);

                Root.Add(gCard);
                genreTags.Add(new GenreTag { Root = gCard, Border = border, Label = gLbl, Genre = g.Name });

                gX += gW + 10;
            }

            // Category Filter Tabs (populated dynamically from YouTube Music Search)
            filterTabsHost = new View
            {
                Position = new Position(60, 466),
                Size = new Size(1460, 44),
                ClippingMode = ClippingModeType.ClipChildren
            };
            filterStrip = new View { Position = new Position(0, 0), Size = new Size(4000, 44) };
            filterTabsHost.Add(filterStrip);
            filterTabsHost.Hide();
            Root.Add(filterTabsHost);

            resultsCountLabel = Widgets.Label("", 15, Theme.TextDim, 340, 32, ellipsis: false);
            resultsCountLabel.Position = new Position(1520, 472);
            resultsCountLabel.HorizontalAlignment = HorizontalAlignment.End;
            resultsCountLabel.VerticalAlignment = VerticalAlignment.Center;
            resultsCountLabel.Hide();
            Root.Add(resultsCountLabel);

            // Results Row (loaded dynamically via FeedRow, full height for card artwork + metadata)
            resultsHost = new View
            {
                Position = new Position(40, 514),
                Size = new Size(1840, 420),
                ClippingMode = ClippingModeType.ClipChildren
            };
            resultsHost.Hide();
            Root.Add(resultsHost);

            // Mini Player Dock
            miniDock = new MiniPlayerDock();
            miniDock.ExpandRequested += () => App.ExpandPlayer();
            miniDock.PlayPauseRequested += () => { App.MinimizedPlayer?.TogglePlayPause(); SyncMiniPlayer(); };
            miniDock.PrevRequested += () => { App.MinimizedPlayer?.SkipPrevious(); SyncMiniPlayer(); };
            miniDock.NextRequested += () => { App.MinimizedPlayer?.SkipNext(); SyncMiniPlayer(); };
            Root.Add(miniDock);

            SyncMiniPlayer();
            RefreshSuggestions();
            UpdateFocusVisuals();
        }

        public override void SyncMiniPlayer()
        {
            miniDock?.Sync();
            if (miniDock != null && !miniDock.Visibility && zone == NavZone.MiniPlayer)
            {
                zone = (resultsRow != null && resultsHost.Visibility) ? NavZone.Results : NavZone.Keyboard;
                UpdateFocusVisuals();
            }
        }

        private void RefreshSuggestions()
        {
            if (string.IsNullOrWhiteSpace(query))
            {
                suggTitle.Text = T("Recent Searches");
                var recent = LocalStore.LoadRecentSearches();
                int count = Math.Min(suggestionCards.Count, recent.Count);
                for (int i = 0; i < suggestionCards.Count; i++)
                {
                    if (i < count)
                    {
                        suggestionCards[i].Title.Text = recent[i];
                        suggestionCards[i].Query = recent[i];
                        suggestionCards[i].Icon.ResourceUrl = Theme.Icon("history");
                        suggestionCards[i].Root.Show();
                    }
                    else
                    {
                        suggestionCards[i].Root.Hide();
                    }
                }
                if (count == 0) suggEmptyLabel.Show(); else suggEmptyLabel.Hide();
                return;
            }

            suggTitle.Text = T("Search Suggestions");
            suggEmptyLabel.Hide();
            suggestDebounce?.Stop();
            suggestDebounce = new Timer(150);
            suggestDebounce.Tick += (s, e) =>
            {
                suggestDebounce = null;
                string q = query.Trim();
                if (string.IsNullOrEmpty(q)) return false;

                UiGuard.Fire("SearchScreen.Suggest", async () =>
                {
                    var list = await YouTube.SuggestMusicAsync(q);
                    if (q != query.Trim()) return;

                    int count = Math.Min(5, list.Count);
                    for (int i = 0; i < suggestionCards.Count; i++)
                    {
                        if (i < count)
                        {
                            suggestionCards[i].Title.Text = list[i];
                            suggestionCards[i].Query = list[i];
                            suggestionCards[i].Icon.ResourceUrl = Theme.Icon("search");
                            suggestionCards[i].Root.Show();
                        }
                        else
                        {
                            suggestionCards[i].Root.Hide();
                        }
                    }
                });
                return false;
            };
            suggestDebounce.Start();
        }

        private void ClearSearchResults()
        {
            if (resultsRow != null)
            {
                resultsHost.Remove(resultsRow);
                resultsRow = null;
            }
            foreach (var r in tabRows.Values)
            {
                r?.Dispose();
            }
            tabRows.Clear();
            filterTabs.Clear();
            filterSlide?.Stop();
            filterSlide = null;
            while (filterStrip.ChildCount > 0)
            {
                var ch = filterStrip.GetChildAt(0);
                filterStrip.Remove(ch);
                ch.Dispose();
            }
            filterStrip.Position = new Position(0, 0);
            filterTabsHost.Hide();
            resultsCountLabel.Hide();
            resultsHost.Hide();
        }

        private void BuildFilterTabs(List<(string Name, string Params)> chips)
        {
            filterTabs.Clear();
            filterSlide?.Stop();
            filterSlide = null;
            while (filterStrip.ChildCount > 0)
            {
                var ch = filterStrip.GetChildAt(0);
                filterStrip.Remove(ch);
                ch.Dispose();
            }

            var ordered = new List<(string Label, string Params)> { (T("All"), "") };
            if (chips != null && chips.Count > 0)
            {
                var remaining = new List<(string Name, string Params)>(chips);
                foreach (string pri in TabPriority)
                {
                    int idx = remaining.FindIndex(c => string.Equals(c.Name, pri, StringComparison.OrdinalIgnoreCase));
                    if (idx >= 0)
                    {
                        ordered.Add((remaining[idx].Name, remaining[idx].Params));
                        remaining.RemoveAt(idx);
                    }
                }
                foreach (var c in remaining)
                {
                    if (!string.IsNullOrEmpty(c.Name) && !string.IsNullOrEmpty(c.Params))
                    {
                        ordered.Add((c.Name, c.Params));
                    }
                }
            }

            int x = 0;
            for (int i = 0; i < ordered.Count; i++)
            {
                var entry = ordered[i];
                int w = Math.Max(88, entry.Label.Length * 11 + 32);
                int h = 38;
                var pill = Widgets.Rounded(Theme.Surface, w, h, 19);
                pill.Position = new Position(x, 3);
                pill.PivotPoint = Tizen.NUI.PivotPoint.Center;
                pill.PositionUsesPivotPoint = false;

                var border = Widgets.CreateFocusBorder(w, h, 19, Theme.FocusRingCyan);
                border.Hide();
                pill.Add(border);

                var lbl = Widgets.Label(entry.Label, 15, Theme.Text, w, h, ellipsis: false);
                lbl.HorizontalAlignment = HorizontalAlignment.Center;
                lbl.VerticalAlignment = VerticalAlignment.Center;
                pill.Add(lbl);

                filterStrip.Add(pill);
                filterTabs.Add(new FilterTab
                {
                    Label = entry.Label,
                    Params = entry.Params,
                    Root = pill,
                    Border = border,
                    Text = lbl,
                    X = x,
                    Width = w
                });
                x += w + 10;
            }
            filterFocusIdx = 0;
            activeTabIdx = 0;
            filterStrip.Position = new Position(0, 0);
            if (filterTabs.Count > 1) filterTabsHost.Show(); else filterTabsHost.Hide();
        }

        private void EnsureFilterTabVisible(int idx)
        {
            if (idx < 0 || idx >= filterTabs.Count) return;
            var t = filterTabs[idx];
            int hostW = 1460;
            int curX = (int)filterStrip.PositionX;
            int left = t.X + curX;
            int right = left + t.Width;
            int nextX = curX;
            if (left < 0) nextX = -t.X;
            else if (right > hostW) nextX = hostW - (t.X + t.Width);
            if (nextX != curX)
            {
                filterSlide = Widgets.Slide(filterStrip, nextX, 0, filterSlide);
            }
        }

        private void AttachResultsRow(FeedRow row)
        {
            if (resultsRow != null && resultsRow != row)
            {
                resultsHost.Remove(resultsRow);
            }
            resultsRow = row;
            if (resultsRow.GetParent() != resultsHost)
            {
                resultsHost.Add(resultsRow);
            }
            resultsHost.Show();
            miniDock?.RaiseToTop();
            UpdateResultsCounter();
        }

        private void UpdateResultsCounter()
        {
            if (resultsRow == null || !resultsHost.Visibility)
            {
                resultsCountLabel.Hide();
                return;
            }
            if (resultsRow.Count == 0)
            {
                resultsCountLabel.Text = "";
                resultsCountLabel.Hide();
                return;
            }
            string plus = resultsRow.HasMore ? "+" : "";
            string hint = resultsRow.HasMore ? T(" • Scroll right for more") : "";
            resultsCountLabel.Text = $"{resultsRow.FocusIndex + 1} / {resultsRow.Count}{plus}{hint}";
            resultsCountLabel.Show();
        }

        private void SelectSearchTab(int tabIdx)
        {
            if (tabIdx < 0 || tabIdx >= filterTabs.Count || string.IsNullOrEmpty(activeQuery)) return;
            activeTabIdx = tabIdx;
            filterFocusIdx = tabIdx;
            EnsureFilterTabVisible(tabIdx);
            var tab = filterTabs[tabIdx];
            int gen = searchGen;
            string q = activeQuery;

            if (tabRows.TryGetValue(tabIdx, out FeedRow existing))
            {
                AttachResultsRow(existing);
                zone = NavZone.Results;
                resultsRow.SetFocused(true);
                UpdateFocusVisuals();
                return;
            }

            var row = new FeedRow($"{tab.Label}: {q}", async c => await YouTube.SearchMusicAsync(q, tab.Params, c), 1800);
            row.Updated += UpdateResultsCounter;
            tabRows[tabIdx] = row;
            AttachResultsRow(row);
            zone = NavZone.Results;
            UpdateFocusVisuals();

            UiGuard.Fire("SearchScreen.SelectTab", async () =>
            {
                await row.Load();
                if (gen != searchGen || activeTabIdx != tabIdx) return;
                if (zone == NavZone.Results) row.SetFocused(true);
                UpdateResultsCounter();
                UpdateFocusVisuals();
            });
        }

        private void TriggerSearch(string q)
        {
            if (string.IsNullOrWhiteSpace(q)) return;
            q = q.Trim();
            activeQuery = q;

            // Persist recent search dynamically
            LocalStore.SaveRecentSearch(q);

            searchGen++;
            int gen = searchGen;

            ClearSearchResults();
            FeedPage firstPage = null;

            var allRow = new FeedRow(T("Search Results: {0}", q), async c =>
            {
                if (string.IsNullOrEmpty(c) && firstPage != null)
                {
                    var seeded = firstPage;
                    firstPage = null;
                    return seeded;
                }
                return await YouTube.SearchMusicAsync(q, null, c);
            }, 1800);
            allRow.Updated += UpdateResultsCounter;
            tabRows[0] = allRow;
            AttachResultsRow(allRow);

            UiGuard.Fire("SearchScreen.TriggerSearch", async () =>
            {
                firstPage = await YouTube.SearchMusicAsync(q, null, null);
                if (gen != searchGen) return;

                var chips = firstPage?.Chips;
                BuildFilterTabs(chips);
                await allRow.Load();
                if (gen != searchGen) return;

                zone = NavZone.Results;
                allRow.SetFocused(true);
                UpdateResultsCounter();
                UpdateFocusVisuals();
            });
        }

        public override bool OnKey(string key)
        {
            // Global Remote Media Keys
            if (MiniPlayerDock.IsPlayPauseKey(key))
            {
                if (zone != NavZone.MiniPlayer)
                {
                    if (miniDock != null && miniDock.Visibility)
                    {
                        zoneBeforeMini = zone;
                        zone = NavZone.MiniPlayer;
                        UpdateFocusVisuals();
                    }
                    return true;
                }
                miniDock?.HandleKey(key);
                SyncMiniPlayer();
                return true;
            }

            bool back = key == "XF86Back" || key == "Escape";

            if (back)
            {
                if (zone == NavZone.MiniPlayer)
                {
                    zone = zoneBeforeMini;
                    miniDock?.SetFocused(false);
                    UpdateFocusVisuals();
                    return true;
                }
                if (zone == NavZone.Results)
                {
                    zone = filterTabsHost.Visibility ? NavZone.FilterTabs : NavZone.Keyboard;
                    resultsRow?.SetFocused(false);
                    UpdateFocusVisuals();
                    return true;
                }
                if (zone == NavZone.FilterTabs)
                {
                    zone = NavZone.Keyboard;
                    UpdateFocusVisuals();
                    return true;
                }
                if (zone != NavZone.Keyboard)
                {
                    zone = NavZone.Keyboard;
                    UpdateFocusVisuals();
                    return true;
                }
                App.Pop();
                return true;
            }

            if (zone == NavZone.TopNav)
            {
                if (key == "Down")
                {
                    zone = NavZone.Keyboard;
                    keyR = 0;
                    keyC = 0;
                    UpdateFocusVisuals();
                    return true;
                }
                if (topNav.HandleKey(key)) return true;
                return true;
            }

            if (zone == NavZone.MiniPlayer)
            {
                if (key == "Up")
                {
                    zone = zoneBeforeMini;
                    miniDock?.SetFocused(false);
                    UpdateFocusVisuals();
                    return true;
                }
                if (miniDock.HandleKey(key)) return true;
                return true;
            }

            if (zone == NavZone.FilterTabs && filterTabs.Count > 0)
            {
                switch (key)
                {
                    case "Left":
                        if (filterFocusIdx > 0)
                        {
                            filterFocusIdx--;
                            EnsureFilterTabVisible(filterFocusIdx);
                            UpdateFocusVisuals();
                        }
                        return true;
                    case "Right":
                        if (filterFocusIdx + 1 < filterTabs.Count)
                        {
                            filterFocusIdx++;
                            EnsureFilterTabVisible(filterFocusIdx);
                            UpdateFocusVisuals();
                        }
                        return true;
                    case "Up":
                        zone = NavZone.Keyboard;
                        keyR = keyViews.Count - 1;
                        UpdateFocusVisuals();
                        return true;
                    case "Down":
                        if (resultsRow != null && resultsHost.Visibility)
                        {
                            zone = NavZone.Results;
                            resultsRow.SetFocused(true);
                            UpdateFocusVisuals();
                        }
                        return true;
                    case "Return":
                        SelectSearchTab(filterFocusIdx);
                        return true;
                }
                return true;
            }

            if (zone == NavZone.Results && resultsRow != null)
            {
                switch (key)
                {
                    case "Left":
                        bool movedLeft = resultsRow.Move(-1);
                        UpdateResultsCounter();
                        return movedLeft;
                    case "Right":
                        resultsRow.Move(1);
                        UpdateResultsCounter();
                        return true;
                    case "Up":
                        resultsRow.SetFocused(false);
                        if (filterTabsHost.Visibility && filterTabs.Count > 0)
                        {
                            filterFocusIdx = Math.Max(0, Math.Min(activeTabIdx, filterTabs.Count - 1));
                            EnsureFilterTabVisible(filterFocusIdx);
                            zone = NavZone.FilterTabs;
                        }
                        else
                        {
                            zone = NavZone.Keyboard;
                            keyR = keyViews.Count - 1;
                        }
                        UpdateFocusVisuals();
                        return true;
                    case "Down":
                        if (miniDock.Visibility)
                        {
                            zoneBeforeMini = zone;
                            zone = NavZone.MiniPlayer;
                            resultsRow.SetFocused(false);
                            UpdateFocusVisuals();
                            return true;
                        }
                        return true;
                    case "Return":
                        VideoItem item = resultsRow.FocusedItem;
                        if (item != null)
                        {
                            if (item.IsList)
                            {
                                App.Play(item);
                            }
                            else
                            {
                                var (upcoming, history) = resultsRow.GetQueue();
                                App.Play(item, upcoming, history);
                            }
                        }
                        return true;
                }
                return true;
            }

            switch (key)
            {
                case "Up":
                    if (zone == NavZone.Keyboard)
                    {
                        if (keyR > 0)
                        {
                            keyR--;
                            keyC = Math.Min(keyC, keyViews[keyR].Count - 1);
                            UpdateFocusVisuals();
                            return true;
                        }
                        zone = NavZone.TopNav;
                        UpdateFocusVisuals();
                        return true;
                    }
                    else if (zone == NavZone.Suggestions)
                    {
                        if (suggIdx > 0)
                        {
                            suggIdx--;
                            UpdateFocusVisuals();
                            return true;
                        }
                        zone = NavZone.TopNav;
                        UpdateFocusVisuals();
                        return true;
                    }
                    else if (zone == NavZone.Genres)
                    {
                        int visibleSuggs = GetVisibleSuggestionsCount();
                        if (visibleSuggs > 0)
                        {
                            zone = NavZone.Suggestions;
                            suggIdx = visibleSuggs - 1;
                        }
                        else
                        {
                            zone = NavZone.Keyboard;
                        }
                        UpdateFocusVisuals();
                        return true;
                    }
                    break;

                case "Down":
                    if (zone == NavZone.Keyboard)
                    {
                        if (keyR < keyViews.Count - 1)
                        {
                            keyR++;
                            keyC = Math.Min(keyC, keyViews[keyR].Count - 1);
                            UpdateFocusVisuals();
                            return true;
                        }
                        if (filterTabsHost.Visibility && filterTabs.Count > 0)
                        {
                            filterFocusIdx = Math.Max(0, Math.Min(activeTabIdx, filterTabs.Count - 1));
                            EnsureFilterTabVisible(filterFocusIdx);
                            zone = NavZone.FilterTabs;
                            UpdateFocusVisuals();
                            return true;
                        }
                        if (resultsRow != null && resultsHost.Visibility)
                        {
                            zone = NavZone.Results;
                            resultsRow.SetFocused(true);
                            UpdateFocusVisuals();
                            return true;
                        }
                        if (miniDock.Visibility)
                        {
                            zoneBeforeMini = zone;
                            zone = NavZone.MiniPlayer;
                            UpdateFocusVisuals();
                            return true;
                        }
                    }
                    else if (zone == NavZone.Suggestions)
                    {
                        int visibleSuggs = GetVisibleSuggestionsCount();
                        if (suggIdx < visibleSuggs - 1)
                        {
                            suggIdx++;
                            UpdateFocusVisuals();
                            return true;
                        }
                        zone = NavZone.Genres;
                        genreIdx = 0;
                        UpdateFocusVisuals();
                        return true;
                    }
                    else if (zone == NavZone.Genres)
                    {
                        if (filterTabsHost.Visibility && filterTabs.Count > 0)
                        {
                            filterFocusIdx = Math.Max(0, Math.Min(activeTabIdx, filterTabs.Count - 1));
                            EnsureFilterTabVisible(filterFocusIdx);
                            zone = NavZone.FilterTabs;
                            UpdateFocusVisuals();
                            return true;
                        }
                        if (resultsRow != null && resultsHost.Visibility)
                        {
                            zone = NavZone.Results;
                            resultsRow.SetFocused(true);
                            UpdateFocusVisuals();
                            return true;
                        }
                        if (miniDock.Visibility)
                        {
                            zoneBeforeMini = zone;
                            zone = NavZone.MiniPlayer;
                            UpdateFocusVisuals();
                            return true;
                        }
                    }
                    break;

                case "Left":
                    if (zone == NavZone.Keyboard)
                    {
                        if (keyC > 0)
                        {
                            keyC--;
                            UpdateFocusVisuals();
                            return true;
                        }
                    }
                    else if (zone == NavZone.Suggestions)
                    {
                        zone = NavZone.Keyboard;
                        keyC = keyViews[keyR].Count - 1;
                        UpdateFocusVisuals();
                        return true;
                    }
                    else if (zone == NavZone.Genres)
                    {
                        if (genreIdx > 0)
                        {
                            genreIdx--;
                            UpdateFocusVisuals();
                            return true;
                        }
                        zone = NavZone.Keyboard;
                        keyC = keyViews[keyR].Count - 1;
                        UpdateFocusVisuals();
                        return true;
                    }
                    break;

                case "Right":
                    if (zone == NavZone.Keyboard)
                    {
                        if (keyC < keyViews[keyR].Count - 1)
                        {
                            keyC++;
                            UpdateFocusVisuals();
                            return true;
                        }
                        int visibleSuggs = GetVisibleSuggestionsCount();
                        if (visibleSuggs > 0)
                        {
                            zone = NavZone.Suggestions;
                            suggIdx = Math.Min(suggIdx, visibleSuggs - 1);
                        }
                        else
                        {
                            zone = NavZone.Genres;
                            genreIdx = 0;
                        }
                        UpdateFocusVisuals();
                        return true;
                    }
                    else if (zone == NavZone.Genres)
                    {
                        if (genreIdx < genreTags.Count - 1)
                        {
                            genreIdx++;
                            UpdateFocusVisuals();
                            return true;
                        }
                    }
                    break;

                case "Return":
                    HandleReturn();
                    return true;
            }

            return false;
        }

        private int GetVisibleSuggestionsCount()
        {
            int c = 0;
            for (int i = 0; i < suggestionCards.Count; i++)
            {
                if (suggestionCards[i].Root.Visibility) c++;
            }
            return c;
        }

        private void HandleReturn()
        {
            if (zone == NavZone.Keyboard)
            {
                if (keyR < KeyboardLayout.Length)
                {
                    string ch = KeyboardLayout[keyR][keyC];
                    if (ch == "⌫")
                    {
                        if (query.Length > 0) query = query.Substring(0, query.Length - 1);
                    }
                    else
                    {
                        query += ch;
                    }
                }
                else
                {
                    string action = BottomRow[keyC];
                    if (action == "Space") query += " ";
                    else if (action == "Backspace") { if (query.Length > 0) query = query.Substring(0, query.Length - 1); }
                    else if (action == "Clear")
                    {
                        query = "";
                        activeQuery = "";
                        ClearSearchResults();
                        RefreshSuggestions();
                    }
                    else if (action == "Search")
                    {
                        TriggerSearch(query);
                        return;
                    }
                }

                queryLabel.Text = query.Length > 0 ? query : T("Search songs, artists, albums, playlists...");
                queryLabel.TextColor = query.Length > 0 ? Color.White : Theme.TextDim;
                RefreshSuggestions();
            }
            else if (zone == NavZone.Suggestions && suggIdx < suggestionCards.Count)
            {
                string target = suggestionCards[suggIdx].Query;
                if (!string.IsNullOrEmpty(target))
                {
                    query = target;
                    queryLabel.Text = query;
                    queryLabel.TextColor = Color.White;
                    TriggerSearch(query);
                }
            }
            else if (zone == NavZone.Genres && genreIdx < genreTags.Count)
            {
                string target = genreTags[genreIdx].Genre;
                query = target;
                queryLabel.Text = query;
                queryLabel.TextColor = Color.White;
                TriggerSearch(query);
            }
        }

        private void UpdateFocusVisuals()
        {
            topNav.SetFocused(zone == NavZone.TopNav);
            miniDock.SetFocused(zone == NavZone.MiniPlayer);
            resultsRow?.SetFocused(zone == NavZone.Results);

            for (int r = 0; r < keyViews.Count; r++)
            {
                for (int c = 0; c < keyViews[r].Count; c++)
                {
                    bool f = (zone == NavZone.Keyboard && r == keyR && c == keyC);
                    if (f)
                    {
                        keyBorders[r][c].Show();
                        keyViews[r][c].BackgroundColor = Theme.SurfaceFocused;
                        keyLabels[r][c].TextColor = Theme.FocusRingCyan;
                        float kScale = (r == keyViews.Count - 1) ? 1.02f : 1.04f;
                        keyViews[r][c].Scale = new Vector3(kScale, kScale, 1f);
                    }
                    else
                    {
                        keyBorders[r][c].Hide();
                        keyViews[r][c].BackgroundColor = (r == keyViews.Count - 1 && c == 3) ? Theme.AccentPink : Theme.Surface;
                        keyLabels[r][c].TextColor = Color.White;
                        keyViews[r][c].Scale = Vector3.One;
                    }
                }
            }

            for (int i = 0; i < suggestionCards.Count; i++)
            {
                bool f = (zone == NavZone.Suggestions && i == suggIdx);
                if (f)
                {
                    suggestionCards[i].Border.Show();
                    suggestionCards[i].Root.BackgroundColor = Theme.SurfaceFocused;
                    suggestionCards[i].Title.TextColor = Theme.FocusRingCyan;
                    suggestionCards[i].Root.Scale = new Vector3(1.025f, 1.025f, 1f);
                }
                else
                {
                    suggestionCards[i].Border.Hide();
                    suggestionCards[i].Root.BackgroundColor = Theme.Surface;
                    suggestionCards[i].Title.TextColor = Color.White;
                    suggestionCards[i].Root.Scale = Vector3.One;
                }
            }

            for (int i = 0; i < genreTags.Count; i++)
            {
                bool f = (zone == NavZone.Genres && i == genreIdx);
                if (f)
                {
                    genreTags[i].Border.Show();
                    genreTags[i].Root.Scale = new Vector3(1.05f, 1.05f, 1f);
                }
                else
                {
                    genreTags[i].Border.Hide();
                    genreTags[i].Root.Scale = Vector3.One;
                }
            }

            for (int i = 0; i < filterTabs.Count; i++)
            {
                bool fTab = (zone == NavZone.FilterTabs && i == filterFocusIdx);
                bool active = (i == activeTabIdx);
                var tab = filterTabs[i];
                if (fTab)
                {
                    tab.Border.Show();
                    tab.Root.BackgroundColor = Theme.SurfaceFocused;
                    tab.Text.TextColor = Theme.FocusRingCyan;
                    tab.Root.Scale = new Vector3(1.05f, 1.05f, 1f);
                }
                else
                {
                    tab.Border.Hide();
                    tab.Root.BackgroundColor = active ? Theme.Accent : Theme.Surface;
                    tab.Text.TextColor = active ? Color.White : Theme.TextDim;
                    tab.Root.Scale = Vector3.One;
                }
            }
        }

        public override void OnShow()
        {
            base.OnShow();
            topNav?.RefreshAccount();
            SyncMiniPlayer();
            RefreshSuggestions();
            UpdateFocusVisuals();
        }
    }
}
