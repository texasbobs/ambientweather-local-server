---
layout: default
title: Integrations
nav_order: 6
has_children: true
---

# Integrations

Enable only the outputs you need. Each integration is optional and independently configurable; failures in one do not make another a weather source. Prometheus provides monitoring metrics, InfluxDB stores an archive, REST exposes current values and diagnostics, and Alpaca serves weather and experimental safety devices.

Ambient Weather Network is a separate optional [collection source]({% link integrations/cloud.md %}), not an output or local-data enrichment step. Local and cloud observations are never merged. See [measurement semantics]({% link reference/measurements.md %}) before comparing outputs.
