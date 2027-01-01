# Phase 2.5 — Approved measurement and timestamp validation policy

This policy records the maintainer-approved classification rules. The reusable helpers implement classification only. They are not integrated into request acceptance or metric updates. Mixed-field acceptance and atomic writes remain Phase 2.6 work.

## Numeric classification

For each measurement, classify absent, empty and whitespace-only input as **missing**. Classify malformed text, overflow, NaN, positive infinity and negative infinity as **invalid**. Preserve explicit zero as a valid value where the field's rule allows it. Parse numeric text with invariant culture. Never round, clamp or substitute. Preserve extreme finite weather values when no evidenced bound applies.

| Measurement | Accepted classification | Evidence and limits |
|---|---|---|
| Temperature, dew point, feels-like, PM sensor temperature and soil temperature | Any finite numeric value | Fahrenheit is documented by existing contracts. No universal physical maximum supported by reviewed material. |
| Relative humidity, including auxiliary sensors | 0–100 percent RH | Existing ALS field documentation says 0–100%. |
| Wind speed, gust, averages and max daily gust | Finite and >= 0 mph | Existing field descriptions document mph. No universal maximum established. |
| Wind direction, gust direction and averages | 0–360 degrees, preserving 360 | Contract says 0–360. Normalize only in Phase 3 if needed. |
| Relative and absolute pressure | Finite and > 0 inHg | Contract documents inHg. No universal upper bound established. |
| Rain rates and accumulations | Finite and >= 0, using the documented field unit | Existing names and metrics use inches. Do not impose accumulation monotonicity across windows. Exact `hourlyrainin` semantics need verification before deriving rates. |
| Solar radiation | Finite and >= 0 W/m² | Existing contract documents W/m². No universal maximum established. |
| UV | Finite and >= 0, fractions allowed | No integer-only rule or universal maximum without protocol evidence. |
| Soil moisture | 0–100 percent | Existing contract documents percent. |
| Lightning distance | Finite decimal and >= 0, with raw units retained | Local units remain unverified. No maximum or conversion. |
| Strike counts | Finite integer and >= 0 | Field is documented as a count. Do not infer absent counts or reset semantics. |
| Battery and relay indicators | Preserve the existing two-value wire representation | Do not infer health polarity. Lightning battery polarity remains unverified. |

No undocumented sensor maximums are allowed. Local and cloud contracts may deserialize values differently. The classifier accepts invariant text and nullable typed numeric values. Contract-specific wire parsing remains separate.

## Timestamp classification

Keep source observation time, lightning event time and server receipt time conceptually separate. The classifier takes receipt time explicitly so tests are deterministic.

- Missing timestamps classify missing. Malformed or out-of-range timestamps classify invalid. Neither receives a substitute timestamp.
- Parse using invariant rules, assume UTC for timezone-less values, and return UTC. Source-specific wire formats still need verification before ingestion integration.
- A future timestamp up to and including five minutes after receipt classifies as clock skew. The first representable instant beyond five minutes is invalid.
- Historical lightning event timestamps remain valid independently of packet age.
- Future timestamps cannot extend measurement freshness. Repeated receipt of an old observation cannot make it fresh.
- Authoritative freshness, ordering, duplicate and out-of-order behavior are deferred to Phase 3.
- Local lightning event values documented as Unix seconds can use the seconds helper. Do not infer a cloud lightning timestamp unit without protocol evidence.

## Mixed measurements, HTTP and safety

The long-term direction classifies each field as valid, missing or invalid. A valid hazardous weather value remains usable when an unrelated field is invalid. Invalid measurements never establish safe conditions.

Until Phase 2.6, retain request-level malformed-input rejection and do not integrate field-level classification into packet acceptance or Prometheus writes. Phase 2.6 must define mixed-packet response semantics and atomic updates together. This avoids promising partial acceptance or partial metric writes prematurely.

## Evidence and deferrals

Evidence reviewed includes the local/shared contracts, cloud `Device` DTO, Prometheus handler, sanitized 1,160-packet WS-5000 capture, field documentation, Phase 0 runtime and initial audit, Phase 2.1–2.4 reports, and the [Ambient Weather device data dictionary](https://github.com/ambient-weather/api-docs/blob/master/docs/device-data.md). The evidence does not establish universal maximums for most measurements, local lightning distance units, detector battery polarity, every cloud timestamp format, or exact rain rate semantics.

- **Phase 2.6** will integrate field classifications with HTTP acceptance and atomic metric update behavior.
- **Phase 3** will define normalized observations, source/event/receipt storage, freshness, ordering and snapshot behavior.
- Model-specific physical maximums require published device or protocol evidence before adoption.

The existing cloud DTO still substitutes current UTC for an invalid date. The helper classifies invalid raw timestamps without substitution, but the legacy DTO defect remains until the approved ingestion integration work.
