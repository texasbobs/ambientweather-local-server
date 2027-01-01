# Ambient Weather Local Server

Ambient Weather Local Server (ALS) is a self-hosted weather data collection and integration application for Ambient Weather personal weather stations.

Collect weather observations directly from a compatible weather station, store historical measurements in InfluxDB when configured, monitor conditions through optional Prometheus metrics, access current weather through an optional REST API, and connect ASCOM Alpaca-compatible applications.

Run ALS on Windows, Linux, or Docker, with independently configurable integrations to suit your environment.

**[User manual](user-documentation/index.md) · [Getting Started](user-documentation/getting-started.md) · [Installation options](user-documentation/installation/index.md)**

## How ALS works

![Separate local and cloud data paths in ALS. Prometheus labels the source, REST requests select one source, InfluxDB stores separate source series, and Alpaca devices use station and source bindings.](user-documentation/images/als-architecture.svg)

ALS keeps current weather in memory. It is not a historical database. InfluxDB can archive observations when enabled and configured. Local console observations and cloud observations remain separate sources.

## Features

| Capability | What it does |
|---|---|
| Local station receiver | Receives weather uploads from compatible Ambient Weather consoles over HTTP. |
| Ambient Weather Network | Optionally collects cloud data. It is not required for local station uploads. |
| Prometheus | Exposes metrics for monitoring and dashboards. |
| REST API | Provides status, station, current weather, and health information. |
| InfluxDB v2 | Optionally stores historical observations. |
| ASCOM Alpaca ObservingConditions | Makes supported weather properties available to compatible clients. |
| ASCOM Alpaca SafetyMonitor | Experimental, disabled by default, and not yet qualified for unattended safety automation. |

The local receiver works without a database, monitoring server, ASCOM client, or Internet connection. Grafana can be configured separately to read data stored in InfluxDB; it is not part of ALS.

## Installation and downloads

- [Windows x64](user-documentation/installation/windows.md), [Linux x64](user-documentation/installation/linux-x64.md), and [Linux ARM64 / Raspberry Pi](user-documentation/installation/linux-arm64.md)
- [End-to-end quick start](user-documentation/getting-started.md)
- [Docker installation information](user-documentation/installation/docker.md)
- [Docker Compose](user-documentation/installation/compose.md)
- [Configuration reference](user-documentation/configuration/json.md) and [downloadable examples](user-documentation/examples/index.md)
- [Building from source](user-documentation/installation/source.md)
- [Published downloads](https://github.com/texasbobs/ambientweather-local-server/releases)

Version `1.0.0-preview.1` is being prepared as the initial public preview. Check the Releases page for published downloads; this repository does not advertise unpublished build artifacts.

## Weather stations and practical limitations

ALS is designed for compatible Ambient Weather personal weather stations. WS-5000 local uploads are supported. Compatibility can vary with console model, firmware, and optional sensors, and ALS does not claim support for every station configuration. See [Weather Station Setup](user-documentation/installation/setup-ambientweather-console.md) to configure the console's upload destination.

ALS targets Windows x64, Linux x64, and Linux ARM64. Docker images target AMD64 and ARM64. Raspberry Pi 4 and 5 on supported 64-bit operating systems are intended Linux ARM64 platforms, but ALS has not yet been tested on physical Pi 4/5 hardware. macOS is not a supported target.

Ambient Weather Network cloud data collection is optional. Not all upstream cloud response formats are supported.

The default HTTP listener does not authenticate clients. Keep it on a trusted network and apply access controls at the network boundary; ALS does not impose IP, subnet, or VLAN restrictions.

For version-specific configuration changes, consult [`CHANGELOG.md`](CHANGELOG.md) before upgrading. The license is [GNU GPL version 3](LICENSE).

## Project

This project preserves the history and attribution of the original [Ambient Weather Local Server](https://github.com/philosowaffle/ambientweather-local-server) project.

- [Contributing](CONTRIBUTING.md)
- [Security policy](SECURITY.md)
- [Project contributors](https://github.com/texasbobs/ambientweather-local-server/graphs/contributors)
