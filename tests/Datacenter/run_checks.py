#!/usr/bin/env python3
"""Test the real mining payout/save logic with Mono in a disposable Proton prefix.

No game launch, plugin installation, or access to the player's prefix or saves.
Run from any directory: python3 tests/Datacenter/run_checks.py
"""

import os
from pathlib import Path
import shutil
import subprocess
import tempfile


PROJECT = Path(__file__).resolve().parents[2]


def windows(path):
    return "Z:" + str(path.resolve()).replace("/", "\\")


def main():
    steam = Path(os.environ.get("STEAM_DIR", Path.home() / ".steam/debian-installation"))
    proton = Path(os.environ.get("PROTON_DIR", steam / "steamapps/common/Proton 11.0"))
    compiler = next((proton / "files/share/wine/mono").glob("*/lib/mono/4.5/mcs.exe"))
    output = PROJECT / "build/tests/Datacenter"
    output.mkdir(parents=True, exist_ok=True)
    artifacts = Path(tempfile.mkdtemp(prefix="run-", dir=output))
    scratch = Path(tempfile.mkdtemp(prefix="planetbase-mining-prefix-"))
    compat = scratch / "compat"
    compat.mkdir()
    env = dict(os.environ, STEAM_COMPAT_CLIENT_INSTALL_PATH=str(steam),
               STEAM_COMPAT_DATA_PATH=str(compat), WINEPREFIX=str(compat / "pfx"),
               WINEDLLOVERRIDES="winemenubuilder.exe=d", WINEDEBUG="-all",
               PROTON_LOG="0", PROTON_USE_WINED3D="1")
    print("Artifacts: " + str(artifacts), flush=True)

    def run(label, mode, arguments):
        log = artifacts / (label + ".log")
        with log.open("w") as stream:
            result = subprocess.run(
                [str(proton / "proton"), mode, *arguments], cwd=PROJECT,
                env=env, stdout=stream, stderr=subprocess.STDOUT, timeout=120)
        print(log.read_text(errors="replace"), end="", flush=True)
        if result.returncode:
            raise RuntimeError(label + " failed with exit code " + str(result.returncode))

    try:
        run("prefix-init", "run", ["cmd.exe", "/c", "exit", "0"])
        executable = windows(artifacts / "PayoutChecks.exe")
        run("compile", "runinprefix", [
            str(compiler), "-target:exe", "-langversion:4", "-checked+",
            "-warnaserror+", "-r:System.Xml", "-out:" + executable,
            windows(PROJECT / "src/PlanetbaseTweaks/Features/Datacenter/MiningPayout.cs"),
            windows(PROJECT / "tests/Datacenter/PayoutChecks.cs"),
        ])
        run("checks", "runinprefix", [executable])
        snapshot = windows(artifacts / "pending.xml")
        run("snapshot-write", "runinprefix", [executable, "--write", snapshot])
        run("snapshot-verify", "runinprefix", [executable, "--verify", snapshot])
        return 0
    finally:
        wineserver = proton / "files/bin/wineserver"
        try:
            subprocess.run([str(wineserver), "-k"], env=env, check=True, timeout=15)
            subprocess.run([str(wineserver), "-w"], env=env, check=True, timeout=15)
        except (OSError, subprocess.SubprocessError) as error:
            print("Scratch prefix retained at {}: {}".format(scratch, error), flush=True)
        else:
            shutil.rmtree(scratch)


if __name__ == "__main__":
    raise SystemExit(main())
