#!/usr/bin/env bash
set -uo pipefail

if [[ $# -ne 1 ]]; then
  echo "Usage: $0 <built-image>" >&2
  exit 2
fi

if ! command -v docker >/dev/null 2>&1 || ! docker info >/dev/null 2>&1; then
  echo "Docker CLI and a usable Docker Engine are required." >&2
  exit 2
fi

IMAGE=$1
ARTIFACT_DIR=${ALS_TEST_ARTIFACT_DIR:-"${RUNNER_TEMP:-${TMPDIR:-/tmp}}/als-docker-regression"}
WAIT_SECONDS=${ALS_TEST_WAIT_SECONDS:-35}
if [[ ! $WAIT_SECONDS =~ ^[1-9][0-9]*$ ]]; then
  echo "ALS_TEST_WAIT_SECONDS must be a positive integer." >&2
  exit 2
fi
mkdir -p "$ARTIFACT_DIR"
chmod 700 "$ARTIFACT_DIR"

WORK_DIR=$(mktemp -d)
CONTAINERS=()
VOLUMES=()
FAILURES=0
PASS=0
FAIL=0

cleanup() {
  for container in "${CONTAINERS[@]}"; do
    docker rm -f "$container" >/dev/null 2>&1 || true
  done
  for volume in "${VOLUMES[@]}"; do
    docker volume rm "$volume" >/dev/null 2>&1 || true
  done
  rm -rf "$WORK_DIR"
}
trap cleanup EXIT

record_pass() {
  PASS=$((PASS + 1))
  printf 'PASS: %s\n' "$1"
}

record_failure() {
  FAIL=$((FAIL + 1))
  FAILURES=$((FAILURES + 1))
  printf 'FAIL: %s\n' "$1"
}

safe_text() {
  sed -E \
    -e 's/((api[_-]?key|application[_-]?key|passkey|authorization|password|token)[" =:]+)[^ ,"}]+/\1[REDACTED]/Ig' \
    -e 's/([0-9A-Fa-f]{2}:){5}[0-9A-Fa-f]{2}/[REDACTED-MAC]/g' \
    -e 's/(Bearer )[A-Za-z0-9._~+\/-]+/\1[REDACTED]/Ig'
}

capture_container_diagnostics() {
  local name=$1 label=$2 output
  output="$ARTIFACT_DIR/${label}.txt"
  {
    echo "case=$label"
    echo "container_state=$(docker inspect --format '{{.State.Status}} exit={{.State.ExitCode}}' "$name" 2>/dev/null || echo unavailable)"
    echo "container_logs_begin"
    docker logs --tail 100 "$name" 2>&1 || true
    echo "container_logs_end"
  } | safe_text >"$output"
  echo "Sanitized diagnostics: $output"
  tail -n 80 "$output"
}

new_name() {
  printf 'als-reg-%s-%s' "$$" "$1"
}

new_volume() {
  local volume
  volume=$(new_name "$1")
  docker volume create "$volume" >/dev/null
  VOLUMES+=("$volume")
  printf '%s\n' "$volume"
}

start_container() {
  local name=$1 config=$2 data_volume=$3 output_volume=$4 launch_output
  CONTAINERS+=("$name")
  if launch_output=$(docker run --detach --name "$name" \
    --publish 127.0.0.1::8080 \
    --mount "type=bind,src=$config,dst=/app/configuration.local.json,readonly" \
    --mount "type=volume,src=$data_volume,dst=/app/data" \
    --mount "type=volume,src=$output_volume,dst=/app/output" \
    "$IMAGE" api 2>&1); then
    return 0
  else
    printf '%s\n' "$launch_output" | safe_text >"$ARTIFACT_DIR/${name}-launch.txt"
    echo "Sanitized launch diagnostics: $ARTIFACT_DIR/${name}-launch.txt"
    cat "$ARTIFACT_DIR/${name}-launch.txt"
    return 1
  fi
}

container_port() {
  docker port "$1" 8080/tcp 2>/dev/null | sed -nE 's#.*:([0-9]+)$#\1#p' | head -n 1
}

wait_for_metrics() {
  local name=$1 port attempt
  port=$(container_port "$name")
  [[ -n $port ]] || return 1
  for ((attempt = 0; attempt < WAIT_SECONDS; attempt++)); do
    if curl --silent --show-error --fail --max-time 1 "http://127.0.0.1:${port}/metrics" -o /dev/null 2>/dev/null; then
      printf '%s\n' "$port"
      return 0
    fi
    if [[ $(docker inspect --format '{{.State.Running}}' "$name" 2>/dev/null || echo false) != true ]]; then
      return 1
    fi
    sleep 1
  done
  return 1
}

verify_local_ingestion() {
  local port=$1 label=$2 response metrics
  response=$(curl --silent --show-error --max-time 3 --output /dev/null --write-out '%{http_code}' \
    "http://127.0.0.1:${port}/api/ambientweather/metrics?dateutc=2026-01-02%2003%3A04%3A05&tempf=72.5" 2>/dev/null || true)
  if [[ $response != 200 ]]; then
    record_failure "$label local ingestion returned HTTP ${response:-no-response}, expected 200"
    return
  fi
  metrics=$(curl --silent --show-error --fail --max-time 3 "http://127.0.0.1:${port}/metrics" 2>/dev/null || true)
  if grep -Eq '^ambientweather_api_temperature_f\{[^}]*type="outdoor"[^}]*\} 72\.5([[:space:]]|$)' <<<"$metrics"; then
    record_pass "$label local ingestion returned HTTP 200 and published the temperature metric"
  else
    record_failure "$label local ingestion did not publish the expected temperature metric"
  fi
}

verify_effective_app_identity() {
  local name=$1 label=$2 identity
  identity=$(docker exec "$name" /bin/sh -c \
    'while read -r key real effective saved fs; do case "$key" in Uid:) uid=$effective ;; Gid:) gid=$effective ;; esac; done < /proc/1/status; printf "%s:%s\n" "$uid" "$gid"' 2>/dev/null || true)
  if [[ $identity == 1017:1017 ]]; then
    record_pass "$label API process effective UID/GID is 1017:1017"
  else
    record_failure "$label API process effective UID/GID was '${identity:-not found}', expected 1017:1017"
  fi
}

make_config() {
  cat >"$1" <<'JSON'
{
  "AmbientWeather": { "EnrichFromAmbientWeatherNetwork": false },
  "Observability": {
    "Metrics": { "Enabled": true },
    "Traces": { "Enabled": false },
    "Serilog": {
      "MinimumLevel": { "Default": "Warning" },
      "WriteTo": [ { "Name": "Console" } ]
    }
  }
}
JSON
}

CONFIG="$WORK_DIR/configuration-readonly.json"
make_config "$CONFIG"
chmod 444 "$CONFIG"
RO_HASH_BEFORE=$(sha256sum "$CONFIG" | awk '{print $1}')
RO_PERMISSIONS_BEFORE=$(stat -c '%a:%u:%g' "$CONFIG")
DATA_VOLUME=$(new_volume data)
OUTPUT_VOLUME=$(new_volume output)
API_NAME=$(new_name api)

echo "Testing image: $IMAGE"
echo "Synthetic configuration contains no credentials; cloud enrichment and traces are disabled."

if start_container "$API_NAME" "$CONFIG" "$DATA_VOLUME" "$OUTPUT_VOLUME"; then
  API_PORT=$(wait_for_metrics "$API_NAME" || true)
  if [[ -n $API_PORT ]]; then
    record_pass "read-only config mount allowed API startup"
    verify_local_ingestion "$API_PORT" "API mode"
    verify_effective_app_identity "$API_NAME" "API mode"
  else
    record_failure "API mode did not reach the metrics endpoint"
    capture_container_diagnostics "$API_NAME" api-startup
  fi

  if docker exec "$API_NAME" /bin/sh -c 'touch /app/data/.als-regression-marker /app/output/.als-output-marker' 2>/dev/null; then
    record_pass "non-root API process can write to persistent data and output volumes"
  else
    record_failure "API process cannot write to persistent data or output volumes"
  fi

  if docker stop --time 10 "$API_NAME" >/dev/null 2>&1 && [[ $(docker inspect --format '{{.State.ExitCode}}' "$API_NAME") == 0 ]]; then
    record_pass "container stopped cleanly after SIGTERM"
  else
    record_failure "container did not stop cleanly after SIGTERM"
  fi

  if docker start "$API_NAME" >/dev/null 2>&1; then
    RESTART_PORT=$(wait_for_metrics "$API_NAME" || true)
    if [[ -n $RESTART_PORT ]] && docker exec "$API_NAME" /bin/sh -c \
      'test -f /app/data/.als-regression-marker && test -f /app/output/.als-output-marker' 2>/dev/null; then
      record_pass "persistent data and output survived container restart"
      docker exec "$API_NAME" /bin/sh -c 'rm -f /app/data/.als-regression-marker /app/output/.als-output-marker' 2>/dev/null || true
    else
      record_failure "persistent data or output did not survive container restart"
      capture_container_diagnostics "$API_NAME" restart
    fi
  else
    record_failure "container could not restart after SIGTERM"
  fi
else
  record_failure "container failed to launch with a read-only configuration mount"
  capture_container_diagnostics "$API_NAME" api-startup
fi

RO_HASH_AFTER=$(sha256sum "$CONFIG" | awk '{print $1}')
RO_PERMISSIONS_AFTER=$(stat -c '%a:%u:%g' "$CONFIG")
if [[ $RO_HASH_BEFORE == "$RO_HASH_AFTER" && $RO_PERMISSIONS_BEFORE == "$RO_PERMISSIONS_AFTER" ]]; then
  record_pass "read-only config bytes, mode, and host ownership remained unchanged"
else
  record_failure "read-only config bytes, mode, or host ownership changed"
fi

if docker run --rm --entrypoint /bin/sh "$IMAGE" -c '
  set -eu
  test -x /app/api/Api
  test -r /app/configuration.local.json
  test -d /app/data
  test -d /app/output
  test ! -e /usr/bin/pyroscope
  test ! -e /app/.git
  test ! -e /app/AGENTS.md
  test ! -e /app/code-review-report.md
  test ! -e /app/.env
  for symbol in /app/api/*.pdb; do
    test ! -e "$symbol"
  done
' >/dev/null 2>&1; then
  record_pass "image contains expected runtime files and excludes build metadata, secrets and PDB symbols"
else
  record_failure "image contents do not match the reviewed runtime file set"
fi

docker history --no-trunc "$IMAGE" 2>&1 | safe_text >"$ARTIFACT_DIR/image-history.txt" || true

printf '\nSummary: %s passed, %s failed.\n' "$PASS" "$FAIL"
if (( FAILURES > 0 )); then
  echo "Container regressions failed; no known issue is allow-listed."
  exit 1
fi
