#!/usr/bin/env bash
set -euo pipefail

script_dir="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)"
project_dir="$(cd -- "$script_dir/.." && pwd)"
steam_dir="${STEAM_DIR:-/home/jack/.steam/debian-installation}"
game_dir="${PLANETBASE_DIR:-$steam_dir/steamapps/common/Planetbase}"
proton_dir="${PROTON_DIR:-$steam_dir/steamapps/common/Proton 11.0}"
compat_dir="${COMPAT_DIR:-$steam_dir/steamapps/compatdata/403190}"
marker="$game_dir/BepInEx/.planetbase-tweaks-install"
manifest="$game_dir/BepInEx/.planetbase-tweaks-files"
loader_hash="780f175821781c14fdc349bf214603b7bab594ac556aecb1f6679b80248133f0"
proxy_hash="a7dbf78f320144421fd964ef8d06c18b5b85ae419e7bda563360498f508185bd"
archive_hash="a4024dafaca5d3784097e34b3c2921415030c0b461e52f30053ed8914be9622d"
old_proof_hash="7203f7509b587428db8b3063c68602ef937db092f8595d8afc6fd6bc90cbae8d"
legacy_plugin_hash="9096b40c152f2ee7a33bb07e8ea228b3f0248bfbefeb279620fbdfad5e2e55fe"

if pgrep -f '[P]lanetbase.exe' >/dev/null; then
    echo "Close Planetbase before installing." >&2
    exit 1
fi
[[ -f "$game_dir/Planetbase.exe" && -x "$proton_dir/proton" && -d "$compat_dir/pfx" ]] || {
    echo "Planetbase or its Proton prefix was not found. Check the paths in install.sh." >&2
    exit 1
}

hash_matches() {
    [[ -f "$1" && "$(sha256sum "$1" | cut -d ' ' -f 1)" == "$2" ]]
}

if override="$(STEAM_COMPAT_CLIENT_INSTALL_PATH="$steam_dir" \
    STEAM_COMPAT_DATA_PATH="$compat_dir" "$proton_dir/proton" runinprefix \
    reg.exe query 'HKCU\Software\Wine\DllOverrides' /v winhttp 2>/dev/null)"; then
    if ! rg -q 'winhttp[[:space:]]+REG_SZ[[:space:]]+native,builtin' <<< "$override"; then
        echo "A different winhttp override exists; leaving it untouched." >&2
        exit 1
    fi
else
    override=
fi

owned_loader=no
owned_override=no
installed_hash=
if [[ -f "$marker" ]]; then
    rg -q '^owned_loader=yes$' "$marker" && owned_loader=yes
    rg -q '^owned_override=yes$' "$marker" && owned_override=yes
    installed_hash="$(sed -n 's/^plugin_hash=\([0-9a-f]\{64\}\)$/\1/p' "$marker" | head -n 1)"
fi

plugin="$game_dir/BepInEx/plugins/PlanetbaseTweaks.dll"
if [[ -f "$plugin" ]]; then
    if [[ ! -f "$marker" ]] ||
       ! hash_matches "$plugin" "${installed_hash:-$legacy_plugin_hash}"; then
        echo "An unrecognized PlanetbaseTweaks.dll is installed; leaving it untouched." >&2
        exit 1
    fi
fi

temp_dir="$(mktemp -d)"
trap 'rm -rf -- "$temp_dir"' EXIT

if [[ -f "$game_dir/winhttp.dll" || -f "$game_dir/BepInEx/core/BepInEx.dll" ]]; then
    if ! hash_matches "$game_dir/winhttp.dll" "$proxy_hash" ||
       ! hash_matches "$game_dir/BepInEx/core/BepInEx.dll" "$loader_hash"; then
        echo "A different or incomplete BepInEx install is present; leaving it untouched." >&2
        exit 1
    fi
    if [[ ! -f "$marker" ]] &&
       hash_matches "$game_dir/BepInEx/plugins/PlanetbaseModProof.dll" "$old_proof_hash" &&
       [[ -z "$(find "$game_dir/BepInEx/plugins" "$game_dir/BepInEx/patchers" \
           -type f ! -name PlanetbaseModProof.dll ! -name PlanetbaseTweaks.dll \
           -print -quit 2>/dev/null)" ]]; then
        # Adopt the loader installed by the earlier proof in this workspace.
        owned_loader=yes
    fi
else
    if [[ -n "$(find "$game_dir/BepInEx" -mindepth 1 -maxdepth 1 \
          ! -name cache ! -name config ! -name LogOutput.log -print -quit 2>/dev/null)" ]] ||
       [[ -e "$game_dir/doorstop_config.ini" ||
          -e "$game_dir/.doorstop_version" || -e "$game_dir/changelog.txt" ]]; then
        echo "Found an incomplete loader install; leaving it untouched." >&2
        exit 1
    fi
    for tool in curl unzip; do
        command -v "$tool" >/dev/null || { echo "$tool is required." >&2; exit 1; }
    done
    curl -fsSL --retry 3 \
        "https://github.com/BepInEx/BepInEx/releases/download/v5.4.23.6/BepInEx_win_x86_5.4.23.6.zip" \
        -o "$temp_dir/bepinex.zip"
    hash_matches "$temp_dir/bepinex.zip" "$archive_hash" || {
        echo "BepInEx archive checksum did not match; nothing was installed." >&2
        exit 1
    }
    unzip -q "$temp_dir/bepinex.zip" -d "$temp_dir/loader"
    cp -a "$temp_dir/loader/." "$game_dir/"
    owned_loader=yes
fi

if [[ "$owned_loader" == yes && ! -f "$manifest" ]]; then
    if [[ ! -f "$temp_dir/bepinex.zip" ]]; then
        curl -fsSL --retry 3 \
            "https://github.com/BepInEx/BepInEx/releases/download/v5.4.23.6/BepInEx_win_x86_5.4.23.6.zip" \
            -o "$temp_dir/bepinex.zip"
    fi
    hash_matches "$temp_dir/bepinex.zip" "$archive_hash" || {
        echo "Cannot verify loader files; installation stopped." >&2
        exit 1
    }
    [[ -d "$temp_dir/loader" ]] || unzip -q "$temp_dir/bepinex.zip" -d "$temp_dir/loader"
    : > "$manifest"
    while IFS= read -r -d '' source_file; do
        relative="${source_file#"$temp_dir/loader/"}"
        if cmp -s "$source_file" "$game_dir/$relative"; then
            printf '%s  %s\n' "$(sha256sum "$source_file" | cut -d ' ' -f 1)" \
                "$relative" >> "$manifest"
        fi
    done < <(find "$temp_dir/loader" -type f -print0)
fi

PLANETBASE_DIR="$game_dir" STEAM_DIR="$steam_dir" PROTON_DIR="$proton_dir" \
COMPAT_DIR="$compat_dir" bash "$script_dir/build.sh"

if [[ -z "$override" ]]; then
    STEAM_COMPAT_CLIENT_INSTALL_PATH="$steam_dir" STEAM_COMPAT_DATA_PATH="$compat_dir" \
        "$proton_dir/proton" runinprefix reg.exe add \
        'HKCU\Software\Wine\DllOverrides' /v winhttp /t REG_SZ /d native,builtin /f
    owned_override=yes
fi

install -D -m 644 "$project_dir/build/PlanetbaseTweaks.dll" "$plugin"
old_proof="$game_dir/BepInEx/plugins/PlanetbaseModProof.dll"
if hash_matches "$old_proof" "$old_proof_hash"; then
    rm -- "$old_proof"
fi
printf 'owned_loader=%s\nowned_override=%s\nplugin_hash=%s\n' \
    "$owned_loader" "$owned_override" \
    "$(sha256sum "$plugin" | cut -d ' ' -f 1)" > "$marker"
echo "Planetbase Tweaks installed. Launch Planetbase normally from Steam."
echo "Press Esc during the new-game colony ship landing to skip it."
echo "Build a Factory to unlock the Datacenter in Build Interior."
