# Phase 2.6 — Ingestion Validation and Metric Application

Status: implementation complete; awaiting maintainer review. No commit or push has been made.

Baseline: `d430a4a1312602f210010aca701a1e5512f520b0` on `develop`.

## Summary

Local and Ambient Weather cloud measurements now pass through field-level semantic validation before the existing Prometheus metrics are updated. Missing and invalid measurements are omitted, valid siblings continue through, and valid zero values are applied. The typed MVC model binding contract remains in place for local requests. A packet's accepted Prometheus writes are fully prepared before any gauge is changed, then applied under one shared process-wide writer lock.

The approved policy and evidence are in [PHASE2_6_INGESTION_POLICY.md](PHASE2_6_INGESTION_POLICY.md).

## Phase 2.8 correction to duplicate detection

The Phase 2.6 detector counted bare and prefixed keys separately. A request such as `tempf=81&request.tempf=82` returned HTTP 200 and changed the outdoor temperature gauge. The controller now counts both names against the same property before dispatching any handlers. Clients should send each recognized property once. MVC binding of distinct properties is unchanged.

New tests cover mixed spellings, metadata, timestamps, sanitized errors, unchanged weather samples and recovery on the next valid request. [Phase 2.8 verification](PHASE2_8_INGESTION_AUDIT.md) passed. The results below describe Phase 2.6 only.

## Changed files

- `CHANGELOG.md` — records field-level validation, duplicate handling, and serialized writer behavior.
- `project-docs/ROADMAP.md` — marks Phase 2.6 complete and records its limits and timestamp mapping.
- `project-docs/PHASE2_6_INGESTION_POLICY.md` — consolidates approved behavior and evidence with implementation results.
- `src/Api/Controllers/AmbientWeatherMetricsController.cs` — captures one receipt time per local request, rejects duplicate recognized query parameters before handlers run, and returns an explicit empty HTTP 200 result on success.
- `src/Api/Properties/AssemblyInfo.cs` — grants the NUnit assembly access to the internal duplicate detector for focused tests.
- `src/Common/Validation/ObservationValidator.cs` — adds local timestamp, cloud Unix-millisecond, cloud ISO date and binary-indicator classification while retaining the Phase 2.5 measurement bounds and five-minute future tolerance.
- `src/Core/AmbientWeatherNetwork/AWNBackgroundCollector.cs` — captures one receipt time per cloud device packet and passes it to metric handlers.
- `src/Core/AmbientWeatherNetwork/Dto/Device.cs` — consumes the cloud `dateutc` JSON token as Unix milliseconds, distinguishes missing from invalid, and removes the `DateTime.UtcNow` fallback.
- `src/Core/MetricsHandlers/IMetricsHandler.cs` — adds a receipt-time overload with a compatibility default implementation.
- `src/Core/MetricsHandlers/PrometheusMetrics/AmbientWeatherPrometheusMetrics.cs` — exposes the existing resolved label values for pre-apply preparation while preserving public label behavior.
- `src/Core/MetricsHandlers/PrometheusMetrics/PrometheusHandler.cs` — routes normal packet processing through preparation and shared application.
- `src/Core/MetricsHandlers/PrometheusMetrics/PrometheusPacketWriter.cs` — maps the existing emitted fields, classifies values, resolves metric and label identities, prepares the complete write set, and serializes gauge updates.
- `src/Core/Properties/AssemblyInfo.cs` — grants the NUnit assembly access for controlled preparation/apply failure tests.
- `src/UnitTests/CloudTimestampTests.cs` — tests the actual cloud DTO dateutc mapping, timestamp precision, fallback removal, and valid measurements beside invalid dates.
- `src/UnitTests/Common/LightningDistanceTests.cs` — verifies local seconds and cloud milliseconds mappings and equivalence for one historical lightning event instant.
- `src/UnitTests/IngestionAtomicityTests.cs` — tests mixed/zero/missing/invalid updates, preparation and apply failures, sanitized diagnostics, shared writer serialization, and duplicate-name matching.
- `src/UnitTests/IngestionEndpointTests.cs` — runs the actual ALS API host for endpoint, fixture, synthetic-case, and metric descriptor regressions.
- `src/UnitTests/ObservationValidatorTests.cs` — covers measurement bounds and source timestamp boundaries, culture, timezone, precision, and overflow.
- `src/UnitTests/SoilMoistureTests.cs` — preserves the 13 soil channel cases in the full suite.
- `src/UnitTests/UnitTests.csproj` — copies the existing synthetic request and Prometheus descriptor fixtures for integration tests; fixture contents are unchanged.

The implementation adds no NuGet dependency and no new Prometheus metric.

## HTTP and measurement behavior

- MVC typed binding is retained. Structurally malformed requests and recognized values that fail binding return HTTP 400 before handlers run and produce zero metric writes.
- Duplicate recognized query parameters return a sanitized HTTP 400 before writes. Matching is case-insensitive, accounts for repeated values and the binder's bare/property-prefixed names, and ignores unknown keys.
- Successfully bound packets return HTTP 200 with the existing empty body, including mixed-invalid, all-invalid, and missing-only packets.
- Each bound measurement is classified independently. Valid values are kept, semantically invalid values are omitted, and missing/invalid values do not clear existing gauges. A valid zero is written.
- Existing metric names, gauge types, label names/order, units, and public label behavior are preserved. Diagnostics contain a bounded invalid count and source category, not values, query text, station identifiers, or credentials.

## Timestamp evidence and implementation

### Local custom-server `dateutc`

Ambient Weather's [official AWnet Advanced Settings and Ambient Weather Protocol documentation](https://ambientweather.com/support/aw-misc) specifies the local custom-server representation as `YYYY-MM-DD HH:MM:SS` and states that it is UTC, not local time. The sanitized overnight capture contains 7,524 local source/receipt pairs; every source timestamp has that documented shape. When interpreted as UTC, receipt-minus-source differences were -0.009239 seconds minimum, 0.880735 seconds median, 0.883 seconds mean, and 3.210752 seconds maximum. The documented protocol semantics establish UTC; the capture corroborates them. No capture data or private identifiers are included here.

Local input remains a typed MVC `DateTime?`, preserving the existing HTTP 400 behavior for a date value the binder cannot parse. After binding, the original query value is independently parsed with invariant culture and the exact `yyyy-MM-dd HH:mm:ss` format, then interpreted as UTC without consulting the host timezone. A value the binder accepts but that is outside the documented station format returns HTTP 200 and omits the timestamp metric while retaining valid sibling measurements. Missing and invalid source dates do not generate a timestamp metric.

### Cloud `dateutc` and `date`

The [Ambient Weather API device-data reference](https://github.com/ambient-weather/api-docs/blob/master/docs/device-data.md#time) documents `dateutc` as Unix milliseconds in UTC and `date` as an ISO 8601 representation of the same time. Inspection of the existing `Device` JSON constructor and mappings establishes that ALS consumed `dateutc`; it did not consume `date`.

The DTO continues to consume only `dateutc`. JSON integer values are parsed as Unix milliseconds, retaining millisecond precision and rejecting token/type or range errors without substitution. The DTO's former invalid-date fallback to current UTC is removed. A separately named, invariant `ClassifyCloudIsoDate` parser is implemented and tested, but `date` is not an implicit fallback. No approval was given to change source precedence. Consequently, an absent or invalid `dateutc` does not use a simultaneously present `date` value.

For lightning events, the official [local Ambient Weather protocol table](https://ambientweather.com/support/aw-misc) specifies `lightning_time` as seconds since January 1, 1970 (row 94). The official [cloud device-data table](https://github.com/ambient-weather/api-docs/blob/master/docs/device-data.md#lightning) specifies milliseconds since 1970 UTC. The local `AmbientWeatherMetricsPostRequest` and shared contract retain `ulong? Lightning_Time` in seconds; the cloud `Device` constructor and property retain the field in milliseconds. The earlier report's unspecific “Unix seconds” wording was a documentation ambiguity, not a conversion defect: the Phase 2.6 packet writer does not map this event field to an existing Prometheus metric. A regression verifies that `1040615787` local seconds and `1040615787000` cloud milliseconds classify to the same UTC instant. Neither is substituted with receipt time.

Local and cloud receipt times are captured once per request/device packet and passed through the handler call. The inclusive five-minute future tolerance is preserved: future values within the boundary classify as clock skew; values beyond it are invalid and do not produce an observation timestamp metric. Lightning event time is a separate source-specific field: the local Ambient Weather protocol table specifies `lightning_time` as Unix seconds, while the cloud API device-data table specifies Unix milliseconds UTC. The local contract and DTO retain `ulong` seconds; the cloud `Device` constructor maps `lightning_Time` to `ulong` milliseconds. Regression coverage classifies the corresponding values (`1040615787` seconds and `1040615787000` milliseconds) and verifies they yield the same UTC instant. The current Prometheus writer has no lightning event timestamp metric, so it preserves the DTO value and does not publish it. No current-time substitution is used. Timestamp ordering and freshness are not implemented.

## Synchronization and limits

`PrometheusPacketWriter.Prepare` runs outside the shared apply lock. It reads each mapped contract field, classifies it, resolves the existing gauge and final public labels, and builds the entire write list before `Apply` is called. A failure during preparation therefore leaves the packet with zero writes. Local and cloud processing both reach the same static `ApplyGate`; the lock covers only gauge application.

This is serialized application among ALS writers, not a Prometheus transaction. Scrapes can observe a subset of a packet while its gauges are being applied. An unexpected exception during application may leave the already-applied prefix in place; there is no rollback. No ordering between observations is imposed. Missing/invalid values leave previous gauges intact, so stale values remain until later architecture work adds freshness/state semantics.

## Verification

Executed in the isolated Ubuntu 22.04 WSL environment with .NET SDK `10.0.405`:

- Full solution Debug build: **succeeded, 0 errors**. A non-incremental build emitted one existing CS8619 nullability warning in `Core/Settings/FileBasedSettingsService.cs:31` (`Task<AppConfiguration?>` does not match `Task<AppConfiguration>`); this file was not changed.
- Full NUnit suite: **126 passed, 0 failed, 0 skipped**.
- Actual ALS API host: endpoint behavior, binding failures, duplicate handling, empty success bodies, metric values, and descriptors checked.
- WS-5000 hardware fixture replay: **16/16** sanitized packets returned HTTP 200 with empty response bodies.
- Synthetic online replay: **32/32** cases executed. Expected differences are repeated recognized parameters returning 400; the previously defective soil channel 1 case returning 200; and lightning distance cases returning 200 under the completed earlier fix.
- Soil moisture tests: **13 cases** present and passing. Lightning tests: **8 cases** present and passing, including local/cloud event timestamp equivalence.
- Security sentinel regression: synthetic credential/station sentinel was absent from validation diagnostic output.
- Metric compatibility: existing Phase 0 `HELP`/`TYPE` descriptors and the label schema were checked against the committed synthetic baseline fixture.
- Phase 0 fixtures were not modified.

The suite includes injected preparation failure before the first apply and injected apply failure after a preceding write. It also includes a deterministic barrier test showing shared local/cloud apply callbacks cannot interleave. It does not claim scrape-level atomicity or test every possible unexpected Prometheus library failure.

## Remaining limitations and Phase 3 dependencies

- Cloud `date` is not used as a fallback for cloud `dateutc`. This preserves the inspected existing mapping; a different precedence rule requires a separate approved policy.
- No actual cloud-service traffic was used to establish runtime behavior. Cloud timestamp evidence is the published API reference plus JSON/DTO tests.
- The capture corroboration covers only the captured WS-5000 local records.
- Lightning event timestamps are preserved in source contracts but are not currently emitted as Prometheus metrics or classified during normal metric application; source-specific classification is covered by regression tests.
- The existing local MVC binder still controls request-level malformed-date rejection. A successfully bound but non-protocol timestamp format is now omitted from the timestamp metric; clients that relied on non-documented local date formats may observe this intentional compatibility change.
- Measurement invalidity does not clear a previously published gauge. There is no authoritative snapshot or per-field freshness state.
- Phase 3 remains responsible for normalized observations, immutable authoritative snapshots, atomic publication and consistent downstream reads, per-measurement validity/freshness, duplicate/out-of-order protection, and safety decisions. Failed snapshot preparation must not partially modify authoritative state.
- Prometheus scrapes can see intermediate combinations during multi-gauge writes; unexpected apply failures are not rolled back.

## Repository status

The changes are uncommitted and unpushed on `develop`, still based at `d430a4a1312602f210010aca701a1e5512f520b0`. The packet capture listener was not contacted or stopped. Final diff checks and fixture-integrity checks are recorded in the completion response.
