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

The repository's `api.configuration.example.json` is an explicit opt-in example. It enables Prometheus, cloud polling with placeholder keys, tracing and remote logging. Copy only the settings you intend to use.

## Config Precedence

The following defines the precedence in which config definitions are honored. With the first item overriding any below it.

1. Command Line
1. Environment variables prefixed with `AmbientWeather_`
1. Config File

For example, if you defined a setting ONLY in the Config file, then the Config file setting will be used.

If you defined a setting in both the Config file AND the Environment variables, then the Environment variable setting will be used.

If you defined a setting using all 3 methods (config file, env, and command line), then the setting provided via the command line will be used.
