---
layout: default
title: Multiple stations
parent: Weather Station Setup
nav_order: 3
---

# Multiple stations

Automatic source identities are useful for discovery but may change after restart. Explicit administrative bindings provide stable public station IDs and are required for InfluxDB and Alpaca. Without configured bindings, a local report without an identity uses a shared provisional slot and cannot reliably distinguish multiple anonymous senders.

```json
{"Weather":{"Stations":[{"Id":"example-station","SingleSenderLocal":true}]}}
```

Use this only for one local sender that omits its MAC. For identified senders replace SingleSenderLocal with LocalMac and, if needed, CloudMac. Enter your own identities privately in configuration; never publish them. LocalMac and CloudMac can share one Id but remain independent streams. SingleSenderLocal cannot coexist with LocalMac. Bindings must not overlap; IDs must be unique. Configuring Weather:Stations changes admission for all outputs, so inventory all senders first.

StationLimit defaults to 16 (1–64); MetricIdentityLimit defaults to 64 (1–256). Limits bound memory and metric identity growth. Check status and logs for rejected or unavailable data rather than assuming every upload created a station.
