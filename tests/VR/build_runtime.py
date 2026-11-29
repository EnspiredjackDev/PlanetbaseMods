#!/usr/bin/env python3
"""Compile the VR diagnostic only; installation and test launch are separate."""
import importlib.util
import os
from pathlib import Path
import subprocess

ROOT = Path(__file__).resolve().parents[2]
spec = importlib.util.spec_from_file_location("vr_manager", ROOT / "vr/scripts/manage.py")
manager = importlib.util.module_from_spec(spec)
spec.loader.exec_module(manager)
paths = manager.discover()
game = paths["game"]
output = ROOT / "build/tests/VrRuntimeChecks.dll"
output.parent.mkdir(parents=True, exist_ok=True)
refs = [game / "BepInEx/core" / name for name in ("BepInEx.dll", "0Harmony.dll")]
refs += [game / "Planetbase_Data/Managed" / (name + ".dll") for name in (
    *manager.MODULES, "UnityEngine.ScreenCaptureModule", "UnityEngine.ImageConversionModule", "UnityEngine.PhysicsModule",
)]
compiler = next((paths["proton"] / "files/share/wine/mono").glob("*/lib/mono/4.5/mcs.exe"))
manager.proton_command(paths, [
    str(compiler), "-target:library", "-out:" + manager.windows_path(output),
    *["-r:" + manager.windows_path(reference) for reference in refs],
    manager.windows_path(ROOT / "tests/VR/RuntimeChecks.cs"),
])
print("Built diagnostic only:", output)
