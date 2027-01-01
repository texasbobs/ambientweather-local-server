---
layout: default
title: Downloads and Examples
nav_order: 9
---

# Downloads and Examples

Download the configuration files below as source examples; copy one to configuration.local.json or merge reviewed sections. The minimal example enables REST/Prometheus and assumes one anonymous local sender. Every identity is synthetic. Replace private bindings locally and keep synthetic data out of operational archives and safety instances.

| File | Use |
|---|---|
| [minimal-local.json]({% link examples/minimal-local.json %}) | First local observation with REST/metrics |
| [reference.json]({% link examples/reference.json %}) | Combined ordinary sections; cloud, InfluxDB, Alpaca and tracing disabled |
| [rest.json]({% link examples/rest.json %}) | REST section |
| [prometheus.json]({% link examples/prometheus.json %}) | Prometheus section |
| [observing-conditions.json]({% link examples/observing-conditions.json %}) | Synthetic single-source Alpaca example; replace GUID for your installation |
| [influxdb.json]({% link examples/influxdb.json %}) | HTTPS archive with external private token file; destination must be supplied |
| [cloud.json]({% link examples/cloud.json %}) | Cloud section disabled until you privately supply credentials |
| [safety-bench.json]({% link examples/safety-bench.json %}) | Illustrative safety policy; disabled and not operating thresholds |
| [safety-bench-windows.json]({% link examples/safety-bench-windows.json %}) | Same illustrative policy with a Windows-local persistent state path |
| [docker-compose.yaml]({% link examples/docker-compose.yaml %}) | User deployment, versioned GHCR pull, configuration mount and persistent volumes |

The planned preview packages are als-win-x64-1.0.0-preview.1.zip, als-linux-x64-1.0.0-preview.1.tar.gz and als-linux-arm64-1.0.0-preview.1.tar.gz with checksum and manifest sidecars. The planned image tag is ghcr.io/texasbobs/ambientweather-local-server:1.0.0-preview.1. Check [Releases](https://github.com/texasbobs/ambientweather-local-server/releases) and package publication before attempting downloads/pulls; these names do not assert current availability. No latest tag is authorized for this preview.

## Synthetic weather emulator

A periodic synthetic weather emulator is a required future test aid, but its detailed design still requires maintainer approval before implementation. No emulator download or command is advertised here. The one-shot isolated test in Getting Started is not that deliverable. Until available, use a separate test instance, station identity, archive and storage; never inject synthetic reports into an operational safety or weather dataset.
