# Phase 2.6 — Ingestion validation and metric application policy

Status: **implemented and verified; review pending**
Baseline: `d430a4a1312602f210010aca701a1e5512f520b0` (`develop`)
Verified test baseline: .NET 10 NUnit, **74 passed, 0 failed, 0 skipped**

## Phase 2.8 duplicate rule

Check the full query key against the existing allowlist first. For a recognized key, remove one leading `request.` if present and count every supplied value by property name. Use `OrdinalIgnoreCase` for prefix and property comparisons. A second occurrence rejects the entire packet with a sanitized HTTP 400 before handlers run, even for identical values, station metadata or timestamps. Valid siblings produce no writes.

Distinct properties do not collide. Unknown keys, including unsupported or nested prefixes such as `other.tempf` and `request.request.tempf`, remain ignored by duplicate detection. The historical results below predate this correction. See the [Phase 2.8 verification](PHASE2_8_INGESTION_AUDIT.md).

## Approved request and measurement behavior

- Keep the existing typed MVC model binding. Do not replace it with a permissive raw parser.
- Malformed HTTP/query structure and recognized values that fail MVC model binding remain HTTP 400 with zero metric writes. Preserve the existing sanitized problem response behavior.
- A structurally valid and successfully bound packet returns HTTP 200 with the existing empty success body, including packets with semantically invalid measurements, all-invalid measurements, or no measurements.
- Classify each bound measurement independently with the Phase 2.5 helpers. Retain valid measurements and omit semantically invalid ones. A bad field does not discard a valid sibling, including a hazardous observation. Missing and invalid measurements leave existing gauges untouched. Explicit valid zero is written.
- Ignore unknown query parameters. Reject duplicate recognized parameters with HTTP 400 and zero metric writes.
- ASP.NET Core model binding matches property/query parameter names case-insensitively. Duplicate detection must therefore consider case variants equivalent to the same recognized parameter (for example, repeated `tempf` or `tempf` with different casing), inspect all values carried by a query key, and follow the same property-name matching behavior as the current binder. It must not reject repeated unknown keys.
- Preserve existing metric names, gauge types, label names, label order, units, and public label behavior. Do not add validation metrics. Diagnostics must be bounded and sanitized: fixed/allow-listed field identifiers and reason categories only, no raw values, query strings, credentials, station passkeys, or unbounded labels.

## Source-specific timestamp evidence

### Local customized server uploads

Ambient Weather’s official [AWnet Advanced Settings and Ambient Weather Protocol documentation](https://ambientweather.com/support/aw-misc) describes the local custom server upload URL and its `dateutc` field. It specifies the local wire representation as `YYYY-MM-DD HH:MM:SS` and explicitly defines it as UTC, not local time (documentation page lines 1946–1978). The same source’s example uses that space-separated form.

The sanitized WS-5000 capture at `/home/bob/als-capture/station/observations.jsonl` contains 7,524 records. All 7,524 source values match `YYYY-MM-DD HH:MM:SS`. Comparing those source values interpreted as UTC with the listener’s independently recorded UTC arrival timestamps gives receipt-minus-source offsets from -0.009239 to 3.210752 seconds (median 0.880735 seconds, mean 0.883 seconds). This is consistent with the official UTC statement and packet timing; the documentation, rather than property naming or capture shape alone, establishes UTC semantics. No capture contents or identifiers are included here.

The documented local protocol form is `yyyy-MM-dd HH:mm:ss` UTC. Keep existing typed MVC-bound `DateUtc` and malformed-date rejection. After successful binding, the raw query value is independently parsed using the exact documented format and invariant culture; the bound value is not used to relax source parsing. A successfully model-bound but non-protocol date form returns HTTP 200 and omits only its timestamp metric. Malformed values rejected by MVC remain request-level HTTP 400 before metric writes.

### Ambient Weather cloud API

The official [Ambient Weather API device-data reference](https://github.com/ambient-weather/api-docs/blob/master/docs/device-data.md#time) documents `dateutc` in `lastData` as integer milliseconds since the Unix epoch in UTC, rounded down to the minute. It separately documents `date` as the same time represented as an ISO 8601 string and `tz` as the device timezone.

For the distinct lightning event field, the official [local Ambient Weather protocol table](https://ambientweather.com/support/aw-misc) lists `lightning_time` as seconds since January 1, 1970 (table row 94), while the official [cloud device-data field table](https://github.com/ambient-weather/api-docs/blob/master/docs/device-data.md#lightning) lists it as milliseconds since 1970 UTC. These source-specific units are not interchangeable.

Inspection and tests establish that the existing `Device` JSON constructor consumes `dateutc`. It now receives the JSON token, accepts the documented integer-millisecond representation, and does not substitute a timestamp on failure. The ISO `date` representation has a separate invariant parser and tests but is not selected as a fallback by the DTO. No `dateutc`/`date` precedence or fallback was added. Missing, malformed, unsupported, and out-of-range `dateutc` values remain missing/invalid without receipt-time substitution, while valid sibling measurements are retained. No sanitized cloud response with an independent receipt timestamp is available; no actual cloud hardware behavior is claimed.

### Timestamp handling requirements

- Interpret the typed local MVC date as UTC when it is timezone-less, as established by the protocol. The documented device form is `yyyy-MM-dd HH:mm:ss`; MVC's existing compatibility behavior is retained, including other date forms it successfully binds. Cloud epoch milliseconds are parsed invariantly as UTC; the separate ISO parser uses invariant explicit timezone semantics. Classification results must be independent of process culture and host timezone.
- Do not invoke the UTC-assuming Phase 2.5 `ClassifyTimestamp` on a source value until a source parser has established its format and timezone meaning. It may be used for the documented local zone-less UTC string only after the local raw/bound value can be represented without losing timezone-independent meaning.
- Preserve valid historical lightning event timestamps independently of observation timestamp validity or packet receipt time. Ambient Weather's local protocol reference documents `lightning_time` as seconds since 1970; the cloud API reference documents it as milliseconds since 1970 UTC. The local DTO retains the integer seconds value and the cloud DTO retains the integer milliseconds value. Source-specific classifiers must be selected; equivalent instants must classify to the same UTC value. The existing Prometheus packet writer does not publish a lightning event timestamp metric.
- Do not publish unsupported, missing, or invalid observation timestamps to the existing date metric. Invalid/missing observation time does not invalidate otherwise valid measurement fields. No server receipt-time substitution is permitted.

## Preparation and write boundary

For both local and cloud inputs, complete all parsing, semantic classification, accepted-field selection, metric mapping, and public label-value preparation before the first gauge mutation. Prepare one complete in-memory write set. If any parsing, classification, mapping, or label preparation step fails, apply no writes from that packet. Invalid fields are omitted, not treated as a whole-packet preparation failure.

Keep network I/O and all non-metric preparation outside the metric apply lock. All local and cloud writers must call the same shared application boundary. Prefer one process-wide synchronization object around only the short apply phase; do not create an unbounded per-station lock registry. A singleton coordinator or static synchronization primitive is acceptable if lifetime and tests show every `PrometheusHandler` instance uses it.

The lock serializes ALS writers; it does **not** make a group of Prometheus gauge updates transactionally visible to scrapes. Prometheus exposes separate gauge child writes. A concurrent scrape can observe values between writes. An unexpected exception during application can leave an already-applied prefix of the write set in place; no rollback guarantee is made. Do not claim atomic snapshot visibility or timestamp ordering. Phase 3 owns authoritative snapshots, freshness, duplicate handling, and observation ordering.

Missing and invalid values do not clear prior gauges, preserving existing behavior. Explicit valid zeros are applied. A malformed or invalid timestamp omits only its timestamp metric write.

## Compatibility and validation behavior

The 16 committed WS-5000 hardware fixtures must remain accepted. Their actual protocol fields and query structure must continue to bind; only semantically invalid bound measurements are omitted. Existing metric names, types, labels, units, and public labels remain stable. Unknown query parameters remain ignored. Duplicate recognized parameters, including binder-equivalent case variants, fail before metric application with HTTP 400. No new validation metrics are allowed.

Sanitized diagnostics may report a bounded count, source category, an allow-listed field name, and a fixed classification reason. Never include raw values or raw request/response data. HTTP success remains empty-body HTTP 200. MVC request-level errors retain the existing sanitized HTTP 400 response.

## Verification completed

### Unit and timestamp tests

- Unit coverage includes all classification kinds and boundaries, missing/empty/whitespace, zero, malformed values, overflow, NaN/infinities, fractions, integer-only values, timestamp tolerance, and local/cloud parsing. Tests verify exact cloud millisecond precision, out-of-range values, invalid cloud timestamps with valid sibling measurements, and equivalent local-seconds/cloud-milliseconds lightning event instants.
- Local zone-less UTC normalization is tested under multiple cultures and `TZ` settings. Actual-host tests verify malformed local dates and malformed numeric input remain HTTP 400.

### Endpoint and compatibility tests

- Malformed numeric/date text rejected by existing MVC binding returns HTTP 400 and leaves all relevant metrics unchanged.
- Semantically invalid values return HTTP 200; valid sibling fields are written and invalid fields are not.
- All-invalid and missing-only successfully bound packets return HTTP 200 and do not mutate metrics.
- Explicit zero is written. Missing/invalid values leave previous gauge values unchanged.
- Duplicate recognized parameters return HTTP 400 and zero writes, including duplicate values and case variants. Unknown parameters, including repeated unknown parameters, remain ignored.
- All 16 WS-5000 fixtures return HTTP 200 with an empty body. Metric values are checked with focused synthetic endpoint cases; fixture-by-fixture metric-value assertions are not claimed.
- Synthetic credential sentinels do not appear in validation diagnostics or HTTP responses.

### Concurrency and failure injection

- A deterministic barrier test verifies simulated local and cloud packet applications share the same static apply lock and cannot interleave. Both production callers use this same boundary.
- An injected property-read/preparation failure before completion of the write plan produces no gauge writes.
- Inject an unexpected failure during application and assert/document that preceding writes may remain. Do not assert rollback.
- A deterministic barrier test verifies the shared writer lock serializes local/cloud apply callbacks. Concurrent scrape visibility is not tested transactionally; the implementation provides no scrape-level atomicity.
- Cloud HTTP polling completes before validation and metric application. Parsing, validation, labels, and write-set construction run outside the apply lock.

### Executed regression suite

- .NET 10 solution tests in isolated Ubuntu WSL: **126 passed, 0 failed, 0 skipped**. The run includes actual ALS host checks.
- All 16 sanitized WS-5000 fixtures returned empty-body HTTP 200 through the actual host.
- All 32 synthetic online cases were replayed. Intentional changes from the older fixture expectations: repeated recognized parameters now return 400; the corrected soil channel 1 case returns 200; numeric fractional and integer lightning distance cases return 200 under Phase 2.1 behavior.
- Thirteen soil channel/zero/missing/invalid cases and seven lightning distance/event cases passed.
- Existing credential regressions and a new validation diagnostic sentinel test passed. Diagnostics report only an invalid count and source category.
- Non-incremental solution build succeeded with 0 errors and one existing CS8619 warning in `Core/Settings/FileBasedSettingsService.cs:31`.
- Phase 0 fixtures were not modified.

## Remaining evidence and implementation checks

- The cloud DTO consumes `dateutc` only. Its ISO `date` parser is available and tested, but the DTO does not fall back to it; adopting such a fallback requires explicit approval.
- The historical capture does not include cloud traffic or cloud receipt timestamps. No claim is made about cloud observations from actual hardware.
- Metric application is serialized among ALS writers only. Prometheus scrapes are not transactionally synchronized with packet updates, and unexpected apply-phase failures are not rolled back.
- Missing values leave prior gauges present. Freshness, duplicate observation detection, timestamp ordering, normalized observations, authoritative snapshots, and safety decisions remain Phase 3 work.
