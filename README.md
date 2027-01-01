# Ambient Weather Local Server

**User documentation:** [Documentation home](user-documentation/index.md) · [Getting started](user-documentation/getting-started.md)

[![](https://img.shields.io/static/v1?label=Sponsor&message=%E2%9D%A4&logo=GitHub&color=%23fe8e86)](https://github.com/sponsors/philosowaffle) [![License](https://img.shields.io/github/license/philosowaffle/ambientweather-local-server.svg)](LICENSE)

Ambient Weather Local Server (ALS) is a self-hosted weather server. It receives observations directly from a compatible Ambient Weather console, validates and tracks local and optional cloud observations, and makes weather available to local tools and optional integrations.

## Get started

1. Choose [native installation](user-documentation/installation/index.md) or [Docker](user-documentation/installation/docker.md). Supported project architectures are Windows x64, Linux x64 and Linux ARM64, including Raspberry Pi 4 and 5 on supported 64-bit operating systems. Docker deployments are documented separately. Mac support is not currently a project target.
2. Follow the [console setup guide](user-documentation/installation/setup-ambientweather-console.md). Configure the listener address and port for your network. The compatibility route is `/api/ambientweather/metrics`. Check your console firmware and route behavior against the guide.
3. Start with the local receiver. Optional services default off. Use the [configuration overview](user-documentation/configuration/index.md) and copy only settings you need from the example.

## How ALS works

A single deployable .NET 10 application receives local HTTP uploads and can poll the Ambient Weather Network cloud service. ALS maintains its authoritative local and cloud observation state in memory while the process runs. The state tracks validated measurements, timestamps and sensor freshness. It is not a durable historical database. Optional InfluxDB v2 integration provides historical archival when explicitly configured. Optional output failures are isolated from core ingestion.

Listener addresses, ports and integration endpoints are configurable. ALS does not impose IP, subnet or VLAN access policy. Deployment administrators manage network security. The default HTTP listener is unauthenticated and accepts weather uploads. Do not expose it to the public Internet.

## Integrations

| Integration | Status | Guide |
|---|---|---|
| Ambient Weather local receiver | Implemented; compatibility verified against sanitized WS-5000 fixtures and supervised live operation | [Console setup](user-documentation/installation/setup-ambientweather-console.md) |
| Ambient Weather Network cloud enrichment | Implemented, opt-in; separately configured and not required for local ingestion | [Metrics and configuration](user-documentation/integrations/metrics.md) |
| Prometheus | Implemented, opt-in | [Metrics](user-documentation/integrations/metrics.md) |
| REST API v1 | Implemented, opt-in; includes the lightweight mixed-age current snapshot and detailed health diagnostics | [REST API](project-docs/REST_API.md) |
| ASCOM Alpaca ObservingConditions | Implemented, opt-in; NINA discovery and display verified. External-client reconnection qualification is deferred until after public preview. | [Alpaca and NINA](project-docs/ALPACA.md) |
| InfluxDB v2 | Implemented, opt-in; weather and reported lightning archival accepted in supervised deployment | [InfluxDB schema and setup](project-docs/INFLUXDB.md) |
| Grafana | Connects to InfluxDB as a separately configured client; currently available archived measurements verified | [InfluxDB guide](project-docs/INFLUXDB.md) |
| SafetyMonitor | Experimental, opt-in; deployment and complete operational qualification remain outstanding. Lightning protection awaits Phase 7B | [SafetyMonitor](project-docs/SAFETY_MONITOR.md) |

The lightweight REST current snapshot is implemented. It returns latest available measurement values with one source observation timestamp; measurements can have different ages. Consumers needing per-sensor timing should use `/health`. See the [REST API contract](project-docs/REST_API.md#phase-9-lightweight-snapshot).

## Installation and configuration

- [Installation overview](user-documentation/installation/index.md) links to native and container guides.
- [Build and run from source](user-documentation/installation/source.md) uses the .NET 10 SDK. Windows x64, Linux x64 and Linux ARM64 are supported project targets. Administrators choose service registration and deployment management; see the [release compatibility gate](project-docs/RELEASE_REVIEW.md#distribution-startup-and-compatibility) for current qualification status.
- [Docker setup](user-documentation/installation/docker.md) distinguishes inherited upstream images from source builds. Full image and layer privacy inspection is still an explicit public release gate.
- [Configuration](user-documentation/configuration/index.md) explains JSON, environment variables, command-line precedence and opt-in examples.

Keep actual configuration and credentials outside the repository, use protected credential files where supported, and review the [security and privacy guidance](project-docs/RELEASE_REVIEW.md). Examples are deployment-neutral. There is no default IP allowlist.

## Existing ALS installations

The original ALS project and this modernization share upstream history. Keep configuration and credentials private. For an upgrade, stop the existing application, deploy the new version and start it; concurrent application versions are not required. Preserve the existing supported configuration and persistent safety state. Review the version's release notes for required configuration changes and migration instructions; ALS does not automatically migrate configuration or safety state. Recheck listener address and port, ingestion route, station bindings and enabled integrations against the current [configuration reference](user-documentation/configuration/json.md). Provision credentials through protected files where supported. Do not copy old credentials into a public issue or repository. Historical exposure findings are documented in the [privacy review](project-docs/PRIVACY_AUDIT.md).

## Development and release status

ALS targets .NET 10, Windows x64, Linux x64 and Linux ARM64. Features marked implemented are present in the application. Verification claims are limited to the tests or environments described in their linked guides. Experimental features are not production-qualified. Planned features are not implemented.

The supervised Linux deployment is commissioning evidence, not general production readiness. SafetyMonitor remains disabled by default. External safety-client reconnection and unattended automation commissioning, physical Raspberry Pi qualification, and lightning detector field qualification are deferred until after public preview. Physical power-loss and infrastructure certification are outside ALS application qualification. The seven-day endurance acceptance and applicable software, security, privacy, dependency, CodeQL, Pages, branch-protection and exact release-candidate gates remain open as recorded in the [release review](project-docs/RELEASE_REVIEW.md), [commissioning status](project-docs/PHASE8_COMPLETION.md) and [roadmap](project-docs/ROADMAP.md).

## License and attribution

ALS is distributed under [GNU GPL version 3](LICENSE). This modernization preserves the original ALS project’s upstream history and attribution to [philosowaffle/ambientweather-local-server](https://github.com/philosowaffle/ambientweather-local-server). Contributor recognition remains available through the [project history](https://github.com/philosowaffle/ambientweather-local-server/graphs/contributors).
