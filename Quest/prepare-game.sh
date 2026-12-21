#!/usr/bin/env bash
# Local game build inputs only. Do not commit the data, libraries or resulting APK.
set -euo pipefail
cd "$(dirname "$0")/.."
mkdir -p Quest/build
tmp=$(mktemp -d "$PWD/Quest/build/dependencies.XXXXXX")
trap 'rm -rf "$tmp"' EXIT
revision=332fe3e4163e90e0273cb876fcaa0b7e3bda7c3f
dirs=(OpenTaiko/System OpenTaiko/Global OpenTaiko/Lang OpenTaiko/Databases)
for dir in "${dirs[@]}"; do
    if [[ ! -d "$dir" ]]; then
        git init -q "$tmp/source"
        git -C "$tmp/source" remote add origin https://github.com/0auBSQ/OpenTaiko.git
        git -C "$tmp/source" fetch --depth=1 --filter=blob:none origin "$revision"
        git -C "$tmp/source" checkout "$revision" -- "${dirs[@]}"
        for data in "${dirs[@]}"; do
            if [[ ! -e "$data" ]]; then mv "$tmp/source/$data" "$data"; fi
        done
        break
    fi
done

bash OpenTaiko.iOS/scripts/fetch-ffmpeg-autogen.sh
lib=OpenTaiko.Android/jniLibs/arm64-v8a
mkdir -p "$lib" Quest/build/game-licenses
fetch() {
    curl -fsSL "$1" -o "$tmp/package.zip"
    echo "$2  $tmp/package.zip" | shasum -a 256 -c -
}
bass() {
    fetch "https://www.un4seen.com/files/$1${2}24-android.zip" "$3"
    unzip -jn "$tmp/package.zip" "libs/arm64-v8a/lib$2.so" -d "$lib"
    unzip -jo "$tmp/package.zip" "$2.txt" -d Quest/build/game-licenses
}
bass '' bass 236c9017728a910dfe74e79d36d98ad6784f3558c21e8812cfcbafe9bd0fef41
bass '' bassmix 7bf01ac63c7fbf7d9865ddc7e4ddfb11fa324179bb7baebdf0bdb9ba87410b5c
bass z/0/ bass_fx aad7395619fe8d5683cf0cd2069aef1f3a0913f579d89892fd6bfa6168ac0180
fetch https://repo.maven.apache.org/maven2/org/bytedeco/ffmpeg/5.1.2-1.5.8/ffmpeg-5.1.2-1.5.8-android-arm64.jar \
    45c5d3d71556d19d440d3a98a3d3f6410a6c52f5ffe344dc2f99bf53ac67c986
unzip -jn "$tmp/package.zip" '*/libavcodec.so' '*/libavformat.so' '*/libavutil.so' \
    '*/libswscale.so' '*/libswresample.so' -d "$lib"
