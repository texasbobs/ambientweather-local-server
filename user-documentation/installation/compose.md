---
layout: default
title: Docker Compose
parent: Installation
nav_order: 5
---

# Docker Compose

Install Docker with the Compose plugin and confirm `docker compose version`. This is a deployment example using the published versioned image; it does not build development source.

Download [docker-compose.yaml]({% link examples/docker-compose.yaml %}) and [minimal-local.json]({% link examples/minimal-local.json %}) into a private directory. Rename the JSON file to `configuration.local.json`, review station binding/listener and configure your [weather station]({% link installation/setup-ambientweather-console.md %}) before starting.

```sh
docker compose config --quiet
docker compose pull
docker compose up -d
docker compose ps
docker compose logs als
curl -fsS http://127.0.0.1:8080/api/v1/status
```

A syntax check does not prove the image exists or can execute. Pull requires preview publication. Verify station data separately, then stop with `docker compose stop --timeout 30`. To upgrade, stop, update the explicit version after reviewing release notes, pull and `up -d`. Preserve volumes; do not use `down --volumes` to troubleshoot persistence.

## Optional integrations and credentials

The minimal JSON enables REST and Prometheus only. Merge the [InfluxDB example]({% link examples/influxdb.json %}) into it to add archival, create a private `secrets/influxdb-auth` file and uncomment its read-only mount. On Unix the token file must have owner-only permissions and be readable by container UID 1017. The commented UDP port enables discovery only when Alpaca is configured; HTTP and UDP requirements remain independent. Keep credentials out of this YAML, source control, shell command text and screenshots.

The named volumes preserve application data and output. Administrator backup, service registration and network layout are deployment choices. For bind mounts or Windows ACL problems see [Docker CLI]({% link installation/docker.md %}). Actual Compose execution with the final image remains necessary before treating this example as operationally verified.
