# Sourced by the other scripts: picks the Unity editor, build method and player path for the host OS.
# Override the editor with UNITY=/path/to/Unity.
UNITY_VERSION="$(sed -n 's/^m_EditorVersion: //p' ProjectSettings/ProjectVersion.txt)"

case "$(uname -s)" in
  Darwin)
    UNITY="${UNITY:-/Applications/Unity/Hub/Editor/$UNITY_VERSION/Unity.app/Contents/MacOS/Unity}"
    BUILD_METHOD="Snowbound.EditorTools.BuildScript.BuildMac"
    BUILD_OUT="Builds/macOS/SnowboundIgnite.app"
    PLAYER="Builds/macOS/SnowboundIgnite.app/Contents/MacOS/SNOWBOUND IGNITE"
    ;;
  Linux)
    if [ -z "${UNITY:-}" ]; then
      # Hub default, or the custom install folder set in Unity Hub > Preferences.
      UNITY="$HOME/Unity/Hub/Editor/$UNITY_VERSION/Editor/Unity"
      hub_path_file="$HOME/.config/UnityHub/secondaryInstallPath.json"
      if [ ! -x "$UNITY" ] && [ -f "$hub_path_file" ]; then
        hub_dir="$(tr -d '"\n' < "$hub_path_file")"
        [ -n "$hub_dir" ] && UNITY="$hub_dir/$UNITY_VERSION/Editor/Unity"
      fi
    fi
    BUILD_METHOD="Snowbound.EditorTools.BuildScript.BuildLinux"
    BUILD_OUT="Builds/Linux/SnowboundIgnite.x86_64"
    PLAYER="Builds/Linux/SnowboundIgnite.x86_64"
    ;;
  *)
    echo "Unsupported OS: $(uname -s)" >&2
    exit 1
    ;;
esac

[ -x "$UNITY" ] || [ "${NEED_UNITY:-1}" = 0 ] || {
  echo "Unity $UNITY_VERSION not found at $UNITY (install it via Unity Hub or set UNITY=...)" >&2
  exit 1
}
