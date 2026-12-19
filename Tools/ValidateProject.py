"""Read-only source checkout checks. Run with Python 3 from any directory."""
import json
import pathlib
import re
import sys

ROOT = pathlib.Path(__file__).resolve().parents[1]
GUID = re.compile(r"guid: ([0-9a-f]{32})")
ASSETS = ROOT / "Assets"
errors = []
known = set()
owners = {}
for meta in ASSETS.rglob("*.meta"):
    match = re.search(r"^guid: ([0-9a-f]{32})", meta.read_text(errors="replace"), re.M)
    if not match:
        errors.append(f"Invalid meta: {meta.relative_to(ROOT)}")
        continue
    guid = match[1]
    if guid in owners:
        errors.append(f"Duplicate GUID: {meta.relative_to(ROOT)} and {owners[guid]}")
    owners[guid] = str(meta.relative_to(ROOT))
    known.add(guid)
    if not pathlib.Path(str(meta)[:-5]).exists():
        errors.append(f"Orphan meta: {meta.relative_to(ROOT)}")

# Registry package sources are optional in a fresh clone, until Unity resolves them.
cache = ROOT / "Library/PackageCache"
for meta in cache.rglob("*.meta") if cache.exists() else []:
    known.update(GUID.findall(meta.read_text(errors="replace")))
for path in ASSETS.rglob("*"):
    if path.name.startswith(".") or path.suffix == ".meta":
        continue
    if not pathlib.Path(str(path) + ".meta").exists():
        errors.append(f"Missing meta: {path.relative_to(ROOT)}")

settings = (ROOT / "ProjectSettings/EditorBuildSettings.asset").read_text()
scenes = re.findall(r"enabled: 1\s+path: (.+)", settings)
for scene in scenes:
    if not (ROOT / scene).is_file():
        errors.append(f"Missing build scene: {scene}")
manifest = json.loads((ROOT / "Packages/manifest.json").read_text())
lock = json.loads((ROOT / "Packages/packages-lock.json").read_text())["dependencies"]
for package, version in manifest["dependencies"].items():
    if package not in lock or lock[package]["version"] != version:
        errors.append(f"Manifest/lock mismatch: {package}")

text_ext = {".unity", ".prefab", ".asset", ".mat", ".controller", ".anim", ".physicsMaterial2D"}
unresolved = []
for path in ASSETS.rglob("*"):
    if not path.is_file() or path.suffix not in text_ext:
        continue
    for guid in set(GUID.findall(path.read_text(errors="replace"))):
        if guid not in known and not guid.startswith("0000000000000000"):
            unresolved.append(f"{path.relative_to(ROOT)}: {guid}")
if cache.exists():
    errors.extend(f"Unresolved asset GUID: {ref}" for ref in unresolved)
elif unresolved:
    print("NOTE: Package GUID validation needs Unity to resolve packages first.")

print("Enabled build scenes:")
for scene in scenes:
    print("  " + scene)
print(f"Asset GUIDs: {len(owners)}; package cache available: {cache.exists()}")
for error in errors:
    print("FAIL " + error)
print(f"SOURCE CHECKS {'FAILED' if errors else 'PASSED'} ({len(errors)} errors)")
print("These checks do not replace Unity import, scene validation, playtests or an Android build.")
sys.exit(bool(errors))
