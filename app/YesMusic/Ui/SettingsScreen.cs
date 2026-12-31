using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using YesMusic.Config;
using YesMusic.Data;
using YesMusic.Util;
using Tizen.NUI;
using Tizen.NUI.BaseComponents;
using static YesMusic.I18n;

namespace YesMusic.Ui
{
    // Unified Account & Settings hub for YesMusic:
    // Left pane: Signed-in Google Profile card + 4 clean categories (Account, Playback, Appearance, About).
    // Right pane: Contextual options list OR inline Google TV QR sign-in card.
    public class SettingsScreen : Screen
    {
        private class Row
        {
            public string Title, Hint;
            public Func<string> Value;
            public Func<bool> Switch;
            public Action<int> Change;
            public Action Activate;
            public View View;
            public View Border;
            public TextLabel TitleLabel, HintLabel, ValueLabel;
            public View SwitchView;
            public View StepperBox, StepperBorder;
        }

        private class Category
        {
            public string Title, Icon, Description, Subtitle;
            public Action<List<Row>> Build;
            public View View;
            public View Border;
            public View ActiveBadge;
            public ImageView IconView;
            public TextLabel Label;
            public TextLabel SubtitleLabel;
        }

        private const int LeftX = 60, LeftW = 460;
        private const int ListX = 560, ListY = 172, ListW = 1300, ListH = 810;
        private const int RowH = 86, RowGap = 12;

        private static readonly int[] SeekSteps = { 5, 10, 15, 20, 30, 60 };
        private static readonly int[] VideoHeights = { 720, 1080, 1440 };
        private static readonly string[] ThemeModes = { "midnight", "oled", "light" };
        private static readonly string[] ThemeLabels = { "Midnight Glass", "OLED True Black", "Studio Light" };
        private static readonly string[] Locales =
        {
            "en-IN", "hi-IN", "en-US", "en-GB", "fr-FR", "es-ES", "de-DE", "it-IT", "ja-JP", "ko-KR", "pt-BR"
        };

        private readonly TopNav topNav;
        private readonly MiniPlayerDock miniDock;
        private bool inTopNav = false;
        private bool inMiniDock = false;
        private bool miniReturnTopNav = false;

        // Profile summary card in left pane
        private readonly ImageView profileAvatarPhoto, profileAvatarIcon;
        private readonly TextLabel profileInitials, profileNameLabel, profileHandleLabel, profileBadgeLabel, profileSubLabel;
        private readonly View profileBadge;

        // Categories & Settings rows
        private readonly List<Category> categories = new List<Category>();
        private readonly List<Row> rows = new List<Row>();
        private readonly TextLabel paneTitle, paneDescription, help;
        private readonly View list, listClip;
        private int category, index;
        private bool inRows;
        private Animation scroll;
        private string cacheStatus = "";
        private bool relabel;
        private bool signedIn;
        private AccountInfo currentAccount;

        // Inline Google Device QR sign-in panel in right pane
        private readonly View qrPanel, qrHost;
        private readonly TextLabel qrTitle, qrInstructions, qrCodeLabel, qrStatusLabel;
        private readonly Widgets.PillButton qrCancelBtn;
        private bool qrActive;
        private bool closed;
        private int qrGen;

        public SettingsScreen(App app, int startCategory = 1, int startRow = -1) : base(app)
        {
            Root.BackgroundColor = Theme.Background;

            category = Math.Max(0, Math.Min(3, startCategory));

            topNav = new TopNav(category == 0 ? 6 : 7);
            topNav.TabSelected += idx => App.NavigateTab(idx);
            topNav.ProfileClicked += () => OpenCategory(0);
            topNav.SettingsClicked += () => OpenCategory(1);
            Root.Add(topNav);

            // ---------------- Left Pane: Compact User Profile Card ----------------
            var profileCard = Widgets.Rounded(Theme.CardBg, LeftW, 196, 20);
            profileCard.Position = new Position(LeftX, 98);
            Root.Add(profileCard);

            int avSize = 84;
            var avRing = Widgets.Rounded(Theme.FocusRingCyan, avSize + 6, avSize + 6, (avSize + 6) / 2f);
            avRing.Position = new Position(22, 24);
            profileCard.Add(avRing);

            var avBg = Widgets.Rounded(new Color(0.18f, 0.25f, 0.38f, 1f), avSize, avSize, avSize / 2f);
            avBg.Position = new Position(3, 3);
            avRing.Add(avBg);

            profileAvatarIcon = Widgets.Icon("person", 38, Color.White);
            profileAvatarIcon.Position = new Position((avSize - 38) / 2, (avSize - 38) / 2);
            avBg.Add(profileAvatarIcon);

            profileInitials = Widgets.Label("", 28, Color.White, avSize, avSize, ellipsis: false);
            profileInitials.HorizontalAlignment = HorizontalAlignment.Center;
            profileInitials.VerticalAlignment = VerticalAlignment.Center;
            profileInitials.Hide();
            avBg.Add(profileInitials);

            profileAvatarPhoto = Widgets.Artwork(avSize, avSize, avSize / 2f);
            profileAvatarPhoto.Hide();
            avBg.Add(profileAvatarPhoto);

            profileNameLabel = Widgets.Label(T("Guest Listener"), 22, Theme.Text, LeftW - 144, 32, ellipsis: true);
            profileNameLabel.Position = new Position(128, 26);
            profileCard.Add(profileNameLabel);

            profileHandleLabel = Widgets.Label(T("Not signed in"), 14, Theme.FocusRingCyan, LeftW - 144, 22, ellipsis: true);
            profileHandleLabel.Position = new Position(128, 60);
            profileCard.Add(profileHandleLabel);

            profileBadge = Widgets.Rounded(new Color(0.28f, 0.32f, 0.42f, 1f), 116, 26, 13);
            profileBadge.Position = new Position(128, 90);
            profileBadgeLabel = Widgets.Label(T("Guest"), 12, Color.White, 116, 26, ellipsis: false);
            profileBadgeLabel.HorizontalAlignment = HorizontalAlignment.Center;
            profileBadgeLabel.VerticalAlignment = VerticalAlignment.Center;
            profileBadge.Add(profileBadgeLabel);
            profileCard.Add(profileBadge);

            profileSubLabel = Widgets.Label(T("Sign in for personal mixes, playlists & likes"), 13, Theme.TextDim, LeftW - 44, 36, ellipsis: false);
            profileSubLabel.MultiLine = true;
            profileSubLabel.Position = new Position(22, 136);
            profileCard.Add(profileSubLabel);

            // ---------------- Left Pane: 4 Focused Categories ----------------
            AddCategory(T("Account"), "person", T("Manage Google sign-in, library sync & feed cache"), "Google sign-in & cache", BuildAccount);
            AddCategory(T("Playback"), "play", T("Autoplay, seek step, player clock & SponsorBlock"), "Controls, clock & skips", BuildPlayback);
            AddCategory(T("Appearance"), "settings", T("Theme style, app language & music region"), "Theme, language & region", BuildAppearance);
            AddCategory(T("About"), "info_outline", T("YesMusic version, diagnostics & license"), "Version & diagnostics", BuildAbout);

            // ---------------- Right Pane: Option List + Inline QR Sign-In ----------------
            var verSub = Widgets.Label($"YesMusic • v{BugReport.AppVersion}", 13, Theme.TextDim, 400, 24, ellipsis: false);
            verSub.HorizontalAlignment = HorizontalAlignment.End;
            verSub.Position = new Position(1460, 100);
            Root.Add(verSub);

            paneTitle = Widgets.Label("", Theme.TitleSize, Theme.Text, ListW, 44);
            paneTitle.Position = new Position(ListX, 94);
            Root.Add(paneTitle);
            paneDescription = Widgets.Label("", 15, Theme.TextDim, ListW, 30);
            paneDescription.Position = new Position(ListX, 136);
            Root.Add(paneDescription);

            listClip = new View
            {
                Position = new Position(ListX - 24, ListY - 14),
                Size = new Size(ListW + 48, ListH + 28),
                ClippingMode = ClippingModeType.ClipChildren
            };
            Root.Add(listClip);
            list = new View { Position = new Position(24, 14), Size = new Size(ListW, 4000) };
            listClip.Add(list);

            // Inline QR Sign-In panel (replaces rows cleanly inside right pane while active)
            qrPanel = Widgets.Rounded(Theme.CardBg, ListW, 680, 24);
            qrPanel.Position = new Position(ListX, ListY);
            qrPanel.Hide();
            Root.Add(qrPanel);

            qrTitle = Widgets.Label(T("Sign in with Google"), 30, Theme.Text, ListW - 80, 42, ellipsis: false);
            qrTitle.Position = new Position(40, 36);
            qrPanel.Add(qrTitle);

            qrInstructions = Widgets.Label(T("Scan the QR code with your phone or open the link below and enter the code:"), 18, Theme.TextDim, ListW - 80, 56, ellipsis: false);
            qrInstructions.MultiLine = true;
            qrInstructions.Position = new Position(40, 88);
            qrPanel.Add(qrInstructions);

            qrHost = Widgets.Rounded(Color.White, 320, 320, 20);
            qrHost.Position = new Position(40, 168);
            qrPanel.Add(qrHost);

            qrCodeLabel = Widgets.Label("", 44, Theme.FocusRingCyan, 740, 120, ellipsis: false);
            qrCodeLabel.MultiLine = true;
            qrCodeLabel.Position = new Position(410, 194);
            qrPanel.Add(qrCodeLabel);

            qrStatusLabel = Widgets.Label("", 18, Theme.TextDim, 740, 220, ellipsis: false);
            qrStatusLabel.MultiLine = true;
            qrStatusLabel.Position = new Position(410, 332);
            qrPanel.Add(qrStatusLabel);

            qrCancelBtn = new Widgets.PillButton(T("Cancel"), null, 240, 60);
            qrCancelBtn.Position = new Position(40, 540);
            qrPanel.Add(qrCancelBtn);

            help = Widgets.Label("▲/▼ Navigate • [OK] Select • [Back] Return", 14, Theme.TextDim, 600, 30);
            help.Position = new Position(LeftX, 1004);
            Root.Add(help);

            miniDock = new MiniPlayerDock();
            miniDock.ExpandRequested += () => app.ExpandPlayer();
            miniDock.PlayPauseRequested += () => { app.MinimizedPlayer?.TogglePlayPause(); SyncMiniPlayer(); };
            miniDock.PrevRequested += () => { app.MinimizedPlayer?.SkipPrevious(); SyncMiniPlayer(); };
            miniDock.NextRequested += () => { app.MinimizedPlayer?.SkipNext(); SyncMiniPlayer(); };
            Root.Add(miniDock);

            SyncMiniPlayer();
            ShowCategory(category);
            if (startRow >= 0 && startRow < rows.Count)
            {
                inRows = true;
                index = startRow;
            }
            else if (category == 0 && rows.Count > 0)
            {
                inRows = true;
                index = 0;
            }
            Refresh();
            UiGuard.Fire("SettingsScreen.LoadAccount", RefreshAccountState);
        }

        private PlayerOptions P => App.Config.Player;

        public void OpenCategory(int targetCategory)
        {
            if (qrActive) CancelQr();
            targetCategory = Math.Max(0, Math.Min(categories.Count - 1, targetCategory));
            inTopNav = false;
            inMiniDock = false;
            topNav?.SetActive(targetCategory == 0 ? 6 : 7);
            ShowCategory(targetCategory);
            if (rows.Count > 0)
            {
                inRows = true;
                index = 0;
            }
            Refresh();
        }

        // ---------------------------------------------------------------- categories & profile state

        private void AddCategory(string title, string icon, string description, string sub, Action<List<Row>> build)
        {
            int i = categories.Count;
            int cardW = LeftW;
            int cardH = 78;
            var view = Widgets.Rounded(Theme.CardBg, cardW, cardH, 16);
            view.Position = new Position(LeftX, 322 + i * 90);
            view.PivotPoint = Tizen.NUI.PivotPoint.Center;
            view.PositionUsesPivotPoint = false;

            var border = Widgets.CreateFocusBorder(cardW, cardH, 16, Theme.FocusRingCyan);
            view.Add(border);

            var iconBox = Widgets.Rounded(Theme.SurfaceHigh, 44, 44, 12);
            iconBox.Position = new Position(14, 17);
            var img = Widgets.Icon(icon, 24);
            img.Position = new Position(10, 10);
            iconBox.Add(img);
            view.Add(iconBox);

            var label = Widgets.Label(title, 18, Theme.Text, 260, 26);
            label.Position = new Position(68, 14);
            view.Add(label);

            var subLabel = Widgets.Label(sub, 12, Theme.TextDim, 260, 20);
            subLabel.Position = new Position(68, 42);
            view.Add(subLabel);

            var badge = Widgets.PillBadge("ACTIVE", Theme.FocusRingCyan, new Color(0f, 0.94f, 1f, 0.15f), 8, 10);
            badge.Position = new Position(cardW - 84, 25);
            badge.Hide();
            view.Add(badge);

            Root.Add(view);
            categories.Add(new Category
            {
                Title = title, Icon = icon, Description = description, Subtitle = sub, Build = build,
                View = view, Border = border, ActiveBadge = badge,
                IconView = img, Label = label, SubtitleLabel = subLabel
            });
        }

        private void ShowCategory(int i)
        {
            category = Math.Max(0, Math.Min(categories.Count - 1, i));
            index = 0;
            topNav?.SetActive(category == 0 ? 6 : 7);
            BuildRows();
            list.PositionY = 14;
            scroll?.Stop();
            Refresh();
        }

        private void BuildRows()
        {
            foreach (View v in new List<View>(list.Children))
            {
                list.Remove(v);
                v.Dispose();
            }
            rows.Clear();
            Category c = categories[category];
            c.Build(rows);
            paneTitle.Text = c.Title;
            paneDescription.Text = c.Description;

            int y = 0;
            foreach (Row r in rows)
            {
                MakeRowView(r);
                r.View.PositionY = y;
                list.Add(r.View);
                y += RowH + RowGap;
            }
        }

        private void MakeRowView(Row r)
        {
            r.View = Widgets.Rounded(Theme.CardBg, ListW, RowH, 16);
            r.View.PivotPoint = Tizen.NUI.PivotPoint.Center;
            r.View.PositionUsesPivotPoint = false;
            r.Border = Widgets.CreateFocusBorder(ListW, RowH, 16, Theme.FocusRingCyan);
            r.View.Add(r.Border);

            int x = 28;
            bool hint = !string.IsNullOrEmpty(r.Hint);
            r.TitleLabel = Widgets.Label(r.Title, 18, Theme.Text, 760, hint ? 34 : RowH);
            r.TitleLabel.VerticalAlignment = hint ? VerticalAlignment.Bottom : VerticalAlignment.Center;
            r.TitleLabel.Position = new Position(x, hint ? 10 : 0);
            r.View.Add(r.TitleLabel);
            if (hint)
            {
                r.HintLabel = Widgets.Label(r.Hint, 13, Theme.TextDim, 760, 26);
                r.HintLabel.Position = new Position(x, 46);
                r.View.Add(r.HintLabel);
            }
            if (r.Switch != null)
            {
                r.SwitchView = Widgets.Switch(r.Switch());
                r.SwitchView.Position = new Position(ListW - 100, (RowH - 40) / 2);
                r.View.Add(r.SwitchView);
            }
            if (r.Value != null)
            {
                int boxW = 220;
                int boxH = 46;
                int boxX = ListW - boxW - 28;
                int boxY = (RowH - boxH) / 2;

                r.StepperBox = Widgets.Rounded(Theme.SurfaceHigh, boxW, boxH, 12);
                r.StepperBox.Position = new Position(boxX, boxY);
                r.StepperBox.PivotPoint = Tizen.NUI.PivotPoint.Center;
                r.StepperBox.PositionUsesPivotPoint = false;
                r.StepperBorder = Widgets.CreateFocusBorder(boxW, boxH, 12, Theme.FocusRingCyan);
                r.StepperBox.Add(r.StepperBorder);

                r.ValueLabel = Widgets.Label("", 16, Theme.TextDim, boxW, boxH, ellipsis: false);
                r.ValueLabel.HorizontalAlignment = HorizontalAlignment.Center;
                r.ValueLabel.VerticalAlignment = VerticalAlignment.Center;
                r.StepperBox.Add(r.ValueLabel);
                r.View.Add(r.StepperBox);
            }
        }

        // ---------------------------------------------------------------- category builders

        private void BuildAccount(List<Row> l)
        {
            if (signedIn)
            {
                string who = currentAccount != null && !string.IsNullOrEmpty(currentAccount.Name)
                    ? (!string.IsNullOrEmpty(currentAccount.Handle) ? $"{currentAccount.Name} ({currentAccount.Handle})" : currentAccount.Name)
                    : T("Connected Google Account");
                l.Add(new Row
                {
                    Title = T("Switch Google Account"),
                    Hint = T("Signed in as {0} — link a different account via QR", who),
                    Value = () => T("Switch"),
                    Activate = StartQrSignIn,
                });
                l.Add(new Row
                {
                    Title = T("Sign Out"),
                    Hint = T("Disconnect this Google account from YesMusic on this TV"),
                    Value = () => T("Sign Out"),
                    Activate = () =>
                    {
                        YouTube.SignOut();
                        currentAccount = null;
                        signedIn = false;
                        App.Home?.InvalidateRows();
                        topNav?.RefreshAccount();
                        ApplyAccountVisuals();
                        ShowCategory(0);
                    },
                });
            }
            else
            {
                l.Add(new Row
                {
                    Title = T("Sign In with Google"),
                    Hint = T("Scan a QR code on your phone to sync mixes, playlists & liked songs"),
                    Value = () => T("QR Sign-In"),
                    Activate = StartQrSignIn,
                });
            }

            l.Add(new Row
            {
                Title = T("Refresh Music Cache"),
                Hint = T("Clear locally cached Home, Explore & Charts shelves to fetch fresh data"),
                Value = () => string.IsNullOrEmpty(cacheStatus) ? T("Clear") : cacheStatus,
                Activate = () =>
                {
                    LocalStore.ClearFeeds();
                    App.Home?.InvalidateRows();
                    cacheStatus = T("Cleared");
                    Refresh();
                },
            });
        }

        private void BuildPlayback(List<Row> l)
        {
            l.Add(Toggle(T("Autoplay Queue"), T("Automatically play the next recommended song when a track ends"),
                         () => P.Autoplay, v => P.Autoplay = v));
            l.Add(Toggle(T("Start in Lyrics Mode"), T("Open songs directly in full-screen Kinetic Lyrics Mode"),
                         () => P.StartInLyricsMode, v => { P.StartInLyricsMode = v; if (!v) PlayerScreen.ResetPersistentLyricsMode(); }));
            l.Add(Choice(T("Seek Step (Left / Right)"), T("Seconds skipped per press on the timeline"),
                         () => $"{P.SeekStepSeconds} s", d => P.SeekStepSeconds = Cycle(SeekSteps, P.SeekStepSeconds, d)));
            l.Add(Toggle(T("Player Clock"), T("Show the current time badge in the player queue header"),
                         () => P.ShowClock, v => P.ShowClock = v));
            l.Add(Toggle(T("Skip Non-Music & Intros"), T("Automatically skip non-music segments reported by SponsorBlock"),
                         () => App.Config.SponsorBlockEnabled, v => App.Config.SponsorBlockEnabled = v));
            l.Add(Choice(T("Video Mode Resolution"), T("Maximum resolution used when switching a song to Video Mode"),
                         () => P.MaxHeight + "p", d => P.MaxHeight = Cycle(VideoHeights, P.MaxHeight, d)));
            l.Add(Choice(T("Captions in Video Mode"), T("Default subtitle language when watching a music video"),
                         () => P.CaptionLang.Length == 0 ? T("Off") : Languages.Name(P.CaptionLang),
                         d => P.CaptionLang = CycleLang(P.CaptionLang, d)));
            l.Add(Choice(T("Hide Video Controls After"), T("Delay before Video Mode controls auto-hide"),
                         () => $"{P.OsdTimeoutSeconds} s", d => P.OsdTimeoutSeconds = Math.Max(2, Math.Min(15, P.OsdTimeoutSeconds + d))));
            l.Add(Toggle(T("Technical Stats Overlay"), T("Show bitrate, buffer and underrun telemetry on the player"),
                         () => P.ShowStats, v => P.ShowStats = v));
        }

        private void BuildAppearance(List<Row> l)
        {
            l.Add(Choice(T("Theme Style"), T("Surface style across YesMusic screens and cards"),
                         () => T(ThemeLabels[CurrentThemeIndex()]),
                         d =>
                         {
                             int next = (CurrentThemeIndex() + d + ThemeModes.Length) % ThemeModes.Length;
                             string mode = ThemeModes[next];
                             App.Config.DarkMode = (mode != "light");
                             App.Config.ThemeMode = (mode == "oled") ? "oled" : "midnight";
                             Theme.IsLight = !App.Config.DarkMode;
                             Theme.IsOled = (App.Config.ThemeMode == "oled");
                             App.Config.Save();
                             App.Home?.InvalidateRows();
                             App.ReplaceScreen(this, new SettingsScreen(App, category, index));
                         }));
            l.Add(Choice(T("App Language"), T("Interface language across menus and controls"),
                         () => I18n.Names[Math.Max(0, Array.IndexOf(I18n.Codes, App.Config.UiLanguage))],
                         d =>
                         {
                             int i = Array.IndexOf(I18n.Codes, App.Config.UiLanguage);
                             i = (Math.Max(0, i) + d + I18n.Codes.Length) % I18n.Codes.Length;
                             App.Config.UiLanguage = I18n.Codes[i];
                             I18n.Lang = App.Config.UiLanguage;
                             App.Config.RelabelDefaultRows();
                             relabel = true;
                             App.Config.Save();
                             App.Home?.InvalidateRows();
                             App.ReplaceScreen(this, new SettingsScreen(App, category, index));
                         }));
            l.Add(Choice(T("Music Region & Language"), T("Country and language for Home, Explore, Charts and search"),
                         () => $"{App.Config.Language}-{App.Config.Region}",
                         d =>
                         {
                             int cur = Array.IndexOf(Locales, App.Config.Language + "-" + App.Config.Region);
                             int i = (Math.Max(0, cur) + d + Locales.Length) % Locales.Length;
                             string[] parts = Locales[i].Split('-');
                             App.Config.Language = parts[0];
                             App.Config.Region = parts[1];
                             YouTube.Language = parts[0];
                             YouTube.Region = parts[1];
                             NativeCore.SetLocale(parts[0], parts[1]);
                             LocalStore.ClearFeeds();
                             App.Home?.InvalidateRows();
                         }));
        }

        private void BuildAbout(List<Row> l)
        {
            l.Add(new Row { Title = T("YesMusic"), Hint = T("Native YouTube Music client for Samsung TV"), Value = () => "v" + BugReport.AppVersion });
            l.Add(new Row { Title = T("Audio Visualizer"), Hint = T("60 FPS AAC spectral wave shader with beat contrast"), Value = () => T("Active") });
            l.Add(new Row
            {
                Title = T("Diagnostics & Report"),
                Hint = T("Generate a QR code with TV hardware info and recent logs"),
                Value = () => T("Open"),
                Activate = () => App.Push(new ReportScreen(App, null, false)),
            });
            l.Add(new Row { Title = T("License"), Hint = T("Free open-source software (GPL-3.0), based on OmegaTube"), Value = () => "GPL-3.0" });
        }

        private int CurrentThemeIndex()
        {
            if (!App.Config.DarkMode) return 2;
            return App.Config.ThemeMode == "oled" ? 1 : 0;
        }

        // ---------------------------------------------------------------- account loading & QR

        private async Task RefreshAccountState()
        {
            signedIn = YouTube.SignedIn();
            if (!signedIn)
            {
                if (closed) return;
                currentAccount = null;
                ApplyAccountVisuals();
                if (category == 0) { BuildRows(); Refresh(); }
                return;
            }

            AccountInfo info = await YouTube.Account();
            if (closed) return;
            if (info == null || !string.IsNullOrEmpty(info.Error) || string.IsNullOrEmpty(info.Name))
            {
                signedIn = YouTube.SignedIn();
                currentAccount = signedIn ? new AccountInfo { Name = T("Google Account"), Handle = T("Connected"), Photo = "" } : null;
            }
            else
            {
                currentAccount = info;
            }

            ApplyAccountVisuals();
            topNav?.RefreshAccount();
            if (category == 0)
            {
                BuildRows();
                index = Clamp(index, rows.Count);
                Refresh();
            }
        }

        private void ApplyAccountVisuals()
        {
            if (signedIn && currentAccount != null)
            {
                profileNameLabel.Text = currentAccount.Name ?? T("Signed In");
                profileHandleLabel.Text = !string.IsNullOrEmpty(currentAccount.Handle) ? currentAccount.Handle : T("YouTube Music Account");
                if (!string.IsNullOrEmpty(currentAccount.Photo))
                {
                    profileAvatarPhoto.ResourceUrl = YouTube.UpgradeThumb(currentAccount.Photo, null, 256);
                    profileAvatarPhoto.Show();
                    profileInitials.Hide();
                    profileAvatarIcon.Hide();
                }
                else
                {
                    profileAvatarPhoto.Hide();
                    profileInitials.Text = InitialsOf(currentAccount.Name);
                    profileInitials.Show();
                    profileAvatarIcon.Hide();
                }
                profileBadge.BackgroundColor = new Color(0.15f, 0.65f, 0.35f, 1f);
                profileBadgeLabel.Text = T("Signed In");
                profileSubLabel.Text = T("Synced recommendations, playlists & liked music.");
            }
            else
            {
                profileAvatarPhoto.Hide();
                profileInitials.Hide();
                profileAvatarIcon.Show();
                profileNameLabel.Text = T("Guest Listener");
                profileHandleLabel.Text = T("Not signed in");
                profileBadge.BackgroundColor = new Color(0.28f, 0.32f, 0.42f, 1f);
                profileBadgeLabel.Text = T("Guest");
                profileSubLabel.Text = T("Sign in via QR for mixes, playlists & likes.");
            }
        }

        private static string InitialsOf(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "U";
            string[] parts = name.Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length >= 2) return (parts[0].Substring(0, 1) + parts[1].Substring(0, 1)).ToUpperInvariant();
            return parts[0].Substring(0, Math.Min(2, parts[0].Length)).ToUpperInvariant();
        }

        private void StartQrSignIn()
        {
            qrGen++;
            int gen = qrGen;
            qrActive = true;
            listClip.Hide();
            qrPanel.Show();
            qrHost.Hide();
            qrCodeLabel.Text = T("Requesting code...");
            qrStatusLabel.Text = T("Connecting to Google...");
            Refresh();

            UiGuard.Fire("SettingsScreen.QrSignIn", async () =>
            {
                object res = await YouTube.BeginSignIn();
                if (closed || !qrActive || gen != qrGen) return;

                string err = Json.Str(res, "error", null);
                string deviceCode = Json.Str(res, "deviceCode");
                if (string.IsNullOrEmpty(deviceCode)) deviceCode = Json.Str(res, "device_code");
                string userCode = Json.Str(res, "userCode");
                if (string.IsNullOrEmpty(userCode)) userCode = Json.Str(res, "user_code");
                string verificationUrl = Json.Str(res, "verificationUrl");
                if (string.IsNullOrEmpty(verificationUrl)) verificationUrl = Json.Str(res, "verification_url");
                string qrUrl = Json.Str(res, "qrUrl");
                int interval = Math.Max(3, (int)Json.Num(res, "interval", 5));

                if (!string.IsNullOrEmpty(err) || string.IsNullOrEmpty(deviceCode) || string.IsNullOrEmpty(userCode))
                {
                    qrCodeLabel.Text = T("Sign-In Unavailable");
                    qrStatusLabel.Text = !string.IsNullOrEmpty(err) ? err : T("Could not start Google TV sign-in right now.");
                    return;
                }

                string fullUrl = string.IsNullOrEmpty(verificationUrl) ? "https://www.google.com/device" : verificationUrl;
                string qrTarget = string.IsNullOrEmpty(qrUrl) ? fullUrl : qrUrl;
                List<string> qrRows = YouTube.Qr(qrTarget);
                if (qrRows == null || qrRows.Count == 0)
                {
                    qrRows = Qr.Encode(qrTarget, medium: true);
                }
                Widgets.DrawQr(qrHost, 320, qrRows);
                qrCodeLabel.Text = userCode;
                qrStatusLabel.Text = $"{fullUrl}\n\n" + T("Waiting for you to confirm on your phone...");

                while (!closed && qrActive && gen == qrGen)
                {
                    await Task.Delay(interval * 1000);
                    if (closed || !qrActive || gen != qrGen) break;

                    string status = await YouTube.PollSignIn(deviceCode);
                    if (closed || !qrActive || gen != qrGen) break;

                    if (status == "done" || status == "ok")
                    {
                        CancelQr();
                        LocalStore.ClearFeeds();
                        App.Home?.InvalidateRows();
                        await RefreshAccountState();
                        return;
                    }
                    if (status == "slow_down")
                    {
                        interval += 5;
                    }
                    else if (status != "pending")
                    {
                        qrStatusLabel.Text = T("Sign-in expired or cancelled ({0}). Press Cancel and try again.", status);
                        return;
                    }
                }
            });
        }

        private void CancelQr()
        {
            qrGen++;
            qrActive = false;
            qrPanel.Hide();
            listClip.Show();
            Refresh();
        }

        // ---------------------------------------------------------------- helpers & display

        private static Row Toggle(string title, string hint, Func<bool> get, Action<bool> set)
        {
            return new Row { Title = title, Hint = hint, Switch = get, Change = d => set(!get()), Activate = () => set(!get()) };
        }

        private static Row Choice(string title, string hint, Func<string> value, Action<int> change)
        {
            return new Row { Title = title, Hint = hint, Value = value, Change = change };
        }

        private void Refresh()
        {
            topNav?.SetFocused(inTopNav);
            miniDock?.SetFocused(inMiniDock);
            qrCancelBtn?.SetFocused(qrActive && !inTopNav && !inMiniDock);

            for (int i = 0; i < categories.Count; i++)
            {
                Category c = categories[i];
                bool selected = (i == category);
                bool focused = selected && !inRows && !qrActive && !inTopNav && !inMiniDock;

                if (focused)
                {
                    c.Border.Show();
                    c.View.BackgroundColor = Theme.SurfaceFocused;
                    c.Label.TextColor = Theme.FocusRingCyan;
                    c.View.Scale = new Vector3(1.025f, 1.025f, 1f);
                }
                else if (selected)
                {
                    c.Border.Hide();
                    c.View.BackgroundColor = Theme.SurfaceHigh;
                    c.Label.TextColor = Theme.Text;
                    c.View.Scale = Vector3.One;
                }
                else
                {
                    c.Border.Hide();
                    c.View.BackgroundColor = Theme.CardBg;
                    c.Label.TextColor = Theme.TextDim;
                    c.View.Scale = Vector3.One;
                }

                if (selected) c.ActiveBadge.Show(); else c.ActiveBadge.Hide();
            }

            for (int i = 0; i < rows.Count; i++)
            {
                Row r = rows[i];
                bool f = inRows && !qrActive && i == index && !inTopNav && !inMiniDock;

                if (f)
                {
                    r.Border.Show();
                    r.View.BackgroundColor = Theme.SurfaceFocused;
                    r.View.Scale = new Vector3(1.012f, 1.012f, 1f);
                    r.TitleLabel.TextColor = Theme.FocusRingCyan;
                }
                else
                {
                    r.Border.Hide();
                    r.View.BackgroundColor = Theme.CardBg;
                    r.View.Scale = Vector3.One;
                    r.TitleLabel.TextColor = Theme.Text;
                }

                if (r.SwitchView != null)
                {
                    Widgets.SetSwitch(r.SwitchView, r.Switch());
                }
                if (r.ValueLabel != null)
                {
                    string v = r.Value();
                    r.ValueLabel.Text = f && r.Change != null && v.Length > 0 ? "<  " + v + "  >" : v;
                    r.ValueLabel.TextColor = f ? Theme.FocusRingCyan : Theme.Text;
                    if (r.StepperBorder != null)
                    {
                        if (f) r.StepperBorder.Show(); else r.StepperBorder.Hide();
                    }
                }
            }

            if (inRows && !qrActive && index < rows.Count)
            {
                float y = rows[index].View.PositionY;
                float target = Math.Min(14, ListH / 2f - y - RowH / 2f);
                scroll = Widgets.Slide(list, 24, target, scroll);
            }
            else if (!inRows)
            {
                scroll = Widgets.Slide(list, 24, 14, scroll);
            }
        }

        // ---------------------------------------------------------------- keys & lifecycle

        public override bool OnKey(string key)
        {
            if (MiniPlayerDock.IsPlayPauseKey(key))
            {
                if (!inMiniDock)
                {
                    if (miniDock != null && miniDock.Visibility)
                    {
                        miniReturnTopNav = inTopNav;
                        inTopNav = false;
                        inMiniDock = true;
                        Refresh();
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
                if (topNav.HandleKey(key)) return true;
                if (key == "Down" || back)
                {
                    inTopNav = false;
                    Refresh();
                    return true;
                }
                return false;
            }

            if (qrActive)
            {
                if (inMiniDock)
                {
                    if (key == "Up" || back)
                    {
                        inMiniDock = false;
                        miniDock?.SetFocused(false);
                        inTopNav = miniReturnTopNav;
                        miniReturnTopNav = false;
                        Refresh();
                        return true;
                    }
                    if (miniDock.HandleKey(key)) return true;
                    return true;
                }
                if (key == "Up")
                {
                    inTopNav = true;
                    Refresh();
                }
                else if (key == "Down" && miniDock.Visibility)
                {
                    inMiniDock = true;
                    Refresh();
                }
                else if (key == "Return" || back)
                {
                    CancelQr();
                }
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
                    Refresh();
                    return true;
                }
                if (miniDock.HandleKey(key)) return true;
                return false;
            }

            if (!inRows)
            {
                switch (key)
                {
                    case "Up":
                        if (category > 0) ShowCategory(category - 1);
                        else inTopNav = true;
                        break;
                    case "Down":
                        if (category < categories.Count - 1) ShowCategory(category + 1);
                        else if (miniDock.Visibility) inMiniDock = true;
                        break;
                    case "Right":
                    case "Return":
                        if (rows.Count > 0)
                        {
                            inRows = true;
                            index = 0;
                        }
                        break;
                    default:
                        if (back || key == "Left")
                        {
                            if (relabel) App.Home?.InvalidateRows();
                            App.Pop();
                            return true;
                        }
                        break;
                }
                Refresh();
                return true;
            }

            Row row = rows[index];
            switch (key)
            {
                case "Up":
                    if (index > 0) index--;
                    else inTopNav = true;
                    break;
                case "Down":
                    if (index < rows.Count - 1) index++;
                    else if (miniDock.Visibility) inMiniDock = true;
                    break;
                case "Left":
                    if (row.Change != null && row.Value != null)
                    {
                        row.Change(-1);
                        Save();
                    }
                    else
                    {
                        inRows = false;
                    }
                    break;
                case "Right":
                    if (row.Change != null && row.Value != null)
                    {
                        row.Change(1);
                        Save();
                    }
                    break;
                case "Return":
                    if (row.Change != null)
                    {
                        row.Change(1);
                        Save();
                    }
                    else if (row.Activate != null)
                    {
                        row.Activate();
                        Save();
                    }
                    break;
                default:
                    if (back) inRows = false;
                    break;
            }
            Refresh();
            return true;
        }

        private static int Cycle(int[] values, int current, int d)
        {
            int i = Array.IndexOf(values, current);
            i = i < 0 ? 0 : (i + d + values.Length) % values.Length;
            return values[i];
        }

        private static int Clamp(int i, int count) => Math.Max(0, Math.Min(count - 1, i));

        private static string CycleLang(string current, int d)
        {
            int n = Languages.Codes.Length + 1;
            int i = current.Length == 0 ? 0 : Array.IndexOf(Languages.Codes, Languages.Base(current)) + 1;
            i = (i + d + n) % n;
            return i == 0 ? "" : Languages.Codes[i - 1];
        }

        public override void OnShow()
        {
            closed = false;
            topNav?.RefreshAccount();
            SyncMiniPlayer();
            UiGuard.Fire("SettingsScreen.OnShowAccount", RefreshAccountState);
        }

        public override void OnHide()
        {
            closed = true;
            qrGen++;
            qrActive = false;
            base.OnHide();
        }

        public override void SyncMiniPlayer()
        {
            miniDock?.Sync();
            if (miniDock != null && !miniDock.Visibility && inMiniDock)
            {
                inMiniDock = false;
                Refresh();
            }
        }

        private void Save()
        {
            App.Config.Save();
            App.Home?.InvalidateRows();
        }
    }
}
