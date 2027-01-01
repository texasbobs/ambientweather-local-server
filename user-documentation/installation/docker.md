---
layout: default
title: Docker CLI
parent: Installation
nav_order: 4
---

# Docker CLI

## Prerequisites and availability

Use Docker with Linux containers on AMD64 or ARM64. The approved versioned image is `ghcr.io/texasbobs/ambientweather-local-server:1.0.0-preview.1`. Run the pull procedure only after that version is published; a missing image is not a reason to substitute `latest`. ALS does not require a separate database container.

## Configure ALS and the station

Download the [minimal configuration]({% link examples/minimal-local.json %}), review its single-sender binding, and save it as `configuration.local.json` in a private directory. Enable only the integrations needed. Then configure your [weather console]({% link installation/setup-ambientweather-console.md %}) with the Docker host's reachable address and TCP port 8080.

## Pull and start

These commands use a POSIX shell. In PowerShell replace `$(pwd)` with the absolute configuration directory.

```sh
docker pull ghcr.io/texasbobs/ambientweather-local-server:1.0.0-preview.1
docker volume create als-data
docker volume create als-output
docker run -d --name als -p 8080:8080 --mount type=bind,src="$(pwd)/configuration.local.json",dst=/app/configuration.local.json,readonly --mount source=als-data,target=/app/data --mount source=als-output,target=/app/output ghcr.io/texasbobs/ambientweather-local-server:1.0.0-preview.1
```

The image runs as UID/GID 1017. Bind-mounted files must be readable by that identity; persistent directories must be writable. Named volumes use the image's prepared directory permissions. Do not resolve permission problems by running as root. Mount an InfluxDB token separately, read-only, if enabled. Set Safety:State:Directory under `/app/data` if using persistent safety state. The image's inherited example configuration enables optional outputs, so always mount your reviewed configuration.

## Verify and stop

```sh
docker logs als
docker inspect als --format '{% raw %}{{.State.Status}}{% endraw %}'
curl -fsS http://127.0.0.1:8080/api/v1/status
docker stop --time 30 als
```

Expect `running` from inspect and REST `apiVersion: "v1"` with REST enabled. Verify a real observation as in [Getting Started]({% link getting-started.md %}). The chiseled container has no interactive shell or curl; run checks on the host. Docker stop sends the termination signal to ALS; confirm exit before replacement.

For upgrades stop ALS, remove the stopped container, pull the approved replacement and start it with the same configuration and volumes. Do not delete volumes to clear safety obligations. Port publishing uses the host's default interfaces; administrators choose network controls. Optional Alpaca discovery needs UDP 32227 and may not traverse bridge networks or broadcasts; direct address entry is often simpler.

On failure check image availability, platform, port conflicts, configuration mount type (file, not directory), UID permissions and logs. Do not assume a started container has ingested any weather.
