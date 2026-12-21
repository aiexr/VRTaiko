"""Reject an incomplete full-game package before handing it to the player."""

from pathlib import Path
import sys
from zipfile import ZipFile


def verify(apk, expected):
    entry = apk.getinfo(expected)
    if not entry.file_size:
        raise SystemExit(f"Empty file in Quest APK: {expected}")


def compare(apk, name, source):
    if apk.read(name) != Path(source).read_bytes():
        raise SystemExit(f"Stale file in Quest APK: {name}")


with ZipFile(sys.argv[1]) as apk:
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
                "System/Matsuri/Modules/ROActivities/popup_menu/Script.lua",
                "System/Matsuri/Modules/ROActivities/note_speed/Script.lua",
                "System/Matsuri/Modules/Transitions/default/Script.lua",
                "Global/HitSounds/Matsuri/dong.ogg", "Global/HitSounds/Matsuri/ka.ogg"}
    required.update(f"System/Matsuri/Graphics/{sprite}.png" for sprite in
                    ("Gauge", "Focus", "Row", "Panel", "1_Title/Background"))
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
    for name in ("_OpenTaiko.Android.dll", "_OpenTaiko.dll", "_FDK.dll", "lua54", "lmdb",
                 "e_sqlite3", "SkiaSharp", "HarfBuzzSharp", "bass", "bassmix", "bass_fx",
                 "avcodec", "avformat", "avutil", "swscale", "swresample"):
        verify(apk, f"lib/arm64-v8a/lib{name}.so")
    for name in ("libtaikoxr.so", "libopenxr_loader.so"):
        compare(apk, "lib/arm64-v8a/" + name, "build/lib/arm64-v8a/" + name)
    compare(apk, "assets/songs.zip", "build/songs.zip")
    for file in Path("build/game-licenses").glob("*.txt"):
        compare(apk, "assets/licenses/Android/" + file.name, file)
    for file in Path(sys.argv[2]).rglob("*"):
        if file.is_file():
            compare(apk, "assets/" + file.relative_to(sys.argv[2]).as_posix(), file)
    print(f"Verified {len(index)} indexed paths, game libraries, starter songs and VR assets.")
