#!/usr/bin/env bash
set -euo pipefail

# Parse the whole operation before git pull can replace this script on disk.
main() {
    script_dir="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)"
    project_dir="$(cd -- "$script_dir/.." && pwd)"
    steam_dir="${STEAM_DIR:-/home/jack/.steam/debian-installation}"
    game_dir="${PLANETBASE_DIR:-$steam_dir/steamapps/common/Planetbase}"
    marker="$game_dir/BepInEx/.planetbase-tweaks-install"
    plugin="$game_dir/BepInEx/plugins/PlanetbaseTweaks.dll"

    command -v git >/dev/null || { echo "Git is required. Install Git and clone the repository first." >&2; exit 1; }
    repo_root="$(git -C "$project_dir" rev-parse --show-toplevel)" || {
        echo "Update requires a Git clone; a downloaded ZIP cannot use git pull." >&2
        exit 1
    }
    [[ "$(cd -- "$repo_root" && pwd)" == "$project_dir" ]] || {
        echo "This project must be the root of its Git checkout." >&2
        exit 1
    }
    git -C "$project_dir" symbolic-ref --quiet HEAD >/dev/null || {
        echo "Check out a branch before updating." >&2
        exit 1
    }
    git -C "$project_dir" rev-parse --verify '@{upstream}' >/dev/null 2>&1 || {
        echo "This branch needs a tracking branch. Set its upstream before updating." >&2
        exit 1
    }
    [[ -z "$(git -C "$project_dir" status --porcelain --untracked-files=normal)" ]] || {
        echo "Commit or stash local changes (including untracked files) before updating." >&2
        exit 1
    }
    if pgrep -f '[P]lanetbase.exe' >/dev/null; then
        echo "Close Planetbase before updating." >&2
        exit 1
    fi

    echo "Checking for Planetbase Tweaks updates..."
    git -C "$project_dir" pull --ff-only --no-rebase --no-autostash
    revision="$(git -C "$project_dir" rev-parse HEAD)"
    if [[ -f "$marker" && -f "$plugin" ]]; then
        installed_revision="$(sed -n 's/^source_revision=//p' "$marker")"
        installed_hash="$(sed -n 's/^plugin_hash=//p' "$marker")"
        if [[ "$installed_revision" == "$revision" &&
              "$installed_hash" == "$(sha256sum "$plugin" | cut -d ' ' -f 1)" ]]; then
            echo "Planetbase Tweaks is already up to date; no rebuild needed."
            exit 0
        fi
    fi

    echo "Building and installing the current revision..."
    # Run the installer from disk after pulling, so updates to it take effect now.
    if ! bash "$project_dir/install.sh"; then
        echo "Installation failed. Fix the reported problem and run update.sh again to retry." >&2
        exit 1
    fi
    printf 'source_revision=%s\n' "$revision" >> "$marker"
    echo "Planetbase Tweaks updated to ${revision:0:7}. Launch normally from Steam."
}

main "$@"; exit
