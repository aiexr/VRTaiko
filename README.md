# OpenTaiko VR

Play [OpenTaiko](https://github.com/0auBSQ/OpenTaiko) on a virtual arcade cabinet with two Quest Touch controllers. Hit the cream drumhead for **Don** and the blue rim for **Ka**.

This experimental port targets Quest 2, Pro, 3 and 3S. The APK builds on macOS. A full song on a headset still needs verification.

## Install on Quest

[Download the source](https://github.com/aiexr/opentaiko-vr/archive/refs/heads/main.zip) and follow the [build guide](Quest/README.md#build-the-game). There’s no public APK yet.

With [Developer Mode](https://developers.meta.com/vr/documentation/android-apps/enable-developer-mode/) enabled, connect your Quest over USB, approve debugging and run this from the project folder.

```sh
adb install -r Quest/build/OpenTaiko-VR.apk
```

Open **Library → Unknown Sources → OpenTaiko VR**. The separate **OpenTaiko VR Practice** app only has a drum and metronome.

## Play a song

1. On first launch, choose a language, set the volume and select **Continue**. Press **A** when OpenTaiko asks for Enter.
2. Choose **Performance Mode**, select one player and pick **Rooftop** on Easy or Normal.
3. Match the notes as they reach the target. Lift each stick between hits.

Use the left thumbstick to navigate, **A** to confirm, **B** to go back and **Y** to recenter. Press **X** for drum setup. Point at **+** or **−** and pull either trigger.

![Drum setup with the right controller pointing at the height adjustment](Quest/screenshots/pitch.png)

*Desktop render with simulated controllers.*

To add songs, close the game and copy each TJA chart and its audio together into `Android/data/dev.opentaiko.quest/files/Songs/` on the headset. Reopen the game.

Independent fork · [MIT license](LICENSE) · [Credits and redistribution notes](THIRD_PARTY_NOTICES.md)
