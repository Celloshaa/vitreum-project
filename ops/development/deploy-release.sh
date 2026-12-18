#!/usr/bin/env bash
set -euo pipefail
umask 077

ARCHIVE_SOURCE="${1:?usage: deploy-release.sh <archive|-> <expected-git-sha> <archive-sha256>}"
EXPECTED_SHA="${2:?usage: deploy-release.sh <archive|-> <expected-git-sha> <archive-sha256>}"
EXPECTED_CHECKSUM="${3:?usage: deploy-release.sh <archive|-> <expected-git-sha> <archive-sha256>}"
STATE_ROOT="${VITREUM_STATE_ROOT:-/var/lib/developer/runtime/vitreum-development}"
SERVICE="${VITREUM_DEPLOY_SERVICE:-vitreum-development.service}"
PUBLIC_HOST="${VITREUM_PUBLIC_HOST:-vitreum-dev.7x0.ir}"
PUBLIC_ORIGIN="${VITREUM_PUBLIC_ORIGIN:-https://vitreum-dev.7x0.ir}"
WAIT_SECONDS="${VITREUM_DEPLOY_WAIT_SECONDS:-150}"
MIN_FREE_DISK_MB="${VITREUM_DEPLOY_MIN_FREE_DISK_MB:-2048}"

[[ "$EXPECTED_SHA" =~ ^[0-9a-f]{40}$ ]] || {
  echo "invalid expected SHA: $EXPECTED_SHA" >&2
  exit 65
}
[[ "$EXPECTED_CHECKSUM" =~ ^[0-9a-f]{64}$ ]] || {
  echo "invalid expected archive checksum" >&2
  exit 65
}
[[ "$WAIT_SECONDS" =~ ^[1-9][0-9]*$ && "$MIN_FREE_DISK_MB" =~ ^[0-9]+$ ]] || {
  echo "invalid deployment bounds" >&2
  exit 66
}

mkdir -p "$STATE_ROOT/incoming"
exec 8>"$STATE_ROOT/deploy.lock"
if ! flock -n 8; then
  echo "another development deployment is active" >&2
  exit 73
fi

available_disk_mb="$(df -Pm "$STATE_ROOT" | awk 'NR == 2 {print $4}')"
[[ -n "$available_disk_mb" && "$available_disk_mb" -ge "$MIN_FREE_DISK_MB" ]] || {
  echo "insufficient free disk for deployment: ${available_disk_mb:-unknown} MiB available, ${MIN_FREE_DISK_MB} MiB required" >&2
  exit 75
}

ARCHIVE_TMP=""
EXTRACTED=""
cleanup() {
  local status=$?
  trap - EXIT INT TERM
  if [[ -n "$ARCHIVE_TMP" ]]; then rm -f "$ARCHIVE_TMP"; fi
  if [[ -n "$EXTRACTED" ]]; then rm -rf "$EXTRACTED"; fi
  exit "$status"
}
trap cleanup EXIT INT TERM

ARCHIVE_TMP="$(mktemp "$STATE_ROOT/incoming/.deploy-$EXPECTED_SHA-XXXXXX.tar.gz")"
if [[ "$ARCHIVE_SOURCE" == "-" ]]; then
  cat > "$ARCHIVE_TMP"
else
  test -f "$ARCHIVE_SOURCE" || { echo "artifact archive is missing: $ARCHIVE_SOURCE" >&2; exit 66; }
  cp "$ARCHIVE_SOURCE" "$ARCHIVE_TMP"
fi
actual_checksum="$(sha256sum "$ARCHIVE_TMP" | awk '{print $1}')"
[[ "$actual_checksum" == "$EXPECTED_CHECKSUM" ]] || {
  echo "artifact checksum mismatch: expected $EXPECTED_CHECKSUM, got $actual_checksum" >&2
  exit 65
}
unsafe_paths="$(tar -tzf "$ARCHIVE_TMP" | grep -E '(^/|(^|/)\.\.(/|$))' || true)"
if [[ -n "$unsafe_paths" ]]; then
  echo "artifact archive contains an unsafe path" >&2
  exit 65
fi

EXTRACTED="$(mktemp -d "$STATE_ROOT/incoming/.extract-$EXPECTED_SHA-XXXXXX")"
tar -xzf "$ARCHIVE_TMP" -C "$EXTRACTED" --no-same-owner
rm -f "$ARCHIVE_TMP"
ARCHIVE_TMP=""
manifest_sha="$(python3 - "$EXTRACTED/manifest.json" <<'PY'
import json, sys
print(json.load(open(sys.argv[1], encoding="utf-8"))["git_sha"])
PY
)"
[[ "$manifest_sha" == "$EXPECTED_SHA" ]] || {
  echo "artifact manifest SHA mismatch: expected $EXPECTED_SHA, got $manifest_sha" >&2
  exit 65
}

old_target="$(realpath -e "$STATE_ROOT/current")"
old_sha="$(basename "$old_target")"
[[ "$old_sha" =~ ^[0-9a-f]{40}$ ]] || {
  echo "current release is not a recognized release directory: $old_target" >&2
  exit 65
}

service_main_pid() {
  systemctl show -p MainPID --value "$SERVICE" 2>/dev/null || true
}

read_ready_sha() {
  python3 - "$STATE_ROOT/ready.json" <<'PY' 2>/dev/null || true
import json, sys
print(json.load(open(sys.argv[1], encoding="utf-8"))["git_sha"])
PY
}

restart_and_wait() {
  local expected_sha="$1"
  local previous_pid next_pid deadline
  previous_pid="$(service_main_pid)"
  [[ "$previous_pid" =~ ^[1-9][0-9]*$ ]] || {
    echo "development service is not running: $SERVICE" >&2
    return 1
  }
  local previous_cmdline
  previous_cmdline="$(tr '\0' ' ' < "/proc/$previous_pid/cmdline" 2>/dev/null || true)"
  if [[ "$previous_cmdline" != *run-stack.sh* ]]; then
    echo "development service main process is unexpected" >&2
    return 1
  fi
  kill -TERM "$previous_pid"
  deadline=$((SECONDS + WAIT_SECONDS))
  while (( SECONDS < deadline )); do
    next_pid="$(service_main_pid)"
    if [[ "$next_pid" =~ ^[1-9][0-9]*$ && "$next_pid" != "$previous_pid" ]] &&
       [[ -f "$STATE_ROOT/ready.json" ]] &&
       [[ "$(read_ready_sha)" == "$expected_sha" ]] &&
       curl -k --fail --silent --max-time 2 -H "Host: $PUBLIC_HOST" "$PUBLIC_ORIGIN/health/ready" >/dev/null 2>&1 &&
       curl -k --fail --silent --max-time 2 -H "Host: $PUBLIC_HOST" "$PUBLIC_ORIGIN/" >/dev/null 2>&1; then
      echo "release $expected_sha is ready on $PUBLIC_ORIGIN"
      return 0
    fi
    sleep 0.5
  done
  return 1
}

target="$(bash "$EXTRACTED/deployment/activate-release.sh" "$EXTRACTED" "$EXPECTED_SHA")"
if ! restart_and_wait "$EXPECTED_SHA"; then
  echo "release $EXPECTED_SHA failed readiness; restoring $old_sha" >&2
  if ! bash "$EXTRACTED/deployment/rollback-release.sh" >/dev/null; then
    echo "rollback activation failed; current symlink requires operator attention" >&2
    exit 76
  fi
  if ! restart_and_wait "$old_sha"; then
    echo "rollback to $old_sha failed readiness; service requires operator attention" >&2
    exit 77
  fi
  echo "release $EXPECTED_SHA failed and was rolled back to $old_sha" >&2
  exit 74
fi
printf '%s\n' "$target"
