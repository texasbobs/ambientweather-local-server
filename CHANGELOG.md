# Changelog

All notable changes to Ambient Weather Local Server (ALS) will be documented in this file.

This project follows the principles of [Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and [Semantic Versioning](https://semver.org/).

## [Unreleased]

### Changed

- SafetyMonitor now requires `Safety:Timing:EvaluationGapSeconds` and `Safety:Timing:DeliverySeconds` to equal 5. Existing enabled SafetyMonitor configurations with other values remain unsafe until manually updated. If the persistent safety state's policy fingerprint no longer matches, follow the controlled offline migration in `project-docs/SAFETY_MONITOR.md`; no automatic configuration or safety-state migration occurs.
- Centralized application build metadata in `src/Directory.Build.props`. Development builds use `0.0.0-dev`; candidate qualification supplies the approved release version and final-tag verification requires the same normalized version. Logs, build metrics, OpenTelemetry resources and Alpaca driver metadata now report the same assembly informational version. REST/OpenAPI and Alpaca interface versions remain independent protocol versions.

### Removed

- Retired the standalone legacy WebUI and its exclusive dependencies. The four-project solution and API deployment are unchanged. Swagger UI and the runtime OpenAPI document remain available.

### Documentation

- Clarified the public release lifecycle as download, deploy and start. Platform runtime and version/configuration compatibility are release gates; deployment architecture, service registration, backups and rollback orchestration are administrator responsibilities. Required configuration changes and migration instructions belong in version-specific release notes.
- Phase 9.1 onboarding and installation guidance accepted for review. Clarifies in-memory weather state, optional InfluxDB history, legacy Docker image status and current qualification limits.
- Replaced the documentation remote theme and `github-pages` meta-gem with a locked Just the Docs gem and focused Jekyll plugins. The Pages workflow now builds from `user-documentation/Gemfile.lock`; RubySec found no vulnerable locked dependencies. A local production build reproduced all 53 themed pages and sidebar entries, and all 3,258 local file references resolved after link corrections. Browser-based appearance and interactive search checks and hosted Pages workflow verification remain open roadmap gates.
- Restored and audited the .NET 10 solution and separate WebUI dependency graphs: `develop` has no known NuGet vulnerabilities or deprecated packages. The older .NET 6 `main` snapshot retains seven inherited package advisories; see [dependency maintenance](project-docs/DEPENDENCY_MAINTENANCE.md). Major-version updates are deferred until after public preview.

### Added

- Added committed NuGet lockfiles for Windows x64, Linux x64 and Linux ARM64 and locked restores in CI and Docker builds. Docker SDK/runtime servicing manifests are digest-pinned; AMD64 and ARM64 CI builds run container regression tests, produce CycloneDX SBOMs and scan both the application/runtime image and SDK base across all vulnerability severities and for secrets with pinned Trivy.
- Docker remediation is provisionally accepted pending hosted AMD64/ARM64 regression and scan review. CI action references use full commit SHAs, permissions remain `contents: read`, Trivy findings and scanner failures fail the gate, and Dependabot covers Docker and GitHub Actions. GHCR is the intended future container registry; publication workflows remain disabled. Before requiring the new checks on `main`, review hosted results for `Container regression and security (amd64)` and `Container regression and security (arm64)`; the existing ruleset could not be inspected locally.
- [Phase 8B](project-docs/PHASE8B_PLAN.md) adds reported lightning counts, source-specific distances, strike times and raw battery codes to InfluxDB. Repeated reports retain their observation times. No backfill or lightning protection is enabled.
- [Phase 8 accepted](project-docs/PHASE8_COMPLETION.md) after the maintainer independently verified all 42 expected field rows in InfluxDB Data Explorer. Phase 8B preserves those existing fields.
- Optional [InfluxDB v2 writer](project-docs/INFLUXDB.md) for explicitly bound stations. Sends normalized local and cloud observations asynchronously with bounded retries, external token files and delivery health. Disabled by default.
- Experimental opt-in [Phase 7A SafetyMonitor](project-docs/SAFETY_MONITOR.md) with configurable weather rules, repeated native gust detection, restart holds and REST decision reasons. Lightning protection remains unavailable.
- Calculated outdoor Magnus dew point with provenance in REST, ObservingConditions and safety evaluation.

- Added optional [Alpaca ObservingConditions V2](project-docs/ALPACA.md) with IPv4 discovery, management, current outdoor readings and REST integration status. Configure a station, source and stable public device GUID before enabling it on a trusted network.
- Added an optional [REST API v1](project-docs/REST_API.md) for integration status, station discovery, current weather and sensor health. Set `Integrations:RestApi:Enabled=true` on a trusted network. The API defaults to disabled and has no built-in authentication.
- Added `Api:IngestionPath` for an additional literal station upload path via file, environment or command line. The existing `/api/ambientweather/metrics` endpoint remains available and is still the default. See the [configuration examples](user-documentation/configuration/json.md#additional-upload-path).
- Added independent, disabled configuration switches for REST, Alpaca ObservingConditions, Alpaca SafetyMonitor and InfluxDB. Prometheus and Ambient Weather cloud retain their existing switches.
- Added sanitized startup diagnostics for invalid settings and incomplete cloud configuration.
- Added in-memory, versioned station snapshots and typed change sets for local and cloud weather. Readings retain independent validity, observation time, freshness and strike history. Restart clears stored weather.
- Original .NET 6 build, test, dependency and runtime baseline reports with separate synthetic HTTP fixtures.
- Standalone Python packet capture tool, sanitized WS-5000 hardware samples and Phase 0 replay results. The original API rejected all 1,160 sample-window requests on lightning distance binding.
- Repository-level development instructions in AGENTS.md.
- Development roadmap in project-docs/ROADMAP.md.
- Project changelog.

### Changed

- Replaced the shell-based container entrypoint with direct execution of the API on the digest-pinned .NET 10.0.16 Noble chiseled ASP.NET runtime. Prepared `/app/data` and `/app/output` as UID/GID 1017 directories in the SDK stage, preserving read-only configuration and persistent storage while removing ICU, timezone data and shell dependencies. The SDK build stage pins fixed versions of the previously vulnerable Noble curl/libcurl/expat packages and is scanned after remediation. Container tests use ALS safety commissioning, Serilog output and the actual InfluxWriter transport to verify persistent writes, trusted HTTPS delivery and rejection of an untrusted certificate. Exact APT package versions do not make the transaction fully reproducible while repository metadata and transitive package selection remain mutable. CI artifacts include SDK and runtime histories, inspection metadata, digest inputs and scanner logs. AMD64/ARM64 hosted verification remains outstanding; the SDK bundled `Microsoft.Bcl.Cryptography` finding remains visible and the strict all-severity scanner policy is unchanged.
- Removed the retired Pyroscope binary and startup mode, unneeded Bash/tzdata/util-linux packages, root startup and recursive permission mutation. The API now runs directly as UID/GID 1017, reads configuration from its loader path, retains writable `/app/data` and `/app/output` persistence paths, and receives graceful shutdown signals. The application Compose example builds locally; the docs image Compose file was replaced by the committed locked Jekyll build workflow.
- Added optional station bindings, freshness overrides and bounded station and Prometheus identity admission. Defaults are 16 stations and 64 public metric tuples. Existing identities continue updating at capacity. See [Phase 3 configuration and compatibility](project-docs/PHASE3_COMPLETION.md#configuration-and-compatibility).
- Disabled Prometheus now skips weather output entirely. Enabled gauges retain packet order and original units, so they can differ from ordered snapshots. Output failures leave published state intact.
- Retargeted all five projects, PR validation and Docker definitions to .NET 10 LTS. Updated NuGet dependencies and switched the existing tests to NUnit constraint assertions.
- Replaced the deprecated Jaeger UDP exporter with OTLP over HTTP. Tracing stays disabled by default. Existing tracing users need an OTLP HTTP receiver, normally on port 4318. See [Phase 1 migration notes](project-docs/PHASE1_MODERNIZATION.md).
- Preserved the original receiver validation response type and Prometheus family set across the framework and instrumentation upgrades.
- Clarified planning requirements for configurable ingestion, legacy route compatibility, UTC timestamps, lightning event history and numeric distance. Prometheus remains disabled by default. No application behavior changed.
- Established the project direction as a general-purpose weather server with independently configurable integrations.

### Security

- Removed the unused build-time OpenAPI generator that bundled Microsoft.OpenApi 2.0.0 (CVE-2026-49451). Runtime Swagger JSON, UI and XML comments continue to use the same Swashbuckle components.

- Integrated reusable measurement and source-specific timestamp validation into local and cloud Prometheus ingestion. Semantically invalid fields are omitted while valid siblings are retained. Invalid cloud timestamps no longer receive a receipt-time substitute.
- Removed the synchronous GitHub release lookup from API startup. Release checks now run in the background after a 15-second delay with a 3-second request timeout. Ambient Weather cloud polling uses a 10-second request timeout and cancellation-aware polling delays at the existing configured interval.
- Removed the station passkey fallback from Prometheus labels. Stations without a public MAC now use `none` and can share a time series. Outgoing HTTP labels, logs, validation errors and OTLP spans now omit sensitive request details. Review [Phase 2.3 compatibility and operator guidance](project-docs/PHASE2_3_SECURITY.md) before upgrading.

### Fixed

- SafetyMonitor now checks the authoritative station head and revokes permission before a storage operation can stall. See the [software verification report](project-docs/PHASE7A_COMPLETION.md).
- Documented [NINA last-known-true behavior on communication loss](project-docs/PHASE7A_ALPACA_VERIFICATION.md). The adapter alone cannot establish fresh authorization.
- Alpaca discovery retries after UDP failures. Shared connection operations are serialized per device and aborted requests stop without a generic error reply.

- The release check now shares a three-second deadline across response headers and body reads. Host shutdown still cancels an in-progress check.
- Local uploads that supply the same property both bare and with `request.` (for example, `tempf` and `request.tempf`) now return a sanitized HTTP 400 with no weather writes, even when the values match.
- Duplicate recognized query parameters are rejected before metric writes. Invalid measurements are omitted, explicit valid zeroes are published, and unknown parameters remain ignored.
- Prometheus packet writers now prepare a full accepted field write set before applying it and share one writer synchronization boundary. This serializes ALS writers without providing transactional scrape visibility or rollback.
- Soil moisture channel 4 now updates independently. A channel 1 reading without channel 4 no longer causes HTTP 500. See the [soil moisture regression results](project-docs/PHASE2_2_SOIL_MOISTURE.md).
- Local ingestion and cloud deserialization now accept numeric lightning distances, including zero and fractions. Missing distances remain null. All 16 [WS-5000 regression fixtures](project-docs/PHASE2_1_LIGHTNING.md) now return HTTP 200.

## [1.0.0-preview.1]

### Added

- Modernized ALS as a .NET 10 API for Windows x64, Linux x64, Linux ARM64 and Docker AMD64/ARM64. Local Ambient Weather ingestion remains the core service; cloud, REST, Prometheus, InfluxDB and Alpaca integrations are independently configurable.
- Added the lightweight current-weather REST snapshot, source-specific current measurements, optional sensor omission and application version reporting across diagnostics, metrics, telemetry resources and Alpaca metadata.
- Added optional asynchronous InfluxDB v2 delivery and experimental opt-in Alpaca SafetyMonitor. SafetyMonitor remains disabled by default; lightning protection is not available.

### Changed

- Native application commands are now `als` on Linux and `als.exe` on Windows. Administrators upgrading an earlier installation must update service or task commands, process checks and scripts that invoke `Api` or `Api.exe`. The packaged assembly and Docker entrypoint use the same new identity. Configuration keys, HTTP routes and persistent safety state are unchanged; stop the old process before starting the new package.
- SafetyMonitor requires `Safety:Timing:EvaluationGapSeconds` and `Safety:Timing:DeliverySeconds` to equal 5. Existing enabled configurations with other values remain unsafe until manually updated. A persistent safety-state policy fingerprint mismatch requires the controlled offline procedure in `project-docs/SAFETY_MONITOR.md`; ALS does not automatically migrate configuration or safety state.
- Release builds use application version `1.0.0-preview.1`; API and Alpaca interface versions remain independent protocol versions.
- The standalone legacy WebUI was retired. Swagger UI and the runtime OpenAPI document remain available.

### Release limitations

- Physical Raspberry Pi 4/5 and lightning detector field qualification, external safety-client reconnection, and unattended automation commissioning are deferred until after public preview. Hosted ARM64 execution establishes tested-environment application compatibility, not physical Raspberry Pi qualification.
- Physical power-loss testing and certification of storage, power supplies or virtualization infrastructure are outside ALS application qualification. Durable safety-state, storage-failure detection, restart-guard and fail-unsafe application requirements remain in force.
- Safety clients must treat ALS communication loss as unsafe and invalidate previously reported safe status. ALS reports safety status while operational; clients own communication-failure detection and their configured response.
- The seven-day endurance acceptance requirement remains unchanged. Review `project-docs/RELEASE_REVIEW.md` and `project-docs/PHASE9_DISTRIBUTION_QUALIFICATION.md` for qualification evidence and remaining release gates.

## [1.2.0]

Original upstream release and starting point for this fork.

Upstream repository: https://github.com/philosowaffle/ambientweather-local-server

### Added

- [#18] Added metrics for barometric pressure and DateUtc. — @agspoon

### Fixed

- [#18] Fixed DateUtc conversion and corrected the humidity metric spelling. — @agspoon
- [#23] Fixed cloud metric enrichment that could replace a station MAC address with `none`.

## Versioning Policy

- Major: Breaking changes to public interfaces or supported configuration.
- Minor: Backward-compatible functionality additions.
- Patch: Backward-compatible defect corrections.
- Pre-release: Development and testing releases.

## Changelog Maintenance

Record notable changes under the Unreleased section using the following categories as appropriate:

- Added
- Changed
- Deprecated
- Removed
- Fixed
- Security

Before preparing a release, a maintainer reviews the Unreleased entries and moves the approved content into one versioned section using the heading `## [X.Y.Z]`. Assign release versions only with maintainer approval. Keep release notes in that versioned section; do not maintain a separate release-notes file or generate prose from commits.

The disabled GitHub release workflow extracts the exact versioned section from the tagged `CHANGELOG.md` using `tools/extract_release_notes.py`. The release tag and section version must match (a leading `v` on a tag is accepted). The workflow must fail if the section is absent, duplicated or empty. This extraction selects reviewed text; it does not generate or edit release notes.

Preserve upstream release history and attribution.
