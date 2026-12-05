#!/usr/bin/env bash
set -euo pipefail
source "$(dirname -- "${BASH_SOURCE[0]}")/paths.sh"

log_file="$GAME_DIR/BepInEx/LogOutput.log"
if [[ ! -f "$log_file" ]]; then
    printf 'BepInEx log not found: %s\n' "$log_file" >&2
    exit 1
fi

exec tail -n 100 -F -- "$log_file"
