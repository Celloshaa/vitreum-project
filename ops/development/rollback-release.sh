#!/usr/bin/env bash
set -euo pipefail
umask 077

STATE_ROOT="${VITREUM_STATE_ROOT:-/var/lib/developer/runtime/vitreum-development}"
RELEASES_ROOT="$STATE_ROOT/releases"
CURRENT_LINK="$STATE_ROOT/current"
PREVIOUS_LINK="$STATE_ROOT/previous"

manifest_sha() {
  python3 - "$1/manifest.json" <<'PY'
import json, sys
print(json.load(open(sys.argv[1], encoding="utf-8"))["git_sha"])
PY
}

validate_link() {
  local link="$1"
  local resolved
  [[ -L "$link" ]] || { echo "rollback requires a release symlink: $link" >&2; exit 65; }
  resolved="$(realpath -e "$link")"
  [[ "$(dirname "$resolved")" == "$RELEASES_ROOT" &&
     "$(basename "$resolved")" =~ ^[0-9a-f]{40}$ &&
     -f "$resolved/manifest.json" &&
     "$(manifest_sha "$resolved")" == "$(basename "$resolved")" ]] || {
    echo "rollback target is not an intact release: $resolved" >&2
    exit 65
  }
  printf '%s\n' "$resolved"
}

atomic_symlink() {
  local target="$1"
  local link="$2"
  local temporary
  temporary="$(mktemp -u "$(dirname "$link")/.$(basename "$link").XXXXXX")"
  ln -s "$target" "$temporary"
  mv -Tf "$temporary" "$link"
}

current_target="$(validate_link "$CURRENT_LINK")"
previous_target="$(validate_link "$PREVIOUS_LINK")"
[[ "$current_target" != "$previous_target" ]] || {
  echo "rollback requires two distinct releases" >&2
  exit 65
}

atomic_symlink "$previous_target" "$CURRENT_LINK"
atomic_symlink "$current_target" "$PREVIOUS_LINK"
printf '%s\n' "$previous_target"
