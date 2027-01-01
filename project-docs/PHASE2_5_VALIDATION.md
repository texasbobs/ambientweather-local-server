# Phase 2.5 — Measurement and timestamp classification

Starting commit `7026081cfb254bd98fba9e49c8af0339e176a597` on `develop`.

## Implementation

Added pure classification helpers in `Common.Validation.ObservationValidator`. Numeric input can be classified from invariant-culture text or nullable typed values. Null, empty and whitespace-only values classify as missing. Results distinguish missing, valid and invalid. Rules include finite-only measurements, nonnegative and positive values, integer nonnegative strike counts, 0–100 percentage ranges and wind direction 0–360. Overflow text such as 1e9999, NaN and infinities classify invalid. Fractional UV is allowed. No value is rounded, clamped or substituted. Lightning units and battery representations are retained.

Timestamp helpers accept an explicit receipt instant for deterministic tests. They distinguish missing, valid, clock skew and invalid, and return UTC instants. Parsing uses invariant culture and assumes UTC for timezone-less text, independent of machine timezone. This assumption is appropriate only for source formats where protocol evidence establishes UTC. Phase 2.6 must enforce source-specific timestamp parsing requirements before invoking this helper. Future values through exactly five minutes classify as clock skew; the first representable tick beyond that boundary classifies invalid. Malformed cloud timestamp text classifies invalid with no timestamp value and no receipt-time substitution in the helper. The lightning event helper classifies documented seconds values and preserves valid historical events.

Helpers are not integrated into the HTTP controller, DTO construction, cloud poller or metrics handler. Existing packet acceptance and metric updates remain unchanged pending Phase 2.6. In particular, the cloud DTO's existing invalid-date fallback to current UTC remains a known integration defect. No freshness, ordering or safety behavior changed.

## Verification

Ubuntu 22.04 x64 under WSL, .NET SDK 10.0.405.

| Check | Result |
|---|---|
| Solution build | Passed, 0 errors. Existing CS8619 in FileBasedSettingsService.cs:31 remains |
| NUnit | 69 passed, 0 failed, 0 skipped |
| New validation cases | Boundaries, missing versus zero, prohibited negatives, NaN/infinity, malformed and culture-specific text, fractions, extreme finite values, local text/cloud typed values, missing/invalid/historical timestamps, five-minute tolerance and deterministic receipt times |
| Hardware replay | 16/16 WS-5000 fixtures returned HTTP 200 and selected metric checks passed |
| Synthetic runtime replay | 32 online cases, 7 lightning cases and 13 soil moisture cases passed |
| Credential exposure regressions | Passed with synthetic sentinels across HTTP, Prometheus, console, structured logs, Loki, OTLP and cloud errors |
| Phase 0 fixtures | Unchanged |

Failure tests use isolated loopback services and mocked handlers. DNS errors are simulated, not produced by a real resolver failure.

## Compatibility and limitations

Classification helpers are not wired into ingestion. This phase therefore does not change HTTP responses or metrics. Phase 2.6 must integrate field-level results with request rejection and atomic update semantics. Phase 3 owns source-aware observation and receipt/event time storage, freshness, duplicate and out-of-order behavior.

The evidence reviewed does not establish universal maximums for temperatures, wind, pressure, rain, solar radiation, UV or lightning distance. Exact cloud timestamp representations, rain field semantics, local lightning distance units and detector battery polarity remain limitations.
