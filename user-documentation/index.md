---
layout: default
title: Home
nav_order: 0
---

# Home

A self-hosted weather server that receives observations directly from a compatible Ambient Weather console. ALS validates and tracks local observations in memory while it runs; it does not provide a durable historical database. Optional integrations can expose or archive weather data when explicitly enabled.

* The local console receiver is part of the core application and remains available without optional services.
* Prometheus metrics, REST API v1, ASCOM Alpaca, Ambient Weather Network cloud enrichment and InfluxDB output are independently configurable and disabled by default.
* SafetyMonitor is experimental and opt-in; it is not production-qualified.
* The default HTTP listener is unauthenticated. Keep it on a trusted network and do not expose it to the public Internet.

Head on over to the [Install]({% link installation/index.md %}) page to get started!


## Supported platforms

The project targets Windows x64, Linux x64 and Linux ARM64, including Raspberry Pi 4 and 5 on supported 64-bit operating systems. Docker is documented separately. macOS is not a project target. These are supported project targets, not a claim that every target has completed production qualification. See the [installation matrix]({% link installation/index.md %}) and [commissioning status](https://github.com/philosowaffle/ambientweather-local-server/blob/main/project-docs/PHASE8_COMPLETION.md).

## Contributors

Special thanks to all the [contributors](https://github.com/philosowaffle/ambientweather-local-server/graphs/contributors) who have helped improve this project!
