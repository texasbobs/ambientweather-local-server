---
layout: default
title: Features and capabilities
parent: Introduction
nav_order: 2
---

# Features and capabilities

ALS receives local weather uploads from compatible Ambient Weather consoles and validates the measurements it can use. Ambient Weather Network cloud data collection is a separate option. ALS keeps local and cloud readings as separate sources rather than combining them.

The following integrations can be enabled independently. They are disabled by default for new installations.

| Integration | What it provides |
|---|---|
| Prometheus | Weather and application metrics for monitoring systems. |
| REST API | Status, station discovery, current weather and health information. |
| InfluxDB v2 | Optional archival of observations to a configured database. |
| ASCOM Alpaca ObservingConditions | Supported weather properties for compatible clients. |
| ASCOM Alpaca SafetyMonitor | Experimental safety status integration. It is disabled by default and is not intended for unattended safety decisions or lightning protection. |

The local receiver does not require a metrics service, database, observatory client or cloud connection. For current metrics and measurement information, see [Metrics]({% link integrations/metrics.md %}).

The HTTP listener has no client authentication. Keep ALS on a trusted network and use administrator-managed network controls; ALS does not impose IP, subnet or VLAN restrictions.
