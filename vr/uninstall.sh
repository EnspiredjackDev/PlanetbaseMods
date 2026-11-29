#!/usr/bin/env bash
set -euo pipefail
vr_dir="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)"
exec python3 "$vr_dir/scripts/manage.py" uninstall "$@"
