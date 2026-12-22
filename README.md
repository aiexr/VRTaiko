# VRTaiko

Play [OpenTaiko](https://github.com/0auBSQ/OpenTaiko) on Meta Quest with a drumstick in each hand. Hit anywhere on the cream head for red notes (Don) or the blue rim for blue notes (Ka). The front half of either stick counts.

![Rooftop on Normal with the Matsuri skin](Quest/screenshots/gameplay.png)

## Install on Quest

This independent, experimental port targets Quest 2, Pro, 3 and 3S. We’ve verified startup and song discovery on Quest 3. Full gameplay testing is still pending.

There’s no public APK yet. [Download the source](https://github.com/aiexr/VRTaiko/archive/refs/heads/main.zip) and follow the [macOS build guide](Quest/README.md#build-the-game). Enable [Developer Mode](https://developers.meta.com/vr/documentation/android-apps/enable-developer-mode/), connect the headset by USB and approve debugging.

```sh
adb install -r Quest/build/OpenTaiko-VR.apk
```

Open **Library → Unknown Sources → VRTaiko**. The separate [VRTaiko Metronome](Quest/README.md#standalone-drum-practice) app is for free drumming.

## Play a song

Choose **Play** and browse with the left thumbstick. Each song plays a short preview. Move down to switch difficulties, then choose **Play** or **Practice**. Express, Rooftop and Undertow each have Easy and Normal charts.

![Song select with Rooftop on Normal](Quest/screenshots/song-select.png)

Press **A** to select, **B** to go back or pause and **Y** to recenter. You can also point at the cabinet buttons and pull a trigger. Press **X** for [drum setup](Quest/README.md#drum-setup).

## Choose a view

Leave **Arcade mode** checked for the rooftop cabinet. Uncheck it on the title screen to play with 3D notes.

| Toward you · On drum | Toward you · Ahead | Right to left |
| --- | --- | --- |
| ![Note centered on the drum](Quest/screenshots/on-drum.png) | ![Target beyond the rim](Quest/screenshots/ahead.png) | ![Horizontal track](Quest/screenshots/horizontal.png) |

In **Toward you**, choose **Hit point** to put the target on the drum or just beyond it. **Right to left** keeps the target on the left.

## Change the speed

**Note speed** changes how fast notes move. Press **Menu** on the left controller during play, adjust with the stick and save for this map or all maps. Choosing all maps replaces individual settings.

**Practice** lets you hear a section as you adjust **Start**. Set **Playback speed** from 50% to 150% and choose **Start practice**. Restart returns to that spot. Practice scores aren’t saved.

![Practicing Rooftop from 0:14 at 80% speed](Quest/screenshots/song-practice.png)

*Screenshots use offscreen game frames and simulated controller poses.*

## Add songs

In **Settings**, choose **Import .osz** or **Import osu! folder**. Quest copies the charts and audio. For [osu!(lazer)](https://osu.ppy.sh/wiki/en/Client/Release_stream/Lazer/File_storage), export beatmaps as `.osz` first.

Over USB, drop `.osz` files into `Android/data/dev.opentaiko.quest/files/Songs/` or copy folders containing `.osu` or `.tja` charts and their audio. Choose **Reload songs** or reopen the game.

[Import limits and desktop drag and drop](Quest/README.md#osu-beatmaps) · [MIT license](LICENSE) · [Credits and redistribution notes](THIRD_PARTY_NOTICES.md)
