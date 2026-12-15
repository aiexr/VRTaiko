# OpenTaiko VR for Quest

## Standalone drum practice

Run `./Quest/build-apk.sh` from the repo root. The script builds and signs
`Quest/build/OpenTaiko-Practice.apk` (arm64, package `dev.opentaiko.quest.practice`).
It uses JDK 17+, Android SDK platform 36, build-tools 35.0.0, NDK 28.2.13676358,
CMake 3.22.1 and the checksum-pinned OpenXR Android loader 1.1.49. Set
`ANDROID_HOME` if the SDK is outside `~/Library/Android/sdk`. No PC connection,
songs or game data are required at runtime.

Face forward at a comfortable playing height. Y repositions the cabinet relative
to the headset. The virtual sticks extend 34 cm from each controller. Strike the
cream head or cyan rim, then lift the tip at least 2.5 cm above the surface.
The cabinet shows separate hit counts. Each contact gives an audio cue, a flash
and a short pulse in the striking controller.

| Input | Practice | OpenTaiko Android host |
| --- | --- | --- |
| Left / right stick on head | Don | F / J |
| Left / right stick on rim | Ka | D / K |
| Left thumbstick | Tempo, 5 BPM steps | Arrow keys |
| A | Toggle metronome | Enter |
| B | Stop and clear counts | Escape |
| Y | Recenter | Recenter |

## Experimental game host

The practice APK is a separate instrument. To run OpenTaiko itself, build the
native libraries as above and prepare the [Android host](../OpenTaiko.Android/README.md)
including .NET 10 Android, BASS, FFmpeg, and the upstream game data and skin
under `OpenTaiko/` (System, Global, .init, Lang and Databases). Then run

```sh
dotnet build OpenTaiko.Android/OpenTaiko.Android.csproj -c Debug -r android-arm64 \
  -p:Quest=true -p:UseVendoredFFmpeg=true
```

This opt-in build uses package `dev.opentaiko.quest`. It shares the existing
game framebuffer with a second GLES context, fits the texture to the cabinet
and queues HID pulses for the next game update. It skips the phone soundtrack
prompt. Place your own charts and audio in
`Android/data/dev.opentaiko.quest/files/Songs`. The normal phone build is unchanged.

The managed build and headset behavior still need verification. Check tracking,
recenter, simultaneous strikes, readability, audio timing and suspend/resume
on device. Native Android text-entry dialogs have no VR equivalent yet.

## Host checks

```sh
cmake -S Quest -B Quest/build/host
cmake --build Quest/build/host
ctest --test-dir Quest/build/host --output-on-failure
```

## Sources

The original room uses Charlotte Baglioni’s [Tatami Mat](https://polyhaven.com/a/tatami_mat)
from Poly Haven under [CC0](https://polyhaven.com/license), repeated every 1.8 m.
The [1K diffuse map](https://dl.polyhaven.org/file/ph-assets/Textures/jpg/1k/tatami_mat/tatami_mat_diff_1k.jpg)
has SHA-256 `0e2b114ffed34f6235c8a4d58fd2488f117a64484ffa3acffdc24390f07be2a9`.
OpenXR setup, rendering helpers, glyph generation and packaging are adapted
from the sibling USC VR Quest project under its [MIT license](USC-LICENSE.md).
