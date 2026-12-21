# OpenTaiko VR for Meta Quest

**Start with OpenTaiko VR Practice.** Turn your Quest controllers into virtual drumsticks, practice head and rim hits, and play along with a metronome.

Once installed, the standalone practice app runs directly on your headset. You do not need a PC connection, songs or additional game data to play.

**Looking for the full rhythm game?** OpenTaiko VR Practice cannot launch it. Follow the [experimental full-game setup and startup guide](Quest/README.md#experimental-game-host) to build and install the separate Android host.

Launch the host first. The cabinet shows installation progress and the game starts automatically when ready. If storage is unavailable, free space and press **A** to retry. Then close the host, transfer your authorized charts and matching audio into `Songs`, and reopen it to test gameplay.

The instructions below cover standalone practice. No public APK listing or successful full-game startup on Quest is confirmed.

## 1. Get the practice APK

If you already have a trusted, locally built `OpenTaiko-Practice.apk`, skip to installation.

Otherwise, build it on your computer:

1. Follow the [Quest build guide](Quest/README.md) to set up the required Android SDK, NDK, JDK and build tools.
2. Open a terminal in the root of this repository.
3. Run:

   ```sh
   ./Quest/build-apk.sh
   ```

The script builds and signs the standalone practice APK. Find it here:

```text
Quest/build/OpenTaiko-Practice.apk
```

You do not need to build the experimental Android game host.

## 2. Install with SideQuest

You will need:

- A Meta Quest headset with Developer Mode enabled.
- A computer with the SideQuest desktop application installed.
- A USB cable that supports data transfer.

To install the local APK:

1. Connect your Quest to the computer using the USB cable.
2. Put on the headset and approve USB debugging for your trusted computer if prompted.
3. Open SideQuest and wait for it to show that your headset is connected.
4. Choose **Install APK file from folder on computer** in SideQuest.
5. Select `Quest/build/OpenTaiko-Practice.apk`.
6. Wait for SideQuest to report a successful installation, then disconnect the USB cable.

## 3. Launch and recenter

1. Put on your headset and pick up both controllers. Leave enough clear space to move your arms safely.
2. Open the Quest **App Library** and select **Unknown Sources**.
3. Launch **OpenTaiko VR Practice**.
4. Face forward at a comfortable playing height and press **Y** on the left controller to position the cabinet relative to your headset.

Press **Y** again whenever you change position or need to bring the drum back in front of you.

## 4. Play your first hits

Each virtual drumstick extends **34 cm** from its controller. Aim with the virtual stick tip rather than the controller itself.

| Hit | Where to strike |
| --- | --- |
| **Don — head** | The cream-colored drumhead |
| **Ka — rim** | The cyan outer rim |

Use either hand for either hit. After each strike, **lift the stick tip at least 2.5 cm above the surface** before striking again.

The cabinet displays separate head and rim hit counts. Each contact is designed to produce a sound, a flash and a short vibration in the striking controller.

### Practice controls

| Input | Action |
| --- | --- |
| Left or right stick on the head | Don |
| Left or right stick on the rim | Ka |
| Left thumbstick | Adjust tempo in 5 BPM steps |
| A | Toggle the metronome |
| B | Stop and clear hit counts |
| Y | Recenter the cabinet |
| X | Adjust both sticks’ pitch |

### Adjust the stick angle

Press **X** to preview both sticks. Tilt the **left thumbstick** right to raise the tips or left to lower them, in **1° steps** from **−30° to +30°**. Hold to keep adjusting. Press **X** again to preview **0°**, **A** to save or **B** to cancel. Hits are off while adjusting. Lift the tips before playing again.

### Try a simple rhythm

Press **A** to start the metronome. Choose a comfortable tempo with the left thumbstick, then play one hit per beat:

**Don · Don · Ka · Ka**

Alternate hands, lift each stick between hits and repeat. Press **B** to stop and clear your counts.

## Experimental: full OpenTaiko game

**To start the full game, build and open the experimental Android host.** OpenTaiko VR Practice is a separate instrument. It does not launch the full game, even if you add songs.

| | Standalone practice | Experimental full game |
| --- | --- | --- |
| Build target | `./Quest/build-apk.sh` | `OpenTaiko.Android/OpenTaiko.Android.csproj` with `-p:Quest=true` and `-p:UseVendoredFFmpeg=true` |
| APK location | `Quest/build/OpenTaiko-Practice.apk` | Not documented in these guides |
| Android package | `dev.opentaiko.quest.practice` | `dev.opentaiko.quest` |
| Quest launcher name | **OpenTaiko VR Practice** | Not documented in these guides |
| Expected startup | Drum practice with hit counters and a metronome | Attempts to start OpenTaiko on the virtual cabinet, skipping the phone soundtrack prompt; headset startup is unverified |

The SideQuest steps above install practice only. For the full game, use the separate host build and identify it by its Android package rather than assuming the practice APK contains both modes.

The experimental host requires a separate build with .NET 10 Android, BASS, FFmpeg, authorized upstream game data and skin assets. Supply your own authorized charts and audio.

See the [experimental game host instructions](Quest/README.md#experimental-game-host) for build commands, dependencies, game data locations and controller mappings.

The managed build and headset behavior still need verification. Tracking, simultaneous strikes, menu readability, audio timing, recentering and suspend/resume require on-device checks. Native Android text-entry dialogs do not yet have a VR equivalent.

## VR assets and attribution

The original VR room uses Charlotte Baglioni’s [Tatami Mat](https://polyhaven.com/a/tatami_mat) from Poly Haven under [CC0](https://polyhaven.com/license).

OpenXR setup, rendering helpers, glyph generation and packaging are adapted from the sibling USC VR Quest project under its [MIT license](Quest/USC-LICENSE.md). See [Quest sources](Quest/README.md#sources) for asset details and provenance.

---

## Upstream OpenTaiko

<p align="center">
  <img src="https://user-images.githubusercontent.com/58159635/140600257-f712fc48-d09a-4a5e-a78d-e7c65ca19b80.png" alt="OpenTaiko">
</p>

OpenTaiko, formerly TJAPlayer3-Develop-BSQ, is a spiritual successor to TJAPlayer3.

The following information concerns the upstream OpenTaiko project. Its desktop releases and content distribution are separate from the local Quest practice APK.

- [日本語](https://github.com/0auBSQ/OpenTaiko/blob/main/README-JA.md)
- [中文](https://github.com/0auBSQ/OpenTaiko/blob/main/README-ZH.md)
- [Discord](https://discord.gg/aA8scTvZ6B)
- [Japanese Discord](https://discord.gg/CJ4nTkpy7t)
- [Changelogs](https://github.com/0auBSQ/OpenTaiko/blob/main/CHANGELOG.md)

### Cautions before using OpenTaiko

- You use this software at **your own responsibility**. The creator accepts no responsibility for problems resulting from its use.
- Please research existing information before asking questions.
- The desktop game requires a PC capable of maintaining a stable 60 FPS.
- From version 0.6.0 onward, download and manage upstream OpenTaiko releases through the [OpenTaiko Hub](https://github.com/OpenTaiko/OpenTaiko-Hub).

### Songs, skins and other assets

Upstream songs, skins and other assets are maintained separately. Only the minimum content is provided for development. Additional content is available through OpenTaiko Hub or these repositories:

- [OpenTaiko Soundtrack](https://github.com/OpenTaiko/OpenTaiko-Soundtrack)
- [OpenTaiko Skins (OWM, Simple Style)](https://github.com/OpenTaiko/OpenTaiko-Skins)

These assets are not required for standalone Quest drum practice.

### Using this software on streams and videos

Where supported, tag streams and videos with **OpenTaiko** to avoid confusion and help viewers discover related content.

The author does not support copyright infringement. Follow the copyright laws of your country. The OpenTaiko team strongly opposes redistribution of skins intended to reproduce specific commercial video games.

### Editing source code and redistribution

OpenTaiko source code is open source under the **MIT license**. You may modify and redistribute it under the terms of that license, at your own responsibility.

**Please include the `License` folder when editing or redistributing the software**, as required by the licenses of the libraries used.

Skins, songs and other content are subject to their creators' separate licenses and rules. The OpenTaiko source code license does not grant rights to those assets.

### Upstream goals and non-goals

**Goals**

- Multiple fun ways to play Taiko.
- More customization and skinning options so everyone can play Taiko in their own style.
- Optimizations, bug fixes and quality-of-life improvements.

**Non-goals**

- Accurately copying other games or commercial licenses.

### Rules for posting issues and pull requests

Contributions to OpenTaiko are appreciated.

- Follow Japanese and French copyright laws when posting.
- Include the release version and reproduction steps in issue reports. For crashes, attach `TJAPlayer3.log`.
- Contact the software author on Discord before working on CLang translations.

### Feature requests

Contact the upstream team on Discord before requesting a feature. Suitable requests may be added.

**Requests to recreate the UI or UX of a specific commercial game will be denied and left unanswered.**

## Credits

> * [Takkkom/Major OpenTaiko features (1080p support, AI Battle mode, 5P mode and so on)](https://github.com/Takkkom)
> * [Jack/OpenTaiko iOS port, event broadcasting](https://github.com/jack9966qk)(@jack9966qk)
> * [AkiraChnl/OpenTaiko Icon](https://github.com/AkiraChnl)(@akirach_jp)
> * [Reichisama/OpenTaiko 0.6.0 Icon](https://twitter.com/himikoreichi135)(@himikoreichi135)
> * [cien/OpenTaiko Logo/Various Default Skin Assets](https://twitter.com/CienpixeL)(@CienpixeL)
> * [funnym0th/OpenTaiko Spanish Translation](https://github.com/funnym0th) (@funnym0th)
> * [basketballsmash/English README Translation](https://twitter.com/basketballsmash)(@basketballsmash)
> * [Meowgister/OpenTaiko English Translation](https://www.youtube.com/channel/UCDi5puZaJLMUA6OgIAb7rmQ)
> * [WHMHammer/OpenTaiko Chinese Translation](https://github.com/whmhammer)(@WHMHammer)
> * [Expédic Habbet/OpenTaiko Chinese and Spanish Text Assistance, Russian Text](https://github.com/ExpedicHabbet)(@ExpedicHabbet)
> * [Aioilight/TJAPlayer3](https://github.com/aioilight/TJAPlayer3)(@aioilight)
> * [TwoPointZero/TJAPlayer3](https://github.com/twopointzero/TJAPlayer3)(@twopointzero)
> * [KabanFriends/TJAPlayer3](https://github.com/KabanFriends/TJAPlayer3/tree/features)(@KabanFriends)
> * [Mr-Ojii/TJAPlayer3-f](https://github.com/Mr-Ojii/TJAPlayer3-f)(@Mr-Ojii)
> * [Akasoko/TJAPlayer3](https://github.com/Akasoko-Master/TJAPlayer3)(@AkasokoR)
> * [FROM/DTXMaina](https://github.com/DTXMania)(@DTXMania)
> * [Kairera0467/TJAP2fPC](https://github.com/kairera0467/TJAP2fPC)(@Kairera0467)
> * [touhourenren/TJAPlayer3-Develop-Rewrite](https://github.com/touhourenren)
