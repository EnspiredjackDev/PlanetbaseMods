#!/usr/bin/env python3
"""Compile and run the pure fleet checks with the installed Proton/Wine Mono.

Usage: python3 tests/TradingFleet/run_checks.py
STEAM_DIR / PROTON_DIR or the matching options override discovery defaults.
Each run uses a new scratch prefix; COMPAT_DIR and the game's prefix are never
used. Only prefix setup, mcs.exe and MarketChecks.exe run, with no game DLLs
or installation.
Logs, executable and the cross-process snapshot stay under --output-dir.
This deliberately is not part of default unittest discovery.
"""

import argparse
import hashlib
import os
from pathlib import Path
import shutil
import subprocess
import tempfile


PROJECT = Path(__file__).resolve().parents[2]
SOURCES = (
    PROJECT / "src/PlanetbaseTweaks/Features/TradingFleet/TradingMarket.cs",
    PROJECT / "src/PlanetbaseTweaks/Features/TradingFleet/TradingFleetState.cs",
    PROJECT / "tests/TradingFleet/MarketChecks.cs",
)


def windows(path):
    return "Z:" + str(path.resolve()).replace("/", "\\")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--steam-dir", type=Path, default=Path(os.environ.get(
        "STEAM_DIR", str(Path.home() / ".steam/debian-installation"))))
    parser.add_argument("--proton-dir", type=Path, default=os.environ.get("PROTON_DIR"))
    parser.add_argument("--output-dir", type=Path, default=PROJECT / "build/tests/TradingFleet")
    args = parser.parse_args()
    steam = args.steam_dir.expanduser().resolve()
    proton = (args.proton_dir or steam / "steamapps/common/Proton 11.0").expanduser().resolve()
    compiler = next(iter(sorted((proton / "files/share/wine/mono").glob("*/lib/mono/4.5/mcs.exe"))), None)
    wineserver = proton / "files/bin/wineserver"
    if compiler is None or not (proton / "proton").is_file() or not wineserver.is_file():
        parser.error("Proton and its bundled Wine Mono compiler are required; set --proton-dir.")
    for source in SOURCES:
        if not source.is_file():
            parser.error("Missing compile source: " + str(source))

    args.output_dir = args.output_dir.expanduser().resolve()
    args.output_dir.mkdir(parents=True, exist_ok=True)
    artifacts = Path(tempfile.mkdtemp(prefix="run-", dir=str(args.output_dir)))
    scratch = Path(tempfile.mkdtemp(prefix="planetbase-market-prefix-"))
    compat = scratch / "compat"
    compat.mkdir()
    # Explicit isolation, even if invoked from a shell with a game prefix set.
    env = dict(os.environ, STEAM_COMPAT_CLIENT_INSTALL_PATH=str(steam),
               STEAM_COMPAT_DATA_PATH=str(compat), WINEPREFIX=str(compat / "pfx"),
               WINEDLLOVERRIDES="winemenubuilder.exe=d", WINEDEBUG="-all",
               PROTON_LOG="0", PROTON_USE_WINED3D="1")
    hashes = {source: hashlib.sha256(source.read_bytes()).hexdigest() for source in SOURCES}
    (artifacts / "sources.sha256").write_text(
        "".join("{}  {}\n".format(digest, source) for source, digest in hashes.items()))
    print("Artifacts: " + str(artifacts), flush=True)

    def run(label, mode, arguments):
        print("Running " + label, flush=True)
        log = artifacts / (label + ".log")
        with log.open("w") as output:
            result = subprocess.run(
                [str(proton / "proton"), mode] + arguments, cwd=str(PROJECT),
                env=env, stdout=output, stderr=subprocess.STDOUT, timeout=120)
        print(log.read_text(errors="replace"), end="", flush=True)
        print("{} exit code: {}".format(label, result.returncode), flush=True)
        return result.returncode

    try:
        executable = windows(artifacts / "MarketChecks.exe")
        # Finish first-use prefix setup before starting Mono's compiler.
        # No application/game from the player's installation is launched.
        if run("prefix-init", "run", ["cmd.exe", "/c", "exit", "0"]) != 0:
            return 1
        status = run("compile", "runinprefix", [
            str(compiler), "-target:exe", "-langversion:4", "-checked+",
            "-warnaserror+", "-r:System.Xml", "-out:" + executable,
        ] + [windows(source) for source in SOURCES])
        if status != 0:
            return 1
        statuses = [run("checks", "runinprefix", [executable])]
        snapshot = windows(artifacts / "market.bin")
        statuses.append(run("snapshot-write", "runinprefix", [executable, "--write", snapshot]))
        if statuses[-1] == 0:
            statuses.append(run("snapshot-verify", "runinprefix", [executable, "--verify", snapshot]))
        for source, expected in hashes.items():
            if hashlib.sha256(source.read_bytes()).hexdigest() != expected:
                print("Source changed during checks; rerun: " + str(source), flush=True)
                statuses.append(1)
        print("Checks / snapshot exit codes: " + str(statuses), flush=True)
        return 1 if any(statuses) else 0
    except (OSError, subprocess.TimeoutExpired) as error:
        print("Runner failed: " + str(error), flush=True)
        return 1
    finally:
        # Stop only the Wine server belonging to this test-created prefix.
        # A game's server has a different prefix and is never addressed.
        try:
            subprocess.run([str(wineserver), "-k"], env=env, check=True, timeout=15)
            subprocess.run([str(wineserver), "-w"], env=env, check=True, timeout=15)
        except (OSError, subprocess.SubprocessError) as error:
            print("Scratch prefix retained at {}: {}".format(scratch, error), flush=True)
        else:
            shutil.rmtree(scratch)


if __name__ == "__main__":
    raise SystemExit(main())
