"""Package and verify one local Fogvale Windows Alpha. No upload or build step."""
import argparse
import hashlib
import json
from pathlib import Path
import re
import stat
import subprocess
import zipfile
from assemblies import discover


DATA = "FogvaleStrategy_Data/"
STREAM = DATA + "StreamingAssets/"
LAUNCH = "Start-Fogvale.cmd"
MANIFEST = "manifest.json"
CMD = (
    '@echo off\r\n'
    'cd /d "%~dp0" || exit /b 1\r\n'
    'start "" ".\\FogvaleStrategy.exe" -force-d3d11 -screen-fullscreen 0 '
    '-screen-width 1440 -screen-height 900 -fvQuality standard %*\r\n'
).encode("ascii")


def check(ok, message):
    if not ok:
        raise ValueError(message)


def git(root, *args):
    return subprocess.check_output(["git", *args], cwd=root).decode("utf-8").strip()


def digest(stream):
    sha = hashlib.sha256()
    for chunk in iter(lambda: stream.read(1024 * 1024), b""):
        sha.update(chunk)
    return sha.hexdigest()


def player_files(folder):
    """Skip Unity's non-shipping trees before descending, never follow links."""
    for entry in sorted(folder.iterdir()):
        name = entry.name.lower()
        if (name.startswith(".") or "backupthisfolder" in name or "burstdebuginformation" in name
                or "dontship" in name or name in {"logs", "temp", "recordings", "crashes"}
                or entry.suffix.lower() in {".pdb", ".mdb", ".log", ".fvr", ".dmp", ".tmp",
                                            ".bak", ".zip", ".meta", ".ilk", ".sym"}):
            continue
        info = entry.lstat()
        check(not stat.S_ISLNK(info.st_mode) and not (getattr(info, "st_file_attributes", 0)
              & stat.FILE_ATTRIBUTE_REPARSE_POINT), "Linked build entry: " + entry.name)
        if stat.S_ISDIR(info.st_mode):
            yield from player_files(entry)
        else:
            check(stat.S_ISREG(info.st_mode), "Invalid build entry: " + entry.name)
            yield entry


def check_assemblies(units, assemblies, files):
    """The player and Unity manifest must ship exactly the declared runtime layers."""
    expected = {u["name"]+".dll" for u in units if u["role"]!="editor"}
    shipped = {Path(path).name for path in files if path.startswith(DATA+"Managed/Fogvale.") and path.endswith(".dll")}
    listed = {name for name in assemblies if name.startswith("Fogvale.")}
    for source, actual in (("ScriptingAssemblies", listed), ("Managed", shipped)):
        check(expected == actual, f"{source} layers differ. Missing {sorted(expected-actual)}, "
              f"unexpected {sorted(actual-expected)}")


def validate(root, files, version):
    required = {
        "FogvaleStrategy.exe", "UnityPlayer.dll", "UnityCrashHandler64.exe",
        "MonoBleedingEdge/EmbedRuntime/mono-2.0-bdwgc.dll", "MonoBleedingEdge/etc/mono/config",
        "D3D12/D3D12Core.dll", "vcruntime140.dll", "msvcp140.dll",
    }
    required.update(DATA + name for name in (
        "app.info", "boot.config", "globalgamemanagers", "globalgamemanagers.assets", "level0",
        "resources.assets", "sharedassets0.assets", "Resources/unity_builtin_extra",
        "Resources/unity default resources", "RuntimeInitializeOnLoads.json", "ScriptingAssemblies.json",
        "Managed/mscorlib.dll", "Managed/Fogvale.World.dll", "Plugins/x86_64/lib_burst_generated.dll",
    ))
    required.update(STREAM + name for name in (
        "Units/units.bin", "Units/personnel.engineer.png", "Units/soil.bin", "Units/NOTICE.txt",
        "Units/model-license.txt", "Units/GPL-3.txt", "Units/HEX-LICENSE.txt", "Meadow/NOTICE.txt",
        "Notices/NOTICE.txt", "Notices/luanti-terrain-COPYING.LESSER.txt",
    ))
    source = root / "UnityStrategy/Assets/StreamingAssets"
    required.update(STREAM + path.relative_to(source).as_posix() for path in player_files(source))
    assemblies = json.loads(files[DATA + "ScriptingAssemblies.json"].read_bytes())["names"]
    required.update(DATA + "Managed/" + name for name in assemblies)
    check_assemblies(discover(root), assemblies, files)
    client = "Fogvale.Client.dll"
    missing = sorted(name for name in required if name not in files or not files[name].stat().st_size)
    check(not missing, "Missing or empty player files: " + ", ".join(missing))
    for name in ("FogvaleStrategy.exe", "UnityPlayer.dll"):
        with files[name].open("rb") as f:
            check(f.read(2) == b"MZ", "Invalid Windows binary: " + name)
    with files[DATA + "globalgamemanagers"].open("rb") as f:
        check(version.encode("ascii") + b"\0" in f.read(128), "Player Unity version mismatch")
    inputs = json.loads((root / "docs/art/required.json").read_bytes())
    for path, expected in inputs.items():
        name = STREAM + Path(path).relative_to("UnityStrategy/Assets/StreamingAssets").as_posix()
        with files[name].open("rb") as f:
            check(files[name].stat().st_size == expected["bytes"] and digest(f) == expected["sha256"],
                  "Local asset mismatch: " + name)
    return client


def verify(output, manifest):
    with zipfile.ZipFile(output) as archive:
        entries = manifest["files"]
        check(sorted(archive.namelist()) == sorted([*entries, MANIFEST]), "ZIP member mismatch")
        check(json.loads(archive.read(MANIFEST)) == manifest, "Invalid manifest")
        for name, record in entries.items():
            # Reading every member to EOF also verifies its stored ZIP CRC.
            with archive.open(name) as f:
                check(archive.getinfo(name).file_size == record["bytes"] and digest(f) == record["sha256"],
                      "ZIP content mismatch: " + name)


def package(root, output):
    check(output.suffix.lower() == ".zip" and not output.exists() and not output.is_symlink(),
          "Specify a new .zip path")
    check(Path(git(root, "rev-parse", "--show-toplevel")).resolve() == root, "Expected Git root")
    head = git(root, "rev-parse", "--verify", "HEAD")
    project = root / "UnityStrategy"
    folder = project / "Builds/Strategy"
    check(folder.resolve() == folder and not output.resolve().is_relative_to(folder),
          "Use the real build folder and an output path outside it")
    version_text = (project / "ProjectSettings/ProjectVersion.txt").read_text(encoding="utf-8-sig")
    version = re.search(r"^m_EditorVersion:\s*(\S+)", version_text, re.M).group(1)
    files = {p.relative_to(folder).as_posix(): p for p in player_files(folder)}
    client = validate(root, files, version)
    manifest = {"scope": "Local Alpha only. Not for public distribution.",
                "head": head, "unity": version, "client": client, "launcher": LAUNCH, "files": {}}
    note = ("LOCAL ALPHA ONLY - NOT FOR PUBLIC DISTRIBUTION.\r\n"
            f"Extract all files together and run {LAUNCH} on Windows x64.\r\n"
            f"Checkout HEAD at packaging: {head}\r\nUnity: {version}\r\nClient: {client}\r\n"
            "HEAD identifies the checkout. Build provenance requires a fresh build from it.\r\n"
            "File sizes and SHA-256 hashes are in manifest.json (excluding itself).\r\n"
            f"See {STREAM}Notices, Meadow and Units for asset notices and licenses.\r\n"
            "Source document links refer to the corresponding checkout.\r\n")
    extras = {LAUNCH: CMD, "LOCAL_ALPHA.txt": note.encode("utf-8")}
    if (root / "THIRD_PARTY.md").is_file():
        extras["THIRD_PARTY.md"] = (root / "THIRD_PARTY.md").read_bytes()
    names = [*files, *extras, MANIFEST]
    check(len(set(name.casefold() for name in names)) == len(names), "Conflicting player filenames")
    output.parent.mkdir(parents=True, exist_ok=True)
    # Only clean up files created by this invocation. Exclusive creation protects earlier exports.
    destination = output.open("xb")
    try:
        with destination, zipfile.ZipFile(destination, "w", zipfile.ZIP_DEFLATED, compresslevel=5) as archive:
            for name, path in sorted(files.items()):
                with path.open("rb") as f:
                    manifest["files"][name] = {"bytes": path.stat().st_size, "sha256": digest(f)}
                archive.write(path, name)
            for name, data in extras.items():
                manifest["files"][name] = {"bytes": len(data), "sha256": hashlib.sha256(data).hexdigest()}
                archive.writestr(name, data)
            check(git(root, "rev-parse", "HEAD") == head, "Checkout changed during packaging")
            archive.writestr(MANIFEST, json.dumps(manifest, indent=2, sort_keys=True) + "\n")
        verify(output, manifest)
    except BaseException:
        output.unlink()
        raise
    with output.open("rb") as f:
        print(json.dumps({"zip": output.name, "sha256": digest(f), "bytes": output.stat().st_size,
                          "entries": len(names), "head": head, "unity": version, "client": client}))


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--root", required=True, type=Path, help="Fresh local Git checkout")
    parser.add_argument("--output", required=True, type=Path, help="New local .zip outside the build")
    args = parser.parse_args()
    try:
        package(args.root.resolve(strict=True), args.output)
    except (OSError, KeyError, ValueError, zipfile.BadZipFile, subprocess.CalledProcessError) as error:
        parser.error(str(error))
