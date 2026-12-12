#!/usr/bin/env bash
set -euo pipefail
source "$(dirname -- "${BASH_SOURCE[0]}")/paths.sh"

shopt -s nullglob
sources=("$PROJECT_DIR"/src/*.cs)
if (( ${#sources[@]} == 0 )); then
    printf 'No plugin source found in %s/src. Use npm start to launch the game.\n' "$PROJECT_DIR" >&2
    exit 1
fi

compat_data="${GREEN_HELL_COMPAT_DATA:-$STEAM_ROOT/steamapps/compatdata/815370}"
proton_dir="${PROTON_DIR:-$STEAM_ROOT/steamapps/common/Proton 11.0}"
prefix="$compat_data/pfx"
wine="$proton_dir/files/bin/wine"
compiler="$prefix/drive_c/windows/Microsoft.NET/Framework64/v4.0.30319/csc.exe"
managed="$GAME_DIR/GH_Data/Managed"
core="$GAME_DIR/BepInEx/core"
references=(
    "$core/BepInEx.dll"
    "$core/0Harmony.dll"
    "$managed/Assembly-CSharp.dll"
    "$managed/UnityEngine.dll"
    "$managed/UnityEngine.CoreModule.dll"
    "$managed/UnityEngine.UIModule.dll"
    "$managed/UnityEngine.UI.dll"
    "$managed/UnityEngine.InputLegacyModule.dll"
    "$managed/UnityEngine.AIModule.dll"
    "$managed/UnityEngine.PhysicsModule.dll"
    "$managed/UnityEngine.TerrainPhysicsModule.dll"
    "$managed/UnityEngine.TextRenderingModule.dll"
)

for required in "$wine" "$compiler" "${references[@]}"; do
    if [[ ! -f "$required" ]]; then
        printf 'Missing required file: %s\n' "$required" >&2
        exit 1
    fi
done

windows_path() {
    local path="$1"
    printf 'Z:%s' "${path//\//\\}"
}

mkdir -p -- "$(dirname -- "$BUILD_DLL")"
args=(/nologo /target:library /langversion:6 "/out:$(windows_path "$BUILD_DLL")")
for reference in "${references[@]}"; do
    args+=("/reference:$(windows_path "$reference")")
done
for source_file in "${sources[@]}"; do
    args+=("$(windows_path "$source_file")")
done
WINEPREFIX="$prefix" WINEDEBUG=-all "$wine" "$compiler" "${args[@]}"

if [[ "${1:-}" != --no-deploy ]]; then
    install -Dm0644 -- "$BUILD_DLL" "$INSTALLED_DLL"
    printf 'Installed %s\n' "$INSTALLED_DLL"
fi
