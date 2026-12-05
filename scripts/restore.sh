#!/usr/bin/env bash
set -euo pipefail
source "$(dirname -- "${BASH_SOURCE[0]}")/paths.sh"

if [[ -f "$INSTALLED_DLL" ]]; then
    rm -- "$INSTALLED_DLL"
    printf 'Removed %s\n' "$INSTALLED_DLL"
else
    printf 'Plugin is not installed at %s\n' "$INSTALLED_DLL"
fi
