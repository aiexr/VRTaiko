#!/usr/bin/env bash
# Build the five Quest playback libraries from the source shipped alongside the APK.
set -euo pipefail
cd "$(dirname "$0")"
sdk=${ANDROID_HOME:-${ANDROID_SDK_ROOT:-$HOME/Library/Android/sdk}}
ndk=${ANDROID_NDK_HOME:-$sdk/ndk/28.2.13676358}
export PATH="$ndk/toolchains/llvm/prebuilt/darwin-x86_64/bin:$PATH"
command -v aarch64-linux-android32-clang >/dev/null || { echo "Install Android NDK 28.2.13676358 for macOS" >&2; exit 1; }
archive=ffmpeg-5.1.11.tar.xz
digest=e64f1d22416723f672da97db6f962d04e778f1826e46992d7ae10314d09ec999
mkdir -p build/ffmpeg
cp build-ffmpeg.sh build/ffmpeg/
cd build/ffmpeg
if [[ ! -f "$archive" ]]; then
    curl -fsSL "https://ffmpeg.org/releases/$archive" -o "$archive.tmp"
    echo "$digest  $archive.tmp" | shasum -a 256 -c -
    mv "$archive.tmp" "$archive"
fi
echo "$digest  $archive" | shasum -a 256 -c -
work=$(mktemp -d "$PWD/compile.XXXXXX")
trap 'rm -rf "$work"' EXIT
tar xf "$archive" --strip-components=1 -C "$work"
(
    cd "$work"
    ./configure --target-os=android --arch=aarch64 --enable-cross-compile \
        --cc=aarch64-linux-android32-clang --cxx=aarch64-linux-android32-clang++ \
        --ar=llvm-ar --nm=llvm-nm --ranlib=llvm-ranlib --strip=llvm-strip \
        --disable-autodetect --disable-network --disable-debug --disable-doc \
        --disable-static --enable-shared --enable-pic --enable-zlib --disable-programs \
        --disable-avdevice --disable-avfilter --disable-postproc --disable-muxers \
        --disable-encoders --disable-devices --disable-protocols --enable-protocol=file \
        --extra-ldflags=-Wl,-z,max-page-size=16384
    grep -q '^#define FFMPEG_LICENSE "LGPL version 2.1 or later"' config.h
    make -j"${JOBS:-6}"
)
mkdir -p arm64-v8a
for lib in avutil swresample swscale avcodec avformat; do
    llvm-strip --strip-unneeded "$work/lib$lib/lib$lib.so" -o "arm64-v8a/lib$lib.so"
done
cmp "$work/COPYING.LGPLv2.1" ../../licenses/game/FFmpeg-LGPL-2.1.txt
cmp "$work/COPYING.GPLv3" ../../licenses/game/GPL-3.0.txt
shasum -a 256 arm64-v8a/*.so build-ffmpeg.sh "$archive" > SHA256SUMS
zip -q -j "$work/FFmpeg-source.zip" "$archive" build-ffmpeg.sh SHA256SUMS ../../licenses/game/FFmpeg-LGPL-2.1.txt
mv "$work/FFmpeg-source.zip" ../FFmpeg-source.zip
