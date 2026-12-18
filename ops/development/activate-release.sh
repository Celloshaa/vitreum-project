#!/usr/bin/env bash
set -euo pipefail
umask 077

SOURCE_DIR="${1:?usage: activate-release.sh <artifact-directory> <expected-git-sha>}"
EXPECTED_SHA="${2:?usage: activate-release.sh <artifact-directory> <expected-git-sha>}"
STATE_ROOT="${VITREUM_STATE_ROOT:-/var/lib/developer/runtime/vitreum-development}"
RELEASES_ROOT="$STATE_ROOT/releases"
TARGET="$RELEASES_ROOT/$EXPECTED_SHA"
CURRENT_LINK="$STATE_ROOT/current"
PREVIOUS_LINK="$STATE_ROOT/previous"

[[ "$EXPECTED_SHA" =~ ^[0-9a-f]{40}$ ]] || {
  echo "invalid expected release SHA: $EXPECTED_SHA" >&2
  exit 65
}

manifest_sha() {
  python3 - "$1/manifest.json" <<'PY'
import json, sys
print(json.load(open(sys.argv[1], encoding="utf-8"))["git_sha"])
PY
}

validate_release() {
  local directory="$1"
  test -f "$directory/manifest.json" &&
    test -x "$directory/backend/Vitreum.Host" &&
    test -f "$directory/frontend/index.html" &&
    test -x "$directory/deployment/run-stack.sh" &&
    [[ "$(manifest_sha "$directory")" == "$EXPECTED_SHA" ]]
}

atomic_symlink() {
  local target="$1"
  local link="$2"
  local temporary
  temporary="$(mktemp -u "$(dirname "$link")/.$(basename "$link").XXXXXX")"
  ln -s "$target" "$temporary"
  mv -Tf "$temporary" "$link"
}

test -f "$SOURCE_DIR/manifest.json" || { echo "manifest missing" >&2; exit 66; }
actual_sha="$(manifest_sha "$SOURCE_DIR")"
[[ "$actual_sha" == "$EXPECTED_SHA" ]] || {
  echo "artifact SHA mismatch: expected $EXPECTED_SHA, got $actual_sha" >&2
  exit 65
}

mkdir -p "$RELEASES_ROOT"
if [[ -L "$TARGET" ]]; then
  echo "release target must not be a symlink: $TARGET" >&2
  exit 65
elif [[ -e "$TARGET" ]]; then
  validate_release "$TARGET" || {
    echo "existing release is incomplete or has a mismatched manifest: $TARGET" >&2
    exit 65
  }
else
  TMP="$(mktemp -d "$RELEASES_ROOT/.staging-$EXPECTED_SHA-XXXXXX")"
  trap 'rm -rf "${TMP:-}"' EXIT
  cp -a "$SOURCE_DIR"/. "$TMP"/
  chmod +x "$TMP/backend/Vitreum.Host" "$TMP/deployment/run-stack.sh" "$TMP/deployment/activate-release.sh"
  if [[ -f "$TMP/deployment/rollback-release.sh" ]]; then
    chmod +x "$TMP/deployment/rollback-release.sh"
  fi
  validate_release "$TMP" || {
    echo "artifact is incomplete: missing required release files" >&2
    exit 66
  }
  mv -T "$TMP" "$TARGET"
  TMP=""
  trap - EXIT
fi

if [[ -L "$CURRENT_LINK" ]]; then
  previous_target="$(realpath -e "$CURRENT_LINK")"
  if [[ "$previous_target" != "$TARGET" ]]; then
    [[ "$(dirname "$previous_target")" == "$RELEASES_ROOT" &&
       "$(basename "$previous_target")" =~ ^[0-9a-f]{40}$ &&
       "$(manifest_sha "$previous_target")" == "$(basename "$previous_target")" ]] || {
      echo "current release is not a recognized release directory: $previous_target" >&2
      exit 65
    }
    atomic_symlink "$previous_target" "$PREVIOUS_LINK"
  fi
elif [[ -e "$CURRENT_LINK" ]]; then
  echo "current release path must be a symlink: $CURRENT_LINK" >&2
  exit 65
fi

atomic_symlink "$TARGET" "$CURRENT_LINK"
printf '%s\n' "$TARGET"
