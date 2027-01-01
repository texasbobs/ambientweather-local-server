---
layout: default
title: System architecture
parent: Introduction
nav_order: 3
---

# System architecture

ALS runs as one application. Local console uploads and optional Ambient Weather Network cloud collection use separate data paths. ALS keeps the resulting local and cloud readings as separate sources.

![ALS diagram: a local Ambient Weather console and optional Ambient Weather Network cloud collection feed separate local and cloud data paths in ALS. Prometheus metrics identify the source, REST weather requests select a source, InfluxDB keeps source series separate, and Alpaca devices use configured station and source bindings.]({% link images/als-architecture.svg %})

The local HTTP receiver is part of ALS itself. Cloud data collection is optional. Prometheus, REST API, InfluxDB v2, and ASCOM Alpaca interfaces can be enabled independently; none is required to receive local station observations. Prometheus metrics identify whether readings came from local or cloud data. REST weather and health requests select one source at a time. InfluxDB stores local and cloud observations as separate source series. Each Alpaca device uses its configured station and source binding.

ALS keeps current weather in memory. Restarting the application clears current readings. InfluxDB v2 can store historical observations when configured.
