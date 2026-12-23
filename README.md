# VRTaiko

Play [OpenTaiko](https://github.com/0auBSQ/OpenTaiko) on Meta Quest using your controllers as drumsticks.

<a href="https://github.com/aiexr/VRTaiko/raw/refs/heads/main/Quest/screenshots/arcade.mp4"><img src="Quest/screenshots/arcade.webp" width="32%" alt="Arcade mode on Quest 3"></a>
<a href="https://github.com/aiexr/VRTaiko/raw/refs/heads/main/Quest/screenshots/toward-you.mp4"><img src="Quest/screenshots/toward-you.webp" width="32%" alt="Notes coming toward the drum"></a>
<a href="https://github.com/aiexr/VRTaiko/raw/refs/heads/main/Quest/screenshots/right-to-left.mp4"><img src="Quest/screenshots/right-to-left.webp" width="32%" alt="Notes moving right to left in 3D"></a>

## Install on Quest

[Download VRTaiko.apk](https://github.com/aiexr/VRTaiko/releases/latest/download/VRTaiko.apk) · [Release notes](https://github.com/aiexr/VRTaiko/releases/latest)

1. Enable [Developer Mode](https://developers.meta.com/vr/documentation/android-apps/enable-developer-mode/), connect your Quest over USB and allow USB debugging.
2. Install `VRTaiko.apk` with [SideQuest](https://sidequestvr.com/setup-howto) or run `adb install -r VRTaiko.apk` from your downloads folder.
3. Open **Library → Unknown Sources → VRTaiko**.

Tested on Quest 3. Quest 2, Pro and 3S are unverified.

### Update on Quest

Quit VRTaiko and [download the latest APK](https://github.com/aiexr/VRTaiko/releases/latest/download/VRTaiko.apk). Install it over the existing app with SideQuest or run `adb install -r VRTaiko.apk` from your downloads folder. This keeps your songs, scores, favorites and settings.

**Don’t uninstall or clear app data.** If Android reports a signature mismatch, stop and use an APK signed with the original key.

## Features

- Arcade, Toward you and Right to left views
- Selectable refresh rates up to 120 Hz on supported headsets
- Adjustable note speed per chart or for all songs
- Practice from any point at 50–150% playback speed
- [Adjustable drum position, stick angle and player height](Quest/README.md#drum-setup)
- Favorites, recently played songs and a saved position in each folder
- Three included songs with Easy and Normal charts

## Add songs

After the first launch, copy your OpenTaiko `Songs` folder into `Android/data/dev.opentaiko.quest/files/` on the headset over USB. Keep each `.tja` file with its audio and artwork.

For osu!taiko, choose **Import .osz** or **Import osu! folder** in **Settings**. You can also copy beatmaps into the same `Songs` folder. [osu!standard conversion](Quest/README.md#osu-beatmaps) is experimental.

After a USB transfer, choose **Settings → Reload songs**.

[Build from source](Quest/README.md#build-the-game) · [MIT license](LICENSE) · [Third-party notices](THIRD_PARTY_NOTICES.md) · [FFmpeg source (LGPL 2.1+)](https://github.com/aiexr/VRTaiko/releases/latest/download/FFmpeg-source.zip)

## LLM disclosure

6.3 Astra was used to generate code for VRTaiko.
