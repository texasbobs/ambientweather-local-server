---
layout: default
title: Configure AmbientWeather Console
parent: Install
nav_order: 2
---

# Configure an Ambient Weather console

Console firmware and custom-server menus vary by model and firmware. Check the current [Ambient Weather firmware guidance](https://ambientweather.com/faqs/question/view/id/1415/) and your console manual. The firmware minimums previously listed here are historical and are not a verified compatibility matrix.

On the console, enter the reachable address of your ALS listener, its configured port and a supported upload path. The application default listener is `http://*:8080`. The compatibility ingestion path is `/api/ambientweather/metrics`. Some firmware requires a trailing `?` in its custom-server URL; follow the console’s field format. ALS configuration stores the path without the query delimiter. The firmware’s factory path and delimiter are not universal. Verify them for your exact console before relying on defaults.

Save the setting and check the [REST or metrics status](https://github.com/philosowaffle/ambientweather-local-server/blob/main/project-docs/REST_API.md) when enabled, or the process logs and Prometheus output. Confirm that observation timestamps, units, sensor availability and reporting cadence look reasonable. The receiver accepts HTTP uploads independently of the optional REST API switch.

ALS has sanitized WS-5000 fixture coverage and supervised live verification. This does not establish every firmware version or optional sensor combination. See [verified protocol evidence](https://github.com/philosowaffle/ambientweather-local-server/blob/main/project-docs/PHASE3_ARCHITECTURE.md) and retain unknown or unverified measurements as qualification items.
