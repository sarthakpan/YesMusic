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

        private enum NavZone { TopNav, Keyboard, Suggestions, Genres, Results, MiniPlayer }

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

        private static readonly List<string> RecentSearches = new List<string>();
        private readonly List<SuggestionCard> suggestionCards = new List<SuggestionCard>();
        private readonly List<GenreTag> genreTags = new List<GenreTag>();

        private readonly View resultsHost;
        private FeedRow resultsRow;

        private string query = "";
        private NavZone zone = NavZone.Keyboard;
        private NavZone zoneBeforeMini = NavZone.Keyboard;
        private int keyR = 1, keyC = 0; // starts on 'Q' (or row 0 '1')
        private int suggIdx = 0;
        private int genreIdx = 0;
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

            // Right Pane: Dynamic Live Suggestions
            int rightX = 930;
            var suggTitle = Widgets.Label(T("Search Suggestions"), 20, Color.White, 460, 28, ellipsis: false);
            suggTitle.Position = new Position(rightX, 88);
            Root.Add(suggTitle);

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
                suggestionCards.Add(new SuggestionCard { Root = sCard, Border = border, Title = tLbl, Query = "" });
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
                int gW = Math.Max(92, g.Name.Length * 10 + 24);
                int gH = 36;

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

                var gLbl = Widgets.Label(g.Name, 13, Color.White, gW, gH, ellipsis: false);
                gLbl.HorizontalAlignment = HorizontalAlignment.Center;
                gLbl.VerticalAlignment = VerticalAlignment.Center;
                gCard.Add(gLbl);

                Root.Add(gCard);
                genreTags.Add(new GenreTag { Root = gCard, Border = border, Label = gLbl, Genre = g.Name });

                gX += gW + 10;
            }

            // Results Row (loaded dynamically via FeedRow, full 450px height so cards never clip)
            resultsHost = new View
            {
                Position = new Position(40, 474),
                Size = new Size(1840, 450),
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
                // Show recent searches if available
                int count = Math.Min(5, RecentSearches.Count);
                for (int i = 0; i < suggestionCards.Count; i++)
                {
                    if (i < count)
                    {
                        suggestionCards[i].Title.Text = RecentSearches[count - 1 - i];
                        suggestionCards[i].Query = RecentSearches[count - 1 - i];
                        suggestionCards[i].Root.Show();
                    }
                    else
                    {
                        suggestionCards[i].Root.Hide();
                    }
                }
                return;
            }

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

        private void TriggerSearch(string q)
        {
            if (string.IsNullOrWhiteSpace(q)) return;
            q = q.Trim();

            // Save to recent searches dynamically
            RecentSearches.Remove(q);
            RecentSearches.Add(q);

            searchGen++;
            int gen = searchGen;

            if (resultsRow != null)
            {
                resultsHost.Remove(resultsRow);
                resultsRow.Dispose();
                resultsRow = null;
            }

            resultsRow = new FeedRow(T("Search Results: {0}", q), async c => await YouTube.SearchMusicAsync(q), 1800);
            resultsHost.Add(resultsRow);
            resultsHost.Show();

            UiGuard.Fire("SearchScreen.TriggerSearch", async () =>
            {
                await resultsRow.Load();
                if (gen != searchGen) return;
                zone = NavZone.Results;
                resultsRow.SetFocused(true);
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
                    zone = NavZone.Keyboard;
                    resultsRow?.SetFocused(false);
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

            if (zone == NavZone.Results && resultsRow != null)
            {
                switch (key)
                {
                    case "Left":
                        return resultsRow.Move(-1);
                    case "Right":
                        resultsRow.Move(1);
                        return true;
                    case "Up":
                        zone = NavZone.Keyboard;
                        keyR = keyViews.Count - 1;
                        resultsRow.SetFocused(false);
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
                        resultsHost.Hide();
                        if (resultsRow != null)
                        {
                            resultsHost.Remove(resultsRow);
                            resultsRow.Dispose();
                            resultsRow = null;
                        }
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
