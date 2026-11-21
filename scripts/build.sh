#!/usr/bin/env bash
set -euo pipefail

steam_dir="${STEAM_DIR:-/home/jack/.steam/debian-installation}"
game_dir="${PLANETBASE_DIR:-$steam_dir/steamapps/common/Planetbase}"
proton_dir="${PROTON_DIR:-$steam_dir/steamapps/common/Proton 11.0}"
compat_dir="${COMPAT_DIR:-$steam_dir/steamapps/compatdata/403190}"
script_dir="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)"
project_dir="$(cd -- "$script_dir/.." && pwd)"

[[ -f "$game_dir/BepInEx/core/BepInEx.dll" ]] || {
    echo "Install the Windows x86 BepInEx 5 package in $game_dir first." >&2
    exit 1
}

mcs="$(find "$proton_dir/files/share/wine/mono" -path '*/lib/mono/4.5/mcs.exe' -print -quit)"
[[ -n "$mcs" ]] || {
    echo "Could not find Proton's C# compiler in $proton_dir." >&2
    exit 1
}

windows_path() {
    printf 'Z:%s' "${1//\//\\}"
}

sources=()
while IFS= read -r -d '' source_file; do
    sources+=("$(windows_path "$source_file")")
done < <(find "$project_dir/src/PlanetbaseTweaks" -type f -name '*.cs' -print0 | LC_ALL=C sort -z)
[[ "${#sources[@]}" -gt 0 ]] || {
    echo "No C# source files found in $project_dir/src/PlanetbaseTweaks." >&2
    exit 1
}

mkdir -p "$project_dir/build"
STEAM_COMPAT_CLIENT_INSTALL_PATH="$steam_dir" \
STEAM_COMPAT_DATA_PATH="$compat_dir" \
"$proton_dir/proton" runinprefix "$mcs" -target:library \
    "-out:$(windows_path "$project_dir/build/PlanetbaseTweaks.dll")" \
    "-r:$(windows_path "$game_dir/BepInEx/core/BepInEx.dll")" \
    "-r:$(windows_path "$game_dir/BepInEx/core/0Harmony.dll")" \
    "-r:$(windows_path "$game_dir/Planetbase_Data/Managed/Assembly-CSharp.dll")" \
    "-r:$(windows_path "$game_dir/Planetbase_Data/Managed/netstandard.dll")" \
    "-r:$(windows_path "$game_dir/Planetbase_Data/Managed/UnityEngine.dll")" \
    "-r:$(windows_path "$game_dir/Planetbase_Data/Managed/UnityEngine.CoreModule.dll")" \
    "-r:$(windows_path "$game_dir/Planetbase_Data/Managed/UnityEngine.InputLegacyModule.dll")" \
    "-r:$(windows_path "$game_dir/Planetbase_Data/Managed/UnityEngine.IMGUIModule.dll")" \
    "-r:$(windows_path "$game_dir/Planetbase_Data/Managed/UnityEngine.TextRenderingModule.dll")" \
    "-r:$(windows_path "$game_dir/Planetbase_Data/Managed/UnityEngine.PhysicsModule.dll")" \
    "-r:$(windows_path "$game_dir/Planetbase_Data/Managed/UnityEngine.AnimationModule.dll")" \
    "${sources[@]}"

echo "Built $project_dir/build/PlanetbaseTweaks.dll"
