---
layout: default
title: Troubleshooting
parent: Administration
nav_order: 5
---

# Troubleshooting

| Symptom | Check |
|---|---|
| Application exits | Correct native architecture, OS libraries, configuration types and listener port availability |
| Configuration seems ignored | Process working directory, exact key spelling, environment and command-line overrides; restart |
| Console uploads absent | Reachable host, port, path/query delimiter, timestamp, bindings and reporting interval |
| HTTP 200 but no usable weather | Validation, selected station/source, missing values and health timestamps |
| REST or /metrics returns 404 | Enable that output and restart; resolve ingestion route collisions |
| Stale readings | Console clock, delivery delay, polling interval, duplicate observations and per-family age limits |
| Cloud registered but empty | Keys, compatible upstream shape, collector connectivity and account station binding |
| InfluxDB inactive/degraded | Administrative station, TokenFile permissions, HTTPS trust, bucket/org and response/loss counters |
| Alpaca not discovered | HTTP address/port, UDP 32227, bridge/broadcast behavior; try direct address entry |
| Alpaca HTTP 200 but no value | ErrorNumber, connected state, unsupported property, freshness and trusted source timing |
| Safety stays unsafe | Required observations, holds/recovery, policy/identity, persistent storage and client connection; never bypass a veto |
| Container cannot read/write | File mount versus directory, UID 1017 permissions, persistent volume and token ACL |

Reproduce with a private test configuration and synthetic observations. Use a separate destination and storage for tests; do not inject into operational archives or enabled safety clients. See [health]({% link administration/health.md %}) and [logging]({% link administration/logging.md %}) before sharing diagnostic material.
