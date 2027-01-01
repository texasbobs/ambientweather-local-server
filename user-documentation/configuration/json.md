---
layout: default
title: Configuration file
parent: Configuration
nav_order: 1
---

# Configuration file

All settings here are startup settings: **restart ALS after every change**, including credential rotation. Command-line values override AmbientWeather_-prefixed environment values, which override configuration.local.json in the working directory. Host defaults may also be supplied by ASP.NET Core; the supported ALS settings below are the operator contract. No configuration-file selector or separate management CLI is implemented.

N in station/sink array keys is a zero-based index. Arrays are merged by the .NET configuration provider; review the effective entries when using overrides. Unknown keys under Integrations, Weather and Safety are rejected; do not assume unknown keys elsewhere are validated. Booleans use true/false. Missing required optional-integration settings can disable that integration while ingestion continues; malformed binding types can stop startup.

| Exact key | Type | Default | Purpose | Values, units and interactions | Required | Sensitive handling |
|---|---|---|---|---|---|---|
| Api:HostUrl | string | http://*:8080 | Shared HTTP listener. | ASP.NET Core URL binding; use one IPv4 HTTP listener for Alpaca discovery. | Optional | No |
| Api:IngestionPath | string | /api/ambientweather/metrics | Local GET receiver path. | Literal absolute path; no query, fragment, empty/dot segments; avoid integration routes. | Optional | No |
| Documentation:OpenApiEnabled | boolean | false | Enable OpenAPI JSON. | true/false; SwaggerUIEnabled requires OpenApiEnabled. | Optional | No |
| Documentation:SwaggerUIEnabled | boolean | false | Enable Swagger UI. | true/false; SwaggerUIEnabled requires OpenApiEnabled. | Optional | No |
| AmbientWeather:EnrichFromAmbientWeatherNetwork | boolean | false | Enable optional cloud polling. | true/false; both keys and positive interval needed. | Optional | No |
| AmbientWeather:UserApiKey | string | unset | Ambient Weather Network credential. | Nonempty when polling enabled. | Required when cloud enabled | Yes; private configuration/environment, never URLs or shared output |
| AmbientWeather:ApplicationKey | string | unset | Ambient Weather Network credential. | Nonempty when polling enabled. | Required when cloud enabled | Yes; private configuration/environment, never URLs or shared output |
| AmbientWeather:PollingFrequencySeconds | unsigned 16-bit integer | 60 | Cloud collection interval. | 1–65535 seconds when enabled; respect upstream limits. | Optional | No |
| Observability:Metrics:Enabled | boolean | false | Enable /metrics and metric collection. | true/false | Optional | No |
| Observability:Metrics:EnableDotNetRuntimeDebugMetrics | boolean | false | Additional runtime collector diagnostics. | true/false; metrics must be enabled | Optional | No |
| Observability:Traces:Enabled | boolean | false | Export ALS operation spans through OTLP HTTP/protobuf. | true/false | Optional | No |
| Observability:Traces:AgentHost | string | http://localhost | Collector URI; exporter uses /v1/traces. | Valid URI; port selected separately. | Optional | No |
| Observability:Traces:AgentPort | nullable unsigned 16-bit integer | unset; exporter falls back to 4318 | Collector port. | 1–65535 when explicitly set; avoid zero. | Optional | No |
| Weather:StationLimit | integer | 16 | Maximum stations, including configured entries. | 1–64 | Optional | No |
| Weather:MetricIdentityLimit | integer | 64 | Maximum public metric identities. | 1–256 | Optional | No |
| Weather:Stations | array | [] | Explicit administrative bindings. | No more than StationLimit; unique IDs and source bindings. | Optional | No |
| Weather:Stations:N:Id | string | empty | Public station alias. | Nonblank, at most 64 characters, no control characters; no secrets. | Required binding Id; other fields conditional | No |
| Weather:Stations:N:LocalMac | nullable string | unset | Private local transport identity. | Nonblank ≤64 characters; no controls; mutually exclusive with SingleSenderLocal. | Conditional | Private transport identity |
| Weather:Stations:N:CloudMac | nullable string | unset | Private cloud transport identity. | Nonblank ≤64 characters; no controls. | Conditional | Private transport identity |
| Weather:Stations:N:SingleSenderLocal | boolean | false | Bind one anonymous local sender. | true/false; at least one source binding is required. | Conditional | No |
| Weather:Local:Seconds | nullable number | 180 | Default sensor max age. | Finite positive seconds ≥0.0000001 and below TimeSpan maximum; equality is stale. | Optional | No |
| Weather:Local:Families:FAMILY | number | inherits Seconds | Per-family age override. | Same seconds range; family names listed below. | Optional | No |
| Weather:Cloud:Seconds | nullable number | 3 × polling interval + 60 | Default sensor max age. | Finite positive seconds ≥0.0000001 and below TimeSpan maximum; equality is stale. | Optional | No |
| Weather:Cloud:Families:FAMILY | number | inherits Seconds | Per-family age override. | Same seconds range; family names listed below. | Optional | No |
| Integrations:RestApi:Enabled | boolean | false | Enable this output/device. | true/false; disabled output needs no credentials. | Optional | No |
| Integrations:InfluxDB:Enabled | boolean | false | Enable this output/device. | true/false; disabled output needs no credentials. | Optional | No |
| Integrations:Alpaca:ObservingConditions:Enabled | boolean | false | Enable this output/device. | true/false; disabled output needs no credentials. | Optional | No |
| Integrations:Alpaca:SafetyMonitor:Enabled | boolean | false | Enable this output/device. | true/false; disabled output needs no credentials. | Optional | No |
| Integrations:InfluxDB:Endpoint | string | unset | InfluxDB v2 origin. | HTTPS origin only; no userinfo, path prefix, query or fragment. | Required when InfluxDB enabled | Endpoint/organization/bucket may reveal infrastructure |
| Integrations:InfluxDB:Org | string | unset | Existing organization. | 1–256 characters. | Required when InfluxDB enabled | Endpoint/organization/bucket may reveal infrastructure |
| Integrations:InfluxDB:Bucket | string | unset | Existing bucket. | 1–256 characters. | Required when InfluxDB enabled | Endpoint/organization/bucket may reveal infrastructure |
| Integrations:InfluxDB:TokenFile | string | unset | Read-once bucket-write credential file. | Absolute nonsymlink file, ≤4096 bytes, visible ASCII token without spaces, optional trailing newline; owner-only Unix permissions. | Required when InfluxDB enabled | Private file; never inline token |
| Integrations:InfluxDB:AllowInsecureHttp | boolean | false | Permit plaintext HTTP to archive. | true/false; true exposes credentials/data on that connection. | Optional | No |
| Integrations:Alpaca:DiscoveryPort | integer text | 32227 | Shared IPv4 UDP discovery port. | 1–65535 | Optional | No |
| Integrations:Alpaca:ObservingConditions:UniqueId | string | unset | Stable public device identity. | Nonzero hyphenated GUID; distinct between devices. | Required when enabled | No |
| Integrations:Alpaca:ObservingConditions:DeviceNumber | unsigned integer text | 0 | Alpaca device number. | 0–4294967295; 0 has widest client compatibility. | Optional | No |
| Integrations:Alpaca:ObservingConditions:Name | string | ALS Observing Conditions | Public device name. | 1–64 printable ASCII characters. | Optional | No |
| Integrations:Alpaca:SafetyMonitor:UniqueId | string | unset | Stable public device identity. | Nonzero hyphenated GUID; distinct between devices. | Required when enabled | No |
| Integrations:Alpaca:SafetyMonitor:DeviceNumber | unsigned integer text | 0 | Alpaca device number. | 0–4294967295; 0 has widest client compatibility. | Optional | No |
| Integrations:Alpaca:SafetyMonitor:Name | string | ALS Safety Monitor | Public device name. | 1–64 printable ASCII characters. | Optional | No |
| Integrations:Alpaca:ObservingConditions:StationId | string | unset | Explicit source binding. | Exact administrative station Id. | Required when device enabled | No |
| Integrations:Alpaca:ObservingConditions:Source | string | unset | Explicit source binding. | Local or Cloud, case-insensitive; no fallback. | Required when device enabled | No |
| Observability:Serilog:Using | string array | not configured | Logging sink assemblies. | Installed sink assemblies only: Serilog.Sinks.Console, Serilog.Sinks.File, Serilog.Sinks.Grafana.Loki. | Optional | No |
| Observability:Serilog:MinimumLevel | string or object | Serilog default Information | Logging threshold. | Verbose, Debug, Information, Warning, Error, Fatal; object accepts Default and Override category map. | Optional | No |
| Observability:Serilog:WriteTo | object array | [] | Configure installed logging sinks. | Each entry has Name and Args. Console: no required Args. File: Args:path required; see logging guide. Loki: Args:uri and optional labels/format settings. | Optional | File paths and remote destinations can expose host details; keep credentials private |

Weather family names are Temperature, DewPoint, FeelsLike, Humidity, WindSpeed, Direction, Rain, Pressure, Solar, UV, SoilTemperature, SoilMoisture, CarbonDioxide, Particles, Relay, Leak, Lightning and Battery. Overrides are case-insensitive enum names, not measurement names.

## Complete section examples

These are mergeable objects, not extra files automatically loaded by ALS. Use one configuration.local.json. Avoid copying enabled cloud, tracing or safety settings unless needed.

```json
{"Api":{"HostUrl":"http://*:8080","IngestionPath":"/api/ambientweather/metrics"},"Documentation":{"OpenApiEnabled":false,"SwaggerUIEnabled":false}}
```

```json
{"Weather":{"StationLimit":16,"MetricIdentityLimit":64,"Stations":[{"Id":"example-station","SingleSenderLocal":true}],"Local":{"Seconds":180,"Families":{"Temperature":180}},"Cloud":{"Seconds":240,"Families":{}}}}
```

```json
{"Observability":{"Metrics":{"Enabled":true,"EnableDotNetRuntimeDebugMetrics":false},"Traces":{"Enabled":false,"AgentHost":"http://localhost","AgentPort":4318},"Serilog":{"Using":["Serilog.Sinks.Console","Serilog.Sinks.File"],"MinimumLevel":{"Default":"Information","Override":{"Microsoft":"Warning"}},"WriteTo":[{"Name":"Console"},{"Name":"File","Args":{"path":"./output/logs.txt"}}]}}}
```

```json
{"Integrations":{"RestApi":{"Enabled":true},"InfluxDB":{"Enabled":false,"Endpoint":"https://influx.example.invalid","Org":"example-org","Bucket":"example-weather","TokenFile":"/run/secrets/influxdb-token","AllowInsecureHttp":false},"Alpaca":{"DiscoveryPort":"32227","ObservingConditions":{"Enabled":false,"StationId":"example-station","Source":"Local","UniqueId":"00000000-0000-4000-8000-000000000011","DeviceNumber":"0","Name":"ALS Observing Conditions"},"SafetyMonitor":{"Enabled":false,"UniqueId":"00000000-0000-4000-8000-000000000012","DeviceNumber":"0","Name":"ALS Safety Monitor"}}}}
```

For AmbientWeather use the [cloud guide]({% link integrations/cloud.md %}). For the complete conditional Safety policy contract and an illustrative JSON policy see [Safety configuration]({% link configuration/safety.md %}). For logging sink arguments and credential considerations see [Logging]({% link administration/logging.md %}). Download the combined [reference configuration]({% link examples/reference.json %}).
