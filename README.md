# YesMusic

**YesMusic** is a dedicated, ad-free **YouTube Music** client built for Samsung Smart TVs running **Tizen OS** (Tizen 6.0+ / .NET Tizen 8.0), designed for effortless living-room listening with your TV remote.

---

## Key Features

- **Full-Screen Kinetic Typography Lyrics Mode**: Cinema-inspired living typography viewer featuring **54 shuffled non-repeating choreographies** across 12 layouts (`PosterGrid`, `SplitOpposing`, `CenteredHeroSandwich`, `BentoVertical90`, `BentoRight90`, `DiagonalDown`, `DiagonalUp`, `ZigZagCascade`, `ArchCrown`, `ValleyBowl`, `DualCornerSpread`, `HeadlineSubdeck`), **12 curated Studio Palettes** + album-art color fusion, OLED-safe auto-hiding top bar, floating **Queue & Sync Drawer**, beat-reactive ambient auras, progressive vocal illumination, MV-aware sync (YouTube captions, LRCLIB, YouTube Music, Lyrics.ovh, SponsorBlock), and automatic Romanized English script for Hindi, Punjabi, Bengali, and other non-Latin songs.
- **Tabbed & Paginated YouTube Music Search**: Search across **All**, **Songs**, **Videos**, **Albums**, **Artists**, **Community playlists**, **Featured playlists**, **Podcasts**, **Episodes**, and **Profiles** with automatic infinite horizontal pagination (`continuation`), per-tab caching, live loaded-item counters, and persistent **Recent Searches**.
- **Music-Reactive Audio Visualizer**: Smooth polar wave visualizer driven by live audio dynamics—subtle ripples during quiet sections and wide pulses on bass drops—layered over a drifting space backdrop.
- **Personalized Home & Account-Scoped Library**: When signed in, Home dynamically loads your Google account shelves (*Recently played*, *Listen again*, *Mood & genre mixes*, *Artist mixes*, *Forgotten favorites*, *Top charts*) and Library shows only the signed-in user's own playlists, watch history, and Liked Songs (cleared automatically on Sign Out; signed-out Library keeps only device-local Recently Played history).
- **4K-Sharp TV Interface & Anchored Mini-Player**: `3x` supersampled vector SVG icons, `544px`–`1080px` upscaled artwork, enlarged legibility badges, persistent top profile avatar, and bottom-right anchored **Mini Player Dock** accessible via Play/Pause from anywhere.
- **Fast Song Startup with Instant Video Toggle**: Opens Song Mode rapidly using lightweight streams while preserving maximum-quality AAC audio, and upgrades cleanly to `maxHeight` (`720p` / `1080p` / `1440p`) when switching to Video Mode.
- **Unified Account & Settings Hub**: Single streamlined view combining Google TV QR device sign-in, account switching/sign-out, playback tuning (including *Start in Lyrics Mode*), theme styles (*Midnight Glass*, *OLED True Black*, *Studio Light*), language, and music region controls.

---

## Table of Contents

1. [End-User Guide (Apps2Samsung)](#end-user-guide-apps2samsung)
   - [Requirements](#requirements)
   - [Step 1: Prepare Your Samsung TV](#step-1-prepare-your-samsung-tv)
   - [Step 2: Install YesMusic via Apps2Samsung](#step-2-install-yesmusic-via-apps2samsung)
   - [Step 3: First Launch & Sign In](#step-3-first-launch--sign-in)
   - [Remote Control & Everyday Usage](#remote-control--everyday-usage)
   - [End-User Troubleshooting](#end-user-troubleshooting)
2. [Developer Guide](#developer-guide)
   - [Prerequisites](#prerequisites)
   - [Project Architecture](#project-architecture)
   - [Building & Packaging](#building--packaging)
   - [Installing, Debugging & Live UDP Logs](#installing-debugging--live-udp-logs)
   - [Extending YesMusic (Adding Screens, Settings & Feeds)](#extending-yesmusic-adding-screens-settings--feeds)
3. [Changelog](CHANGELOG.md)

---

# End-User Guide (Apps2Samsung)

> **Installation Note**: End-user installation is supported using **Apps2Samsung** on Windows. No Tizen Studio setup or command-line tools are required.

### Requirements
- A **Samsung Smart TV** running **Tizen OS 6.0 or newer** (2020+ models supported; built for 1920x1080 scaled cleanly to 4K UHD).
- A Windows PC on the **same Wi-Fi / LAN network** as your TV.
- **[Apps2Samsung](https://github.com/jeppevandenberg/Apps2Samsung)** (`Apps2Samsung.exe`).
- The signed YesMusic package file (`org.yesmusic.app-<version>.tpk`).

---

### Step 1: Prepare Your Samsung TV

Choose **one** of the two connection modes supported by Apps2Samsung:

#### Option A: Using TV-Store Relay (Recommended if Developer Mode IP is `127.0.0.1`)
1. Open the **Apps** section on your Samsung TV.
2. Enable Developer Mode by pressing **`1` `2` `3` `4` `5`** on your TV remote (`Developer Mode = On`).
3. Leave Host PC IP as `127.0.0.1`, confirm, and restart the TV (hold the remote **Power** button until the Samsung logo appears, or unplug for a few seconds).
4. On your TV, open **TV-Store**, go to **Settings**, and turn ON **"Connect from Apps2Samsung"** (requires TV-Store `0.3.14` or newer).

#### Option B: Direct Developer Mode IP
1. Find your Windows PC's local IPv4 address (e.g., `192.168.x.x`).
2. Open **Apps** on your Samsung TV, press **`1` `2` `3` `4` `5`** on your remote.
3. Turn **Developer Mode = On**, enter your **PC's IPv4 address** as the Host PC IP, press OK, and restart the TV.

---

### Step 2: Install YesMusic via Apps2Samsung

#### Recommended: Built-In Apps2Samsung Community Catalog (Auto-Updates + TV-Store)
YesMusic is listed directly in the official **[Apps2Samsung Community Packages Catalog](https://github.com/Apps2Samsung/tizen-community-packages)**—no custom repository URL needed:
1. Launch **`Apps2Samsung.exe`** on your Windows PC and select your Samsung TV.
2. Search for **YesMusic** in the **Install** catalog (or use **TV-Store** directly on your TV) and click **Install**.
3. Updates are pulled automatically from every new GitHub release on `sarthakpan/YesMusic`.

#### Alternate: Direct Source Repository or Manual `.tpk` Install
- **Standalone Signed Source**: In Apps2Samsung (`Settings > Installing > Your sources > Add a source`), you can also add `https://sarthakpan.github.io/yesmusic-apps/repository.json.signed` (key fingerprint `3226fce9fd59c1ddaff463b1cd69df3d9ae126e464815dd7c2db98024a86fdbe`).
- **Manual `.tpk`**: Download `org.yesmusic.app-<version>.tpk` from the [GitHub Releases](https://github.com/sarthakpan/YesMusic/releases) page, browse to it in Apps2Samsung's `.tpk` installer, and Apps2Samsung will re-sign it for your TV's DUID and install it to `/home/owner/share/tmp/sdk_tools/`. Once installation completes, open **Apps** on your Samsung TV and launch **YesMusic**.

---

### Step 3: First Launch & Sign In

1. **Signing In (Personalized Home & Library)**:
   - Navigate up to the **Profile circle** in the top-right bar and press **OK** to open the **Account & Settings** hub on the **Account** tab.
   - Select **Sign In with Google** and press **OK**.
   - Scan the QR code on your phone (or open `https://www.google.com/device`) and enter the pairing code displayed on your TV.
   - Once verified, your Google **profile picture** appears in the top navigation bar, and **Home** immediately switches to your personalized YouTube Music shelves.
2. **Guest Browsing**:
   - You can browse public discovery shelves, **Explore**, **Charts**, and **Search** immediately without signing in.

---

### Remote Control & Everyday Usage

#### Top Bar & Home Navigation
| Key / Area | Action |
|---|---|
| **Up** from top shelf | Jump into the **Top Navigation Bar** (**Home**, **Explore**, **Charts**, **Playlists**, **Library**, **Search**, **Profile**, **Settings**). |
| **Left** from Home shelf | Focus the vertical **Mood & Genre Chips** column (*All*, *Relax*, *Energize*, *Workout*, etc.). |
| **Down** from bottom shelf | Jump into the **Mini Player Dock** (visible in the bottom-right whenever a track is playing/paused in the background). |
| **OK (`Return`)** | Open/play the focused song, album, mix, playlist, or artist channel. |
| **Play / Pause** media key | Focus the **Mini Player Dock** immediately (press again to toggle Play/Pause, **Left/Right** for Prev/Next, **OK** to open full player, **Up/Back** to return). |

#### Music Player Screen & Kinetic Lyrics Mode
| Key / Control | Action |
|---|---|
| **Up / Down** | Move focus vertically between **Timeline**, **Transport Controls**, and **Secondary Action Pills**. |
| **Left / Right** (on Timeline) | Seek backward / forward by your configured Seek Step (`5s`–`60s`, default `10s`). |
| **Right** (past Transport / Pills) | Enter the **Playing Next** queue panel to pick or preview upcoming songs. |
| **Transport Row** | `Shuffle`, `Rewind`, `Play/Pause`, `Next`, `Repeat` (Off -> All -> One), `Like`. |
| **Secondary Pills Row** | **Lyrics** (full-screen Kinetic Typography mode), **Video** (switch between Audio Visualizer Mode & Video Mode), **Quality**, **Speed**, **Audio** track, **Info**, **Stats**. |
| **Quick Lyrics Entry** | Press **Up** past the timeline (in Song Mode) to jump straight into Lyrics Mode, or enable **Settings → Playback → Start in Lyrics Mode**. |
| **Lyrics Mode Controls** | Minimal top bar auto-hides for OLED burn-in safety (peeks on track changes, seek, pause, or key press); stays active across track skips; press **OK** / **Down** to open the floating **Queue & Sync Drawer** (`Player View`, `Pause`/`Play`, `Sync -/+0.25s`, **Up Next** queue), **Play/Pause** to toggle playback, and **Back** to close the drawer or exit to the player. |
| **Search Screen** | Type with the on-screen keyboard, pick a **Recent Search** / live suggestion / genre, then press **Up** from results to filter across **All**, **Songs**, **Videos**, **Albums**, **Artists**, **Community playlists**, etc., and scroll right to load additional pages automatically. |
| **Back** | Exit Lyrics Mode (when open), close Video/Queue overlays, or minimize to browsing while keeping audio playing in the bottom-right **Mini Player Dock**. |

#### Unified Account & Settings Categories
- **Account**: Google QR Sign-In / Switch Account, Sign Out (clears account-scoped cached shelves), and **Refresh Music Cache** (clears locally cached feeds so Home/Explore/Charts reload cleanly).
- **Playback**: *Autoplay Queue*, *Start in Lyrics Mode*, *Seek Step*, *Player Clock* (in the player queue header), *Skip Non-Music & Intros* (SponsorBlock), *Video Mode Resolution* (`720p` / `1080p` / `1440p`), *Captions in Video Mode*, *Hide Video Controls After*, and *Technical Stats Overlay*.
- **Appearance**: *Theme Style* (`Midnight Glass`, `OLED True Black`, `Studio Light`), *App Language*, and *Music Region & Language* (`en-IN`, `hi-IN`, `en-US`, `en-GB`, `fr-FR`, etc.).
- **About**: App version (synced to release tag), Visualizer status, *Diagnostics & Report* (generates an issue QR with device telemetry), and `GPL-3.0` license.

---

### End-User Troubleshooting

| Symptom | Fix |
|---|---|
| **Apps2Samsung fails to connect / port `26201` refused** | Make sure **TV-Store -> Settings -> Connect from Apps2Samsung** is enabled on the TV if Developer Mode Host IP is `127.0.0.1`. |
| **Apps2Samsung cannot see the TV (`26101`)** | Confirm PC and TV are on the same network, Developer Mode Host PC IP matches your PC's IPv4 address, and the TV was fully restarted after changing Developer Mode. |
| **Home still shows old/guest recommendations right after signing in** | Press **OK** on **Account -> Refresh Music Cache**, or reopen YesMusic. |
| **Visualizer looks subtle during calm songs** | This is intentional—the shader scales wave height to perceptual AAC loudness so soft acoustic/piano sections stay compact and bass drops surge outward. |

---

# Developer Guide

## Prerequisites

- **OS**: Windows 10/11 (or Linux / macOS for CLI builds).
- **.NET SDK** supporting `Tizen.NET.Sdk/1.2.1` targeting `tizen80` (`.NET 8+` / `.NET 10`).
- **Tizen Studio CLI (`6.1+`)** installed at `C:\tizen-studio` with the **Samsung Certificate Extension** (`cert-add-on`) if signing `.tpk` bundles from the CLI.
- **Python 3** (used by `scripts/GenVectors.py` for vector asset generation and quick InnerTube probing).
- *(Optional, only if modifying C++ core)*: **CMake + ARM Tizen toolchain / Docker** for rebuilding `libyescore.so` from `core/` (a prebuilt `app/YesMusic/lib/libyescore.so` is already bundled for C# builds).

---

## Project Architecture

```text
YesMusic/
├── app/YesMusic/
│   ├── YesMusic.cs                  # NUIApplication lifecycle, screen stack, global remote key routing, EnableDevLog
│   ├── NativeCore.cs                # P/Invoke bindings to libyescore.so (player, OAuth, InnerTube, SponsorBlock, QR, UDP logs)
│   ├── BugReport.cs                 # Crash/error telemetry & GitHub issue QR payload
│   ├── YesMusic.csproj              # Tizen.NET.Sdk/1.2.1 project (tizen80)
│   ├── tizen-manifest.xml           # App manifest (package="org.yesmusic.app", appid="org.yesmusic.app", internet privilege)
│   ├── I18n.cs                      # Localization dictionary & T(...) helper
│   ├── Config/
│   │   └── AppConfig.cs             # Persistent config.json settings (PlayerOptions, SponsorCategory, Language/Region, Theme)
│   ├── Data/
│   │   ├── YouTube.cs               # InnerTube APIs (WEB_REMIX public feeds + TVHTML5 FEtopics_music OAuth personalized feeds, auth.json token refresh, cached AccountInfo)
│   │   ├── LyricsService.cs         # Multi-source lyrics sync & Romanization (YouTube captions, LRCLIB, YT Music, Lyrics.ovh, SponsorBlock, bilingual DP alignment)
│   │   ├── AudioEnvelope.cs         # Streaming fMP4 sidx/moof/trun + AAC-LC global_gain/section_data spectral envelope extractor (43 fps -> 60 fps interpolation)
│   │   └── LocalStore.cs            # Feed cache (feed-*.json), resume positions (positions.json), play history (history.json), recent searches (recent_searches.json)
│   ├── Ui/
│   │   ├── KineticLyricsView.cs     # 60 FPS kinetic typography stage (54 shuffled scenes, 12 layouts, 12 studio palettes + art tint, chromatic split shadow, spring physics)
│   │   ├── WaveVisualizerView.cs    # Custom DALi GLSL quad shader (uBandsA, uBandsB, uAudio animatable uniforms, 8 frequency lobes, 5 contours)
│   │   ├── PlayerScreen.cs          # 60 FPS audio visualizer + video player, fast <=360p Song Mode start, floating Lyrics queue/sync drawer, OLED-safe auto-hiding bar
│   │   ├── HomeScreen.cs            # Home, Explore, Charts, Playlists, Library tab host + dynamic Mood chips + auth-scoped cache keys
│   │   ├── TopNav.cs                # Persistent top bar with YesMusic SVG branding, tabs, live Google avatar photo, Settings button & clock
│   │   ├── SettingsScreen.cs        # Unified Account (QR sign-in, profile card, cache reset) & Settings (Playback, Appearance, About)
│   │   ├── SearchScreen.cs          # On-screen QWERTY + digits keyboard, persistent Recent Searches, live suggestions, dynamic category filter tabs & paginated FeedRow results
│   │   ├── PlaylistScreen.cs        # Album / Playlist / Mix tracklist view with Play All / Shuffle
│   │   ├── ChannelScreen.cs         # Artist / Channel header + subscribe toggle + FeedGrid
│   │   ├── ExploreScreen.cs         # Dedicated Explore shelves view
│   │   ├── ChartsScreen.cs          # Dedicated Charts shelves view
│   │   ├── MiniPlayerDock.cs        # Persistent floating Now Playing card + transport controls
│   │   ├── ShelfList.cs / FeedRow.cs / FeedGrid.cs / Card.cs  # Virtualized lazy-built TV shelf & grid scroll containers
│   │   ├── UiGuard.cs / UiWork.cs   # Main-thread dispatch (Run, Post, Fire, Tick) & idle-budget lazy card hydration scheduler
│   │   └── Splash.cs / Widgets.cs / Theme.cs / ConfirmDialog.cs / ListPanel.cs / ReportScreen.cs / SafeErrorScreen.cs
│   ├── Util/
│   │   ├── Json.cs                  # Allocation-light JSON parser & serializer
│   │   └── Qr.cs                    # QR matrix wrapper via native encoder
│   ├── lib/libyescore.so            # Native C++ ARM media/InnerTube core
│   ├── res/                         # Vector SVG icons (`res/icons/*.svg`), vector images (`res/images/*.svg`), shaders/backdrops
│   └── shared/res/                  # Launcher icon (`yesmusic.svg`/`png`) and boot splash (`splash.svg`/`png`)
├── scripts/
│   ├── GenVectors.py                # Generates & updates crisp vector SVGs (icons, vinyl rim, waves, YesMusic brand assets)
│   ├── package.ps1                  # C++ core + C# app build helper
│   ├── SamsungCert.java             # Headless Samsung certificate generator helper
│   └── install-tv.ps1               # Direct SDB installer helper script
```

---

## Building & Packaging

### 1. Build Release TPK (C# / .NET Tizen)

From the repository root (`D:\Projects\YesMusic`):

```powershell
dotnet build "D:\Projects\YesMusic\app\YesMusic\YesMusic.csproj" -c Release
```

Output TPK location:
`app/YesMusic/bin/Release/tizen80/org.yesmusic.app-<version>.tpk`

### 2. Sign with Your Tizen Certificate Profile

```powershell
& "C:\tizen-studio\tools\ide\bin\tizen.bat" package -t tpk -s <YOUR_CERT_PROFILE> -- "D:\Projects\YesMusic\app\YesMusic\bin\Release\tizen80\org.yesmusic.app-<version>.tpk"
```

> **Important Note on `tizen.bat` & `sdb`**: Running `tizen.bat package` restarts the background `sdb` server daemon, so always run `sdb connect <TV_IP>:<PORT>` **after** `tizen.bat package` before calling `sdb install`.

---

## Installing, Debugging & Live UDP Logs

### Deploy via `sdb` (Developer Debugging)

Use port `26201` when connecting through **TV-Store Relay**, or `26101` for direct Developer Mode:

```powershell
$sdb = "C:\tizen-studio\tools\sdb.exe"
$tv  = "192.168.68.101:26201"
$tpk = (Get-ChildItem "D:\Projects\YesMusic\app\YesMusic\bin\Release\tizen80\org.yesmusic.app-*.tpk" | Select-Object -First 1).FullName

& $sdb connect $tv
& $sdb -s $tv install $tpk
& $sdb -s $tv shell 0 execute org.yesmusic.app
```

### Live UDP Log Streaming (`dev.json`)

Samsung Tizen TVs often suppress standard `dlog` output over `sdb`. `YesMusic.EnableDevLog()` initializes real-time UDP logging from both C++ (`libyescore.so`) and C# (`NativeCore.Log(...)`) whenever `app/YesMusic/res/dev.json` is bundled in a dev build:

1. Create temporary `app/YesMusic/res/dev.json` (excluded from git via `.gitignore`):
   ```json
   {
     "logHost": "<YOUR_PC_LAN_IP>",
     "logPort": 5555
   }
   ```
2. Listen on your PC before launching on TV:
   ```powershell
   python -c "import socket; s=socket.socket(socket.AF_INET,socket.SOCK_DGRAM); s.bind(('0.0.0.0',5555)); 
   while True: print(s.recvfrom(8192)[0].decode('utf-8','ignore').strip(), flush=True)"
   ```
3. **Delete `app/YesMusic/res/dev.json`** before creating a clean production Release TPK.

---

## Extending YesMusic (Adding Screens, Settings & Feeds)

Follow these conventions used across the codebase so additions match TV rendering & performance constraints cleanly:

### Adding a New Top-Level Screen or Tab
1. Create a subclass of `YesMusic.Ui.Screen` inside `app/YesMusic/Ui/` implementing `OnShow()`, `OnHide()`, `OnKey(string key)`, and `SyncMiniPlayer()`.
2. Register the tab label in `TopNav.Tabs` (`TopNav.cs`) if it belongs in the top bar, and wire navigation inside `App.NavigateTab(int index)` (`YesMusic.cs`).
3. Include a `TopNav` header and `MiniPlayerDock` footer if the screen sits in the main navigation flow, calling `topNav?.RefreshAccount()` and `SyncMiniPlayer()` in `OnShow()`.

### TV UI & Tizen NUI Rules
- **No Overflowing Focus Borders**: Always set `PivotPoint = PivotPoint.Center` and `PositionUsesPivotPoint = false` on scalable horizontal rows, tabs, keys, or cards, and leave >= `14px`–`24px` padding inside any `ClippingModeType.ClipChildren` viewport so `Widgets.CreateFocusBorder` (`width + 6, height + 6`) and `Scale` never clip or collide with neighbors.
- **Thread-Safe Actor Updates**: Never mutate NUI `View` / `TextLabel` / `ImageView` properties from `Task.Run` or background callbacks; wrap UI updates in `UiGuard.Post("Where", () => { ... })`.
- **Crisp Vector Assets & Artwork**:
  - Load icons with `Widgets.Icon(name, size, color)` (picks `.svg` first and rasterizes at `3x` `DesiredWidth`/`DesiredHeight`). Regenerate or add SVGs in `scripts/GenVectors.py`.
  - Load remote thumbnails with `YouTube.UpgradeThumb(url, videoId)` into `Widgets.Artwork(...)` (`FittingModeType.ScaleToFill` at `3x` pixel density up to `1280px`).

### Adding New Preferences
1. Add the serialized property cleanly with a default in `Config/AppConfig.cs` (`FromJson` / `ToJson`).
2. Add a `Toggle(...)` or `Choice(...)` row in `SettingsScreen.cs` inside `BuildPlayback` or `BuildAppearance` (and call `Save()` / invalidate caches when changing locale, theme, or feeds).

### Extending InnerTube & Audio Reactive Visualization
- **Authenticated vs Public InnerTube Requests** (`Data/YouTube.cs`): Public Music catalog calls use `WEB_REMIX` (`BrowseMusicAsync`), while user-personalized TV OAuth calls use `TVHTML5` + `Authorization: Bearer <token>` via `GetAccessTokenAsync()` (reading TV device tokens persisted by `libyescore.so` in `auth.json`).
- **Audio Visualizer Tuning**: Spectral normalization happens per segment/song pool inside `AudioEnvelope.ApplyNormalization` (`Data/AudioEnvelope.cs`), smoothing & beat triggers happen in `PlayerScreen.OnVisualizerTick` (`Ui/PlayerScreen.cs`), and GLSL shader contours render inside `Ui/WaveVisualizerView.cs`.

---

## Credits & Upstream Attribution

**YesMusic** is based on **[OmegaTube](https://github.com/IIyn/omegatube)** by **[IIyn](https://github.com/IIyn)** (licensed under GNU GPL-3.0), forked from native core & shell revision [`v1.4.1`](https://github.com/IIyn/omegatube/tree/d2ff2839a9de8edab197f3bc1748af64b68f886e) (`d2ff2839a9de8edab197f3bc1748af64b68f886e`).

- **Reused from OmegaTube**: C++ native core (`core/` -> `libyescore.so`, including Tizen ESPlayer pipeline, InnerTube/OAuth device sign-in, mbedTLS/QuickJS/EJS solver, SponsorBlock & Return YouTube Dislike bindings) and core C# infrastructure (`BugReport.cs`, `I18n.cs`, `Util/Json.cs`, `Util/Qr.cs`, `Ui/FeedGrid.cs`, `Ui/ReportScreen.cs`, `Data/SponsorBlock.cs`, `Data/LocalStore.cs`, and `Data/YouTube.cs` foundation).
- **YesMusic changes**: Redesigned music-focused TV UI (`HomeScreen`, `SearchScreen`, `ExploreScreen`, `ChartsScreen`, `PlaylistScreen`, `ChannelScreen`, `MiniPlayerDock`, `TopNav`, unified `SettingsScreen`), 60 FPS GPU AAC spectral wave visualizer (`WaveVisualizerView`, `AudioEnvelope`), full-screen Kinetic Typography Lyrics Mode (`KineticLyricsView`, `LyricsService` with MV-aware sync & multi-language Romanization), personalized YouTube Music shelves & mood chips, synced YouTube + YouTube Music history (`WatchSyncSession`), SVG vector icon pipeline, and YesMusic's own `remote-config.json`, update checks, and GitHub issue bug reporting (`sarthakpan/YesMusic`).
- **Lyrics APIs & Motion Inspirations**: Powered at runtime by [LRCLIB](https://lrclib.net), [Lyrics.ovh](https://lyrics.ovh), [SponsorBlock](https://sponsor.ajay.app), and Google Romanization; kinetic typography compositions and motion choreography inspired by [LyricVibe](https://github.com/ReverseEngineeringDude/LyricVibe), [kinetic-typography-skills](https://github.com/iart-ai/kinetic-typography-skills), and Saul Bass title design.

Full dependency and asset attributions are listed in [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).

---

## License

Licensed under **GPL-3.0** (see [LICENSE](LICENSE) and [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md)). YesMusic is an independent open-source project and is not affiliated with Google LLC or YouTube.
