# VRTaiko on Quest

[日本語](../README-JA.md) · [简体中文](../README-ZH.md) · [Install or update](../README.md#install-on-quest) · [Add songs](../README.md#add-songs) · [Build from source](#build-the-game)

## Drum setup

Face the direction you want to play and press **Y** to recenter. Press **X** to open [drum setup](screenshots/pitch.png) before starting a song.

- If you have to reach for the drum, reduce **Drum distance**.
- If the drum is too low, raise **Drum height**. To move your view and hands together, change **Player height**.
- If the sticks point too far up or down when your wrists are relaxed, change **Stick angle**.

Point at **+** or **−** and pull the trigger. Hold to adjust faster. You can also use the left thumbstick. Positions range from −200 to +200 cm and the angle from −90° to +90°.

**A** saves, **B** cancels and **X** resets the selected row.

## Playing

Choose **Play** and scroll with either thumbstick. Hold it to move faster through a long folder. Select a difficulty on the right. You can also point at a song, difficulty or tab and pull the trigger.

Use the controllers as drumsticks. Hit the drumhead for red notes (Don) and the rim for blue notes (Ka). The front half of either stick registers a hit. If you keep getting Ka on red notes, check whether the shaft is catching the rim. Lift the stick about 2.5 cm between hits.

**B** pauses the song. The left **Menu** button changes note speed. You can save a speed for one chart or replace all chart settings at once.

To slow the music down, choose **Practice** on the song screen. Select a spot on the timeline to hear it, then set **Playback speed** and choose **Start practice**. Restart takes you back to that spot. Practice scores aren’t saved.

Choose **Scores** beside **Practice** to see your best and the last 50 plays on that difficulty. Select a run for hit counts, max combo, view and note speed. Earlier versions kept your play count and best result. Individual runs appear from 0.7.11 onward.

## Difficulty filters

Select **Level** above the song list. Choose a difficulty, a number or both, then **Apply**. Filters cover the current folder and its subfolders, Favorites, Recent or your search results.

**Low first** and **High first** list each chart separately. Pick a number and choose **Jump to** to start there and keep browsing other levels. **Library** groups difficulties under each song again.

## Song search

Select **Search** above the song list. Point at the keys and pull the trigger, or move with the thumbstick and press **A**. Search covers the current folder and its subfolders, or just **Favorites** or **Recent** when you’re in those tabs.

Type any part of a title, artist or difficulty. Both `tokyo` and `toukyou` match 東京. Some Japanese names have uncommon readings that the dictionary may miss.

Choose **Done** to browse matches. Select the query to edit it, or press **B** to return to the unfiltered list.

## Display

Turn off **Arcade mode** on the title screen to choose a 3D track.

- **Toward you** brings notes straight at you. Set **Hit point** to **On drum** or **Ahead** to move the target.
- **Right to left** keeps the target on the left, as on the cabinet.

**Settings → Refresh rate** lists the rates your headset supports. Choose **Auto** to let the headset decide. Selecting 120 Hz requests that display rate. The game’s frame rate can be lower.

## osu! beatmaps

[Copy beatmaps over USB](../README.md#add-songs) to play loose `.osu` charts directly from `Songs`.

In **Settings**, **Import .osz** and **Import osu! folder** use the Android file picker, which is still unverified on Quest. Both copy maps and audio into the game. Import again to pick up new songs.

### Missing beatmaps

- The map must be osu!taiko or osu!standard. Standard conversion is experimental. Catch and mania maps are skipped.
- Keep the audio file beside the `.osu` file. The chart needs at least one timing point and playable notes.
- Each archive can contain up to 4,096 entries and 128 charts. The limit is 256 MiB both compressed and extracted, with up to 8 MiB per chart.

Difficulties in the same folder share a cover when title, artist and audio match. Each keeps its own score. The level comes from Overall Difficulty. Imports skip videos, storyboards and skins.

## Troubleshooting

**Missing folders.** Choose **Settings → Reload songs** after a USB transfer. For OpenTaiko packs, keep `box.def` in each folder you want to browse. Keep each chart with its audio, artwork and `uniqueID.json` if present.

**Storage unavailable.** Free up space and press **A** to retry or **B** to quit. Leave the app installed. Clearing its data can erase your songs and scores.

**Blank cabinet or skin error.** Close and reopen VRTaiko. If it still fails, [check the startup log](DEVELOPMENT.md#startup-log) before changing any files.

## Build the game

On macOS, install the Xcode command line tools, Git, Python 3, JDK 21, the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) and the [Android SDK command-line tools](https://developer.android.com/studio#command-tools). Change `ANDROID_HOME` if you installed the SDK elsewhere.

```sh
export JAVA_HOME=$(/usr/libexec/java_home -v 21)
export ANDROID_HOME="$HOME/Library/Android/sdk"
export PATH="$ANDROID_HOME/cmdline-tools/latest/bin:$ANDROID_HOME/platform-tools:$PATH"
sdkmanager "platform-tools" "platforms;android-36" "build-tools;35.0.0" "build-tools;36.1.0" "ndk;28.2.13676358" "cmake;3.22.1"
dotnet workload install android
```

From the repository root, run the setup script once to fetch the game data and BASS libraries and compile FFmpeg. For later code changes, run just the build script.

```sh
./Quest/prepare-game.sh
./Quest/build-apk.sh
```

The output is `Quest/build/OpenTaiko-VR.apk`. It uses your local Android debug key. If you installed VRTaiko from GitHub, [update from GitHub](../README.md#update-on-quest) to keep the same signing key.

To install or update your debug build, connect the headset over USB.

```sh
adb install -r Quest/build/OpenTaiko-VR.apk
```

## Standalone drum practice

[VRTaiko Metronome](screenshots/practice.png) is a separate app for free drumming. It needs the JDK and Android SDK above. You can skip .NET and the game data.

```sh
./Quest/build-apk.sh --practice
adb install -r Quest/build/OpenTaiko-Practice.apk
```

Press **A** to start or stop the click. Move the left thumbstick to change tempo in 5 BPM steps. **B** stops the click and clears the hit counters. Drum setup is saved separately for each app.

[Tests and release builds](DEVELOPMENT.md) · [Credits and licenses](../THIRD_PARTY_NOTICES.md)
