# VRTaiko

[OpenTaiko](https://github.com/0auBSQ/OpenTaiko) for standalone Quest.

<p align="center">
  <a href="https://github.com/aiexr/VRTaiko/raw/refs/heads/main/Quest/screenshots/arcade.mp4"><img src="Quest/screenshots/arcade.webp" width="32%" alt="Arcade mode on Quest 3"></a>
  <a href="https://github.com/aiexr/VRTaiko/raw/refs/heads/main/Quest/screenshots/toward-you.mp4"><img src="Quest/screenshots/toward-you.webp" width="32%" alt="Notes coming toward the drum"></a>
  <a href="https://github.com/aiexr/VRTaiko/raw/refs/heads/main/Quest/screenshots/right-to-left.mp4"><img src="Quest/screenshots/right-to-left.webp" width="32%" alt="Notes moving right to left in 3D"></a>
</p>

## Features

- Arcade, Toward you and Right to left views
- Adjustable note speed for all songs or individual charts
- Refresh rates up to **120 Hz** on supported Quest headsets
- Difficulty filters and level sorting
- Local scores and personal bests for each difficulty
- Practice from any point at **50–150%** speed
- [Adjustable drum position, stick angle and player height](Quest/README.md#drum-setup)
- Favorites, recently played songs and a saved position in each folder
- [Song search](Quest/README.md#song-search) by title, artist or difficulty, with romaji support for Japanese songs
- Three songs with Easy and Normal charts

## Install on Quest

1. Download [VRTaiko.apk](https://github.com/aiexr/VRTaiko/releases/latest/download/VRTaiko.apk) from [GitHub Releases](https://github.com/aiexr/VRTaiko/releases/latest).
2. Enable [Developer Mode](https://developers.meta.com/vr/documentation/android-apps/enable-developer-mode/), connect your Quest over USB and allow USB debugging.
3. Install the APK with [SideQuest](https://sidequestvr.com/setup-howto) or run this from the download folder with [Android Platform Tools](https://developer.android.com/tools/releases/platform-tools).

   ```sh
   adb install -r VRTaiko.apk
   ```

4. Open **Library → Unknown Sources → VRTaiko**.

Tested on Quest 3. Quest 2, Pro and 3S are unverified.

### Update on Quest

Quit VRTaiko, [download the latest APK](https://github.com/aiexr/VRTaiko/releases/latest/download/VRTaiko.apk) and repeat step 3. **Don’t uninstall VRTaiko or clear app data.** This keeps your songs, scores, favorites and settings. If the signatures differ, use a build signed with the original key.

## Add songs

After the first launch, open `Android/data/dev.opentaiko.quest/files/` on your Quest.

- **OpenTaiko** — Copy your `Songs` folder here. Keep each `.tja` file with its audio and artwork.
- **osu!taiko** — Copy beatmaps into `Songs` or use **Import .osz** or **Import osu! folder** in **Settings**. [osu!standard conversion](Quest/README.md#osu-beatmaps) is experimental.

After a USB transfer, choose **Settings → Reload songs**.

---

[Player guide](Quest/README.md) · [Build from source](Quest/README.md#build-the-game) · [MIT license](LICENSE) · [Credits and licenses](THIRD_PARTY_NOTICES.md) · [FFmpeg source (LGPL 2.1+)](https://github.com/aiexr/VRTaiko/releases/latest/download/FFmpeg-source.zip)

**LLM disclosure** — 6.3 Astra was used to generate code for VRTaiko.
