# ALS Phase 0 runtime and backward compatibility baseline

**2026-12-23 · Ubuntu 22.04.5 LTS x64 on WSL 2 · HEAD `49a4b48d7b3c8dd3ad03351ae761a6c1c5efc4a1` · ALS 1.2.0**

**Synthetic traffic only. No WS-5000, WH31L or other station was connected.** Field names, values and timestamps were chosen to probe the existing software. Nothing here establishes what a real console transmits.

Local ingestion worked without credentials and from a cold start with no external network route. Prometheus was disabled by default. When enabled, it retained omitted measurements, accepted implausible readings and allowed older observations to overwrite newer ones. A soil sensor request returned 500 after partially updating gauges.

## Scope and evidence

Used the existing Debug DLL from the [Linux build baseline](BASELINE_REPORT.md), SDK 6.0.428 and runtime 6.0.36. No rebuild, restore, package changes or application edits. The four-project solution's API was the only host tested. WebUI, containers and Windows were outside this run.

- [Ordered synthetic requests and responses](fixtures/runtime/synthetic/requests-responses.json) include selected headers, request bodies, status, response body and changes to weather samples after selected GETs. Groups are independent processes. Paths are relative to the listener. Null means absent, empty string means an empty body and [omitted] marks a large response. Validation trace IDs are normalized. The short labels describe test cases, not station models.
- [Online final scrape](fixtures/runtime/synthetic/online-final.prom) follows the online sequence including the invalid range, partial failure and NaN cases.
- [Offline complete scrape](fixtures/runtime/synthetic/offline-complete.prom) immediately follows the first complete isolated packet. It is deliberately at a different point in the sequence.
- The public scrape fixtures replace host kernel build strings with a generic label. Compare weather samples by series name and labels. Ordering, resource usage, counters, timings, versions and histogram buckets can vary. Floating-point values such as 0.14 can appear as 0.14000000059604645. The JSON field `weatherAddedOrChanged` contains sample lines newly present relative to the previous scrape, not a second response body. An empty list means no newly added or changed lines.

## Startup and connectivity

Launched `$HOME/.dotnet6/dotnet $HOME/als-phase0.sEd5Zfby/source/src/Api/bin/Debug/net6.0/Api.dll` directly from separate Linux working directories with a minimal environment, no launch profile, no cloud credentials and no logging sinks. No application settings file was copied into the working directory except the specific local overrides below. Readiness is elapsed time to first successful TCP connection, sampled about every 50 ms, followed by HTTP checks. These are individual observations, not benchmarks.

| Run | Configuration and network | TCP ready | Observed result |
|---|---|---:|---|
| Bare | No ALS overrides, loopback-only namespace | 0.76 s | Port 8080 served weather GET 200 and metrics 404 |
| defaults | Online, only host overridden to 127.0.0.1:18271 | 1.46 s | Receiver and Swagger worked, metrics 404 |
| online | Local JSON selected 18270 and disabled metrics, environment selected 18272 and enabled metrics | 1.16 s | Served on 18272, scrape 200, GitHub latest release GET 200 |
| isolated | Loopback only, 18281, metrics enabled | 0.52 s | Complete and partial packets 200, malformed 400, subsequent valid 200. Scrapes worked throughout |
| missingkeys | Loopback only, 18282, JSON enabled enrichment and metrics, no keys | 0.57 s | Metrics and weather both 200. Source validation prevents collector registration |
| cliOverride | Loopback only, 18283, environment enabled metrics, CLI disabled them | 0.52 s | Metrics 404, weather 200 |
| debug | Loopback only, 18288, metrics and runtime debug enabled | 0.51 s | 92 weather series and three extra diagnostic families |

Successful hosts produced no console output with these settings and exited 0 on SIGTERM. The bare run confirmed port 8080. The wildcard binding comes from source and was exercised only inside the private namespace. Normal-network runs were bound to loopback explicitly.

**Offline method.** A temporary unprivileged Linux user/network namespace (`unshare -Urn`) contained both the client and server. Only loopback was up, the route table was empty and an external route lookup returned network unreachable. No host network settings were changed. Initial probes with the client outside the namespace timed out at 45 seconds because loopback was separate. Those probes are excluded from readiness results.

**External dependency.** In `src/Api/Program.cs` the host awaits the GitHub release lookup before serving requests, even with cloud enrichment off. The online outbound histogram recorded a 200 in 0.61834 s. The isolated scrape recorded one attempt with empty status and message in 0.0372068 s. An immediate network failure allowed startup. Slow DNS, silent packet loss, mid-session disconnection, prolonged outages and live cloud polling were not tested. Offline operation does not imply zero outbound attempts.

## Configuration contract

Source references are `src/Api/Program.cs`, `src/Common/Configuration.cs`, `src/Common/Constants.cs`, `src/Common/Observe/Tracing.cs` and `src/Core/AmbientWeatherNetwork/AWNBackgroundCollector.cs`. Defaults below are source-derived unless exercised above.

No ALS configuration file, account or station identifier was required for local submissions. ASP.NET Core default providers are followed by optional **current-working-directory** `configuration.local.json`, variables prefixed `AmbientWeather_`, then command-line arguments. Later values win. The online and cliOverride probes verified both precedence steps. Nested environment keys use a double underscore. The prefix and the AmbientWeather section name are separate.

| Key | Default | Requirement or effect |
|---|---|---|
| Api:HostUrl | `http://*:8080` | Optional. Use a valid available listener address |
| AmbientWeather:EnrichFromAmbientWeatherNetwork | false | Optional cloud collector switch |
| AmbientWeather:ApplicationKey and AmbientWeather:UserApiKey | unset | Both must be nonblank for cloud collection only |
| AmbientWeather:PollingFrequencySeconds | 60 | UInt16. A positive value is required for enabled cloud polling. Zero fails collector validation |
| Observability:Metrics:Enabled | false | Controls scrape route and HTTP/runtime instrumentation, independent of the receiver |
| Observability:Metrics:EnableDotNetRuntimeDebugMetrics | false | Additional diagnostic series when metrics are enabled |
| Observability:Traces:Enabled | false | Optional OpenTelemetry/Jaeger export |
| Observability:Traces:AgentHost | `http://localhost` | Source default. Use an appropriate collector host if enabled |
| Observability:Traces:AgentPort | unset | Exporter receives zero if omitted. Validation helper expects a positive port but is not called in Program.cs. Export was not exercised |
| Observability:Serilog | no explicit sinks | Serilog configuration supports Using, MinimumLevel, overrides and WriteTo sink arguments |
| Developer | empty | No properties declared |

The shipped `src/Api/appsettings.json` includes AllowedHosts wildcard and logging levels Information with Microsoft.AspNetCore Warning. Serilog reads its separate section. `api.configuration.example.json` explicitly enables cloud, metrics and tracing and configures console, file and Loki outputs. It is **not** automatically loaded or representative of defaults. The static data directory is relative to the working directory. JSON reload is requested, but host registration and the collector's initial settings are startup decisions. Live reconfiguration was not verified.

~~~bash
export AmbientWeather_Api__HostUrl=http://127.0.0.1:18272
export AMBIENTWEATHER_OBSERVABILITY__METRICS__ENABLED=true
export AmbientWeather_Observability__Metrics__EnableDotNetRuntimeDebugMetrics=true
# Example of the repeated section name for a cloud setting
export AmbientWeather_AmbientWeather__PollingFrequencySeconds=60
# A final CLI override can disable the scrape endpoint
# --Observability:Metrics:Enabled=false
~~~

**Startup failure reproduced.** Setting the polling interval to -1 caused an unhandled InvalidOperationException during UInt16 binding, with inner ArgumentException and OverflowException. The process aborted before listening (SIGABRT), even with cloud polling disabled. Missing credentials alone did not cause this failure.

## HTTP surface observed

| Path | Method or condition | Result |
|---|---|---|
| `/api/ambientweather/metrics` | GET, including trailing slash | 200, empty body for successful binding and processing |
| Same | GET with conversion or enum error | 400 JSON validation problem with field errors and trace ID |
| Same | GET with JSON body and application/json | 415, empty body |
| Same | GET with soil channel 1 but no channel 4 | 500, empty body |
| Same | POST including form POST, PUT, DELETE, HEAD, plain OPTIONS | 405 with Allow GET |
| Same | OPTIONS with Origin and Access-Control-Request-Method GET | 204. Status alone does not establish browser permission |
| `/metrics` | GET disabled | 404 |
| `/metrics` | GET and POST enabled | 200 Prometheus text format 0.0.4, UTF-8 |
| `/metrics` | HEAD enabled | 200, empty body |
| `/swagger` | GET | 301 to relative location `swagger/index.html` |
| `/swagger/index.html` | GET | 200 HTML |
| `/swagger/v1/swagger.json` | GET / POST | 200 JSON / 404 |
| `/`, `/health`, `/api/settings`, `/api/systemInfo` | GET | 404 |

This is the tested surface, not an exhaustive verb matrix. The controller in `src/Api/Controllers/AmbientWeatherMetricsController.cs` uses query binding on GET despite the request type name and form consumption declaration. Preserve the console path ending in `?` when appending fields.

## Packet behavior and runtime defects

The following observations come from the ordered online cases unless otherwise noted. A successful status alone does not establish that a measurement was stored.

| Synthetic probe | HTTP and next scrape |
|---|---|
| Complete packet, no credentials | 200. Outdoor 68.5 °F, humidity 54%, UTC text 2026-01-02 03:04:05 exported as 1767323045000. Before first submission no weather samples existed |
| Same station with only tempf=70 | 200. Only outdoor temperature changed. Previous humidity and timestamp remained visible online and offline |
| Empty query, unknown-only field or blank optional numbers | 200. No new or changed weather samples |
| No station identity | 200. Temperature 40 stored with macAddress and stationType both none |
| Uppercase query names and second synthetic ID | 200. Independent series, temperature 64 |
| Two tempf parameters, 51 then 52 | 200. First value 51 won |
| tempf=oops together with humidity=99 | 400. Neither measurement updated, including the valid humidity |
| humidity=99999, malformed date or Unix millisecond dateutc | 400 for each. Milliseconds are accepted as output representation but failed as query input |
| Lightning distance 5.5 or 7 | 400 for each. Value 1 bound successfully. No lightning series appeared |
| humidity=150, winddir=500, windspeedmph=-2 | 200. All three implausible values appeared unchanged |
| tempf=NaN | 200. Scrape emitted NaN |
| Older ISO UTC timestamp and tempf=32 | 200. Previous 2026 time regressed to 1704067200000 (2024-01-01), temperature overwritten |
| soilhum4=99 without channel 1 | 200. Channel 4 stayed at 48 |
| soilhum1=66 and tempf=43 without channel 4 | 500 **after** channel 1 and temperature changed. Subsequent tempf=47 returned 200 |

The soil behavior matches `src/Core/MetricsHandlers/PrometheusMetrics/PrometheusHandler.cs:733–738` checking channel 1 before reading nullable channel 4. The 500 is not an atomic rejection. The lightning restriction matches the Boolean enum in `src/Common/Contracts/AmbientWeatherMetricsContracts.cs:107`. Tests also show no physical range or observation-order checks for the sampled fields. Omission retained values over the run. Long-term retention was not timed.

## Prometheus compatibility inventory

The final online scrape declared **43 families**. The debug probe added three. Names and label spelling below come from scrapes. Units come from HELP, source and observed conversions. Histograms include _sum, _count and _bucket with an additional le label on buckets. Runtime series depend on platform, events and scrape timing.

### Weather

All 14 families below are gauges sharing labels `type`, `macAddress`, `stationType`, `source`. Local submissions used source `local`. The cloud path was not run. Ranges below are inclusive. In the debug group all channels together yielded 92 weather series. No distinct output appeared for the submitted lightning, leak, PM2.5, CO₂ concentration or totalrain fields. The co2 battery series is a different measurement.

| Full metric name | Unit | Observed type labels |
|---|---|---|
| ambientweather_api_temperature_f | °F | outdoor, indoor, temp1–temp10, soilTemp1–soilTemp10, pmIndoor |
| ambientweather_api_humidity_percent | % | outdoor, indoor, hum01–hum10 |
| ambientweather_api_dewpoint_f | °F | outdoor, indoor, sensor_01–sensor_10 |
| ambientweather_api_feelslike_f | °F | outdoor, indoor, sensor_01–sensor_10 |
| ambientweather_api_windspeed_mph | mph | wind, gust, 2mAvg, 10mAvg, maxDailyGust |
| ambientweather_api_winddirection_deg | degrees | wind, gust, 2mAvg, 10mAvg |
| ambientweather_api_rain_in | accumulated inches | event, hourly, daily, weekly, monthly, yearly |
| ambientweather_api_baromabsin | inHg | baromabsin |
| ambientweather_api_baromrelin | inHg | baromrelin |
| ambientweather_api_solarradiation_wm2 | W/m² | solarradiation |
| ambientweather_api_uv_index | index | uv |
| ambientweather_api_lowbattery_bool | 0 or 1, low battery flag | indoor, outdoor, co2 |
| ambientweather_api_soilhum | % | soilhum1–soilhum10 |
| ambientweather_api_dateutc | Unix milliseconds | dateutc |

Source caution from `AmbientWeatherPrometheusMetrics.cs:82`: if MAC is absent the original implementation may use a sensitive station identifier as a label. Use synthetic identities and never archive unsanitized production scrapes or query strings.

### Application, ASP.NET Core, runtime and process families

| Name | Type | Labels | Unit or meaning |
|---|---|---|---|
| ambientweather_api_build_info | gauge | version, os, os_version, dotnet_runtime, is_docker | Info value 1 |
| ambientweather_api_http_duration_seconds | histogram | http_method, http_host, http_request_path, http_request_query, http_status_code, http_message | outbound seconds |
| dotnet_build_info | gauge | version, target_framework, runtime_version, os_version, process_architecture, gc_mode | build info (1) |
| dotnet_collection_count_total | counter | generation | collections |
| dotnet_contention_total | counter | — | contentions |
| dotnet_exceptions_total | counter | type | exceptions |
| dotnet_gc_allocated_bytes_total | counter | — | bytes |
| dotnet_gc_collection_count_total | counter | gc_generation | collections |
| dotnet_gc_heap_size_bytes | gauge | gc_generation | bytes |
| dotnet_gc_memory_total_available_bytes | gauge | — | bytes |
| dotnet_gc_pause_ratio | gauge | — | pause ratio (HELP says percentage, scaling unverified) |
| dotnet_jit_il_bytes | gauge | — | bytes |
| dotnet_jit_method_total | counter | — | methods |
| dotnet_threadpool_num_threads | gauge | — | threads |
| dotnet_threadpool_queue_length | histogram | — | queued work items |
| dotnet_threadpool_throughput_total | counter | — | completed work items |
| dotnet_threadpool_timer_count | gauge | — | timers |
| dotnet_total_memory_bytes | gauge | — | bytes |
| http_request_duration_seconds | histogram | code, method, controller, action, endpoint | seconds |
| http_requests_in_progress | gauge | method, controller, action, endpoint | requests |
| http_requests_received_total | counter | code, method, controller, action, endpoint | requests |
| process_cpu_count | gauge | — | CPU cores |
| process_cpu_seconds_total | counter | — | CPU seconds |
| process_num_threads | gauge | — | threads |
| process_open_handles | gauge | — | handles |
| process_private_memory_bytes | gauge | — | bytes |
| process_start_time_seconds | gauge | — | Unix epoch seconds |
| process_virtual_memory_bytes | gauge | — | bytes |
| process_working_set_bytes | gauge | — | bytes |
| dotnet_debug_event_count_total | counter | listener_name, event_source_name, event_name | diagnostic events, debug only |
| dotnet_debug_event_seconds_total | counter | listener_name, event_source_name, event_name | processing seconds, debug only |
| dotnet_debug_publish_thread_count | gauge | listener_name | publishing threads, debug only |

A dash denotes no base labels. The source also declares `ambientweather_api_update_available` and `cache_duration_seconds` in `src/Common/Observe/`. Neither appeared in the captured final scrape. Do not assume those series are present.

## Compatibility boundaries

Preserve the receiver route, query spellings, success body, configuration precedence and observable metric names, label casing and units when evaluating future versions. Treat malformed packets, stale readings, out-of-range values, partial writes and external startup checks as regression evidence for explicit decisions. The fixtures record existing behavior without endorsing defects. This assessment did not exercise real hardware, authenticated cloud traffic, tracing backends, durable storage, load, multi-writer races or observatory safety.

## Separate hardware follow-up — December 24, 2026

The [WS-5000 capture report](WS5000_CAPTURE.md) documents 1,160 real requests replayed after sanitization. All returned 400 on lightning distance 27. Removing that field in diagnostic copies enabled 200 responses. The leading ampersand did not affect the successful controls. The hardware fixtures are separate from this synthetic baseline.
