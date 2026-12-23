"""Reject an incomplete full-game package before handing it to the player."""

from hashlib import sha256
from pathlib import Path
from struct import unpack_from
import sys
from zipfile import ZipFile, ZIP_DEFLATED


def verify(apk, expected):
    entry = apk.getinfo(expected)
    if not entry.file_size:
        raise SystemExit(f"Empty file in Quest APK: {expected}")


def compare(apk, name, source):
    if apk.read(name) != Path(source).read_bytes():
        raise SystemExit(f"Stale file in Quest APK: {name}")


def verify_library(apk, name):
    # zipalign checks the APK container. Each arm64 ELF load segment must
    # also be mappable on a 16 KB kernel, including .NET's assembly wrappers.
    with apk.open(name) as lib:
        header = lib.read(64)
        if header[:6] != b"\x7fELF\x02\x01" or unpack_from("<H", header, 18)[0] != 183:
            raise SystemExit(f"Expected an arm64 ELF library: {name}")
        offset, = unpack_from("<Q", header, 32)
        stride, count = unpack_from("<HH", header, 54)
        lib.seek(offset)
        loads = 0
        for _ in range(count):
            kind, _, file_offset, address, _, _, _, alignment = unpack_from("<II6Q", lib.read(stride))
            if kind == 1:  # PT_LOAD
                loads += 1
                if alignment < 16384 or (address - file_offset) % 16384:
                    raise SystemExit(f"Not aligned for 16 KB pages: {name}")
        if not loads:
            raise SystemExit(f"No loadable segments in {name}")


with ZipFile(sys.argv[1]) as apk:
    if len(apk.namelist()) != len(set(apk.namelist())):
        raise SystemExit("Duplicate APK entries")
    for name in apk.namelist():
        if name.startswith("lib/") and name.endswith(".so"):
            if Path(name).name in {"libSDL2-2.0.so", "libSDL2.so", "libmain.so", "libhidapi.so"}:
                raise SystemExit(f"Unexpected SDL window backend in Quest APK: {name}")
            verify_library(apk, name)
    # Existing data directories survive prepare-game.sh. Do not ship an
    # edited save, extra files, or stale vendor binaries and notices.
    pinned = set()
    for line in Path("game-inputs.sha256").read_text().splitlines():
        digest, name = line.split("  ", 1)
        if sha256(apk.read(name)).hexdigest() != digest:
            raise SystemExit(f"Unexpected game input: {name}")
        pinned.add(name)
    pinned.update("assets/licenses/Android/" + p.name for p in Path("licenses/game").glob("*.txt"))
    prefixes = ("assets/Lang/", "assets/Databases/", "assets/__init__/",
                "assets/licenses/Android/", "lib/arm64-v8a/libbass")
    for name in apk.namelist():
        if name.startswith(prefixes) and name not in pinned:
            raise SystemExit(f"Unrecognized game input: {name}")
    index = set(apk.read("assets/assets_index.txt").decode("utf-8-sig").splitlines())
    required = {"__init__/Saves.db3", "CharaScript.lua", "Lang/en/lang.json",
                "Databases/SongUnlockables.db3", "System/Matsuri/SkinConfig.ini",
                "System/Matsuri/Modules/Stages/_boot/Script.lua",
                "System/Matsuri/Modules/Stages/_title/Script.lua",
                "System/Matsuri/Modules/Stages/songs/Script.lua",
                "System/Matsuri/Modules/ROActivities/config_ui/Script.lua",
                "System/Matsuri/Modules/ROActivities/results_regular/Script.lua",
                "System/Matsuri/Graphics/5_Game/Notes Skin (Taiko)/1/Notes.png",
                "System/Matsuri/Graphics/5_Game/Judges Skin/1/Judge.png",
                "System/Matsuri/Graphics/5_Game/Judges Skin/1/Definition.json",
                "System/Matsuri/Graphics/5_Game/Notes Skin (Taiko)/1/Hit/Explosion.png",
                "System/Matsuri/Graphics/5_Game/5_Background/Normal/Up/Harbor/Script.lua",
                "System/Matsuri/Modules/Transitions/song_loading/Script.lua",
                "System/Matsuri/Modules/Lib/harbor.lua",
                "System/Matsuri/Modules/Lib/songsearch.lua",
                "System/Matsuri/Modules/Lib/localscores.lua",
                "System/Matsuri/Modules/Lib/levels.lua",
                "System/Matsuri/Modules/ROActivities/popup_menu/Script.lua",
                "System/Matsuri/Modules/ROActivities/note_speed/Script.lua",
                "System/Matsuri/Modules/Transitions/default/Script.lua",
                "Global/HitSounds/Matsuri/dong.ogg", "Global/HitSounds/Matsuri/ka.ogg"}
    required.update(f"System/Matsuri/Graphics/{sprite}.png" for sprite in
                    ("Gauge", "Crate", "Record", "Heart", "Focus", "Row", "Panel", "1_Title/Background"))
    required.add("System/Matsuri/RussoOne-Regular.ttf")
    missing = required - index
    if missing:
        raise SystemExit(f"Missing game data in asset index: {sorted(missing)}")
    # Inspect both the actual ZIP and the extraction list. Incremental builds
    # can retain assets removed from the project file.
    root = Path("Skin")
    authored = {p.relative_to(root).as_posix() for p in root.rglob("*") if p.is_file()}
    for name in authored:
        if not name.startswith(("System/Matsuri/", "Global/HitSounds/Matsuri/",
                                "Global/Characters/Matsuri/", "Global/PuchiChara/Matsuri/")):
            raise SystemExit(f"Unexpected skin source: {name}")
    packed = [entry[7:] for entry in apk.namelist() if entry.startswith(("assets/System/", "assets/Global/"))]
    indexed = {name for name in index if name.startswith(("System/", "Global/"))}
    if len(packed) != len(authored) or set(packed) != authored or indexed != authored:
        raise SystemExit(f"Skin mismatch: {sorted((set(packed) ^ authored) | (indexed ^ authored))}")
    for name in authored:
        compare(apk, "assets/" + name, root / name)
    for name in required:
        verify(apk, "assets/" + name)
    for name in index:
        apk.getinfo("assets/" + name)
    for name in ("_OpenTaiko.Android.dll", "_OpenTaiko.dll", "_FDK.dll", "_Silk.NET.Windowing.Sdl.dll", "lua54", "lmdb",
                 "e_sqlite3", "SkiaSharp", "HarfBuzzSharp", "bass", "bassmix", "bass_fx",
                 "avcodec", "avformat", "avutil", "swscale", "swresample"):
        verify(apk, f"lib/arm64-v8a/lib{name}.so")
    for name in ("libtaikoxr.so", "libopenxr_loader.so"):
        compare(apk, "lib/arm64-v8a/" + name, "build/lib/arm64-v8a/" + name)
    compare(apk, "assets/songs.zip", "build/songs.zip")
    with ZipFile("build/FFmpeg-source.zip") as source:
        for name in ("build-ffmpeg.sh", "SHA256SUMS", "ffmpeg-5.1.11.tar.xz"):
            if source.read(name) != (Path("build/ffmpeg") / name).read_bytes():
                raise SystemExit(f"Stale FFmpeg source package: {name}")
    native = Path("build/ffmpeg/arm64-v8a")
    if {p.name for p in native.glob("*.so")} != {f"lib{lib}.so" for lib in
            ("avcodec", "avformat", "avutil", "swscale", "swresample")}:
        raise SystemExit("Unexpected FFmpeg libraries")
    for file in native.glob("*.so"):
        compare(apk, "lib/arm64-v8a/" + file.name, file)
    for name in ("bass", "bassmix", "bass_fx"):
        file = f"lib{name}.so"
        compare(apk, "lib/arm64-v8a/" + file, Path("../OpenTaiko.Android/jniLibs/arm64-v8a") / file)
    for file in Path("../OpenTaiko/Licenses").rglob("*"):
        if file.is_file():
            compare(apk, "assets/licenses/" + file.relative_to("../OpenTaiko/Licenses").as_posix(), file)
    for file in [*Path("build/game-licenses").glob("*.txt"), *Path("licenses/game").glob("*.txt")]:
        compare(apk, "assets/licenses/Android/" + file.name, file)
    for file in Path(sys.argv[2]).rglob("*"):
        if file.is_file():
            compare(apk, "assets/" + file.relative_to(sys.argv[2]).as_posix(), file)
    # Include the actual managed sources compiled into this APK, including both
    # platform patches. Avoid bin/, obj/ and files unrelated to the binding.
    binding = Path("../third_party/FFmpeg.AutoGen")
    files = [binding / "FFmpeg.AutoGen.csproj", binding / "README.md",
             Path("../OpenTaiko/Licenses/FFmpeg.AutoGen.txt"),
             Path("licenses/game/GPL-3.0.txt"), Path("licenses/game/FFmpeg-LGPL-2.1.txt"),
             Path("build-ffmpeg.sh"), *binding.glob("*.patch"), *binding.joinpath("upstream").rglob("*.cs")]
    if not (binding / "upstream/FFmpeg.cs").is_file():
        raise SystemExit("Missing source for FFmpeg.AutoGen")
    companion = Path("build/FFmpeg-source.zip")
    temp = companion.with_suffix(".tmp")
    with ZipFile(temp, "w", ZIP_DEFLATED) as package:
        for name in ("build-ffmpeg.sh", "SHA256SUMS", "ffmpeg-5.1.11.tar.xz"):
            package.write(Path("build/ffmpeg") / name, name)
        for file in sorted(files):
            package.write(file, file.resolve().relative_to(Path("..").resolve()).as_posix())
    temp.replace(companion)
    print(f"Verified {len(index)} indexed paths, game libraries, starter songs and VR assets.")
