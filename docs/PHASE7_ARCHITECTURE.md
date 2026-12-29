# Phase 7 — ALS SafetyMonitor architecture

**Phase 7A implementation authorized. Operational approval remains separate.** Baseline is accepted Phase 6 on `develop` at `90d4713`. The [decision register](#decisions-for-maintainer-approval) is the approval checklist. The following amendments take precedence throughout.

## Phase 7A implementation and acceptance evidence

See the [software acceptance matrix](PHASE7A_COMPLETION.md), [client findings](PHASE7A_ALPACA_VERIFICATION.md) and [illustrative roll-off roof configuration](SAFETY_MONITOR.md). The design below describes the target and the separate qualification gates. The implemented Phase 7A behavior is as follows.

- ALS provides direct software devices. A connection is shared within one device. No client identifier grants permission. A reconnect never restarts the evaluator or clears a hold. The tested NINA adapter can retain true on communication loss. Its cached result is insufficient for authorization.
- A single writer processes one paired publication at a time. The authoritative head is read from the store independently of the feed. Pending versions veto immediately. Missing final delivery and unrecoverable worker faults latch unsafe. Expired evidence and discontinuities conservatively restart the full guard. The stateful transition has no external side effects and reads only supplied time and data.
- The same worker performs serialized storage operations outside ingestion and HTTP locks. It revokes permission before write or periodic verification. Readers continue to veto during blocked I/O. Delayed completions cannot override a newer fault, version or shutdown. An unresponsive device may require operator repair and restart. The two-slot reservation retains the policy fingerprint, full guard, installation, generation, held causes and change UTC. Repeated extensions share that worst-case restart obligation. Offline changes require a separately recorded prior guard.
- The fault matrix uses deterministic simulated interruptions and real temporary files. Filesystem durability, power cuts and independent protection are Phase 9 qualification work. Section 6 remains gated on physical evidence.

## Phase 7A amendments

- Use the [WMO water Magnus approximation](https://www.weather.gov/media/epz/mesonet/CWOP-WMO8.pdf#page=119). For outdoor Celsius T and 0 < RH ≤ 100, g = ln(RH/100) + 17.62T/(243.12+T), Td = 243.12g/(17.62−g). Require both T and Td within −45 to 60 °C. At saturation Td equals T. Require fresh trusted inputs from the same stream and observation instant. Use the older effective age. Preserve supplied readings separately. REST publishes calculated value, time and method, ObservingConditions describes its source and SafetyMonitor evaluates only the calculated spread. Standard IsSafe remains Boolean.
- Use native WindGustMph normalized to m/s. Count distinct qualifying observation instants in (t − WindowSeconds, t], including equality at Trip. Require at least two exceedances. Intervening lows do not erase the window. A lone ordinary exceedance cannot revoke existing clearance. ImmediateTrip is optional and strictly higher. Apply normal hold and recovery after either trigger.
- Require explicit operator settings for operational thresholds (including rain sensitivity), hysteresis, durations, counts, freshness, holds, and recovery. Physical domains, positive evidence, strict expiry, continuity, durable state and fail-unsafe integrity checks cannot be switched off. Include the gust window in the conservative restart obligation to cover lost history.
- Phase 7A excludes lightning. Advertise its absence, reject enablement and retain section 6 exclusively for Phase 7B. Retry UDP socket failures with bounded backoff and serialize shared connection operations per device.

| Review question | Proposed answer |
|---|---|
| What can grant permission? | Only a [complete, current rule decision](#3-evidence-and-deterministic-decisions) for the configured source. |
| What if a gust comes and goes between polls? | [Account for each station version](#4-transient-protection-and-concurrency) or assume a missed hazard. |
| What if power fails before the gust is saved? | [Reserve the full restart hold](#5-persistent-safety-holds) before granting permission. |
| Can the current capture qualify lightning? | No. Follow the [field procedure](#maintainer-field-procedure) and submit paired evidence. |
| What do clients see? | [Alpaca and REST](#7-interfaces-and-failure-semantics) share a guarded decision. Clients must independently handle loss of contact. |

## 1. Safety claim and scope

A positive answer means ALS has current, trusted evidence satisfying **every enabled check for one configured station and one source**, and has accounted for intervening changes, outstanding holds and recovery. It says nothing about excluded hazards. Missing proof denies permission. No user interface, client, manual command or integration can force true.

The first release would have one optional evaluator and one Alpaca SafetyMonitor. It starts unsafe before accepting observations. Evaluation continues without clients, REST, ObservingConditions, Prometheus or internet access for a local binding. No weather history database, broker, actuator control, alarm dependency, external service or new package is proposed.

ALS cannot observe a hazard the station never samples or sends. It cannot deliver false through a dead host, a broken network or a blocked client. A station upload is unauthenticated. Use an isolated trusted network, restrict the write path to the intended sender, protect configuration and local storage, and require independent site interlocks and supervision. A successful protocol check does not qualify an observatory.

### Accepted constraints and evidence

- [AGENTS.md](../AGENTS.md), [roadmap](../ROADMAP.md) and [changelog](../CHANGELOG.md) set the safety duties, compatibility scope, hardware gate and deployment deferrals.
- [Phase 3 architecture](PHASE3_ARCHITECTURE.md) and [completion](PHASE3_COMPLETION.md) define canonical values, field watermarks, time trust, immutable station views and matching commits. Only the latest pair survives. [WeatherStore](../src/Core/Weather/WeatherStore.cs) assigns a station-wide version under one writer lock. [WeatherPipeline](../src/Core/Weather/WeatherPipeline.cs) runs optional packet handlers afterward. Neither polling nor an after-return callback guarantees ordered coverage.
- [Phase 4](PHASE4_COMPLETION.md) fixes independent switches, startup precedence and ingestion priority. [Phase 5](PHASE5_COMPLETION.md) and [REST v1](REST_API.md) separate current readings, history, health and status. [Phase 6](PHASE6_COMPLETION.md) and [Alpaca](ALPACA.md) establish device registration, protocol behavior and IPv4 discovery. Their test results cover those phases only.
- In the [WS-5000 capture](WS5000_CAPTURE.md), the median receipt interval was about 58.4 seconds, one gap reached 99.1 seconds and rain fields disappeared for almost an hour. There is no packet sequence proving how many uploads were lost. The captured field list does not establish a supplied outdoor dew point. Phase 7A derives dew point from contemporaneous validated outdoor temperature and humidity. Use these observations to check feasibility. Establish safety deadlines independently.

## 2. Configuration and admission

Use `Integrations:Alpaca:SafetyMonitor:Enabled`, default **false**, to activate the evaluator and device together. No parent switch. When disabled, allocate no safety feed, scheduler or state file and leave prior holds untouched. Keep `Integrations:Alpaca:DiscoveryPort` shared. Use a separate typed `Safety` section for policy. Resolve command line over `AmbientWeather_` environment over `configuration.local.json`, freeze the effective policy at startup and require restart for changes. Validate after provider merging. Prefer named rules over array merging that could leave unintended entries.

| Proposed setting | Required meaning |
|---|---|
| `Integrations:Alpaca:SafetyMonitor` | Phase 6 public name constraints, unsigned device number (default 0), stable nonempty unique GUID and opt-in switch. No credentials or internal identifiers in public names. |
| `Safety.StationId`, `Safety.Source` | Exact administrative `Weather:Stations` ID and explicitly named `Local` or `Cloud`. Never copy ObservingConditions settings. |
| `Safety.RequiredSensors` | Map of approved canonical field keys to positive `MaxAgeSeconds` and any required verified reporting/health profile. Independent presence-only requirements are allowed. |
| `Safety.Rules` | Explicit enablement for wind, gust, rain, humidity, dew spread and lightning. Each enabled rule names supported channels, parameters in the units below, `MinUnsafeSeconds` and `RecoverySeconds`. Require explicit disposition of excluded hazards. |
| `Safety.Timing` | Positive source silence bound, maximum evaluation gap, clock divergence tolerance, startup/global recovery interval, required distinct clear observations and maximum permitted delivery delay. |
| `Safety.State` | Dedicated persistent local directory, stable installation ID and approved policy revision. Separate file identity from the public device number. |

**Admission rules**

1. Require an exact local MAC binding or an explicitly dedicated, restricted `SingleSenderLocal` receiver for a MAC-less console. For cloud require a matching `CloudMac` and configured collector. Reject provisional, automatic, overlapping, ambiguous and wrong-source bindings. Administrative identity proves no sender authenticity. Another source or station can neither rescue nor trip this policy. Never merge streams, even for a linked station.
2. Recommend local operation. Allow cloud as an explicit separate policy only after its cadence, outage detection and site response budget are accepted. Cloud transport/decoding faults for the selected feed invalidate it. Poll success alone never clears it. Defer production cloud qualification to Phase 9. No mode auto-enables polling.
3. Require at least one enabled hazard rule. Compute the mandatory input set as the union of all rule dependencies and explicit required sensors. Require a safety age limit for every input. Reject omissions, duplicate or unsupported keys, disabling a dependency, ambiguous channel pairing, unapproved evidence profiles and rules depending on unresolved units. An unsupported required sensor cannot be silently skipped. Lack of packets at startup is a runtime unsafe condition.
4. Validate finite numeric values, units, domain, strict hysteresis ordering, positive bounded integer durations/counts, overflow-safe sums and timer resolution. Validate ages against actual acquisition cadence, precision, worst credible delay and the site budget. Never increase an operator's limit to make a station pass. Reject an incoherent policy. No generic weather thresholds or automatic all-clear defaults.
5. Preserve existing host validation of malformed global configuration, unknown integration keys and invalid switch syntax. Isolate safety-specific semantic errors. If the device can be uniquely addressed, register it in a faulted state that returns false and exposes `configuration_invalid`. If identity or route conflicts prevent registration, leave that device absent and report the failure. Never steal an ingestion route or displace a valid ObservingConditions device. Emit bounded diagnostics naming known settings only. No exception text, secret values or private station lookup keys.

## 3. Evidence and deterministic decisions

Implement a pure state transition in Core, independent of HTTP, disk, client connections and logs. Inputs are the frozen policy, prior bounded rule state, a matched station snapshot and commit or time/fault signal, and one injected UTC/monotonic sample. Outputs are next rule state, a decision, reasons, the earliest deadline and any required durable update. The host controls publication. No read of the current clock inside a rule.

A veto always wins over a simultaneous release. At one instant, apply clock and continuity faults and expired evidence first, then ingest the new evidence, extend hazard holds, consider clearance and finally check publication eligibility. Never round a boundary for comparison. If one rule throws, latch a global fault, continue evaluating unaffected rules when feasible and assume missed hazards for anything that could not be evaluated.

### Evidence gate

For each mandatory input require the chosen source, field and channel, `Current` present, latest applicable attempt valid, no unresolved reason or superseding untimed evidence, `TrustedTiming`, `Freshness.Fresh`, `Availability.Reporting` and no known communication loss. Require positive evidence for any profile-specific health gate. Ordinary reporting does not certify sensor hardware. Unknown battery polarity supplies no health evidence. Distinguish a missing field in a partial packet from a sensor that has never supplied usable data. A permitted omission ages the prior sample without renewing it. An explicit loss signal or violation of a verified required reporting pattern trips immediately.

Use the [store's age calculation](../src/Core/Weather/StationView.cs) with checked or saturating arithmetic. Age is nonnegative receipt delay from observed UTC plus monotonic elapsed since that sample's receipt. Require known age **strictly below** the smaller of the field safety limit and the effective store limit, and contact age strictly below its own bound. The store's 180-second local and three-poll-intervals-plus-60 cloud defaults govern display. They do not establish acceptable safety ages. Never substitute receipt, `LastValid`, a newer unrelated field or a poll. At exact expiry the input is unsafe.

Malformed, invalid, conflicted, offline, future, unknown-age and `ClockSkew` evidence cannot clear a rule. Preserve Phase 3 ordering and sticky conflicts. Clock catch-up never upgrades a sample. A newer trusted observation must advance its own field. Require a new observation after the current startup or fault barrier for every dependency, with both observation and receipt after that barrier. Replays, duplicates and contact-only updates do not count. After a device clock reset keep the watermark until supervised reinitialization. A delayed event can independently advance strike history.

### Rule definitions

Evaluate all enabled rules on every relevant transition, including while another rule blocks operation. Collect all reasons. Compare unrounded canonical quantities, reject nonfinite inputs and keep zero distinct from absence. For an upper limit, trip at `x >= trip` and clear at `x <= clear` with `clear < trip`. For a lower limit reverse the inequalities with `clear > trip`. Inside the band, an already clear rule stays clear. Startup, blocked and recovering rules cannot gain clearance there. A return to the band during recovery breaks continuous clearance.

| Rule | Proposed inputs and trigger | Clearance evidence |
|---|---|---|
| Wind | `WindSpeedMph` in m/s, upper limit. No substitution of interval means. | New speeds at or below the lower limit. |
| Gust | Existing normalized `WindGustMph` in m/s. Require a configurable count of distinct exceedances in a rolling observation window. An optional independent immediate-trip threshold handles exceptionally severe gusts. | New qualifying gust reports. Account for the source window during site approval. |
| Rain | Local `LocalHourlyRainIn` is an amount in mm. Use the configured wet threshold. Also compare consecutive valid `DailyRainIn` samples in mm. Use the configured increment threshold. Cloud `CloudHourlyRainIn` is a documented rate in mm/h and the configured rate threshold blocks. | Local requires fresh amounts at or below the clear limit and unchanged dated daily samples. Cloud requires fresh rates at or below the clear limit. Both require the full dry hold and recovery. |
| Humidity | Outdoor `Humidity` in % RH, upper limit within 0–100. | Lower clear threshold. No indoor fallback. |
| Dew spread | Outdoor `TempF` and `Humidity` from one trusted observation instant derive dew point using Magnus; compare their temperature with the derived value. Preserve supplied `DewPoint` separately. Missing, stale or mismatched inputs block. | Fresh matched pairs at or above the higher clear limit. Derived dew point provenance is explicit. |
| Lightning | Conditional on the physical gate in section 6. Separate event age, verified range, count continuity and detector reporting checks. | Every associated hold elapsed, no unresolved events, continuously qualified reporting and fresh clear evidence. |

Local rain needs a trusted daily baseline and at least one strictly later sample before claiming no increase. Rebaseline after restart, gap or reset. A decrease or ambiguous rollover immediately blocks, retains the previous hold and requires a new stable pair. A positive first daily total has unknown onset, so impose a full rain hold before accepting stable totals. Never differentiate an amount into a rate, sum counters, assume midnight, infer dry from missing data or accept a lone zero. Require both local inputs to advance during recovery. An accumulating gauge can miss drizzle or report late. A site needing first-drop protection must have independent rain detection. Verify gauge resolution, field cadence and reset behavior before commissioning.

### Holds and recovery

- Each rule tracks `blocked`, `holding`, `recovering` or `clear`, bounded active causes, last distinct evidence, monotonic hold deadline, clearance start and per-input advancement counters. A separate global gate covers configuration, delivery, clock, persistence, startup and internal failures. Safe requires every rule clear, every mandatory sensor eligible, global clearance and the publication checks in section 4.
- Trip when the rule trigger is satisfied, including the repeated-gust criterion. Extend the deadline to the maximum of the existing deadline and detection time plus the configured minimum for each distinct hazardous observation. Use detection time even on delayed receipt. A continuing hazard always blocks. Timer polls of the same evidence cannot manufacture a new hazard. For invalid or lost evidence assume a possible hazard and impose the affected rule's full hold on entry. If attribution is uncertain use the longest applicable hold.
- Never cancel a hold on return to normal, new day, disconnect or a second hazard. On a hold boundary `now >= deadline` removes only the time restraint. Require a fresh, strictly advancing clear set **after** the hold, then an uninterrupted clear interval of at least `RecoverySeconds` with at least two distinct qualifying observations per dependency, including a final advancement at or beyond the interval. Require all participating inputs to advance for each counted set. Do not accumulate recovery from duplicated values at one timestamp or from timers alone. Equal values with advancing trusted times are eligible.
- A violation, uncertainty, stale interval or gap immediately revokes affected clearance and resets its recovery. Preserve other independent holds. Global faults invalidate all recovery. Require the global recovery interval and fresh sets after all blocking faults are resolved. Global and rule recovery can run concurrently once eligible. Recovery must never depend on the order of rule iteration.
- Example with synthetic times only — a qualifying gust trip at second 10 starts a 60-second hold. A normal packet at 11 cannot clear it. A second gust at 50 extends it to 110. A first complete clear set at 111 and another at 141 can satisfy a 30-second recovery if coverage remained continuous and every other gate passes. Expiry at 140 followed by a new reading at 141 breaks that interval.

## 4. Transient protection and concurrency

**Invariant.** At the instant ALS authorizes a positive response, the evaluator must have accounted for every committed version of the bound station through the current version, every elapsed deadline and every reported fault. No independent flag or cached HTTP result can authorize true.

### Ordered publication

1. Before either ingestion adapter starts, attach one internal bounded reader for the bound station under the store gate. Begin at station version zero. Late attachment, loss of the subscription or a nonzero starting version without complete coverage is a gap. No safety allocation or queue when disabled.
2. Extend the existing atomic publication step with a preallocated circular buffer of **64 references** initially. Under the same store gate record the exact immutable `Entry` (snapshot and `CommittedChangeSet`), a publication clock sample and clock epoch. Make head version and handoff visible together. Keep every version of this station, including the other source and empty contact-only commits. Advance coverage across those records without crediting their readings. Other stations have unrelated version counters. Receipt sequence is not the delivery sequence.
3. Inside the gate only perform bounded index/reference operations and set an independent sticky fault generation on handoff failure. No safety code callbacks, allocations for delivery, waits, I/O or logging. An overrun or handoff exception must mark loss before exposing the new head, never roll back weather or block ingestion for capacity. Signal one coalesced wake after release. Periodic head comparisons cover lost wakeups. Preserve the existing core exception and HTTP semantics.
4. One serialized evaluator copies references in version order under the gate and processes them outside it. Hold at most one additional fixed batch, for example eight entries. No parallel rule workers. Validate station, consecutive version, commit/snapshot match, source and monotone publication order. Evaluate each transition against **its paired immutable state**, including `Changes`, validity transitions and `EventChange`. Never reread the latest station to reconstruct an older transition. Check the prior state's expiry through the next publication instant *before* applying its replacement. A stale interval cannot disappear merely because the timer has not run.
5. Apply a hazardous change even if stale by processing time. Invalid evidence can only inhibit. A qualifying gust trip in version 41 followed by a low gust in 42 still starts the hold. Never coalesce hazard observations. Recompute current age after draining and before publication. A backlog may impose holds but cannot earn retroactive recovery. Publish a decision with processed version, fault generation, decision sequence, evaluation instant, earliest expiry, worker progress deadline and persistence generation.
6. A single cancellable worker schedules the earlier of the next deadline and a one-second heartbeat, waking promptly on commits or faults. Recheck time between bounded batches so floods cannot starve expiry. Start with a proposed five-second maximum progress gap and delivery delay for bench testing. Detect at equality, including a stalled worker with a nonempty queue. Treat a missed heartbeat budget, mismatch, overflow, exception, cancellation during service, or failed delivery as unsafe. Shutdown revokes permission before teardown.

### Read barrier and fault handling

Use a short, bounded final check shared by `IsSafe`, `DeviceState` and REST. Under the publication gate sample current head, fault generation, clock and immutable decision pointer consistently. Validate clock continuity, storage acknowledgement, worker progress and earliest expiry. Serialize from that one capture outside locks. The final test is a conjunction. Any failed term denies authorization.

~~~text
authorize = policyValid AND clockTrusted AND workerHealthy AND storageHealthy
            AND processedVersion == stationHead AND acknowledgedFaultGeneration == currentFaultGeneration
            AND durableGeneration == requiredGeneration AND now < earliestExpiry
            AND globalClear AND allRequiredInputsEligible AND everyEnabledRuleClear
~~~

The earliest expiry includes source silence, every mandatory field's age and reporting deadlines, worker and storage deadlines. Publish an updated result only if the captured generations still match. A racing later commit belongs to the next read. Never promise that a previously transmitted result can be revoked.

- If behind, optionally wake and wait outside all locks for at most one short bounded catch-up (proposed 50 ms), then retry the full check once. Pending work, timeout, contention, stopped worker or an expired decision gives false. No synchronous disk access or queue draining on HTTP threads. A short pending response can cause a conservative client stop. Record it as a delivery veto. Exceeding the delivery budget escalates to a gap and full recovery. It must never briefly grant permission. A fault or elapsed deadline seen first by a reader is latched for the evaluator. A reader can veto but never advance recovery.
- Store and safety synchronization must have no nested lock cycle. Use the existing gate for feed indices, fault generation, head and last decision exchange only. A reader unable to acquire it within budget vetoes via an independent atomic fault indicator. The worker alone mutates rule state. Late worker or disk completions cannot clear newer faults. Use generation comparisons before accepting results. No client cancellation can remove an already published event.
- For a gap, invalidate clearance immediately and record the missing version range if known. Reattach at a captured current head under the gate, preserving all existing holds. Treat omitted evidence as the worst enabled hazard, apply the full restart guard from resynchronization, clear counter baselines and require post-barrier samples and recovery. The captured head can trip but cannot clear. Repeated loss restarts the guard. A persistent internal fault stays inhibited pending repair. Never silently skip to the latest version.
- A failed core preparation/publication has no commit. Signal a separate bounded fault for a failed selected ingestion attempt, including parse/validation rejection of an identifiable selected upload, known loss of a selected cloud response or an unexpected evaluator input failure. For an unattributable failure on the dedicated feed assume possible loss. Preserve the receiver's existing response. A known unrelated station or ordinary duplicate creates no false sequence gap.
- Phase 3 discards older field attempts, sometimes producing only contact or no commit. An older hazardous report cannot become a current reading. Propose an additional conservative loss indication from the merge for a discarded, nonduplicate attempt at a required field on the selected stream. Record only a bounded uncertainty flag, including for a no-op. Apply the same gap guard. Keep verified duplicates exempt. No raw DTO side channel. Upstream drops before receipt remain undetectable except by cadence or source indications.

### Clock discipline

Use injectable monotonic ticks for intervals and UTC for observation checks, diagnostics and event association. Record a process epoch, compare elapsed UTC with monotonic progress at commit, evaluation and read, and check cumulative divergence from a trusted anchor. Reject regression, invalid frequency, overflow, wall jumps outside the approved tolerance, resume after excessive suspension and unresolved startup time trust. A new clock epoch invalidates pending clear evidence. A forward jump cannot release a hold, a backward jump cannot rejuvenate data. Inhibit until the clock is trustworthy, then reapply the full guard and require new samples. An offline Pi needs an explicitly qualified local time source or supervised synchronization. Agreement of two wrong clocks cannot establish UTC accuracy.

## 5. Persistent safety holds

**Design choice.** Precommit a conservative restart obligation before any true result. This covers the crash between a weather publication and evaluation, and between detection and disk flush. A design that only saves a hazard after detection loses both races.

Let `H` be the maximum of the configured gust observation window, all configured rule minimum holds, lightning exclusion windows, minimum dry periods and any other finite lockout. Every such duration is bounded and included in the policy. Persist `H` and the policy identity before arming. On **every** start, even a clean restart, assume any enabled hazard may just have occurred. Wait at least the full persisted `H` from trusted startup, preserve any stronger obligation, then require normal clear observations and recovery. Give no credit for downtime. Maintain the reservation even during clear weather and graceful shutdown. A stale but otherwise valid record from the same policy can only require the full guard again. Indefinite faults require actual resolution. Never restore a previous safe bit, monotonic timestamp or partial recovery streak. This trades longer restarts for protection without synchronous storage on uploads.

### Record and atomicity

- Use one small preallocated local file, exclusive single-process ownership, two fixed-size independently checksummed slots (proposed 4 KiB each). No symlink redirection, network share, temporary filesystem or disposable container layer. Use a restricted service identity and persistent volume. Enforce a strictly bounded decoder and validate field ranges before using any stored duration. Keep a storage identity separate from the policy name. Loss of ownership or mount identity inhibits operation.
- Each slot carries format and length, generation, installation and policy fingerprints, stored `H`, outstanding rule mask, minimum hold durations, last hazard UTC when known, reason categories and any unresolved durable lockout. Include last verified strike identity and distance uncertainty only after hardware approval. Keep private bindings, credentials, raw packets and weather samples out. A local policy fingerprint covers the normalized binding, source, profile, channels, rules, units, timings and revision. Never include passkeys or cloud credentials. A checksum can detect accidental damage. A malicious replacement is outside this integrity model.
- Provision both slots in an explicit supervised offline operation. Flush file contents and ensure the directory entry is durable on the target platform. For normal updates write the inactive slot in full with the next generation, flush to durable storage, read back and validate before acknowledging. Never mutate the active slot in place. Require two valid compatible adjacent generations. A partial slot, inconsistent pair, unknown format, failed flush, length error or ambiguous generation means unsafe. No permissive fallback to the older slot. A crash leaving both previous records intact is covered by their restart obligation.
- Serialize writes via one bounded worker with one in-flight and one pending consolidated state. Persist onset, material extensions and clearance. Pending transitions retain the union of hazards and longest obligations until acknowledged. Coalesce repeated evidence under the precommitted guard to limit flash wear. Never let a clear overtake a hazard. Recheck generation, file integrity and ownership before a positive transition, and periodically while safe. Put the next successful storage check deadline in the read barrier. Require a bounded storage health interval and operation timeout. No accumulating retries or abandoned concurrent writers.
- Suppress permission immediately on a required write, failure or timeout. Restore eligibility only after the correct durable generation is confirmed, integrity and time trust are restored, full applicable holds and recovery complete. A hung or stale completion cannot authorize true. If an error cannot itself be written, the previous durable restart obligation still covers the exposure. Keep ingestion, ObservingConditions and diagnostics available.
- No routine file replacement is needed. Validate actual flush and directory durability on each platform. See [.NET FileStream.Flush(Boolean)](https://learn.microsoft.com/en-us/dotnet/api/system.io.filestream.flush?view=net-10.0), [Windows FlushFileBuffers](https://learn.microsoft.com/en-us/windows/win32/api/fileapi/nf-fileapi-flushfilebuffers) and [Linux fsync](https://man7.org/linux/man-pages/man2/fsync.2.html). These primitives cannot prove that a controller or SD card honors flushes. Qualify the storage stack under power cuts in Phase 9.

### Recovery and change control

Missing state on first enablement is indistinguishable from lost state. Stay unsafe with `state_missing` until explicit offline commissioning. Never auto-create, auto-reset, erase on disable, accept a blank file or provide a web override. For damaged, deleted, rolled-back or mismatched state, isolate the observatory, preserve evidence, verify installation and last approved policy offline, and require authorized repair or reprovisioning. A valid-looking old disk image cannot always be detected locally. Keep a separately controlled record of policy revision and maximum exposure. If the previous obligations cannot be bounded, require supervised site requalification and remain inhibited.

Binding, firmware profile, policy, storage path or installation changes require offline migration. Preserve the greater of the old and new guards, as well as unresolved holds, even if a rule is removed. Persist that bound in both slots before switching configuration. Interrupted migration stays inhibited. A smaller guard may be commissioned only after older obligations have demonstrably elapsed. No silent reset via disable/re-enable, renaming a station or changing a public GUID. Document offline provisioning and repair in the implementation, with no network-accessible clear function.

## 6. Phase 7B lightning — physical prerequisite

**Blocked before implementation.** Do not write or enable a lightning safety rule, distance conversion for safety or detector-health inference until the maintainer accepts physical evidence for the exact WS-5000 installation and source. An enabled request without an approved profile must inhibit safety. An explicitly excluded rule means no lightning protection and must be visible to consumers. Do not mark the lightning roadmap items complete based on simulations.

| Evidence | What it establishes |
|---|---|
| [Ambient local protocol, rows 94–96](https://ambientweather.com/support/aw-misc) | Documented epoch seconds, daily count and distance in km. |
| [Ambient cloud dictionary](https://github.com/ambient-weather/api-docs/blob/master/docs/device-data.md#lightning) | Documented epoch milliseconds, daily count and distance in miles. Cloud verification is separate. |
| [Phase 3 observation evidence](PHASE3_ARCHITECTURE.md#lightning-is-an-event-a-counter-and-a-reporting-signal) | In the longer capture, a constant historical strike and raw distance 27 disappear. Count and battery later return without event fields. No verified distance scale, link heartbeat, polarity or transition. |
| [Vendor WH31L description](https://ambientweather.com/wh31l-lightning-detector) | For this model the vendor describes estimated distance, a 79-second transmission interval and possible interference. Verify the actual detector model. Transmission cadence does not establish console upload cadence or maximum loss detection time. |

### Maintainer field procedure

1. **Prepare safely.** Disable automation and keep the observatory protected independently. Use a passive copy of the established capture or a separate maintenance setup. Do not interrupt the listener on 8080. Record console model, firmware, detector model/revision, sensitivity, pairing, display units, local zone, daylight-saving setting, upload protocol and cadence. Check receiver UTC against a known reference. Preserve only sanitized evidence. Never induce strikes or interference. Stay sheltered during storms and follow [National Weather Service guidance](https://www.weather.gov/safety/lightning-tips). Perform all physical work in safe, fair weather.
2. **Log synchronized observations.** For each transition record a timestamped console photo or log and the corresponding redacted packets before, during and after. Include receiver UTC, raw `dateutc`, `lightning_time`, `lightning_day`, `lightning_distance` and `batt_lightning`, their presence or omission, console count, event time, distance and unit, link icon and battery indication. Distinguish absent, blank, zero, sentinel and unchanged. Keep clock offsets and packet delays. Remove passkeys, identifiers, URLs with secrets, location and photo metadata.
3. **Establish quiet behavior.** Observe multiple detector and upload cycles with no new strike, including after pairing or console restart. Record the first no-history state if observable, how long old events persist, whether zeros are sent, what disappears and how counts and battery reports continue. Observe a day boundary with a previously nonzero count. Establish reset zone, rollover timing and retention of the previous strike. A zero-to-zero midnight proves no reset.
4. **Measure loss and return.** In a controlled maintenance window follow the manufacturer's procedure to disconnect or power down only the detector. Keep console uploads running. Record the last genuine report, first link-loss indication and every field still being repeated or omitted. Wait past the vendor timeout and several upload cycles. Reconnect, record reacquisition and first genuinely renewed evidence. Repeat to bound delay and variation. Distinguish console caching from detector-originated traffic. If packets never distinguish loss from quiet, no positive reporting gate can be approved from these fields alone.
5. **Verify battery behavior separately.** Correlate a naturally occurring low indication and subsequent approved battery replacement with console and packet transitions. Distinguish low, disconnected and normal. Do not simulate low power by modifying hardware. Missing evidence leaves polarity or transitions unresolved.
6. **Pair real events.** From shelter capture naturally occurring distinct events. Correlate console change, count advance, raw event epoch, packet date and receipt. Compare the same event in km and miles using display settings when safe and supported. Confirm whether the wire value changes with the display. Record rounding, possible distance bins, zero and out-of-range behavior. Require at least two distinguishable nonzero distances for which competing unit interpretations cannot both fit the declared precision. Check bursts, count jumps and repeated event times. A nearby independent strike record can corroborate timing but cannot calibrate an estimated detector distance. Repeat with paired cloud payloads if cloud lightning is proposed.
7. **Submit for approval.** Provide a sanitized transition table, captures, setting changes, observed min/max delays, measurement uncertainty, counter/reset rules, fault indications, examples and unresolved cases. Require a reviewed source-specific profile defining epoch, scale, association, trustworthy reporting signal, loss deadline, quiet-state representation, battery interpretation, detection limits and invalidation conditions. Firmware, hardware or relevant settings changes reopen verification. If any required finding is inconclusive, retain the block. No user flag may declare an unverified detector healthy.

### Conditional policy after approval

- Track event UTC, report observation, receipt, last distinct count and verified detector-report deadline separately. Calculate event age from trusted UTC with monotonic continuation. Never use packet age as strike age. Future, skewed, invalid or unassociable event evidence blocks. An event is recent while `age < exclusionWindow`. At equality only the age test expires.
- Recommend blocking on **any** recent verified strike. If radius filtering is approved, couple a raw decimal distance only to its co-reported event. Convert verified km directly or verified miles × 1.609344. Trip when the nearest plausible distance including uncertainty is `<= radiusKm`. Unverified units, unknown distance, a conflicting association or an unbounded error cannot exclude a hazard. Treat as potentially near. Do not carry an older distance onto a new event.
- On a distinct qualifying event preserve the greater of remaining exclusion time and the full minimum hold from detection. Repeated historical times never renew an event. A later matching distance may fill an empty association but cannot shorten a hold. An older packet may deliver a later event. Reassess on `EventChange` even without measurement advances. Persist deduplication evidence. A qualified historical event already outside the window does not become a fresh strike on restart.
- A count increase lacking a corresponding event, multiple strikes hidden by a last-event report, a conflicting same-time report or an unexplained reset creates uncertainty. Assume a possible near event, impose at least a full exclusion window from detection and require restored count continuity and reporting. Do not manufacture event times or trust the distance of only the last strike to exclude intervening strikes. A verified rollover never clears an outstanding hold.
- Independently require the verified loss-sensitive reporting condition and no verified fault. Expiry, battery fault under the approved profile or loss of association inhibits until requalification. Zero count, repeated battery values, a fresh console timestamp and repeated historical strikes never prove detector health, even together. Reporting is evidence of the qualified signal only. ALS cannot guarantee detection of all strikes.

## 7. Interfaces and failure semantics

### Alpaca

Use [ASCOM Master Interfaces 1.1.0, ISafetyMonitorV3](https://ascom-standards.org/newdocs/safetymonitor.html), [DeviceState](https://ascom-standards.org/newdocs/readall-faq.html) and [TimeStamp](https://ascom-standards.org/newdocs/timestamp-faq.html). The wire baseline is [Alpaca API Reference v12, 23 February 2026](https://ascom-standards.org/AlpacaDeveloper/ASCOMAlpacaAPIReference.html), [Device v1](https://ascom-standards.org/api/AlpacaDeviceAPI_v1.yaml) and [Management v1](https://ascom-standards.org/api/AlpacaManagementAPI_v1.yaml) in the [official API definitions](https://ascom-standards.org/api/). [SafetyMonitor V4](https://ascom-standards.org/isafetymonitorv4api/) is a proposed extension. Do not advertise it or add draft members. Recheck ratification before implementation.

- Generalize the [Phase 6 server](../src/Api/Alpaca/AlpacaServer.cs) to a frozen registry keyed by type and number. One HTTP host, one [IPv4 discovery service](../src/Api/Alpaca/Discovery.cs) on shared UDP 32227 by default, one server-wide transaction counter and one set of management routes. Register zero, one or both devices independently. Their numbers may coincide across types, GUIDs must differ. Advertise only registered devices, including an addressable monitor that reliably reports unsafe. A failed UDP listener leaves direct HTTP available.
- Preserve `/management/apiversions`, `/management/v1/description`, `/management/v1/configureddevices`, `/setup` and per-device setup pages. List `SafetyMonitor` with its own identity, setup guidance and no write controls. With neither device registered, expose no Alpaca routes or discovery. Keep existing ObservingConditions connection state independent.
- Under `/api/v1/safetymonitor/{number}/` implement GET `issafe`, `devicestate`, `connected`, `connecting`, `description`, `driverinfo`, `driverversion`, `interfaceversion` (3), `name` and `supportedactions` (empty). Support PUT `connect`, `disconnect` and legacy `connected`. Unsupported `action` and deprecated command methods follow Phase 6 NotImplemented behavior. No custom bypass or reasons in the standard device state.
- Start logically disconnected. Idempotent connection to the in-process monitor can finish immediately. Report `connecting` only while work is outstanding. Connection is shared across this device's clients and conveys no weather assurance. Serialize connection transitions with the final device read check. A concurrent disconnect ordered before that check prevents a successful true. Disconnect never stops evaluation, clears holds or affects the other device. A disconnected `issafe` returns ASCOM NotConnected (0x407), no value. For `devicestate` return an empty array when no operational property is available. When connected return only `IsSafe` and its known UTC decision `TimeStamp` from one guarded capture. Omit an untrusted timestamp.
- A connected monitor with a known veto returns successful Boolean **false**, including startup, a rule violation, stale data, invalid policy, storage fault or caught evaluator failure. True requires the complete read barrier. If the adapter cannot obtain even a reliable veto, return a sanitized driver error (proposed 0x501) without a value. Never substitute last known true. A client must treat any failure to obtain a current successful true as loss of permission.
- Reuse [protocol handling](../src/Api/Alpaca/AlpacaProtocol.cs), including lower-case paths, case-insensitive GET keys, exact PUT form keys, validated unsigned IDs, echoed client transaction, server transaction, PascalCase JSON, no-store and bounded inputs. HTTP 200 carries ASCOM success or device error. Preserve HTTP 400 for malformed Alpaca requests and sanitized 500 for unrecoverable handling faults. No global serializer changes.

### REST v1

Keep REST independently opt-in. Propose an additive `safety` object on `GET /api/v1/status`, avoiding a new route. Preserve existing keys and types, weather endpoints, authentication assumptions and cache policy. Do not let callers select a different station or source for the monitor. Both interfaces read the same decision service. An Alpaca client connection is unnecessary for evaluation.

| Situation | `integrations.safetyMonitor` | `safetyEvaluation` and `safety.isSafe` |
|---|---|---|
| Disabled | implemented true, requested false, `disabled` | `unavailable`, null |
| Requested but cannot register | implemented true, requested true, `invalidConfiguration` or `initializationFailed` | `unsafe`, false with fault reason |
| Registered, including startup or failed discovery | implemented true, requested true, `starting`, `active` or `discoveryFailed` | `unsafe`, false unless all gates pass, then `safe`, true |

Example fragment from a synthetic decision, with unrelated status fields omitted.

~~~json
{
  "safetyEvaluation": "unsafe",
  "safety": {
    "isSafe": false,
    "stationId": "garden",
    "source": "local",
    "evaluatedUtc": "2026-12-29T12:00:05Z",
    "stationVersion": 42,
    "processedVersion": 42,
    "decisionSequence": 83,
    "enabledRules": ["gust", "humidity"],
    "excludedRules": ["wind", "rain", "dewSpread", "lightning"],
    "reasons": [
      {"code":"minimum_hold","cause":"gust_high","rule":"gust","field":"WindGustMph","remainingSeconds":55},
      {"code":"stale","rule":"humidity","field":"Humidity","remainingSeconds":null}
    ]
  }
}
~~~

Use public identifiers only, null for unavailable metadata, UTC strings and nonnegative remaining durations rounded up for display. Durations are lower bounds, never a promise of clearance. Sequences are process-local. For a hold add a stable `cause` code for each triggering hazard. Keep a bounded, deduplicated list sorted by rule, field and code. A positive decision has no vetoes. A disabled monitor reports `disabled`. Every unsafe response includes at least one machine-readable reason.

| Category | Proposed stable codes |
|---|---|
| Admission | `initializing`, `configuration_invalid`, `identity_untrusted`, `source_unavailable`, `profile_unverified` |
| Evidence | `missing`, `invalid`, `conflict`, `stale`, `offline`, `time_untrusted`, `pair_mismatch`, `counter_uncertain` |
| Hazards | `wind_high`, `gust_high`, `rain_detected`, `humidity_high`, `dew_spread_low`, `lightning_recent`, `distance_uncertain`, `detector_unconfirmed` |
| Continuity | `delivery_pending`, `delivery_gap`, `evaluation_gap`, `clock_fault`, `internal_fault`, `stopping` |
| Durability and recovery | `state_missing`, `state_corrupt`, `state_mismatch`, `storage_fault`, `persistence_pending`, `restart_guard`, `minimum_hold`, `hysteresis`, `recovering` |

Use no-store on all reads. Return a normal unsafe status for a captured veto, preserve the sanitized REST error contract when no response can be built. Never expose binding material, state paths, fingerprints, exception messages, cloud credentials, passkeys or raw input. Explicitly test existing consumers against the additive object and expanded status strings. Never carry a positive decision into a later request by caching.

### NINA and loss of communication

Treat successful false, ASCOM errors, blocked requests, stale client data, disconnects and a monitor never connected as distinct test cases. NINA's [development trigger documentation](https://nighttime-imaging.eu/docs/develop/site/sequencer/advanced/triggers.html) describes a previously connected monitor disconnecting as a trigger and distinguishes never having connected. [Dome options](https://nighttime-imaging.eu/docs/master/site/tabs/options/dome.html) describe a separate close-on-unsafe path for a connected monitor. Neither establishes how the installed release handles every error, timeout, inactive sequence or last-good cache. Phase 6 exercised the weather adapter only.

The [Phase 7A adapter probe](PHASE7A_ALPACA_VERIFICATION.md) observed cached true during failed reads. NINA’s effective operational status was outside the probe. The maintainer observed almost immediate unsafe transitions in NINA and SafetyMonitor Hub after All Sky camera and UPS disconnections. Phase 9 deployment qualification must measure the response to loss of ALS itself.

Require positive permission before initial opening and after reconnect. Configure and verify a finite client-side deadline for loss of valid permission, including repeated HTTP 200 responses with ASCOM errors. If the deployment cannot enforce it, withhold unattended approval. Phase 7A implements no independent watchdog. Do not rely solely on a sequencer trigger. Test whether competing closure actions, equipment positions and automatic resume are safe for the specific enclosure. Default commissioning policy is supervised restart with automatic reopening inhibited.

## 8. Implementation sequence and verification gates

After architecture approval, implement in reviewable stages.

1. Freeze typed settings, policy validation, immutable decisions, reason codes, pure rule logic and fake-clock tests. Keep authorization inhibited while any prerequisite is absent.
2. Add the station handoff, fault reporting, single evaluator, deadline checks and guarded reads. Prove transient and concurrency behavior before permitting any positive response.
3. Add durable commissioning, restart and fault recovery. Inject crashes at each boundary. Integrate the shared registry, SafetyMonitor device and REST projection only with the complete guard in place.
4. Independently collect and review the physical evidence in section 6 **before starting lightning rule implementation**. Until then test rejection of an unverified request and generic event delivery only. A non-lightning subset may be reviewed separately but does not close the outstanding Phase 7 lightning work.
5. Complete software, protocol and client verification, record limitations and obtain maintainer acceptance separately from deployment approval.

### Automated acceptance matrix

Use injected time, faultable storage, controlled worker scheduling and real ephemeral loopback hosts. Assert decisions, reasons, versions, deadlines and durable generations throughout each trace. Check for transient true responses at every step. Include a deterministic reference replay of all committed transitions compared with the live evaluator. Avoid timing-dependent sleeps for ordering tests.

| Area | Required cases and pass condition |
|---|---|
| Admission | Off by default with no writes, worker, routes or UDP when both devices off. All device/REST combinations, malformed settings, unknown source, mismatched station, ambiguous sender, absent required profile, duplicate GUID and upload conflicts. No accidental registration or fallback. |
| Evidence | Never reported, valid zero, omitted sibling, invalid after valid, untimed, exact expiry, offline, same-time conflict and supplement, duplicate, skew and clock catch-up, older update, other-source contact and failed selected polling. No inherited clearance. |
| Rule boundaries | Just below, equal and just above every trip and clear point. Initial band, noisy oscillation, concurrent hazards, repeated violation near release, premature normal readings, new data at deadline, distinct sample counting, one rule failing while another trips. Verify all active reasons and longest effective hold. |
| Weather semantics | Wind and gust channel/window separation, local positive amount, daily increases, rollover, unchanged baseline, missing rain field, cloud rate zero and nonzero, calculated dew-point pair, channel mismatch and negative spread. No implicit dry or invented inputs. |
| Transients | Publish clear → hazard → clear between ticks. Reverse callback completion, interleave cloud and contact commits, stall consumer, lose wakeups, force overflow, inject a skipped final entry with no later publication, reorder versions and fail handoff. Either retain the hazard or apply the full gap guard. Continued ingestion must succeed. |
| Time and races | No packets, stale then refreshed between wakes, indefinitely delayed timer, stalled storage and evaluator, wall jump either way, monotonic regression, drift, suspend, time-zone changes and reset of device time. Race final authorization against commit, fault and shutdown. An expired positive decision never escapes. |
| Persistence | First run, clean restart during recovery, power interruption before dequeue, after detection, during each slot write/flush and before acknowledgement. Test torn writes, same-generation slots, truncation, corruption, rollback, wrong schema, lock contention, lost volume, read-only path, disk full, slow writes, stale completion, migration and shorter policy. Restore no safe bit or elapsed credit. |
| Internal failures | Throw during preparation, evaluation of one rule, scheduling, readout and storage. Keep independent hazards accounted for or invalidate coverage. Inject broken telemetry and outputs. They cannot authorize, suppress or change a decision. No optional failure may stop ingestion. |
| Lightning after approval | Replay separately sanitized verified examples plus synthetic delayed, repeated, conflicting, out-of-range, missing distance, event-age equality, multiple strikes, no-history, count rollover, battery loss and detector outage/recovery cases. Verify unit mapping and holds across restart. |
| Contracts and security | Assert connection independence, setup and management, discovery, transaction handling, unavailable versus false, consistent reasons, no-store, sanitized errors, no credential or private binding sentinels. Preserve disabled routes, local/cloud ingestion, Prometheus compatibility and the existing weather API. |

Before implementation establish a clean baseline. For acceptance use the exact intended source in a fresh isolated workspace, restore, clean build and run the complete unfiltered NUnit suite. Preserve historical fixtures and the live WS-5000 capture listener on 8080. Report actual counts and limitations. Run a short controlled burst with identical input with safety off and on, recording peak retained entries, lag, overflows, recovery, file writes, flush latency, CPU, memory, ingestion latency and errors. Verify fixed retention and no wait on disk from the store. No append-only log, per-packet task, per-client queue or unbounded retry.

### Official and client verification

- Record the actual [Conform Universal](https://github.com/ASCOMInitiative/ConformU/releases) version and results. Run `conformu alpacaprotocol` and `conformu conformance` against the SafetyMonitor device URI using isolated synthetic inputs. Exercise initial false, qualified true and return to false. Test both devices together and rerun ObservingConditions checks after shared changes. Independently verify discovery and management. Investigate all errors and issues. Protocol success does not validate the weather policy.
- Phase 7A covers the installed NINA SafetyMonitor adapter. During Phase 9 deployment qualification, test end-to-end communication loss with the actual NINA GUI, SafetyMonitor Hub and Advanced Sequencer in a simulator-only profile without connected actuators. Record build, settings, poll and timeout behavior. Exercise discovery, startup disconnected, false/true/false, held unsafe, one client disconnecting another, device exception, malformed reply, HTTP failure, blackholed traffic, server death, frozen response, restart, reconnection and no automatic resumption. Measure detection time and observe commanded actions in and out of sequence. Record unexercised paths explicitly.

### Physical qualification and release

Before unattended use, an operator must approve the physical sensor placement and response, station identity and isolation, time source, permitted exclusions, closure order and independent fail-safe hardware. Budget the worst case from hazard onset through sensing, station aggregation, upload/delay or loss timeout, evaluation, client poll/timeout, mechanical action and margin. Require the total to fit the site's independently established protection deadline for each hazard and failure path. A hold or a faster evaluator cannot repair a slow sensor. Reject the installation if a bound is unknown or too large.

Commission progressively with automation isolated, simulated faults, supervised equipment tests under suitable conditions, then documented site sign-off. Check collision interlocks, actual closed/parked feedback, failed closure, loss of host/network/power, independent shutdown and supervised return. Never use real hazardous weather to test actuation. Unverified communication-loss behavior blocks unattended operation.

Keep [Phase 9 deployment qualification](PHASE3_ARCHITECTURE.md#phase-9-deployment-qualification), including the same-device baseline, native 64-bit Pi 4 24-hour run, Pi 5, Windows, Docker volumes, SD wear and power-cut tests, LAN discovery, network failures and dedicated cloud compatibility. Keep the WS-5000 factory path/delimiter check open. Virtual fault injection and adapter tests cannot close these items.

## Decisions for maintainer approval

Approve or amend each proposal. Architecture approval sets software behavior. Site-specific values require a separate signed-off operating policy before the monitor can authorize use.

| ID | Decision and proposed disposition |
|---|---|
| A | **Scope and identity.** One disabled-by-default evaluator tied to SafetyMonitor, independent of other outputs. One administrative station and explicit source. Allow dedicated MAC-less local installations with network controls. Permit cloud only with separate qualification. |
| B | **Required coverage.** Explicitly include or exclude each hazard. Require at least one hazard, every enabled dependency and any extra mandatory fields. Approve the fixed outdoor channels, Magnus dew point requirement, local two-input rain logic and treatment of unknown resets. Decide which exclusions the intended site can tolerate. |
| C | **Operating limits.** Supply or require site owners to supply wind and gust trip/clear in m/s, humidity in %, spread in °C, maximum ages and silence, reporting expectations, hold and recovery times, trustworthy clock source and tolerance, and response deadlines. Approve strict expiry, inclusive trip/clear, two or more advancing clear sets and no permissive threshold defaults. |
| D | **Transient handling.** Approve the bounded store extension, 64-entry starting capacity, one-second heartbeat, five-second bench gap/delivery limits, 50 ms read wait and conservative veto on pending evidence. Accept the possibility of nuisance stops and full guard on delivery uncertainty, including discarded nonduplicate required attempts. Tune only from measured site limits. |
| E | **Durability.** Approve the two-slot local file, offline commissioning and migration, bounded storage checks and full longest guard on every restart without downtime credit. Choose storage location, health check and I/O deadlines, responsible operator and recovery procedure. |
| F | **Lightning gate.** Approve the physical procedure and evidence standard. Decide whether to accept a limited non-lightning milestone pending verification. After profile approval select any-strike protection (recommended), or justify a radius and uncertainty margin, plus exclusion, reporting and recovery limits. No waiver through configuration. |
| G | **Public contracts.** Approve V3 over Alpaca v1, shared registry and transaction counter, connected veto as false, disconnected error, separate device connections and additive REST status with stable reason codes. Approve a faulted but addressable monitor on invalid policy. |
| H | **Deployment authority.** Require separate software acceptance, version-specific NINA loss testing, independent protection and supervised site commissioning. Identify who approves closure timing, interlocks, communication deadlines and restart policy. Preserve Phase 9 deployment and endurance gates. |
