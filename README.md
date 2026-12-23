# VRTaiko

Play [OpenTaiko](https://github.com/0auBSQ/OpenTaiko) on Meta Quest with a drumstick in each hand. Hit anywhere on the cream head for red notes (Don) or the blue rim for blue notes (Ka). The front half of either stick counts.

[![Arcade gameplay on Quest 3 showing a 105-hit combo in twinkle night](Quest/screenshots/quest-preview.webp)][gameplay]

[Watch all three views on Quest 3][gameplay] · 33 seconds · Silent MP4

[gameplay]: https://github.com/aiexr/VRTaiko/raw/refs/heads/main/Quest/screenshots/quest-gameplay.mp4

## Install on Quest

VRTaiko is an independent, experimental port. All three views have been tested on Quest 3. Quest 2, Pro and 3S are unverified.

There’s no public APK yet. [Download the source](https://github.com/aiexr/VRTaiko/archive/refs/heads/main.zip) and follow the [macOS build guide](Quest/README.md#build-the-game). Enable [Developer Mode](https://developers.meta.com/vr/documentation/android-apps/enable-developer-mode/), connect the headset by USB and approve debugging.

```sh
adb install -r Quest/build/OpenTaiko-VR.apk
```

Open **Library → Unknown Sources → VRTaiko**. The separate [VRTaiko Metronome](Quest/README.md#standalone-drum-practice) app is for free drumming.

## Update on Quest

Save drum adjustments with **A**, quit VRTaiko and connect your Quest by USB. Install the new APK over the existing app with SideQuest or run this command from the APK’s folder. Substitute your APK’s filename if it differs.

```sh
adb install -r OpenTaiko-VR.apk
```

An in-place update keeps your songs, scores, favorites and settings. **Don’t uninstall or clear app data.**

If Android reports a signature mismatch, use an APK signed with the same key as your installed version. Local debug builds and release builds normally use different keys.

## Play a song

Choose **Play**. Scroll up or down with either thumbstick, or point at a song and pull the trigger. Hold the stick to scroll faster. Each folder remembers your last selection.

Pick a difficulty on the right, then choose **Play** or **Practice**. With the left thumbstick, move right to the difficulties and up or down to change levels. Press **A** to select.

Tap the heart to save a song to **Favorites**. **Recent** shows the last songs you played. **Library** takes you back to your folder.

![Song select with Rooftop on Normal](Quest/screenshots/song-select.png)

Press **B** to go back or pause, **Y** to recenter and **X** to [adjust drum position, player height and stick angle](Quest/README.md#drum-setup).

Choose **Settings → Refresh rate** to set the headset display rate. **Auto** lets the headset decide.

## Choose a view

Leave **Arcade mode** checked for the rooftop cabinet. Uncheck it on the title screen to play with 3D notes.

| Toward you · On drum | Toward you · Ahead | Right to left |
| --- | --- | --- |
| ![Note centered on the drum](Quest/screenshots/on-drum.png) | ![Target beyond the rim](Quest/screenshots/ahead.png) | ![Horizontal track](Quest/screenshots/horizontal.png) |

In **Toward you**, choose **Hit point** to put the target on the drum or just beyond it. **Right to left** keeps the target on the left.

## Change the speed

**Note speed** changes how fast notes move. Press **Menu** on the left controller during play, adjust with the stick and save for this map or all maps. Choosing all maps replaces individual settings.

In **Practice**, point at the timeline and pull the trigger to hear that section. Set **Playback speed** from 50% to 150% and choose **Start practice**. Restart returns to that spot. Practice scores aren’t saved.

![Practicing Rooftop from 0:14 at 80% speed](Quest/screenshots/song-practice.png)

*Screenshots use offscreen game frames and simulated controller poses.*

## Add songs

**OpenTaiko** — Copy your entire `Songs` folder over USB into `Android/data/dev.opentaiko.quest/files/Songs/` on the headset. A nested `Songs/Songs/` is fine. Keep each `.tja` chart with its audio, cover and `uniqueID.json`.

Song Select reads Japanese titles in UTF-8 and Shift-JIS. It shows folders marked with `box.def` and lists other songs directly. Press **A** to open a folder and **B** to go back.

**osu!** — In **Settings**, choose **Import .osz** or **Import osu! folder**. You can also copy `.osz` files or folders containing `.osu` charts and audio into the headset’s `Songs/` folder. For [osu!(lazer)](https://osu.ppy.sh/wiki/en/Client/Release_stream/Lazer/File_storage), export beatmaps as `.osz` first.

After a USB transfer, reopen the game or choose **Settings → Reload songs**.

[Import limits and desktop drag and drop](Quest/README.md#osu-beatmaps) · [MIT license](LICENSE) · [Credits and redistribution notes](THIRD_PARTY_NOTICES.md)
