---
layout: default
title: What is ALS?
parent: Introduction
nav_order: 1
---

# What is ALS?

Ambient Weather Local Server (ALS) is a self-hosted weather collection and integration service. An Ambient Weather console can send local observations to ALS over HTTP. ALS validates the incoming measurements, keeps current weather state while running, and can make that weather available to local applications.

ALS can also collect Ambient Weather Network cloud data when that option is enabled and configured. Local console ingestion does not depend on cloud access, and cloud readings are not merged with local station readings.

ALS is intended for weather station owners and operators who want to collect observations on a host they manage. It is a general-purpose weather server; observatories are one possible use case.

The application keeps current weather in memory; it is not a historical database. Optional InfluxDB v2 integration can archive observations when configured. Each other integration can be enabled separately.

See [Features and capabilities]({% link introduction/features-and-capabilities.md %}) for available outputs, or [Getting Started]({% link getting-started.md %}) for the next step.
