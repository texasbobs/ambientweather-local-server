---
layout: default
title: Docker
parent: Install
nav_order: 0
---

# Docker

This project retains Docker images published by the original upstream project. Their build contents and current tags have not been qualified as modernized releases. Do not assume that `stable` or `latest` contains the current ALS source or security documentation. Public image and layer inspection remains a release gate.

For a modernized build, build from a reviewed source revision with the repository [Dockerfile](https://github.com/philosowaffle/ambientweather-local-server/blob/main/docker/Dockerfile), after checking its [release inputs](../RELEASE_REVIEW.md). No modernized public image is currently designated production-ready. Verify supported target architecture, image digest and release evidence before use. The Dockerfile accepts a reviewed source tree as its build context. Build the container from the repository root with `docker build -f docker/Dockerfile -t als:local .`. This command builds the application for the local Docker target. It does not publish a multi-architecture image or qualify production use.

The repository compose example is [docker/docker-compose.yaml](https://github.com/philosowaffle/ambientweather-local-server/blob/main/docker/docker-compose.yaml). It refers to an inherited upstream `latest` image, maps host port 8001 to container port 8080, and does not mount configuration. Treat it as a legacy example, not a secure or current production recipe. Review and edit it before use. The container listener defaults to all interfaces and is unauthenticated. Deployment administrators own network controls.

For a local modernized container, prepare a private configuration file outside the repository and mount it read-only at `/app/configuration.local.json`. Keep credentials in protected files and mount them separately at the configured token path. Avoid putting secrets in image layers, build arguments or source control. The container runs as an unprivileged identity, so confirm mounted-file ownership and read access for that identity.

See [configuration](../configuration/index.md) for settings and [installation status](index.md) for platform qualification. Docker multi-architecture and full image qualification remain open.
