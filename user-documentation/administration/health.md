---
layout: default
title: Health and status
parent: Administration
nav_order: 2
---

# Health and status

Enable REST for /api/v1/status, station discovery and per-source health, or Prometheus for /metrics. Disabled REST does not disable ingestion. A 200 status response proves HTTP handling; it does not prove a collector succeeded, every sensor is fresh or safety is clear.

Check registration state, source contact and sensor observation age separately. Use [REST diagnostics]({% link integrations/rest.md %}) to interpret availability, validity and trustedTiming. For InfluxDB inspect queue, success, dropped and uncertain counters. For Alpaca inspect configureddevices, connected state and protocol ErrorNumber even when HTTP is 200. Monitor process exit and storage errors using your chosen operating tools.

## Routine checks

After startup verify version, expected integrations, selected station/source, several fresh reports and intended archival/scraping. After changing configuration repeat these checks. Preserve synthetic test segregation. Alert thresholds and communication-loss deadlines are deployment decisions; an old safe result is invalid after loss of ALS communication.
