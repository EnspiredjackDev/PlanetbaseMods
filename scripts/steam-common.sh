#!/usr/bin/env bash
# Shared Steam discovery for the Linux/Proton entry points. No Python dependency.

steam_vdf_values() {
    [[ -f "$1" ]] || return 0
    # Tokenize quoted VDF strings, ignoring comments and decoding escaped slashes
    # and quotes. Braces separate objects, so keys cannot pair across objects.
    awk -v wanted="$2" '
        function token(value) {
            if (!have_key) { key = value; have_key = 1; return }
            if (key == wanted || (wanted == "libraries" && (key == "path" || key ~ /^[0-9]+$/)))
                print value
            have_key = 0
        }
        {
            for (i = 1; i <= length($0); i++) {
                c = substr($0, i, 1)
                if (quoted) {
                    if (escaped) {
                        if (c != "\\" && c != "\"") value = value "\\"
                        value = value c; escaped = 0
                    } else if (c == "\\") escaped = 1
                    else if (c == "\"") { quoted = 0; token(value) }
                    else value = value c
                } else if (c == "/" && substr($0, i + 1, 1) == "/") break
                else if (c == "\"") { quoted = 1; value = "" }
                else if (c == "{" || c == "}") have_key = 0
            }
        }
    ' "$1"
}

find_steam_game() {
    local root library relative value manifest install_name candidate actual existing pass
    local -a roots=() registered=() fallbacks=() games=() candidates=()
    steam_libraries=()
    if [[ -n "${STEAM_DIR:-}" ]]; then
        roots=("$STEAM_DIR")
    else
        roots=("$HOME/.steam/steam" "$HOME/.steam/root" "$HOME/.steam/debian-installation"
            "${XDG_DATA_HOME:-$HOME/.local/share}/Steam"
            "$HOME/.var/app/com.valvesoftware.Steam/.local/share/Steam")
    fi
    steam_dir="${STEAM_DIR:-${roots[0]}}"
    for root in "${roots[@]}"; do
        [[ -d "$root" ]] || continue
        root="$(cd -- "$root" && pwd -P)"
        [[ ${#steam_libraries[@]} -gt 0 ]] || steam_dir="$root"
        steam_libraries+=("$root")
        for relative in steamapps/libraryfolders.vdf config/libraryfolders.vdf; do
            while IFS= read -r value; do
                [[ "$value" == /* && -d "$value" ]] || continue
                steam_libraries+=("$(cd -- "$value" && pwd -P)")
            done < <(steam_vdf_values "$root/$relative" libraries)
        done
    done
    for library in "${steam_libraries[@]}"; do
        manifest="$library/steamapps/appmanifest_403190.acf"
        if [[ "$(steam_vdf_values "$manifest" appid)" == 403190 ]]; then
            while IFS= read -r install_name; do
                [[ -n "$install_name" && "$install_name" != */* &&
                    "$install_name" != *\\* && "$install_name" != . && "$install_name" != .. ]] || continue
                registered+=("$library/steamapps/common/$install_name")
            done < <(steam_vdf_values "$manifest" installdir)
        fi
        fallbacks+=("$library/steamapps/common/Planetbase")
    done
    if [[ -n "${PLANETBASE_DIR:-}" ]]; then
        [[ -f "$PLANETBASE_DIR/Planetbase.exe" ]] || {
            echo "Planetbase.exe was not found in $PLANETBASE_DIR." >&2
            return 1
        }
        games=("$PLANETBASE_DIR")
    else
        # Prefer Steam manifests over leftover copies in conventional folders.
        for pass in manifest fallback; do
            if [[ "$pass" == manifest ]]; then candidates=("${registered[@]}")
            else candidates=("${fallbacks[@]}"); fi
            for candidate in "${candidates[@]}"; do
                [[ -f "$candidate/Planetbase.exe" ]] || continue
                actual="$(cd -- "$candidate" && pwd -P)"
                existing=no
                for value in "${games[@]}"; do
                    [[ "$value" != "$actual" ]] || existing=yes
                done
                [[ "$existing" == yes ]] || games+=("$actual")
            done
            [[ ${#games[@]} -eq 0 ]] || break
        done
    fi
    if [[ ${#games[@]} -eq 0 ]]; then
        echo "Planetbase was not found in Steam. Install it through Steam and launch it once, then retry. For a custom Steam setup, set STEAM_DIR or PLANETBASE_DIR." >&2
        return 1
    fi
    if [[ ${#games[@]} -gt 1 ]]; then
        echo "More than one Planetbase installation was found; set PLANETBASE_DIR to choose:" >&2
        printf '  %s\n' "${games[@]}" >&2
        return 1
    fi
    game_dir="$(cd -- "${games[0]}" && pwd -P)"
    echo "Planetbase folder: $game_dir"
}

set_proton_paths() {
    local library
    local game_library
    game_library="$(dirname -- "$(dirname -- "$(dirname -- "$game_dir")")")"
    proton_dir="${PROTON_DIR:-$steam_dir/steamapps/common/Proton 11.0}"
    compat_dir="${COMPAT_DIR:-$game_library/steamapps/compatdata/403190}"
    for library in "$game_library" "${steam_libraries[@]}"; do
        if [[ -z "${PROTON_DIR:-}" && ! -x "$proton_dir/proton" &&
            -x "$library/steamapps/common/Proton 11.0/proton" ]]; then
            proton_dir="$library/steamapps/common/Proton 11.0"
        fi
        if [[ -z "${COMPAT_DIR:-}" && ! -d "$compat_dir/pfx" &&
            -d "$library/steamapps/compatdata/403190/pfx" ]]; then
            compat_dir="$library/steamapps/compatdata/403190"
        fi
    done
}
