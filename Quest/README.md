# VRTaiko for Quest

## Build the game

On macOS, install the Xcode command line tools, Git, Python 3, JDK 21, the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) and
the [Android SDK command-line tools](https://developer.android.com/studio#command-tools).
Run from the repository root. Adjust the SDK path if needed.

```sh
export JAVA_HOME=$(/usr/libexec/java_home -v 21)
export ANDROID_HOME="$HOME/Library/Android/sdk"
export PATH="$ANDROID_HOME/cmdline-tools/latest/bin:$ANDROID_HOME/platform-tools:$PATH"
sdkmanager "platform-tools" "platforms;android-36" "build-tools;35.0.0" "build-tools;36.1.0" "ndk;28.2.13676358" "cmake;3.22.1"
dotnet workload install android
```

For local use, [prepare-game.sh](prepare-game.sh) fetches the [matching OpenTaiko data](https://github.com/0auBSQ/OpenTaiko/tree/332fe3e4163e90e0273cb876fcaa0b7e3bda7c3f/OpenTaiko),
BASS and the FFmpeg sources. [build-ffmpeg.sh](build-ffmpeg.sh) compiles
the playback libraries with the Android NDK. Existing BASS libraries must
match the pinned downloads. Review [third-party terms](../THIRD_PARTY_NOTICES.md) before use.

```sh
./Quest/prepare-game.sh
./Quest/build-apk.sh
adb install -r Quest/build/OpenTaiko-VR.apk
```

The default arm64 build uses your local Android debug key. It cannot update
a signed [GitHub release](https://github.com/aiexr/VRTaiko/releases/latest). You can also install
`Quest/build/OpenTaiko-VR.apk` through SideQuest. Open **VRTaiko** under
**Unknown Sources**. For [updates](../README.md#update-on-quest), keep the same
application ID and signing key. Run the install command above again, using
`Quest/build/OpenTaiko-VR-release.apk` if you installed a release build.

The build checks each arm64 library for 16 KB alignment. Running the game
on a headset with 16 KB pages still needs verification.

### Signing the game

Use a stable private keystore outside the repository. Set `QUEST_KEYSTORE` to
its absolute path and `QUEST_KEY_ALIAS` to the signing alias. Increase
`ApplicationVersion` and `ApplicationDisplayVersion` in the
[Android project](../OpenTaiko.Android/OpenTaiko.Android.csproj) before an update.

Run `./Quest/build-apk.sh --release`. Enter the password at the signer prompt
and compare the printed SHA-256 certificate fingerprint against your signing record.
The output is `Quest/build/OpenTaiko-VR-release.apk`. The Android SDK also
writes intermediate APKs. Only the verified output has passed this signing step.

This build is intended for free, noncommercial distribution without tips or ads.
Keep the matching source tree and `Quest/build/FFmpeg-source.zip` with the APK.
To rebuild the libraries offline, put the archive's FFmpeg tarball in
`Quest/build/ffmpeg/` and run `./Quest/build-ffmpeg.sh` in the corresponding
checkout. See [distribution terms](../THIRD_PARTY_NOTICES.md#full-game-and-other-targets).

The Quest build includes the [Matsuri skin](Skin/System/Matsuri). Its [SVG drawings](art/)
and [sprite and sound generator](matsuri.py) are included here. To regenerate the
assets, run `python3 Quest/matsuri.py` with Pillow, rsvg-convert and FFmpeg installed.

## Standalone drum practice

For the metronome only, use the JDK and Android SDK above and run
`./Quest/build-apk.sh --practice`. This builds `Quest/build/OpenTaiko-Practice.apk`
(`dev.opentaiko.quest.practice`) without .NET or game data.

![Practice cabinet, desktop render](screenshots/practice.png)

### Signing a practice release

Keep the keystore outside the repository. Set `QUEST_KEYSTORE` to its absolute
path and `QUEST_KEY_ALIAS` to the release alias. Increase the version code and
version name in [AndroidManifest.xml](AndroidManifest.xml) for each update.
Run `./Quest/build-apk.sh --practice --release` and enter passwords at the signer prompts.
The script checks the signature, alignment and packaged assets before writing
`Quest/build/OpenTaiko-Practice-release.apk`. Compare the signer fingerprint
with the expected release certificate using [apksigner](https://developer.android.com/tools/apksigner)
before distributing it.

### Controls

Face forward at a comfortable playing height. Y repositions the cabinet relative
to the headset. The front half of each 34 cm stick registers hits. Strike
anywhere on the cream head for Don or the cyan rim for Ka. If both touch
at once, the rim wins. Lift the stick 2.5 cm above the drum between hits.
The flash marks the contact point. Faster hits give stronger pulses in the
striking controller. Rim taps have a shorter pulse than head taps.

| Input | Practice | OpenTaiko Android host |
| --- | --- | --- |
| Left / right stick on head | Don | F / J |
| Left / right stick on rim | Ka | D / K |
| Left thumbstick | Tempo, 5 BPM steps | Arrow keys |
| A | Toggle metronome | Enter |
| B | Stop and clear counts | Escape |
| Y | Recenter | Recenter |
| Left Menu | — | Note speed during play |
| X | [Drum setup](#drum-setup) | [Drum setup](#drum-setup) |

## Experimental game host

`dev.opentaiko.quest` runs the Android game on the cabinet. First launch extracts
the game data and [three starter songs](rooftop.py).
Choose **Play** and scroll with either thumbstick or point and pull the trigger.
Pick a difficulty on the right. Hit the drumhead for red notes (Don) and the rim
for blue notes (Ka). Press **X** for drum setup, **Y** to recenter or **B** to pause.
Use the left **Menu** button during play for note speed. In **Practice**, select a
starting point on the timeline and adjust playback speed. See [Add songs](../README.md#add-songs) for imports.

Arcade mode displays the game framebuffer. With Arcade mode off, the renderer
uses OpenTaiko’s note positions and judgments to draw the track in 3D. Native Android text dialogs have no VR equivalent yet.

### osu! beatmaps

The game reads loose `.osu` charts in place. On Quest, charts in the same folder
with matching title, artist and audio share a cover. Each difficulty keeps its own score.
It supports osu!taiko and an experimental conversion of osu!standard. Catch and
mania maps are skipped. The level uses Overall Difficulty as an estimate.

- **Quest** — Select a folder on the headset or a set of `.osz` files from
  **Settings**. The Android picker copies maps
  and their audio into the game. Run the import again for new songs. If the
  headset has no compatible picker, use [USB transfer](../README.md#add-songs).
- **Desktop** — Drop a local osu!stable Songs folder onto the game window to
  add it to the search path. Dropping `.osz` files imports them into the game's
  Songs folder. The desktop window and headset picker still need device testing.

Each chart needs a timing point, notes and a matching audio file in the same
folder. Archives are limited to 256 MiB compressed and unpacked, 4,096 entries,
128 charts per set and 8 MiB per chart. Imported sets omit videos, storyboards
and skins. Only use songs you have permission to play.

### Verify full-game startup and resume

Run these checks on a headset with the experimental `dev.opentaiko.quest`
host, not VRTaiko Metronome. A managed presentation event alone does not
confirm visible rendering or responsive controls.

- [ ] **Cold launch:** With the host fully stopped, open it and record the
  startup stages reported by Android diagnostics. Check that the cabinet
  displays the full OpenTaiko game rather than a blank or frozen screen.
- [ ] **Playable menu:** Reach a readable game menu. Move the selection with
  the left thumbstick, open an item with A and return with B. Confirm each
  action produces the expected visible change. With each hand, point at
  Library, Favorites and Recent. Holding the trigger should select only once.
- [ ] **Standby and resume:** Leave the menu open, put the headset into standby,
  then wake it and return to the host. Check that the display updates, Y
  recenters the cabinet and the menu controls still respond.
- [ ] **Reopen:** Quit from the Quest menu, then reopen the game without
  force-stopping it. Check for a new process and `Matsuri title frame` in
  the OpenTaiko logcat output. Repeat the menu checks.

For each failure, record the checklist step, last completed startup stage
(if reported), what appeared in the headset, which inputs responded and the
exact error messages from the headset or Android diagnostics.

### Verify the first playable song

Start from the game menu with **Rooftop** or another authorized chart.

- [ ] **Track views** — Try Right to left and both hit points in Toward you.
  Change the drum height and distance and check that On drum stays centered.
- [ ] **Haptics** — Compare soft and hard strikes with each hand, then hit
  with both sticks together. Check for extra pulses after tracking loss.
- [ ] **Note speed** — Open Menu during a song, cancel a change, then save a
  map override. Relaunch and verify the setting on each difficulty.
- [ ] **Song practice** — Preview a section, change speed and confirm that the
  same passage plays. Pause and restart, then finish the run. Check that no
  score is saved and normal play starts from the beginning at the original speed.

- [ ] **Select a chart:** Use the left thumbstick and A to navigate to song
  selection and choose the test chart. Confirm its title and intended
  difficulty are visible. If missing, record the relative chart and audio
  paths, expected title and what the song list displays.
- [ ] **Load the song:** Start the selected chart through the visible menus.
  Confirm loading gives way to an advancing note lane and the matching music.
  Record the last visible screen, whether notes or audio started and any
  loading errors if progress stops.
- [ ] **Judge tracked-stick hits:** With each hand, strike the head for Don
  and the rim for Ka as matching notes reach the judgment point. Confirm the
  visible stick tip meets the intended surface and each timed strike produces
  one successful in-game judgment. Record the hand, note type, contact point
  and observed judgment for missed, swapped or duplicate inputs.
- [ ] **Check audio timing:** Compare the music beat with matching notes near
  the beginning and end of the song. Listen for hit sounds aligned with each
  strike. Record silence, dropouts, consistent delay or increasing drift and
  when each occurs.
- [ ] **Check haptics:** Alternate hands on isolated hits. Expect a short pulse
  in the striking controller, not the idle one. Record the hand and hit type
  for missing, delayed, repeated or wrong-controller feedback.
- [ ] **Return to the menu:** Finish the song and follow the on-screen prompts
  back to song selection. Confirm the gameplay audio ends, the selection moves
  and the chart can be selected again. Record any frozen screen, lingering
  gameplay audio or unresponsive input.

Classify the first failure separately: no responsive menu is a startup or
menu issue; a missing chart or stalled song load is a discovery or loading
issue; incorrect judgments, timing or feedback during play are gameplay
issues. Record the last successful step and first diagnostic error alongside
what was visible and audible in the headset.

### Verify asset extraction and upgrade recovery

These are acceptance criteria for the experimental host, not guarantees of
implemented recovery. Use an isolated test installation with authorized game
data. Before interruption or upgrade tests, add test charts and audio to
`Songs` and verify a separate backup. Record their relative paths and content
checksums. Never use the only copy of a player's songs.

| Test case | Expected diagnostic evidence | Recovery and retry criteria |
| --- | --- | --- |
| Fresh installation | Record extraction starting and completing before game initialization advances. | Confirm required packaged files are present, reach the responsive menu and reopen without missing-data errors. |
| Interrupted extraction | Stop the test host during extraction. Record the last stage and whether completion was reported. | Relaunch without clearing data. Incomplete files must not be accepted as complete; verify extraction finishes and the menu responds. |
| Insufficient storage | Use a storage-constrained test environment. Record available space, the failed stage and the first storage error. | Restore sufficient space without deleting songs. Press A to retry and verify complete extraction and responsive startup. |
| Packaged-data upgrade | Install an updated host over the test build with a known change to an authorized packaged asset. Record both build versions and startup stages. | Verify the changed asset matches the new package, required files remain intact and a second launch retains the update. |

After each attempt and retry, compare existing test song paths and checksums
with the backup before restoring anything. Missing or modified test charts or
audio fail the preservation check, even if the game menu appears.

Record the last completed stage, first error and headset view separately.
Missing or incomplete packaged files support an extraction diagnosis. If the
files match and initialization advances but the cabinet stays blank, investigate
rendering separately. Managed presentation alone does not establish that a
frame was visible or that menu input worked. Record missing evidence as unknown.

### Troubleshooting full-game startup

These checks apply to `dev.opentaiko.quest`, not the standalone practice APK.
Practice does not require the full game's libraries, skin or song data.

- **Storage unavailable:** Free space or restore access to app storage. Return
  to the cabinet and press **A** to retry without restarting. **B** exits;
  opening the app again also retries. Keep your songs and saves in place.
- **Check game data:** Inspect the Android diagnostic for the affected file.
  Back up edits before repairing it or rebuilding with complete authorized data.
  Press **A** to check again after a repair.
- **Missing libraries or game data:** Follow the Android host guide above. Use
  authorized arm64 BASS and FFmpeg libraries and an authorized copy of the
  required game data. Check `Quest/Skin/` and the listed `OpenTaiko/` directories before
  rebuilding. Adding songs alone does not supply these files.
- **Startup stalls or the cabinet stays blank:** Record the last reported startup
  stage and the first error in Android diagnostics. If startup stops during file
  extraction, check storage and packaged data first. A managed presentation
  event does not prove that a frame appeared in the headset.
- **No crash log:** Storage can fail before crash logging starts or while a log
  is being written. Check Android diagnostics for the original startup error;
  a separate log-write warning is not necessarily the cause.

For recovery, close the host and back up `Android/data/dev.opentaiko.quest/files/Songs`
to a separate location before changing the installation. Verify the backup.
Do not clear app data, uninstall or delete the app's files to troubleshoot a
stall. If storage is inaccessible, restore access before attempting a backup.

## Display

In **Settings → Refresh rate**, choose **Auto** to let the headset decide, or pick
a rate supported by your headset. Quest 3 typically offers 72, 80, 90 and 120 Hz.
The game remembers your selection. The headset can override the request, and
the game's frame rate can be lower than the display rate.

## Drum setup

Press **X** before starting a song. Aim either controller at **+** or **−**
and squeeze its trigger. **Player height** raises or lowers your view and hands
together. **Drum height** moves only the drum. Increase **Drum distance** to
move it farther away.

Each position setting ranges from −200 to +200 cm. Stick angle ranges from
−90° to +90°. Tap for 1 cm or 1°. Hold the trigger or thumbstick to move faster.

![Drum setup with separate drum and player height controls](screenshots/pitch.png)

**A** saves, **B** cancels and **X** resets the selected row. The two apps
save settings separately. Setup blocks strikes and menu input while the song
keeps playing.

### Acceptance checklist

Run these checks on a headset in each build.

- [ ] Aim with either hand. Confirm one change per tap, including on unselected
  rows. Hold a height or distance button until it speeds up, then aim away to
  stop. Check the three footer buttons and that hits follow the drum.

- [ ] At 0°, both sticks match their original orientation. Check −90°, +90°
  and intermediate angles. Each adjustment changes pitch by 1° without wrapping
  at the limits. Both hands tilt in the same direction.
- [ ] With each hand at neutral and both limits, strike the upper and lower
  head and both sides of the rim. Reach the tip past the far edge and hit
  the rim with the shaft. Check for a single Ka and a flash at the contact.
  Missing with the entire striking half should produce no hit.
- [ ] Hold a tip against the drum. Confirm no repeat hit until it rises at least
  2.5 cm and strikes again. Check that each hand rearms independently.
- [ ] Move the preview through the drum, reset, apply and cancel in separate
  trials. Confirm no unintended hits, feedback or gameplay actions during
  adjustment or on exit, including when a tip starts below the surface.
- [ ] Apply a nonzero angle, recenter with Y and restart the app. Verify the
  angle and tip alignment persist. Cancel a different preview and confirm the
  saved angle remains. Reset, apply and restart to verify 0° persists.

### Numerical regression fixtures

These are synthetic checks, not headset results. Use a right-handed frame in
millimeters, +X right, +Y up and −Z forward. The grip is the pivot; the
rotation below is the tracked controller aim orientation. Neutral extends
along local −Z. Positive pitch rotates about local +X before applying aim.

For grip position `G`, grip rotation `R` and pitch `p` in degrees, the expected
world-space tip is `G + R × (0, 340 sin(p), −340 cos(p))`. Convert degrees to
radians for trigonometric APIs that require them. With an identity grip
rotation and the grip at the origin, expect:

| Requested pitch | Effective pitch | Tip (X, Y, Z), mm |
| --- | --- | --- |
| −91° adjustment | −90° | (0, −340, 0) |
| −30° | −30° | (0, −170, −294.449) |
| −1° | −1° | (0, −5.934, −339.948) |
| 0° | 0° | (0, 0, −340) |
| +1° | +1° | (0, 5.934, −339.948) |
| +30° | +30° | (0, 170, −294.449) |
| +91° adjustment | +90° | (0, 340, 0) |
| Reset from either limit | 0° | (0, 0, −340) |

For every pose, compare the rendered endpoint and collision tip in the same
world frame. Require each coordinate to match the expected value and the other
endpoint within **0.01 mm**, and the grip-to-tip length to equal **340 mm**
within **0.01 mm**. These tolerances apply to synthetic poses, not tracking
noise or the rearming decision.

#### Rotated grips and independent hands

Use right-handed rotations and a shared +30° pitch. Evaluate both hands in
the same update:

| Hand | Grip (X, Y, Z), mm | Grip rotation | Expected world tip (X, Y, Z), mm |
| --- | --- | --- | --- |
| Left | (−200, 100, 0) | +90° about Y | (−494.449, 270, 0) |
| Right | (200, 100, 0) | +90° about Z | (30, 100, −294.449) |

The rolled right grip turns the local upward offset toward world −X, not
world +Y. Move only the left grip by +10 mm along X: only its tip X should
increase by 10 mm. Swap the poses between hands and repeat to detect shared
pose state or unintended mirroring.

#### Rearming and calibration transitions

Use a horizontal test surface at Y = 0 with the tip centered over a valid
strike region. Start each trial immediately after a registered hit, with that
hand disarmed. Supply the exact signed tip heights below, then move downward
through the surface to −1 mm. Repeat for each hand and for head and rim.

| Lift height | Expected armed state after lift | New hits on downward crossing |
| --- | --- | --- |
| 24.9 mm | Disarmed | 0 |
| 25.0 mm | Armed | 1 |
| 25.1 mm | Armed | 1 |

Holding the tip below the surface must not repeat a hit. Lift only one hand
to 25 mm while the other remains at 24.9 mm, then cross with both: only the
rearmed hand should register. Reverse hands and repeat.

#### Calibration suppression and first genuine strike

Run separate trials with stationary, identity-oriented grips at Y = 0 over
valid strike regions. At +5°, each tip is +29.633 mm above the surface,
exceeding the 25 mm rearming threshold. At −1°, it is −5.934 mm below it.
Keep the grips stationary throughout calibration and exit.

- **Armed entry:** Start with +5° saved and both hands confirmed armed before
  entering calibration. Preview down to −1° in 1° steps, then Apply. The
  downward crossing must not consume an armed strike or generate a hit.
- **Disarmed entry:** Start disarmed at −1°. Preview +5°, hold for an update,
  then preview −1° and Apply. The elevated preview must not rearm either hand.
- **Cancel:** Start with −1° saved. Preview +5° and hold for an update, then
  Cancel directly from that elevated preview. Restoring −1° crosses the
  surface on exit and must not generate a hit.
- **Reset:** Preview +5°, Reset to 0° and Apply. Confirm the neutral fixture
  is restored. Check the saved angle after restart for each exit path.

Require zero strikes, gameplay inputs, hit sounds, flashes and hit vibrations
throughout calibration, exit and the first stationary gameplay update. Both
hands must exit disarmed with previous tip motion discarded.

Immediately after each exit, before restarting and **without registering a
setup hit**, continue the same trial using physical grip motion at the fixed
restored or applied pitch:

1. Lift both tips to 24.9 mm and lower them to −1 mm. Expect zero hits.
2. Lift the left tip to exactly 25.0 mm and the right to 24.9 mm. Confirm only
   the left hand rearms. Lower both to −1 mm: expect exactly one left-hand
   strike and none from the right. Holding both below the surface adds no hits.
3. Repeat the complete calibration trial with hands reversed. Repeat with
   25.1 mm for the qualifying lift and test both head and rim regions.

## Host checks

```sh
cmake -S Quest -B Quest/build/host
cmake --build Quest/build/host
ctest --test-dir Quest/build/host --output-on-failure
```

The managed startup checks run without external game assets.

```sh
dotnet test OpenTaiko.Tests/OpenTaiko.Tests.csproj --filter FullyQualifiedName~QuestStartupTests
```

To test first launch from a built game APK, including Lua validation and all six starter charts, run

```sh
QUEST_APK="$PWD/Quest/build/OpenTaiko-VR.apk" dotnet test OpenTaiko.Tests/OpenTaiko.Tests.csproj
```

The full managed suite also reads the upstream English language file, nameplate
pack and Open-World Memories note and judge sheets. Use the matching [upstream data](https://github.com/0auBSQ/OpenTaiko/tree/332fe3e4163e90e0273cb876fcaa0b7e3bda7c3f/OpenTaiko)
for desktop tests. The Quest setup script only fetches the language files and
databases from that checkout.

## Sources

The rooftop uses Charlotte Baglioni’s [Tatami Mat](https://polyhaven.com/a/tatami_mat)
from Poly Haven under [CC0](https://polyhaven.com/license), repeated every 1.8 m.
The [1K diffuse map](https://dl.polyhaven.org/file/ph-assets/Textures/jpg/1k/tatami_mat/tatami_mat_diff_1k.jpg)
has SHA-256 `0e2b114ffed34f6235c8a4d58fd2488f117a64484ffa3acffdc24390f07be2a9`.
OpenXR setup, rendering helpers, glyph generation and packaging are adapted
from the sibling USC VR Quest project under its [MIT license](USC-LICENSE.md).
