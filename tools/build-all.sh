#!/bin/bash
# Builds iOS (Xcode project), macOS, Windows and the Android APK into Builds/.
# --verify-ios also compiles the Xcode project without signing, in a temp folder that is removed.
# Other arguments go to Unity, e.g. -development or -buildNumber 20.
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
UNITY="${UNITY:-/Applications/Unity/Hub/Editor/6000.5.6f1/Unity.app/Contents/MacOS/Unity}"
export UNITY

VERIFY_IOS=0
ARGS=()
for a in "$@"; do
  if [[ "$a" == "--verify-ios" ]]; then VERIFY_IOS=1; else ARGS+=("$a"); fi
done
if [[ " ${ARGS[*]-} " != *" -buildNumber "* ]]; then
  ARGS+=(-buildNumber "${MARKSLASH_BUILD_NUMBER:-$(git -C "$ROOT" rev-list --count HEAD 2>/dev/null || echo 1)}")
fi

[[ -x "$UNITY" ]] || { echo "Unity not found: $UNITY (set UNITY)" >&2; exit 1; }
mkdir -p "$ROOT/Logs"
LOG="$ROOT/Logs/build-all.log"
FAILED=0

echo "Building iOS, macOS and Windows (log: $LOG)"
set +e
"$UNITY" -batchmode -quit -projectPath "$ROOT" -logFile "$LOG" \
  -executeMethod MarkSlash.Editor.BuildScript.BuildAppleAndWindows "${ARGS[@]}"
STATUS=$?
set -e
grep -h "MarkSlash build" "$LOG" | grep -v "Debug.Log\|LogError" || true
if [[ $STATUS -ne 0 ]]; then
  echo "iOS / macOS / Windows build failed (exit $STATUS). See $LOG" >&2
  FAILED=1
fi

if [[ $VERIFY_IOS -eq 1 && -d "$ROOT/Builds/iOS/Unity-iPhone.xcodeproj" ]]; then
  DERIVED="$(mktemp -d /tmp/markslash-xcode.XXXXXX)"
  trap 'rm -rf "$DERIVED"' EXIT
  trap 'exit 130' INT TERM
  echo "Compiling the Xcode project without signing (log: $ROOT/Logs/xcodebuild.log)"
  if xcodebuild -project "$ROOT/Builds/iOS/Unity-iPhone.xcodeproj" -scheme Unity-iPhone \
      -configuration Release -sdk iphoneos -destination 'generic/platform=iOS' \
      -derivedDataPath "$DERIVED" CODE_SIGNING_ALLOWED=NO build > "$ROOT/Logs/xcodebuild.log" 2>&1; then
    echo "xcodebuild: BUILD SUCCEEDED"
  else
    tail -20 "$ROOT/Logs/xcodebuild.log" >&2
    echo "xcodebuild failed. See $ROOT/Logs/xcodebuild.log" >&2
    FAILED=1
  fi
  rm -rf "$DERIVED"
fi

bash "$ROOT/tools/build-android.sh" apk "${ARGS[@]}" || FAILED=1

echo
du -sh "$ROOT"/Builds/* 2>/dev/null || true
exit $FAILED
