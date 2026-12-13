#!/bin/bash
# Builds the Android APK (default) or the store App Bundle ("aab") into Builds/Android/.
# The Android tools refuse project paths with non-ASCII characters, so when the project lives
# under such a path it is cloned (APFS clone, Library included) to an ASCII temp folder, built
# there, and the clone is removed afterwards, also on failure.
# Extra arguments go to Unity, e.g. -development or -buildNumber 20.
# Environment: UNITY (editor binary), MARKSLASH_BUILD_NUMBER, MARKSLASH_KEYSTORE* (docs/BUILD.md).
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
UNITY="${UNITY:-/Applications/Unity/Hub/Editor/6000.5.6f1/Unity.app/Contents/MacOS/Unity}"

KIND=apk
if [[ "${1:-}" == "apk" || "${1:-}" == "aab" ]]; then
  KIND="$1"
  shift
fi
case "$KIND" in
  apk) METHOD=BuildAndroid ;;
  aab) METHOD=BuildAndroidBundle ;;
esac
ARTIFACT="MarkSlash.$KIND"

[[ -x "$UNITY" ]] || { echo "Unity not found: $UNITY (set UNITY)" >&2; exit 1; }

ARGS=("$@")
if [[ " ${ARGS[*]-} " != *" -buildNumber "* ]]; then
  BUILD_NUMBER="${MARKSLASH_BUILD_NUMBER:-$(git -C "$ROOT" rev-list --count HEAD 2>/dev/null || echo 1)}"
  ARGS+=(-buildNumber "$BUILD_NUMBER")
fi

mkdir -p "$ROOT/Logs" "$ROOT/Builds/Android"
LOG="$ROOT/Logs/build-android.log"

if LC_ALL=C grep -q '[^ -~]' <<<"$ROOT"; then
  WORK="$(mktemp -d /tmp/markslash-android.XXXXXX)"
  cleanup() { rm -rf "$WORK"; }
  trap cleanup EXIT
  trap 'exit 130' INT TERM
  echo "Project path has non-ASCII characters; building from a clone in $WORK"
  for d in Assets Packages ProjectSettings Library; do
    [[ -d "$ROOT/$d" ]] || continue
    cp -cR "$ROOT/$d" "$WORK/" 2>/dev/null || cp -R "$ROOT/$d" "$WORK/"
  done
  PROJECT="$WORK"
else
  PROJECT="$ROOT"
fi

echo "Building $ARTIFACT (log: $LOG)"
set +e
"$UNITY" -batchmode -quit -projectPath "$PROJECT" -logFile "$LOG" \
  -executeMethod "MarkSlash.Editor.BuildScript.$METHOD" ${ARGS[@]+"${ARGS[@]}"}
STATUS=$?
set -e

grep -h "MarkSlash build" "$LOG" | grep -v "Debug.Log\|LogError" || true
if [[ $STATUS -ne 0 || ! -f "$PROJECT/Builds/Android/$ARTIFACT" ]]; then
  echo "Android build failed (exit $STATUS). See $LOG" >&2
  exit 1
fi

if [[ "$PROJECT" != "$ROOT" ]]; then
  cp -f "$PROJECT/Builds/Android/$ARTIFACT" "$ROOT/Builds/Android/$ARTIFACT"
fi
ls -l "$ROOT/Builds/Android/$ARTIFACT"
