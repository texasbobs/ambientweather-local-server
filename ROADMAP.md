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

See [Phase 0 completion and limitations](docs/PHASE0_COMPLETION.md) and [WS-5000 observations](docs/WS5000_CAPTURE.md).

## Phase 1: Platform Modernization

- [x] Retarget all five projects to .NET 10 LTS. Standalone WebUI remains blocked by pre-existing missing contracts.
- [x] Modernize NuGet dependencies and audit the resolved project graphs.
- [x] Target .NET 10 in the PR build and test workflow. Hosted execution remains unverified.
- [x] Update Docker SDK and runtime definitions for .NET 10. Image builds remain unverified.
- [x] Remove unused dependencies and replace the deprecated Jaeger exporter.
- [ ] Eliminate external dependencies during application startup.
- [x] Validate Windows x64 solution build and API publish. Application Control blocked runtime verification.
- [x] Validate Linux x64 solution build, tests, API publish and runtime replay.
- [x] Validate Linux ARM64 cross-publish and ELF architecture. Hardware execution is pending.

See [Phase 1 modernization](docs/PHASE1_MODERNIZATION.md) for dependency versions, the tracing transport change, verification evidence and open limitations. These checks do not establish deployment readiness.

## Phase 2: Core Reliability and Security

- [x] Phase 2.1 — Accept nullable numeric lightning distances in local and cloud contracts. [Regression results](docs/PHASE2_1_LIGHTNING.md)
- [ ] Verify local lightning distance units and detector battery polarity independently.
- [ ] Normalize timestamps to UTC with source-specific formats. Preserve historical lightning event time independently of packet freshness.
- [x] Phase 2.2 — Correct soil moisture channel 4 and verify independent reporting across all ten channels. [Regression results](docs/PHASE2_2_SOIL_MOISTURE.md)
- [x] Phase 2.3 — Remove credential-bearing diagnostics and passkey labels. [Security checks and limitations](docs/PHASE2_3_SECURITY.md)
- [ ] Improve station identification and authorization.
- [ ] Improve background service cancellation and error handling.
- [ ] Correct Docker configuration and permission issues.
- [ ] Expand automated regression tests.

## Phase 3: Weather Data Architecture

- [ ] Establish a normalized weather data model.
- [ ] Implement authoritative weather snapshots.
- [ ] Implement per-sensor timestamps and freshness tracking.
- [ ] Implement sensor health and availability tracking.
- [ ] Handle invalid and missing measurements.
- [ ] Handle duplicate and out-of-order observations.
- [ ] Maintain independent local and cloud data sources.
- [ ] Verify WS-5000 sensor compatibility.
- [ ] Verify lightning detector behavior.
- [ ] Preserve existing Prometheus functionality and its disabled default. Keep explicit opt-in configurations working.

## Phase 4: Integration Configuration

Preserve the original ALS defaults. Prometheus remains disabled unless explicitly enabled through Observability:Metrics:Enabled. The example configuration opts in. Local ingestion remains independent of the scrape endpoint.

- [ ] Establish independently configurable integrations.
- [ ] Verify the native customized server path and delimiter on the WS-5000 before adopting it as the default. Keep the existing ALS route working.
- [ ] Support ingestion path overrides by command-line flag, configuration file and environment variable while preserving all other defaults.
- [ ] Preserve backward compatibility with existing configuration.
- [ ] Implement integration-specific configuration validation.
- [ ] Isolate optional integration failures.
- [ ] Document configuration options and defaults.

## Phase 5: REST API

- [ ] Implement an optional, versioned REST API.
- [ ] Expose all available weather measurements.
- [ ] Expose observation timestamps and data freshness.
- [ ] Expose station and sensor health.
- [ ] Expose lightning detector information.
- [ ] Expose safety status when available.
- [ ] Prevent exposure of credentials and secrets.
- [ ] Document API endpoints and response schemas.
- [ ] Add automated API tests.

## Phase 6: ASCOM Alpaca ObservingConditions

- [ ] Implement Alpaca discovery.
- [ ] Implement Alpaca management endpoints.
- [ ] Implement ObservingConditions device.
- [ ] Implement ASCOM measurement conversions.
- [ ] Implement sensor descriptions and update times.
- [ ] Implement averaging and unsupported-property behavior.
- [ ] Validate ASCOM conformance.
- [ ] Validate NINA interoperability.

## Phase 7: ASCOM Alpaca SafetyMonitor

- [ ] Implement configurable safety evaluation.
- [ ] Implement required sensor validation.
- [ ] Implement stale-data protection.
- [ ] Implement wind and gust thresholds.
- [ ] Implement rain detection rules.
- [ ] Implement lightning safety rules.
- [ ] Implement humidity and dew point spread rules.
- [ ] Implement configurable hysteresis and recovery periods.
- [ ] Implement persistent safety holds.
- [ ] Implement machine-readable safety reasons.
- [ ] Implement Alpaca SafetyMonitor device.
- [ ] Validate failure scenarios and NINA interoperability.

## Phase 8: InfluxDB Integration

- [ ] Implement optional InfluxDB integration.
- [ ] Implement asynchronous data writing.
- [ ] Implement bounded queues and retries.
- [ ] Preserve observation timestamps.
- [ ] Expose integration health and failure metrics.
- [ ] Verify that database failures do not affect core functionality.
- [ ] Document configuration and deployment.

## Phase 9: Production Deployment

- [ ] Validate Raspberry Pi 4 deployment.
- [ ] Validate Raspberry Pi 5 deployment.
- [ ] Implement systemd service installation.
- [ ] Support Windows service installation.
- [ ] Validate multi-architecture Docker images.
- [ ] Perform endurance testing.
- [ ] Perform network and power failure testing.
- [ ] Complete installation and configuration documentation.
- [ ] Establish release packaging and versioning.
- [ ] Publish a stable release.

## Future Considerations

- Additional weather station compatibility.
- Additional sensor support.
- Web-based configuration and monitoring.
- Historical weather queries.
- Optional webhook notifications.
- Additional third-party integrations.

## Scope Boundaries

ALS provides weather data and optional standardized integrations.

Third-party applications should consume the REST API rather than introduce application-specific dependencies into ALS.

## Roadmap Maintenance

Update this document as development progresses.

Mark tasks complete only after implementation and appropriate validation.

Changes to project scope and development priorities require maintainer approval.
