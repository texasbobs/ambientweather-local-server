---
layout: default
title: Build from Source
parent: Install
nav_order: 1
---

# Build from Source

To build from source, install the .NET 10 SDK. This guide applies to supported Windows x64, Linux x64 and Linux ARM64 environments. Runtime and service deployment qualification may differ by platform.

## .NET 10

1. Install the latest [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
1. Clone the GitHub repository locally
1. For optional configuration, review `api.configuration.example.json` and copy only the settings you need into `configuration.local.json`.
1. If used, place `configuration.local.json` in the application working directory. Keep it untracked and private.
1. Open a terminal and run the below one-time setup steps:

```bash
cd src/Api
dotnet restore
dotnet build
```

## To run

```bash
dotnet run --project ./src/Api/Api.csproj
```

## Updating

```bash
> git fetch
> git pull
> cd `ambientweather-local-server`
> dotnet restore ./src/Api/Api.csproj
> dotnet build ./src/Api/Api.csproj
dotnet run --project ./src/Api/Api.csproj
```
