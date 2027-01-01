---
layout: default
title: Installation
nav_order: 3
has_children: true
---

# Installation

ALS is a .NET 10 weather server. Pick a supported native architecture or use the documented Docker path. Optional integrations start disabled.

| Platform | Status | Guide |
|---|---|---|
| Windows x64 | Supported project target; administrator selects how to start and supervise the application | [Build from source](source.md) |
| Linux x64 | Supported project target; administrator selects how to start and supervise the application | [Build from source](source.md) |
| Linux ARM64, including Raspberry Pi 4 and 5 on supported 64-bit OS | Hosted native application execution passed; physical Raspberry Pi 4/5 qualification is deferred until after public preview. Administrator selects how to start and supervise the application. | [Build from source](source.md) |
| Docker | Reviewed multi-architecture build definition and non-publishing CI security checks; host bind-mount qualification remains open | [Docker](docker.md) |

After installation, configure a supported console using the [Ambient Weather setup guide](setup-ambientweather-console.md). For application settings, see [configuration](../configuration/index.md). Copy only required options into a private local configuration file. Never commit it.

No platform is described here as generally production-qualified. See the [commissioning status](https://github.com/texasbobs/ambientweather-local-server/blob/{{ site.gh_edit_branch }}/project-docs/PHASE8_COMPLETION.md) and [release gates](https://github.com/texasbobs/ambientweather-local-server/blob/{{ site.gh_edit_branch }}/project-docs/RELEASE_REVIEW.md).
