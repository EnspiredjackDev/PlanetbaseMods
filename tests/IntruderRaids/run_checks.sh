#!/usr/bin/env bash
# Compile the production rules and run them without Unity or player data.
set -euo pipefail
cd "$(dirname "$0")/../.."
source scripts/steam-common.sh
find_steam_game
set_proton_paths
compiler="$(find "$proton_dir/files/share/wine/mono" -path '*/lib/mono/4.5/mcs.exe' -print -quit)"
scratch=$(mktemp -d)
export STEAM_COMPAT_CLIENT_INSTALL_PATH="$steam_dir" STEAM_COMPAT_DATA_PATH="$scratch"
export WINEPREFIX="$scratch/pfx" WINEDEBUG=-all PROTON_LOG=0 PROTON_USE_WINED3D=1
function cleanup_test_prefix {
    "$proton_dir/files/bin/wineserver" -k && "$proton_dir/files/bin/wineserver" -w && rm -rf "$scratch"
}
trap cleanup_test_prefix EXIT
function windows_path { printf 'Z:%s' "${1//\//\\}"; }
"$proton_dir/proton" run cmd.exe /c exit 0
output="$(windows_path "$scratch/RaidChecks.exe")"
"$proton_dir/proton" runinprefix "$compiler" -target:exe -checked+ -warnaserror+ -r:System.Xml \
    "-out:$output" "$(windows_path "$PWD/src/PlanetbaseTweaks/Features/IntruderRaids/RaidHistory.cs")" \
    "$(windows_path "$PWD/tests/IntruderRaids/RaidChecks.cs")"
"$proton_dir/proton" runinprefix "$output"
