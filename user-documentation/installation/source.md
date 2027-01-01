---
layout: default
title: Build from source
parent: Installation
nav_order: 6
---

# Build from source

This developer alternative requires the SDK selected by root `global.json` (10.0.405, latest patch within its feature band, no prerelease selection), Git and the operating-system build prerequisites. Ordinary native users should use self-contained packages.

```sh
git clone https://github.com/texasbobs/ambientweather-local-server.git
cd ambientweather-local-server
git checkout develop
dotnet --version
dotnet restore src/AmbientWeatherLocalServer.sln --locked-mode -m:1
dotnet build src/AmbientWeatherLocalServer.sln --configuration Release --no-restore -m:1
```

Copy a reviewed example to `configuration.local.json` in the repository root, configure your weather station, then start:

```sh
dotnet run --project src/Api/Api.csproj --configuration Release --no-build --no-restore
```

The working directory determines configuration and relative data paths. Use private secret files outside the checkout. Ctrl+C stops the foreground process. Verify REST and ingestion using [Getting Started]({% link getting-started.md %}). Restore failures require compatible SDK/cache/network access; an offline restore does not establish dependency security clearance. A developer build reports a development version unless release tooling supplies a version.
