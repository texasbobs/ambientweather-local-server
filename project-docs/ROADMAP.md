# ALS Development Roadmap

## Project Objective

Revive Ambient Weather Local Server as a modern, reliable, general-purpose weather server with independently configurable integrations.

## Phase 0: Establish Baseline

- [x] Fork the original repository.
- [x] Complete initial source code audit.
- [x] Establish project development instructions.
- [x] Reproduce the original .NET 6 build.
- [x] Execute existing automated tests (16 passed on Linux, Windows execution blocked).
- [x] Document existing configuration and behavior.
- [x] Record existing Prometheus metric names and labels.
- [x] Identify dependency vulnerabilities in the restored solution.
- [x] Capture sanitized Ambient Weather WS-5000 packets and replay them against the original API.

See [Phase 0 completion and limitations](PHASE0_COMPLETION.md) and [WS-5000 observations](WS5000_CAPTURE.md).

## Phase 1: Platform Modernization

- [x] Retarget all five projects to .NET 10 LTS. The separate WebUI lacked required contracts and was retired in Phase 9.4.
- [x] Modernize NuGet dependencies and audit the resolved project graphs.
- [x] Target .NET 10 in the PR build and test workflow. Hosted execution remains unverified.
- [x] Pin Docker SDK and runtime to reviewed .NET 10 servicing manifests with AMD64/ARM64 support; add locked restore and non-publishing SBOM/scanning CI. GHCR is the intended future container registry; publication remains disabled pending hosted validation and separate release approval.
- [x] Remove unused dependencies and replace the deprecated Jaeger exporter.
- [x] Remove the external release lookup from the startup path (Phase 2.4).
- [x] Validate Windows x64 solution build and API publish. Application Control blocked runtime verification.
- [x] Validate Linux x64 solution build, tests, API publish and runtime replay.
- [x] Validate Linux ARM64 cross-publish and ELF architecture. Hardware execution is pending.

See [Phase 1 modernization](PHASE1_MODERNIZATION.md) for dependency versions, the tracing transport change, verification evidence and open limitations. These checks do not establish deployment readiness.

## Phase 2: Core Reliability and Security

- [x] Phase 2.1 — Lightning distance parsing. [Regression results](PHASE2_1_LIGHTNING.md)
- [x] Phase 2.2 — Soil moisture channel defect. [Regression results](PHASE2_2_SOIL_MOISTURE.md)
- [x] Phase 2.3 — Credential exposure protection. [Security checks and limitations](PHASE2_3_SECURITY.md)
- [x] Phase 2.4 — Offline startup and polling reliability. [Implementation and regression results](PHASE2_4_RELIABILITY.md)
- [x] Phase 2.5 — Measurement and timestamp classification helpers. Phase 2.6 integrated field validation and serialized metric application. [Policy](PHASE2_5_VALIDATION_POLICY.md), [results](PHASE2_5_VALIDATION.md).
- [x] Phase 2.6 — Field-level measurement and timestamp validation, duplicate query rejection, prepared Prometheus packet updates, and serialized ALS metric writers. Prometheus scrapes are not transactionally synchronized, and unexpected apply failures are not rolled back. Cloud `dateutc` is consumed as UTC Unix milliseconds; the separate ISO `date` field is not an implicit fallback. [Policy and implementation results](PHASE2_6_INGESTION.md).
- [x] Phase 2.7 — Complete upstream issue and pull request investigation. [Inventory and remediation decisions](UPSTREAM_ISSUE_REVIEW.md). Cloud issues #29/#43 and MAC fallback issue #23 remain unresolved; the dedicated compatibility review is scheduled after public preview and before stable v1.0.0 and is not claimed as completed evidence. Docker issue #41's static configuration-path and permission findings are remediated; read-only mounts, persistent volumes and shutdown still require the hosted container regression run. See [Phase 2.7.2 review](PHASE2_7_2_DOCKER_REVIEW.md).
- [x] Phase 2.8 — Final regression and security review. [Phase 2 results and remaining limits](PHASE2_COMPLETION.md).
- [ ] Update public and internal documentation alongside implementation throughout every remaining phase. Clearly distinguish implemented, tested, experimental, planned and unsupported functionality. Do not advertise compatibility before it is verified.

## Phase 3: Weather Data Architecture

- [x] Approve [Phase 3 architecture and decisions A–F](PHASE3_ARCHITECTURE.md).
- [x] Inventory all 155 measurement, event and status slots, including the 64 unmapped properties. Preserve UV wire contracts while supporting fractional normalized UV.
- [x] Establish a normalized weather data model and immutable authoritative weather snapshots.
- [x] Publish authoritative snapshots atomically and provide consistent snapshot reads to downstream integrations.
- [x] Expose an immutable committed change set for each successful publication, paired with its snapshot version. Leave queues and delivery infrastructure to future integrations.
- [x] Track validity and freshness per measurement using independent observation, event and receipt times. Use the approved display defaults of 180 seconds locally and three poll intervals plus 60 seconds for cloud. Exclude ClockSkew observations from trusted safety evidence.
- [x] Prevent out-of-order observations from overwriting newer authoritative measurements.
- [x] Test that failed snapshot preparation cannot partially modify authoritative weather state.
- [x] Implement sensor health and availability tracking.
- [x] Handle invalid and missing measurements.
- [x] Handle duplicate and out-of-order observations.
- [x] Maintain independent local and cloud data sources.
- [x] Support explicit single-sender local binding for MAC-less installations as administrative identity only. Preserve the provisional unbound behavior.
- [x] Verify WS-5000 compatibility and lightning reporting with captured fixtures and synthetic cases. Record documented distance units as source-specific metadata (local km, cloud miles). Physical transitions and live cloud access are not required for Phase 3.
- [x] Automate concurrency, resource bounds and short controlled workload checks. Enforce approved station limits (16 default, 64 maximum), two streams per station, 64-character identifiers and Prometheus identity tuple limits (64 default, 256 maximum).
- [x] Preserve existing Prometheus functionality and its disabled default. Keep explicit opt-in configurations working.

See [Phase 3 completion, configuration and verification](PHASE3_COMPLETION.md). Accepted by the maintainer.

## Phase 4: Integration Configuration

Preserve the original ALS defaults. Prometheus remains disabled unless explicitly enabled through Observability:Metrics:Enabled. The example configuration opts in. Local ingestion remains independent of the scrape endpoint.

- [x] Bind independent integration switches. Report unimplemented services as inactive until their respective phases.
- [x] Verify the documented WS-5000 path and support it as a configurable route alongside the existing ALS route.
- [ ] Confirm the factory path and query delimiter on the target WS-5000 firmware before changing the default. The manual shows `/data/report/`. Existing captures use the manually configured legacy path.
- [x] Support ingestion path overrides by command-line flag, configuration file and environment variable while preserving all other defaults.
- [x] Preserve backward compatibility with existing configuration.
- [x] Implement integration-specific configuration validation.
- [x] Isolate optional integration failures.
- [x] Document configuration options and defaults.

**The maintainer accepted the Phase 4 software implementation.** See [Phase 4 implementation and verification](PHASE4_COMPLETION.md) and the [configuration examples](../user-documentation/configuration/json.md#local-ingestion-and-integrations).

## Phase 5: REST API

- [x] Implement an optional, versioned REST API.
- [x] Expose all available weather measurements.
- [x] Expose observation timestamps and data freshness.
- [x] Expose station and sensor health.
- [x] Expose lightning detector information.
- [x] Report safety evaluation as unavailable pending Phase 7.
- [x] Prevent exposure of credentials and secrets.
- [x] Document API endpoints and response schemas.
- [x] Add automated API tests.

See the [REST API v1 reference](REST_API.md) and [Phase 5 implementation and verification](PHASE5_COMPLETION.md). Accepted by the maintainer.

## Phase 6: ASCOM Alpaca ObservingConditions

- [x] Implement Alpaca discovery.
- [x] Implement Alpaca management endpoints.
- [x] Implement ObservingConditions device.
- [x] Implement ASCOM measurement conversions.
- [x] Implement sensor descriptions and update times.
- [x] Implement averaging and unsupported-property behavior.
- [x] Validate ASCOM conformance.
- [x] Validate NINA interoperability with the installed weather adapter.

See the [ObservingConditions reference](ALPACA.md) and [Phase 6 verification report](PHASE6_COMPLETION.md). NINA GUI selection and physical LAN discovery remain unverified. Accepted by the maintainer.

## Phase 7A: ASCOM Alpaca SafetyMonitor without lightning

See the [architecture](PHASE7_ARCHITECTURE.md), [configuration and commissioning guide](SAFETY_MONITOR.md) and [software results](PHASE7A_COMPLETION.md). Operational policy is site-configured. Integrity protections remain mandatory.

- [x] Expose matched outdoor Magnus dew point and provenance through REST, ObservingConditions and safety evaluation.
- [x] Count repeated native gust exceedances within a configurable rolling window and support optional immediate severe trips.
- [x] Recover UDP discovery and verify concurrent device connections.
- [x] Implement configurable safety evaluation.
- [x] Implement required sensor validation.
- [x] Implement stale-data protection.
- [x] Implement wind and gust thresholds.
- [x] Implement rain detection rules.
- [x] Implement humidity and dew point spread rules.
- [x] Implement configurable hysteresis and recovery periods.
- [x] Implement persistent safety holds.
- [x] Implement and locally qualify the approved safety progress, delivery, persistence and backlog decisions in `ALS-SAF-024`, `ALS-SAF-026`, `ALS-SAF-027` and `ALS-SAF-029`. The fixed synthetic 64-entry backlog drained in 11.3 ms against the 5,000 ms software target; physical Raspberry Pi and external-client commissioning are deferred, physical storage hardware certification is outside ALS application scope, and the seven-day production endurance requirement remains unchanged.
- [x] Implement machine-readable safety reasons.
- [x] Implement Alpaca SafetyMonitor device.
- [x] Exercise application software fault injection, independent reference replay and Alpaca conformance. This Phase 7 evidence is separate from the removed ambiguous Phase 8 checkpoint and does not establish physical power-loss or infrastructure qualification.
- [x] Characterize [NINA adapter failure and reconnection behavior](PHASE7A_ALPACA_VERIFICATION.md).
  - The adapter returned cached true during faults. Effective NINA safety status remains unverified until Phase 9. Unattended operation remains unapproved.
- [x] Maintainer accepted Phase 7A software at `14d8b7e`. Deployment and unattended operation remain separate decisions.

## Phase 7B: Lightning protection (deferred until after public preview)

- [ ] After public preview, physically verify detector reporting, units, loss and reset behavior and obtain approval before implementation.
- [ ] After physical qualification and separate approval, implement and validate lightning protection. It remains unavailable and unqualified during public preview.

## Phase 8: InfluxDB Integration

- [x] Obtain approval for the [Phase 8 architecture and preview plan](PHASE8_ARCHITECTURE.md). Phase 7B remains independently gated.
- [x] Implement independent, disabled-by-default InfluxDB configuration, protected credentials and the approved write protocol.
- [x] Map committed changes to documented fields and units, preserving observation times and separate local and cloud series.
- [x] Implement bounded asynchronous batching, retries, overload handling and outage recovery.
- [x] Expose integration health and failure metrics. Verify ingestion and safety isolation under faults and saturation.
- [x] Run clean regression, simulated outage and [live write acceptance](PHASE8_COMPLETION.md). Document [configuration and schema](INFLUXDB.md).
- [x] Phase 8 accepted. The maintainer independently verified all 42 expected rows in Data Explorer and approved the schema unchanged.

## Phase 8A: Early development preview on Linux x64

Approved as a temporary supervised deployment. Seven days of endurance monitoring can run alongside further development. This supervised preview leaves all Phase 9 production requirements open.

- [x] Hosted application distribution execution passed for Windows x64, Linux x64, Linux ARM64, Docker AMD64 and Docker ARM64 on develop revision `5d7c1e25d7a9a366d805adcdf4dfd0fd245964fc`, as confirmed by the maintainer. The exact tagged release artifact, download/provenance/checksum, and its version-specific compatibility review remain required before public release. See [`project-docs/PHASE9_DISTRIBUTION_QUALIFICATION.md`](PHASE9_DISTRIBUTION_QUALIFICATION.md). Service registration and deployment management are administrator responsibilities.
- [ ] Verify restricted configuration and credential access, persistent safety-state compatibility and preservation of fail-unsafe restart obligations. Required configuration changes and migration instructions must appear in the release notes; do not add automatic migration.
- [ ] Validate live WS-5000 ingestion without interrupting existing packet capture. Check remote InfluxDB and Grafana.
- [ ] After public preview, qualify external safety-client communication-loss and reconnection behavior and unattended automation commissioning. This deferral blocks unattended safety automation. The client-agnostic responsibility boundary is documented in [`project-docs/SAFETY_MONITOR.md`](SAFETY_MONITOR.md); NINA probe results remain historical client-specific evidence.
- [ ] Complete extended resource checks. Record continuous operation, resource trends, data gaps and recovery evidence against the [preview criteria](PHASE8_ARCHITECTURE.md#phase-8a-supervised-development-preview).

## Phase 8B: Lightning telemetry archival in InfluxDB

- [x] Approve the [Phase 8B implementation plan](PHASE8B_PLAN.md).
- [x] Archive reported daily count, documented source-specific distance, last strike UTC milliseconds and raw detector battery code. Preserve zeros and repeated reports at observation time without inferring events or health.
- [x] Preserve existing fields, bounded asynchronous delivery and failure isolation. Verify schema compatibility, timing and missing data in regression tests and isolated readback.
- [x] Document the archive semantics and confirm lightning protection remains unavailable pending Phase 7B qualification.
- [x] Phase 8B production deployment accepted at `66d9957`. Independent readback confirmed 10 rows, both new fields, zeros and continued existing weather archival. The 230 values were not exhaustively compared. No backfill.
- [ ] After public preview, verify natural strike timestamp and distance and qualify detector availability and battery reporting. No lightning safety behavior is claimed as qualified.
- [ ] After public preview, complete Phase 7B lightning safety qualification before any lightning safety implementation or enablement.
- [ ] After public preview, qualify external safety-client reconnection following ALS restart; unattended automation remains blocked until accepted.
- [x] Enable automatic ALS startup and accept one supervised VM reboot recovery. Exact reboot-to-first-observation timing was not captured.
- [x] Install and verify the persistent 60-second endurance sampler. Seven-day observation is running.
- [ ] Verify sampler persistence at the next authorized VM reboot and accept the seven-day endurance record.
- [ ] Keep public release blocked pending Docker image and layer inspection and disposition of historical privacy findings.

## Phase 9: Production Deployment

- [ ] After the public preview and before the stable v1.0.0 release, run the dedicated Ambient Weather Network compatibility review for upstream issues #29, #43, and #23. Verify cloud `info.location` string/object/null/missing forms, preserve unrelated deserialization failures, and exercise the device-MAC fallback against controlled cloud responses.

- [ ] Deferred until after public preview: validate physical Raspberry Pi 4 deployment and hardware behavior. Hosted native Linux ARM64 execution establishes application compatibility in that runner environment only.
- [ ] Deferred until after public preview: validate physical Raspberry Pi 5 deployment and hardware behavior. Hosted native Linux ARM64 execution establishes application compatibility in that runner environment only.
- [x] Keep deployment architecture, service registration, backups and rollback orchestration outside ALS application scope; administrators select and operate their deployment method.
- [x] Hosted native Docker AMD64 and ARM64 distribution/runtime qualification passed after `5d7c1e25d7a9a366d805adcdf4dfd0fd245964fc`; final release-candidate image/layer and security review remains a separate release gate.
- [ ] Deferred until after public preview: perform physical Raspberry Pi endurance and same-device performance qualification. This is not an application release gate.
- Physical power-loss testing and certification of storage hardware, power supplies and virtualization infrastructure are outside ALS application qualification and are not release gates. Preserve software durability and simulated storage-failure requirements.
- [ ] Deferred until after public preview: qualify external safety clients' communication-loss handling, timeout and reconnection, then commission unattended automation. This remains a blocker for unattended use, not a public-preview gate.
- [ ] Complete installation and configuration documentation.
- [x] Phase 9.1: Public Documentation and Onboarding. README, install, console setup, configuration and Docker guidance refreshed. Final link and release review remains under public release gates.
  - [ ] Modernize README.md for public distribution and new users with no prior ALS development context.
  - [ ] Publish supported platform and weather station compatibility matrix.
  - [ ] Create quick-start and installation guides.
  - [ ] Document native Windows, Linux, ARM64 Raspberry Pi and Docker deployment.
  - [ ] Document weather station custom server configuration.
  - [ ] Publish complete configuration reference with defaults and examples.
  - [ ] Document REST API endpoints and usage.
  - [ ] Document ASCOM Alpaca device configuration and discovery.
  - [ ] Provide NINA integration and observatory safety configuration examples.
  - [ ] Publish Prometheus, InfluxDB and Grafana integration guides.
  - [ ] Document security and network deployment guidance.
  - [ ] Add troubleshooting guidance and frequently asked questions.
  - [ ] Provide a migration guide for existing upstream ALS installations.
  - [ ] Publish contribution guidelines.
  - [ ] Preserve GPL-3.0 licensing and attribution to the original upstream project.
  - [ ] Review existing documentation for obsolete instructions, broken links and inconsistencies before the first public release.
  - [ ] Keep internal development reports separate from end-user documentation.
- [x] Phase 9.2: Contribution Governance and Pull Request Validation. Infrastructure accepted; hosted push checks passed and repository settings were configured. Remaining verification and release gates are listed below.
  - [x] Pin the .NET 10 SDK/runtime servicing manifests for AMD64 and ARM64, replace the stale application image Compose reference with a local build, add three-RID NuGet lockfiles/locked restores, and remove the obsolete profiling dependency and unnecessary OS packages.
  - [x] Add per-architecture non-publishing container regression, CycloneDX SBOM and Trivy vulnerability/secret scan jobs. No findings are ignored; local image execution remains unavailable in this environment.
  - [x] Accept Priority 1 functional qualification from PR Check #15. Windows and Ubuntu each passed 374 tests, Linux ARM64 published successfully and both container architectures passed 17 checks each. The security scans failed on both architectures.
  - [x] Remove the unused build-time OpenAPI generator from the API and test dependency graphs while retaining the three runtime Swashbuckle components at 10.3.1. See [dependency maintenance](DEPENDENCY_MAINTENANCE.md).
  - [x] Complete Priority 1 and Priority 2A qualification and acceptance, including removal of CVE-2026-49451.
  - [x] Implement the [container acceptance policy](../SECURITY.md) with independent runtime and SDK decisions, scoped remediation review, expiring exceptions and release disclosure.
  - [x] Qualify the container vulnerability acceptance policy on hosted PR Checks #18 and #19. PR #18 (commit `0079b0e6c2aa49d768e598f05b5b3501e6de25fb`) established the baseline; PR #19 (commit `5506403f3cf1e98cbc7ef46557c0a2cb0aab349c`) passed with the approved temporary SDK exception. See [audit register](INDEPENDENT_AUDIT_REMEDIATION.md).
  - [x] Review hosted AMD64/ARM64 container regression and security evidence from PR Checks #18 and #19. Each architecture passed 17/17 functional checks; PR #19 policy passed all four images with runtime disclosures and the one approved SDK exception.
  - [x] Save the `main` ruleset with `Container regression and security (amd64)` and `Container regression and security (arm64)` replacing the obsolete multi-architecture check. Actual enforcement by a pull request remains unverified.
  - [x] Pin every action used by the revised workflow to a full commit SHA, retain `contents: read`, generate and scan SBOMs for both architectures, and verify Dependabot covers Docker dependencies and GitHub Actions. GHCR is the intended future registry; all publication workflows remain disabled.
  - [x] Replace the remote theme and `github-pages` meta-gem with the locked Just the Docs theme gem and the small set of Jekyll plugins required by the current site. The refreshed RubySec audit found no vulnerable locked gems. The local production build is reproducible, all 53 themed pages and sidebar entries match the saved baseline, and all 3,258 local file references resolve.
  - [x] Correct Pages-local routes and repository-file links in the generated documentation.
  - [x] Audit the restored .NET 10 solution and separate WebUI graph against NuGet vulnerability data: `develop` has no findings and no `NU1900`; document the seven inherited findings from the older `main` snapshot. Defer major-version upgrades until after the public preview.
  - [ ] Complete browser-based appearance and interactive search checks, then verify a hosted Pages workflow run. These gates do not authorize deployment; the existing `github-pages` environment approval remains required.
  - [x] Use Dependabot to propose automated dependency upgrade pull requests.
  - [x] Configure GitHub Actions to run regression testing for pull requests on clean, isolated runners. Verify an actual PR-triggered run.
  - [x] Configure the `main` ruleset and five required checks; configure `develop` force-push and deletion protection. Actual enforcement of the updated `main` ruleset remains to be verified with a real PR.
  - [x] Publish `project-docs/TESTING.md` with complete regression execution instructions.
  - [x] Publish `project-docs/DEPENDENCY_MAINTENANCE.md` with dependency review and upgrade procedures.
  - [x] Require security, licensing and backward compatibility assessments for dependency upgrades.
  - [x] Require maintainer approval before merging any automated dependency upgrade pull request.
  - [x] Verify hosted Ubuntu and Windows .NET regression runs passed.
  - [ ] Replay committed hardware packet fixtures and test HTTP endpoints.
  - [ ] Check Prometheus metric compatibility and REST API contracts.
  - [ ] Validate ASCOM Alpaca protocol compliance and SafetyMonitor fail-safe behavior.
  - [x] Verify hosted Windows x64 and Linux x64 regression runs, plus native Linux ARM64 self-contained distribution execution. Maintainer-confirmed application distribution execution for these targets and Docker AMD64/ARM64 passed after `5d7c1e25d7a9a366d805adcdf4dfd0fd245964fc`; physical Raspberry Pi qualification remains deferred until after public preview.
  - [x] Verify the hosted multi-architecture Docker build passed without publishing an image.
  - [x] Enable dependency graph, Dependabot alerts and security updates. Reconcile vulnerability findings and verify CodeQL coverage of modernized code before release; see [dependency maintenance](DEPENDENCY_MAINTENANCE.md).
  - [x] Verify hosted repository privacy checks passed, including synthetic credential exposure sentinel tests.
  - [x] Verify automatic NuGet dependency submission passed.
  - [x] Assess credential exposure through logs, metrics, APIs and telemetry. Local remediation and qualification plus maintainer-accepted hosted PR Check #23 for commit `fcabd2988cbc14c1a2801b9c206e49eef1a28239` close this item; external infrastructure responsibilities remain documented in the audit register.
  - [ ] Review new network endpoints, external dependencies and authentication or authorization implications.
  - [ ] Review input validation, malformed requests, dependency and supply chain risks, resource exhaustion and denial-of-service risks, and observatory safety implications.
  - [x] Treat external pull request code as untrusted. Use least-privilege CI permissions, isolated runners and no repository secrets in pull request workflows.
  - [ ] Evaluate each proposed change for alignment with ALS goals, user benefit, architectural and backward compatibility, Raspberry Pi performance and resource use, maintenance, licensing, documentation completeness, and unnecessary complexity or dependencies.
  - [x] Establish or update CONTRIBUTING.md, SECURITY.md, pull request templates, issue templates and a maintainer review checklist.
  - [x] Document branch protection and required status checks where supported, vulnerability reporting and release acceptance criteria.
  - [x] Record squash merging from feature branches into `develop` and merge commits when promoting `develop` to `main`.
  - [ ] Inspect Docker runtime behavior and image layers on hosted AMD64/ARM64 runners and review the resulting SBOM, secret scan and vulnerability reports before any public release.
  - [x] Add advanced CodeQL workflow for C#, Python and GitHub Actions on `main` and `develop`, with full-SHA action pins and a locked .NET 10 Release build of the complete solution. See `.github/workflows/codeql.yml` and `SECURITY.md`.
  - [ ] Review hosted CodeQL runs for pushes and pull requests to both branches; confirm successful uploaded C#, Python and Actions results and complete modernized C# project coverage. Reconcile remaining dependency vulnerability findings separately; this workflow implementation does not close Phase 9 security qualification.
  - [ ] Require appropriate regression tests for defect corrections and new functionality.
  - [ ] Require explicit review of safety-critical changes and evidence of fail-safe behavior under failure conditions.
  - [ ] Keep automated checks advisory. Final acceptance and merge authorization remain a maintainer decision.
- [ ] Establish release packaging and versioning.
- [ ] Phase 9.3: Application Host Testability and Integration Testing
  - [x] Extract an internal application host builder and add test-only DI/transport overrides that cannot be enabled through production configuration.
  - [x] Exercise actual hosted services using synthetic release, cloud and Influx transports over isolated loopback HTTP.
  - [x] R1 — Observe a delayed synthetic release-check failure with successful local ingestion before and after it.
  - [x] R3 — Verify serialized cloud polling at a nondefault seven-second interval, populated recovery, awaited metrics-handler completion, and host cancellation during an active request.
  - [x] Verify local ingestion while a synthetic cloud request is pending and while Influx delivery retries.
  - [x] Verify cloud polling failure/recovery and Influx 503-to-204 delivery recovery through the actual host.
  - [x] Verify graceful host shutdown cancels active cloud and release requests within the bounded shutdown deadline.
  - [x] Include these tests in the existing unfiltered NUnit suite run by automated pull request validation.
  - [x] Local software acceptance passed in the isolated full regression run; production, hardware and deployment gates elsewhere in this roadmap remain open.
  - [x] Hosted qualification passed through PR Check #33 after correcting the Docker context allowlist to include `src/Api/ApplicationHost.cs`. PR Check #32's archived evidence showed both regression jobs passing and both container jobs failing on that missing source file. PR Check #33 is recorded from the maintainer's report; its artifact bundle is not present in the local archive.
- [x] Phase 9 REST refinement — implement the [lightweight current snapshot](REST_API.md#phase-9-lightweight-snapshot) before the first public release.
  - [x] Return station ID, source, one observation timestamp and each latest available measurement once across all sensor families. Preserve zero and numerical precision, use descriptive names aligned with InfluxDB where semantics match, and omit measurements without an available value.
  - [x] Apply no age or freshness cutoff. Exclude per-field timestamps, status, freshness metadata and history. Preserve detailed diagnostics under `/health`.
  - [x] Document consumer responsibility for recency, mixed-age readings and the distinction from safety-qualified readings. Preserve core validation, timestamp integrity and Alpaca freshness and safety behavior. Update API documentation, examples and regression tests.

- [x] Resolve the focused incoming-request cancellation boundary: check cancellation before publication; once committed, complete safety and bounded integration handoffs independently of client disconnection. Directly verify unchanged authoritative state and safety fault generation before publication, plus post-commit safety/output completion. Clean isolated Release build and unfiltered NUnit suite passed 394/394. Hosted/deployment timing is not inferred from these local tests.

### Phase 9.4 Independent audit remediation

- [x] Retire the legacy WebUI under finding 3.1 A06 (fully qualified and accepted). Remove its standalone restore, dependencies and unused assets. Any future administrative UI requires separate authorization, its own requirements and a security architecture review.
- [x] Implement the .NET 10 plain Noble chiseled runtime candidate, direct API entrypoint, UID/GID 1017 persistent paths and shell-free container regression. Pin exact versions for the previously fixable Noble SDK packages and scan the actual remediated SDK build stage on AMD64 and ARM64. The container test checks actual ALS InfluxWriter delivery through a test-trusted CA and rejection through the default trust store. Functional acceptance is complete. Hosted container policy qualification passed in PR Checks #19, #20 and #21. CVE-2026-128145 in SDK-bundled `Microsoft.Bcl.Cryptography` 10.0.2 remains visible and is accepted only under the temporary exception for the pinned SDK index digest on AMD64/ARM64, expiring 2027-01-07. Reassess before public preview publication and remove the exception when a corrected compatible SDK image becomes available.
- [ ] On 2027-01-06, reassess both temporary container security dispositions before their 2027-01-07 expiration: the SDK CVE-2026-128145 exception on AMD64/ARM64 and the runtime libc6 unavailable-fix assessment for CVE-2026-146837, CVE-2026-146838 and CVE-2026-148716 on AMD64/ARM64. Recheck current upstream image manifests, package versions and scanner/advisory evidence; this reminder does not extend or alter either disposition.
- [x] Close the deployment exposure remediation: commit `4ad9e61e8540f7599434a2e8eb9f602cbda8c755` removed wildcard CORS and made Swagger UI and OpenAPI opt-in, independently configurable with defaults disabled. UI-only configuration fails startup with a sanitized diagnostic. Commit `9a9f4b775cfc1c3d1f63189b2fa78e96ad93dc98` added container assertions; PR Check #21 passed every new documentation and CORS assertion on AMD64 and ARM64. PR Checks #20 and #21 reported an unchanged vulnerability inventory and passing runtime/SDK policies. Repository privacy validation was run locally; hosted container secret scans reported zero findings. This closes only the CORS and documentation exposure entries in `project-docs/INDEPENDENT_AUDIT_REMEDIATION.md`; credential, logging and telemetry exposure are separately closed below, while broader network exposure findings remain open.
- [x] Close credential, logging and telemetry exposure remediation. PR Check #23 passed all tests for commit `fcabd2988cbc14c1a2801b9c206e49eef1a28239` and the maintainer accepted hosted qualification. Coverage includes cloud redirect rejection, synthetic credential sentinel controls and collector failure isolation. The closure does not remove administrator responsibilities for TLS termination, reverse-proxy access logs, external telemetry sinks or retention; it does not alter the temporary SDK vulnerability exception or its reassessment date.
- [x] Record accepted architectural dispositions for audit findings 2.2 and 2.3: preserve the configurable all-interface listener and unauthenticated Ambient Weather/Alpaca protocol surfaces for compatibility; keep optional integrations disabled by default. Administrators own firewall, segmentation and optional reverse-proxy controls. Documented residual risks include observation injection and disclosure/control through enabled services. No application IP restrictions, authentication or mandatory proxy are introduced.
- [x] Reconcile workflow findings 1.8–1.11 and 2.8a: remove the obsolete WebUI path claim, explicitly check out and locally build the latest image source, check out the requested release source before workspace-dependent steps, preserve read-only PR validation with no PR publishing, and add separate read-only candidate and final-tag release qualification. Add bounded timeouts to workflow jobs. Publication workflows remain hard-disabled; no new hosted fork trace or release qualification result is claimed. See `project-docs/INDEPENDENT_AUDIT_REMEDIATION.md` for dispositions and remaining hosted verification.
- [x] Resolve finding 1.5 A11 with the read-only candidate-SHA and final-tag modes of `.github/workflows/release-dry-run.yml`. Candidate mode binds the separately approved version, reviewed changelog section, qualification evidence and all five target artifacts to one full commit SHA. The existing develop `pr_check.yml` manual workflow invokes it as a reusable workflow, avoiding a merge to main solely to enable `workflow_dispatch`. Final-tag mode reruns all checks and requires the final tag to resolve to the exact candidate SHA. The approved initial preview identity is `1.0.0-preview.1` / `v1.0.0-preview.1`; no tag is created here. Hosted qualification remains pending. See `project-docs/RELEASE_REVIEW.md` and `project-docs/INDEPENDENT_AUDIT_REMEDIATION.md`.
- [x] Resolve finding 1.6 A05 by centralizing application version metadata in `src/Directory.Build.props`. Development builds use `0.0.0-dev`; candidate qualification supplies the approved version directly, and final-tag mode confirms that normalized tag version. Diagnostics, Prometheus, OpenTelemetry and Alpaca application/driver metadata share the assembly informational version. Keep API/schema and ASCOM interface versions independent. Clean isolated Release build and full suite passed 387/387 for development and simulated tag versions; tag-version API publish passed. Candidate and final-tag hosted qualification remain pending. See `project-docs/INDEPENDENT_AUDIT_REMEDIATION.md`.
- [x] Resolve finding 1.7 by reconciling regression documentation with `.github/workflows/pr_check.yml` and the accepted hosted records. The PR workflow covers Windows/Linux x64 full-suite regression, Linux ARM64 distribution execution, AMD64/ARM64 non-publishing container regression/security, and isolated credential/telemetry probes; `.github/workflows/privacy.yml` covers privacy separately. `workflow_dispatch` runs the same complete PR workflow; no standalone Docker workflow exists. See `project-docs/TESTING.md` and `project-docs/INDEPENDENT_AUDIT_REMEDIATION.md`. Phase 9.3 service-integration and all five target distribution execution qualifications are maintainer-confirmed passed. Physical Raspberry Pi qualification is deferred until after public preview; administrator deployment architecture is out of scope. Exact release-candidate image review and actual main ruleset enforcement remain open.
- [x] Resolve findings 1.1–1.4 by correcting the hosted documentation source: describe ALS's in-memory observations, disabled optional outputs, experimental SafetyMonitor and unauthenticated listener; list only supported project targets and distinguish them from qualification status; verify upstream repository, `main` branch, GPL-3.0 license and Pages links; record that the misspelled legacy dashboard GIF was already removed under privacy remediation and keep it absent. The source is corrected, but the already-hosted Pages copy still needs its authorized deployment to refresh. See `project-docs/INDEPENDENT_AUDIT_REMEDIATION.md`.
- [ ] Close remaining entries in the [independent audit remediation register](INDEPENDENT_AUDIT_REMEDIATION.md) before final production qualification. Accepted WebUI and hosted container qualification entries are closed; distinguish open preview gates from proposed deferrals and reconcile every finding against evidence.
- [ ] Record release-candidate evidence for hosting, networking, cleanup, dependencies, documentation, workflows, Docker and sustained resource limits. The dedicated cloud compatibility review is scheduled after public preview and before stable v1.0.0. Reassess the temporary SDK exception before preview and obtain explicit maintainer dispositions for unresolved risks. Deployment CORS/Swagger and credential/logging/telemetry remediations are qualified and closed above.

### Phase 9.6 Final requirements reconciliation, traceability and release-readiness audit

See [`project-docs/PHASE9_6_RECONCILIATION.md`](PHASE9_6_RECONCILIATION.md) for the current review method, confirmed documentation corrections, traceability limits and decisions requiring maintainer resolution. Phase 9.6 remains in progress.

- [x] Establish the initial root `project-docs/REQUIREMENTS.md` baseline during Phase 9.3 follow-up; Phase 9.6 is not the initial requirements-creation phase.
- [ ] Reconcile the complete requirements set against historical phase specifications, approved decisions, configuration contracts, changelog, acceptance records and remediation findings. Preserve conflicts and unresolved decisions for maintainer review.
- [ ] Audit every stable requirement's authoritative source and verification trace, including automated, hosted, hardware, operational and explicitly unverified evidence; retain accepted evidence without repeating qualification.
- [ ] Reconcile architecture, defaults, precedence, migration behavior, supported platform/integration combinations and release documentation with approved requirements.
- [ ] Complete the final release-readiness audit: confirm open requirements, approved deferrals, hosted and hardware gates, privacy/dependency findings, packaging evidence and maintainer dispositions are explicit.
- [ ] Keep this phase documentation-only unless separately authorized. Preserve public preview gates, safety requirements and unresolved qualification items.

### Phase 9.5 Final production qualification

- [ ] Keep public release blocked until full Docker image and layer inspection and disposition of [historical privacy findings](PRIVACY_AUDIT.md) are documented in the [release review](RELEASE_REVIEW.md).

- [ ] Complete applicable software/security/privacy/requirements gates, accept the unchanged seven-day production endurance requirement, and pass candidate-SHA plus exact-final-tag artifact qualification under `ALS-GOV-002` before release approval. The final tag must resolve to the passing candidate SHA. Physical Raspberry Pi and lightning field qualification are deferred until after public preview; physical power-loss and infrastructure certification are outside ALS application qualification.
- [ ] Publish a stable release.

## Future Considerations

- Additional weather station compatibility.
- Additional sensor support.
- Web-based configuration and monitoring.
- Historical weather queries.
- Optional webhook notifications.
- Additional third-party integrations.

### Version 1.1 deferred application telemetry

- [ ] Application telemetry export to a separately configured InfluxDB bucket is deferred to v1.1; no implementation is authorized now. Before implementation approval, review every available Prometheus metric and relevant span-derived metric before selecting exports. The v1.1 Grafana application dashboard direction is four collapsible rows with individual panels: **ALS Application**, **.NET Runtime**, **HTTP Requests** and **InfluxDB Integration**. Telemetry schema, retention, cadence, metric selection and implementation details require separate approval. Preserve privacy and failure isolation if this scope is later authorized.

## Scope Boundaries

ALS provides weather data and optional standardized integrations.

Third-party applications should consume the REST API rather than introduce application-specific dependencies into ALS.

## Roadmap Maintenance

Update this document as development progresses.

Mark tasks complete only after implementation and appropriate validation.

Changes to project scope and development priorities require maintainer approval.

## Open follow-up from comprehensive user documentation review

- [ ] Before public software preview, remediate the release checker's original-upstream feed in a separately authorized application change, preserving failure isolation (ALS-SEC-005). See INDEPENDENT_AUDIT_REMEDIATION.md.
- [ ] Review Prometheus transport-identity labels against approved privacy requirements and establish any required remediation before preview privacy clearance. Documentation disclosure grants no security exception.
- [ ] Preserve open emulator design/implementation, actual user Compose execution, final version-specific distribution/candidate/tag qualification and explicit documentation acceptance. The comprehensive draft is approved for commit and a separately initiated review-site deployment only. Phase 9.6 and existing release gates remain open.
