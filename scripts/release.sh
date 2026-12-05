#!/usr/bin/env bash
set -euo pipefail
source "$(dirname -- "${BASH_SOURCE[0]}")/paths.sh"

bash "$PROJECT_DIR/scripts/build.sh" --no-deploy
version="$(cd -- "$PROJECT_DIR" && node -p 'require("./package.json").version')"
release_dir="$PROJECT_DIR/release"
archive="$release_dir/$PLUGIN_NAME-$version.zip"
mkdir -p -- "$release_dir"
zip -q -j "$archive" "$BUILD_DLL"
printf 'Created %s\n' "$archive"
