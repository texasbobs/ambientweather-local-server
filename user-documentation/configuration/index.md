---
layout: default
title: Configuration
nav_order: 5
has_children: true
---

# Configuration

ALS reads configuration.local.json from its process working directory. No file is needed for local ingestion with defaults; all optional integrations start disabled. The [configuration reference]({% link configuration/json.md %}) lists exact keys, types, defaults, validation and interactions. The [examples]({% link examples/index.md %}) provide complete JSON objects.

File, environment and command-line settings share the same key hierarchy. Restart after changes. CLI overrides prefixed environment, then the local file. Keep credentials outside source control and public examples. Configure the listener once for all HTTP integrations; enabling REST does not enable or disable ingestion, Prometheus, cloud or Alpaca.
