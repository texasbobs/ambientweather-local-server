---
layout: default
title: Configuration file
parent: Configuration
nav_order: 1
---

# Configuration file

All settings here are startup settings: **restart ALS after every change**, including credential rotation. Command-line values override AmbientWeather_-prefixed environment values, which override configuration.local.json in the working directory. Host defaults may also be supplied by ASP.NET Core; the supported ALS settings below are the operator contract. No configuration-file selector or separate management CLI is implemented.

N in station/sink array keys is a zero-based index. Arrays are merged by the .NET configuration provider; review the effective entries when using overrides. Unknown keys under Integrations, Weather and Safety are rejected; do not assume unknown keys elsewhere are validated. Booleans use true/false. Missing required optional-integration settings can disable that integration while ingestion continues; malformed binding types can stop startup.

## HTTP listener and API documentation

| Exact key | Type and default | Purpose and constraints |
|---|---|---|
| `Api:HostUrl` | string<br>Default: http://*:8080 | Shared HTTP listener. ASP.NET Core URL binding; use one IPv4 HTTP listener for Alpaca discovery.<br>Required: Optional. Sensitive handling: No. |
| `Api:IngestionPath` | string<br>Default: /api/ambientweather/metrics | Local GET receiver path. Literal absolute path; no query, fragment, empty/dot segments; avoid integration routes.<br>Required: Optional. Sensitive handling: No. |
| `Documentation:OpenApiEnabled` | boolean<br>Default: false | Enable OpenAPI JSON. true/false; SwaggerUIEnabled requires OpenApiEnabled.<br>Required: Optional. Sensitive handling: No. |
| `Documentation:SwaggerUIEnabled` | boolean<br>Default: false | Enable Swagger UI. true/false; SwaggerUIEnabled requires OpenApiEnabled.<br>Required: Optional. Sensitive handling: No. |
{: .configuration-settings }

## Ambient Weather Network cloud collection

| Exact key | Type and default | Purpose and constraints |
|---|---|---|
| `AmbientWeather:EnrichFromAmbientWeatherNetwork` | boolean<br>Default: false | Enable optional cloud polling. true/false; both keys and positive interval needed.<br>Required: Optional. Sensitive handling: No. |
| `AmbientWeather:UserApiKey` | string<br>Default: unset | Ambient Weather Network credential. Nonempty when polling enabled.<br>Required: Required when cloud enabled. Sensitive handling: Yes; private configuration/environment, never URLs or shared output. |
| `AmbientWeather:ApplicationKey` | string<br>Default: unset | Ambient Weather Network credential. Nonempty when polling enabled.<br>Required: Required when cloud enabled. Sensitive handling: Yes; private configuration/environment, never URLs or shared output. |
| `AmbientWeather:PollingFrequencySeconds` | unsigned 16-bit integer<br>Default: 60 | Cloud collection interval. 1–65535 seconds when enabled; respect upstream limits.<br>Required: Optional. Sensitive handling: No. |
{: .configuration-settings }

## Metrics and tracing

| Exact key | Type and default | Purpose and constraints |
|---|---|---|
| `Observability:Metrics:Enabled` | boolean<br>Default: false | Enable /metrics and metric collection. true/false<br>Required: Optional. Sensitive handling: No. |
| `Observability:Metrics:EnableDotNetRuntimeDebugMetrics` | boolean<br>Default: false | Additional runtime collector diagnostics. true/false; metrics must be enabled<br>Required: Optional. Sensitive handling: No. |
| `Observability:Traces:Enabled` | boolean<br>Default: false | Export ALS operation spans through OTLP HTTP/protobuf. true/false<br>Required: Optional. Sensitive handling: No. |
| `Observability:Traces:AgentHost` | string<br>Default: http://localhost | Collector URI; exporter uses /v1/traces. Valid URI; port selected separately.<br>Required: Optional. Sensitive handling: No. |
| `Observability:Traces:AgentPort` | nullable unsigned 16-bit integer<br>Default: unset; exporter falls back to 4318 | Collector port. 1–65535 when explicitly set; avoid zero.<br>Required: Optional. Sensitive handling: No. |
{: .configuration-settings }

## Weather stations and freshness

| Exact key | Type and default | Purpose and constraints |
|---|---|---|
| `Weather:StationLimit` | integer<br>Default: 16 | Maximum stations, including configured entries. 1–64<br>Required: Optional. Sensitive handling: No. |
| `Weather:MetricIdentityLimit` | integer<br>Default: 64 | Maximum public metric identities. 1–256<br>Required: Optional. Sensitive handling: No. |
| `Weather:Stations` | array<br>Default: [] | Explicit administrative bindings. No more than StationLimit; unique IDs and source bindings.<br>Required: Optional. Sensitive handling: No. |
| `Weather:Stations:N:Id` | string<br>Default: empty | Public station alias. Nonblank, at most 64 characters, no control characters; no secrets.<br>Required: Required binding Id; other fields conditional. Sensitive handling: No. |
| `Weather:Stations:N:LocalMac` | nullable string<br>Default: unset | Private local transport identity. Nonblank ≤64 characters; no controls; mutually exclusive with SingleSenderLocal.<br>Required: Conditional. Sensitive handling: Private transport identity. |
| `Weather:Stations:N:CloudMac` | nullable string<br>Default: unset | Private cloud transport identity. Nonblank ≤64 characters; no controls.<br>Required: Conditional. Sensitive handling: Private transport identity. |
| `Weather:Stations:N:SingleSenderLocal` | boolean<br>Default: false | Bind one anonymous local sender. true/false; at least one source binding is required.<br>Required: Conditional. Sensitive handling: No. |
| `Weather:Local:Seconds` | nullable number<br>Default: 180 | Default sensor max age. Finite positive seconds ≥0.0000001 and below TimeSpan maximum; equality is stale.<br>Required: Optional. Sensitive handling: No. |
| `Weather:Local:Families:FAMILY` | number<br>Default: inherits Seconds | Per-family age override. Same seconds range; family names listed below.<br>Required: Optional. Sensitive handling: No. |
| `Weather:Cloud:Seconds` | nullable number<br>Default: 3 × polling interval + 60 | Default sensor max age. Finite positive seconds ≥0.0000001 and below TimeSpan maximum; equality is stale.<br>Required: Optional. Sensitive handling: No. |
| `Weather:Cloud:Families:FAMILY` | number<br>Default: inherits Seconds | Per-family age override. Same seconds range; family names listed below.<br>Required: Optional. Sensitive handling: No. |
{: .configuration-settings }

## Optional integrations

| Exact key | Type and default | Purpose and constraints |
|---|---|---|
| `Integrations:RestApi:Enabled` | boolean<br>Default: false | Enable this output/device. true/false; disabled output needs no credentials.<br>Required: Optional. Sensitive handling: No. |
| `Integrations:InfluxDB:Enabled` | boolean<br>Default: false | Enable this output/device. true/false; disabled output needs no credentials.<br>Required: Optional. Sensitive handling: No. |
| `Integrations:Alpaca:ObservingConditions:Enabled` | boolean<br>Default: false | Enable this output/device. true/false; disabled output needs no credentials.<br>Required: Optional. Sensitive handling: No. |
| `Integrations:Alpaca:SafetyMonitor:Enabled` | boolean<br>Default: false | Enable this output/device. true/false; disabled output needs no credentials.<br>Required: Optional. Sensitive handling: No. |
| `Integrations:InfluxDB:Endpoint` | string<br>Default: unset | InfluxDB v2 origin. HTTPS origin only; no userinfo, path prefix, query or fragment.<br>Required: Required when InfluxDB enabled. Sensitive handling: Endpoint/organization/bucket may reveal infrastructure. |
| `Integrations:InfluxDB:Org` | string<br>Default: unset | Existing organization. 1–256 characters.<br>Required: Required when InfluxDB enabled. Sensitive handling: Endpoint/organization/bucket may reveal infrastructure. |
| `Integrations:InfluxDB:Bucket` | string<br>Default: unset | Existing bucket. 1–256 characters.<br>Required: Required when InfluxDB enabled. Sensitive handling: Endpoint/organization/bucket may reveal infrastructure. |
| `Integrations:InfluxDB:TokenFile` | string<br>Default: unset | Read-once bucket-write credential file. Absolute nonsymlink file, ≤4096 bytes, visible ASCII token without spaces, optional trailing newline; owner-only Unix permissions.<br>Required: Required when InfluxDB enabled. Sensitive handling: Private file; never inline token. |
| `Integrations:InfluxDB:AllowInsecureHttp` | boolean<br>Default: false | Permit plaintext HTTP to archive. true/false; true exposes credentials/data on that connection.<br>Required: Optional. Sensitive handling: No. |
| `Integrations:Alpaca:DiscoveryPort` | integer text<br>Default: 32227 | Shared IPv4 UDP discovery port. 1–65535<br>Required: Optional. Sensitive handling: No. |
| `Integrations:Alpaca:ObservingConditions:UniqueId` | string<br>Default: unset | Stable public device identity. Nonzero hyphenated GUID; distinct between devices.<br>Required: Required when enabled. Sensitive handling: No. |
| `Integrations:Alpaca:ObservingConditions:DeviceNumber` | unsigned integer text<br>Default: 0 | Alpaca device number. 0–4294967295; 0 has widest client compatibility.<br>Required: Optional. Sensitive handling: No. |
| `Integrations:Alpaca:ObservingConditions:Name` | string<br>Default: ALS Observing Conditions | Public device name. 1–64 printable ASCII characters.<br>Required: Optional. Sensitive handling: No. |
| `Integrations:Alpaca:SafetyMonitor:UniqueId` | string<br>Default: unset | Stable public device identity. Nonzero hyphenated GUID; distinct between devices.<br>Required: Required when enabled. Sensitive handling: No. |
| `Integrations:Alpaca:SafetyMonitor:DeviceNumber` | unsigned integer text<br>Default: 0 | Alpaca device number. 0–4294967295; 0 has widest client compatibility.<br>Required: Optional. Sensitive handling: No. |
| `Integrations:Alpaca:SafetyMonitor:Name` | string<br>Default: ALS Safety Monitor | Public device name. 1–64 printable ASCII characters.<br>Required: Optional. Sensitive handling: No. |
| `Integrations:Alpaca:ObservingConditions:StationId` | string<br>Default: unset | Explicit source binding. Exact administrative station Id.<br>Required: Required when device enabled. Sensitive handling: No. |
| `Integrations:Alpaca:ObservingConditions:Source` | string<br>Default: unset | Explicit source binding. Local or Cloud, case-insensitive; no fallback.<br>Required: Required when device enabled. Sensitive handling: No. |
{: .configuration-settings }

## Logging

| Exact key | Type and default | Purpose and constraints |
|---|---|---|
| `Observability:Serilog:Using` | string array<br>Default: not configured | Logging sink assemblies. Installed sink assemblies only: Serilog.Sinks.Console, Serilog.Sinks.File, Serilog.Sinks.Grafana.Loki.<br>Required: Optional. Sensitive handling: No. |
| `Observability:Serilog:MinimumLevel` | string or object<br>Default: Serilog default Information | Logging threshold. Verbose, Debug, Information, Warning, Error, Fatal; object accepts Default and Override category map.<br>Required: Optional. Sensitive handling: No. |
| `Observability:Serilog:WriteTo` | object array<br>Default: [] | Configure installed logging sinks. Each entry has Name and Args. Console: no required Args. File: Args:path required; see logging guide. Loki: Args:uri and optional labels/format settings.<br>Required: Optional. Sensitive handling: File paths and remote destinations can expose host details; keep credentials private. |
{: .configuration-settings }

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
