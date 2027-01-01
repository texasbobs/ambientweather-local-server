---
layout: default
title: Docker
parent: Installation
nav_order: 0
---

# Docker

Build the modernized image from a reviewed checkout. The Dockerfile pins the .NET 10 SDK and ASP.NET Core runtime to reviewed servicing tags and multi-platform manifest digests, and uses the committed NuGet lockfiles in locked mode. The default local build targets the host architecture:

```bash
docker build --pull --file docker/Dockerfile --tag ambient-weather-local-server:local .
```

The repository Compose file builds from the local checkout. Set absolute host paths for configuration, persistent application data and optional output/log files before starting it. Keep all three paths outside the repository. On Linux, the data and output directories must be writable by UID/GID 1017; create them and set ownership before launch. The configuration file must be readable by UID/GID 1017 and is mounted read-only.

For an upgrade, stop the existing ALS container, deploy the new image and start it. Do not run old and new ALS versions concurrently. Preserve the existing configuration and persistent data mounts, and check the version's release notes for required configuration changes or migration instructions. Administrators select their container management, backup and rollback procedures; ALS does not automatically migrate configuration or safety state.

```bash
export ALS_CONFIG_FILE=/srv/als/configuration.local.json
export ALS_DATA_DIR=/srv/als/data
export ALS_OUTPUT_DIR=/srv/als/output
sudo install -d -o 1017 -g 1017 -m 0770 "$ALS_DATA_DIR" "$ALS_OUTPUT_DIR"
docker compose --file docker/docker-compose.yaml up --build --detach
```

Keep existing data at `/app/data` and existing output/log files at `/app/output` when migrating. This preserves those container paths across replacements. On Docker Desktop, check the host ACLs and bind-mount permissions for the same numeric container identity.

The plain Ubuntu Noble chiseled runtime starts `/app/api/Api` directly as UID/GID 1017. There is no shell wrapper; .NET receives Docker's termination signal as PID 1. The API reads `/app/configuration.local.json` and writes persistent safety state under `/app/data`; configured file logs use `/app/output`. Mount configuration read-only and keep both data and output paths persistent. No shell, ICU, timezone database, util-linux or profiling binary is installed. ALS uses invariant parsing and UTC timestamps. The system CA bundle is present for normal HTTPS certificate validation.

The Compose port mapping listens on the host's default interfaces. The HTTP listener has no built-in authentication or access control; reachable clients can submit observations and interact with enabled services. Do not expose it to the public Internet. Deployment administrators own network and firewall controls.

The pull request workflow builds and tests AMD64 and ARM64 containers without publishing. The maintainer confirmed hosted distribution execution passed for both architectures after revision `5d7c1e25d7a9a366d805adcdf4dfd0fd245964fc`. It creates CycloneDX SBOMs and runs a full-severity Trivy vulnerability and secret scan against each final image. Review Dependabot digest updates with the .NET servicing release and scan artifacts before merging. A successful workflow is not public release approval. Physical Raspberry Pi qualification is deferred until after public preview; Docker Desktop bind-mount and exact release-candidate image review remain separate checks.
