---
layout: default
title: HTTP endpoint reference
parent: Reference
nav_order: 2
---

# HTTP endpoint reference

| Route | Methods | Availability |
|---|---|---|
| Configured ingestion path, default /api/ambientweather/metrics | GET | Core local receiver, independent of optional REST |
| /metrics | GET | Prometheus enabled |
| /api/v1/status | GET | REST enabled |
| /api/v1/weather/stations | GET | REST enabled |
| /api/v1/weather/stations/{id} | GET | REST enabled |
| /api/v1/weather/stations/{id}/current | GET | REST enabled; exactly one source query |
| /api/v1/weather/stations/{id}/health | GET | REST enabled; exactly one source query |
| /swagger/v1/swagger.json | GET | Documentation:OpenApiEnabled |
| /swagger | GET | Both SwaggerUIEnabled and OpenApiEnabled |
| /management/apiversions, /management/v1/description, /management/v1/configureddevices | GET | Valid enabled Alpaca device |
| /setup and /setup/v1/{device}/{number}/setup | GET | Alpaca setup guidance; no web editor |
| /api/v1/observingconditions/{number}/{member} | GET/PUT by member | Valid ObservingConditions registration |
| /api/v1/safetymonitor/{number}/{member} | GET/PUT by member | Valid SafetyMonitor registration |

See [REST]({% link integrations/rest.md %}) for JSON schemas, sources, status and error codes; [Alpaca]({% link reference/alpaca.md %}) for transaction envelopes and supported members. Local upload success has an empty body; do not parse it as a weather snapshot. Unknown routes/methods use host routing errors, not necessarily the REST JSON error shape. OpenAPI documents only the routes currently registered; enabling it is optional.
