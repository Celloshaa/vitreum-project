#!/usr/bin/env bash
set -euo pipefail
umask 077

SOURCE_DIR="${1:?usage: activate-release.sh <artifact-directory> <expected-git-sha>}"
EXPECTED_SHA="${2:?usage: activate-release.sh <artifact-directory> <expected-git-sha>}"
STATE_ROOT="${VITREUM_STATE_ROOT:-/var/lib/developer/runtime/vitreum-development}"
RELEASES_ROOT="$STATE_ROOT/releases"
TARGET="$RELEASES_ROOT/$EXPECTED_SHA"
TMP="$RELEASES_ROOT/.$EXPECTED_SHA.tmp"

test -f "$SOURCE_DIR/manifest.json" || { echo "manifest missing" >&2; exit 66; }
actual_sha="$(
  python3 - "$SOURCE_DIR/manifest.json" <<'PY'
import json, sys
print(json.load(open(sys.argv[1], encoding="utf-8"))["git_sha"])
PY
)"
[[ "$actual_sha" == "$EXPECTED_SHA" ]] || {
  echo "artifact SHA mismatch: expected $EXPECTED_SHA, got $actual_sha" >&2
  exit 65
}

mkdir -p "$RELEASES_ROOT"
rm -rf "$TMP"
mkdir -p "$TMP"
cp -a "$SOURCE_DIR"/. "$TMP"/
chmod +x "$TMP/backend/Vitreum.Host" "$TMP/deployment/run-stack.sh" "$TMP/deployment/activate-release.sh"
rm -rf "$TARGET"
mv "$TMP" "$TARGET"
ln -sfn "$TARGET" "$STATE_ROOT/current"
printf '%s\n' "$TARGET"
