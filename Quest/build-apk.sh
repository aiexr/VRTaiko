#!/usr/bin/env bash
# Build OpenTaiko by default. Only the separate practice app uses NativeActivity alone.
set -euo pipefail
practice=false
if [[ ${1:-} == --practice ]]; then practice=true; shift; fi
if (( $# > 1 )); then
    echo "Usage: $0 [--practice] [--debug|--release]" >&2
    exit 1
fi
mode=${1:---debug}
case "$mode" in
    --debug) output=OpenTaiko-Practice.apk ;;
    --release)
        : "${QUEST_KEYSTORE:?Set an absolute release keystore path}" "${QUEST_KEY_ALIAS:?Set the release key alias}"
        [[ "$QUEST_KEYSTORE" = /* && -f "$QUEST_KEYSTORE" && "$QUEST_KEY_ALIAS" != androiddebugkey ]] ||
            { echo "Expected a release keystore and non-debug alias" >&2; exit 1; }
        output=OpenTaiko-Practice-release.apk ;;
    *) echo "Expected --debug or --release" >&2; exit 1 ;;
esac
cd "$(dirname "$0")"
sdk=${ANDROID_HOME:-${ANDROID_SDK_ROOT:-$HOME/Library/Android/sdk}}
ndk=${ANDROID_NDK_HOME:-$sdk/ndk/28.2.13676358}
tools="$sdk/build-tools/35.0.0"
export PATH="$sdk/cmake/3.22.1/bin:$PATH"
version=1.1.49
aar="build/openxr-$version.aar"
mkdir -p build/{xr,lib/arm64-v8a}
stage=$(mktemp -d "$PWD/build/package.XXXXXX")
trap 'rm -rf "$stage"' EXIT
mkdir -p "$stage/assets/licenses"
if [[ ! -f "$aar" ]]; then
    curl -fLsS "https://repo.maven.apache.org/maven2/org/khronos/openxr/openxr_loader_for_android/$version/openxr_loader_for_android-$version.aar" -o "$aar.tmp"
    mv "$aar.tmp" "$aar"
fi
echo "9a731db8a21bfc5c4be47c8862a508a2e4db3d7167062dc65683cedf7563f0cd  $aar" | shasum -a 256 -c -
unzip -qo "$aar" 'jni/arm64-v8a/*' 'prefab/modules/headers/*' 'META-INF/LICENSE' -d build/xr

cmake -S . -B build/android -G Ninja -DCMAKE_BUILD_TYPE=Release \
    -DCMAKE_TOOLCHAIN_FILE="$ndk/build/cmake/android.toolchain.cmake" \
    -DANDROID_ABI=arm64-v8a -DANDROID_PLATFORM=android-32 -DANDROID_STL=c++_static \
    -DXR_DIR="$PWD/build/xr"
cmake --build build/android
cp build/xr/jni/arm64-v8a/libopenxr_loader.so build/lib/arm64-v8a/
"$ndk"/toolchains/llvm/prebuilt/*/bin/llvm-strip --strip-unneeded \
    -o build/lib/arm64-v8a/libtaikoxr.so build/android/libtaikoxr.so
assets="$stage/assets"
notices="$assets/licenses"
java -Djava.awt.headless=true FontAtlas.java "$assets/type.bin" Skin/System/Matsuri/RussoOne-Regular.ttf
echo "0e2b114ffed34f6235c8a4d58fd2488f117a64484ffa3acffdc24390f07be2a9  tatami_mat_diff_1k.jpg" | shasum -a 256 -c -
cp tatami_mat_diff_1k.jpg "$assets/"
cp NOTICES.txt licenses/{RussoOne-OFL,Apache-2.0,JsonCpp,jnipp,android-jni-wrappers,native_app_glue}.txt "$notices/"
cp USC-LICENSE.md "$notices/USC.txt"
cp ../LICENSE "$notices/OpenTaiko.txt"
cp ../OpenTaiko/Licenses/mplus-fonts_E.txt "$notices/"
cmp licenses/Apache-2.0.txt build/xr/META-INF/LICENSE
cmp licenses/native_app_glue.txt "$ndk/sources/android/native_app_glue/NOTICE"
for name in NOTICE NOTICE.toolchain; do
    gzip -dc "licenses/$name.gz" | cmp - "$ndk/$name"
    cp "$ndk/$name" "$notices/"
done
if [[ "$practice" == false ]]; then
    skin="Skin/System/Matsuri"
    [[ -s build/FFmpeg-source.zip ]] || { echo "Run Quest/prepare-game.sh first." >&2; exit 1; }
    cmp build-ffmpeg.sh build/ffmpeg/build-ffmpeg.sh
    (cd build/ffmpeg && shasum -a 256 -c SHA256SUMS)
    for file in "$skin/SkinConfig.ini" "$skin"/Modules/Stages/{_boot,_title}/Script.lua \
        ../OpenTaiko/Lang/en/lang.json ../OpenTaiko/Databases/SongUnlockables.db3 \
        ../OpenTaiko.Android/jniLibs/arm64-v8a/lib{bass,bass_fx,bassmix}.so \
        build/game-licenses/{bass,bassmix,bass_fx}.txt build/game-licenses/bass_fx24-android.zip; do
        [[ -s "$file" ]] || { echo "Missing $file. Run Quest/prepare-game.sh first." >&2; exit 1; }
    done
    mkdir -p build/assets
    cp -R "$assets/." build/assets/
    python3 rooftop.py "$stage/songs.zip"
    mv "$stage/songs.zip" build/songs.zip
    host=../OpenTaiko.Android
    if [[ -z ${JAVA_HOME:-} && -x /usr/libexec/java_home ]]; then
        JAVA_HOME=$(/usr/libexec/java_home)
    fi
    : "${JAVA_HOME:?Set JAVA_HOME to the JDK directory}"
    config=Debug
    extra=(-p:AndroidUseAssemblyStore=false)
    if [[ "$mode" == --release ]]; then
        config=Release
        # Regenerate the Java activity and its native callbacks together. An incremental
        # release can keep the Java stubs but drop their exports from libxamarin-app.
        extra=(--no-incremental -p:Optimize=false -p:DebugSymbols=false -p:DebugType=None -p:AndroidUseAssemblyStore=false)
    fi
    dotnet build "$host/OpenTaiko.Android.csproj" -c "$config" -r android-arm64 "${extra[@]}" \
        -p:Quest=true -p:UseVendoredFFmpeg=true -p:AndroidSdkDirectory="$sdk" \
        "-p:JavaSdkDirectory=$JAVA_HOME"
    base="$host/bin/$config/net10.0-android/android-arm64/dev.opentaiko.quest"
    apk="$base-Signed.apk"
    output=OpenTaiko-VR.apk
    if [[ "$mode" == --release ]]; then
        output=OpenTaiko-VR-release.apk
        apk="$stage/signed.apk"
        "$tools/zipalign" -f -P 16 4 "$base.apk" "$stage/aligned.apk"
        "$tools/apksigner" sign --ks "$QUEST_KEYSTORE" --ks-key-alias "$QUEST_KEY_ALIAS" --out "$apk" "$stage/aligned.apk"
        "$tools/zipalign" -c -P 16 4 "$apk"
    fi
    "$tools/apksigner" verify --verbose --print-certs "$apk" > "$stage/certificate"
    "$tools/zipalign" -c 4 "$apk"
    "$tools/aapt2" dump badging "$apk" > "$stage/badging"
    grep -q "^package: name='dev.opentaiko.quest'" "$stage/badging"
    grep -q "^launchable-activity: .*label='VRTaiko'" "$stage/badging"
    if [[ "$mode" == --release ]]; then
        activity=$(sed -n "s/^launchable-activity: name='\([^']*\)'.*/\1/p" "$stage/badging")
        unzip -p "$apk" lib/arm64-v8a/libxamarin-app.so > "$stage/libxamarin-app.so"
        "$ndk"/toolchains/llvm/prebuilt/*/bin/llvm-nm -D --defined-only --just-symbol-name \
            "$stage/libxamarin-app.so" > "$stage/exports"
        if ! grep -Fxq "Java_${activity//./_}_n_1onCreate" "$stage/exports"; then
            echo "Missing Android startup callback for $activity in the release APK" >&2
            exit 1
        fi
        if grep -qi 'CN=Android Debug' "$stage/certificate" || grep -q 'application-debuggable' "$stage/badging"; then
            echo "Refusing a debug certificate or debuggable manifest" >&2
            exit 1
        fi
        if grep -Eq "uses-permission: name='android.permission.(INTERNET|BLUETOOTH|READ_EXTERNAL_STORAGE|WRITE_EXTERNAL_STORAGE|ACCESS_NETWORK_STATE)'" "$stage/badging"; then
            echo "Unexpected network, Bluetooth or storage permission" >&2
            exit 1
        fi
        grep 'certificate SHA-256 digest' "$stage/certificate"
    fi
    python3 verify-game.py "$apk" "$assets"
    cp "$apk" "$stage/$output"
    mv "$stage/$output" build/
    echo "$config game APK verified: $PWD/build/$output"
    exit 0
fi
"$tools/aapt2" compile --dir res -o "$stage/resources.zip"
"$tools/aapt2" link -I "$sdk/platforms/android-36/android.jar" --manifest AndroidManifest.xml \
    -A "$assets" -o "$stage/base.apk" "$stage/resources.zip"
(cd build && zip -q "$stage/base.apk" lib/arm64-v8a/{libopenxr_loader,libtaikoxr}.so)
"$tools/zipalign" -P 16 -f 4 "$stage/base.apk" "$stage/aligned.apk"
if [[ "$mode" == --release ]]; then
    # apksigner prompts for passwords. Never pass release passwords in arguments.
    signing=(--ks "$QUEST_KEYSTORE" --ks-key-alias "$QUEST_KEY_ALIAS")
else
    key="${HOME}/.android/debug.keystore"
    if [[ ! -f "$key" ]]; then
        key="$PWD/build/test.keystore"
        if [[ ! -f "$key" ]]; then
            keytool -genkeypair -keystore "$key" -alias androiddebugkey -storepass android \
                -keypass android -keyalg RSA -validity 10000 -dname "CN=Android Debug"
        fi
    fi
    signing=(--ks "$key" --ks-key-alias androiddebugkey --ks-pass pass:android)
fi
apk="$stage/$output"
"$tools/apksigner" sign "${signing[@]}" --out "$apk" "$stage/aligned.apk"
"$tools/apksigner" verify --verbose --print-certs "$apk" > "$stage/certificate"
if [[ "$mode" == --release ]] && grep -qi 'CN=Android Debug' "$stage/certificate"; then
    echo "Refusing a debug certificate for release" >&2
    exit 1
fi
"$tools/zipalign" -c -P 16 4 "$apk"
unzip -q "$apk" 'assets/*' -d "$stage/verified"
diff -r "$assets" "$stage/verified/assets"
mv "$apk" "build/$output"
if [[ -f "$apk.idsig" ]]; then mv "$apk.idsig" "build/$output.idsig"; fi
echo "$mode APK verified: $PWD/build/$output"
