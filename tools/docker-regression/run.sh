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
APP_VERSION=${ALS_TEST_APP_VERSION:-$(python3 - <<'PY'
import os
import xml.etree.ElementTree as ET

if os.environ.get("ALS_VERSION"):
    print(os.environ["ALS_VERSION"])
else:
    root = ET.parse("src/Directory.Build.props").getroot()
    for child in root.find("PropertyGroup"):
        if child.tag == "Version" and child.attrib.get("Condition") == "'$(Version)' == ''":
            print(child.text.strip())
            break
    else:
        raise SystemExit("Could not determine application version")
PY
)}
ARTIFACT_DIR=${ALS_TEST_ARTIFACT_DIR:-"${RUNNER_TEMP:-${TMPDIR:-/tmp}}/als-docker-regression"}
WAIT_SECONDS=${ALS_TEST_WAIT_SECONDS:-35}
if [[ ! $WAIT_SECONDS =~ ^[1-9][0-9]*$ ]]; then
  echo "ALS_TEST_WAIT_SECONDS must be a positive integer." >&2
  exit 2
fi
if ! mkdir -p "$ARTIFACT_DIR" || ! chmod 700 "$ARTIFACT_DIR"; then
  echo "Unable to prepare the private container regression artifact directory." >&2
  exit 2
fi

if ! WORK_DIR=$(mktemp -d); then
  echo "Unable to create the temporary container regression directory." >&2
  exit 2
fi
CONTAINERS=()
VOLUMES=()
TLS_SERVER_PID=
FAILURES=0
PASS=0
FAIL=0

cleanup() {
  local status=$? cleanup_failed=0
  trap - EXIT
  for container in "${CONTAINERS[@]}"; do
    if ! docker rm -f "$container" >/dev/null 2>&1; then
      cleanup_failed=1
    fi
  done
  for volume in "${VOLUMES[@]}"; do
    if ! docker volume rm "$volume" >/dev/null 2>&1; then
      cleanup_failed=1
    fi
  done
  if [[ -n $TLS_SERVER_PID ]] && kill -0 "$TLS_SERVER_PID" 2>/dev/null; then
    if ! kill "$TLS_SERVER_PID" 2>/dev/null; then
      cleanup_failed=1
    fi
    wait "$TLS_SERVER_PID" 2>/dev/null || true
  fi
  if ! rm -rf "$WORK_DIR"; then
    cleanup_failed=1
  fi
  if (( cleanup_failed )); then
    echo "FAIL: temporary container resource cleanup was incomplete." >&2
    if (( status == 0 )); then status=1; fi
  fi
  exit "$status"
}
trap cleanup EXIT
trap 'exit 129' HUP
trap 'exit 130' INT
trap 'exit 143' TERM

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
  local destination=$1 purpose=$2 volume
  volume=$(new_name "$purpose")
  if ! docker volume create "$volume" >/dev/null; then
    if docker volume inspect "$volume" >/dev/null 2>&1; then
      VOLUMES+=("$volume")
    fi
    record_failure "could not create the temporary $purpose volume"
    return 1
  fi
  VOLUMES+=("$volume")
  printf -v "$destination" '%s' "$volume"
}

start_container() {
  local name=$1 config=$2 data_volume=$3 output_volume=$4 launch_output
  CONTAINERS+=("$name")
  if launch_output=$(docker run --detach --name "$name" \
    --publish 127.0.0.1::8080 \
    --mount "type=bind,src=$config,dst=/app/configuration.local.json,readonly" \
    --mount "type=volume,src=$data_volume,dst=/app/data" \
    --mount "type=volume,src=$output_volume,dst=/app/output" \
    "$IMAGE" 2>&1); then
    return 0
  else
    printf '%s\n' "$launch_output" | safe_text >"$ARTIFACT_DIR/${name}-launch.txt"
    echo "Sanitized launch diagnostics: $ARTIFACT_DIR/${name}-launch.txt"
    cat "$ARTIFACT_DIR/${name}-launch.txt"
    return 1
  fi
}

start_tls_container() {
  local name=$1 config=$2 trusted=$3 launch_output
  CONTAINERS+=("$name")
  local -a tls_args=(--add-host "${TLS_HOST}:host-gateway")
  if [[ $trusted == true ]]; then
    tls_args+=(--env SSL_CERT_FILE=/run/als-regression-ca/ca.pem
      --mount "type=bind,src=$WORK_DIR/ca.pem,dst=/run/als-regression-ca/ca.pem,readonly")
  fi
  if launch_output=$(docker run --detach --name "$name" \
    "${tls_args[@]}" \
    --publish 127.0.0.1::8080 \
    --mount "type=bind,src=$config,dst=/app/configuration.local.json,readonly" \
    --mount "type=bind,src=$WORK_DIR/influx-token,dst=/run/als-influx-token,readonly" \
    --mount "type=volume,src=$TLS_DATA_VOLUME,dst=/app/data" \
    --mount "type=volume,src=$TLS_OUTPUT_VOLUME,dst=/app/output" \
    "$IMAGE" 2>&1); then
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

wait_for_influx_state() {
  local name=$1 expected=$2 port=$3 attempt status
  for ((attempt = 0; attempt < WAIT_SECONDS; attempt++)); do
    status=$(curl --silent --show-error --fail --max-time 1 \
      "http://127.0.0.1:${port}/api/v1/status" 2>/dev/null || true)
    if python3 -c 'import json,sys; d=json.loads(sys.stdin.read()); raise SystemExit(0 if d["integrations"]["influxDB"]["state"] == sys.argv[1] else 1)' \
      "$expected" <<<"$status" >/dev/null 2>&1; then
      echo "Observed InfluxDB state $expected"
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
  local port=$1 label=$2 response metrics timestamp encoded_timestamp
  if ! timestamp=$(date -u '+%Y-%m-%d %H:%M:%S'); then
    record_failure "$label could not generate a fresh UTC observation timestamp"
    return
  fi
  encoded_timestamp=${timestamp// /%20}
  response=$(curl --silent --show-error --max-time 3 --output /dev/null --write-out '%{http_code}' \
    "http://127.0.0.1:${port}/api/ambientweather/metrics?dateutc=${encoded_timestamp}&tempf=72.5" 2>/dev/null || true)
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
  if python3 -c 'import re,sys; raise SystemExit(0 if re.search(r"^ambientweather_api_build_info\{[^}]*version=\"" + re.escape(sys.argv[1]) + r"\"", sys.stdin.read(), re.M) else 1)' \
    "$APP_VERSION" <<<"$metrics"; then
    record_pass "$label metrics build-info version matched $APP_VERSION"
  else
    record_failure "$label metrics build-info version did not match the expected application version"
  fi
}

verify_effective_app_identity() {
  local name=$1 label=$2 identity entrypoint
  identity=$(docker inspect --format '{{.Config.User}}' "$name" 2>/dev/null || true)
  entrypoint=$(docker inspect --format '{{json .Config.Entrypoint}}' "$name" 2>/dev/null || true)
  if [[ $identity == 1017:1017 && $entrypoint == '["/app/api/Api"]' ]]; then
    record_pass "$label launches the API directly with configured UID/GID 1017:1017"
  else
    record_failure "$label runtime user/entrypoint were '${identity:-not found}'/'${entrypoint:-not found}'"
  fi
}

stop_cleanly() {
  local name=$1 label=$2 was_running result
  was_running=$(docker inspect --format '{{.State.Running}}' "$name" 2>/dev/null || echo false)
  if [[ $was_running == true ]] \
    && docker stop --signal SIGTERM --time 10 "$name" >/dev/null 2>&1 \
    && [[ $(docker inspect --format '{{.State.ExitCode}} {{.State.OOMKilled}}' "$name" 2>/dev/null) == '0 false' ]]; then
    record_pass "$label handled SIGTERM and exited with code 0 without OOM"
    return 0
  fi
  record_failure "$label did not demonstrate graceful SIGTERM shutdown"
  return 1
}

make_config() {
  cat >"$1" <<'JSON'
{
  "Weather": { "Stations": [ { "Id": "container-regression", "SingleSenderLocal": true } ] },
  "AmbientWeather": { "EnrichFromAmbientWeatherNetwork": false },
  "Integrations": {
    "RestApi": { "Enabled": true },
    "Alpaca": { "SafetyMonitor": { "Enabled": true, "UniqueId": "00000000-0000-4000-8000-000000000101" } }
  },
  "Safety": {
    "StationId": "container-regression", "Source": "Local",
    "State": { "Directory": "/app/data", "InstallationId": "00000000-0000-4000-8000-000000000102", "Revision": 1 },
    "Timing": { "SilenceSeconds": 150, "EvaluationGapSeconds": 5, "DeliverySeconds": 5,
      "ClockToleranceSeconds": 2, "RecoverySeconds": 120, "ClearObservations": 3,
      "StorageCheckSeconds": 10, "StorageTimeoutSeconds": 2 },
    "RequiredSensors": { "WindSpeedMph": { "MaxAgeSeconds": 150 } },
    "Rules": {
      "Wind": { "Enabled": true, "Trip": 9, "Clear": 6, "MinUnsafeSeconds": 300, "RecoverySeconds": 120, "ClearObservations": 3 },
      "Gust": { "Enabled": false }, "Humidity": { "Enabled": false },
      "DewSpread": { "Enabled": false }, "Rain": { "Enabled": false }, "Lightning": { "Enabled": false }
    }
  },
  "Observability": {
    "Metrics": { "Enabled": true },
    "Traces": { "Enabled": false },
    "Serilog": {
      "MinimumLevel": { "Default": "Information" },
      "WriteTo": [ { "Name": "Console" }, { "Name": "File", "Args": { "path": "./output/docker-regression.log" } } ]
    }
  }
}
JSON
}

make_influx_config() {
  if ! python3 - "$CONFIG" "$1" "$2" <<'PY'
import json, pathlib, sys
source, endpoint, destination = sys.argv[1:]
config = json.loads(pathlib.Path(source).read_text(encoding="utf-8"))
config["Integrations"]["InfluxDB"] = {
    "Enabled": True,
    "Endpoint": endpoint,
    "Org": "container-regression",
    "Bucket": "container-regression",
    "TokenFile": "/run/als-influx-token",
}
config["Integrations"]["Alpaca"].pop("SafetyMonitor", None)
pathlib.Path(destination).write_text(json.dumps(config) + "\n", encoding="utf-8")
PY
  then
    return 1
  fi
  chmod 444 "$2"
}

make_documentation_config() {
  if ! python3 - "$CONFIG" "$1" "$2" "$3" <<'PY'
import json, pathlib, sys
source, destination, ui, openapi = sys.argv[1:]
config = json.loads(pathlib.Path(source).read_text(encoding="utf-8"))
config["Documentation"] = {
    "SwaggerUIEnabled": ui == "true",
    "OpenApiEnabled": openapi == "true",
}
if ui == "true" and openapi == "false":
    config["AmbientWeather"]["ApplicationKey"] = "PRIVATE_SENTINEL"
    config["AmbientWeather"]["UserApiKey"] = "PRIVATE_SENTINEL"
pathlib.Path(destination).write_text(json.dumps(config) + "\n", encoding="utf-8")
PY
  then
    return 1
  fi
  chmod 444 "$1"
}

run_documentation_case() {
  local mode=$1 ui=$2 openapi=$3 config name port
  config="$WORK_DIR/configuration-documentation-${mode}.json"
  name=$(new_name "docs-${mode}")
  if ! make_documentation_config "$config" "$ui" "$openapi"; then
    record_failure "$mode documentation fixture could not be created"
    return
  fi
  if ! start_container "$name" "$config" "$DATA_VOLUME" "$OUTPUT_VOLUME"; then
    record_failure "$mode documentation container failed to launch"
    return
  fi
  port=$(wait_for_metrics "$name" || true)
  if [[ -n $port ]] && python3 tools/docker-regression/check_documentation.py "$mode" \
    "http://127.0.0.1:${port}"; then
    record_pass "$mode Swagger/OpenAPI configuration and CORS behavior"
  else
    record_failure "$mode Swagger/OpenAPI configuration or CORS behavior did not match policy"
    capture_container_diagnostics "$name" "documentation-${mode}"
  fi
  stop_cleanly "$name" "$mode documentation container" || true
}

verify_invalid_documentation_configuration() {
  local config name state exit_code attempt diagnostic
  config="$WORK_DIR/configuration-documentation-invalid.json"
  name=$(new_name docs-invalid)
  diagnostic="$WORK_DIR/documentation-invalid-diagnostic.txt"
  if ! make_documentation_config "$config" true false; then
    record_failure "invalid documentation fixture could not be created"
    return
  fi
  if ! start_container "$name" "$config" "$DATA_VOLUME" "$OUTPUT_VOLUME"; then
    record_failure "invalid documentation container could not be started for validation"
    return
  fi
  state=running
  for ((attempt = 0; attempt < WAIT_SECONDS; attempt++)); do
    state=$(docker inspect --format '{{.State.Status}}' "$name" 2>/dev/null || true)
    [[ $state == exited || $state == dead ]] && break
    sleep 1
  done
  exit_code=$(docker inspect --format '{{.State.ExitCode}}' "$name" 2>/dev/null || echo unavailable)
  docker logs "$name" 2>&1 | safe_text >"$diagnostic"
  if [[ $state == exited ]] && python3 tools/docker-regression/check_documentation.py \
    invalid "$exit_code" "$diagnostic"; then
    record_pass "Swagger UI without OpenAPI fails startup with a sanitized diagnostic"
  else
    record_failure "invalid documentation configuration did not produce the sanitized startup failure"
    echo "Sanitized diagnostics: $ARTIFACT_DIR/documentation-invalid.txt"
    cp "$diagnostic" "$ARTIFACT_DIR/documentation-invalid.txt"
  fi
}

CONFIG="$WORK_DIR/configuration-readonly.json"
if ! make_config "$CONFIG" || ! chmod 444 "$CONFIG"; then
  echo "Unable to create the temporary read-only container configuration." >&2
  exit 1
fi
RO_HASH_BEFORE=$(sha256sum "$CONFIG" | awk '{print $1}')
RO_PERMISSIONS_BEFORE=$(stat -c '%a:%u:%g' "$CONFIG")
if ! new_volume DATA_VOLUME data || ! new_volume OUTPUT_VOLUME output; then
  exit 1
fi
API_NAME=$(new_name api)

echo "Testing image: $IMAGE"
echo "Synthetic configuration contains no credentials; cloud enrichment and traces are disabled."

COMMISSION_NAME=$(new_name commission)
CONTAINERS+=("$COMMISSION_NAME")
if docker run --name "$COMMISSION_NAME" \
  --mount "type=bind,src=$CONFIG,dst=/app/configuration.local.json,readonly" \
  --mount "type=volume,src=$DATA_VOLUME,dst=/app/data" \
  --mount "type=volume,src=$OUTPUT_VOLUME,dst=/app/output" \
  "$IMAGE" --commission-safety --PreviousGuardSeconds=0 >/dev/null 2>&1; then
  record_pass "ALS safety commissioning created its persistent state using the configured data directory"
else
  record_failure "ALS safety commissioning could not write persistent state"
  capture_container_diagnostics "$COMMISSION_NAME" commissioning
fi

if start_container "$API_NAME" "$CONFIG" "$DATA_VOLUME" "$OUTPUT_VOLUME"; then
  API_PORT=$(wait_for_metrics "$API_NAME" || true)
  if [[ -n $API_PORT ]]; then
    record_pass "read-only config mount allowed API startup"
    if python3 tools/docker-regression/check_documentation.py default "http://127.0.0.1:${API_PORT}"; then
      record_pass "default configuration keeps Swagger UI and OpenAPI disabled without permissive CORS"
    else
      record_failure "default documentation routes or CORS behavior did not match policy"
    fi
    verify_local_ingestion "$API_PORT" "API mode"
    verify_effective_app_identity "$API_NAME" "API mode"
    CURRENT=$(curl --silent --show-error --fail --max-time 3 \
      "http://127.0.0.1:${API_PORT}/api/v1/weather/stations/container-regression/current?source=local" 2>/dev/null || true)
    if python3 -c 'import json,sys; d=json.loads(sys.stdin.read()); assert set(d) == {"stationId","source","observedUtc","measurements"}; assert d["stationId"] == "container-regression"; assert d["source"] == "local"; assert d["observedUtc"].endswith("Z"); assert d["measurements"]["outdoor_temperature_c"] == 22.5' <<<"$CURRENT" >/dev/null 2>&1; then
      record_pass "REST lightweight snapshot preserves invariant decimal parsing, UTC observation time and its approved schema"
    else
      record_failure "REST snapshot did not expose the expected invariant value and UTC timestamp"
    fi
    STATUS=$(curl --silent --show-error --fail --max-time 3 \
      "http://127.0.0.1:${API_PORT}/api/v1/status" 2>/dev/null || true)
    if python3 -c 'import json,sys; i=json.loads(sys.stdin.read())["integrations"]; assert i["ambientWeather"]["requested"] is False; assert i["observingConditions"]["requested"] is False; assert i["influxDB"]["requested"] is False' <<<"$STATUS" >/dev/null 2>&1; then
      record_pass "disabled cloud and optional integrations remain inactive while REST, metrics and safety run"
    else
      record_failure "optional integration status did not match the synthetic configuration"
    fi
  else
    record_failure "API mode did not reach the metrics endpoint"
    capture_container_diagnostics "$API_NAME" api-startup
  fi

  if docker cp "$API_NAME:/app/data/als-safety.bin" "$WORK_DIR/als-safety.bin" >/dev/null 2>&1 \
    && [[ $(stat -c '%s' "$WORK_DIR/als-safety.bin") == 8192 ]] \
    && docker cp "$API_NAME:/app/output/docker-regression.log" "$WORK_DIR/docker-regression.log" >/dev/null 2>&1 \
    && [[ -s "$WORK_DIR/docker-regression.log" ]]; then
    record_pass "ALS itself wrote its safety state and Serilog output to the persistent volumes as UID/GID 1017"
  else
    record_failure "ALS could not write its own safety state or Serilog output to persistent volumes"
  fi

  stop_cleanly "$API_NAME" "API container" || true

  if docker start "$API_NAME" >/dev/null 2>&1; then
    RESTART_PORT=$(wait_for_metrics "$API_NAME" || true)
    if [[ -n $RESTART_PORT ]] \
      && docker cp "$API_NAME:/app/data/als-safety.bin" "$WORK_DIR/als-safety-after-restart.bin" >/dev/null 2>&1 \
      && [[ $(stat -c '%s' "$WORK_DIR/als-safety-after-restart.bin") == 8192 ]] \
      && docker cp "$API_NAME:/app/output/docker-regression.log" "$WORK_DIR/docker-regression-after-restart.log" >/dev/null 2>&1 \
      && [[ -s "$WORK_DIR/docker-regression-after-restart.log" ]]; then
      record_pass "ALS safety state and output survived container restart"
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

if [[ $(docker inspect --format '{{.State.Running}}' "$API_NAME" 2>/dev/null || echo false) == true ]]; then
  stop_cleanly "$API_NAME" "API container after persistence check" || true
fi
run_documentation_case openapi-only false true
run_documentation_case enabled true true
verify_invalid_documentation_configuration

RO_HASH_AFTER=$(sha256sum "$CONFIG" | awk '{print $1}')
RO_PERMISSIONS_AFTER=$(stat -c '%a:%u:%g' "$CONFIG")
if [[ $RO_HASH_BEFORE == "$RO_HASH_AFTER" && $RO_PERMISSIONS_BEFORE == "$RO_PERMISSIONS_AFTER" ]]; then
  record_pass "read-only config bytes, mode, and host ownership remained unchanged"
else
  record_failure "read-only config bytes, mode, or host ownership changed"
fi

if docker export "$API_NAME" 2>/dev/null | python3 tools/docker-regression/check_image.py >/dev/null; then
  record_pass "image contains expected runtime files and excludes build metadata, secrets and PDB symbols"
else
  record_failure "image contents do not match the reviewed runtime file set"
fi

tls_evidence() {
  python3 tools/docker-regression/check_tls.py "$1" "$WORK_DIR/$1-before.json" "$TLS_SNAPSHOT" "$2"
}

verify_test_chain() {
  local result
  docker cp -L "$API_NAME:/etc/ssl/certs/ca-certificates.crt" "$WORK_DIR/runtime-ca.pem" || return 1
  openssl verify -trusted "$CA_CERT" -purpose sslserver -verify_hostname "$TLS_HOST" "$SERVER_CERT" >/dev/null || return 1
  # Verify the same leaf fails specifically for a missing issuer with the image roots.
  if result=$(LC_ALL=C openssl verify -trusted "$WORK_DIR/runtime-ca.pem" -purpose sslserver \
    -verify_hostname "$TLS_HOST" "$SERVER_CERT" 2>&1); then
    return 1
  fi
  grep -q '^error 20 at 0 depth lookup:' <<<"$result"
}

if command -v openssl >/dev/null 2>&1; then
  TLS_HOST="als-$(openssl rand -hex 12).invalid"
  CA_KEY="$WORK_DIR/ca.key"
  CA_CERT="$WORK_DIR/ca.pem"
  SERVER_KEY="$WORK_DIR/server.key"
  SERVER_CSR="$WORK_DIR/server.csr"
  SERVER_CERT="$WORK_DIR/server.pem"
  SERVER_EXT="$WORK_DIR/server.ext"
  TLS_SNAPSHOT="$WORK_DIR/https.json"
  TLS_READY="$WORK_DIR/https-ready"
  TLS_TOKEN_FILE="$WORK_DIR/influx-token"
  if openssl req -x509 -newkey rsa:2048 -sha256 -nodes -keyout "$CA_KEY" -out "$CA_CERT" \
    -days 2 -subj '/CN=ALS Regression Root' \
    -addext 'basicConstraints=critical,CA:TRUE' \
    -addext 'keyUsage=critical,keyCertSign,cRLSign' >/dev/null 2>&1 \
    && openssl req -newkey rsa:2048 -nodes -keyout "$SERVER_KEY" -out "$SERVER_CSR" \
      -subj "/CN=$TLS_HOST" >/dev/null 2>&1; then
    cat >"$SERVER_EXT" <<EOF
[server]
basicConstraints=critical,CA:FALSE
keyUsage=critical,digitalSignature,keyEncipherment
extendedKeyUsage=serverAuth
subjectAltName=DNS:$TLS_HOST
EOF
    if openssl x509 -req -in "$SERVER_CSR" -CA "$CA_CERT" -CAkey "$CA_KEY" -CAcreateserial \
      -out "$SERVER_CERT" -days 2 -sha256 -extfile "$SERVER_EXT" -extensions server \
      >/dev/null 2>&1; then
      if ! verify_test_chain; then
        record_failure "test certificate did not pass the trusted and missing-issuer controls"
        exit 1
      fi
      if ! chmod 600 "$CA_KEY" "$SERVER_KEY"; then
        record_failure "could not restrict temporary TLS private key permissions"
        exit 1
      fi
      printf 'synthetic-container-regression-token\n' >"$TLS_TOKEN_FILE"
      if ! chmod 600 "$TLS_TOKEN_FILE"; then
        record_failure "could not restrict temporary Influx token permissions"
        exit 1
      fi
      if [[ $(id -u) == 0 || $(id -u) == 1017 ]]; then
        chown 1017:1017 "$TLS_TOKEN_FILE"
      elif command -v sudo >/dev/null 2>&1 && sudo -n chown 1017:1017 "$TLS_TOKEN_FILE"; then
        :
      else
        record_failure "could not grant the container identity read access to the synthetic Influx token"
      fi
      if [[ $(stat -c '%u:%g:%a' "$TLS_TOKEN_FILE") == 1017:1017:600 ]]; then
        if ! new_volume TLS_DATA_VOLUME tls-data || ! new_volume TLS_OUTPUT_VOLUME tls-output; then
          exit 1
        fi
        if ! TLS_PORT=$(python3 -c 'import socket; s=socket.socket(); s.bind(("0.0.0.0", 0)); print(s.getsockname()[1]); s.close()') \
          || [[ ! $TLS_PORT =~ ^[1-9][0-9]{0,4}$ ]] || (( TLS_PORT > 65535 )); then
          record_failure "could not allocate a temporary HTTPS sink port"
          exit 1
        fi
        python3 tools/docker-regression/https_test_server.py \
          --hostname "$TLS_HOST" --port "$TLS_PORT" --certificate "$SERVER_CERT" --key "$SERVER_KEY" \
          --snapshot "$TLS_SNAPSHOT" --ready "$TLS_READY" \
          >"$WORK_DIR/https-server.log" 2>"$WORK_DIR/https-server.stderr" &
        TLS_SERVER_PID=$!
        for ((attempt = 0; attempt < 10; attempt++)); do
          [[ -f $TLS_READY ]] && break
          sleep 0.2
        done
        TRUSTED_CONFIG="$WORK_DIR/configuration-trusted-tls.json"
        UNTRUSTED_CONFIG="$WORK_DIR/configuration-untrusted-tls.json"
        if ! make_influx_config "https://${TLS_HOST}:${TLS_PORT}" "$TRUSTED_CONFIG" \
          || ! make_influx_config "https://${TLS_HOST}:${TLS_PORT}" "$UNTRUSTED_CONFIG"; then
          record_failure "could not create the temporary TLS integration configurations"
          exit 1
        fi

        TRUSTED_NAME=$(new_name tls-trusted)
        cp "$TLS_SNAPSHOT" "$WORK_DIR/trusted-before.json" || exit 1
        if [[ -f $TLS_READY ]] && start_tls_container "$TRUSTED_NAME" "$TRUSTED_CONFIG" true; then
          TRUSTED_PORT=$(wait_for_metrics "$TRUSTED_NAME" || true)
          if [[ -n $TRUSTED_PORT ]]; then
            verify_local_ingestion "$TRUSTED_PORT" "trusted HTTPS InfluxDB"
            if wait_for_influx_state "$TRUSTED_NAME" active "$TRUSTED_PORT" \
              && tls_evidence trusted assert; then
              record_pass "ALS InfluxWriter successfully delivered over trusted HTTPS in the chiseled runtime"
            else
              record_failure "ALS InfluxWriter did not complete the trusted HTTPS delivery"
              capture_container_diagnostics "$TRUSTED_NAME" trusted-https
            fi
          else
            record_failure "trusted HTTPS container did not reach its metrics endpoint"
            capture_container_diagnostics "$TRUSTED_NAME" trusted-https
          fi
          stop_cleanly "$TRUSTED_NAME" "trusted HTTPS container" || true
        else
          record_failure "trusted HTTPS container failed to launch"
          capture_container_diagnostics "$TRUSTED_NAME" trusted-https
        fi
        tls_evidence trusted final || record_failure "unexpected final trusted TLS evidence"

        UNTRUSTED_NAME=$(new_name tls-untrusted)
        cp "$TLS_SNAPSHOT" "$WORK_DIR/untrusted-before.json" || exit 1
        if [[ -f $TLS_READY ]] && start_tls_container "$UNTRUSTED_NAME" "$UNTRUSTED_CONFIG" false; then
          UNTRUSTED_PORT=$(wait_for_metrics "$UNTRUSTED_NAME" || true)
          if [[ -n $UNTRUSTED_PORT ]]; then
            verify_local_ingestion "$UNTRUSTED_PORT" "untrusted HTTPS InfluxDB"
            if wait_for_influx_state "$UNTRUSTED_NAME" degraded "$UNTRUSTED_PORT" \
              && curl --silent --fail --max-time 3 "http://127.0.0.1:${UNTRUSTED_PORT}/metrics" | tls_evidence untrusted assert; then
              record_pass "untrusted case reached degraded state with corroborated certificate rejection and no HTTP delivery"
            else
              record_failure "untrusted HTTPS expected degraded state, no delivery and corroborated certificate rejection"
              capture_container_diagnostics "$UNTRUSTED_NAME" untrusted-https
            fi
          else
            record_failure "untrusted HTTPS container did not reach its metrics endpoint"
            capture_container_diagnostics "$UNTRUSTED_NAME" untrusted-https
          fi
          stop_cleanly "$UNTRUSTED_NAME" "untrusted HTTPS container" || true
        else
          record_failure "untrusted HTTPS container failed to launch"
          capture_container_diagnostics "$UNTRUSTED_NAME" untrusted-https
        fi
        cat "$WORK_DIR/https-server.log"
        tls_evidence untrusted final || record_failure "unexpected final untrusted TLS evidence"
      else
        record_failure "synthetic Influx token ownership or mode is not 1017:1017/0600"
      fi
    else
      record_failure "could not generate synthetic HTTPS test certificates"
    fi
  else
    record_failure "could not generate synthetic HTTPS test certificates"
  fi
else
  record_failure "openssl is required for actual InfluxWriter TLS qualification"
fi

docker history --no-trunc "$IMAGE" 2>&1 | safe_text >"$ARTIFACT_DIR/image-history.txt" || true

printf '\nSummary: %s passed, %s failed.\n' "$PASS" "$FAIL"
if (( FAILURES > 0 )); then
  echo "Container regressions failed; no known issue is allow-listed."
  exit 1
fi
