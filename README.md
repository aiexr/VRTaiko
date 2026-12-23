# VRTaiko

Play [OpenTaiko](https://github.com/0auBSQ/OpenTaiko) on Meta Quest using your controllers as drumsticks.

<a href="https://github.com/aiexr/VRTaiko/raw/refs/heads/main/Quest/screenshots/arcade.mp4"><img src="Quest/screenshots/arcade.webp" width="32%" alt="Arcade mode on Quest 3"></a>
<a href="https://github.com/aiexr/VRTaiko/raw/refs/heads/main/Quest/screenshots/toward-you.mp4"><img src="Quest/screenshots/toward-you.webp" width="32%" alt="Notes coming toward the drum"></a>
<a href="https://github.com/aiexr/VRTaiko/raw/refs/heads/main/Quest/screenshots/right-to-left.mp4"><img src="Quest/screenshots/right-to-left.webp" width="32%" alt="Notes moving right to left in 3D"></a>

Turn off **Arcade mode** on the title screen to play without the cabinet. Choose **Toward you** to hit notes as they reach the drum, or **Right to left** for a horizontal track.

## Install on Quest

This unofficial port runs on standalone Quest 3. Quest 2, Pro and 3S are untested.

1. [Download the source](https://github.com/aiexr/VRTaiko/archive/refs/heads/main.zip) and [build the APK on macOS](Quest/README.md#build-the-game). There’s no public APK yet.
2. Enable [Developer Mode](https://developers.meta.com/vr/documentation/android-apps/enable-developer-mode/), connect your Quest over USB and allow USB debugging.
3. Install `Quest/build/OpenTaiko-VR.apk` with SideQuest or run `adb install -r Quest/build/OpenTaiko-VR.apk` from the project folder.
4. Open **Library → Unknown Sources → VRTaiko**.

### Update on Quest

**Keep VRTaiko installed.** Quit the game and install the new APK over the old one to keep your songs, scores, favorites and settings. If Android reports a signature mismatch, use a build signed with the original key.

## Play a song

Choose **Play** and try *Express*, *Rooftop* or *Undertow*. Scroll with either thumbstick or point and pull the trigger. Pick a difficulty on the right.

Hit the drumhead for red notes (Don) and the rim for blue notes (Ka). Either hand works. Press **X** to [adjust the drum and sticks](Quest/README.md#drum-setup) or **Y** to recenter.

Press **Menu** during a song to change how fast the notes scroll. To slow down the music, choose **Practice** from song select. Pick a starting point on the timeline and set the playback speed from 50% to 150%.

## Add songs

After the first launch, copy your OpenTaiko `Songs` folder into `Android/data/dev.opentaiko.quest/files/` on the headset over USB. Keep each `.tja` file with its audio and artwork.

For osu!taiko, choose **Import .osz** or **Import osu! folder** in **Settings**. You can also copy beatmaps into the same `Songs` folder. [osu!standard conversion](Quest/README.md#osu-beatmaps) is experimental.

After a USB transfer, choose **Settings → Reload songs**.

[MIT license](LICENSE) · [Credits and third-party licenses](THIRD_PARTY_NOTICES.md)

## LLM disclosure

6.3 Astra was used to generate code for VRTaiko.
