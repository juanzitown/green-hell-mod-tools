PROJECT_DIR="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.." && pwd)"
STEAM_ROOT="${STEAM_ROOT:-${HOME}/.local/share/Steam}"
GAME_DIR="${GREEN_HELL_DIR:-${STEAM_ROOT}/steamapps/common/Green Hell}"
PLUGIN_NAME=GHTimers
BUILD_DLL="$PROJECT_DIR/build/$PLUGIN_NAME.dll"
INSTALLED_DLL="$GAME_DIR/BepInEx/plugins/$PLUGIN_NAME/$PLUGIN_NAME.dll"
