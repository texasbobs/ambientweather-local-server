---
layout: default
title: Prometheus
parent: Integrations
nav_order: 1
---

# Prometheus

## Enable and scrape

No Prometheus server is required for ALS ingestion. To enable the exporter, merge [prometheus.json]({% link examples/prometheus.json %}) into your configuration and restart:

```json
{"Observability":{"Metrics":{"Enabled":true,"EnableDotNetRuntimeDebugMetrics":false}}}
```

```sh
curl -fsS http://127.0.0.1:8080/metrics
```

A Prometheus server on the same host can scrape with:

```yaml
scrape_configs:
  - job_name: als
    static_configs:
      - targets: ['127.0.0.1:8080']
```

Change the target to the ALS host as reachable from Prometheus; loopback inside a container refers to that container. Inspect `ambientweather_api_build_info` for application version and `ambientweather_api_dateutc` for source observation time in Unix milliseconds. Filter weather series on `source="local"` or `source="cloud"`.

## Metric meanings and freshness

Compatibility weather gauges retain their existing transport units: °F, mph, inches and inHg. They are **not** the normalized REST/InfluxDB units. Labels are type, macAddress, stationType and source; legacy label names do not authorize publishing private device identities. The legacy macAddress/stationType labels can contain source transport identities; protect scrapes and do not publish raw metric captures. Configured station aliases do not universally replace those legacy labels. Gauges retain their last supplied value when a later packet omits a sensor. A successful scrape does not prove a fresh reading; use source time and REST health where enabled. Do not use a gauge alone as a safety verdict.

The [measurement reference]({% link reference/measurements.md %}) includes exact mapping patterns. Unsupported optional transport fields do not acquire Prometheus series just because they appear in the catalog. Zero is a value, not missing data.

## Troubleshooting

404 means metrics may be disabled. Initialization failure leaves local ingestion running and is reported in REST status and fixed warnings. No weather series can mean no accepted reports, wrong source/binding, invalid values or an identity limit. Inspect station health, not only the HTTP response. Runtime debug metrics are optional and can increase diagnostic detail. Tracing and logging are separately configured.
