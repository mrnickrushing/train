#!/usr/bin/env bash
# Builds the signed Google Play App Bundle (android/ironhorse.aab) with Unity in batch mode, so no dialog can stall
# it (the dependency resolver the AdMob plugin runs before each Android build asks to resolve; batch mode accepts).
# The project must not be open in an Editor: use a second worktree so the main Editor stays on iOS:
#   git worktree add ../train-android && ../train-android/Tools/android-build.sh
# The upload key stays outside the repo: ~/.android-keys/ironhorse-upload.{jks,properties} (back them up: Play only
# accepts bundles signed with this key, though Play support can reset a lost upload key).
# The version code is the commit count, so it grows with every merge; override with ANDROID_VERSION_CODE.
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
KEYS="${ANDROID_KEY_PROPERTIES:-$HOME/.android-keys/ironhorse-upload.properties}"
[ -r "$KEYS" ] || { echo "missing upload key properties: $KEYS"; exit 1; }
if unity status 2>/dev/null | awk -v r="$ROOT" '$3 == r' | grep -q .; then
  echo "close the Editor that has $ROOT open first (batch mode needs the project to itself)"; exit 1
fi
UNITY="${UNITY:-$HOME/Unity/Hub/Editor/$(sed -n 's/^m_EditorVersion: //p' "$ROOT/ProjectSettings/ProjectVersion.txt")/Editor/Unity}"
prop() { sed -n "s/^$1=//p" "$KEYS"; }
export ANDROID_KEYSTORE="$(prop keystore)" ANDROID_KEY_ALIAS="$(prop alias)" ANDROID_KEYSTORE_PASSWORD="$(prop password)"
export ANDROID_VERSION_CODE="${ANDROID_VERSION_CODE:-$(git -C "$ROOT" rev-list --count HEAD)}"
LOG="$ROOT/android/build.log"
mkdir -p "$ROOT/android"
set +e
"$UNITY" -batchmode -quit -nographics -projectPath "$ROOT" -buildTarget Android \
  -executeMethod Ironhorse.EditorTools.BuildScript.BuildAndroid -logFile "$LOG"
code=$?
set -e
unset ANDROID_KEYSTORE_PASSWORD
grep "\[Ironhorse\] Android build" "$LOG" | tail -1 || true
grep -E "error CS|BUILD FAILED|What went wrong|^\* What went wrong" -A3 "$LOG" | head -20 || true
[ $code -eq 0 ] || { echo "Unity exited $code (full log: $LOG)"; exit $code; }
ls -lh "$ROOT/android/ironhorse.aab"
