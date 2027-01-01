---
layout: default
title: Installation
nav_order: 3
has_children: true
---

# Installation

Choose a self-contained package for Windows x64, Linux x64 or Linux ARM64. It includes its .NET runtime. Docker supports AMD64 and ARM64. Building from source is a developer alternative.

| Platform | Distribution | Important requirement |
|---|---|---|
| Windows x64 | ZIP | A supported 64-bit Windows host |
| Linux x64 | tar.gz | A .NET 10-compatible glibc-based Linux distribution |
| Linux ARM64 / Raspberry Pi 4 or 5 | tar.gz | A supported 64-bit OS; physical Pi execution has not yet been verified |
| Docker | Versioned GHCR image | Linux containers and a supported AMD64/ARM64 Docker host |

Package names for the approved initial preview are `als-win-x64-1.0.0-preview.1.zip`, `als-linux-x64-1.0.0-preview.1.tar.gz` and `als-linux-arm64-1.0.0-preview.1.tar.gz`. Each has a matching `.sha256` sidecar and `.manifest.json` inventory. These are planned release names, not a claim that the assets are already downloadable. Use [Releases](https://github.com/texasbobs/ambientweather-local-server/releases) to confirm publication.

Native packages need the operating system libraries required by .NET 10, including a compatible C library and TLS certificate store. Self-contained does not mean independent of the host OS. The application listens on TCP 8080 by default; optional Alpaca discovery uses UDP 32227. No database, reverse proxy, service manager or cloud account is required for local ingestion.
