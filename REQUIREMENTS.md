# ALS Requirements Baseline

**Baseline status:** Initial consolidated baseline, 31 December 2026. Approved requirements below derive from maintainer-approved project instructions, architecture decisions and accepted specifications. Implementation and tests are cited only as verification evidence. Proposed, deferred and unresolved items are marked separately.

**Hosted qualification record:** The maintainer reports that Phase 9.3 passed hosted PR Check #33 after the Docker context allowlist was corrected to include `src/Api/ApplicationHost.cs`. The preceding archived PR Check #32 evidence records both .NET regression jobs passing 390/390 and both container jobs failing because the allowlist omitted that source file. No PR Check #33 artifact bundle is present in the local archive. This record is the maintainer-provided hosted result, not an independent re-review of hosted artifacts.

Each requirement has a stable identifier, status, EARS statement, authoritative source and verification method. “Approved” means the source explicitly establishes intended behavior; it does not mean every deployment or hardware qualification is complete. “Proposed” is not authorized product behavior. “Deferred” records an approved scope boundary. Open questions are not requirements until decided.

## Local and cloud ingestion

| ID | Status | EARS requirement | Authoritative source | Verification |
|---|---|---|---|---|
| ALS-ING-001 | Approved | The system shall retain the Ambient Weather local HTTP receiver and its `/api/ambientweather/metrics` compatibility route. | `AGENTS.md` §4; `docs/PHASE2_6_INGESTION_POLICY.md` | `IngestionEndpointTests`; `IntegrationConfigurationTests` |
| ALS-ING-002 | Approved | Where a verified factory WS-5000 path is configured, the system shall accept that path alongside the legacy route. | `AGENTS.md` §4; `docs/PHASE4_COMPLETION.md` | `IngestionEndpointTests`; firmware evidence remains open |
| ALS-ING-003 | Approved | The system shall make the ingestion path configurable by command line, configuration file and environment variable, with command line taking precedence over environment and file. | `AGENTS.md` §4; `docs/configuration/index.md` | `IntegrationConfigurationTests` precedence cases |
| ALS-ING-004 | Approved | When a local request contains an unknown query property, the system shall ignore that property without treating it as a measurement. | `docs/PHASE2_6_INGESTION_POLICY.md` §Approved request and measurement behavior | `IngestionEndpointTests` |
| ALS-ING-005 | Approved | If a local request contains duplicate recognized properties under the approved query-name rule, then the system shall reject the request before changing weather state. | `docs/PHASE2_6_INGESTION_POLICY.md` §Phase 2.8 duplicate rule | `IngestionEndpointTests`; `IngestionAtomicityTests` |
| ALS-ING-006 | Approved | When a local request is valid, the system shall publish validated measurements to authoritative weather state before optional outputs run. | `docs/PHASE3_ARCHITECTURE.md` §Ingestion and ownership | `WeatherIntegrationTests`; `IngestionAtomicityTests` |
| ALS-ING-007 | Approved | Where Ambient Weather cloud enrichment is enabled with valid startup settings, the system shall poll using the configured polling interval and process each returned device independently. | `AGENTS.md` §§4, 6; `docs/PHASE2_4_RELIABILITY.md` | `ReliabilityTests`; `ApplicationHostIntegrationTests` |
| ALS-ING-008 | Approved | If cloud polling fails, then the system shall retain local ingestion availability and continue later polling according to the configured worker behavior. | `ROADMAP.md` Phase 9.3; `docs/PHASE2_4_RELIABILITY.md` | `ApplicationHostIntegrationTests`; `ReliabilityTests` |
| ALS-ING-009 | Approved | When cloud data omits a device MAC and the device envelope supplies one, the system shall use that envelope identity without mutating the transport object. | `docs/PHASE3_ARCHITECTURE.md` §Ingestion and ownership | `WeatherIntegrationTests` |
| ALS-ING-010 | Approved | If a cloud device fails processing, then the system shall isolate that device failure from local ingestion and other devices. | `docs/PHASE3_ARCHITECTURE.md` decision F | `WeatherIntegrationTests`; `ApplicationHostIntegrationTests` |

## Measurements, time and authoritative state

| ID | Status | EARS requirement | Authoritative source | Verification |
|---|---|---|---|---|
| ALS-DAT-001 | Approved | The system shall preserve typed source contracts and convert verified measurements to canonical units before publishing authoritative state. | `docs/PHASE3_ARCHITECTURE.md` decisions C and inventory | `ObservationValidatorTests`; `WeatherStoreTests` |
| ALS-DAT-002 | Approved | If a measurement is missing, invalid, out of range or overflows conversion, then the system shall not fabricate or clamp a value. | `AGENTS.md` §§2, 5; `docs/PHASE2_5_VALIDATION_POLICY.md` | `ObservationValidatorTests`; `WeatherStoreTests` |
| ALS-DAT-003 | Approved | When a zero is within a measurement’s valid domain, the system shall preserve it as data. | `docs/PHASE2_5_VALIDATION_POLICY.md`; `docs/PHASE3_ARCHITECTURE.md` | `ObservationValidatorTests`; domain regression tests |
| ALS-DAT-004 | Approved | When an observation is received, the system shall retain its source, receipt time and source observation time as separate evidence. | `AGENTS.md` §5; `docs/PHASE3_ARCHITECTURE.md` §Station identity, time and measurement state | `CloudTimestampTests`; `WeatherStoreTests` |
| ALS-DAT-005 | Approved | When local `dateutc` is present in the documented custom-server format, the system shall parse it as UTC and classify it against receipt time. | `docs/PHASE2_6_INGESTION_POLICY.md` §Local customized server uploads | `CloudTimestampTests`; `ObservationValidatorTests` |
| ALS-DAT-006 | Approved | When cloud `dateutc` is present as Unix milliseconds, the system shall parse it as UTC Unix milliseconds. | `docs/PHASE2_6_INGESTION_POLICY.md` §Ambient Weather cloud API | `CloudTimestampTests` |
| ALS-DAT-007 | Approved | If an observation timestamp is missing or invalid, then the system shall not substitute receipt time as its observation time. | `docs/PHASE3_ARCHITECTURE.md` decision D; `docs/PHASE2_6_INGESTION_POLICY.md` | `CloudTimestampTests`; `WeatherStoreTests` |
| ALS-DAT-008 | Approved | When a dated observation is older than retained evidence for the same field and source, the system shall not replace newer evidence. | `docs/PHASE3_ARCHITECTURE.md` decision D | `WeatherStoreTests`; `WeatherIntegrationTests` |
| ALS-DAT-009 | Approved | If equal-time observations conflict for a field, then the system shall retain explicit conflict evidence until a newer dated observation resolves ordering. | `docs/PHASE3_ARCHITECTURE.md` decision D | `WeatherStoreTests`; `WeatherIntegrationTests` |
| ALS-DAT-010 | Approved | The system shall retain independent local and cloud streams without automatic source preference or fallback. | `docs/PHASE3_ARCHITECTURE.md` decisions A and B | `WeatherStoreTests`; `RestApiTests` |
| ALS-DAT-011 | Approved | When a packet omits a field, the system shall preserve that field’s prior evidence and shall not renew its observation freshness. | `docs/PHASE3_ARCHITECTURE.md` §Field state and merge policy | `WeatherStoreTests` |
| ALS-DAT-012 | Approved | The system shall publish each successful observation atomically as an immutable station snapshot and committed change set. | `docs/PHASE3_ARCHITECTURE.md` decisions A and F | `IngestionAtomicityTests`; `WeatherIntegrationTests` |
| ALS-DAT-013 | Approved | When an observation candidate cannot be prepared or published, the system shall leave authoritative weather state unchanged. | `docs/PHASE3_ARCHITECTURE.md` decision F | `IngestionAtomicityTests` |
| ALS-DAT-014 | Approved | While reading one station response, the system shall use one immutable snapshot and one evaluation time for that response. | `docs/PHASE3_ARCHITECTURE.md` §Interfaces and publication | `RestApiTests`; `WeatherStoreTests` |
| ALS-DAT-015 | Approved | Where station bindings are explicit, the system shall apply their configured identity to matching source observations. | `docs/PHASE3_ARCHITECTURE.md` §Station identity | `WeatherStoreTests`; `RestApiTests` |
| ALS-DAT-016 | Approved | Where a MAC-less local sender is configured as a single sender, the system shall use its administrative station binding without imposing an IP identity rule. | `docs/PHASE3_ARCHITECTURE.md` §Network policy and station identity | `WeatherStoreTests`; `IntegrationConfigurationTests` |
| ALS-DAT-017 | Approved | While a station or metric identity limit is reached, the system shall enforce the configured bounded admission behavior. | `docs/PHASE3_ARCHITECTURE.md` §Resource budget; Phase 3 acceptance | `WeatherStoreTests`; controlled workload record |
| ALS-DAT-018 | Approved | When lightning fields are reported, the system shall keep strike event time, packet time, receipt time, count, distance and detector/battery reports semantically separate. | `AGENTS.md` §5; `docs/PHASE3_ARCHITECTURE.md` lightning section | `WeatherStoreTests`; `InfluxTests` |
| ALS-DAT-019 | Approved | If a lightning distance unit is not physically verified, then the system shall retain only the documented source-specific unit metadata and shall not claim verified kilometres. | `docs/PHASE3_ARCHITECTURE.md` lightning section; `docs/WS5000_CAPTURE.md` | `LightningDistanceTests`; `InfluxTests` |
| ALS-DAT-020 | Deferred | The system shall not claim fractional UV wire compatibility until source parsing and protocol behavior are separately approved and verified. | `docs/PHASE3_ARCHITECTURE.md` §Wire differences requiring care | Future source-specific tests and maintainer approval |

## REST, protocols and observability

| ID | Status | EARS requirement | Authoritative source | Verification |
|---|---|---|---|---|
| ALS-API-001 | Approved | Where REST API is enabled, the system shall expose the documented status, station, current and health routes. | `docs/REST_API.md` §§Discover and read a station, Station and status schemas | `RestApiTests` |
| ALS-API-002 | Approved | If REST API is disabled, then the system shall not expose its optional routes. | `AGENTS.md` §6; `docs/REST_API.md` | `RestApiTests`; `IntegrationConfigurationTests` |
| ALS-API-003 | Approved | When a REST weather or health request is made, the system shall require exactly one supported source value and shall not fall back to another source. | `docs/REST_API.md` §§Discover and read a station, HTTP results and errors | `RestApiTests` |
| ALS-API-004 | Approved | When a REST response contains unavailable or unknown values, the system shall represent them as unavailable/null and shall preserve valid numeric zero. | `docs/REST_API.md` current and health schemas | `RestApiTests` |
| ALS-API-005 | Approved | The system shall omit secrets, raw requests, transport credentials and private binding details from REST responses. | `docs/REST_API.md` security and schemas; `docs/PHASE2_3_SECURITY.md` | `RestApiTests`; credential exposure probes |
| ALS-API-006 | Proposed | Before public release, the system shall provide the planned lightweight current snapshot shape specified by `docs/REST_API.md` §Phase 9 lightweight snapshot. | `docs/REST_API.md` §Phase 9 lightweight snapshot; `ROADMAP.md` Phase 9 | Future REST schema and regression review; not current API contract |
| ALS-API-007 | Approved | Where Prometheus metrics are enabled, the system shall preserve established metric names, labels and packet-based compatibility behavior. | `AGENTS.md` §§10; `docs/PHASE3_ARCHITECTURE.md` decision E; `docs/RUNTIME_BASELINE.md` | `IngestionEndpointTests`; metrics regression tests |
| ALS-API-008 | Approved | If Prometheus metrics are disabled, then the system shall not expose the scrape endpoint or require metric collection for core ingestion. | `AGENTS.md` §6; `docs/PHASE4_COMPLETION.md` | `IntegrationConfigurationTests`; `WeatherIntegrationTests` |
| ALS-API-009 | Approved | If optional telemetry initialization or delivery fails, then the system shall keep weather ingestion and safety evaluation independent of that failure. | `AGENTS.md` §§6, 8; `docs/PHASE3_ARCHITECTURE.md` decision F | `SafetyTests`; `ApplicationHostIntegrationTests`; credential probes |
| ALS-API-010 | Approved | Where ASP.NET, process or integration telemetry is enabled, the system shall avoid collecting secrets and sensitive request data. | `docs/PHASE2_3_SECURITY.md`; `docs/PHASE2_8_CREDENTIAL_RESULTS.md` | Credential exposure probes; privacy tests |

## ASCOM Alpaca

| ID | Status | EARS requirement | Authoritative source | Verification |
|---|---|---|---|---|
| ALS-ALP-001 | Approved | Where ObservingConditions is enabled with a valid station/source binding and device identity, the system shall expose an independent ASCOM Alpaca ObservingConditions device. | `AGENTS.md` §7; `docs/PHASE6_COMPLETION.md` | `AlpacaTests`; official ConformU record |
| ALS-ALP-002 | Approved | Where SafetyMonitor is enabled, the system shall register it independently from ObservingConditions. | `AGENTS.md` §§6–8; `docs/PHASE7_ARCHITECTURE.md` §Configuration and admission | `AlpacaTests`; `SafetyContinuityTests` |
| ALS-ALP-003 | Approved | If an Alpaca device is disabled or its registration configuration is invalid, then the system shall not expose that device’s routes or start its unnecessary discovery service. | `docs/PHASE6_COMPLETION.md`; `docs/PHASE7_ARCHITECTURE.md` | `AlpacaTests`; `IntegrationConfigurationTests` |
| ALS-ALP-004 | Approved | When an Alpaca property has no supported measurement, the system shall return the specification-defined unsupported-property response. | `AGENTS.md` §7; `docs/ALPACA.md` | `AlpacaWeatherTests`; ConformU |
| ALS-ALP-005 | Approved | When Alpaca discovery or UDP service fails, the system shall leave HTTP ingestion and other enabled services available. | `docs/PHASE6_COMPLETION.md`; `docs/PHASE7_ARCHITECTURE.md` §Interfaces | `AlpacaTests` |
| ALS-ALP-006 | Approved | The system shall not require Windows COM components on the ALS server. | `AGENTS.md` §7; `docs/ALPACA.md` | Cross-platform build/publish; source and dependency review |
| ALS-ALP-007 | Approved | The system shall follow the recorded ASCOM Alpaca API version and conformance expectations for each implemented device. | `docs/ALPACA.md` §Specification baseline; `docs/PHASE6_COMPLETION.md` | Official ConformU evidence; NINA interoperability evidence |

## Safety

| ID | Status | EARS requirement | Authoritative source | Verification |
|---|---|---|---|---|
| ALS-SAF-001 | Approved | While SafetyMonitor is enabled and safe state has not been positively established, the system shall report unsafe. | `AGENTS.md` §8; `docs/PHASE7_ARCHITECTURE.md` §Safety claim and scope | `SafetyTests`; `SafetyReplayTests` |
| ALS-SAF-002 | Approved | If required sensor evidence is missing, invalid, conflicted, stale or not trusted for timing, then the system shall withhold a safe decision. | `AGENTS.md` §8; `docs/PHASE7_ARCHITECTURE.md` §Evidence gate | `SafetyTests`; `SafetyReplayTests`; `SafetyContinuityTests` |
| ALS-SAF-003 | Approved | If safety configuration is invalid or evaluation fails, then the system shall report unsafe with a machine-readable reason. | `AGENTS.md` §8; `docs/PHASE7_ARCHITECTURE.md` §Read barrier and fault handling | `SafetyTests`; `RestApiTests` |
| ALS-SAF-004 | Approved | When weather rules are configured, the system shall evaluate their approved thresholds, hysteresis and sustained recovery requirements deterministically. | `docs/PHASE7_ARCHITECTURE.md` §§Rule definitions, Holds and recovery | `SafetyReplayTests`; `SafetyTests` |
| ALS-SAF-005 | Approved | When a safety hold applies, the system shall preserve that hold across restart using the approved durable reservation protocol. | `AGENTS.md` §8; `docs/PHASE7_ARCHITECTURE.md` §Persistent safety holds | `SafetyStorageTests`; `SafetyTests` |
| ALS-SAF-006 | Approved | If worker publication, storage or evidence ordering is uncertain, then the system shall revoke or withhold permission rather than publish safe. | `docs/PHASE7_ARCHITECTURE.md` §§Transient protection, Persistent safety holds | `SafetyContinuityTests`; `SafetyStorageTests` |
| ALS-SAF-007 | Approved | If optional telemetry, notification or archival delivery fails, then the system shall not change the safety decision because of that failure. | `AGENTS.md` §8; `docs/PHASE7_ARCHITECTURE.md` §Safety claim and scope | `SafetyTests.DeliveryCannotChangeHoldsOrRecovery`; failure-injection tests |
| ALS-SAF-008 | Approved | The system shall keep lightning protection unavailable until its physical prerequisites and separate Phase 7B approval are satisfied. | `AGENTS.md` §§7–8; `ROADMAP.md` Phase 7B; `docs/PHASE7_ARCHITECTURE.md` | `SafetyTests`; configuration rejection; physical approval remains open |
| ALS-SAF-009 | Approved | The system shall not claim that ALS alone guarantees observatory safety. | `AGENTS.md` §8; `docs/SAFETY_MONITOR.md` | Documentation review; deployment hazard analysis |
| ALS-SAF-010 | Proposed | Where a future lightning safety rule is proposed, the system shall require verified detector semantics, physical transitions, loss/reset behavior and maintainer approval before implementation. | `docs/PHASE7_ARCHITECTURE.md` §Phase 7B; `ROADMAP.md` Phase 7B | Physical qualification and approved change review |

## InfluxDB and optional integrations

| ID | Status | EARS requirement | Authoritative source | Verification |
|---|---|---|---|---|
| ALS-INT-001 | Approved | Where InfluxDB is enabled with valid settings and a protected token file, the system shall archive committed weather changes using the documented v2 line protocol schema. | `docs/INFLUXDB.md`; `docs/PHASE8_ARCHITECTURE.md` | `InfluxTests`; hosted container regression; accepted Phase 8 records |
| ALS-INT-002 | Approved | The system shall preserve local/cloud source identity, documented field units and observation timestamps in InfluxDB points. | `docs/INFLUXDB.md` §Schema | `InfluxTests`; isolated readback record |
| ALS-INT-003 | Approved | While InfluxDB delivery is unavailable, the system shall keep its queue bounded and core ingestion independent, and shall apply the documented retry, drop and health behavior. | `AGENTS.md` §§6, 9; `docs/INFLUXDB.md` §Delivery and diagnostics | `InfluxTests`; `ApplicationHostIntegrationTests`; outage exercise |
| ALS-INT-004 | Approved | If InfluxDB is disabled, then the system shall not require its credentials, create its writer worker or establish its outbound connection. | `AGENTS.md` §6; `docs/PHASE8_ARCHITECTURE.md` | `InfluxTests`; `IntegrationConfigurationTests` |
| ALS-INT-005 | Approved | Where Prometheus, REST, cloud, Alpaca or InfluxDB is optional, the system shall configure and fail each integration independently. | `AGENTS.md` §6; `docs/PHASE4_COMPLETION.md` | `IntegrationConfigurationTests`; integration-specific test suites |
| ALS-INT-006 | Approved | The system shall keep the core weather receiver available independently of the optional REST API switch. | `AGENTS.md` §6; `docs/PHASE4_COMPLETION.md` | `IntegrationConfigurationTests`; `IngestionEndpointTests` |
| ALS-INT-007 | Approved | When InfluxDB receives reported lightning telemetry, the system shall archive only the documented reported event/count/battery fields without inferring detector health or new events. | `docs/PHASE8B_PLAN.md` | `InfluxTests`; Phase 8B isolated readback |

## Configuration, network and security

| ID | Status | EARS requirement | Authoritative source | Verification |
|---|---|---|---|---|
| ALS-CFG-001 | Approved | The system shall preserve established configuration defaults and explicit user settings unless an approved migration changes them. | `AGENTS.md` §§4, 6; `docs/PHASE4_COMPLETION.md` | `IntegrationConfigurationTests`; config reference review |
| ALS-CFG-002 | Approved | When configuration is supplied from file, environment and command line, the system shall apply command-line, then environment, then file precedence. | `docs/configuration/index.md` | `IntegrationConfigurationTests` |
| ALS-CFG-003 | Approved | If startup configuration is invalid, then the system shall fail with fixed sanitized diagnostics that do not echo supplied secret values. | `docs/PHASE2_3_SECURITY.md`; `docs/PHASE2_8_CREDENTIAL_RESULTS.md` | `IntegrationConfigurationTests`; credential probes |
| ALS-NET-001 | Approved | The system shall not impose source or destination IP, subnet or VLAN restrictions in application behavior or distributed service defaults. | `AGENTS.md` §2 Network policy; `docs/PHASE3_ARCHITECTURE.md` | Configuration/source review; deployment-neutrality test review |
| ALS-NET-002 | Approved | The system shall keep listeners, ports and integration endpoints configurable and shall not hardcode deployment-specific addresses. | `AGENTS.md` §2 Network policy | Configuration review; `IntegrationConfigurationTests` |
| ALS-NET-003 | Approved | The system shall document that the shared HTTP listener is unauthenticated and recommend against public Internet exposure. | `AGENTS.md` §2; `docs/REST_API.md`; `docs/ALPACA.md` | Documentation review |
| ALS-SEC-001 | Approved | The system shall not commit credentials, API keys, passkeys, live configurations, captures, logs, backups or commissioning evidence. | `AGENTS.md` §9; `docs/PRIVACY_AUDIT.md`; `docs/RELEASE_REVIEW.md` | Privacy checks; staged privacy scan; manual release review |
| ALS-SEC-002 | Approved | When credentials are needed, the system shall protect them using the approved credential-file or platform-specific mechanism and shall not expose them in diagnostics or telemetry. | `AGENTS.md` §§9, 13; `docs/INFLUXDB.md`; `docs/PHASE2_3_SECURITY.md` | `CredentialTests`; credential exposure probes |
| ALS-SEC-003 | Approved | If an outbound request is redirected, then the system shall not follow the redirect or forward credentials to a secondary destination. | `docs/INDEPENDENT_AUDIT_REMEDIATION.md` finding 2.1; `docs/PHASE2_8_CREDENTIAL_RESULTS.md` | Credential exposure probes |
| ALS-SEC-004 | Approved | The system shall apply least privilege, bounded timeouts, queues, retries and resource consumption to services it controls. | `AGENTS.md` §§6, 9; `docs/PHASE3_ARCHITECTURE.md`; `docs/INFLUXDB.md` | Reliability, safety-storage and Influx saturation tests; container policy |
| ALS-SEC-005 | Approved | The system shall keep local weather collection independent of release checks and optional Internet services. | `AGENTS.md` §§2, 9; `docs/PHASE2_4_RELIABILITY.md` | `ApplicationHostIntegrationTests`; offline startup tests |
| ALS-SEC-006 | Approved | When a privacy scan finds a suspect repository location, the system shall report locations privately and shall not print suspect values. | `AGENTS.md` §9 Repository privacy | `tools/test_privacy_check.py`; privacy-check review |

## Reliability, lifecycle, deployment and maintenance

| ID | Status | EARS requirement | Authoritative source | Verification |
|---|---|---|---|---|
| ALS-REL-001 | Approved | If an optional integration fails, then the system shall keep weather ingestion and other integrations operating where their dependencies permit. | `AGENTS.md` §6; `docs/PHASE3_ARCHITECTURE.md` decision F | Integration failure suites; `ApplicationHostIntegrationTests` |
| ALS-REL-002 | Approved | When a host is stopping, the system shall propagate cancellation to hosted workers and active outbound operations and shall complete within configured shutdown bounds. | `AGENTS.md` §10; `docs/TESTING.md` Phase 9.3 record | `ApplicationHostIntegrationTests`; `ReliabilityTests` |
| ALS-REL-003 | Approved | While a worker is waiting, retrying or processing an integration response, the system shall not block unrelated local ingestion. | `docs/PHASE3_ARCHITECTURE.md` decisions A and F; `docs/PHASE8_ARCHITECTURE.md` | `ApplicationHostIntegrationTests`; outage exercise |
| ALS-REL-004 | Approved | The system shall bound station, stream, metric identity, safety feed and integration queue growth according to approved limits. | `docs/PHASE3_ARCHITECTURE.md` resource budget; `docs/PHASE7_ARCHITECTURE.md`; `docs/INFLUXDB.md` | Bounded workload tests; `InfluxTests`; safety burst tests |
| ALS-REL-005 | Approved | The system shall not claim an endurance or platform capacity guarantee from a short controlled workload. | `docs/PHASE3_COMPLETION.md`; `docs/PHASE8_COMPLETION.md`; `ROADMAP.md` | Review of qualification claims |
| ALS-DEP-001 | Approved | The system shall target .NET 10 and support Windows x64, Linux x64 and Linux ARM64, subject to the qualification status recorded for each target. | `AGENTS.md` §3; `docs/PHASE1_MODERNIZATION.md` | Hosted build/publish matrix; target-specific deployment qualification |
| ALS-DEP-002 | Approved | Where Docker packaging is built, the system shall include every required production source, project and lock file in the Docker context and shall exclude unreviewed repository files. | `AGENTS.md` §13; `docs/RELEASE_REVIEW.md`; `.dockerignore`; `docker/Dockerfile` | Container build on AMD64/ARM64; allowlist review; PR Check #33 record |
| ALS-DEP-003 | Approved | Where a container runs ALS, the system shall use the reviewed non-root runtime identity and documented persistent data/output paths. | `docs/PHASE2_7_2_DOCKER_REVIEW.md`; `docs/RELEASE_REVIEW.md` | Container regression and security jobs |
| ALS-DEP-004 | Approved | The system shall support native installations and Docker deployments without imposing deployment-specific network policy. | `AGENTS.md` §§2–3; `docs/install/source.md`; `docs/install/docker.md` | Build and container regression; documentation review |
| ALS-MNT-001 | Approved | The system shall preserve the GPL version 3 license and applicable upstream copyright and attribution. | `AGENTS.md` §14; `CONTRIBUTING.md`; `LICENSE` | License-file and dependency review |
| ALS-MNT-002 | Approved | When a dependency is added or updated, the system shall review compatibility, security advisories, licensing and locked restore behavior. | `AGENTS.md` §§9–10; `docs/DEPENDENCY_MAINTENANCE.md` | Locked restore; vulnerability scan; license review |
| ALS-MNT-003 | Approved | When production source is added, moved or renamed, the system shall require maintainers to check the Docker context allowlist for the corresponding source and required build inputs. | `AGENTS.md` (this baseline); PR Check #32/#33 correction history | `git diff --check`; allowlist check; container build |

## Release and documentation

| ID | Status | EARS requirement | Authoritative source | Verification |
|---|---|---|---|---|
| ALS-RELZ-001 | Approved | Before public release, the system shall require the release candidate to pass the complete unfiltered NUnit suite from a clean isolated copy of the exact intended source state. | `AGENTS.md` §11; `docs/TESTING.md` | Full solution restore/build/test and source manifest |
| ALS-RELZ-002 | Approved | When automated release packaging runs, the system shall use the reviewed changelog section for the selected version and fail when that section is missing, duplicate or empty. | `CHANGELOG.md` §Changelog Maintenance; `docs/INDEPENDENT_AUDIT_REMEDIATION.md` finding 1.5 | `tools/extract_release_notes.py` tests; nonpublishing release dry run |
| ALS-RELZ-003 | Approved | The system shall not publish an image, release, tag or production change without explicit maintainer authorization. | `AGENTS.md` §12; `docs/RELEASE_REVIEW.md` | Workflow configuration and maintainer release checklist |
| ALS-RELZ-004 | Approved | Before final production qualification, the system shall require maintainer review of dependency findings, privacy findings, image/layer evidence, platform evidence and remaining operational risks. | `AGENTS.md` §§9, 11; `docs/RELEASE_REVIEW.md`; `ROADMAP.md` Phases 9.4–9.5 | Release review evidence and maintainer disposition |
| ALS-DOC-001 | Approved | When approved behavior changes, the system shall update documentation to state configuration, defaults, compatibility impact, verification evidence and remaining limitations. | `AGENTS.md` §13; `CONTRIBUTING.md` | Documentation review; links/reference validation |
| ALS-DOC-002 | Approved | The system shall document whether behavior is implemented, tested, experimental, planned, unsupported or deferred. | `AGENTS.md` §§13, 15; `README.md`; `docs/RELEASE_REVIEW.md` | Documentation review |

## Proposed and future-version requirements

| ID | Status | EARS requirement | Authoritative source | Verification |
|---|---|---|---|---|
| ALS-FUT-001 | Proposed | Before a public v1 release, the system shall implement and verify the Phase 9 lightweight REST snapshot contract. | `docs/REST_API.md` §Phase 9 lightweight snapshot; `ROADMAP.md` | Future implementation tests and maintainer approval |
| ALS-FUT-002 | Proposed | Before release, the maintainer shall decide whether optional application telemetry export to InfluxDB is in scope; until then, the system shall not implement it from this proposal. | `ROADMAP.md` §Version 1.1 optional application telemetry | Maintainer decision; no implementation authorized |
| ALS-FUT-003 | Deferred | The system shall not claim complete Ambient Weather cloud alias and payload-shape compatibility until the dedicated post-v1 review is completed. | `AGENTS.md` §§4, 9; `docs/INDEPENDENT_AUDIT_REMEDIATION.md` finding 3.6; `docs/UPSTREAM_ISSUE_REVIEW.md` | Sanitized payload characterization after approved scheduling |
| ALS-FUT-004 | Deferred | The system shall not change the new-installation factory ingestion path until target firmware path and query-delimiter behavior are verified. | `AGENTS.md` §4; `ROADMAP.md` Phase 4; `docs/PHASE4_COMPLETION.md` | Target firmware manual/packet verification and maintainer approval |
| ALS-FUT-005 | Deferred | The system shall not claim lightning safety protection until Phase 7B’s physical reporting, units, loss and reset gates are accepted. | `AGENTS.md` §§4, 7–8; `ROADMAP.md` Phase 7B | Physical sensor qualification and separate safety approval |
| ALS-FUT-006 | Deferred | The system shall not claim native ARM64 runtime or Raspberry Pi endurance qualification from cross-publish or x64 workload evidence. | `AGENTS.md` §§3, 11; `ROADMAP.md` Phases 1 and 9 | Native hardware execution and sustained-load record |

## Unresolved decisions and traceability gaps

1. **Conflicting timestamps and inherited behavior.** Older Phase 0/initial-audit documents describe observed behavior and defects; Phase 2 policies and later approved architecture supersede those statements where explicit. The repository does not yet provide one signed supersession index for every historical statement. Requirements above cite the later policy where authority is clear; maintainers should resolve any unlisted conflict before changing behavior.
2. **Sensor semantics.** Local `WindGustMph_Interval`, rain windows, some aliases, PM sensor identity and fractional UV wire handling remain explicitly unverified or source-specific. Do not infer units, aliases or channel pairing from names. `docs/PHASE3_ARCHITECTURE.md` contains the detailed inventory and must be consulted for field-level decisions.
3. **Factory route.** The documented `/data/report/` manual path is not the verified target-firmware factory default. The query delimiter and default change remain open.
4. **Safety timing and policy.** Safety defaults are architectural, but no operational thresholds are universally approved. The illustrative roof policy is not a project default. Host, disk, clock, client and physical observatory failure responses require site-specific qualification.
5. **Performance acceptance.** Existing station, queue and worker limits are measurable software bounds. The project has no general latency SLO, supported station-rate envelope or Raspberry Pi sustained endurance threshold accepted as a production guarantee.
6. **Host lifecycle acceptance.** The repository specifies service isolation and cancellation behavior and Phase 9.3 qualifies selected actual-host scenarios, but no broader startup-order, startup-latency or all-request shutdown latency target is approved. The local integration tests do not establish a universal deployment timing guarantee.
7. **Security and authorization.** The listener remains unauthenticated for compatibility. No general authentication, authorization, TLS or throttling policy is approved. Reachable clients can submit data and interact with enabled services; deployment controls remain administrator-owned.
8. **Cloud compatibility.** Dedicated Ambient Weather payload-shape/alias review is explicitly deferred until after v1. Existing fixtures do not establish all cloud station/sensor behavior.
9. **Release qualification.** Local software and hosted CI evidence do not close physical hardware, native ARM runtime, endurance, storage/power-loss, NINA loss-response, hosted Pages, dependency advisory, CodeQL, branch-protection or release-candidate layer/privacy review gates.
10. **PR Check #33 evidence.** The successful hosted result is recorded from the maintainer’s instruction. The local archive contains PR Check #32, not #33; job artifacts were not independently inspected in this workspace.
11. **Potential missing context.** The consolidated baseline reviewed root governance and roadmap files, every `docs/*.md`, configuration/install guidance, phase architecture/completion records, changelog, testing/security/dependency/release documentation, and relevant recent Git history. Personal commissioning sources and the unrelated untracked code review report were not treated as authoritative requirements.

## Maintenance rules

Review this document before implementation. Maintain requirement text, source links and verification links when an approved behavior changes. Obtain maintainer approval before changing an established requirement. Preserve IDs when wording or verification changes; mark retired IDs as retired rather than reusing them. Add new IDs only for new approved requirements. Keep proposals, deferrals and unresolved decisions outside the approved requirement set until authority is explicit.
