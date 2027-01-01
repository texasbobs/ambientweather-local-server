---
layout: default
title: Build from source
parent: Installation
nav_order: 1
---

# Build from source

To build from source, install the .NET 10 SDK. This guide applies to supported Windows x64, Linux x64 and Linux ARM64 environments. Runtime and service deployment qualification may differ by platform.

## .NET 10

1. Install the latest [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
1. Clone the GitHub repository locally
1. For optional configuration, review `api.configuration.example.json` and copy only the settings you need into `configuration.local.json`.
1. If used, place `configuration.local.json` in the application working directory. Keep it untracked and private.
1. From the repository root, open a terminal and run the one-time setup steps:

```bash
dotnet restore src/Api/Api.csproj
dotnet build src/Api/Api.csproj -c Release
```

## Start the application

```bash
dotnet run --project src/Api/Api.csproj
```

On Windows, use PowerShell with the same command. For a deployed framework-dependent build, run `dotnet Api.dll` from its deployed application directory. For a self-contained build, start the platform executable (`Api.exe` on Windows or `./Api` on Linux). Use only the artifact published for the target operating system and architecture.

The release lifecycle is download, deploy and start. To upgrade, stop the existing application, deploy the new version and start it. Do not run two ALS versions concurrently. Preserve the existing supported configuration and persistent application data. Administrators choose the deployment and service-management method. Check the applicable release notes for required configuration changes or migration instructions; ALS does not automatically migrate configuration or safety state.
