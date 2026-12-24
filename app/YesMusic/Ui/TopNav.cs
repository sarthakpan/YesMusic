using System;
using System.Collections.Generic;
using YesMusic.Data;
using Tizen.NUI;
using Tizen.NUI.BaseComponents;

namespace YesMusic.Ui
{
    public class TopNav : View
    {
        public static readonly string[] Tabs = { "Home", "Explore", "Charts", "Playlists", "Library", "Search" };

        private readonly List<View> tabPills = new List<View>();
        private readonly List<TextLabel> tabLabels = new List<TextLabel>();
        private readonly List<View> tabBorders = new List<View>();
        private readonly View profileBtn, settingsBtn;
        private readonly View profileBorder, settingsBorder;
        private readonly ImageView gearIcon, avatarIcon, avatarPhoto;
        private readonly TextLabel avatarInitials;
        private readonly TextLabel setLabel;
        private readonly TextLabel clockLabel;
        private readonly Timer clockTimer;

        private int activeIndex = 0;
        private int focusIndex = 0; // 0..5: Tabs, 6: Profile, 7: Settings
        private bool isFocused = false;
        private bool accountLoading = false;
        private bool navDisposed = false;

        public event Action<int> TabSelected;
        public event Action ProfileClicked;
        public event Action SettingsClicked;

        public int ActiveIndex => activeIndex;
        public bool IsNavFocused => isFocused;

        public TopNav(int defaultActiveIndex = 0)
        {
            activeIndex = defaultActiveIndex;
            focusIndex = defaultActiveIndex >= 0 ? defaultActiveIndex : 0;

            Size = new Size(1920, 78);
            BackgroundColor = Theme.Background;

            // Brand Logo (Consistent official YesMusic vector icon + wordmark)
            var logoImg = new ImageView
            {
                ResourceUrl = Theme.Image("yesmusic.svg"),
                Size = new Size(40, 40),
                DesiredWidth = 96,
                DesiredHeight = 96,
                Position = new Position(40, 19),
            };
            Add(logoImg);

            var brandText = Widgets.Label("YesMusic", 22, Theme.Text, 128, 36, ellipsis: false);
            brandText.Position = new Position(88, 21);
            brandText.VerticalAlignment = VerticalAlignment.Center;
            Add(brandText);

            // Horizontal Navigation Tabs
            int tabX = 240;
            for (int i = 0; i < Tabs.Length; i++)
            {
                string tabName = Tabs[i];
                int tabW = Math.Max(100, tabName.Length * 14 + 36);
                int tabH = 38;

                var pill = Widgets.Rounded(Theme.Surface, tabW, tabH, 19);
                pill.Position = new Position(tabX, 20);
                pill.PivotPoint = Tizen.NUI.PivotPoint.Center;
                pill.PositionUsesPivotPoint = false;

                var border = Widgets.CreateFocusBorder(tabW, tabH, 19, Theme.FocusRingCyan);
                pill.Add(border);
                tabBorders.Add(border);

                var label = Widgets.Label(tabName, Theme.SmallSize + 1, Theme.TextDim, tabW, tabH, ellipsis: false);
                label.HorizontalAlignment = HorizontalAlignment.Center;
                label.VerticalAlignment = VerticalAlignment.Center;
                pill.Add(label);

                tabPills.Add(pill);
                tabLabels.Add(label);
                Add(pill);

                tabX += tabW + 12;
            }

            // Right Items: Clock, User Avatar, Settings Button
            clockLabel = Widgets.Label(DateTime.Now.ToString("HH:mm"), Theme.SmallSize + 1, Theme.TextDim, 90, 38, ellipsis: false);
            clockLabel.HorizontalAlignment = HorizontalAlignment.End;
            clockLabel.VerticalAlignment = VerticalAlignment.Center;
            clockLabel.Position = new Position(1540, 20);
            Add(clockLabel);

            clockTimer = new Timer(10000);
            clockTimer.Tick += (s, e) =>
            {
                clockLabel.Text = DateTime.Now.ToString("HH:mm");
                return true;
            };
            clockTimer.Start();

            // Profile Avatar Circle (displays logged-in Google user photo, initials, or guest icon)
            profileBtn = Widgets.Rounded(new Color(0.20f, 0.28f, 0.42f, 1f), 40, 40, 20);
            profileBtn.Position = new Position(1648, 19);
            profileBtn.PivotPoint = Tizen.NUI.PivotPoint.Center;
            profileBtn.PositionUsesPivotPoint = false;
            profileBorder = Widgets.CreateFocusBorder(40, 40, 20, Theme.FocusRingCyan);
            profileBtn.Add(profileBorder);

            avatarIcon = Widgets.Icon("person", 22, Color.White);
            avatarIcon.Position = new Position(9, 9);
            profileBtn.Add(avatarIcon);

            avatarInitials = Widgets.Label("", 15, Color.White, 40, 40, ellipsis: false);
            avatarInitials.HorizontalAlignment = HorizontalAlignment.Center;
            avatarInitials.VerticalAlignment = VerticalAlignment.Center;
            avatarInitials.Hide();
            profileBtn.Add(avatarInitials);

            avatarPhoto = Widgets.Artwork(40, 40, 20);
            avatarPhoto.Hide();
            profileBtn.Add(avatarPhoto);
            Add(profileBtn);

            YouTube.OnAccountChanged += HandleAccountChanged;
            RefreshAccount();

            // Settings Pill
            settingsBtn = Widgets.Rounded(Theme.Surface, 130, 38, 19);
            settingsBtn.Position = new Position(1705, 20);
            settingsBtn.PivotPoint = Tizen.NUI.PivotPoint.Center;
            settingsBtn.PositionUsesPivotPoint = false;
            settingsBorder = Widgets.CreateFocusBorder(130, 38, 19, Theme.FocusRingCyan);
            settingsBtn.Add(settingsBorder);

            gearIcon = Widgets.Icon("settings", 20, Theme.TextDim);
            gearIcon.Position = new Position(14, 9);
            settingsBtn.Add(gearIcon);

            setLabel = Widgets.Label("Settings", Theme.SmallSize, Theme.TextDim, 80, 38, ellipsis: false);
            setLabel.Position = new Position(38, 0);
            setLabel.VerticalAlignment = VerticalAlignment.Center;
            settingsBtn.Add(setLabel);
            Add(settingsBtn);

            UpdateVisuals();
        }

        private void HandleAccountChanged()
        {
            if (navDisposed) return;
            UiGuard.Post("TopNav.AccountChanged", RefreshAccount);
        }

        public void RefreshAccount()
        {
            if (navDisposed) return;
            if (!YouTube.SignedIn())
            {
                UiGuard.Post("TopNav.SignedOut", () =>
                {
                    if (navDisposed) return;
                    avatarPhoto.Hide();
                    avatarInitials.Hide();
                    avatarIcon.Show();
                });
                return;
            }
            AccountInfo cached = YouTube.GetCachedAccount();
            if (cached != null)
            {
                UiGuard.Post("TopNav.ApplyCached", () => ApplyAccount(cached));
                return;
            }
            if (accountLoading) return;
            accountLoading = true;
            UiGuard.Fire("TopNav.LoadAccount", async () =>
            {
                AccountInfo info = await YouTube.Account();
                accountLoading = false;
                if (!navDisposed) UiGuard.Post("TopNav.ApplyLoaded", () => ApplyAccount(info));
            });
        }

        private void ApplyAccount(AccountInfo info)
        {
            if (navDisposed) return;
            if (!YouTube.SignedIn() || info == null || !string.IsNullOrEmpty(info.Error))
            {
                avatarPhoto.Hide();
                avatarInitials.Hide();
                avatarIcon.Show();
                return;
            }
            if (!string.IsNullOrEmpty(info.Photo))
            {
                avatarPhoto.ResourceUrl = YouTube.UpgradeThumb(info.Photo, null, 256);
                avatarPhoto.Show();
                avatarInitials.Hide();
                avatarIcon.Hide();
            }
            else if (!string.IsNullOrEmpty(info.Name))
            {
                string[] parts = info.Name.Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                string init = parts.Length >= 2
                    ? (parts[0].Substring(0, 1) + parts[1].Substring(0, 1)).ToUpperInvariant()
                    : parts[0].Substring(0, Math.Min(2, parts[0].Length)).ToUpperInvariant();
                avatarInitials.Text = init;
                avatarInitials.Show();
                avatarPhoto.Hide();
                avatarIcon.Hide();
            }
            else
            {
                avatarPhoto.Hide();
                avatarInitials.Hide();
                avatarIcon.Show();
            }
        }

        protected override void Dispose(DisposeTypes type)
        {
            navDisposed = true;
            YouTube.OnAccountChanged -= HandleAccountChanged;
            try { clockTimer?.Stop(); clockTimer?.Dispose(); } catch { }
            base.Dispose(type);
        }

        public void SetActive(int index)
        {
            activeIndex = Math.Max(-1, Math.Min(7, index));
            if (!isFocused && activeIndex >= 0) focusIndex = activeIndex;
            UpdateVisuals();
        }

        public void SetFocused(bool focused)
        {
            isFocused = focused;
            if (focused && focusIndex < 0) focusIndex = activeIndex;
            UpdateVisuals();
        }

        public bool HandleKey(string key)
        {
            if (!isFocused) return false;

            switch (key)
            {
                case "Left":
                    if (focusIndex > 0)
                    {
                        focusIndex--;
                        UpdateVisuals();
                        return true;
                    }
                    return false;

                case "Right":
                    if (focusIndex < 7)
                    {
                        focusIndex++;
                        UpdateVisuals();
                        return true;
                    }
                    return false;

                case "Return":
                    if (focusIndex < Tabs.Length)
                    {
                        activeIndex = focusIndex;
                        UpdateVisuals();
                        TabSelected?.Invoke(activeIndex);
                    }
                    else if (focusIndex == 6)
                    {
                        ProfileClicked?.Invoke();
                    }
                    else if (focusIndex == 7)
                    {
                        SettingsClicked?.Invoke();
                    }
                    return true;

                case "Down":
                    SetFocused(false);
                    return false; // passes through so content takes focus below
            }

            return false;
        }

        private void UpdateVisuals()
        {
            for (int i = 0; i < Tabs.Length; i++)
            {
                bool active = (i == activeIndex);
                bool focused = isFocused && (i == focusIndex);

                if (focused)
                {
                    tabBorders[i].Show();
                    tabPills[i].BackgroundColor = Theme.SurfaceFocused;
                    tabLabels[i].TextColor = Theme.FocusRingCyan;
                    tabPills[i].Scale = new Vector3(1.04f, 1.04f, 1f);
                }
                else if (active)
                {
                    tabBorders[i].Hide();
                    tabPills[i].BackgroundColor = new Color(0.16f, 0.22f, 0.35f, 0.95f);
                    tabLabels[i].TextColor = Color.White;
                    tabPills[i].Scale = Vector3.One;
                }
                else
                {
                    tabBorders[i].Hide();
                    tabPills[i].BackgroundColor = Theme.Surface;
                    tabLabels[i].TextColor = Theme.TextDim;
                    tabPills[i].Scale = Vector3.One;
                }
            }

            bool profileFocus = isFocused && focusIndex == 6;
            bool profileActive = activeIndex == 6;
            if (profileFocus)
            {
                profileBorder.Show();
                profileBtn.Scale = new Vector3(1.05f, 1.05f, 1f);
            }
            else
            {
                profileBorder.Hide();
                profileBtn.BackgroundColor = profileActive ? new Color(0.24f, 0.36f, 0.56f, 1f) : new Color(0.20f, 0.28f, 0.42f, 1f);
                profileBtn.Scale = Vector3.One;
            }

            bool settingsFocus = isFocused && focusIndex == 7;
            bool settingsActive = activeIndex == 7;
            if (settingsFocus)
            {
                settingsBorder.Show();
                settingsBtn.BackgroundColor = Theme.SurfaceFocused;
                settingsBtn.Scale = new Vector3(1.04f, 1.04f, 1f);
                gearIcon.Color = Theme.FocusRingCyan;
                setLabel.TextColor = Theme.FocusRingCyan;
            }
            else
            {
                settingsBorder.Hide();
                settingsBtn.BackgroundColor = settingsActive ? new Color(0.16f, 0.22f, 0.35f, 0.95f) : Theme.Surface;
                settingsBtn.Scale = Vector3.One;
                gearIcon.Color = settingsActive ? Color.White : Theme.TextDim;
                setLabel.TextColor = settingsActive ? Color.White : Theme.TextDim;
            }
        }
    }
}
