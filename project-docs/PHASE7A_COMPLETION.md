# Phase 7A software completion and open acceptance gates

Implementation baseline 90d4713 • 29 December 2026 • pending maintainer acceptance

**Unattended operation is not authorized.** The [NINA adapter retained a last-known true during loss of communication](PHASE7A_ALPACA_VERIFICATION.md). This result concerns the adapter alone. The maintainer previously observed NINA and SafetyMonitor Hub switch to unsafe almost immediately after All Sky camera and UPS disconnections. The effective response to loss of ALS remains unverified. Lightning remains unavailable until Phase 7B.

See the [architecture](PHASE7_ARCHITECTURE.md), [operator reference and illustrative roof policy](SAFETY_MONITOR.md), [independent audit register](INDEPENDENT_AUDIT_REMEDIATION.md) and [roadmap](https://github.com/philosowaffle/ambientweather-local-server/blob/main/project-docs/ROADMAP.md). The register assigns unrelated findings to Phase 9.4 before final production qualification.

## Changes and evidence

Core/Safety owns validation, transitions, scheduling, guarded reads and restart reservations. Core/Weather supplies paired immutable entries, loss signals and Magnus dew point. Api hosts independently registered devices, shared discovery and management, commissioning and REST status. Common carries the opt-in device settings. UnitTests includes controlled clocks, faultable file operations, a staged publication reader and an independent history-based oracle.

Closure corrected two failure boundaries. The worker now compares processed versions against the authoritative store head independently of the handoff. Missing final delivery, invalid pairing or reversed versions inhibit authorization. Each periodic integrity check and durable write revokes the previous decision before I/O. Failed steps latch a veto. An expired, superseded or stopped completion cannot publish permission. These checks occur outside ingestion's critical section. One blocked operation can still stall the worker and require a supervised restart.

## Acceptance matrix

The following results refer to software tests. A pass covers the stated cases only.

| Area | Evidence and result |
|---|---|
| Admission and defaults | IntegrationConfigurationTests, AlpacaTests, RestApiTests and SafetyTests cover independent switches and REST combinations, disabled routes and UDP, missing or invalid policy, wrong or overlapping bindings, cloud opt-in, duplicate GUIDs and receiver precedence. Configuration failure never authorizes a positive decision. |
| Evidence | WeatherStoreTests and safety fixtures cover valid zero, omissions, invalidation, conflict, supplements, duplicates, skew, untimed and older attempts, UTC ordering, startup, exact expiry and selected cloud loss. Other-source contact cannot rescue a silent source. The six eligible numeric fields have no verified hardware offline bit. Loss detection uses report validity and deadlines. Other required profiles are rejected. |
| Rule transitions | SafetyReplayTests exercises values below, equal to and above trip and clear, initial band, re-entry, extended holds and post-hold recovery for all five rules. SafetyTests covers distinct counts, simultaneous vetoes and repeated gusts. An injected rule lookup fault while another rule trips invalidates coverage and latches unsafe. |
| Weather semantics | Local hourly amount and daily baseline/increase/reset, missing hourly input, cloud zero and wet rate, native source-specific gusts, open-left observation window and immediate severe gust. Outdoor Magnus requires matched trusted inputs. Zero RH and mismatched pairs cannot qualify. Negative spread cannot be produced by the bounded calculation. Supplied dew remains separate. |
| Transients and publication | SafetyContinuityTests and SafetyTests interleave clear, hazard, contact and other-source commits, reverse output completion, drop wakes, skip final and intermediate entries, reorder captured versions, fail the publication clock and overrun the ring. Pending work, uncertainty or missed versions veto. Ingestion continues. |
| Independent replay | A seeded 240-version trace advances once per second. A separate raw RH/mph history scan recomputes gust windows, immediate trips, separate holds and two-reading recovery for every prefix. The test compares permission, reason presence and both version numbers after each step and checks pending reads before processing. Other rules use independent boundary cases rather than this two-rule oracle. |
| Time and races | Fake UTC and monotonic clocks exercise jumps, cumulative drift at tolerance, suspension, tick regression, delayed evaluation and delivery, timezone change and stale intervals refreshed before a wake. Controlled races cover storage, commit, fault, disconnect and shutdown. |
| Persistence | SafetyStorageTests and SafetyTests exercise both commissioning slots and both alternating runtime slots on hazard and clearance. Torn writes, flush exceptions, simulated ENOSPC, denied writes, failed read-back, blocked operations, timeout, stale completion, corruption, equal/nonadjacent generations, wrong schema, truncation, missing volume, exclusive ownership, policy mismatch, offline migration and restart were exercised. No safe bit, prior streak or downtime credit is restored. |
| Failure isolation | Faults during preparation, handoff, rule processing, clock sampling, worker scheduling, storage and readout veto. Delayed and throwing telemetry cannot undo a committed hazard. Unknown worker failures require supervised repair. |
| Lightning | Disabled and reported unavailable. Core and HTTP tests reject enablement, including a command-line override. No detector logic or physical qualification is claimed. |
| Contracts and security | REST and Alpaca regression tests cover public values, provenance, identities, transactions, independent connections, unsupported operations, no-store, malformed and canceled requests, sanitized errors, discovery recovery and receiver compatibility. Historical ingestion and Prometheus suites remain included. |
| Client behavior | [Conformance and installed adapter measurements](PHASE7A_ALPACA_VERIFICATION.md) show protocol checks passed and reconnection preserved ALS vetoes. The adapter returned cached true during faults. External-client communication-loss/reconnection and unattended commissioning are deferred until after public preview; the general responsibility boundary is in `SAFETY_MONITOR.md`. |
| Approved timing and persistence boundaries | `SafetyContinuityTests` checks progress immediately before, at and after five seconds, a blocked evaluation with late completion, a delayed worker wake, and pending ordered observations. `SafetyTests` preserves five-second delivery age and checks durable union of simultaneous holds. `SafetyStorageTests` races a new hazard against a blocked clearance write and verifies it is durably retained before permission can return. `Reservation` tests both 4 KiB slots, adjacent generations, checksums, flush/readback failure, corruption and rollback. |

## Qualification boundaries

Fault injection uses real isolated files with controlled partial writes and injected exceptions, timed barriers and simulated clocks. A failed final commissioning flush may leave a complete visible pair. Reopening that image still imposes the entire previous guard. An intact older image of the same policy cannot always be detected locally. The test restores such a pair and verifies a full guard and new evidence. Offline migration depends on an independently verified previous bound.

Phase 9 must qualify directory and device flush durability, real disk exhaustion and power interruptions, persistent container volumes, Windows and ARM64 execution, Pi endurance, LAN discovery, cloud behavior and physical loss response. No independent site sign-off, observatory operation, production release, Phase 7B acceptance or comprehensive re-audit is implied.

## Final software verification

The accepted Phase 6 baseline on 90d4713 had 241 passing tests. The initial Phase 7A implementation had 279. The final closure build on Linux x64 with .NET SDK 10.0.405 passed **336 of 336 NUnit tests, zero failures and zero skips**, in 44.2608 seconds including runner time. The four-project solution built with zero warnings and zero errors. The standalone WebUI remains outside this solution and is assigned to the audit milestone.

A new empty directory received the tracked worktree and nonignored new files, including untracked source. The sorted file inventory and SHA-256 manifest matched before restore. Restore used the available NuGet cache with vulnerability auditing disabled. No dependency changes were made. All 119 files under src were checked against the manifest in both locations after execution. The verification reports were updated afterward with measured results. VSTest and the network probes used loopback socket access outside the restricted sandbox. The synthetic servers used private temporary directories and ephemeral ports. No capture listener or historical fixture was used as a test target.

Commands run from the isolated src directory:

~~~sh
dotnet restore -m:1 -p:UseSharedCompilation=false -p:NuGetAudit=false
dotnet build -m:1 -p:UseSharedCompilation=false --no-restore
dotnet test --no-build --no-restore -m:1 --logger "console;verbosity=detailed"
~~~

The [roll-off roof example](SAFETY_MONITOR.md#illustrative-roll-off-roof-observatory-policy) commissioned offline in a temporary directory with only its state path substituted. Both 4 KiB slots decoded successfully, generations 1 and 2, each retaining the 1,800-second guard. No operational thresholds were approved.

### Controlled burst

The same sequence of 256 synthetic core uploads ran with safety off and on. Processing was deliberately withheld during the burst to force loss. Both runs published all 256 versions with zero ingestion errors. Enabled peak queue depth was 64, peak lag 256 versions, with three overruns. After draining the retained entries the evaluator remained unsafe until the complete guard and two new clear observations. The first worker step including a durable write, flush and verification took 5.27 ms. This is an upper bound on that flush within the step, not a separate device latency measurement.

| Safety | Median ingestion | p99 ingestion | Process CPU | Test thread allocations | Runtime slot writes |
|---|---:|---:|---:|---:|---:|
| Off | 16.5 µs | 56.1 µs | 7.2 ms | 761,272 bytes | 0 |
| On | 18.2 µs | 57.6 µs | 9.0 ms | 1,017,216 bytes | 2 |

The figures describe one controlled run. CPU and allocations include post-burst processing. Allocated bytes do not measure peak resident memory. The blocked-flush test independently verifies that a new hazard can publish while storage is waiting. These observations do not establish production capacity.

### Backlog-drain qualification

The approved 5,000 ms target measures only the evaluator drain for the fixed synthetic workload in `SafetyTests.ControlledBurstHasBoundedRetentionAndRequiresNewRecovery`: 256 local commits are ingested with the evaluator withheld; the 64-reference ring overruns three times and retains its last 64 entries. The stopwatch starts immediately before the first worker step and stops after all 64 retained entries have been processed and the latest station head is published. The interval includes evaluation and any synchronous persistence performed by those steps. It excludes the 256-commit ingestion burst, discarded entries, host startup, HTTP/read catch-up, and native device or deployment timing. Safety is checked after the drain to remain unsafe until a new full guard and clear evidence.

On the local Linux x64 Release test host, this workload drained in **11.3 ms** (under the 5,000 ms target); the first step including durable write/flush/readback took **10.11 ms**. The focused test passed and repeats the target assertion. This qualifies only this synthetic software workload on this host. It does not establish ARM64, Raspberry Pi, storage-stack, hosted-runner or production capacity.
