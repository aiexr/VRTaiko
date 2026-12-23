# OpenTaiko for Android phones

**Building VRTaiko?** Follow the [Quest build guide](../Quest/README.md#build-the-game). The Windows script below builds the touchscreen app (`com.opentaiko.OpenTaiko`), which has its own data directory.

## Build on Windows

Install the .NET 10 SDK, Android SDK and JDK 17. The phone build also needs the original [OpenTaiko game data](https://github.com/0auBSQ/OpenTaiko/tree/332fe3e4163e90e0273cb876fcaa0b7e3bda7c3f/OpenTaiko), including the desktop skin. This checkout omits those assets. See the [Android project](OpenTaiko.Android.csproj) for the directories it packages.

Run these commands from the repository root in PowerShell.

```powershell
dotnet workload install android
powershell -ExecutionPolicy Bypass -File OpenTaiko.Android/scripts/build.ps1
```

The [script](scripts/build.ps1) builds a debug APK by default. Use `-Release` for a release build, `-Install` to deploy to a connected device or `-Run` to install and launch. Pass `-AndroidSdk` and `-JavaSdk` with the SDK paths if detection fails. The phone build targets ARM64 and x86-64.

## Songs

On first launch, the phone app offers to download the OpenTaiko soundtrack. Choose **Not now** to decide next time or **Never** to dismiss the prompt. You can also copy your songs over USB to `Android/data/com.opentaiko.OpenTaiko/files/Songs/`.

For a local test library, pass `-SongsPath` with the path to the folder. The default is an `OpenTaiko-Soundtrack` checkout next to this repository.

- `-BundleSongs` packages up to about 1.8 GB as `songs.zip`. The app extracts it on first launch and keeps existing files. Use `-Clean` when changing the library to rebuild the cached archive.
- `-Install -PushSongs` copies the folder over adb after installation. This works for larger libraries if the device allows shell access to `Android/data`.

## Build failures

- **Missing native libraries.** The script fetches [BASS](scripts/download-bass.ps1), [FFmpeg 5.1.2](scripts/download-ffmpeg.ps1) and the [patched FFmpeg.AutoGen binding](scripts/fetch-ffmpeg-autogen.ps1) when missing. Manual builds need `-p:UseVendoredFFmpeg=true`.
- **Crash during skin loading.** Pass `-p:Optimize=false` to release builds so it applies to FDK and OpenTaiko too. Optimized assemblies triggered a Mono interpreter assertion at `interp.c:3847` on the emulator.
- **“No assemblies found.”** Keep `EmbedAssembliesIntoApk=true` so a debug APK works when installed by hand.

## Phone host

[MainActivity](MainActivity.cs) runs the game and Lua on the render thread. [AndroidGLContext](AndroidGLContext.cs) keeps the OpenGL ES 3 context alive on a pbuffer while the app is in the background. The host pauses gameplay and audio when the activity loses focus.

[Touch input](CInputKeyboard_Android.cs) maps the drumhead, rim and menu controls to keyboard events. [AssetExtractor](AssetExtractor.cs) unpacks game data to the app’s external files directory. BASS uses the device’s sample rate and buffer size.
