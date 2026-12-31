---
layout: default
title: REST API v1
nav_order: 4
---

# REST API v1

ALS exposes read-only station snapshots as JSON. The API is off by default. Enable it in `configuration.local.json` and restart ALS.

```json
{
  "Integrations": { "RestApi": { "Enabled": true } }
}
```

Equivalent settings are `AmbientWeather_Integrations__RestApi__Enabled=true` in the environment or `--Integrations:RestApi:Enabled=true` on the command line. Command line overrides environment, which overrides the local file. No cloud access or Prometheus setup is needed. The example URLs below assume the existing ALS host is listening on loopback port 8091. Choose a free port with `--Api:HostUrl=http://127.0.0.1:8091` if starting a separate instance.

**Use a trusted network.** The API shares the existing HTTP listener. The default host URL binds all interfaces on port 8080. There is no built-in authentication, authorization, request throttling or transport encryption on the default HTTP listener. Anyone with access can read station IDs, weather, timing, sensor state and integration status. The separate ingestion endpoint accepts writes by GET. A configured station binding does not authenticate senders. Set a configurable listener address appropriate to the deployment; administrators manage firewall, segmentation and any optional reverse-proxy access controls. Do not expose the listener directly to the public Internet. ALS does not configure CORS. Browser origin controls cannot secure a network service.

Keep station IDs public and free of secrets. Use the returned IDs exactly. Do not put credentials in URLs. The API omits transport MACs, station types, passkeys, cloud keys, private bindings, host details and raw requests. An operator who copies sensitive data into a public station ID makes it public.

## Discover and read a station

All endpoints use GET. Use the exact lower-case source value `local` or `cloud` once on each weather or health request. There is no preferred source, automatic fallback or merge.

| Path | Successful response |
|---|---|
| `/api/v1/status` | Version, integration availability and safety evaluation status |
| `/api/v1/weather/stations` | Sorted `stationIds` array including configured stations awaiting data |
| `/api/v1/weather/stations/{id}` | Station identity, version and sources with observations or reports |
| `/api/v1/weather/stations/{id}/current?source=local` | Current and historical evidence for all 155 slots of one source |
| `/api/v1/weather/stations/{id}/health?source=cloud` | Reporting, timing and validity for all 155 slots of one source |

```bash
base=http://127.0.0.1:8091/api/v1
curl -fsS "$base/status"
curl -fsS "$base/weather/stations"
# Replace garden with an ID from the list.
curl -fsS "$base/weather/stations/garden"
curl -fsS "$base/weather/stations/garden/current?source=local"
curl -fsS "$base/weather/stations/garden/health?source=local"
```

### Python example

This standard-library client takes an explicit station and source, preserves a valid zero and reads one response for the entire operation. Use `Decimal` when exact decimal distance matters.

```python
import json
from decimal import Decimal
from urllib.parse import quote, urlencode
from urllib.request import urlopen

def current(station_id, source):
    base = "http://127.0.0.1:8091/api/v1/weather/stations"
    url = f"{base}/{quote(station_id, safe='')}/current?{urlencode({'source': source})}"
    with urlopen(url, timeout=5) as response:
        return json.load(response, parse_float=Decimal)

snapshot = current("garden", "local")
temperature = snapshot["fields"]["TempF"]
if temperature["current"] is None:
    print("Unavailable", temperature["status"])
else:
    print(temperature["current"], temperature["unit"], snapshot["evaluatedUtc"])
```

A timeout, network failure or HTTP error leaves the reading unavailable. Do not silently substitute a different source or carry over a previous value.

## Station and status schemas

The list looks like `{"stationIds":["garden"]}`. An empty list is valid. IDs are case-sensitive URL segments. Simple station IDs use letters, digits, dots, hyphens and underscores. ALS encodes other IDs with a leading tilde and URL-safe Base64 of the UTF-8 bytes. This is reversible. Automatic names such as `station-1` are process-local and can be reassigned after restart. Use explicit bindings for a stable installation.

A station that has received a local packet can return the following detail.

```json
{
  "id": "garden",
  "identityQuality": "administrative",
  "version": 7,
  "evaluatedUtc": "2026-12-29T12:00:00Z",
  "availableSources": ["local"]
}
```

- `administrative` means an operator assigned the station. `automatic` is a source-scoped identity. `provisional` is the shared anonymous local slot, potentially representing multiple senders.
- A configured station awaiting its first report has null version and evaluation time and an empty source list. Available sources have reported at least once. They can be stale. Metadata alone gives no reading.
- Version is station-wide, advances on publication including contact-only changes and starts over after restart. Each weather response uses a single immutable version and evaluation instant. Separate requests may see different versions. There is no transaction across stations.

Status returns `apiVersion` equal to `v1`, `safetyEvaluation` equal to `unavailable`, `unsafe` or `safe`, a `safety` object and an `integrations` object. Each member has boolean `implemented`, boolean `requested` and string `state`.

| Member | Possible states |
|---|---|
| `restApi` | `active` when the status route is reachable |
| `prometheus` | `disabled`, `active`, `initializationFailed` |
| `ambientWeather` | `disabled`, `invalidConfiguration`, `registered` |
| `observingConditions` | `disabled`, `invalidConfiguration`, `starting`, `active` or `discoveryFailed` (HTTP remains available) |
| `safetyMonitor` | `disabled`, `invalidConfiguration`, `starting`, `active` or `discoveryFailed` |
| `influxDB` | `disabled`, `invalidConfiguration`, `registered` before the first result, `active` after HTTP 204, `degraded` after delivery failure. See [loss counters](INFLUXDB.md). |

Status reports host registration and initialization. A registered collector may have failed a poll. Check the selected source's contact and individual readings. [SafetyMonitor](SAFETY_MONITOR.md) returns null safety.isSafe when disabled and false on a veto. Inspect reasons and excluded rules. Lightning protection is unavailable.

The health response includes nullable calculatedDewPoint with celsius, observedUtc, ageSeconds, method magnusWater and inputs TempF and Humidity. The [Magnus calculation](PHASE7_ARCHITECTURE.md#phase-7a-amendments) requires fresh trusted outdoor values with matching observation time. The reported DewPoint field remains independent.

## Health response schema

The `/health` response contains these properties. Timestamps are ISO 8601 UTC strings with a `Z` suffix. Durations are seconds and may be fractional. Unavailable values and unknown ages are JSON null. A numeric zero is data.

| Property | Meaning |
|---|---|
| `stationId`, `identityQuality`, `version`, `evaluatedUtc` | Station identifier, identity classification, integer publication version and evaluation time |
| `source` | Provenance for every field, stamp and event in the response |
| `contact` | `lastPacket` stamp, nullable `ageSeconds` since receipt, nullable `lastObservation` stamp for the highest accepted packet observation time |
| `lightning` | Independent event history, daily counter and detector reports described below |
| `fields` | Object with 155 case-sensitive slot names. Each value is a measurement on current or a sensor status on health |

A **stamp** contains nullable `observedUtc`, required `receivedUtc`, `timeQuality` (`valid`, `clockSkew`, `invalid`, `missing`) and `timeIssue` (`none`, `missing`, `unsupportedOrMalformed`, `excessiveFuture`). Cloud receipt is ALS processing time. Receipt never replaces a missing observation time.

### Measurement

| Property | Meaning |
|---|---|
| `family`, `scope`, `unit` | Field family, source-specific channel or window description, and value unit |
| `current` | Usable reported value at evaluation time or null. Numeric except for event timestamps and distance objects |
| `status` | Sensor status below |
| `latestDated` | Most recent dated attempt, including invalid or conflicted evidence, or null |
| `lastValid` | Last valid dated sample, including stale history, or null |
| `untimed` | Unsequenced evidence held separately, or null |

Each non-null attempt has `value`, `validity`, `reason`, `stamp` and nullable `eventTimeQuality`. Values use the same representation as current, including raw reports when their physical unit is unresolved. Invalid and conflicted attempts have null value. Event time quality applies only to a strike timestamp. A historical good value cannot override later invalid, conflicted or untimed evidence. ALS retains bounded evidence only. There is no time-series query.

### Sensor status

| Property | Values or meaning |
|---|---|
| `validity` | `missing`, `valid`, `invalid`, `conflict`. Outstanding untimed evidence takes precedence |
| `reason` | `none`, `range`, `overflow`, `unresolvedUnit`, `invalidTime`, `conflict` |
| `freshness`, `ageSeconds` | `fresh`, `stale` or `unknown` and nullable age of **last valid dated sample**. Can be fresh while current is null |
| `availability` | `neverSeen`, `reporting`, `overdue`, `offline`, `unknown` |
| `health` | `unknown` or explicit `lossOfCommunication` |
| `presentInLastPacket` | Whether the latest received qualified packet supplied the field |
| `hasCurrent`, `trustedTiming` | Booleans for usability and usable evidence with trusted observation timing. A skewed value may display with trustedTiming false |
| `lastSupplied`, `lastValid` | Nullable stamps for the retained report and last valid sample respectively |
| `hasUntimed` | Whether unsequenced evidence is outstanding |

Age includes delivery delay plus monotonic elapsed time. At the configured age limit the reading is stale. Local defaults to 180 seconds and cloud to three polling intervals plus 60 seconds. Repeated observations can update contact without renewing readings. Read again for a new evaluation even when version is unchanged. Responses specify `Cache-Control: no-store`. Do not reuse an old response as a live freshness check.

### Field names and units

Keys retain existing ALS contract spelling for stable lookup. **Use the unit property even when a key ends in F, Mph or In.** N expands from 1 through 10 unless a smaller range is specified. Slot names identify reports, not a guarantee that a particular device sends them.

| Keys | Slots | Unit and interpretation |
|---|---:|---|
| TempF, TempInF, TempNF, SoilTempN, PM_In_Temp, DewPoint, DewPointIn, DewPointN, FeelsLike, FeelsLikeIn, FeelsLikeN | 47 | `degC` |
| Humidity, HumidityIn, HumidityN, PM_In_Humidity, SoilHumN | 23 | `%` |
| WindSpeedMph, WindGustMph, MaxDailyGust, WindSpdMph_Avg2m, WindSpdMph_Avg10m | 5 | `m/s`. Gust is reported locally and ten-minute on cloud |
| WindDir, WindGustDir, WindDir_Avg2m, WindDir_Avg10m | 4 | `deg`, including 360 |
| WindGustMph_Interval | 1 | `unresolved`. Raw historical value only |
| DailyRainIn, WeeklyRainIn, MonthlyRainIn, YearlyRainIn, EventRainIn, TwentyFourHourRainIn, TotalRain | 7 | `mm`, distinct windows |
| HourlyRainIn | 1 | Local reported amount `mm` with unverified window, cloud rate `mm/h` |
| BaromRelIn, BaromAbsIn | 2 | `hPa` |
| SolarRadiation, UV | 2 | `W/m²`, `index` respectively |
| CO2, CO2_In, CO2_In_24h | 3 | `ppm` |
| PM25, PM25_24h, PM25_In, PM25_In_24h, PM10_In, PM10_In_24h | 6 | `µg/m³`. PM10_In names mean documented PM1.0 locally and PM10 on cloud |
| RelayN | 10 | `binary`, 0 or 1 |
| Leak1–4 | 4 | `code`, 0 dry, 1 leak, 2 communication loss. Code 2 is retained as evidence with no current value |
| Lightning_Time, Lightning_Day, Lightning_Distance | 3 | `UTC`, `count`, local `km` or cloud `mi` |
| LowBattery, NormalBattery, BattIn, BattOut, BattN, BattRN, Batt_25, Batt_25In, BatLeak1–4, Batt_Lightning, BattSM1–4, BattRain, Batt_Co2 | 37 | `binary`, raw 0 or 1 without a universal polarity |

### Lightning

The `lightning` object contains nullable current `dailyCount`, sensor statuses `countReporting` and `batteryReporting`, `detectorHealth` and `batteryHealth` (both `unknown`), and nullable `lastEvent`. A zero count or a repeated battery report cannot establish detector health.

Each event has `eventUtc`, `timeQuality`, `firstReport` stamp, nullable `distance`, nullable `distanceReport` stamp and `distanceConflict`. Event order is independent of packet order. A fresh Lightning_Time report can refer to a historical strike. A distance reported alone is available in its own slot and never attached to an event by inference. If distances conflict, the first reported distance is retained for diagnosis. Treat it as uncertain.

A distance object has decimal number `raw`, `unit` (`km` local or `mi` cloud), `evidence` (`documented` for current profiles) and nullable `verifiedKm`. No hardware profile currently supplies verified kilometres. Do not use these readings as safety thresholds.

## HTTP results and errors

Successful reads return 200, including a reported stream whose fields are all stale or unusable. Handler errors use JSON such as `{"code":"invalid_source","message":"Specify exactly one source, local or cloud."}`. Branch on code.

| HTTP | Code | Meaning |
|---|---|---|
| 400 | `invalid_source` | Missing, repeated or unsupported source on current or health |
| 404 | `station_not_found` | Unknown public ID |
| 404 | `source_unavailable` | Station exists but this source has never reported |
| 500 | `read_failed` | Unexpected read failure |

Unregistered routes return the host's 404 and unsupported methods normally return 405. These routing responses may have empty bodies. Disabled REST routes are absent from Swagger. If a configured upload path collides with a REST route, the receiver retains priority, ALS warns on standard error and REST stays inactive. Choose a separate path and restart.

## Phase 9 lightweight snapshot

The `GET /api/v1/weather/stations/{id}/current?source=local|cloud` route returns a lightweight projection:

```json
{"stationId":"garden","source":"local","observedUtc":"2026-01-02T03:04:05Z","measurements":{"outdoor_temperature_c":20,"humidity_pct":0}}
```

This route contains exactly `stationId`, `source`, `observedUtc` and `measurements`. `observedUtc` is the selected source stream's latest accepted observation timestamp and is null when unavailable. `measurements` contains the most recent value available in authoritative weather state, including stale values. REST applies no freshness threshold or additional validity filtering. A measurement with no available value is omitted. A numeric zero is included. Values retain normalized precision with no additional rounding. Counts and discrete states are JSON integers. Strike times are ISO 8601 UTC strings. Source-specific distance values remain raw numeric km for local and miles for cloud; their physical units still require hardware verification.

Names use descriptive lowercase snake case and match InfluxDB field names wherever the measurement semantics match. Examples include `outdoor_temperature_c`, `humidity_pct`, `wind_speed_m_s`, `rain_daily_mm`, `rain_hourly_reported_mm` (local amount) and `rain_hourly_rate_mm_h` (cloud rate), `lightning_daily_count`, `lightning_last_strike_utc`, `lightning_distance_reported_km` (local) and `lightning_distance_reported_mi` (cloud). The unresolved interval gust is exposed as `wind_gust_interval_raw`; ALS does not assign it a physical unit. Battery fields retain raw channel names and values without inferring health or hardware association. Leak states remain integer codes.

- Read one atomic view of the requested station and source. Return only the station ID, source, one UTC observation timestamp and the latest available measurement values. Preserve source timestamp integrity. Never substitute receipt or request time.
- Cover every available measurement, including optional sensors and channels. Report each measurement once using descriptive, consistently named fields. Preserve numerical precision and legitimate zeros. Omit measurements without an available value.
- Apply no age or freshness cutoff. Omit per-field timestamps, validation status, freshness metadata, historical values and duplicate representations. Preserve detailed sensor diagnostics under `/health`.

Consumers decide whether observations are recent enough for their purpose. Sensors can update at different times. The timestamp identifies the latest accepted observation for the source stream; it does not establish the age of each measurement in a mixed-age snapshot. Direct consumers needing per-sensor timing or diagnostics must read `/health`.

Latest available values may be stale. Inclusion in the snapshot does not establish safety qualification. Keep validation, timestamp integrity, ordering and freshness enforcement intact internally. Preserve ObservingConditions availability checks and all SafetyMonitor decisions, holds and recovery requirements. Neither device may derive eligibility from the lightweight REST projection.

The snapshot timestamp describes the selected source stream, not the age of every measurement. Sensors may update at different times. Consumers decide whether values are recent enough for their purpose; use `/health` for per-sensor timing and detailed diagnostics. Snapshot inclusion does not establish safety qualification. Internal validation, freshness enforcement, Alpaca availability and SafetyMonitor decisions remain independent. Existing consumers of the prior detailed `/current` schema must migrate to this flat projection; detailed status data is available from `/health`.
