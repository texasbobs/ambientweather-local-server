# Ambient Weather Local Server — Initial repository audit

Subsequent Phase 0 evidence is summarized in the [completion review](PHASE0_COMPLETION.md). This document retains the initial static assessment. The current [roadmap](https://github.com/philosowaffle/ambientweather-local-server/blob/main/project-docs/ROADMAP.md) governs project scope and sequencing.

**December 23, 2026** · Commit `49a4b48` · Latest local release tag `1.2.0`

This read-only static audit covers the tracked source, project definitions, configuration, documentation, deployment infrastructure and relevant upstream standards. The working tree was clean. No builds, restores, tests, container launches or hardware trials were performed. Runtime behavior, measured coverage and interoperability remain unverified. Source references refer to the audited commit. The roadmap describes proposed work.

## 1. Executive summary

ALS is a viable foundation for a cross-platform astronomical weather server. Retain the ASP.NET Core host, local receiver, dependency injection, optional cloud collector and existing Prometheus integration. Modernize incrementally.

**ALS is insufficient for unattended observatory safety decisions today.** It primarily exports weather measurements to Prometheus. It lacks a consistent weather snapshot, per-sensor freshness checks and a safety decision engine. A failed cloud timestamp parse can make an old observation appear current. Lightning distance is incorrectly modeled.

The most important architectural change is to make validated observations the common source for Alpaca, safety evaluation, monitoring and optional integrations. Keep local operation independent of internet access.

## 2. Prioritized findings

Severity reflects the intended future use in automated observatories. The code and configuration findings are verified. Operational consequences are risks unless explicitly tested.

| ID | Severity | Finding |
|---|---|---|
| ALS-001 | Critical | No weather freshness enforcement or fail-safe state |
| ALS-002 | Critical | Invalid cloud timestamps can become current timestamps |
| ALS-003 | Critical | Lightning distance uses a Boolean enum |
| ALS-004 | Critical | Unsupported .NET 6 runtime |
| ALS-005 | High | No implemented station authentication or authorization |
| ALS-006 | High | Observability code can expose API credentials or station passkeys |
| ALS-007 | High | Soil moisture channel 4 checks the wrong nullable value |
| ALS-008 | High | No dedicated weather ingestion tests |
| ALS-009 | High | Docker startup permission changes conflict with read-only configuration |
| ALS-010 | High | No authoritative atomic weather snapshot |
| ALS-011 | High | Pull request workflow attempts to publish container images |
| ALS-012 | Medium | WebUI disconnected from main solution and API |
| ALS-013 | Medium | Duplicate HTTP configuration implementations |
| ALS-014 | Medium | Startup awaits an external GitHub release check |

## 3. Architecture and directory structure

| Location | Current role |
|---|---|
| `src/AmbientWeatherLocalServer.sln` | Includes Api, Common, Core and UnitTests |
| `src/Api/` | ASP.NET Core host, receiver, dependency injection, Swagger and monitoring |
| `src/Common/` | Configuration, sensor contracts, HTTP helpers, logging, tracing and metrics |
| `src/Core/AmbientWeatherNetwork/` | Optional cloud client, collector and data transfer objects |
| `src/Core/MetricsHandlers/` | Handler interface and Prometheus implementation |
| `src/Core/Settings/` | Cached settings service |
| `src/UnitTests/` | NUnit configuration tests and helpers |
| `src/WebUI/` | Separate Blazor Server application excluded from the solution |
| `docker/` | Dockerfile, Compose and entrypoint |
| `docs/`, `grafana/`, `images/` | Jekyll documentation, dashboard and supporting assets |
| `.github/workflows/` | Validation, container publication, releases and documentation |

The root includes `api.configuration.example.json`, `README.md`, `LICENSE` and `vNextReleaseNotes.md`.

~~~text
Console HTTP GET -> AmbientWeatherMetricsController --+
                                                    +-> IAmbientWeatherMetrics
Ambient Weather cloud -> AWNBackgroundCollector -----+           |
                                                                v
                                                IEnumerable<IMetricsHandler>
                                                                |
                                                        PrometheusHandler
                                                                |
                                                    Gauges -> /metrics
                                                                |
                                                    Prometheus -> Grafana
~~~

`src/Api/Program.cs` registers the handler and conditionally starts the cloud collector. The shared contract and `src/Core/MetricsHandlers/IMetricsHandler.cs` provide useful extension points. Configuration supports JSON, environment variables and command-line arguments.

The current pipeline has no independent weather domain, central validation, normalized units, bounded history, sensor health service or safety evaluator. Common carries substantial infrastructure responsibilities. Additional consumers should receive validated snapshots without introducing external dependencies into request processing.

## 4. Framework and NuGet dependencies

All five project files target `net6.0`. The Docker SDK and runtime images also use .NET 6. Microsoft ended .NET 6 support on November 12, 2024. .NET 10 LTS is supported through November 14, 2028. See the [Microsoft support policy](https://dotnet.microsoft.com/en-us/platform/support/policy).

Direct references below come from `src/Api/Api.csproj`, `src/Common/Common.csproj`, `src/Core/Core.csproj`, `src/UnitTests/UnitTests.csproj` and `src/WebUI/WebUI.csproj`. Transitive versions were not resolved.

| Package or group | Declared version | Recommendation |
|---|---|---|
| Flurl / Flurl.Http | 3.0.6 / 3.2.4 | Upgrade or migrate to HttpClient with serialization regression tests |
| Polly | 7.2.3 | Modernize resilience configuration |
| JsonFlatFileDataStore | 2.3.0 | Verify continued need |
| Microsoft.AspNetCore.Http.Abstractions | 2.2.0 | Review standalone reference against shared framework |
| Microsoft.Extensions.Logging | 6.0.0 | Align with .NET 10 |
| System.Text.Json | 6.0.6 | Remove obsolete pin where the framework supplies it |
| Philosowaffle.Capability.ReleaseChecks | 1.0.0 | Review maintenance and isolate startup |
| Swashbuckle.AspNetCore | 6.4.0 | Upgrade or evaluate built-in OpenAPI |
| MudBlazor | 6.0.17 | Reassess with WebUI |
| prometheus-net / prometheus-net.AspNetCore | 6.0.0 | Preserve metric names and labels through upgrades |
| prometheus-net.DotNetRuntime | 4.3.0 | Compare with current runtime metrics |
| OpenTelemetry.Exporter.Jaeger | 1.3.1 | Replace with OTLP |
| OpenTelemetry.Extensions.Hosting, Instrumentation.AspNetCore and Instrumentation.Http | 1.0.0-rc9 | Upgrade prerelease dependencies together |
| Serilog / Serilog.AspNetCore | 2.12.0 / 6.0.1 | Align hosting integration |
| Serilog.Enrichers.Span / Serilog.Settings.Configuration | 2.3.0 / 3.4.0 | Review compatibility |
| Serilog.Sinks.Console / File / Grafana.Loki | 4.1.0 / 5.0.0 / 8.0.1 | Review maintenance and redaction |
| NUnit / NUnit3TestAdapter / Microsoft.NET.Test.Sdk | 3.13.3 / 4.2.1 / 17.3.2 | Update and verify discovery |
| FluentAssertions / Moq / Moq.AutoMock | 6.7.0 / 4.18.2 / 3.4.0 | Review licensing before major upgrades |

[NuGet marks the Jaeger exporter deprecated and unmaintained](https://www.nuget.org/packages/OpenTelemetry.Exporter.Jaeger/1.3.1). OTLP can retain compatibility with an appropriately configured Jaeger deployment.

## 5. .NET 10 compatibility

**High feasibility, pending a real build.** The server uses managed C#, controllers, dependency injection, configuration binding, hosted services and async HTTP. No fundamental dependency on Windows COM, WPF or WinForms was evident in the main server.

Hosting, records and configuration present relatively low migration risk. Prometheus, Serilog, Polly, Docker and test tooling deserve compatibility checks. Flurl configuration and serialization, prerelease OpenTelemetry APIs and the disconnected WebUI present higher risk.

Establish regression tests first. Retarget active projects directly to .NET 10, centralize package versions, remove redundant framework references, modernize observability and HTTP services, then validate CI and deployment on Windows, Linux x64 and Linux ARM64. Evaluate the WebUI separately.

## 6. Ambient Weather HTTP receiver

`src/Api/Controllers/AmbientWeatherMetricsController.cs` implements `GET /api/ambientweather/metrics`. Despite its name, `AmbientWeatherMetricsPostRequest` is bound from the query string. The controller invokes every registered handler and awaits `Task.WhenAll`. It also declares form-urlencoded consumption. Check that declaration against actual console requests.

`user-documentation/installation/setup-ambientweather-console.md` requires a trailing question mark in the console path, `/api/ambientweather/metrics?`. Preserve this existing endpoint.

ASP.NET Core model binding handles basic conversions. No explicit protocol layer handles station authorization, physical ranges, aliases, unknown fields, duplicate or out-of-order packets, multiple time formats or per-sensor quality. A malformed optional value can jeopardize processing of an otherwise useful packet.

Introduce a protocol parser, station identification, field and timestamp validation, unit normalization and a validated observation. Preserve usable independent fields while marking invalid required measurements unsuitable for safety decisions.

## 7. Stations and sensors

`user-documentation/installation/setup-ambientweather-console.md:20–31` lists WS-2000 console firmware 1.7.6 and Wi-Fi firmware 4.3.2, plus WS-2902A Wi-Fi firmware 4.3.4. These are documentation entries, not hardware test results.

**WS-5000 compatibility is plausible but unverified.** The receiver is field-driven and no model restriction was evident. No explicit WS-5000 fixture or compatibility test was found. The [WH31L guide](https://ambientweather.com/mwdownloads/download/link/id/587/) confirms support on appropriate WS-5000 and WS-2000 consoles. Actual fields sent to a custom HTTP server must be established for each relevant firmware combination.

| Sensor group | Contract and processing | Remaining work |
|---|---|---|
| Indoor, outdoor and additional temperatures and humidity | Declared and exported | Normalize and validate |
| Wind speed, direction, gusts and averages | Declared and exported | Verify windows and direction semantics |
| Absolute and relative pressure | Declared and exported | Select pressure at observatory altitude |
| Dew point and feels-like temperature | Exported when present | Verify local availability |
| Solar radiation and UV | Declared and exported | Validate firmware-specific formats |
| Rain accumulation | Several totals exported | Establish reliable current rate |
| Soil temperature and moisture | Exported | Correct moisture channel 4 |
| Lightning time, daily count and battery | Declared without dedicated export | Implement health and event handling |
| Lightning distance | Incorrect enum | Replace with nullable numeric distance |
| Hourly lightning count | Documented without matching field | Verify hardware availability |
| Leak, particulate, CO₂ and battery channels | Contracts exceed handler coverage | Map required channels and health states |
| Cloud cover, sky brightness, sky quality and sky temperature | No corresponding measurements | Additional sensors required |

Sources include `src/Common/Contracts/AmbientWeatherMetricsContracts.cs`, `src/Common/Contracts/IAmbientWeatherMetrics.cs`, `src/Core/AmbientWeatherNetwork/Dto/Device.cs`, `src/Core/MetricsHandlers/PrometheusMetrics/PrometheusHandler.cs` and `user-documentation/integrations/metrics.md`.

## 8. Lightning detector

`AmbientWeatherMetricsContracts.cs:105–107` declares nullable unsigned strike time, short daily count and `BoolEnum? Lightning_Distance`. The distance error repeats in `IAmbientWeatherMetrics.cs:355` and `Device.cs:278`. The enum defines only false and true. `user-documentation/integrations/metrics.md:73–76` describes a floating-point distance in miles. Legitimate readings could fail binding or lose their meaning.

`PrometheusHandler.ProcessAsync` has no lightning processing. Add validated UTC strike time, nullable distance in kilometers, non-negative counts where available, battery status, detector availability, last communication, last valid observation and a persisted safety hold.

Distinguish a healthy detector with no strikes from lost communication, low battery, invalid time, unsupported firmware and fields omitted between events. Capture normal, strike, post-strike and sensor-loss packets before defining safety rules. A lack of recent strikes cannot prove detector health.

## 9. API and data models

| Existing GET route | Purpose |
|---|---|
| `/api/ambientweather/metrics` | Weather submission |
| `/metrics` | Conditional Prometheus endpoint |
| `/swagger` | Swagger UI |
| `/swagger/v1/swagger.json` | OpenAPI document |

The active API lacks current weather JSON, history, station inventory, sensor health, freshness, safety details, readiness, Alpaca devices and discovery. See `src/Api/Program.cs` and the metrics controller.

`IAmbientWeatherMetrics` unifies the local request and cloud `Device`. `UserDevice` wraps cloud device data. `Source` distinguishes Local, Cloud and Unknown. Other types include `BoolEnum`, `LeakSensorState` and `AppConfiguration`. The duplicated contracts and the constructor with over 100 parameters in `src/Core/AmbientWeatherNetwork/Dto/Device.cs:8` make field changes error-prone.

`src/WebUI/ApiClient.cs:22–38` expects GET and POST on `/api/settings` and GET on `/api/systemInfo`. The matching endpoints and tracked definitions for `SettingsGetResponse` and `SystemInfoGetResponse` were absent. The independent UI build remains unverified.

## 10. Caching, timestamps and concurrency

`src/Core/Settings/FileBasedSettingsService.cs` uses the singleton memory cache for settings with a 15-second expiration. It provides no weather cache. Gauges retain individually assigned values, so missing fields may retain earlier readings and a station outage may leave plausible values visible indefinitely.

### Timestamp defects

- `src/Core/AmbientWeatherNetwork/Dto/Device.cs:14–20` substitutes `DateTime.UtcNow` when a supplied string fails parsing. Preserve invalidity instead.
- `user-documentation/integrations/metrics.md:78` describes Unix milliseconds. The local DTO uses nullable DateTime and the cloud constructor uses string parsing. Define explicit source-specific formats.
- `PrometheusHandler.cs:788` uses `DateTime.SpecifyKind` to label a value UTC without converting its clock time. A local-time value could produce an incorrect exported epoch.

Use DateTimeOffset and injectable TimeProvider. Track observation time, receipt time, last valid reading and per-sensor update time separately. Use monotonic elapsed time where appropriate to prevent wall-clock corrections from extending freshness.

### Concurrency and collector behavior

Local submissions and cloud polling may overlap. Even thread-safe individual gauge writes cannot guarantee one consistent multi-sensor reading. Coordinate updates per station, publish immutable snapshots atomically and maintain bounded history. Define duplicate, ordering and source-precedence rules. Cloud polling must never refresh local freshness implicitly.

`src/Core/AmbientWeatherNetwork/AWNBackgroundCollector.cs` reads settings before the loop and blocks with `Thread.Sleep(frequency * 1000)`. Replace this with cancellation-aware scheduling, timeouts and collector health reporting. Define when settings changes take effect.

## 11. Prometheus and Grafana

`src/Core/MetricsHandlers/PrometheusMetrics/AmbientWeatherPrometheusMetrics.cs`, `PrometheusHandler.cs` and `src/Common/Observe/Metrics.cs` implement the most mature integration. Existing labels include type, macAddress, stationType and source. Preserve established series during migration.

**Verified defect.** `PrometheusHandler.cs:733–738` checks `SoilHum1.HasValue` before reading `SoilHum4.Value`. Sensor 1 alone can trigger an exception. Sensor 4 alone can be skipped. Test both combinations.

`grafana/grafana_dashboard.json:391,755` omits station and source filters on dew point queries. Line 548 fixes feels-like data to cloud. Review multi-station selection and local-only operation.

Proposed additions include `als_weather_age_seconds`, `als_station_online`, `als_sensor_valid`, `als_weather_packets_total`, `als_weather_parse_errors_total`, `als_lightning_distance_kilometers`, `als_lightning_age_seconds`, `als_rain_rate_mm_per_hour`, `als_dew_point_spread_celsius`, `als_observatory_safe`, `als_safety_condition_active` and `als_safety_transitions_total`. Bound label values and use non-sensitive station identifiers.

## 12. Docker and Raspberry Pi ARM64

`docker/Dockerfile` selects linux-arm64 for linux/arm64 and linux-x64 otherwise. Workflows request linux/amd64 and linux/arm64. This establishes build intent. Physical Pi operation remains unverified.

- The Dockerfile uses .NET 6, combines self-contained publishing with an ASP.NET image and copies an unpinned Pyroscope binary from latest.
- `mkdir -m770 {data}` likely creates a literal brace-named directory. Unsupported platforms fall through to x64.
- `docker/docker-compose.yaml` mounts `/app/configuration.local.json` read-only. `docker/entrypoint.sh` uses exit-on-error with recursive chown and chmod on /app, which can fail on that mount. It then drops privileges for the API.
- The Dockerfile copies the example to `/app/api/configuration.local.json`. The working directory and Compose configuration indicate `/app/configuration.local.json`. Align these paths.
- No Docker health check was found. Exposing 8443 alone does not configure TLS.

Target Windows x64, Linux x64 and Linux ARM64, with multi-architecture containers and native Linux archives. Test Raspberry Pi 4 and 5 with a supported 64-bit OS. Provide systemd support, non-root startup, explicit writable directories, bounded resource use, minimal writes, offline startup, health checks and UDP discovery. Keep macOS for development and defer ARM32 unless needed.

## 13. Automated tests and coverage

`src/UnitTests/Common/ConfigurationTests.cs` contains six ordinary NUnit tests and ten parameterized cases focused on configuration and cloud settings. Other infrastructure includes `UnitTestHelpers/FileHelper.cs` and `Data/github_responses/latest_release_response.json`. No measured coverage percentage is available.

No dedicated tests were found for the controller, packet binding, WS-5000, lightning, timestamps, Prometheus mapping, cloud DTOs, background collection, concurrency, container startup, ARM64, safety or Alpaca.

Recommended tests include unit conversion, timestamp variants, dew point, rain counter resets, lightning parsing, sensor validation, threshold transitions and stale-data expiration. Use an in-process ASP.NET Core host and sanitized fixtures for normal, wet, lightning, low battery, missing sensor, bad date, repeated and out-of-order WS-5000 packets. Include WS-2000, WS-2902A and AWN responses.

Simulate station silence, sensor-specific loss, network outages, restart during a hold, clock jumps, concurrent reads and failed optional integrations. Proposed coverage goals are 100% of defined safety-rule branches, 95% or more for parsing and state, 90% for Alpaca and 80% overall. Fault scenarios take precedence over aggregate coverage.

## 14. GitHub Actions and releases

| Workflow under `.github/workflows/` | Finding |
|---|---|
| `pr_check.yml` | .NET 6 validation on Windows, Ubuntu and macOS, then registry login and push to shared pr tags |
| `docker_latest.yml` | Main-branch or manual multi-architecture publication to Docker Hub and GHCR |
| `release.yml` | Manual version, stable and versioned images, GitHub release from vNextReleaseNotes.md, no explicit required test job |
| `jekyll-gh-pages.yml` | Separate documentation deployment |

Build PR images without registry publishing. Gate releases on validation of the exact commit. Review workflow permissions and older checkout, setup-dotnet, Docker login, build-push and Pages actions. Align `src/Common/Constants.cs` version 1.2.0, workflow input and run-derived suffix through release tags and assembly metadata.

Publish Windows x64 ZIP, Linux x64 and ARM64 archives, multi-platform images, checksums, a software bill of materials, release notes and corresponding source.

## 15. Security and technical debt

- **Dependency advisories.** `src/Common/Common.csproj:22` pins System.Text.Json 6.0.6 in the affected range for [CVE-2024-43485](https://github.com/advisories/GHSA-8g4q-xg66-9fp4). No obvious JsonExtensionData use was found. Exploitability was not established. `user-documentation/Gemfile.lock:234` lists Nokogiri 1.16.5, predating [packaged libxml2 fixes](https://github.com/advisories/GHSA-vvfq-8hwr-qm4m). Assess documentation separately. Resolve transitive dependencies and scan packages and images before release.
- **Receiver trust.** `src/Common/Configuration.cs` defaults to HTTP on all interfaces at port 8080. Authorization middleware does not protect the receiver by itself. Limit network exposure, authorize stations where firmware permits, bound requests and rates, and separate ingestion, monitoring and administration.
- **Passkeys.** `AmbientWeatherPrometheusMetrics.cs:82` uses MAC, then passkey, then none as a label. Replace the fallback with a configured identifier. Bound station labels to prevent uncontrolled series growth.
- **Cloud credentials.** `src/Core/AmbientWeatherNetwork/ApiClient.cs` sends keys in query parameters. `src/Common/FlurlConfiguration.cs:74–144` and `src/Common/Http/FlurlConfiguration.cs:82–152` log request URIs despite body redaction. Verify and sanitize URLs, headers, bodies, exception messages and telemetry. Actual leakage was not tested.
- **Exposure and availability.** `src/Api/Program.cs` permits arbitrary CORS origins, enables Swagger unconditionally and awaits GitHub release information before serving requests. Restrict production exposure and isolate optional checks behind bounded timeouts.
- **Maintenance.** Consolidate duplicate HTTP configuration, repetitive sensor mappings and large contracts. Review static mutable state, file storage infrastructure, the empty pass-through middleware, blocking delays, naming inconsistencies and documentation drift.

## 16. ASCOM Alpaca feasibility

**High feasibility.** Host two network devices in ASP.NET Core, ObservingConditions V2 and SafetyMonitor V3. This allows a Linux or Raspberry Pi server to serve NINA without requiring COM on the server. Follow the [Alpaca API reference](https://ascom-standards.org/AlpacaDeveloper/ASCOMAlpacaAPIReference.html) and [ASCOM master interfaces](https://ascom-standards.org/newdocs/ascom-interfaces.pdf).

Implement UDP discovery on default port 32227, management, stable IDs and device numbers, connection state, common properties, client and server transactions, standard errors, GET and PUT handling and interface versions. Test container networking and discovery independently.

~~~text
/management/apiversions
/management/v1/description
/management/v1/configureddevices
/api/v1/observingconditions/0/temperature
/api/v1/observingconditions/0/humidity
/api/v1/observingconditions/0/pressure
/api/v1/observingconditions/0/windspeed
/api/v1/safetymonitor/0/issafe
~~~

## 17. ObservingConditions

| Property | Source | Processing |
|---|---|---|
| Temperature | TempF | Fahrenheit to Celsius |
| Humidity | Humidity | Validate percent |
| DewPoint | DewPoint | Convert to Celsius or calculate from valid data |
| Pressure | BaromAbsIn | Convert inHg to hPa at observatory altitude |
| WindSpeed | WindSpeedMph | Convert mph to m/s |
| WindDirection | WindDir | Apply ASCOM calm and direction conventions |
| WindGust | WindGustMph | Verify peak three-second gust over two minutes and convert |
| RainRate | Rain observations | Validate direct rate or derive mm/h from suitable history |
| CloudCover, SkyBrightness, SkyQuality, SkyTemperature, StarFWHM | Unavailable | Return standard unsupported-property behavior |

Do not substitute sea-level pressure, hourly rain accumulation or fabricated zero readings. Implement AveragePeriod, Refresh, SensorDescription and TimeSinceLastUpdate using bounded history and per-sensor timestamps. See [ObservingConditions V2](https://ascom-standards.org/newdocs/observingconditions.html).

Validate discovery, connection, units, missing properties, disconnect, station loss and restart using ASCOM Conform Universal and actual NINA sessions.

## 18. SafetyMonitor

The [SafetyMonitor V3 interface](https://ascom-standards.org/newdocs/safetymonitor.html) is feasible once trustworthy state exists. [NINA sequencer triggers](https://nighttime-imaging.eu/docs/develop/site/sequencer/advanced/triggers.html) support safety-related actions. Test the actual configured sequence and communication failures.

Evaluate sensor health and freshness before weather rules. Apply hold timers and hysteresis before publishing the state. Only an explicitly validated safe state should yield IsSafe true. Initializing, waiting, unsafe weather, missing required sensors, stale observations, recovery hold, configuration errors and evaluation failures must never yield true.

Consider rain, lightning distance and recovery, sustained wind, gusts, humidity, dew point spread, critical battery, missing channels and stale readings. Choose thresholds from site conditions, equipment requirements and validated measurements. No universal values were assumed.

Recognize danger promptly and require sustained valid recovery. Preserve relevant holds across restart. Keep local and cloud freshness separate. Record transitions and machine-readable reasons. Telemetry and notification outages must not block evaluation.

An unreachable server cannot return an unsafe response. Test host, ALS, NINA and network loss independently and provide appropriate equipment-level enclosure protections.

## 19. Optional InfluxDB

**High feasibility.** Publish normalized observations through a bounded asynchronous queue to a background writer. Store weather, lightning, sensor health, observatory safety and station status using explicit observation times and precision. Select the endpoint for the deployed [InfluxDB write API](https://docs.influxdata.com/influxdb3/core/api/write-data/).

Default to disabled. Use separate credentials, batching, bounded retries, limited queue size and visible drop counts. Database outages must not delay ingestion or safety. Prometheus can continue alongside InfluxDB.

## 20. Optional MeshCore

**Moderate to high feasibility.** Start with outbound unsafe, lightning, rain, wind, offline, recovery and summary messages. The [MeshCore companion protocol](https://github.com/meshcore-dev/MeshCore/blob/main/docs/companion_protocol.md) documents BLE. Verify firmware and transport support before choosing serial. A bridge provides process isolation, while a native client adds maintenance and cross-platform transport work.

Use a small notification interface. Exclude remote safety overrides and enclosure control from the initial scope. Radio delivery must never be required for a decision.

## 21. Licensing

`LICENSE` contains [GNU GPL version 3](https://www.gnu.org/licenses/gpl-3.0.en.html). The Dockerfile copies it into the container. Private modification and private operation are permitted. Distribution of modified forks, binaries and containers requires attention to notices, modification identification, applicable GPL terms and corresponding source, including relevant build materials through a permitted mechanism. Commercial distribution remains subject to the license.

Confirm any explicit later-version grant before assigning a precise SPDX identifier. Review ASCOM libraries, MeshCore, InfluxDB clients, Prometheus, OpenTelemetry, Grafana assets, UI and testing dependencies, base images and profiling binaries. Preserve the font and icon licenses under `src/WebUI/wwwroot/css/open-iconic/`. Obtain appropriate legal review for distribution or relicensing decisions.

## 22. Recommended architecture

Keep a single deployable application with clear internal boundaries. Introduce namespaces first and split projects only where useful.

~~~text
Local receiver + optional AWN collector
                  |
       Parse, validate, normalize
                  |
    Immutable per-station weather state
    + bounded history + sensor freshness
                  |
       +----------+-----------+
       |                      |
 Safety evaluator       Weather queries
       |                      |
 SafetyMonitor      ObservingConditions + REST

 Separate outputs consume observations and transitions
 Prometheus | InfluxDB | MeshCore
~~~

Suggested boundaries are ALS.Server for hosting and health, ALS.Domain for measurements and safety concepts, ALS.Application for ingestion and state, ALS.AmbientWeather for protocol adapters, ALS.Alpaca for discovery and devices, ALS.Integrations for outputs, and separate unit, integration, protocol and fixture test areas.

Keep operation offline-capable, units consistent, receipt and observation times distinct, decisions deterministic and required failures fail-closed. Preserve receiver and metric compatibility where practical. Never invent a sensor value to satisfy an API.

## 23. Prioritized roadmap

| Phase | Priority | Deliverables | Exit criterion |
|---|---|---|---|
| 0. Baseline | P0 | Reproduce builds and tests, audit dependencies and licensing, capture sanitized WS-5000, WH31L and AWN packets, record metrics and platform matrix | Repeatable baseline with regression fixtures |
| 1. .NET 10 | P0 | Retarget projects, update Docker and CI, centralize versions, replace Jaeger, consolidate HTTP, fix paths and permissions, isolate release checks | Build, test and start on Windows x64, Linux x64 and Linux ARM64 |
| 2. Weather ingestion | P0 | Correct lightning, timestamps and soil moisture, authorize stations, normalize fields, publish snapshots, track freshness and history, handle ordering, add weather and health APIs | Real and simulated packets produce consistent timestamped observations |
| 3. ObservingConditions | P1 | Discovery, management, device methods, units, averaging, sensor age, unsupported behavior and conformance tests | NINA consumes reliable weather across platforms |
| 4. SafetyMonitor | P0 before unattended operation | Deterministic rules, required sensors, recovery holds, hysteresis, persistent state, reasons, failure simulations and NINA validation | Stale data, communication loss, restart and sensor failure scenarios pass |
| 5. Production deployment | P1 | Native releases, Windows service, systemd, containers, credentials, health, dashboards, documentation and endurance testing | Repeatable qualified installations and releases |
| 6. Optional integrations | P2 | InfluxDB, MeshCore, extended history, additional stations and sky sensors, improved dashboard | Integrations operate independently of safety and ingestion |

## 24. Modernization risk register

| Risk | Likelihood | Impact | Mitigation |
|---|---|---|---|
| WS-5000 packet differences | High | High | Capture real firmware-specific fixtures |
| Lightning field differences | High | Critical | Test WH31L events and communication loss |
| Time interpretation or stale readings | High | Critical | Explicit parsing and per-sensor expiry |
| Serialization changes during upgrades | High | High | Replay regression fixtures |
| Dashboard incompatibility | Medium | Medium | Preserve metric contracts and verify queries |
| ARM64 deployment failures | Medium | High | Test physical Pi hardware |
| Network loss prevents protective action | Medium | Critical | Independent equipment protections |
| Restart produces false safe state | Medium | Critical | Fail-closed startup and persistent holds |
| Cloud replaces local freshness | Medium | Critical | Explicit source policy |
| Optional integration blocks ingestion | Medium | High | Isolated bounded workers |
| NINA interoperability problems | Medium | High | ConformU and live NINA tests |
| GPL distribution omissions | Low to medium | High | Release licensing checklist |

## 25. Evidence and assumptions

**Verified in source:** .NET 6 targets, GET query binding, optional cloud polling, sole registered Prometheus weather handler, settings-only caching, absent weather snapshot, lightning type error, timestamp fallback, channel 4 defect, passkey label fallback, absent station authorization and Alpaca implementation, multi-architecture build definitions, excluded UI, limited tests, manual release version and GPLv3 text.

**Verified upstream:** Microsoft lifecycle, Jaeger deprecation, the System.Text.Json advisory range, WH31L console support, Alpaca protocol and device definitions, and NINA safety sequencing capabilities. Links appear in the relevant sections.

**Unverified:** Exact firmware uploads, lightning data and detector health behavior, clean builds, resolved package compatibility, actual credential disclosure, dashboard operation, ARM64 startup, measured coverage, ASCOM measurement semantics and live NINA interoperability.

## 26. Final recommendation

Modernize incrementally. Start with fixtures and a .NET 10 baseline, then correct ingestion and establish trustworthy weather state. Deliver ObservingConditions before qualifying SafetyMonitor. Validate real equipment and communication failures before unattended use. Add optional storage and notifications after the safety path is stable.
