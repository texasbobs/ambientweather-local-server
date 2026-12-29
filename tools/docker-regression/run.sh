#!/usr/bin/env bash
set -uo pipefail

if [[ $# -ne 1 ]]; then
  echo "Usage: $0 <built-image>" >&2
  exit 2
fi

IMAGE=$1
ARTIFACT_DIR=${ALS_TEST_ARTIFACT_DIR:-"${RUNNER_TEMP:-${TMPDIR:-/tmp}}/als-docker-regression"}
WAIT_SECONDS=${ALS_TEST_WAIT_SECONDS:-35}
mkdir -p "$ARTIFACT_DIR"
chmod 700 "$ARTIFACT_DIR"

WORK_DIR=$(mktemp -d)
CONTAINERS=()
FAILURES=0
PASS=0
FAIL=0

cleanup() {
  for container in "${CONTAINERS[@]}"; do
    docker rm -f "$container" >/dev/null 2>&1 || true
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

start_container() {
  local name=$1 mode=$2 config=$3 output=$4 config_mode=${5:-rw}
  local config_mount launch_output
  CONTAINERS+=("$name")
  config_mount="type=bind,src=$config,dst=/app/configuration.local.json"
  [[ $config_mode == ro ]] && config_mount+=",readonly"
  if launch_output=$(docker run --detach --name "$name" \
    --publish 127.0.0.1::8080 \
    --mount "$config_mount" \
    --mount "type=bind,src=$output,dst=/app/output" \
    "$IMAGE" "$mode" 2>&1); then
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
  identity=$(docker exec "$name" /bin/sh -c '
    for status in /proc/[0-9]*/status; do
      proc=${status%/status}
      command=$(tr "\000" " " <"$proc/cmdline" 2>/dev/null || true)
      case "$command" in
        *api/Api*)
          awk "/^Uid:/{u=\$3}/^Gid:/{g=\$3}END{print u \":\" g}" "$status"
          exit 0
          ;;
      esac
    done
    exit 1
  ' 2>/dev/null || true)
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

CONFIG="$WORK_DIR/configuration.local.json"
OUTPUT="$WORK_DIR/output"
mkdir -m 700 "$OUTPUT"
make_config "$CONFIG"

echo "Testing image: $IMAGE"
echo "Synthetic configuration contains no credentials; cloud enrichment is disabled."

# Read-only mount regression: startup must succeed and leave the host file untouched.
RO_CONFIG="$WORK_DIR/configuration-readonly.json"
cp "$CONFIG" "$RO_CONFIG"
chmod 444 "$RO_CONFIG"
RO_HASH_BEFORE=$(sha256sum "$RO_CONFIG" | awk '{print $1}')
RO_PERMISSIONS_BEFORE=$(stat -c '%a:%u:%g' "$RO_CONFIG")
RO_NAME=$(new_name readonly)
if start_container "$RO_NAME" api "$RO_CONFIG" "$OUTPUT" ro; then
  RO_PORT=$(wait_for_metrics "$RO_NAME" || true)
  if [[ -n $RO_PORT ]]; then
    record_pass "read-only config mount allowed API startup"
    verify_local_ingestion "$RO_PORT" "read-only config mode"
  else
    record_failure "read-only config mount did not reach the metrics endpoint"
    capture_container_diagnostics "$RO_NAME" readonly-startup
  fi
else
  record_failure "container could not be launched with read-only config mount"
  capture_container_diagnostics "$RO_NAME" readonly-startup
fi
RO_HASH_AFTER=$(sha256sum "$RO_CONFIG" | awk '{print $1}')
RO_PERMISSIONS_AFTER=$(stat -c '%a:%u:%g' "$RO_CONFIG")
if [[ $RO_HASH_BEFORE == "$RO_HASH_AFTER" && $RO_PERMISSIONS_BEFORE == "$RO_PERMISSIONS_AFTER" ]]; then
  record_pass "read-only config bytes, mode, and host ownership remained unchanged"
else
  record_failure "read-only config bytes, mode, or host ownership changed"
fi

# Exercise the existing api mode with a writable synthetic config so later checks
# still run when the known read-only startup defect is present.
API_NAME=$(new_name api)
if start_container "$API_NAME" api "$CONFIG" "$OUTPUT"; then
  API_PORT=$(wait_for_metrics "$API_NAME" || true)
  if [[ -n $API_PORT ]]; then
    record_pass "api entrypoint mode reached the metrics endpoint"
    verify_local_ingestion "$API_PORT" "api entrypoint mode"
    verify_effective_app_identity "$API_NAME" "api entrypoint mode"
    if docker exec --user 1017:1017 "$API_NAME" /bin/sh -c 'touch /app/output/.als-write-check && rm /app/output/.als-write-check' 2>/dev/null; then
      record_pass "awuser can write to the configured output mount"
    else
      record_failure "awuser cannot write to the configured output mount"
    fi
    OUTPUT_OWNER=$(docker exec "$API_NAME" stat -c '%u:%g' /app/output 2>/dev/null || true)
    if [[ $OUTPUT_OWNER == 1017:1017 ]]; then
      record_pass "output mount is owned by UID/GID 1017:1017 inside the container"
    else
      record_failure "output mount owner was '${OUTPUT_OWNER:-unavailable}', expected 1017:1017"
    fi
  else
    record_failure "api entrypoint mode did not reach the metrics endpoint"
    capture_container_diagnostics "$API_NAME" api-startup
  fi
else
  record_failure "api entrypoint mode failed to launch"
  capture_container_diagnostics "$API_NAME" api-startup
fi

# Exercise pyroscope mode independently; use the same safe local-only config.
PYRO_NAME=$(new_name pyroscope)
if start_container "$PYRO_NAME" pyroscope "$CONFIG" "$OUTPUT"; then
  PYRO_PORT=$(wait_for_metrics "$PYRO_NAME" || true)
  if [[ -n $PYRO_PORT ]]; then
    record_pass "pyroscope entrypoint mode reached the metrics endpoint"
    verify_local_ingestion "$PYRO_PORT" "pyroscope entrypoint mode"
    verify_effective_app_identity "$PYRO_NAME" "pyroscope entrypoint mode"
  else
    record_failure "pyroscope entrypoint mode did not reach the metrics endpoint"
    capture_container_diagnostics "$PYRO_NAME" pyroscope-startup
  fi
else
  record_failure "pyroscope entrypoint mode failed to launch"
  capture_container_diagnostics "$PYRO_NAME" pyroscope-startup
fi

# Inspect image contents without invoking its entrypoint.
if docker run --rm --entrypoint /bin/sh "$IMAGE" -c 'test -f /app/configuration.local.json' >/dev/null 2>&1; then
  record_pass "bundled configuration exists at the application loader path"
else
  record_failure "bundled configuration is missing at /app/configuration.local.json"
  docker run --rm --entrypoint /bin/sh "$IMAGE" -c 'find /app -maxdepth 3 -name configuration.local.json -print' 2>&1 | safe_text >"$ARTIFACT_DIR/bundled-config-path.txt" || true
  cat "$ARTIFACT_DIR/bundled-config-path.txt"
fi

if docker run --rm --entrypoint /bin/sh "$IMAGE" -c 'test -d /app/data' >/dev/null 2>&1; then
  record_pass "image contains the expected /app/data directory"
else
  record_failure "image is missing the expected /app/data directory"
  docker run --rm --entrypoint /bin/sh "$IMAGE" -c 'find /app -maxdepth 1 -type d -print' 2>&1 | safe_text >"$ARTIFACT_DIR/data-directory-path.txt" || true
  cat "$ARTIFACT_DIR/data-directory-path.txt"
fi

printf '\nSummary: %s passed, %s failed.\n' "$PASS" "$FAIL"
if (( FAILURES > 0 )); then
  echo "Container regressions failed. Known current-image defects are reported as failures; no expected-failure allowance is used."
  exit 1
fi
