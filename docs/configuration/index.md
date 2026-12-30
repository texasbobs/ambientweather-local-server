---
layout: default
title: Configuration
nav_order: 2
has_children: true
---

# Configuration

AmbientWeather Local Server supports configuration via [command line arguments]({{ site.baseurl }}{% link configuration/command-line.md %}), [environment variables]({{ site.baseurl }}{% link configuration/environment-variables.md %}), and a [JSON config file]({{ site.baseurl }}{% link configuration/json.md %}). By default, the server looks for a file named `configuration.local.json` in the same directory where it is run.

## Local configuration

Start with the [local-only example]({{ site.baseurl }}{% link configuration/json.md %}#local-ingestion-and-integrations). No file is required for the built-in defaults. Restart ALS after changing startup settings.

The repository's `api.configuration.example.json` demonstrates optional settings and contains placeholders. It enables some observability outputs and cloud enrichment. It is not the safe local-only starting configuration. Use the local-only example in the JSON reference and copy only settings you intend to enable.

## Config Precedence

Command-line arguments override environment variables, which override the local JSON file.

1. Command Line
1. Environment variables prefixed with `AmbientWeather_`
1. Config File

For example, if you defined a setting ONLY in the Config file, then the Config file setting will be used.

If you defined a setting in both the Config file AND the Environment variables, then the Environment variable setting will be used.

If you defined a setting using all 3 methods (config file, env, and command line), then the setting provided via the command line will be used.
