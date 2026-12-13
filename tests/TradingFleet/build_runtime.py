#!/usr/bin/env python3
"""Compile the diagnostic only; never install it or launch Planetbase."""
import os
from pathlib import Path
import subprocess

ROOT = Path(__file__).resolve().parents[2]
steam = Path(os.environ.get("STEAM_DIR", Path.home() / ".steam/debian-installation"))
game = Path(os.environ.get("PLANETBASE_DIR", steam / "steamapps/common/Planetbase"))
proton = Path(os.environ.get("PROTON_DIR", steam / "steamapps/common/Proton 11.0"))
compat = Path(os.environ.get("COMPAT_DIR", steam / "steamapps/compatdata/403190"))
compiler = next((proton / "files/share/wine/mono").glob("*/lib/mono/4.5/mcs.exe"))
output = ROOT / "build/tests/TradingFleetRuntimeChecks.dll"
output.parent.mkdir(parents=True, exist_ok=True)
sources = [ROOT / "tests/TradingFleet/RuntimeChecks.cs"]
for helper in ("HaulingChecks.cs", "ArtChecks.cs", "FlightChecks.cs"):
    path = ROOT / "tests/TradingFleet" / helper
    if path.exists():
        sources.append(path)
references = [game / "BepInEx/core" / name for name in ("BepInEx.dll", "0Harmony.dll")]
references += [game / "Planetbase_Data/Managed" / name for name in (
    "Assembly-CSharp.dll", "netstandard.dll", "UnityEngine.dll",
    "UnityEngine.CoreModule.dll", "UnityEngine.InputLegacyModule.dll",
    "UnityEngine.IMGUIModule.dll", "UnityEngine.TextRenderingModule.dll",
    "UnityEngine.PhysicsModule.dll", "UnityEngine.ScreenCaptureModule.dll",
    "UnityEngine.AnimationModule.dll",
    "UnityEngine.ParticleSystemModule.dll",
)]


def windows(path):
    return "Z:" + str(path.resolve()).replace("/", "\\")


env = dict(os.environ, STEAM_COMPAT_CLIENT_INSTALL_PATH=str(steam),
           STEAM_COMPAT_DATA_PATH=str(compat))
subprocess.run([
    str(proton / "proton"), "runinprefix", str(compiler), "-target:library",
    "-out:" + windows(output),
    *["-r:" + windows(reference) for reference in references],
    *[windows(source) for source in sources],
], env=env, check=True)
print("Built diagnostic only:", output)
