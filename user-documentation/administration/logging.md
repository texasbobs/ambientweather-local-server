---
layout: default
title: Logging and diagnostics
parent: Administration
nav_order: 1
---

# Logging and diagnostics

Configure Observability:Serilog to choose console, local file or Grafana Loki sinks. Without configured sinks you may see little output; do not infer that a quiet process is dead. Startup errors use fixed messages to avoid exposing supplied values. Framework request/model logs and exception-bearing events are filtered; verbose configuration does not restore raw request logging.

```json
{"Observability":{"Serilog":{"Using":["Serilog.Sinks.Console","Serilog.Sinks.File"],"MinimumLevel":{"Default":"Information","Override":{"Microsoft":"Warning"}},"WriteTo":[{"Name":"Console"},{"Name":"File","Args":{"path":"./output/logs.txt","rollingInterval":"Day","retainedFileCountLimit":7}}]}}}
```

Create a writable output directory and review retention/disk use. Paths are relative to the working directory. Restart after changes. File sink supports path, rollingInterval (Infinite, Year, Month, Day, Hour, Minute), retainedFileCountLimit, fileSizeLimitBytes and rollOnFileSizeLimit. These are Serilog sink parameters, not a separate ALS configuration schema. See [Serilog File](https://github.com/serilog/serilog-sinks-file) for the installed sink contract.

For remote Loki use Name GrafanaLoki and Args:uri. Optional labels, filtrationMode, filtrationLabels, createLevelLabel and textFormatter belong to the sink. Do not copy credentials into public examples; secure the connection and destination independently. See [Loki sink](https://github.com/serilog-contrib/serilog-sinks-grafana-loki). No Loki service is required for local logs.

Optional OTLP traces use Observability:Traces:Enabled, AgentHost and AgentPort; the exporter sends ALS operation spans to /v1/traces using HTTP/protobuf. Default port is 4318 when not supplied. Host/runtime resource metadata can disclose machine details: protect the destination and retained traces. Trace export is not required for ingestion or safety. Logs and traces are not substitutes for source health.

To share diagnostics, retain the application version, fixed error category, enabled integration names and a synthetic reproduction. Remove hostnames, paths, MACs, station identities, cloud keys, token contents and real weather/location data. Never post raw captures or complete process environments.
