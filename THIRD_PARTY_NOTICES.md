# VRTaiko credits and licenses

VRTaiko is an independent Quest port of [OpenTaiko](https://github.com/0auBSQ/OpenTaiko/tree/332fe3e4163e90e0273cb876fcaa0b7e3bda7c3f), a game by 0auBSQ and [contributors](#upstream-contributors). It has no affiliation with Meta or the OpenTaiko team. The [MIT license](LICENSE) covers the game code. Third-party assets, music and libraries have their own terms. Trademarks belong to their respective owners.

## Quest

The game and the standalone metronome include [credits](Quest/NOTICES.txt) and license texts in `assets/licenses/`.

| Component | Source and terms |
| --- | --- |
| OpenXR setup, rendering helpers, font generation and packaging | Adapted from USC VR, [MIT](Quest/USC-LICENSE.md) |
| Loader and headers | [Khronos OpenXR SDK 1.1.49](https://github.com/KhronosGroup/OpenXR-SDK/tree/release-1.1.49), [Apache 2.0](Quest/licenses/Apache-2.0.txt), including [JsonCpp](Quest/licenses/JsonCpp.txt), [jnipp](Quest/licenses/jnipp.txt) and [Android JNI wrappers](Quest/licenses/android-jni-wrappers.txt) |
| Native app glue and C++ runtime | Android NDK 28.2.13676358, [glue notice](Quest/licenses/native_app_glue.txt), [NDK notices](Quest/licenses/NOTICE.gz) and [toolchain notices](Quest/licenses/NOTICE.toolchain.gz) |
| Cabinet and menu lettering | [Russo One](Quest/Skin/System/Matsuri/RussoOne-Regular.ttf), [SIL Open Font License 1.1](Quest/licenses/RussoOne-OFL.txt) |
| Fallback glyphs | [M+ 1p Medium](FDK/mplus-1p-medium.ttf), [M+ FONTS license](OpenTaiko/Licenses/mplus-fonts_E.txt) |
| Floor | Charlotte Baglioni, [Tatami Mat](https://polyhaven.com/a/tatami_mat), [CC0](https://polyhaven.com/license) |

The [Matsuri skin](Quest/Skin/), [SVGs](Quest/art/), [sprites and sounds](Quest/matsuri.py), [three starter songs and six charts](Quest/rooftop.py) and [cover art](Quest/covers/) are MIT licensed. The songs use no external samples. The [drum icon](Quest/res/drawable/drum.xml) also appears in the [desktop, phone and documentation builds](Quest/launcher.py).

WashingVR inspired the [rooftop scene](Quest/src/Scene.cpp). The metronome generates its [drum hits and click](Quest/src/Audio.hpp) locally. The setup and metronome images are desktop renders. The three gameplay clips are silent Quest 3 recordings. The imported songs shown in those clips are not bundled with the game.

[Download the original floor texture](https://dl.polyhaven.org/file/ph-assets/Textures/jpg/1k/tatami_mat/tatami_mat_diff_1k.jpg) · SHA-256 `0e2b114ffed34f6235c8a4d58fd2488f117a64484ffa3acffdc24390f07be2a9`

## Full game and other targets

The game APK includes the [OpenTaiko licenses](OpenTaiko/Licenses/) and [Android notices](Quest/licenses/game/) under `assets/licenses/` and `assets/licenses/Android/`. The [setup script](Quest/prepare-game.sh) verifies [checksums](Quest/game-inputs.sha256) for [language files and databases](https://github.com/0auBSQ/OpenTaiko/tree/332fe3e4163e90e0273cb876fcaa0b7e3bda7c3f/OpenTaiko), the initial save and the BASS downloads.

Noto Sans JP, Noto Sans KR and Source Han Sans SC are copyright 2014–2021 Adobe, [SIL Open Font License 1.1](Quest/licenses/Adobe-OFL.txt). Their notices ship beside the fonts in `assets/Lang/`.

Japanese song search adapts the [USP VR](Quest/USC-LICENSE.md) romaji lookup. The [reading list](OpenTaiko/src/Songs/Search/build-readings.py) comes from [UniDic 2.1.2](https://clrd.ninjal.ac.jp/unidic/back_number.html), copyright 2011–2013 The UniDic Consortium ([BSD license](OpenTaiko/Licenses/UniDic.txt)).

### Audio and video

- [BASS](https://www.un4seen.com/bass.html) is free for qualifying noncommercial use. VRTaiko is free, with no tips or advertising. BASSmix is free to use with BASS.
- [BASS_FX](https://www.un4seen.com/forum/?topic=108.0) 2.4.12.1 is by Arthur Aminov (JOBnik!). The APK includes the [unmodified Android package](https://www.un4seen.com/files/z/0/bass_fx24-android.zip), including the original C header, at `assets/licenses/Android/bass_fx24-android.zip`. The build verifies the archive, notice and arm64 library against their pinned checksums.
- BASS_FX credits Olli Parviainen’s [SoundTouch 2.0.0](https://codeberg.org/soundtouch/soundtouch/src/tag/2.0.0) under the LGPL. The release includes the upstream library source and license in `SoundTouch-2.0.0-source.zip`. The exact source and relinking files for the copy inside BASS_FX remain unverified.
- The [Quest FFmpeg build](Quest/build-ffmpeg.sh) uses the unmodified [5.1.11 source](https://ffmpeg.org/releases/ffmpeg-5.1.11.tar.xz) with shared libraries under [LGPL 2.1 or later](Quest/licenses/game/FFmpeg-LGPL-2.1.txt). It disables network protocols and external codec autodetection. The desktop FFmpeg notice covers a different build.
- [FFmpeg.AutoGen](third_party/FFmpeg.AutoGen/README.md) uses [LGPL 3.0](OpenTaiko/Licenses/FFmpeg.AutoGen.txt) with [GPL 3.0](Quest/licenses/game/GPL-3.0.txt). Both mobile loader patches are included in the source tree.

### Redistribution

Keep the matching source tree, `FFmpeg-source.zip`, `SoundTouch-2.0.0-source.zip` and all notices with the game APK. Allow replacement and debugging of LGPL components. Check the [FFmpeg distribution checklist](https://ffmpeg.org/legal.html) and [LGPL section 6](https://opensource.org/license/lgpl-2.1) before distributing a build.

Desktop, phone and iOS builds use different native libraries. Check their terms separately, including the [desktop skin and soundtrack credits](OpenTaiko/README.md).

## Upstream contributors

- [Takkkom](https://github.com/Takkkom) — 1080p support, AI Battle and five-player mode
- [Jack](https://github.com/jack9966qk) (@jack9966qk) — OpenTaiko iOS port, event broadcasting
- [AkiraChnl](https://github.com/AkiraChnl) (@akirach_jp) — OpenTaiko Icon
- [Reichisama](https://twitter.com/himikoreichi135) (@himikoreichi135) — OpenTaiko 0.6.0 Icon
- [cien](https://twitter.com/CienpixeL) (@CienpixeL) — OpenTaiko logo and default skin artwork
- [funnym0th](https://github.com/funnym0th) (@funnym0th) — OpenTaiko Spanish Translation
- [basketballsmash](https://twitter.com/basketballsmash) (@basketballsmash) — English README Translation
- [Meowgister](https://www.youtube.com/channel/UCDi5puZaJLMUA6OgIAb7rmQ) — OpenTaiko English Translation
- [WHMHammer](https://github.com/whmhammer) (@WHMHammer) — OpenTaiko Chinese Translation
- [Expédic Habbet](https://github.com/ExpedicHabbet) (@ExpedicHabbet) — OpenTaiko Chinese and Spanish Text Assistance, Russian Text
- [Aioilight](https://github.com/aioilight/TJAPlayer3) (@aioilight) — TJAPlayer3
- [TwoPointZero](https://github.com/twopointzero/TJAPlayer3) (@twopointzero) — TJAPlayer3
- [KabanFriends](https://github.com/KabanFriends/TJAPlayer3/tree/features) (@KabanFriends) — TJAPlayer3
- [Mr-Ojii](https://github.com/Mr-Ojii/TJAPlayer3-f) (@Mr-Ojii) — TJAPlayer3-f
- [Akasoko](https://github.com/Akasoko-Master/TJAPlayer3) (@AkasokoR) — TJAPlayer3
- [FROM](https://github.com/DTXMania) (@DTXMania) — DTXMania
- [Kairera0467](https://github.com/kairera0467/TJAP2fPC) (@Kairera0467) — TJAP2fPC
- [touhourenren](https://github.com/touhourenren) — TJAPlayer3-Develop-Rewrite
