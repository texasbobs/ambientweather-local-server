---
layout: default
title: Configuration file
parent: Configuration
nav_order: 0
---

# Configuration file

The config file is organized into the below sections.

| Section      | Platforms | Description       |
|:-------------|:----------|:------------------|
| [Local ingestion and integrations](#local-ingestion-and-integrations) | All | Upload path, optional outputs and future device switches. |
| [AmbientWeather Config](#ambientweather-config) | All | This section provides settings related to the AmbientWeather Network and scraping data from the cloud. |
| [Observability Config](#observability-config) | All | This section provides settings related to Metrics, Logs, and Traces for monitoring purposes. |

## Local ingestion and integrations

This local-only example matches built-in integration defaults. Put it in `configuration.local.json` in the process working directory. Omitted switches are off. Restart ALS after editing. `Api:HostUrl` defaults to `http://*:8080`, which listens on all interfaces. The listener is unauthenticated. Set a configurable address appropriate to your deployment and keep it off the public Internet.

```json
{
  "Api": { "IngestionPath": "/api/ambientweather/metrics" },
  "Documentation": { "SwaggerUIEnabled": false, "OpenApiEnabled": false },
  "AmbientWeather": { "EnrichFromAmbientWeatherNetwork": false },
  "Observability": { "Metrics": { "Enabled": false } },
  "Integrations": {
    "RestApi": { "Enabled": false },
    "Alpaca": {
      "ObservingConditions": { "Enabled": false },
      "SafetyMonitor": { "Enabled": false }
    },
    "InfluxDB": { "Enabled": false }
  }
}
```

The GET receiver and in-memory observation store always run. Weather state is lost when the process restarts. InfluxDB v2 is an optional historical archive. These do not require cloud credentials or another enabled integration. A separate release availability check may run after startup.

| Setting | Effect of true |
|---|---|
| `Observability:Metrics:Enabled` | Enables Prometheus weather output and the `/metrics` scrape endpoint. This remains the only Prometheus switch. |
| `Documentation:SwaggerUIEnabled` | Enables Swagger UI at `/swagger` only when `Documentation:OpenApiEnabled` is also true. Defaults to false. |
| `Documentation:OpenApiEnabled` | Enables the OpenAPI document at `/swagger/v1/swagger.json`. Defaults to false. |
| `AmbientWeather:EnrichFromAmbientWeatherNetwork` | Requests cloud polling. Both keys and a positive polling interval are required. Incomplete settings leave polling inactive with a startup warning. |
| `Integrations:RestApi:Enabled` | Enables the [read-only REST API v1](https://github.com/texasbobs/ambientweather-local-server/blob/{{ site.gh_edit_branch }}/project-docs/REST_API.md) on the existing listener. No authentication is provided. Use a trusted network. |
| `Integrations:Alpaca:ObservingConditions:Enabled` | Enables [ObservingConditions and UDP discovery](https://github.com/texasbobs/ambientweather-local-server/blob/{{ site.gh_edit_branch }}/project-docs/ALPACA.md) with a configured station, source and unique device GUID. |
| `Integrations:Alpaca:SafetyMonitor:Enabled` | Enables the experimental [SafetyMonitor](https://github.com/texasbobs/ambientweather-local-server/blob/{{ site.gh_edit_branch }}/project-docs/SAFETY_MONITOR.md). Requires its own identity, policy and offline commissioning. Lightning protection remains unavailable. |
| `Integrations:InfluxDB:Enabled` | Enables [best-effort InfluxDB v2 writes](https://github.com/texasbobs/ambientweather-local-server/blob/{{ site.gh_edit_branch }}/project-docs/INFLUXDB.md). Configure Endpoint, Org, Bucket, TokenFile and explicit weather bindings. AllowInsecureHttp defaults to false. |

Swagger UI and OpenAPI are independently switchable except that UI requires the document. Enabling UI without OpenAPI fails startup with a sanitized error. Command-line values override environment values, which override the local file. CORS is not configured. CORS is not authentication, and browser controls do not secure these network services. Any enabled listener surface remains subject to administrator-managed trusted-network deployment.

The two Alpaca switches are independent. There is no parent enable switch. Use only documented integration settings. Unknown settings in that new section, malformed boolean values and invalid upload paths cause startup to fail. Check standard error for corrective guidance. Never put credentials in a route or command line.

### Additional upload path

To accept the path pictured in the [WS-5000 manual, Customized screens](https://ambientweather.com/mwdownloads/download/link/id/1081/#page=51), use one of the following equivalent settings. Command-line arguments take precedence over prefixed environment variables, which override the local file.

| Provider | Example |
|---|---|
| JSON | `{ "Api": { "IngestionPath": "/data/report/" } }` |
| Environment | `AmbientWeather_Api__IngestionPath=/data/report/` |
| Command line | `--Api:IngestionPath=/data/report/` |

Enter only the absolute path starting with a single slash. Use letters A–Z or a–z, digits, hyphen, underscore, dot or tilde in each segment. A trailing slash is optional. Empty segments, dot segments, URL escapes, templates, queries and fragments are rejected. Keep `/metrics` and the `/swagger` subtree free. Leave the query separator out of ALS configuration.

When REST is enabled, choose an upload path separate from its five routes. If paths collide, ALS warns and leaves REST inactive to preserve uploads.

The `/swagger` subtree remains reserved for ingestion-path validation even while documentation is disabled. The receiver keeps `/api/ambientweather/metrics` available alongside the selected path. Both accept normal queries and a leading empty segment such as `?&tempf=67`. The recorded WS-5000 used a manually configured path. Confirm the factory path and query delimiter on your firmware before relying on its defaults.

## AmbientWeather Config

AmbientWeather Local Server can also enrich additional data from the AmbientWeather Network. Some data is only calculated on the AmbientWeather cloud server and is not published by the local Console. To get this information, you need to enable enrichment in this section.

```json
"AmbientWeather": {
  "EnrichFromAmbientWeatherNetwork": true,
  "UserApiKey": "<your api key>",
  "ApplicationKey": "<your application key>",
  "PollingFrequencySeconds": 60
}
```

| Field      | Required | Default | Description |
|:-----------|:---------|:--------|:------------|
| EnrichFromAmbientWeatherNetwork | no | `false` | Whether or not to scrape the cloud and enrich additional metrics. [Learn more]({% link integrations/metrics.md %}). |
| UserApiKey | yes (if enrichment is enabled) | `null` | Your AmbientWeather [User API key](#user-api-key). |
| ApplicationKey | yes (if enrichment is enabled) | `null` | Your AmbientWeather [Application key](#application-key). |
| PollingFrequencySeconds | no | `60` | Delay after each cloud polling attempt, in seconds. Failures wait for the same interval before retrying. Requests have a fixed 10-second timeout. Local weather ingestion does not wait for cloud polling. |

Cloud polling uses the existing HTTPS Ambient Weather endpoint. Cancellation during application shutdown stops an active request or polling delay. Release availability checks are optional background work after the API starts. They wait 15 seconds before attempting GitHub and have a 3-second HTTP timeout. DNS, connection, timeout and response failures do not block local ingestion.

### User Api Key

You will have to generate a new Api key (also referred to as a Device Key) for AmbientWeather Local Server to use.  To generate this key:

1. [Login to your AmbientWeather.net account settings](https://ambientweather.net/account)
1. Near the bottom of your `Account Settings` page, look for the `API Keys` section
1. Click `Create API Key`
1. Give your new a key a friendly name in the `Label` column and save
1. This will be your User API Key

### Application Key

You will have to generate a new Application key for AmbientWeather Local Server to use.  To generate this key:

1. [Login to your AmbientWeather.net account settings](https://ambientweather.net/account)
1. Near the bottom of your `Account Settings` page, look for the `API Keys` section
1. Near the bottom of this section, look for 
  > Developers: An Application Key is also required for each application that you develop. Click here to create one.
1. Click on the link in that message
1. Type anything in the provided text box, then click `Create Application Key`
1. Give your new a key a friendly name in the `Label` column and save
1. This will be your Application Key

## Observability Config

AmbientWeather Local Server supports publishing OpenTelemetry Metrics, Logs, and Trace. This section provides settings related to those pillars.

The Observability config section contains three main sub-sections:

1. [Metrics](#metrics-config) - Metrics
1. [Traces](#traces-config) - Traces
1. [Serilog](#serilog-config) - Logs

```json
"Observability": {

    "Metrics": {
      "Enabled": false
    },

    "Traces": {
      "Enabled": false,
      "AgentHost": "http://localhost",
      "AgentPort": 4318
    },

    "Serilog": {
      "Using": [ "Serilog.Sinks.Console", "Serilog.Sinks.File" ],
      "MinimumLevel": "Information",
      "WriteTo": [
        { "Name": "Console" },
        {
          "Name": "File",
          "Args": {
            "path": "./output/log.txt",
            "rollingInterval": "Day",
            "retainedFileCountLimit": 7
          }
        }
      ]
    }
  }
```

### Metrics Config

```json
"Metrics": {
      "Enabled": false
    }
```

| Field      | Required | Default | Description |
|:-----------|:---------|:--------|:------------|
| Enabled | no | `false` | Whether or not to expose metrics. Metrics are available at `/metrics` on the configured HTTP listener, unless startup cannot register the exporter. |

If you are using Docker, ensure you have exposed the port from your container.

#### Example Prometheus scraper config

```yaml
- job_name: 'ambientweather'
    scrape_interval: 60s
    static_configs:
      - targets: [<als-host>:<configured-port>]
```

### Traces Config

The .NET 10 build sends traces using OTLP over HTTP with Protobuf at `/v1/traces`. Existing Jaeger UDP agent ports such as 6831 cannot receive this format. When tracing is enabled, configure a compatible OTLP HTTP receiver. `AgentHost` defaults to `http://localhost`; `AgentPort` is unset in configuration and the exporter uses 4318.

```json
"Traces": {
      "Enabled": false,
      "AgentHost": "http://localhost",
      "AgentPort": 4318
    }
```

| Field      | Required | Default | Description |
|:-----------|:---------|:--------|:------------|
| Enabled | no | `false` | Whether or not to generate traces. |
| AgentHost | no | `http://localhost` | Collector hostname or HTTP(S) origin. Set the port separately. |
| AgentPort | no | `null` | OTLP HTTP port. The exporter uses 4318 when unset. |

### Serilog Config

```json
"Serilog": {
      "Using": [ "Serilog.Sinks.Console", "Serilog.Sinks.File", "Serilog.Sinks.Grafana.Loki" ],
      "MinimumLevel": {
        "Default": "Information",
        "Override": {
          "Microsoft": "Error",
          "System": "Error"
        }
      },
      "WriteTo": [
        { "Name": "Console" },
        {
          "Name": "File",
          "Args": {
            "path": "./output/log.txt",
            "rollingInterval": "Day",
            "retainedFileCountLimit": 7
          }
        },
        {
          "Name": "GrafanaLoki",
          "Args": {
            "uri": "http://logs.example.invalid:3100",
            "textFormatter": "Serilog.Sinks.Grafana.Loki.LokiJsonTextFormatter, Serilog.Sinks.Grafana.Loki",
            "labels": [
              {
                "key": "app",
                "value": "p2g"
              }
            ]
          }
        }]
}
```

| Field      | Required | Default | Description |
|:-----------|:---------|:--------|:------------|
| Using | no | `null` | A list of sinks you would like use. The valid sinks are listed in the example above. |
| MinimumLevel | no | `null` | The minimum level to write. `[Verbose, Debug, Information, Warning, Error, Fatal]` |
| WriteTo | no | `null` | Additional config for various sinks you are writing to. |

More detailed information about configuring Logging can be found on the [Serilog Config Repo](https://github.com/serilog/serilog-settings-configuration#serilogsettingsconfiguration--).
