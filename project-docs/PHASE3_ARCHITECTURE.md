# Phase 3 architecture — authoritative weather observations and station snapshots

**Status: approved by the maintainer.** Decisions A–F and the clarifications below govern Phase 3. Implementation has not started. The Phase 2 baseline is `develop` at `c1d3c347ccc592f17cd069634372c0b89ccf512d`.

Start with [inventory and characterization](#implementation-order). Phase 3 acceptance uses fixtures, synthetic inputs, automated concurrency and resource checks, and a short controlled workload. Physical sensor transitions, live cloud access and deployment qualification are outside its completion criteria. See the [roadmap](https://github.com/philosowaffle/ambientweather-local-server/blob/main/project-docs/ROADMAP.md).

## Approved design

### Network policy and station identity

ALS is a general-purpose weather server for diverse environments. The application and distributed service defaults impose no source or destination IP, subnet or VLAN restrictions. Keep listener addresses, ports and integration endpoints configurable. Keep deployment addresses out of application logic and distributed defaults. Administrators manage network security. Firewall examples are optional, as are reverse proxies.

The shared HTTP listener is unauthenticated. Any reachable client can submit observations, read enabled interfaces and potentially change Alpaca connection state. Avoid public Internet exposure. Preserve request and measurement validation, credential protection, least privilege and non-network service hardening in every deployment.

Station bindings select observation streams. They do not authenticate network peers. A single compatible MAC-less local replacement can retain the same administrative ID with `SingleSenderLocal` regardless of IP address. Avoid simultaneous anonymous senders because they share that identity. Reassess the binding if a replacement reports a MAC.

### Observation processing

Use one in-process weather store in Core. Both ingestion paths submit a validated, immutable packet of changes. Publish one immutable station snapshot containing separate local and cloud state. A reader takes one snapshot and one time sample for an entire operation. Prometheus remains a compatibility output. The weather store works offline with every optional integration disabled.

A packet is evidence about some fields at a particular time. A snapshot retains the most recent evidence **for each field**. Its publication version says which changes became visible together. It does not mean that all readings were taken together.

### Approved decisions A–F

| ID | Approved decision | Consequence and alternative |
|---|---|---|
| A | In-memory singleton, one short writer lock, atomic publication of an immutable station snapshot and its committed change set, no database or required worker. | A restart starts with unknown weather. Add persistence only for separately approved needs such as future safety holds. Per-station locks add coordination cost without demonstrated contention. |
| B | Explicit station bindings, separate local and cloud histories, no automatic source preference or fallback. Allow an explicit single-sender local binding for MAC-less stations. Without a binding, permit one provisional local stream. | Unidentified data can be displayed with a warning. It cannot establish a trusted station or safety state. Requiring an explicit binding before any display would exclude the captured WS-5000 by default. |
| C | Canonical metric units, typed values, explicit unresolved semantics and a fraction-capable UV core. Preserve current UV wire types. Record source-specific lightning units as documented metadata. | Widening the public UV contracts changes binding and compatibility. Approve that separately with fixtures. Never guess a physical unit to fill an inventory slot. |
| D | Per-field observation-time ordering, sticky conflicts at equal times, no receipt-time substitution, independent lightning history and conservative read-time freshness. | Some corrections remain conflicted until a newer timestamp arrives. Last-arrival-wins would allow replay to refresh data. The approved freshness defaults govern display. ClockSkew observations never qualify as trusted safety evidence. |
| E | Preserve packet-based Prometheus behavior, including older packets, alongside ordered authoritative state. Bound new station and metric identity admission. | Legacy gauges may differ from snapshots. The approved cap changes behavior for high-cardinality installations. Switching gauges to ordered-state semantics would require a separate migration. |
| F | Keep existing HTTP success and rejection rules for normal traffic. On an unexpected failure preparing or publishing core state, return a sanitized 500 with no weather writes. Isolate optional output failures after publication. | Returning 200 on an internal core failure would hide data loss. A cloud processing failure must be isolated to the affected device. |

The interfaces below illustrate the approved semantics. Implementation details can evolve within these decisions.

## Evidence and scope

Use the [Phase 2 completion record](PHASE2_COMPLETION.md), [validation rules](PHASE2_5_VALIDATION_POLICY.md), [ingestion policy](PHASE2_6_INGESTION_POLICY.md) and [coverage audit](PHASE2_8_INGESTION_AUDIT.md) as the compatibility baseline. Earlier statements about pending integration and cloud timestamp substitution are historical.

- The [local controller](https://github.com/philosowaffle/ambientweather-local-server/blob/main/src/Api/Controllers/AmbientWeatherMetricsController.cs) and [cloud collector](https://github.com/philosowaffle/ambientweather-local-server/blob/main/src/Core/AmbientWeatherNetwork/AWNBackgroundCollector.cs) currently call metric handlers directly. [Program.cs](https://github.com/philosowaffle/ambientweather-local-server/blob/main/src/Api/Program.cs) registers the Prometheus handler unconditionally, even though endpoint exposure is opt-in. There is no authoritative store to read when metrics are disabled.
- The [16 sanitized fixtures](fixtures/runtime/hardware/ws5000/observations.jsonl) contain 14 packets with 32 named fields and two with 25. All omit MAC. The seven disappearing fields are six rain amounts and BattRain. Stations send partial packets. A complete replacement on each upload would discard unrelated evidence. See the [1,160-packet analysis](WS5000_CAPTURE.md), including two identical sets of readings with different observation times.
- Additional read-only analysis used the first 12,796,709 bytes of the local observation capture, ending at a newline, SHA-256 (digest retained privately). All 7,718 records had increasing dateutc values. None had MAC. All had integer UV, range 0–7. Rain battery was absent in 695 records. This fixed prefix extends the previously reported windows. It is not a new committed fixture or a census of all supported models.
- In that prefix, only the first 1,998 records contain strike time and distance, always 1040615787 (rebased) and 27. Daily count and detector battery appear together in 7,351 records, both always zero. After record 1,998 all four disappear, then count and battery return without event fields. The cause is unknown. This is direct evidence against equating a missing event with a missing detector, or unchanged last-strike data with a new strike.
- No authenticated cloud capture or paired strike transition establishes this installation's cloud behavior. Distinguish **contract support**, **vendor documentation**, **observed packet shape** and **verified physical behavior**. The inventory below covers current ALS contracts. It does not claim support for every optional vendor sensor.

## Ingestion and ownership

~~~text
Local GET → existing MVC checks ──────────────┐
                                             ├→ normalize → merge and publish → snapshot readers
Cloud poll → each successfully decoded device ┘                    │
                                                                  └→ optional packet-based metrics
~~~

1. At the existing receipt boundary capture UTC and a monotonic timestamp once using an injected TimeProvider. Assign a process-local receipt sequence for diagnostics and concurrent untimed arrivals. Cloud receipt is when ALS processes that returned device, not the time the vendor received its measurement.
2. Preserve typed MVC binding, the full-name allowlist, ordinal case-insensitive single-prefix duplicate check and exact raw local date handling. A malformed or duplicate request produces the existing sanitized 400 before any state, contact or weather output changes. Ignore unknown fields. Do not reinterpret mixed property scopes or introduce a permissive query parser. Preserve the existing URL, leading empty segment tolerance and empty 200 behavior. Route changes belong to Phase 4.
3. Resolve the source and station at the adapter. Use the existing cloud device MAC fallback without persisting or mutating the transport object in the store. Carry no raw request, secret, URL, header, arbitrary string or cloud location object into weather state. Discard DTO references after dispatch.
4. Build an immutable, source-specific observation outside the writer lock. Use the existing validators before conversion. Keep only supplied fields, bounded reason codes, evidence of presence where available, and packet time quality. An invalid value is a result for one field. A thrown preparation error aborts the whole candidate. Unknown-only and empty requests must not allocate stations or signal detector health.
5. Submit once through the same service for local and cloud, before any optional output. Merge against the latest state under the writer lock. Publish only after the entire candidate succeeds. No handler calls, I/O, logging or asynchronous waits inside the lock. When a cloud response contains several devices, each is its own publication boundary.
6. After a successful decision, independently apply optional outputs. A recognized duplicate **query property** is rejected before this point. A repeated **observation** can reach the legacy writer for compatibility. Unexpected metric preparation or apply failures leave the authoritative snapshot intact and produce only bounded diagnostics. Do not swallow host cancellation. No external integration can gate ingestion or write back to the store.

**Cutover.** Initially leave the verified PrometheusPacketWriter in place behind its existing interface. Invoke it only when enabled and keep the original transport object confined to that call. The canonical observation and the adapter may reuse the same pure rules. Avoid deriving Prometheus floats by converting canonical metric quantities back to wire units. A future consolidation of field reads should follow parity evidence. Do not retain two active writers.

Use existing Common contracts and validation for transport compatibility, with weather types and the store under Core. Keep hosting and configuration wiring in Api. A small explicit catalog should describe each field's typed key, scope, validation rule, unit, window and source eligibility. Keep gauge references and label choices in the Prometheus adapter. A parity test can use reflection. Avoid reflecting over DTO properties on every core update, parallel hand-maintained conversion pipelines, a message broker or a generic event framework.

## Complete inventory and conversions

Reconciled the [local request](https://github.com/philosowaffle/ambientweather-local-server/blob/main/src/Common/Contracts/AmbientWeatherMetricsContracts.cs), [shared interface](https://github.com/philosowaffle/ambientweather-local-server/blob/main/src/Common/Contracts/IAmbientWeatherMetrics.cs), [cloud Device](https://github.com/philosowaffle/ambientweather-local-server/blob/main/src/Core/AmbientWeatherNetwork/Dto/Device.cs) and [Prometheus write plan](https://github.com/philosowaffle/ambientweather-local-server/blob/main/src/Core/MetricsHandlers/PrometheusMetrics/PrometheusPacketWriter.cs). Each has the same **159 nullable contract properties** plus the read-only Source discriminator. Four are envelope properties. Of **155 measurement, event and status slots**, 91 have existing gauge mappings and 64 do not. DateUtc has a separate gauge. Counts refer to properties, not gauge families or devices.

**Notation.** N expands to each integer 1 through 10 unless a narrower range is shown. P is the number currently mapped. Names are C# properties, not a promise that the same spelling binds on every device. Use distinct keys for location, channel and interval. A sensor number in one family does not associate it with another family without evidence.

| Properties | Slots | P | Canonical representation and rule |
|---|---:|---:|---|
| TempF, TempInF, TempNF, SoilTempN, PM_In_Temp | 23 | 23 | Temperature °C from °F, any finite value. Outdoor, indoor, numbered, soil and PM remain distinct. |
| DewPoint, DewPointIn, DewPointN | 12 | 12 | Dew point °C from °F, finite. Preserve supplied values only. |
| FeelsLike, FeelsLikeIn, FeelsLikeN | 12 | 12 | Apparent temperature °C from °F, finite. Preserve source provenance. |
| Humidity, HumidityIn, HumidityN | 12 | 12 | Relative humidity %, inclusive 0–100. |
| PM_In_Humidity | 1 | 0 | PM sensor relative humidity %, inclusive 0–100. |
| WindSpeedMph, WindGustMph, MaxDailyGust, WindSpdMph_Avg2m, WindSpdMph_Avg10m | 5 | 5 | m/s from nonnegative mph. Keep current, gust, daily maximum, two- and ten-minute means separate. |
| WindDir, WindGustDir, WindDir_Avg2m, WindDir_Avg10m | 4 | 4 | Degrees 0–360 inclusive. Preserve 360 and distinguish calm from direction. |
| WindGustMph_Interval | 1 | 0 | Raw interval maximum, unit unresolved for local protocol. Convert only with confirmed speed semantics. |
| DailyRainIn, WeeklyRainIn, MonthlyRainIn, YearlyRainIn, EventRainIn | 5 | 5 | Nonnegative mm from inches, retaining each window. Decreases can reflect reset. |
| HourlyRainIn | 1 | 1 | Local reported hourly amount in mm with unverified window semantics. Cloud rate in mm/h. Distinct keys. |
| TwentyFourHourRainIn, TotalRain | 2 | 0 | Nonnegative mm from inches where bound and evidenced. Separate rolling 24 hours and total. Verify aliases first. |
| BaromRelIn, BaromAbsIn | 2 | 2 | Relative and absolute pressure in hPa from positive inHg. No altitude inference. |
| SolarRadiation, UV | 2 | 2 | W/m² and unitless index respectively, finite and nonnegative. |
| SoilHumN | 10 | 10 | Soil moisture %, inclusive 0–100. |
| CO2, CO2_In, CO2_In_24h | 3 | 0 | ppm, separate base, indoor and indoor 24-hour average. |
| PM25, PM25_24h, PM25_In, PM25_In_24h | 4 | 0 | PM2.5 concentration in µg/m³. Preserve location and 24-hour aggregation. |
| PM10_In, PM10_In_24h | 2 | 0 | µg/m³ with source-specific particle identity. See naming conflict below. |
| RelayN | 10 | 0 | Discrete 0 or 1. No relay control or battery interpretation. |
| Leak1–4 | 4 | 0 | Typed NoLeak, Leak or LossOfCommunication for 0, 1 or 2. Code 2 is a reported fault, never a dry reading. |
| Lightning_Time, Lightning_Day, Lightning_Distance | 3 | 0 | Last-event UTC, nonnegative integral daily count, nullable nonnegative decimal distance with unit evidence. |
| BattIn, BattOut, Batt_Co2 | 3 | 3 | Typed binary reports. Preserve raw 0/1. |
| LowBattery, NormalBattery, BattN, BattRN, Batt_25, Batt_25In, BatLeak1–4, Batt_Lightning, BattSM1–4, BattRain | 34 | 0 | Independent binary reports. Do not treat missing as OK, infer channel pairing or assign a universal polarity. |
| **Total** | **155** | **91** | **64 currently unmapped. No new Prometheus series are implied.** |

Envelope fields are Mac and StationType (transient identity and public-label inputs), PassKey (sensitive input only) and DateUtc (observation time). Source is assigned by the adapter. The cloud UserDevice envelope supplies MacAddress and LastData. Exclude cloud account metadata and credentials.

**Conversion boundary.** For verified local and cloud values, °C = (°F − 32) × 5/9, m/s = mph × 0.44704, mm = in × 25.4, mm/h = in/h × 25.4 and hPa = inHg × 33.86389 using the [NIST conventional inch of mercury](https://www.nist.gov/pml/special-publication-811/nist-guide-si-appendix-b-conversion-factors/nist-guide-si-appendix-b8). Use double-backed quantity types, decimal for lightning distance, integers for counts and enums for discrete states. Validate conversion results for finiteness or overflow. Never round, clamp, derive a missing value, or confuse a valid wire zero with absence. Require finite, nonnegative concentrations with no invented ceiling. Retain unverified numeric reports in separate typed raw fields with an explicit reason, excluded from physical consumers.

### Wire differences requiring care

The vendor's [local protocol table](https://ambientweather.com/support/aw-misc) and [cloud data dictionary](https://github.com/ambient-weather/api-docs/blob/master/docs/device-data.md) describe different sources. Preserve existing DTO spellings and public signatures until an alias or widening has its own compatibility approval.

- **UV.** Local documentation specifies integer UV. The cloud dictionary identifies a WS-8478 exception to whole-number UV. Both current DTOs use nullable short. Store a fraction-capable UV index and test 3.75 directly in normalization. Preserve the current nullable short wire contracts throughout Phase 3. Characterize fractional JSON tokens and local decimal strings before widening. If enabled later, parse a finite numeric token without intermediate integer coercion, preserve 3.75 through snapshots and the existing UV gauge, and regression-test malformed, negative, null and overflow cases. Never treat a rounded integer as verified fractional support.
- **Rain and wind.** The [cloud rain definition](https://github.com/ambient-weather/api-docs/blob/master/docs/device-data.md#rain) identifies a rate. Local captures with hourly zero cannot establish a rate. Do not derive rain rate, sum overlapping counters or assume UTC rollover. The cloud gust has a documented ten-minute window. Keep the local reported gust distinct. Local protocol row 12 describes interval wind speed but lists angular units. Do not select a speed conversion by name alone.
- **Aliases.** Literal `24hourrainin` differs from TwentyFourHourRainIn. Cloud `totalrainin` differs from TotalRain, and the local example and table differ. A property on both DTOs does not establish successful wire binding. Some cloud indoor fields have an additional `_aqin` suffix. The local PM10_In description is PM1.0, while cloud `pm10_in_aqin` denotes PM10. Keep the source names distinct and do not silently relabel or merge these readings. New aliases need sanitized examples, explicit tests and the same canonical duplicate checks as existing names.
- **Scope.** Vendor-only fields such as cloud lightning_hour, leaf wetness and soil tension are outside the current contract. Do not fabricate them or create arbitrary user-defined keys. Promotion from raw or unsupported status requires a source-specific definition and evidence.

### Lightning is an event, a counter and a reporting signal

| Evidence | Representation and update rule |
|---|---|
| Last strike | Local Unix seconds and cloud Unix milliseconds convert to UTC using the approved helpers. Keep event time, report observation time and ALS receipt separate. A historical event stays historical even in a fresh packet. |
| Distance | The [local table, row 96](https://ambientweather.com/support/aw-misc) specifies km. The [cloud dictionary](https://github.com/ambient-weather/api-docs/blob/master/docs/device-data.md#lightning) specifies miles. Record these units as source-specific metadata with documented status. The WS-5000's constant 27 does not independently verify firmware scale. Keep raw decimal, documented unit, source and evidence status. For a verified profile only, expose nullable km directly or multiply miles by 1.609344. No unitless threshold comparisons. |
| Association | Couple a distance to a strike only when co-reported with its valid event time. A newer strike without distance gets null distance. A distance alone remains an unassociated report. Repeated event time can fill a previously missing distance once, but cannot create another strike or renew the event. Conflicting distances flag uncertainty. |
| Daily count | A supplied zero is a count, not proof of no recent strike. Preserve decreases as reported. Do not infer reset schedule, manufacture event timestamps or increment a cumulative total. |
| Detector | Track last report of each field, last count/battery evidence and last distinct strike separately. Repeated historical data and constant battery values do not prove liveness. Battery state and detector health remain unknown without a verified profile. The [cloud battery table](https://github.com/ambient-weather/api-docs/blob/master/docs/device-data.md#batteries) has sensor and gateway exceptions. |

Merge event history by valid **event time**, independently of observation order. A delayed packet can supply a previously unseen later event without refreshing packet readings. Older events cannot displace a later event. Invalid event times and implausible future events cannot advance history. Preserve an in-tolerance future event as uncertain evidence, never as permission to extend report freshness. Omitted fields do not erase history. Physical verification is mandatory before lightning-based safety evaluation in Phase 7. Phase 3 can close with documented units and simulated transitions. For that later verification, require paired console and sanitized packet observations for a known event, unit settings, detector disconnect/reconnect, no-strike behavior, battery transitions and count rollover. Do not generate strikes for testing. Record unresolved outcomes explicitly.

## Station identity, time and measurement state

### Resolve identity before allocating state

Use a bounded, operator-defined StationId separate from public labels. A station holds at most one local and one cloud stream. Configure source bindings to an exact permitted MAC or to the single local receiver when no MAC exists. A configured pair of bindings can link two streams to one station. Never infer a cross-source link from equal MAC, station type, temperature, timing, IP address or credential. Reject overlapping bindings and duplicate configured IDs at configuration validation. A bad binding must not authorize an unintended station.

For installations without mappings, allocate separate source-scoped slots for distinct bounded public MACs, using a stable normalized representation for well-formed addresses. Treat other bounded identifiers as opaque. Use the same passkey-overlap protection as existing public labels before retaining any identifier. Never derive a key, hash or fallback from PassKey. Do not expose the lookup key in public snapshots. No automatic cloud fallback when both MAC sources are absent. In configured mode, unmatched observations remain unassigned. Keep compatible accepted packet output subject to the separate metric budget.

**MAC-less WS-5000.** With no bindings, allow one explicitly marked provisional local slot. Its identity quality is ambiguous. Multiple anonymous senders cannot be separated with the current evidence. Do not advertise independent stations or silently associate this slot with a known station when a MAC appears. An operator may explicitly bind the dedicated local receiver to one StationId when exactly one MAC-less sender is expected. This establishes administrative identity only. It does not authenticate a sender or prevent another client from using the receiver. On a shared receiver require distinguishable public identities or leave data unassigned. Configuration changes must start a clean stream when identity changes.

### Four different time questions

| Question | State |
|---|---|
| When did the station observe the packet? | Nullable UTC observation and quality. Parse local raw date exactly as yyyy-MM-dd HH:mm:ss in UTC. Cloud dateutc accepts integer epoch milliseconds only. Preserve precision even though the cloud may report minute resolution. No ISO date fallback. |
| When did a reported strike occur? | Independent nullable UTC event time with its own source format and quality. |
| When did ALS receive evidence? | UTC receipt for display and monotonic timestamp for elapsed time, both from the same injected clock. Each supplied reading carries its packet stamp. |
| When did the source last contact ALS? | Separate last qualified packet receipt and last accepted observation. A repeated cloud poll can establish transport contact without establishing fresh weather. Do not call an empty upload a sensor update. |

Capture a monotonic sequence at adapter entry. Use it only to break concurrent receipt ordering for contact and untimed evidence. Sequence is neither a source clock nor a globally durable observation ID. Keep last contact monotone by receipt sequence even if normalization finishes out of order.

### Field state and merge policy

Every recognized slot has a fixed type and channel. Maintain the latest dated attempt, its observation watermark, the last valid dated sample with its own stamp, and at most one unsequenced attempt. Share immutable packet stamps among fields. Keep a bounded presence set for the latest received packet if needed for diagnostics. Absence in that packet and previously having a measurement are compatible.

| Input or state | Authoritative action |
|---|---|
| Never reported, null, empty or whitespace where supported | Missing. No synthetic value. An omitted field leaves its prior attempt, sample and freshness clock unchanged. Do not claim explicit null versus omission where the DTO collapses them. |
| Valid, including zero | Advance the field if newer. Replace its valid sample and stamp even when the value equals the previous one. |
| Semantically invalid at a newer time | Advance the attempt and watermark to invalid. Retain the previous good sample for history with its original age. Expose no usable current value. Other fields proceed normally. |
| Older than this field's watermark | Ignore for that field, including an older valid value after a newer invalid one. Do not refresh its age. Other fields in the same packet may still advance. |
| Same time, same normalized value and quality | Duplicate. Preserve the original receipt and deadline. A newly supplied different channel may still be accepted. Compare typed values without rounding or arbitrary tolerance. |
| Same time, different evidence | Mark the slot conflicted, retain previous evidence for diagnostics and withhold its usable value. Conflict persists until strictly newer evidence. Never arbitrarily choose a winner. Treat a potential hazard as unresolved. |
| No usable observation time | Keep valid siblings as explicitly untimed evidence, including the reason for a missing, malformed, unsupported or excessive future time. Never promote receipt to observation time. Never replace dated history or its watermark. A receipt-only value is displayable with unknown freshness, never a fresh substitute. |
| Stale | Retain the value and provenance for display. Withhold it from current-only reads. Age advances even if ingestion stops. |

A bound local date outside the station format can produce untimed evidence. An MVC binding failure produces no evidence. Apply the same distinction to successfully decoded cloud fields versus a failed device response. Treat a newer unsequenced report separately from dated readings, including invalid or potentially hazardous reports. Mark affected fields uncertain until newer trusted evidence arrives. Clear that uncertainty only on a strictly advancing dated attempt received after the untimed report. Repeating an untimed report cannot manufacture freshness.

For equal-time comparisons use source identity, field key, observation instant, classified state and normalized value or bounded invalid reason. Ignore arrival metadata, presentation precision and the receipt-relative skew classification when deciding whether the same observation was replayed. Do not upgrade a skewed sample to a newly received valid sample merely because the clock caught up. If an identical timestamp carries previously missing fields, accept those fields independently. Retain the original validity decision for every unchanged field.

Use **per-field watermarks**. A single packet cutoff would drop late but useful observations for other channels. For example, temperature at 12:02 followed by a packet at 12:01 containing temperature and humidity can advance humidity from 12:00 while keeping the 12:02 temperature. A repeated 12:01 humidity cannot refresh it. A corrected temperature at 12:02 is conflicted until 12:03 or later. Identical measurements at different times are legitimate updates.

For accepted clock skew, retain the original timestamp and use it for ordering. A ClockSkew observation may be displayed with its quality flag. It never qualifies as trusted safety evidence, even after the wall clock catches up. Only a new observation with trusted timing can restore eligibility. Never use a future timestamp as a freshness extension. A fast clock may temporarily hold back correctly timed packets. Surface skew and out-of-order reasons, retain contact separately and do not lower the watermark automatically. After a major device-clock reset, require an explicit source reset or restart with unknown freshness. No unbounded replay cache or promise of deduplication across restarts.

### Freshness and health at read time

For a valid dated sample compute, with saturating durations:

~~~text
initialAge = max(0, receivedUtc - observedUtc)
elapsed    = monotonic elapsed since that sample's receipt
age        = initialAge + elapsed
fresh      = age < configured maximum age
~~~

Use the sample's receipt even after a newer contact or missing field. Exactly at the limit the sample is stale. The approved inclusive +5 minute skew remains valid with ClockSkew quality, beyond that the date is invalid. A delayed packet may already be stale when it arrives. A wall-clock correction must not revive an accepted sample. If elapsed time is unreliable or the process detects a clock discontinuity, expose timing uncertainty rather than declaring fresh data. Do not persist monotonic stamps across restarts.

**Approved freshness defaults.** Local maximum age 180 seconds. Cloud maximum age three configured poll intervals plus 60 seconds for source granularity, 240 seconds at the existing default. Permit positive finite overrides per source and field family for different reporting cadences. These are operational display defaults, not measured guarantees or safety thresholds. Long-window accumulations and daily counts age by their latest actual report, not their reset window. An event timestamp is historical and never becomes a packet freshness timer.

Expose separate axes for latest evidence (missing, valid, invalid, conflict), time quality, freshness (unknown, fresh, stale), availability and device-reported health. For display, distinguish never seen, reporting, overdue and explicitly offline. Track last supplied and last valid times separately. A supplied invalid reading can prove that a field was reported, but cannot refresh its last valid sample. Per-source contact can remain recent while every reading is stale. A sensor can be reporting yet invalid, stale while other channels remain available, or explicitly offline. Battery and link health default to unknown. Do not infer hardware presence from a configured slot, or hardware failure solely from silence. Group channels in a sensor summary only where the profile establishes their relationship. A future consumer requiring several fields must check each field and its provenance.

## Interfaces and publication

Illustrative C# signatures only. Use normal .NET 10 types. Keep construction internal so only the field catalog can pair a key with its quantity, channel and window.

~~~csharp
public readonly record struct StationId(string Value);
public readonly record struct Celsius(double Value);
public readonly record struct MetresPerSecond(double Value);
public readonly record struct FieldKey<T> where T : struct
{
    internal int Slot { get; init; } // zero reserved for invalid keys
}

public readonly record struct PacketStamp(
    DateTimeOffset? ObservedUtc, TimeQuality Quality,
    DateTimeOffset ReceivedUtc, long ReceivedTicks, long ReceiptSequence);

public sealed record Sample<T>(T Value, PacketStamp Stamp) where T : struct;
public sealed record Attempt<T>(Validity State, Reason Reason,
    T? Value, PacketStamp Stamp) where T : struct;

public sealed record FieldView<T>(
    Attempt<T>? LatestDated, Sample<T>? LastValid, Attempt<T>? Untimed,
    Freshness Freshness, TimeSpan? Age, T? Current) where T : struct;

public sealed record CommittedChangeSet(
    StationId Station, Source Source, long Version, PacketStamp Stamp,
    ImmutableArray<FieldChange> Changes, bool ContactChanged);

internal sealed record IngestResult(
    IngestDisposition Disposition, CommittedChangeSet? Commit);

internal interface IWeatherIngestor
{
    IngestResult Ingest(WeatherObservation packet);
}

public interface IWeatherReader
{
    StationView? Read(StationId station);
}
~~~

- WeatherObservation is a frozen set of supplied typed attempts for one source, with identity quality, one stamp and optional event evidence. Use explicit immutable groups for scalar fields and bounded immutable arrays for channel families. A catalog can dispatch typed selectors over those groups. No string-to-object dictionary, public mutable array, unitless generic numeric getter or reflection-based dynamic sensor registration. A read such as `view.Local.Get(Fields.OutdoorTemperature)` returns `FieldView<Celsius>`. Validate default keys, channel bounds and incompatible types.
- StationView holds one StationSnapshot reference, version, identity status, local and cloud views and a common evaluation instant. Absent streams stay absent. A snapshot includes the source contacts, per-field state, last event and compact reason codes. Current is available only for a valid, timely, unambiguous reading with no superseding uncertainty. Expose skew and identity quality separately. A new read recomputes age even if the version is unchanged. Model unavailable age with null, never zero. Keep the per-stream last-packet presence set distinct from a field’s last attempt. Never retain an old view as a live freshness check.
- IngestDisposition reports bounded outcomes and counts (advanced, duplicate, older, conflicted, untimed, unassigned or capacity exceeded). Mixed outcomes are normal. No raw data in diagnostics.
- Prepare an immutable CommittedChangeSet with the candidate snapshot. Both carry the same station and version. Each FieldChange identifies a changed key and its immutable typed result, including quality and provenance. Include event and validity transitions, exclude unchanged or merely held readings. A contact-only publication has an empty Changes array and ContactChanged set. It is not another measurement.
- Publish snapshot and change set together in one immutable station entry. Return that exact change set through IngestResult only after successful publication. A no-op or rejection produces no commit. An exception before publication leaves the prior entry intact. Retain only the latest pair per station. A consumer may hold its own immutable reference. No event queue, replay log, subscription, background delivery or delivery guarantee is part of Phase 3.
- One store instance per application, registered for both interfaces. A bounded dictionary and one private lock suffice. Capture the reader's reference and evaluation clock consistently under that lock, then release it before traversing fields. Readers never enumerate a mutable dictionary. There is no cross-station transaction.
- Normalize first. Inside the lock read the latest snapshot, merge changes into a private builder, freeze changed groups, validate invariants and replace **one** station entry reference. Never mutate an already published object. Only add an initial station after the first snapshot is complete. If preparation fails, version, contact, event and every field remain unchanged. Concurrent local and cloud writers cannot overwrite one another's changes. Readers holding the old reference see the entire old version.
- Reuse unchanged groups and the untouched source reference. Use immutable records or privately owned frozen arrays. Do not return pooled memory to a pool while snapshots can reference it. No polling timer for staleness, per-station thread, unbounded lock dictionary, asynchronous core queue or durable history.

### Resource budget for a Raspberry Pi 4

**Approved limits.** Use 16 station slots by default including provisional identities, two streams per station, 155 fixed contract positions per stream and a small fixed envelope. That is 4,960 logical positions at the default limit, not a byte estimate. Any extra source-specific variants are fixed at design time. Pre-reserve configured stations. Allow explicit sizing up to 64 stations initially, identifiers up to 64 characters and bounded configuration lists. Reject invalid configuration deterministically. Verify these limits under a short controlled workload in Phase 3.

If full, retain admitted stations, decline new automatic identities without eviction and record a bounded capacity reason. No unsolicited sender can evict a configured station. Preserve empty 200 for otherwise accepted local packets and make capacity drops visible in sanitized diagnostics. A station limit alone does not bound Prometheus cardinality. Independently limit retained public MAC/station-type/source tuples, 64 by default with configured overrides and a hard maximum of 256. Reserve admitted tuples before creating gauge children, skip an over-budget tuple rather than relabeling it, and preserve already admitted series. Do not expose raw application identifiers as diagnostic labels.

These bounds cover retained state and weather series. They do not bound upstream HTTP allocations, other metric families, references held by consumers or the cloud client's buffered response. Review host input and cloud payload limits separately before claiming a whole-process bound. Keep core critical sections proportional to the fixed field inventory. Use a short workload to check bounded growth and concurrency in Phase 3. Reserve native Pi endurance and formal performance qualification for Phase 9.

## Integration contracts

| Consumer | What it should read and preserve |
|---|---|
| Prometheus | Continue the existing prepared write plan and shared apply lock. Feed accepted packet values in their original units and existing public labels, preserving exact numeric behavior without canonical round trips. Store no credential-bearing DTO. Suppress handler registration and weather work when disabled. Keep current metric names, HELP, types, units, label order and opt-in settings. |
| REST, Phase 5 | One StationView per response. Include version, evaluation time, selected source, field units, observation and receipt times, quality and age. Make historical versus usable values explicit. Snapshot version alone cannot cache time-dependent freshness. No credential fields. |
| REST, Phase 9 before public release | Project the [lightweight snapshot](REST_API.md#phase-9-lightweight-snapshot) from one immutable station view for the selected source. Keep detailed diagnostics under `/health`. Select latest available measurements independently of age in the REST projection only. Preserve validated evidence, observation ordering and all freshness and safety checks in Core and both Alpaca devices. |
| Alpaca ObservingConditions, Phase 6 | Bind an explicit station, source and channel. Convert from canonical quantities at the adapter using the approved ASCOM definitions. Only offer readings whose semantics are established. Return the required unavailable or unsupported response for missing capability. Keep averaging, sensor update semantics and conformance work in Phase 6. |
| SafetyMonitor, Phase 7 | Evaluate one coherent view with an explicit required-field policy, stricter recency and clock trust. Startup, ambiguous identity, ClockSkew, stale, missing, conflicted, unverified or invalid required evidence cannot establish safe conditions. A historical good value or cloud poll cannot mask a local problem. No automatic fallback. |
| InfluxDB, Phase 8 | Consume a committed change set with provenance and original observation times. Do not write held fields again as new observations. Define treatment of untimed reports explicitly. Add bounded asynchronous delivery and failure isolation only with this integration. |

**Prometheus compatibility decision.** For example, a valid 12:01 packet arriving after a 12:02 packet can change a legacy gauge while the authoritative field remains at 12:02. A repeated identical packet can be processed by the adapter without renewing authoritative freshness. Do not silently change existing dashboard semantics. Preserve the current application boundary for legacy writes, isolate failures and document possible divergence. Gauge scrapes still lack station-level atomicity. A future consistent exporter would need a deliberate migration. The state transition and export are not one transaction. If identity resolution is unassigned or the station budget is full, skip authoritative mutation but retain the legacy path within its label budget. A core exception instead follows decision F. Never use a public fallback label as an authoritative station key.

**Safety and transient events.** A latest snapshot cannot guarantee that a consumer notices a short-lived hazard between reads. Before enabling safety or loss-sensitive history, define how each relevant committed transition reaches evaluation, how sequence gaps force an unknown or unsafe state and how required holds survive restart. A consumer must also reevaluate elapsed time without new packets. Do not build a speculative queue or rely on Prometheus to carry these transitions in Phase 3. Weather reporting alone cannot guarantee observatory safety.

## Implementation order

1. **Inventory and characterization.** Freeze the baseline, add a parity check for all contract properties and mapped keys, and document supported source spellings. Characterize UV coercion, rain aliases, optional sensor units and unknown evidence. No route or public signature changes.
2. **Pure normalization.** Add quantity types, field catalog, packet stamp and source adapters. Reuse existing validators and source parsers. Establish deterministic conversions, timestamp quality and independent event evidence with injected time.
3. **State and reads.** Implement identity resolution, limits, pure per-field merge, conflict and contact semantics, atomic publication of the immutable snapshot and change set, and read-time freshness. Exercise failures and concurrency before connecting integrations.
4. **Connect both producers.** Route local and cloud ingestion through the store once. Keep direct IMetricsHandler interfaces available for compatibility. Isolate the enabled legacy adapter and verify the disabled path. Confirm source independence with a synthetic cloud device, without enabling live cloud access.
5. **Verify Phase 3 against available evidence.** Preserve the 16 original fixtures. Add separately sanitized samples of the larger capture's event-field disappearance and detector-report return if approved. Record observed optional sensor coverage, synthetic cases and short workload results. No live cloud access or physical sensor transitions are required. Do not claim detector health, distance scale or unsupported hardware verification from replay alone.

### Worked WS-5000 acceptance example

At a simulated 12:00 local-source observation in UTC, ingest humidity 42%, rain 0 and a historical strike. At 12:01 receive only temperature and humidity 101%. Temperature advances. Humidity shows invalid with last good 42% at 12:00. Rain is absent from the latest packet, retains a valid zero from 12:00 and becomes stale at 12:03 under the approved default. Replaying 12:00 at 12:04 changes only contact. A cloud observation of humidity 55% updates cloud alone. A local recovery at 12:05 with humidity 49% restores a current local reading. The strike time never changes and detector health remains unknown. Assume zero delivery delay for this example.

### Acceptance criteria

| Area | Required demonstration |
|---|---|
| Inventory | Every nullable contract property has one documented disposition. Verify 155 slots, 91 mapped fields plus date, 64 unmapped, all channel bounds and aliases. Unknown keys cannot create fields. Pin gaps for unsupported wire names. |
| Quantities | Prove 32 °F → 0 °C, 10 mph → 4.4704 m/s, 1 in → 25.4 mm, 1 conventional inHg → 33.86389 hPa. Preserve 360°, valid zero, decimal precision and fractional UV in core. Check invalid, overflow, discrete and unresolved inputs. No rate from local hourly rain. |
| Time | Fake UTC and monotonic time across culture, zone, receipt delay, clock changes, exact freshness expiry, +5 minutes and the next representable instant. Equal cloud minutes and repeated old reports never extend freshness. Untimed values remain explicit. ClockSkew remains ineligible for trusted safety use through replay and clock catch-up. |
| Merge | Exercise equal values at different times, identical replays, partial same-time supplements, same-time conflicts, delayed per-channel updates, invalid-after-valid and older-after-invalid. Verify metadata-only contact, independent source watermarks and no cloud masking. |
| Lightning and sensors | Repeated historical strike, count zero, missing distance on a new event, unpaired distance, late event, fault, disappearance, recovery, counter decrease and unknown polarity. No repeated strike inferred. Rain can become stale while temperature stays current. Separate synthetic from physical evidence. |
| Atomicity | With deterministic barriers, race two sources and readers. Each read sees an entire committed version. An injected failure after several prepared fields leaves the prior reference and version intact. Old snapshots stay immutable. No lock during I/O, observer callbacks or output failure. |
| Change sets | Verify exact station, source, version, changed typed values and validity transitions, including a contact-only revision. No commit for an unchanged or rejected packet. Under concurrency each returned commit matches its publication and stays immutable after later writes. Injected preparation failure publishes neither part. |
| Identity | Exercise explicit single-sender MAC-less binding, provisional identity, unassigned traffic and conflicting mappings. Binding alone never authenticates a sender. |
| Compatibility | Clean isolated restore, build and complete unfiltered NUnit suite including the 147-case baseline. Recheck 16 hardware targets, 32 approved synthetic statuses, duplicate rejection and recovery, default-disabled behavior, label sanitation, unit probes and relevant credential controls. No historical fixture edits. Verify core reads with metrics disabled and after an injected metric failure. |
| Bounds and restart | Exceed station and label budgets with synthetic identities. Assert fixed counts, no silent eviction and continued updates for admitted stations. Restart starts unknown. Confirm identity remapping does not transfer old readings. |
| Short controlled workload | Automate concurrent reads and writes with partial packets, bursts and identity churn through saturation, metrics off and on. Check station, stream, change-set and label bounds, version consistency, admitted updates and deterministic capacity handling. Record duration, counts, errors and memory observations. No 24-hour run or hardware performance threshold is required. |

### Phase 9 deployment qualification

The maintainer deferred physical Raspberry Pi 4/5 qualification until after public preview. A future 24-hour native Raspberry Pi 4 endurance test, if separately scheduled, should use normal cadence with partial packets, then a bounded burst and identity churn. Record warm-up, baseline and final heap/RSS, CPU, p95/p99 latency and errors with metrics off and on. Require stable retained counts, no sustained growth after saturation, no missed accepted updates and no dependence on internet. Set formal performance thresholds from the same-device Phase 2 baseline. This physical hardware/performance work is not a public preview application release gate; native hosted ARM64 execution establishes application compatibility only in its tested environment.

Phase 3 introduces no database, new external package, additional listener, cloud test dependency or new optional integration. Defer host transport overrides and live cloud compatibility to Phase 9. Keep the approved ingestion, credential and reliability records intact.
