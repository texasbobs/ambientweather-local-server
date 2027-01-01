# ALS Development Instructions

## 1. Project Mission

Ambient Weather Local Server (ALS) is a general-purpose, cross-platform weather data collection, processing, and distribution application.

The project aims to revive and modernize the original ALS application while preserving its usefulness to existing users and supporting additional integrations.

Astronomical observatories are an important supported use case, but ALS must remain a general-purpose weather server.

## 2. Core Design Principles

- Preserve backward compatibility wherever reasonably practical.
- Prioritize reliability, maintainability, security, and correctness.
- Favor incremental modernization over wholesale rewrites.
- Support local operation without internet connectivity.
- Maintain a single deployable application with clearly defined internal components.
- Avoid unnecessary architectural complexity.
- Never fabricate missing or invalid weather measurements.
- Keep core weather processing independent of external integrations.

### Network policy

- Keep ALS network-policy neutral for diverse deployments. Do not impose source or destination IP, subnet or VLAN restrictions in the application or distributed service defaults.
- Keep listener addresses, ports and integration endpoints configurable. Never hardcode deployment-specific addresses in application logic or distributed defaults.
- Deployment administrators own network security and firewall policy. Firewall examples are optional guidance. Reverse proxies are optional. The supervised VM's port-based UFW policy applies only to that VM.
- Document the shared, unauthenticated HTTP listener and recommend against public Internet exposure. Reachable clients can submit observations and interact with enabled services.
- Retain application-level validation, credential protection, least privilege and non-network service hardening regardless of deployment policy.

## 3. Supported Platforms

- Target .NET 10 LTS.
- Support Windows x64, Linux x64, and Linux ARM64.
- Treat Raspberry Pi 4 and Raspberry Pi 5 running a supported 64-bit operating system as first-class deployment platforms.
- Support native installations and Docker deployments.
- Avoid platform-specific dependencies unless explicitly justified and approved.

## 4. Weather Data Collection

- Preserve the existing Ambient Weather local HTTP receiver.
- Verify the native Ambient Weather customized server default path and query delimiter on target firmware before implementation. Use that verified path as the default for new installations and retain `/api/ambientweather/metrics` for existing clients.
- Make the ingestion path configurable by command-line flag, configuration file and environment variable. Preserve all other existing defaults and explicit settings.
- Preserve optional Ambient Weather cloud API support.
- Maintain compatibility with previously supported weather stations.
- Establish verified support for the Ambient Weather WS-5000 and its optional sensors.
- Validate protocol behavior against actual weather station packets.
- Do not assume undocumented sensor field names, units, or behavior.
- Maintain sanitized packet fixtures for regression testing.

## 5. Weather Data Architecture

Maintain an authoritative, thread-safe weather state independent of any individual integration.

The core application should provide:

- Validated weather observations.
- Consistent measurement units.
- Observation and receipt timestamps.
- Per-sensor freshness tracking.
- Sensor availability and health information.
- Atomic weather snapshots.
- Configurable station identification.
- Explicit handling of missing, invalid, duplicate, stale, and out-of-order observations.

Local and cloud observations must retain independent source and freshness information.

Normalize timestamps to UTC internally using the source's timestamp format and units. Keep historical lightning event time separate from packet freshness and detector health. Model lightning distance as a nullable numeric measurement with explicit, verified units.

## 6. Optional Integrations

Integrations must be independently configurable.

Planned integrations include:

| Integration | Default for new installations |
|---|---|
| Prometheus | Disabled |
| Ambient Weather cloud | Disabled |
| InfluxDB | Disabled |
| REST API | Disabled |
| ASCOM Alpaca | Disabled |

Preserve existing installation behavior when migrating configuration.

ASCOM Alpaca ObservingConditions and SafetyMonitor must be independently configurable within the Alpaca integration.

Disabled integrations must not:

- Require credentials.
- Establish external network connections.
- Start unnecessary background services.
- Interfere with core weather processing.

Failures in optional integrations must not interrupt weather ingestion or other integrations.

The existing weather ingestion endpoint is part of the core application and is not controlled by the optional REST API setting.

## 7. ASCOM Alpaca

When implemented:

- Follow official ASCOM Alpaca specifications.
- Support device discovery and management.
- Implement ObservingConditions and SafetyMonitor as separate devices.
- Use ASCOM-defined measurement units and error responses.
- Return appropriate unsupported-property responses for unavailable measurements.
- Validate interoperability using ASCOM conformance tools and NINA.
- Do not require Windows COM components on the ALS server.

## 8. Observatory Safety

Safety evaluation must be deterministic, configurable, and independently testable.

When SafetyMonitor is enabled:

- Default to unsafe during initialization.
- Treat stale or missing required sensor data as unsafe.
- Treat invalid safety configuration as unsafe.
- Treat safety evaluation failures as unsafe.
- Support configurable weather thresholds.
- Support lightning detection and configurable recovery periods.
- Support hysteresis and sustained safe recovery periods.
- Preserve applicable safety holds across application restarts.
- Provide machine-readable reasons for unsafe conditions.
- Never allow optional telemetry or notification failures to influence safety decisions.

A safe state must be positively established using valid, sufficiently recent observations.

Do not claim that ALS alone guarantees observatory safety. Network failures, host failures, and client behavior must be independently evaluated.

## 9. Security

- Never commit credentials, API keys, station passkeys, or other secrets.
- Sanitize logs, metrics, diagnostic output, and test fixtures.
- Apply least-privilege principles.
- Minimize unnecessary network exposure.
- Review dependency vulnerabilities.
- Use bounded timeouts, queues, retries, and resource consumption.
- Ensure local weather collection does not depend on external release checks or optional internet services.

### Repository privacy

- Keep the repository deployment-neutral. Follow CONTRIBUTING.md and the release review in project-docs/RELEASE_REVIEW.md.
- Keep live configurations, captures, logs, backups and original commissioning evidence outside the checkout in owner-only storage. Ignored files are still local disclosure risks.
- Never include personal paths, addresses, topology, locations, station or device identities, credentials or data source identifiers in source, examples, tests, reports, media or automation. Preserve public attribution and Git authorship.
- Use documentation networks, reserved example domains, synthetic identifiers and credential file references. Preserve protocol defaults and loopback. Sanitize fixture metadata and timestamps while retaining regression behavior.
- Run the privacy checks before committing. Never print suspect values or put them in checks, issue reports or command arguments. Report locations privately and obtain explicit approval for any history rewrite.

## 10. Coding Standards

- Follow established C# and .NET conventions.
- Enable nullable reference types where practical.
- Prefer dependency injection and explicit interfaces.
- Use asynchronous, cancellation-aware operations where appropriate.
- Avoid unnecessary static mutable state.
- Use injectable time providers for time-dependent behavior.
- Prefer immutable weather snapshots.
- Keep dependencies current, justified, and license-compatible.
- Avoid unrelated refactoring during focused development tasks.
- Preserve existing public interfaces and metric names unless changes are explicitly approved.

## 11. Testing

Establish a reproducible baseline before modifying application behavior.

Formal regression verification must use a clean, isolated workspace created from the exact intended repository state. Restore dependencies in that workspace before building. Verify the tested source and test files match the intended repository state, with no stale files or build artifacts. Run the full, unfiltered regression suite. Never use test exclusions to conceal failures or present a filtered run as a full-suite pass.

All functional changes must include appropriate automated tests.

Whenever application behavior, public contracts, configuration, packaging or deployment behavior changes, review and update all affected regression tests in the same implementation commit. This includes hosted CI test harnesses, container regression scripts and integration tests. Local NUnit success alone does not establish compatibility with hosted regression harnesses.

Testing should cover:

- Weather packet parsing.
- Measurement validation and conversion.
- Missing and invalid sensor values.
- Timestamp handling.
- Lightning detector behavior.
- Sensor freshness.
- Concurrent weather observations.
- Optional integration failures.
- Safety state transitions.
- Application restart and recovery.
- Network and station communication failures.
- Platform compatibility.

Safety-related failure scenarios take precedence over aggregate code coverage percentages.

Do not report tests as passing unless they were actually executed successfully.

## 12. Git and Version Control

- Keep changes focused and reviewable.
- Use descriptive commit messages.
- Do not commit unrelated changes.
- Do not commit generated build artifacts or secrets.
- Do not overwrite or discard existing user changes.
- Do not commit, push, merge, tag, or publish releases without explicit authorization.
- Do not perform destructive Git operations without explicit authorization.
- Preserve upstream history and attribution.

## 13. Documentation

Maintain accurate documentation for:

- Project architecture.
- Development roadmap.
- Configuration options and defaults.
- Supported weather stations and sensors.
- Installation and deployment.
- Optional integrations.
- Testing and acceptance criteria.
- Known limitations.
- Version history and migration requirements.

In summaries, validation reports, review requests and other repository work reports, identify files using exact repository-relative paths. Do not substitute absolute workspace paths, shortened names or directory-only references when naming a file.

Update relevant documentation when application behavior changes.

Before implementation, review `project-docs/REQUIREMENTS.md` and the relevant authoritative
source documents. When approved behavior changes, update the affected
requirements and source-to-verification traceability in the same change. Obtain
maintainer approval before changing an established requirement. Preserve stable
requirement identifiers; do not reuse or renumber identifiers when wording or
status changes. Whenever production source files are added, moved or renamed,
check `.dockerignore` and the Docker build context allowlist for the required
source and build inputs.

## 14. Licensing

- Preserve the original GPL version 3 license and applicable copyright notices.
- Preserve upstream attribution.
- Review licensing compatibility before introducing dependencies.
- Do not change the project license without explicit authorization.

## 15. Development Workflow

Before implementing a task:

1. Review `project-docs/REQUIREMENTS.md`, relevant source code and project documentation.
2. Identify affected components and existing behavior.
3. Identify assumptions, compatibility risks, and dependencies.
4. Propose an implementation approach for significant architectural changes.

During implementation:

1. Make focused changes.
2. Add or update appropriate tests.
3. Preserve unrelated functionality.
4. Update relevant documentation.

After implementation:

1. Build the affected projects.
2. Execute relevant tests.
3. Review the resulting changes.
4. Report modified files, validation results, unresolved issues, and assumptions.

Do not silently expand the scope of an assigned task.

## 16. Project Authority

The repository maintainer determines project direction, feature priorities, architectural decisions, and release readiness.

Development agents must distinguish verified findings from assumptions and must not independently introduce major architectural changes, dependencies, or features without approval.

When requirements are ambiguous, request clarification rather than inventing requirements.
