---
layout: default
title: Platforms and limitations
parent: Reference
nav_order: 4
---

# Platforms and limitations

ALS targets Windows x64, Linux x64 and Linux ARM64, plus Docker AMD64/ARM64. Use a supported .NET 10-compatible OS. Raspberry Pi 4/5 require 64-bit Linux; physical Pi behavior/performance remains unverified. macOS, Windows ARM64 and 32-bit Linux are not supported distributions.

WS-5000 direct local uploads are supported. A compatible customized-server protocol does not establish every model, firmware or optional sensor combination. Ambient Weather Network has additional documented fields and different timestamp/measurement meanings; not every upstream response form is supported.

SafetyMonitor is experimental, default disabled and not qualified for unattended automation. Lightning safety is unavailable. InfluxDB delivery is best effort without durable replay; Prometheus is monitoring output, not an archive. The REST snapshot can retain mixed-age values indefinitely; use health when freshness matters. Local state is in-memory apart from explicit safety reservations. No automatic configuration or safety-state migration is provided.

## Frequently asked questions

**Do I need InfluxDB, Prometheus or cloud access?** No. They are optional integrations. Local ingestion works without them; the best-effort release checker may still attempt an outbound request after startup.

**Why is a measurement missing or zero?** Missing/unusable data is not fabricated. A legitimate zero remains zero; a missing property is different. Compare the selected source's diagnostics.

**Can I use both sources?** Yes, but ALS keeps them independent. Each Alpaca device binds one station/source; REST requests select a source; InfluxDB tags distinguish them; Prometheus labels identify them.

**Does a successful request mean safe weather?** No. HTTP handling, sensor validity/freshness and configured safety evaluation are different signals. Safety clients must independently detect communication loss.

**Where are downloads?** Use this repository's Releases after the approved preview has actually been published. Do not infer availability from the example package names.
