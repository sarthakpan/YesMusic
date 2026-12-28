# Third-party notices

**YesMusic** is built on **[OmegaTube](https://github.com/IIyn/omegatube)** by **[IIyn](https://github.com/IIyn)** (GPL-3.0), starting from upstream release [`v1.4.1`](https://github.com/IIyn/omegatube/tree/d2ff2839a9de8edab197f3bc1748af64b68f886e) (`d2ff2839a9de8edab197f3bc1748af64b68f886e`). Thanks to IIyn and all upstream contributors.

| What | Where | License |
| --- | --- | --- |
| **[OmegaTube](https://github.com/IIyn/omegatube)** (C) IIyn: native C++ core (`libyescore.so`), Tizen ESPlayer integration, InnerTube/OAuth device flow, QR encoder/decoder wrapper, I18n/Settings/Report scaffolding, `Util/Json.cs`, `Util/Qr.cs`, `Ui/FeedGrid.cs`, `Ui/ReportScreen.cs`, `BugReport.cs`, and `Data/SponsorBlock.cs` | `core/`, `toolchain/`, `scripts/fetch-deps.sh`, `scripts/build-core.sh`, `app/YesMusic/` | GPL-3.0 |
| **[ytps5-sponsorblock](https://github.com/animatian112/ytps5-sponsorblock)** (C) 2026 BlackBearReloaded and contributors: TV sign-in approach (device flow), InnerTube client selection, and watch-history reporting | `core/src/yt/auth.cpp`, `core/src/yt/innertube.cpp`, `core/src/yt/watch.cpp` | GPL-3.0-or-later |
| **[SmartTube](https://github.com/yuliskov/SmartTube)** (C) 2020-present yuliskov: base icon set | `app/YesMusic/res/icons/` (see `LICENSE-SmartTube.txt`) | MIT |
| **[Material Icons](https://github.com/google/material-design-icons)** (C) Google: player, navigation, and settings SVG/PNG icons | `app/YesMusic/res/icons/` | Apache-2.0 |
| **[Mbed TLS](https://github.com/Mbed-TLS/mbedtls)** 3.6 | fetched by `scripts/fetch-deps.sh`, statically linked into `libyescore.so` | Apache-2.0 |
| **[nlohmann/json](https://github.com/nlohmann/json)** 3.12 | fetched by `scripts/fetch-deps.sh` | MIT |
| **[QR Code generator](https://github.com/nayuki/QR-Code-generator)** by Project Nayuki | fetched by `scripts/fetch-deps.sh` | MIT |
| **[QuickJS-ng](https://github.com/quickjs-ng/quickjs)** 0.17 (C) Fabrice Bellard, Charlie Gordon and contributors | fetched by `scripts/fetch-deps.sh`, statically linked into `libyescore.so` | MIT |
| **[yt-dlp EJS](https://github.com/yt-dlp/ejs)** 0.8 solver (bundling [meriyah](https://github.com/meriyah/meriyah) and [astring](https://github.com/davidbonnet/astring)) | fetched by `scripts/fetch-deps.sh`, embedded into `libyescore.so` | Unlicense, ISC, MIT |
| Mozilla CA certificate bundle, as packaged by [curl](https://curl.se/docs/caextract.html) | fetched by `scripts/fetch-deps.sh`, embedded into `libyescore.so` | MPL-2.0 |
| **[SponsorBlock](https://sponsor.ajay.app)** segment data | queried at runtime | CC BY-NC-SA 4.0 (data) |
| **[Return YouTube Dislike](https://returnyoutubedislikeapi.com)** vote estimates | queried at runtime | Open API |

YouTube and YouTube Music are trademarks of Google LLC. YesMusic is an independent open-source project and is not affiliated with Google LLC or YouTube.
