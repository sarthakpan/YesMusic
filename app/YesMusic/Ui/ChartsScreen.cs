using System;
using YesMusic.Data;
using Tizen.NUI;
using Tizen.NUI.BaseComponents;

namespace YesMusic.Ui
{
    // Charts Screen: TV view dynamically displaying YouTube Music's
    // Charts shelves (Top 100 Music Videos, Trending, Top Artists, Charts by Genre) via ShelfList.
    public class ChartsScreen : Screen
    {
        private readonly TopNav topNav;
        private readonly MiniPlayerDock miniDock;
        private readonly ShelfList shelfList;

        private bool inTopNav = false;
        private bool inMiniDock = false;
        private bool miniReturnTopNav = false;

        public ChartsScreen(App app) : base(app)
        {
            Root.BackgroundColor = Theme.Background;

            topNav = new TopNav(2); // "Charts" active
            topNav.TabSelected += idx => { if (idx != 2) App.NavigateTab(idx); };
            topNav.ProfileClicked += () => App.OpenAccount();
            topNav.SettingsClicked += () => App.OpenSettings();
            Root.Add(topNav);

            shelfList = new ShelfList(1840, 980) { Position = new Position(40, 90) };
            shelfList.Show(c => YouTube.BrowseChartsRichAsync(), "music-charts");
            Root.Add(shelfList);

            miniDock = new MiniPlayerDock();
            miniDock.ExpandRequested += () => App.ExpandPlayer();
            miniDock.PlayPauseRequested += () => { App.MinimizedPlayer?.TogglePlayPause(); SyncMiniPlayer(); };
            miniDock.PrevRequested += () => { App.MinimizedPlayer?.SkipPrevious(); SyncMiniPlayer(); };
            miniDock.NextRequested += () => { App.MinimizedPlayer?.SkipNext(); SyncMiniPlayer(); };
            Root.Add(miniDock);

            SyncMiniPlayer();
            UpdateFocus();
        }

        public override void SyncMiniPlayer()
        {
            miniDock?.Sync();
            if (miniDock != null && !miniDock.Visibility && inMiniDock)
            {
                inMiniDock = false;
                UpdateFocus();
            }
        }

        private void UpdateFocus()
        {
            topNav.SetFocused(inTopNav);
            miniDock.SetFocused(inMiniDock);
            shelfList.SetFocused(!inTopNav && !inMiniDock);
        }

        public override bool OnKey(string key)
        {
            // Global Remote Media Keys
            if (MiniPlayerDock.IsPlayPauseKey(key))
            {
                if (!inMiniDock)
                {
                    if (miniDock != null && miniDock.Visibility)
                    {
                        miniReturnTopNav = inTopNav;
                        inTopNav = false;
                        inMiniDock = true;
                        UpdateFocus();
                    }
                    return true;
                }
                miniDock?.HandleKey(key);
                SyncMiniPlayer();
                return true;
            }

            bool back = key == "XF86Back" || key == "Escape";

            if (inTopNav)
            {
                if (back || key == "Down")
                {
                    inTopNav = false;
                    UpdateFocus();
                    return true;
                }
                if (topNav.HandleKey(key)) return true;
                return true;
            }

            if (inMiniDock)
            {
                if (key == "Up" || back)
                {
                    inMiniDock = false;
                    miniDock?.SetFocused(false);
                    inTopNav = miniReturnTopNav;
                    miniReturnTopNav = false;
                    UpdateFocus();
                    return true;
                }
                if (miniDock.HandleKey(key)) return true;
                return true;
            }

            if (back)
            {
                App.Pop();
                return true;
            }

            if (key == "Return")
            {
                VideoItem item = shelfList.FocusedItem;
                if (item != null)
                {
                    if (item.IsList)
                    {
                        App.Play(item);
                    }
                    else
                    {
                        var (upcoming, history) = shelfList.GetCurrentQueue();
                        App.Play(item, upcoming, history);
                    }
                }
                return true;
            }

            bool moved = shelfList.Move(key);
            if (!moved)
            {
                if (key == "Up")
                {
                    inTopNav = true;
                    UpdateFocus();
                    return true;
                }
                if (key == "Down" && miniDock.Visibility)
                {
                    inMiniDock = true;
                    UpdateFocus();
                    return true;
                }
            }

            return true;
        }

        public override void OnShow()
        {
            base.OnShow();
            topNav?.RefreshAccount();
            SyncMiniPlayer();
            shelfList.RefreshProgress();
            UpdateFocus();
        }
    }
}
