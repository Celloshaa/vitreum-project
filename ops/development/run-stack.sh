#!/usr/bin/env bash
set -euo pipefail
umask 077

RELEASE_ROOT="${VITREUM_RELEASE_ROOT:?VITREUM_RELEASE_ROOT is required}"
STATE_ROOT="${VITREUM_STATE_ROOT:-/var/lib/developer/runtime/vitreum-development}"
PYTHON_BIN="${VITREUM_PYTHON_BIN:-/var/lib/developer/repositories/vitreum/poc/instagram_connection/.venv/bin/python}"
PROJECTION_ROOT="$RELEASE_ROOT/runtime/projection"
NODE_BIN="$RELEASE_ROOT/runtime/node/bin/node"
NODE_LIBRARY_ROOT="$RELEASE_ROOT/runtime/node/lib"
PROJECTION_SERVER="$PROJECTION_ROOT/server.mjs"
PROJECTION_ASSET_ROOT="$PROJECTION_ROOT/assets"
ZERNIO_KEY_FILE="${VITREUM_ZERNIO_KEY_FILE:-/var/lib/developer/repositories/vitreum/private/credentials/zernio.api_key}"
ZERNIO_KEY_2_FILE="${VITREUM_ZERNIO_KEY_2_FILE:-/var/lib/developer/repositories/vitreum/private/credentials/instagramProvider_2}"
GOOGLE_OAUTH_CREDENTIAL_FILE="${VITREUM_GOOGLE_OAUTH_CREDENTIAL_FILE:-/var/lib/developer/repositories/vitreum/private/credentials/google.oauth-web.json}"
WORKERS_AI_TOKEN_FILE="${VITREUM_WORKERS_AI_TOKEN_FILE:-/var/lib/developer/instance/credentials/workers_ai.backup}"
WORKERS_AI_CONFIG_FILE="${VITREUM_WORKERS_AI_CONFIG_FILE:-/var/lib/developer/instance/workers-ai.json}"
OPENROUTER_KEY_FILE="${VITREUM_OPENROUTER_KEY_FILE:-/var/lib/developer/instance/credentials/vitreum_openrouter_key}"
TLS_CERT="${VITREUM_TLS_CERT:-/var/lib/developer/runtime/vitreum/tls/origin.crt}"
TLS_KEY="${VITREUM_TLS_KEY:-/var/lib/developer/runtime/vitreum/tls/origin.key}"

PGROOT="$RELEASE_ROOT/postgres/root"
PGBIN="$PGROOT/usr/lib/postgresql/15/bin"
PGDATA="$STATE_ROOT/postgres-data"
PGSOCKET="$STATE_ROOT/postgres-socket"
LOG_DIR="$STATE_ROOT/logs"
SECRETS_DIR="$STATE_ROOT/secrets"
PROFILES_ROOT="$STATE_ROOT/browser-profiles"
READY_FILE="$STATE_ROOT/ready.json"
PG_SHARED_BUFFERS="${VITREUM_PG_SHARED_BUFFERS:-64MB}"
PG_MAX_CONNECTIONS="${VITREUM_PG_MAX_CONNECTIONS:-30}"
PG_WORK_MEM="${VITREUM_PG_WORK_MEM:-2MB}"
PG_MAINTENANCE_WORK_MEM="${VITREUM_PG_MAINTENANCE_WORK_MEM:-32MB}"
BACKEND_POOL_MAX="${VITREUM_BACKEND_DB_POOL_MAX:-20}"
MIN_FREE_DISK_MB="${VITREUM_MIN_FREE_DISK_MB:-1024}"

[[ "$MIN_FREE_DISK_MB" =~ ^[0-9]+$ ]] || {
  echo "invalid VITREUM_MIN_FREE_DISK_MB: $MIN_FREE_DISK_MB" >&2
  exit 66
}
mkdir -p "$STATE_ROOT" "$PGSOCKET" "$LOG_DIR" "$SECRETS_DIR" "$PROFILES_ROOT"
chmod 700 "$PGSOCKET"
available_disk_mb="$(df -Pm "$STATE_ROOT" | awk 'NR == 2 {print $4}')"
[[ -n "$available_disk_mb" && "$available_disk_mb" -ge "$MIN_FREE_DISK_MB" ]] || {
  echo "insufficient free disk for Development state root: ${available_disk_mb:-unknown} MiB available, ${MIN_FREE_DISK_MB} MiB required" >&2
  exit 75
}
exec 9>"$STATE_ROOT/runtime.lock"
if ! flock -n 9; then
  echo "development runtime already active" >&2
  exit 73
fi
rm -f "$READY_FILE"

for required in "$RELEASE_ROOT/backend/Vitreum.Host" "$RELEASE_ROOT/frontend/index.html" "$RELEASE_ROOT/deployment/Caddyfile" "$RELEASE_ROOT/manifest.json" "$PGBIN/initdb" "$PGBIN/pg_ctl" "$PGBIN/postgres" "$PYTHON_BIN" "$ZERNIO_KEY_FILE" "$ZERNIO_KEY_2_FILE" "$WORKERS_AI_TOKEN_FILE" "$WORKERS_AI_CONFIG_FILE" "$TLS_CERT" "$TLS_KEY"; do
  test -e "$required" || { echo "missing runtime dependency: $required" >&2; exit 66; }
done
for required in "$NODE_BIN" "$NODE_LIBRARY_ROOT/libatomic.so.1" "$PROJECTION_SERVER" "$PROJECTION_ASSET_ROOT/viewer.js" "$PROJECTION_ASSET_ROOT/viewer.css" "$PROJECTION_ASSET_ROOT/media-worker.js" "$PROJECTION_ASSET_ROOT/audio-worklet.js"; do
  test -e "$required" || { echo "missing projection runtime dependency: $required" >&2; exit 66; }
done
for required in "$PGROOT/usr/lib/postgresql/15/lib/vector.so" "$PGROOT/usr/share/postgresql/15/extension/vector.control"; do
  test -e "$required" || { echo "missing pgvector runtime dependency: $required" >&2; exit 66; }
done

export LD_LIBRARY_PATH="$NODE_LIBRARY_ROOT:$PGROOT/usr/lib/x86_64-linux-gnu:$PGROOT/lib/x86_64-linux-gnu${LD_LIBRARY_PATH:+:$LD_LIBRARY_PATH}"
export PATH="$PGBIN:$PATH"

if [[ ! -s "$PGDATA/PG_VERSION" ]]; then
  mkdir -p "$PGDATA"
  chmod 700 "$PGDATA"
  "$PGBIN/initdb"     -D "$PGDATA"     -L "$PGROOT/usr/share/postgresql/15"     --auth-local=trust     --auth-host=trust     --encoding=UTF8     --locale=C     >"$LOG_DIR/initdb.log" 2>&1
fi

terminate_group() {
  local pid="${1:-}"
  local attempts="${2:-20}"
  local i
  [[ -n "$pid" ]] || return 0

  if kill -0 -- "-$pid" 2>/dev/null; then
    kill -TERM -- "-$pid" 2>/dev/null || true
    for ((i = 0; i < attempts; i++)); do
      kill -0 -- "-$pid" 2>/dev/null || break
      sleep 0.1
    done
    if kill -0 -- "-$pid" 2>/dev/null; then
      kill -KILL -- "-$pid" 2>/dev/null || true
    fi
  elif kill -0 "$pid" 2>/dev/null; then
    kill -TERM "$pid" 2>/dev/null || true
  fi
  wait "$pid" 2>/dev/null || true
}

stop_postgres() {
  local pid="${1:-}"
  local i
  [[ -n "$pid" ]] || return 0
  kill -0 "$pid" 2>/dev/null || return 0

  kill -INT "$pid" 2>/dev/null || true
  for ((i = 0; i < 50; i++)); do
    kill -0 "$pid" 2>/dev/null || break
    sleep 0.1
  done
  if kill -0 "$pid" 2>/dev/null; then
    while read -r child; do
      [[ -n "$child" ]] && kill -KILL "$child" 2>/dev/null || true
    done < <(ps -o pid= --ppid "$pid")
    kill -KILL "$pid" 2>/dev/null || true
  fi
  wait "$pid" 2>/dev/null || true
}

cleanup() {
  local status=$?
  trap - EXIT INT TERM
  set +e
  terminate_group "${caddy_pid:-}"
  terminate_group "${backend_pid:-}"
  terminate_group "${projection_pid:-}"
  terminate_group "${bridge_pid:-}" 70
  stop_postgres "${postgres_pid:-}"
  rm -f "$READY_FILE"
  [[ -n "${READY_TMP:-}" ]] && rm -f "$READY_TMP"
  exit "$status"
}
trap cleanup EXIT INT TERM

if "$PGBIN/pg_ctl" -D "$PGDATA" status >/dev/null 2>&1; then
  "$PGBIN/pg_ctl" -D "$PGDATA" -m fast stop >/dev/null
fi
setsid "$PGBIN/postgres" \
  -D "$PGDATA" \
  -h 127.0.0.1 \
  -p 55432 \
  -k "$PGSOCKET" \
  -c "shared_buffers=$PG_SHARED_BUFFERS" \
  -c "max_connections=$PG_MAX_CONNECTIONS" \
  -c "work_mem=$PG_WORK_MEM" \
  -c "maintenance_work_mem=$PG_MAINTENANCE_WORK_MEM" \
  >"$LOG_DIR/postgres.log" 2>&1 &
postgres_pid=$!

for _ in {1..40}; do
  if "$PGBIN/psql" -h 127.0.0.1 -p 55432 -d postgres -Atqc 'select 1' 2>/dev/null | grep -qx 1; then
    break
  fi
  sleep 0.25
done
"$PGBIN/psql" -h 127.0.0.1 -p 55432 -d postgres -Atqc 'select 1' | grep -qx 1
if ! "$PGBIN/psql" -h 127.0.0.1 -p 55432 -d postgres -Atqc "select 1 from pg_database where datname='vitreum_development'" | grep -qx 1; then
  "$PGBIN/createdb" -h 127.0.0.1 -p 55432 vitreum_development
fi

vector_version="$("$PGBIN/psql" \
  -h 127.0.0.1 \
  -p 55432 \
  -d vitreum_development \
  -v ON_ERROR_STOP=1 \
  -Atqc "create extension if not exists vector; select extversion from pg_extension where extname='vector';")"
[[ "$vector_version" == "1.0.0" ]] || {
  echo "unexpected pgvector version: ${vector_version:-missing}" >&2
  exit 66
}
unset vector_version

if [[ ! -s "$SECRETS_DIR/browser-bridge.secret" ]]; then
  "$PYTHON_BIN" - <<'PY' >"$SECRETS_DIR/browser-bridge.secret"
import secrets
print(secrets.token_urlsafe(48))
PY
  chmod 600 "$SECRETS_DIR/browser-bridge.secret"
fi
if [[ ! -s "$SECRETS_DIR/zernio-webhook.secret" ]]; then
  "$PYTHON_BIN" - <<'PY' >"$SECRETS_DIR/zernio-webhook.secret"
import secrets
print(secrets.token_urlsafe(48))
PY
  chmod 600 "$SECRETS_DIR/zernio-webhook.secret"
fi
if [[ ! -s "$SECRETS_DIR/zernio-webhook-2.secret" ]]; then
  "$PYTHON_BIN" - <<'PY' >"$SECRETS_DIR/zernio-webhook-2.secret"
import secrets
print(secrets.token_urlsafe(48))
PY
  chmod 600 "$SECRETS_DIR/zernio-webhook-2.secret"
fi
if [[ ! -s "$SECRETS_DIR/social-recovery.secret" ]]; then
  "$PYTHON_BIN" - <<'PY' >"$SECRETS_DIR/social-recovery.secret"
import secrets
print(secrets.token_urlsafe(48))
PY
  chmod 600 "$SECRETS_DIR/social-recovery.secret"
fi

export VITREUM_BROWSER_BRIDGE_SECRET
VITREUM_BROWSER_BRIDGE_SECRET="$(cat "$SECRETS_DIR/browser-bridge.secret")"
export VITREUM_BROWSER_BRIDGE_HOST=127.0.0.1
export VITREUM_BROWSER_BRIDGE_PORT=1811
export VITREUM_BROWSER_PROFILES_ROOT="$PROFILES_ROOT"
export VITREUM_BROWSER_SOCKS5_PORT=10808

export VITREUM_PROJECTION_HOST=127.0.0.1
export VITREUM_PROJECTION_PORT=1812
export VITREUM_PROJECTION_ASSET_ROOT="$PROJECTION_ASSET_ROOT"
export VITREUM_PUBLIC_ORIGIN=https://vitreum-dev.7x0.ir
export VITREUM_PROJECTION_BASE_URL=http://127.0.0.1:1812
export VITREUM_BROWSER_BRIDGE_BASE_URL=http://127.0.0.1:1811

setsid "$NODE_BIN" "$PROJECTION_SERVER" >"$LOG_DIR/projection.log" 2>&1 &
projection_pid=$!

for _ in {1..60}; do
  if curl --fail --silent --max-time 1 http://127.0.0.1:1812/health >/dev/null 2>&1; then
    break
  fi
  kill -0 "$projection_pid" 2>/dev/null || { cat "$LOG_DIR/projection.log" >&2; exit 70; }
  sleep 0.25
done
curl --fail --silent --max-time 2 http://127.0.0.1:1812/health >/dev/null

setsid "$RELEASE_ROOT/backend/Vitreum.Host" --browser-bridge >"$LOG_DIR/browser-bridge.log" 2>&1 &
bridge_pid=$!

for _ in {1..60}; do
  if curl --silent --max-time 1 http://127.0.0.1:1811/openapi.json >/dev/null 2>&1; then
    break
  fi
  kill -0 "$bridge_pid" 2>/dev/null || { cat "$LOG_DIR/browser-bridge.log" >&2; exit 70; }
  sleep 0.25
done
curl --fail --silent --max-time 2 http://127.0.0.1:1811/openapi.json >/dev/null

mapfile -t workers_ai_values < <("$PYTHON_BIN" - "$WORKERS_AI_CONFIG_FILE" <<'PY'
import json
import sys

with open(sys.argv[1], encoding="utf-8") as config_file:
    config = json.load(config_file)

matches = [
    item for item in (config.get("backups") or [])
    if item.get("credential_id") == "workers_ai.backup"
]
if len(matches) != 1:
    raise SystemExit("Workers AI config must contain exactly one workers_ai.backup account")

account_id = str(matches[0].get("account_id") or "").strip()
if not account_id:
    raise SystemExit("workers_ai.backup account_id is missing")

print(account_id)
PY
)
[[ ${#workers_ai_values[@]} -eq 1 && -n "${workers_ai_values[0]}" && -s "$WORKERS_AI_TOKEN_FILE" ]] || {
  echo "invalid workers_ai.backup configuration" >&2
  exit 66
}
export AI__Cloudflare__AccountId="${workers_ai_values[0]}"
export AI__Cloudflare__ApiTokenFile="$WORKERS_AI_TOKEN_FILE"
export AI__Models__Embedding='baai/bge-m3'
export AI__EmbeddingProvider=openrouter
export AI__Models__EmbeddingDimensions=1024
export AI__Models__Transcription='@cf/openai/whisper-large-v3-turbo'
export AI__ChatProfiles__default__Input__Text=true
export AI__ChatProfiles__default__Input__Images=true
export AI__ChatProfiles__default__Output__Text=true
export AI__ChatProfiles__default__Output__StructuredJson=true
AI_CHAT_ROUTE_ACTION_NEED_PROFILE=''
AI_CHAT_ROUTE_ARGS=()
export AI__Provider=openrouter
export AI__OpenRouter__ApiKeyFile="$OPENROUTER_KEY_FILE"
export AI__OpenRouter__BaseUrl='https://openrouter.ai/api/v1'
export AI__Models__Chat='deepseek/deepseek-v4.1-flash-20261214'
export AI__ChatProfiles__default__ContextWindowTokens=1000000
export AI__ChatProfiles__cloudflare_0__Provider=cloudflare-workers-ai
export AI__ChatProfiles__cloudflare_0__Model='@cf/qwen/qwen3.8-27b'
export AI__ChatProfiles__cloudflare_0__Input__Images=true
export AI__ChatProfiles__cloudflare_0__Output__StructuredJson=true
export AI__ChatProfiles__cloudflare_0__CloudflareAccountId="$AI__Cloudflare__AccountId"
export AI__ChatProfiles__cloudflare_0__CloudflareApiTokenFile="$WORKERS_AI_TOKEN_FILE"
export AI__ChatProfiles__cloudflare_1__Provider=cloudflare-workers-ai
export AI__ChatProfiles__cloudflare_1__Model='@cf/qwen/qwen3.8-27b'
export AI__ChatProfiles__cloudflare_1__Input__Images=true
export AI__ChatProfiles__cloudflare_1__Output__StructuredJson=true
export AI__ChatProfiles__cloudflare_1__CloudflareAccountId=d4ff5ed4b6634ff292dfd81783597362
export AI__ChatProfiles__cloudflare_1__CloudflareApiTokenFile=/var/lib/developer/instance/credentials/cloudflare.owner
unset workers_ai_values

export ConnectionStrings__Default="Host=127.0.0.1;Port=55432;Database=vitreum_development;Username=developer;Maximum Pool Size=$BACKEND_POOL_MAX;Minimum Pool Size=0;Connection Idle Lifetime=60;Connection Pruning Interval=10"
export GoogleAuth__PublicOrigin="$VITREUM_PUBLIC_ORIGIN"
[[ -s "$GOOGLE_OAUTH_CREDENTIAL_FILE" ]] || {
  echo "missing Google OAuth credential bundle: $GOOGLE_OAUTH_CREDENTIAL_FILE" >&2
  exit 66
}
mapfile -t google_auth_values < <("$PYTHON_BIN" - "$GOOGLE_OAUTH_CREDENTIAL_FILE" <<'PY'
import json
import sys

with open(sys.argv[1], encoding="utf-8") as credential_file:
    web = (json.load(credential_file).get("web") or {})

client_id = str(web.get("client_id") or "").strip()
client_secret = str(web.get("client_secret") or "").strip()
if not client_id or not client_secret:
    raise SystemExit("Google OAuth credential bundle is missing web.client_id or web.client_secret")

print(client_id)
print(client_secret)
PY
)
[[ ${#google_auth_values[@]} -eq 2 && -n "${google_auth_values[0]}" && -n "${google_auth_values[1]}" ]] || {
  echo "invalid Google OAuth credential bundle: $GOOGLE_OAUTH_CREDENTIAL_FILE" >&2
  exit 66
}
export GoogleAuth__ClientId="${google_auth_values[0]}"
export GoogleAuth__ClientSecret="${google_auth_values[1]}"
unset google_auth_values
export VITREUM_ENVIRONMENT=development
export ZERNIO_PUBLIC_BASE=https://vitreum-dev.7x0.ir
export ZERNIO_CONNECT_DOMAIN="${ZERNIO_CONNECT_DOMAIN:-connect.vitreum-dev.7x0.ir}"
export ZERNIO_API_KEY
ZERNIO_API_KEY="$(cat "$ZERNIO_KEY_FILE")"
export ZERNIO_API_KEY_2
ZERNIO_API_KEY_2="$(cat "$ZERNIO_KEY_2_FILE")"
export ZERNIO_WEBHOOK_SECRET
ZERNIO_WEBHOOK_SECRET="$(cat "$SECRETS_DIR/zernio-webhook.secret")"
export ZERNIO_WEBHOOK_SECRET_2
ZERNIO_WEBHOOK_SECRET_2="$(cat "$SECRETS_DIR/zernio-webhook-2.secret")"
export VITREUM_SOCIAL_RECOVERY_SECRET
VITREUM_SOCIAL_RECOVERY_SECRET="$(cat "$SECRETS_DIR/social-recovery.secret")"
export ASPNETCORE_URLS=http://127.0.0.1:5055
export ASPNETCORE_ENVIRONMENT=Development
export DOTNET_ENVIRONMENT=Development
export DOTNET_SYSTEM_NET_DISABLEIPV6=1

if [[ -n "$AI_CHAT_ROUTE_ACTION_NEED_PROFILE" ]]; then
  AI_CHAT_ROUTE_ARGS+=("AI__ChatRoutes__conversation.actionNeed=$AI_CHAT_ROUTE_ACTION_NEED_PROFILE")
fi
if (( ${#AI_CHAT_ROUTE_ARGS[@]} > 0 )); then
  setsid env "${AI_CHAT_ROUTE_ARGS[@]}" "$RELEASE_ROOT/backend/Vitreum.Host" >"$LOG_DIR/backend.log" 2>&1 &
else
  setsid "$RELEASE_ROOT/backend/Vitreum.Host" >"$LOG_DIR/backend.log" 2>&1 &
fi
backend_pid=$!

for _ in {1..1200}; do
  if curl --fail --silent --max-time 1 http://127.0.0.1:5055/health/ready >/dev/null 2>&1; then
    break
  fi
  kill -0 "$backend_pid" 2>/dev/null || { cat "$LOG_DIR/backend.log" >&2; exit 71; }
  sleep 0.25
done
curl --fail --silent --max-time 2 http://127.0.0.1:5055/health/ready >/dev/null

export VITREUM_FRONTEND_ROOT="$RELEASE_ROOT/frontend"
export VITREUM_TLS_CERT="$TLS_CERT"
export VITREUM_TLS_KEY="$TLS_KEY"

setsid /usr/bin/caddy run --config "$RELEASE_ROOT/deployment/Caddyfile" --adapter caddyfile   >"$LOG_DIR/caddy.log" 2>&1 &
caddy_pid=$!

for _ in {1..80}; do
  if curl -k --fail --silent --max-time 1     -H 'Host: vitreum-dev.7x0.ir'     https://127.0.0.1:8790/health/ready >/dev/null 2>&1; then
    break
  fi
  kill -0 "$caddy_pid" 2>/dev/null || { cat "$LOG_DIR/caddy.log" >&2; exit 72; }
  sleep 0.25
done
curl -k --fail --silent --max-time 2 -H 'Host: vitreum-dev.7x0.ir' https://127.0.0.1:8790/health/ready >/dev/null
curl -k --fail --silent --max-time 2 -H 'Host: vitreum-dev.7x0.ir' https://127.0.0.1:8790/ >/dev/null

READY_TMP="$STATE_ROOT/.ready.json.$$"
cp "$RELEASE_ROOT/manifest.json" "$READY_TMP"
mv -f "$READY_TMP" "$READY_FILE"
READY_TMP=""
if ! python3 "$RELEASE_ROOT/deployment/prune-builds.py" "$STATE_ROOT"; then
  echo "Build cleanup failed; the ready runtime remains running" >&2
fi
available_disk_mb="$(df -Pm "$STATE_ROOT" | awk 'NR == 2 {print $4}')"
echo "Vitreum Development runtime ready on origin port 8790 (${available_disk_mb:-unknown} MiB free)"

set +e
wait -n "$projection_pid" "$bridge_pid" "$backend_pid" "$caddy_pid"
status=$?
set -e
exit "$status"
