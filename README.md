# OpenTaiko VR Practice

Play a taiko drum on Meta Quest with two Touch controllers. Strike the cream head for **Don** or the cyan rim for **Ka**. The cabinet counts each separately while you play along with a metronome.

![The rooftop practice cabinet at 120 BPM with two sticks over the drum](Quest/screenshots/practice.png)

*Desktop render of the practice scene with simulated controllers. [See the stick angle controls](Quest/screenshots/pitch.png).*

## Install on Quest

[Download the source ZIP](https://github.com/aiexr/opentaiko-vr/archive/refs/heads/main.zip) and extract it. There’s no prebuilt APK yet. The app targets Quest 2, Pro, 3 and 3S. Headset testing is still pending.

1. Set up the [Android build tools](Quest/README.md#standalone-drum-practice) on your computer. Open a terminal in the extracted folder.
2. [Enable Developer Mode](https://developers.meta.com/vr/documentation/android-apps/enable-developer-mode/), connect your Quest over USB and approve debugging in the headset.
3. Build and install the practice app.

   ```sh
   ./Quest/build-apk.sh
   adb install -r Quest/build/OpenTaiko-Practice.apk
   ```

4. Open **Library → Unknown Sources → OpenTaiko VR Practice**. You can unplug the cable. Practice runs on the headset without songs or a PC.

## Play

Face forward and press **Y** to place the drum. Press **A** to start the click. Try **Don · Don · Ka · Ka**, alternating hands. Lift the stick tip at least 2.5 cm between hits.

| Control | Action |
| --- | --- |
| Left thumbstick | Up or right adds 5 BPM. Down or left subtracts 5 BPM. Range is 40–220 BPM. |
| A | Start or stop the metronome |
| B | Stop and clear both counters |
| Y | Recenter the drum |
| X | Adjust both sticks’ angle |

While adjusting, move the left thumbstick left or right to lower or raise the tips. **X** resets the preview to zero. **A** saves and **B** cancels. Hits are off until you leave the preview.

## Can I play songs?

Practice is a standalone instrument. The [experimental Android host](Quest/README.md#experimental-game-host) aims to run the full game in VR. It needs a separate build, game data and your own authorized charts and audio. The next step is to verify startup and play through a song on Quest.

For the desktop rhythm game, see [OpenTaiko](https://github.com/0auBSQ/OpenTaiko). This is an independent fork.

[MIT license](LICENSE) · [Credits and third-party licenses](THIRD_PARTY_NOTICES.md)
