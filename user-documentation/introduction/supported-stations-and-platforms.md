---
layout: default
title: Supported weather stations and platforms
parent: Introduction
nav_order: 4
---

# Supported weather stations and platforms

## Weather stations

ALS accepts local HTTP uploads from compatible Ambient Weather personal weather stations. WS-5000 local uploads are supported. Compatibility can vary by console model, firmware, and optional sensor; ALS does not claim that every station configuration is supported.

The ALS compatibility upload route is `/api/ambientweather/metrics`. Configure the console to send to the route set in ALS. Follow [local station setup]({% link installation/setup-ambientweather-console.md %}) to check the console destination and the route used by your installation.

Ambient Weather Network cloud data collection is optional. Not all upstream cloud response formats are supported, so some cloud readings may be unavailable.

## Installation platforms

| Installation method | Supported platform |
|---|---|
| Native application | Windows x64 |
| Native application | Linux x64 |
| Native application | Linux ARM64 |
| Docker | AMD64 |
| Docker | ARM64 |

Raspberry Pi 4 and Raspberry Pi 5 on supported 64-bit operating systems are intended Linux ARM64 platforms, but ALS has not yet been tested on physical Pi 4/5 hardware. macOS is not a supported project target.

See [Installation]({% link installation/index.md %}) for the available installation information. Published downloads, when available, are listed on [GitHub Releases](https://github.com/texasbobs/ambientweather-local-server/releases).
