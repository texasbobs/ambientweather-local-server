# Phase 2.8 offline startup and background polling audit

**Phase 2 disposition.** The matrix below records the accepted run2 evidence before R2 remediation. R2 was subsequently reproduced and corrected. R1 and R3 are deferred to Phase 9.3. See [Phase 2 completion](PHASE2_COMPLETION.md) for final verification.

## Evidence boundaries

- **Host** means a real ALS process. [Credential results](PHASE2_8_CREDENTIAL_RESULTS.md) give the strongest current offline evidence. The ALS stage ran inside a loopback-only namespace with cloud enrichment disabled. It completed valid uploads, validation failures, scrapes and recovery, then exited 0. It did not record release-check timing. The [ingestion audit](PHASE2_8_INGESTION_AUDIT.md) records the other successful host runs. Binding a server to loopback by itself does not establish that external connectivity was unavailable.
- **Historical host** refers to [Phase 2.4](PHASE2_4_RELIABILITY.md), which records offline startup and local uploads with external services unreachable. Its 38-case suite and the later 144-case suite are separate runs. The removed WebApplicationFactory attempts were unsuccessful and receive no coverage credit.
- **Service** means in-memory NUnit or the separate credential helper using synthetic clients and handlers. The helper exercised one collector failure in its own process. This is not cloud polling inside the ALS application.
- **Inspection** refers to the current run2 code. The [roadmap](https://github.com/philosowaffle/ambientweather-local-server/blob/main/project-docs/ROADMAP.md) reserves production cloud and host-integration scenarios for Phase 9. The accepted evidence archive contains `evidence/full.trx`, the release and collector source hashes, and `credentials/evidence.Edb1ywaj/results.log`.

## Requirement coverage

| Phase 2.4 requirement | Verification and actual result | Remaining limit or action |
|---|---|---|
| Offline startup | Host and historical host. Normal ALS started on a dynamic loopback port, served HTTP and stopped cleanly without an external route. | Covered for Linux/WSL. No exact startup latency claim. |
| Local ingestion independent of internet | Host. Public and fallback labels, actual samples, empty 200 uploads, sanitized 400s and recovery to 72 °F verified. Historical host also accepted local traffic while external services were unreachable. | Covered offline. Simultaneity with an active hosted request remains Phase 9.3. |
| Nonblocking, delayed one-shot release check | Inspection of Program and ReleaseCheckService. Registration uses BackgroundService. ExecuteAsync waits 15 seconds before one client call. No awaited lookup in application startup and no application retry loop. U65 substitutes the delay and sees one request. | No recorded production timing across that delay. The timer starts in ExecuteAsync, with no explicit ApplicationStarted barrier. Startup order relative to listener readiness is not guaranteed by that timer alone. See R1. |
| Three-second release timeout | Service U66 passed with one gated request and an injected three-second HttpClient. Production constructor uses the same duration by inspection. | Only the wait for headers was exercised. The streamed body lacks this deadline. See R2 first. |
| Release failure isolation | Inspection. Non-success status uses numeric diagnostics, exceptions use a fixed debug message, cancellation during shutdown is handled and the client is disposed. U66 completed after timeout. | No current host log proving a failed delayed check followed by continued ingestion. HTTP failure and malformed JSON branches are inspected only. R1 targets the offline failure. |
| Cloud disabled by default, no required credentials or polling | ConfigurationTests default and ten settings-validation cases passed. Program registers AWNBackgroundCollector only when enabled and valid. The collector rechecks settings. Host R1 in the ingestion audit used defaults. The credential host explicitly disabled polling despite synthetic keys and its checked scrapes lacked the cloud host label. | Strong combined evidence. Absence of samples alone does not count transport attempts. No separate host run just for this. |
| Cloud client timeout and safe failures | U63 passed with a pending handler, a ten-second client timeout and an eleven-second outer guard. Connection and DNS exceptions were simulated. The credential helper passed controlled HTTP, parsing and transport failures. ApiClient uses ResponseContentRead and passes cancellation to SendAsync. | Real DNS and authenticated service behavior unverified. Timeout evidence covers HTTP work, not a deadline on every subsequent operation. |
| Cloud cancellation | U61 canceled a confirmed active client request. U62 canceled the collector during its injected wait. Inspection shows the collector passes its stopping token to the client. | No single test connects collector StopAsync to a blocked client call. R3 can cover this without a host. |
| Sequential, configurable polling without retry bursts | U62 requested 60 seconds after failure and after success. Inspection shows one awaited client call, awaited handler completion and then one configured delay per completed cycle. | The fake returns immediately. No measured maximum concurrency, nondefault interval or blocked-handler ordering. R3. |
| Recovery after failure | U62 saw a failed call followed by a successful empty collection on the same collector. The credential mock saw a failed attempt only. | No recovered nonempty observation reached a handler in these cases. R3. |
| Graceful shutdown during background operations | Normal host exits are recorded. In-memory client cancellation and polling-delay cancellation passed. U65 stops a release service after an injected delay. | Normal exits do not identify the pending operation. R3 covers the collector service. Actual host shutdown during active external requests stays in Phase 9.3. |

## What the six NUnit cases establish

All six passed in the accepted TRX. Times are recorded case durations. They are not separate runtime measurements of application startup.

| ID | ReliabilityTests method | Duration | Assertion boundary |
|---|---|---:|---|
| U61 | ActiveCloudRequestReceivesShutdownCancellation | 0.002449 s | Waits for handler entry, cancels the caller token, expects cancellation and one request. No hosted collector. |
| U62 | CloudCollectorRecoversAndCancellationStopsPollingDelay | 0.005053 s | Two calls, injected 60-second waits, empty successful response, zero handler calls and completed shutdown. No elapsed-minute assertion. |
| U63 | CloudTimeoutIsTenSecondsAndConnectionAndDnsErrorsAreSanitized | 10.004763 s | Timeout window ≥9 and <11 seconds. Synthetic errors have no inner exception. Connection error text omits its marker. |
| U64 | CollectorFailureDoesNotPreventLocalHandlerOrShutdown | 0.001138 s | Despite the name, the client starts with Fail=false and returns an empty collection. The assertions check one call and completed shutdown. No failure, local dispatch or HTTP request is exercised. |
| U65 | ReleaseCheckStartsAfterHostAndUnresponsiveServiceTimesOut | 0.002726 s | Injected delay completes immediately, then StopAsync is requested. One invocation and task completion are asserted. No listener, real 15-second delay or proven timeout. |
| U66 | ReleaseCheckTimesOutAfterThreeSecondsWhenRequestHasStarted | 3.003472 s | Confirms handler entry, 2.8 to <4.5 seconds to completion and one request. The handler never supplies headers. |

## R2 correction and Phase 9.3 deferrals

**R2 — corrected.** The [Microsoft .NET 10 timeout documentation](https://learn.microsoft.com/en-us/dotnet/api/system.net.http.httpcompletionoption?view=net-10.0#remarks) explains why ResponseHeadersRead leaves later body reads outside HttpClient.Timeout. With immediate 200 headers and a stalled JSON stream, the original service reached the five-second test guard. Host cancellation worked. [ReleaseCheckService](https://github.com/philosowaffle/ambientweather-local-server/blob/main/src/Api/ReleaseCheckService.cs) now starts one linked three-second deadline after the initial delay and passes it through the request, stream acquisition and JSON read. The two new ReleaseCheckCancelsStalledResponseBody cases verify the timeout and independent host cancellation. No live GitHub traffic is required.

**Phase 9.3 follow-up**

**R1 — observe one offline release cycle.** In a loopback-only namespace, start the existing binary on an ephemeral port with cloud disabled and debug diagnostics captured. Use monotonic timestamps to record first accepted local measurement, the delayed release failure event, one changed measurement and the final scrape. Require initial ingestion before the event, a single sanitized failure in the observation window, successful publication afterward and clean shutdown. A missing event is inconclusive. Do not infer the exact outbound start time from its completion log. This checks the previously unobserved delayed transition without replaying the fixture groups.

**R3 — deterministic collector sequence.** Use the existing collector injection points with a synthetic nondefault interval and explicit gates. Hold the first call, fail it, hold the requested delay, then return one populated synthetic observation on the next call. Hold its processing callback and confirm no new poll or delay occurs until completion. Release the second delay, block the next request and call StopAsync. Require maximum active requests of one, exactly one dispatch, configured waits after failure and success, cancellation of the pending request, no retry burst and bounded clean completion. This needs no network or real credentials.

### Deferred and already covered

Do not repeat the accepted fixture, credential, duplicate, basic offline startup or existing timeout suites solely for this audit. Do not enable live cloud access. Phase 9 retains live cloud compatibility, issues #29, #43 and #23, and deployment testing. Phase 9.3 retains startup refactoring and transport overrides, actual hosted ingestion during pending requests, hosted HTTP cloud failure and recovery, and actual host shutdown during active network requests. R1 will observe ingestion on both sides of the offline failure. R3 will exercise an in-memory collector. These checks do not replace the deferred integration tests.
