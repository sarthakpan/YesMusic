# Changelog

All notable releases of **YesMusic** are documented in this file.

## [1.0.7] - 2026-12-31

### Added
- **54 Kinetic Typography Effects & 12 Studio Palettes**: Expanded `KineticLyricsView` to 54 composable scenes across 12 layout topologies (`PosterGrid`, `SplitOpposing`, `CenteredHeroSandwich`, `BentoVertical90`, `BentoRight90`, `DiagonalDown`, `DiagonalUp`, `ZigZagCascade`, `ArchCrown`, `ValleyBowl`, `DualCornerSpread`, `HeadlineSubdeck`), 12 spring motion physics, 10 camera rig animations, 8 outgoing transitions, and a shuffled anti-repeat scene deck (`PickSceneIndex`).
- **Floating Queue & Controls Drawer in Lyrics Mode**: Pressing `OK` / `Down` / `Menu` inside Lyrics Mode opens a translucent action bar (`Player View`, `Pause`/`Play`, `Sync -`, `Sync +`) above the floating queue panel without leaving Lyrics Mode; `Back` closes the drawer first and exits Lyrics Mode on the second press.
- **Quick Lyrics Access & Preference**: Pressing `Up` from the Player timeline enters Lyrics Mode directly, `Lyrics` sits first in the secondary pills row, and **Settings → Playback → `Start in Lyrics Mode`** lets songs open straight into full-screen lyrics.
- **YouTube Music Search Tabs & Infinite Pagination**: Added category filter tabs (`All`, `Songs`, `Videos`, `Albums`, `Artists`, `Community playlists`, `Featured playlists`, `Podcasts`, `Episodes`, `Profiles`) backed by `SearchMusicAsync` `params` and `continuation` pagination (`FeedRow` auto-loads additional pages as you scroll right), plus per-tab caching and a live result counter (`17 / 40+`).

### Changed
- **Faster Song Mode Startup**: Song Mode starts playback using a lightweight `<=360p` video stream while preserving maximum-bitrate AAC audio (`audio itag 140`), and defers `AudioEnvelope`, track details, suggestions, and SponsorBlock requests until player initialization returns. Switching to **Video Mode** upgrades to `maxHeight` (`720p` / `1080p` / `1440p`) at the active timestamp.
- **UI Sharpness & Layout Polish**: Upgraded vector icon and artwork supersampling (`3x` rasterization in `Widgets.cs`), upscaled thumbnails (`544px`–`1080px`), enlarged compact labels across `Card`, `MiniPlayerDock`, and `SearchScreen`, and anchored `MiniPlayerDock` cleanly to the bottom-right (`y=868`).

### Fixed
- **OLED Burn-In Protection in Lyrics Mode**: Auto-hides the minimal top title and progress bar (`lyricsMinimalBar`) after inactivity and peeks only on track change, seek, play/pause, or drawer interaction.
- **Account & Library Privacy Isolation**: Removed hardcoded user playlist and channel entries from `YouTube.cs`; **Library** (`Saved Playlists`, `Liked Songs`, YouTube history) and **Your Playlists** now load strictly for the active signed-in Google account, clear feed caches cleanly on sign-out (`ClearAuthCache`), and use auth-scoped cache keys.
- **Persistent Recent Searches**: Persisted recent search queries to `LocalStore` (`recent_searches.json`), fixed most-recent-first ordering in `SearchScreen`, added an empty-state hint, and switched the section header/icons dynamically between `Recent Searches` and `Search Suggestions`.

---

## [1.0.6] - 2026-12-29
- Bundled `LICENSE` and `THIRD_PARTY_NOTICES.md` inside `.tpk` packages for Apps2Samsung Community Packages compliance (`Apps2Samsung/tizen-community-packages#524`).

## [1.0.5] - 2026-12-29
- Introduced full-screen **Kinetic Typography Lyrics Mode** (`KineticLyricsView` & `LyricsService` multi-source sync + Romanization), **Mini Player Dock** quick control via Play/Pause key, playable-track filtering in queue, and Apps2Samsung catalog documentation.

## [1.0.4] - 2026-12-29
- Upstream **OmegaTube** credit and full native C++ `core/` source inclusion, synced YouTube & YouTube Music watch history (`WatchSyncSession`), release checks pointing to `sarthakpan/YesMusic`, and prebuilt `libyescore.so` sync.
