---
layout: default
title: Ambient Weather Network
parent: Weather Station Setup
nav_order: 5
---

# Ambient Weather Network

Ambient Weather Network collection is optional and independent of direct console uploads. It fetches account/device data from the cloud, keeps source=cloud separate and does not merge it with source=local. Local ingestion continues when cloud polling is off or unavailable.

## Configure

Obtain your application and user API keys from Ambient Weather Network. Store them privately in configuration or supply them through the process environment. The [cloud example]({% link examples/cloud.json %}) leaves polling disabled intentionally; fill both keys and set EnrichFromAmbientWeatherNetwork true to activate it.

```json
{"AmbientWeather":{"EnrichFromAmbientWeatherNetwork":false,"PollingFrequencySeconds":60,"UserApiKey":"","ApplicationKey":""}}
```

Keys are required only when enabled; the polling interval is an unsigned integer, 1–65535 seconds. Keep API limits in mind when selecting it. Cloud-bound Alpaca and InfluxDB also require explicit Weather:Stations CloudMac bindings. Restart after changing these settings.

## Verify and troubleshoot

With REST enabled inspect status ambientWeather and select `source=cloud` on station requests. `registered` means the collector was registered, not that the last poll succeeded. Check contact, observation times and available fields. Missing credentials or invalid frequency leave polling inactive; transport errors do not justify substituting local values.

Not all upstream cloud response shapes are supported. Cloud and local timestamp formats and some field meanings differ; indoor PM10 and hourly rainfall are examples. Verify your actual account/device response before depending on an optional field. The comprehensive cloud compatibility review remains outstanding before the stable release. Do not use cloud collection for unattended safety without separately commissioning latency, freshness and client behavior.
