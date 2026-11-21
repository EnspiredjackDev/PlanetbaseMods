#!/usr/bin/env bash
set -euo pipefail

steam_dir="${STEAM_DIR:-/home/jack/.steam/debian-installation}"
game_dir="${PLANETBASE_DIR:-$steam_dir/steamapps/common/Planetbase}"
proton_dir="${PROTON_DIR:-$steam_dir/steamapps/common/Proton 11.0}"
compat_dir="${COMPAT_DIR:-$steam_dir/steamapps/compatdata/403190}"
marker="$game_dir/BepInEx/.planetbase-tweaks-install"
manifest="$game_dir/BepInEx/.planetbase-tweaks-files"
legacy_plugin_hash="9096b40c152f2ee7a33bb07e8ea228b3f0248bfbefeb279620fbdfad5e2e55fe"
plugin="$game_dir/BepInEx/plugins/PlanetbaseTweaks.dll"

if pgrep -f '[P]lanetbase.exe' >/dev/null; then
    echo "Close Planetbase before uninstalling." >&2
    exit 1
fi

if [[ ! -f "$marker" ]]; then
    echo "No install record found; nothing was removed."
    exit 0
fi

installed_hash="$(sed -n 's/^plugin_hash=\([0-9a-f]\{64\}\)$/\1/p' "$marker" | head -n 1)"
if [[ -f "$plugin" ]]; then
    if [[ "$(sha256sum "$plugin" | cut -d ' ' -f 1)" == "${installed_hash:-$legacy_plugin_hash}" ]]; then
        rm -- "$plugin"
    else
        echo "PlanetbaseTweaks.dll differs from our installed copy; keeping it."
    fi
fi

owned_loader=no
owned_override=no
rg -q '^owned_loader=yes$' "$marker" && owned_loader=yes
rg -q '^owned_override=yes$' "$marker" && owned_override=yes

other_mods="$(find "$game_dir/BepInEx/plugins" "$game_dir/BepInEx/patchers" \
    -type f -print -quit 2>/dev/null || true)"
if [[ -n "$other_mods" ]]; then
    echo "Other BepInEx mods are installed; keeping their loader and winhttp override."
elif [[ "$owned_loader" == yes && -f "$manifest" ]]; then
    while IFS='  ' read -r expected relative; do
        [[ -n "$relative" ]] || continue
        installed_file="$game_dir/$relative"
        if [[ -f "$installed_file" ]] &&
           [[ "$(sha256sum "$installed_file" | cut -d ' ' -f 1)" == "$expected" ]]; then
            rm -- "$installed_file"
        fi
    done < "$manifest"
    rmdir "$game_dir/BepInEx/core" 2>/dev/null || true
    echo "Removed our unmodified loader files. BepInEx log/config files were kept."
else
    echo "Removed the mod; loader files were not recorded as ours, so they were kept."
fi

if [[ "$owned_override" == yes && -z "$other_mods" && -x "$proton_dir/proton" ]]; then
    override="$(STEAM_COMPAT_CLIENT_INSTALL_PATH="$steam_dir" \
        STEAM_COMPAT_DATA_PATH="$compat_dir" "$proton_dir/proton" runinprefix \
        reg.exe query 'HKCU\Software\Wine\DllOverrides' /v winhttp 2>/dev/null || true)"
    if [[ "$override" =~ winhttp[[:space:]]+REG_SZ[[:space:]]+native,builtin ]]; then
        STEAM_COMPAT_CLIENT_INSTALL_PATH="$steam_dir" STEAM_COMPAT_DATA_PATH="$compat_dir" \
            "$proton_dir/proton" runinprefix reg.exe delete \
            'HKCU\Software\Wine\DllOverrides' /v winhttp /f
    fi
fi

rm -f -- "$marker" "$manifest"
rmdir "$game_dir/BepInEx/plugins" "$game_dir/BepInEx/patchers" \
    "$game_dir/BepInEx" 2>/dev/null || true
