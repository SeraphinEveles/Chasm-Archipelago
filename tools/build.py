"""Writes dist/chasm.apworld, and dist/ChasmAP-mod.zip if dist/ChasmAP.exe was built and 0Harmony.dll is given.

Usage: python tools/build.py [path to 0Harmony.dll]
"""
import json
import sys
import zipfile
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
DIST = ROOT / "dist"
DIST.mkdir(exist_ok=True)

with zipfile.ZipFile(DIST / "chasm.apworld", "w", zipfile.ZIP_DEFLATED) as out:
    for path in sorted((ROOT / "chasm").rglob("*")):
        if path.is_dir() or "__pycache__" in path.parts:
            continue
        data = path.read_bytes()
        if path.name == "archipelago.json":  # these two are what the Launcher's own build tool adds
            manifest = json.loads(data) | {"version": 7, "compatible_version": 7}
            data = json.dumps(manifest, indent=2).encode()
        out.writestr(path.relative_to(ROOT).as_posix(), data)
print("dist/chasm.apworld")

exe = DIST / "ChasmAP.exe"
if len(sys.argv) > 1 and exe.exists():
    with zipfile.ZipFile(DIST / "ChasmAP-mod.zip", "w", zipfile.ZIP_DEFLATED) as out:
        out.write(exe, exe.name)
        out.write(sys.argv[1], "0Harmony.dll")
        out.write(ROOT / "mod" / "LICENSE-Harmony.txt", "LICENSE-Harmony.txt")
    print("dist/ChasmAP-mod.zip")
