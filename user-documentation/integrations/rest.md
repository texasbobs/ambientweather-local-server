---
layout: default
title: REST API
parent: Integrations
nav_order: 3
---

# REST API

Enable Integrations:RestApi:Enabled and restart. It shares the ingestion listener and is off by default. See [rest.json]({% link examples/rest.json %}). No cloud, database or Prometheus server is required.

```json
{"Integrations":{"RestApi":{"Enabled":true}}}
```

All reads use GET and return JSON. Current/health require exactly one lower-case source=local or source=cloud; there is no fallback. Use station IDs exactly as returned by the station list. Public IDs are case-sensitive; automatic identities may change after restart.

| Endpoint | Result |
|---|---|
| /api/v1/status | API version, integration state and safety diagnostics |
| /api/v1/weather/stations | Sorted stationIds, including configured stations awaiting reports |
| /api/v1/weather/stations/{id} | id, identityQuality, nullable version/evaluatedUtc, availableSources |
| /api/v1/weather/stations/{id}/current?source=local | Lightweight latest-value snapshot |
| /api/v1/weather/stations/{id}/health?source=local | Contact, per-sensor status, lightning diagnostics and calculated dew point |

```sh
curl -fsS http://127.0.0.1:8080/api/v1/status
curl -fsS http://127.0.0.1:8080/api/v1/weather/stations
curl -fsS 'http://127.0.0.1:8080/api/v1/weather/stations/example-station/current?source=local'
```

## Current weather contract

Illustrative data, not captured station output:

```json
{"stationId":"example-station","source":"local","observedUtc":"2026-01-02T03:04:05Z","measurements":{"outdoor_temperature_c":20,"humidity_pct":0,"wind_speed_m_s":0}}
```

There are exactly four top-level properties. observedUtc is the source stream's latest accepted observation timestamp, nullable when unavailable. It is never replaced by receipt/request time. measurements contains each latest available value once, including stale values. REST applies no extra freshness or validity filter; ingestion validation remains in force. Missing values are omitted and zero is preserved. Names are descriptive snake case with unit suffixes, matching InfluxDB where semantics agree. Counts/state codes are integers, strike times ISO 8601 UTC strings; normalized numeric precision is retained without extra rounding. Battery values are raw, not inferred health. Unresolved gust intervals have no invented units.

Different sensors may have different ages. The single timestamp does not date every measurement. Consumers decide suitability; use health for per-sensor diagnostics. The prior detailed current/fields schema is no longer the current route contract.

## Health and status

Health contains stationId, identityQuality, version, evaluatedUtc, source, contact, lightning, fields and calculatedDewPoint. fields uses internal catalog names; each field is a status object, not a duplicate current-value history. Status properties are validity, reason, freshness, ageSeconds, availability, health, presentInLastPacket, hasCurrent, trustedTiming, lastSupplied, lastValid and hasUntimed. Stamps contain observedUtc, receivedUtc, timeQuality and timeIssue. Unknown values/ages are null. Contact records packet receipt separately from accepted observation time. Repeated data can refresh contact without renewing measurements.

Validity is missing, valid, invalid or conflict. Freshness is fresh, stale or unknown; equality at the configured age limit is stale. Availability is neverSeen, reporting, overdue, offline or unknown. Freshness can be fresh while hasCurrent is false. Last valid timestamps do not erase newer invalid/conflicting evidence. Lightning history is independent of packet freshness; unknown detector/battery health cannot prove safety.

Status apiVersion is v1. safetyEvaluation is unavailable, unsafe or safe. integrations members have implemented, requested and state. Typical states include disabled, active, registered, invalidConfiguration, initializationFailed, starting, discoveryFailed and degraded, depending on integration. Registered is not a connectivity/freshness guarantee. Disabled safety has no positive safe verdict. See [SafetyMonitor]({% link integrations/safety-monitor.md %}) for its boundary.

## Errors and troubleshooting

| HTTP | JSON code | Action |
|---|---|---|
| 400 | invalid_source | Supply one explicit local/cloud source |
| 404 | station_not_found | Discover the current public ID |
| 404 | source_unavailable | Wait for that source to report; inspect collection |
| 500 | read_failed | Inspect fixed diagnostics; do not use old data as current |

Success is 200 even when some sensors are unavailable. Disabled routes return the host's 404. Unsupported methods usually return 405. Responses use Cache-Control: no-store; each request captures a new atomic source view. Requests are not transactions across stations. Route collisions leave the local receiver prioritized and REST inactive; change the configured ingestion path and restart. HTTP has no built-in authentication, authorization, rate limiting or default encryption. See [network security]({% link administration/security.md %}).
