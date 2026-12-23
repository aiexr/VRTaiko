# Quest development

Run these commands from the repository root after [setting up the build](README.md#build-the-game).

## Tests

The native tests run on the development machine without a headset.

```sh
cmake -S Quest -B Quest/build/host
cmake --build Quest/build/host
ctest --test-dir Quest/build/host --output-on-failure
```

[DrumTests.cpp](tests/DrumTests.cpp) covers hit detection, haptics and menu input.
[PitchTests.cpp](tests/PitchTests.cpp) checks the 34 cm stick geometry, independent
hands, saved adjustments and the 25 mm lift needed before the next strike.

To test a built APK, set `QUEST_APK` to its absolute path. The package tests
use it to check first launch, skin scripts and the six starter charts.

```sh
QUEST_APK="$PWD/Quest/build/OpenTaiko-VR.apk" \
  dotnet test OpenTaiko.Tests/OpenTaiko.Tests.csproj \
  -p:UseVendoredFFmpeg=true --filter 'FullyQualifiedName~Quest'
```

Set `QUEST_PREVIOUS_APK` to the path of a 0.7.11 APK to test upgrades with
both original and customized menus.

The full desktop suite also reads nameplates and the Open-World Memories
note and judgement sheets from the [upstream game data](https://github.com/0auBSQ/OpenTaiko/tree/332fe3e4163e90e0273cb876fcaa0b7e3bda7c3f/OpenTaiko).
The Quest setup script fetches only the languages and databases from that tree.

## Startup log

Start this before opening the app.

```sh
adb logcat -v time -s OpenTaiko:I OpenTaikoVR:I AndroidRuntime:E
```

Look for the first error after the last completed stage. If extraction stops,
check free space and the file named in the error. If the log reaches
`Matsuri title frame` but the headset stays blank, check the OpenXR session
state and whether the app has focus.

## Headset checks

- Open the game, put the headset to sleep, wake it and reopen the game. Check the menu and recenter with **Y**.
- Try both pointers and thumbsticks. Open a folder, pick a difficulty, start a song and return to the same selection.
- Hit the head and rim with each hand. Check that a harder strike produces a stronger pulse in that hand. Holding a stick down should register only once.
- Adjust the drum, save and restart. Check that the **On drum** target follows the drum and leaving setup causes no extra hit.
- Compare timing at the start and end of a song. Try both 3D tracks and the cabinet. Check that practice restarts at the selected point and leaves scores alone.
- Test upgrades on a separate installation with sample songs and saves. Compare files before and after an in-place update. For interrupted extraction, relaunch without clearing data and check that missing files are restored.

## Signing the game

1. Increment `ApplicationVersion` and `ApplicationDisplayVersion` in the Quest property group of the [Android project](../OpenTaiko.Android/OpenTaiko.Android.csproj).
2. Set `QUEST_KEYSTORE` to the absolute path of the original keystore outside the checkout. Set `QUEST_KEY_ALIAS` to its signing alias.
3. Run `./Quest/build-apk.sh --release` and enter the password at the prompt. Compare the printed certificate SHA-256 fingerprint with the previous release.

Use `Quest/build/OpenTaiko-VR-release.apk` as the release asset **VRTaiko.apk**.
The [build script](build-apk.sh) checks the signature, manifest and startup callback.
[verify-game.py](verify-game.py) checks the packaged files, notices and native library alignment.

Keep the tag, APK, [source archives and licenses](../THIRD_PARTY_NOTICES.md#full-game-and-other-targets)
together. Verify the uploaded files against the local hashes.

## Other builds

- **FFmpeg** — For an offline rebuild, copy the tarball from the matching `FFmpeg-source.zip` into `Quest/build/ffmpeg/` and run `./Quest/build-ffmpeg.sh`.
- **Matsuri** — The [skin](Skin/System/Matsuri) includes generated assets. After editing the [SVGs](art/), run `python3 Quest/matsuri.py` with Pillow, rsvg-convert and FFmpeg installed.
- **Metronome** — This app has its own version in [AndroidManifest.xml](AndroidManifest.xml). Run `./Quest/build-apk.sh --practice --release` with its signing key to produce `Quest/build/OpenTaiko-Practice-release.apk`.
