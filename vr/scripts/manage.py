#!/usr/bin/env python3
"""Independent, hash-owned Planetbase VR build/install/remove commands."""
import argparse
import csv
import hashlib
import io
import json
import os
from pathlib import Path
import shutil
import struct
import subprocess
import sys
import tempfile
import urllib.request
import zipfile

PROJECT = Path(__file__).resolve().parents[2]
VR = PROJECT / "vr"
BUILD = PROJECT / "build" / "vr"
DEPS = PROJECT / "build" / "vr-deps"
RECORD = "BepInEx/.planetbase-vr-install.json"
LOADER_URL = "https://github.com/BepInEx/BepInEx/releases/download/v5.4.23.6/BepInEx_win_x86_5.4.23.6.zip"
LOADER_SHA = "a4024dafaca5d3784097e34b3c2921415030c0b461e52f30053ed8914be9622d"
CORE_SHA = "780f175821781c14fdc349bf214603b7bab594ac556aecb1f6679b80248133f0"
PROXY_SHA = "a7dbf78f320144421fd964ef8d06c18b5b85ae419e7bda563360498f508185bd"
MODULES = [
    "Assembly-CSharp", "netstandard", "UnityEngine", "UnityEngine.CoreModule",
    "UnityEngine.InputLegacyModule", "UnityEngine.IMGUIModule",
    "UnityEngine.TextRenderingModule", "UnityEngine.XRModule", "UnityEngine.SubsystemsModule",
]


def digest(path):
    return hashlib.sha256(Path(path).read_bytes()).hexdigest()


def download(url, target, expected):
    target = Path(target)
    if target.is_file() and digest(target) == expected:
        return
    target.parent.mkdir(parents=True, exist_ok=True)
    request = urllib.request.Request(url, headers={"User-Agent": "PlanetbaseVR/0.1"})
    with urllib.request.urlopen(request, timeout=60) as response:
        data = response.read()
    if hashlib.sha256(data).hexdigest() != expected:
        raise RuntimeError("Download checksum mismatch: " + url)
    temporary = target.with_suffix(target.suffix + ".download")
    temporary.write_bytes(data)
    temporary.replace(target)


def dependencies():
    for item in json.loads((VR / "dependencies.json").read_text()):
        download(item["url"], DEPS / item["name"], item["sha256"])


def discover(explicit=None):
    env = dict(os.environ)
    if explicit:
        env["PLANETBASE_DIR"] = str(Path(explicit).resolve())
    if os.name == "nt":
        script = VR / "scripts/discover.ps1"
        result = subprocess.run(
            ["powershell.exe", "-NoProfile", "-ExecutionPolicy", "Bypass", "-File", str(script)],
            env=env, check=False, capture_output=True, text=True, encoding="utf-8", errors="replace")
        if result.returncode != 0:
            details = result.stderr.strip() or result.stdout.strip() or (
                "PowerShell exited with code " + str(result.returncode) + " without an error message.")
            raise RuntimeError("Windows Steam discovery failed:\n" + details)
        values = json.loads(result.stdout.lstrip("\ufeff"))
        return {key: Path(value) for key, value in values.items()}
    # Fixed shell program, with the script path supplied as an argument, not
    # interpolated. Discovery is shared with Tweaks; no Tweaks build/install runs.
    result = subprocess.run([
        "bash", "-c",
        'set -euo pipefail; source "$1"; find_steam_game >&2; set_proton_paths >&2; '
        'printf "%s\\0" "$game_dir" "$steam_dir" "$proton_dir" "$compat_dir"',
        "planetbase-vr-discovery", str(PROJECT / "scripts/steam-common.sh"),
    ], env=env, check=True, capture_output=True)
    return dict(zip(("game", "steam", "proton", "compat"),
                    (Path(p.decode()) for p in result.stdout.split(b"\0")[:-1])))


def assert_closed():
    if os.name == "nt":
        result = subprocess.run(["tasklist", "/FI", "IMAGENAME eq Planetbase.exe", "/FO", "CSV", "/NH"],
                                check=True, capture_output=True, text=True)
        running = any(row and row[0].lower() == "planetbase.exe" for row in csv.reader(io.StringIO(result.stdout)))
    else:
        running = False
        for entry in Path("/proc").iterdir():
            if entry.name.isdigit():
                try:
                    running |= (entry / "comm").read_text().strip().lower() == "planetbase.exe"
                except (OSError, UnicodeError):
                    pass
    if running:
        raise RuntimeError("Close Planetbase before changing the VR installation.")


def assert_x86(executable):
    with Path(executable).open("rb") as stream:
        if stream.read(2) != b"MZ":
            raise RuntimeError("Planetbase executable is not a Windows PE file.")
        stream.seek(0x3C)
        offset = struct.unpack("<I", stream.read(4))[0]
        stream.seek(offset)
        if stream.read(4) != b"PE\0\0" or stream.read(2) != b"\x4c\x01":
            raise RuntimeError("This VR package requires 32-bit Windows Planetbase.")


def windows_path(path):
    return str(path) if os.name == "nt" else "Z:" + str(Path(path).resolve()).replace("/", "\\")


def proton_command(paths, arguments, **kwargs):
    env = dict(os.environ, STEAM_COMPAT_CLIENT_INSTALL_PATH=str(paths["steam"]),
               STEAM_COMPAT_DATA_PATH=str(paths["compat"]))
    return subprocess.run([str(paths["proton"] / "proton"), "runinprefix", *arguments],
                          env=env, check=True, **kwargs)


def build(paths, loader=None):
    dependencies()
    game = paths["game"]
    loader = loader or game
    references = [loader / "BepInEx/core" / name for name in ("BepInEx.dll", "0Harmony.dll")]
    references += [game / "Planetbase_Data/Managed" / (name + ".dll") for name in MODULES]
    for reference in references:
        if not reference.is_file():
            raise RuntimeError("Required build reference missing: " + str(reference))
    BUILD.mkdir(parents=True, exist_ok=True)
    sources = sorted((VR / "src").rglob("*.cs")) + [
        PROJECT / "src/PlanetbaseTweaks/Shared/MenuVersions.cs",
        DEPS / "openvr_api.cs",
    ]
    output = BUILD / "PlanetbaseVR.dll"
    arguments = ["-target:library", "-unsafe", "-out:" + windows_path(output)]
    arguments += ["-r:" + windows_path(p) for p in references]
    arguments += [windows_path(p) for p in sources]
    if os.name == "nt":
        # Response files avoid the .NET Framework compiler command-line limit
        # and preserve paths with spaces on Windows PowerShell/cmd.
        with tempfile.TemporaryDirectory(prefix="planetbase-vr-build-") as temporary:
            response = Path(temporary) / "build.rsp"
            lines = ['"' + arg + '"' for arg in arguments]
            response.write_text("\n".join(lines), encoding="utf-8-sig")
            subprocess.run([str(paths["compiler"]), "@" + str(response)], check=True)
    else:
        compiler = next((paths["proton"] / "files/share/wine/mono").glob("*/lib/mono/4.5/mcs.exe"))
        proton_command(paths, [str(compiler), *arguments])
    if not output.is_file():
        raise RuntimeError("Compiler did not produce the VR plugin.")
    print("Built " + str(output))
    return output


def load_record(game):
    path = game / RECORD
    if not path.exists():
        return {"version": 1, "platform": os.name, "files": {}, "loader": {}, "override": False}
    record = json.loads(path.read_text())
    if record.get("version") != 1 or record.get("platform") != os.name:
        raise RuntimeError("VR install record belongs to a different platform/version.")
    for name in [*record["files"], *record["loader"]]:
        safe_path(game, name)
    return record


def safe_path(game, relative):
    # Never follow an ownership record outside the selected game directory.
    path = game / relative
    resolved = path.resolve()
    if Path(relative).is_absolute() or ".." in Path(relative).parts or not resolved.is_relative_to(game.resolve()):
        raise RuntimeError("Unsafe VR ownership path: " + relative)
    return path


def save_record(game, record):
    path = game / RECORD
    path.parent.mkdir(parents=True, exist_ok=True)
    temporary = path.with_suffix(".tmp")
    temporary.write_text(json.dumps(record, indent=2) + "\n")
    temporary.replace(path)


def verify_owned(game, record):
    for relative, expected in {**record["files"], **record["loader"]}.items():
        path = safe_path(game, relative)
        if path.exists() and (not path.is_file() or digest(path) != expected):
            raise RuntimeError("Recorded VR file was modified; preserving it: " + str(path))


def payload(output):
    files = {
        "BepInEx/plugins/PlanetbaseVR/PlanetbaseVR.dll": output,
        "Planetbase_Data/Plugins/XRSDKOpenVR.dll": DEPS / "XRSDKOpenVR.dll",
        "Planetbase_Data/Plugins/openvr_api.dll": DEPS / "openvr_api.dll",
        "Planetbase_Data/UnitySubsystems/XRSDKOpenVR/UnitySubsystemsManifest.json":
            VR / "assets/UnitySubsystemsManifest.json",
    }
    for path in (VR / "assets").glob("*.json"):
        if path.name != "UnitySubsystemsManifest.json":
            files["Planetbase_Data/StreamingAssets/PlanetbaseVR/" + path.name] = path
    for name in ("LICENSE.openvr", "LICENSE.unity-xr-plugin"):
        files["BepInEx/plugins/PlanetbaseVR/" + name] = DEPS / name
    return files


def deploy(game, files, record, loader_files=None):
    """Preflight every file, then roll back all changed bytes on copy failure."""
    loader_files = loader_files or {}
    verify_owned(game, record)
    for relative in {**files, **loader_files}:
        path = safe_path(game, relative)
        if path.exists() and relative not in record["files"] and relative not in record["loader"]:
            raise RuntimeError("Unrecorded file already exists; preserving it: " + str(path))
    backup = {}
    old_record = (game / RECORD).read_bytes() if (game / RECORD).exists() else None
    try:
        for relative, source in {**loader_files, **files}.items():
            path = safe_path(game, relative)
            backup[path] = path.read_bytes() if path.exists() else None
            path.parent.mkdir(parents=True, exist_ok=True)
            with source.open("rb") as src, path.open("wb") as dst:
                shutil.copyfileobj(src, dst)
        updated = dict(record)
        updated["files"] = {name: digest(source) for name, source in files.items()}
        updated["loader"] = {**record["loader"], **{name: digest(source) for name, source in loader_files.items()}}
        save_record(game, updated)
    except BaseException:
        for path, contents in backup.items():
            if contents is None:
                path.unlink(missing_ok=True)
            else:
                path.write_bytes(contents)
        if old_record is None:
            (game / RECORD).unlink(missing_ok=True)
        else:
            (game / RECORD).write_bytes(old_record)
        raise


def registry_override(paths, operation):
    arguments = ["reg.exe", operation, r"HKCU\Software\Wine\DllOverrides", "/v", "winhttp"]
    if operation == "add":
        arguments += ["/t", "REG_SZ", "/d", "native,builtin", "/f"]
    if operation == "delete":
        arguments += ["/f"]
    return proton_command(paths, arguments, capture_output=True, text=True)


def install(paths):
    assert_closed()
    game = paths["game"]
    assert_x86(game / "Planetbase.exe")
    record = load_record(game)
    verify_owned(game, record)
    # Do not silently load a second copy from someone else's plugin location.
    for file in (game / "BepInEx/plugins").rglob("PlanetbaseVR.dll"):
        if file.relative_to(game).as_posix() not in record["files"]:
            raise RuntimeError("Unrecorded PlanetbaseVR.dll is installed: " + str(file))
    core, proxy = game / "BepInEx/core/BepInEx.dll", game / "winhttp.dll"
    has_loader = core.exists() or proxy.exists()
    if has_loader and (not core.is_file() or not proxy.is_file() or
                       digest(core) != CORE_SHA or digest(proxy) != PROXY_SHA):
        raise RuntimeError("A different/incomplete loader is installed; it was preserved.")
    if not has_loader:
        bep = game / "BepInEx"
        unknown = list(bep.glob("core/*")) + list(bep.glob("patchers/*")) + list(bep.glob("plugins/*"))
        unknown += [game / name for name in ("doorstop_config.ini", ".doorstop_version", "changelog.txt")
                    if (game / name).exists()]
        if unknown:
            raise RuntimeError("Incomplete/unrecognized loader files exist; they were preserved.")
    added_override = False
    with tempfile.TemporaryDirectory(prefix="planetbase-vr-install-") as temporary:
        stage = Path(temporary)
        loader_files = {}
        if not has_loader:
            archive = stage / "loader.zip"
            download(LOADER_URL, archive, LOADER_SHA)
            with zipfile.ZipFile(archive) as package:
                for name in package.namelist():
                    safe_path(stage / "loader", name)
                package.extractall(stage / "loader")
            loader_files = {p.relative_to(stage / "loader").as_posix(): p
                            for p in (stage / "loader").rglob("*") if p.is_file()}
        output = build(paths, game if has_loader else stage / "loader")
        if os.name != "nt":
            try:
                override = registry_override(paths, "query").stdout
            except subprocess.CalledProcessError as error:
                if error.returncode != 1:
                    raise
                override = ""
            if override and "native,builtin" not in override:
                raise RuntimeError("An existing different winhttp override was preserved.")
            if not override:
                registry_override(paths, "add")
                added_override = True
        try:
            record["override"] = record["override"] or added_override
            deploy(game, payload(output), record, loader_files)
        except BaseException:
            if added_override:
                registry_override(paths, "delete")
            raise
    print("Planetbase VR installed separately. Start SteamVR, then press F8 in Planetbase.")


def remove_owned(game, files):
    retained = {}
    for relative, expected in files.items():
        path = safe_path(game, relative)
        if not path.exists():
            continue
        if not path.is_file() or digest(path) != expected:
            print("Keeping modified file: " + str(path))
            retained[relative] = expected
            continue
        path.unlink()
        parent = path.parent
        while parent != game and parent != game / "BepInEx":
            try:
                parent.rmdir()
            except OSError:
                break
            parent = parent.parent
    return retained


def uninstall(paths):
    assert_closed()
    game = paths["game"]
    if not (game / RECORD).exists():
        print("No Planetbase VR ownership record; nothing removed.")
        return
    record = load_record(game)
    record["files"] = remove_owned(game, record["files"])
    other_mods = []
    for directory in ("plugins", "patchers"):
        other_mods += list((game / "BepInEx" / directory).rglob("*.dll"))
    if other_mods:
        print("Keeping the shared BepInEx loader for installed plugins.")
    else:
        record["loader"] = remove_owned(game, record["loader"])
        if record["override"] and not record["loader"]:
            if os.name != "nt":
                try:
                    current = registry_override(paths, "query").stdout
                except subprocess.CalledProcessError:
                    current = ""
                if "native,builtin" in current:
                    registry_override(paths, "delete")
            record["override"] = False
    if record["files"] or record["loader"] or record["override"]:
        save_record(game, record)
        print("Retained ownership records allow cleanup to be retried.")
    else:
        (game / RECORD).unlink()
    print("Planetbase VR removal finished. Saves and user configuration were kept.")


def launch(paths):
    """Run one DXVK VR session without rewriting Steam's ordinary launch options."""
    assert_closed()
    game = paths["game"]
    record = load_record(game)
    verify_owned(game, record)
    if "BepInEx/plugins/PlanetbaseVR/PlanetbaseVR.dll" not in record["files"]:
        raise RuntimeError("Install Planetbase VR with vr/install.sh first.")
    if os.name == "nt":
        subprocess.Popen([str(game / "Planetbase.exe")], cwd=game)
        return
    runtime = paths["proton"].parent / "SteamLinuxRuntime_sniper/run"
    if not runtime.is_file():
        raise RuntimeError("Steam Linux Runtime 3 (sniper) was not found beside Proton.")
    env = dict(os.environ, STEAM_COMPAT_CLIENT_INSTALL_PATH=str(paths["steam"]),
               STEAM_COMPAT_DATA_PATH=str(paths["compat"]),
               STEAM_COMPAT_INSTALL_PATH=str(game), SteamAppId="403190", SteamGameId="403190",
               WINEDLLOVERRIDES="mscoree,mshtml=", PROTON_USE_WINED3D="0", PROTON_USE_WINED3D11="0",
               PROTON_USE_WOW64=os.environ.get("PROTON_USE_WOW64", "1"),
               PLANETBASE_VR_SESSION="1")
    env["STEAM_COMPAT_CONFIG"] = ",".join(item for item in env.get("STEAM_COMPAT_CONFIG", "").split(",")
                                         if item and item not in ("wined3d", "wined3d11"))
    # Sniper supplies the same runtime family used by Proton 11 from Steam.
    # The native winhttp override remains the recorded per-game registry entry.
    command = [str(runtime), "--", str(paths["proton"] / "proton"),
               "waitforexitandrun", str(game / "Planetbase.exe")]
    BUILD.mkdir(parents=True, exist_ok=True)
    with (BUILD / "launch.log").open("ab") as log:
        process = subprocess.Popen(command, env=env, cwd=game, stdout=log, stderr=subprocess.STDOUT,
                                   start_new_session=True)
    print("Started separate DXVK VR session (PID " + str(process.pid) + ").")
    print("VR will activate at the title screen. Launch log: " + str(BUILD / "launch.log"))
    print("The ordinary Steam launch options were preserved.")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("action", choices=("build", "install", "uninstall", "launch"))
    parser.add_argument("--game", help="Exact Planetbase directory; otherwise use Steam discovery.")
    options = parser.parse_args()
    paths = discover(options.game)
    {"build": build, "install": install, "uninstall": uninstall, "launch": launch}[options.action](paths)


if __name__ == "__main__":
    try:
        main()
    except (OSError, RuntimeError, ValueError, subprocess.CalledProcessError, StopIteration) as error:
        print("Planetbase VR: " + str(error), file=sys.stderr)
        sys.exit(1)
