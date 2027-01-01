---
layout: default
title: Verifying observations
parent: Weather Station Setup
nav_order: 4
---

# Verifying observations

Enable REST, restart and query `/api/v1/weather/stations`. Use the returned ID and explicit source:

```sh
curl -fsS http://127.0.0.1:8080/api/v1/weather/stations
curl -fsS 'http://127.0.0.1:8080/api/v1/weather/stations/example-station/current?source=local'
curl -fsS 'http://127.0.0.1:8080/api/v1/weather/stations/example-station/health?source=local'
```

Verify the source timestamp, expected units, sensor availability and update cadence over several reports. A current snapshot can contain mixed-age values. Health reports distinguish contact receipt from each valid sensor observation; repeated packets do not necessarily renew a measurement. Exact age expiry is stale. Local default age is 180 seconds; cloud default is three polling intervals plus 60 seconds, with optional per-family overrides.

If absent, confirm console host, port, path and query delimiter, HTTP reachability, station admission and UTC clock. A station can be configured but awaiting observations. Wrong source returns source_unavailable; malformed or repeated source arguments return invalid_source. Do not point synthetic tests at your operational station, archive or safety instance.
