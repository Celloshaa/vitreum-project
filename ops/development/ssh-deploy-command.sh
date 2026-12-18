#!/usr/bin/env bash
set -euo pipefail
umask 077

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
DEPLOY_SCRIPT="${VITREUM_DEPLOY_SCRIPT:-$SCRIPT_DIR/deploy-release.sh}"
command="${SSH_ORIGINAL_COMMAND:-}"

if [[ ! "$command" =~ ^deploy\ ([0-9a-f]{40})\ ([0-9a-f]{64})$ ]]; then
  echo "restricted deploy command required" >&2
  exit 64
fi

sha="${BASH_REMATCH[1]}"
checksum="${BASH_REMATCH[2]}"
exec bash "$DEPLOY_SCRIPT" - "$sha" "$checksum"
