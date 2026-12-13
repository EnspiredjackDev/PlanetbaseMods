#!/usr/bin/env python3
"""Compile the airlock diagnostic without installing or launching anything."""
import os
from pathlib import Path
import subprocess

ROOT = Path(__file__).resolve().parents[2]
steam = Path(os.environ.get("STEAM_DIR", Path.home() / ".steam/debian-installation"))
game = Path(os.environ.get("PLANETBASE_DIR", steam / "steamapps/common/Planetbase"))
proton = Path(os.environ.get("PROTON_DIR", steam / "steamapps/common/Proton 11.0"))
compat = Path(os.environ.get("COMPAT_DIR", steam / "steamapps/compatdata/403190"))
compiler = next((proton / "files/share/wine/mono").glob("*/lib/mono/4.5/mcs.exe"))
output = ROOT / "build/tests/AirlockRuntimeChecks.dll"
output.parent.mkdir(parents=True, exist_ok=True)
references = [game / "BepInEx/core" / name for name in ("BepInEx.dll", "0Harmony.dll")]
references += [game / "Planetbase_Data/Managed" / name for name in (
    "Assembly-CSharp.dll", "netstandard.dll", "UnityEngine.dll",
    "UnityEngine.CoreModule.dll", "UnityEngine.InputLegacyModule.dll",
    "UnityEngine.ScreenCaptureModule.dll", "UnityEngine.IMGUIModule.dll",
    "UnityEngine.TextRenderingModule.dll", "UnityEngine.PhysicsModule.dll", "UnityEngine.AnimationModule.dll",
)]


def windows(path):
    return "Z:" + str(path.resolve()).replace("/", "\\")


env = dict(os.environ, STEAM_COMPAT_CLIENT_INSTALL_PATH=str(steam),
           STEAM_COMPAT_DATA_PATH=str(compat))
subprocess.run([
    str(proton / "proton"), "runinprefix", str(compiler), "-target:library",
    "-out:" + windows(output),
    *["-r:" + windows(reference) for reference in references],
    windows(ROOT / "tests/TwinAirlock/RuntimeChecks.cs"),
], env=env, check=True)
print("Built diagnostic only:", output)
