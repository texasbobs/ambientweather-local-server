# Phase 8B — Reported lightning telemetry in InfluxDB

**Implementation approved. Production deployment pending.** This additive extension of [Phase 8](PHASE8_ARCHITECTURE.md) applies to future eligible reports only. See the [archive schema](INFLUXDB.md#reported-lightning-telemetry).

## Additive schema

Keep one sparse `als_weather_v1` point per eligible commit with the existing `station` and `source` tags. Keep all 104 existing field mappings, units and types. Add five fixed field names for four reported quantities. At most four of the new fields can be present in one point. Do not add tags or series for event identifiers.

| Core input | Field | Meaning |
|---|---|---|
| Lightning_Day | `lightning_daily_count` | Reported nonnegative integer count. Retain zero and decreases without assuming a reset. |
| Lightning_Distance, local | `lightning_distance_reported_km` | Raw decimal magnitude in documented local kilometres. |
| Lightning_Distance, cloud | `lightning_distance_reported_mi` | Raw decimal magnitude in documented cloud miles. |
| Lightning_Time | `lightning_last_strike_unix_ms` | Last reported strike instant in UTC Unix milliseconds. |
| Batt_Lightning | `lightning_battery_raw` | Raw binary code 0 or 1. No interpretation. |

Use the existing float field convention and invariant formatting. Validated counts, binary codes and supported UTC Unix milliseconds are exactly representable in binary64. Preserve the source distance magnitude without conversion or display rounding. Document normal float storage precision for decimals. Keep integer semantics for count, time and battery in the documentation.

The [Phase 3 evidence table](PHASE3_ARCHITECTURE.md) records the [local protocol](https://ambientweather.com/support/aw-misc) and [cloud dictionary](https://github.com/ambient-weather/api-docs/blob/master/docs/device-data.md#lightning). Unit evidence is documented, pending physical qualification. Require matching source and unit on the typed distance and accept only documented or verified evidence. Omit inconsistent or unknown combinations without losing eligible siblings. Never rely on the verified-only conversion property for this archive.

## Admission and timing

1. Extend [LineProtocol.Encode](../src/Api/Influx/LineProtocol.cs) in the existing background writer. Preserve the configured station, valid observation time, same-commit stamp, field validation and source/family age limits at receipt. Use the battery family for the detector code. Explicitly allow only that battery field. Never export another status flag by type alone.
2. Read current changed `LatestDated` attempts. Do not read the merged `LastStrike`, `EventChange`, `LastValid` or a cached snapshot. Omit absent, invalid, conflicted or stale reports without filling gaps. Preserve valid zeros. A lightning-only commit can produce a point.
3. Keep the point timestamp equal to `ObservedUtc` in milliseconds. Use the existing typed `StrikeTime.Utc` only when its own quality is valid. Local Unix seconds and cloud Unix milliseconds are already decoded in [Fields](../src/Core/Weather/Fields.cs). Convert once to Unix milliseconds. Skip skewed, invalid and zero event times. Neither source has established a genuine event at zero. A valid old event can appear in every fresh report.
4. Write equal values again at each distinct eligible observation time. Retain existing same-time duplicate suppression, conflict handling and sparse additions. Preserve point identity across retries. Never count repeats as new strikes or synthesize a strike from a count change. A distance alone is an unassociated report. Never pair a later field with an earlier event.
5. Preserve the existing single reader, 256-commit queue with oldest eviction, single in-flight batch, 32-point / 128 KiB / five-second flush limits, deadlines, bounded retries, cooldowns, cancellation and loss counters. No additional network requests per observation, blocking ingestion, new storage or worker. Disabled export remains inert.

## Regression and acceptance gates

- Preserve a frozen comparison of the 104 original mappings and representative encoded points. Verify the additive field allowlist in [InfluxTests](../src/UnitTests/InfluxTests.cs). Check 109 unique output names across sources, mutually exclusive distance keys and no new tags. Preserve the 21 previously observed fields whenever their inputs qualify.
- Exercise local and cloud reports independently with zero and nonzero counts, count decreases, zero and fractional distances, both battery codes, invalid codes, missing sensors, unsupported units and mismatched source. Test lightning-only and mixed valid/invalid packets. Check invariant formatting under different cultures.
- Replay sanitized fixtures only in isolation. Two fresh reports one minute apart with the same historical strike must produce two point times and an identical strike field. Check local seconds, subsecond cloud times, old strikes, clock skew, invalid times, exact age limits, duplicates, older packets, equal-time additions and conflicts. Check disappearance and return without carry-forward.
- Use a local test listener to verify exact request bytes, observation timestamps and retry identity. Exercise batch byte and point limits, queue saturation, timeout, partial failure, permanent rejection, cancellation and disabled export. Demonstrate ingestion and other integrations continue during outage.
- Run the full unfiltered suite in an isolated verified tree. Document the amended schema in INFLUXDB.md and PHASE8_ARCHITECTURE.md. Verify representative writes and independent readback in a disposable test bucket with separate write-only and read-only credentials. Compare all supplied fields, times, zeros, gaps and repeats. Dashboard guidance should show reported values with explicit source and units. Never sum daily counts across reports or label repeated reports as strike events.

## Safety boundary

Keep lightning protection unavailable until independent [Phase 7B qualification](PHASE7_ARCHITECTURE.md#6-phase-7b-lightning--physical-prerequisite). Verify the existing refusal of lightning protection and unchanged safety diagnostics. No inference of detector availability, battery health, safe weather, event recency or a clear interval is permitted from this telemetry. Archive failures and historical readback cannot influence SafetyMonitor.

## Isolated verification and deployment proposal

The local delivery exercise used a disposable InfluxDB OSS 2.9.1 instance and an isolated ALS process on loopback. The test used five synthetic uploads at distinct observation times, including a repeated historical strike, a decreasing count, zero values and a final weather-only report. A separate reader matched all 18 expected field values, point times and tags. Cloud conversion is covered by synthetic DTO tests. No production data was written.

A second exercise replayed all 16 sanitized WS-5000 fixtures through the accepted build at `94c091d9` and the updated build in separate disposable databases. Both runs used the same rebased observation times, retaining the historical strike field. Readback matched all 324 original field values, station and source tags and observation timestamps. The new build returned 388 values including exactly 64 additional lightning values. These represent 16 reports of the same historical event. No physical strike count was inferred.

All 104 prior mappings matched the accepted source. All 109 output names appear in the schema. A clean isolated build had zero warnings and zero errors. The full suite passed 373 tests with no skips, including byte-limit splitting and recovery after an oversized line.

### Proposed supervised rollout

After separate approval, build the reviewed commit from a clean export, re-run the regression and privacy gates and verify the self-contained Linux x64 manifest before and after transfer. Preserve the current release, private configuration, protected credential and state. Check control samples of ingestion cadence, archive delivery and service health before the change.

During a supervised window, stop ALS gracefully, switch the versioned release link and restart manually with existing service hardening and integration settings. Leave automatic startup, cloud polling and SafetyMonitor disabled. Verify live ingestion and the existing weather fields, then compare only naturally reported lightning values against independent readback. Monitor queue depth, accepted batches, retries, failures and losses. Do not inject fixtures or replay missed reports in production.

For a regression, stop the service, restore the previous link, restart and verify ingestion and delivery again. Record any gaps. Leave existing archived points intact. The previous writer simply stops adding the new fields. This procedure grants no deployment or unattended operation approval.
