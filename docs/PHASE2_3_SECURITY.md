# Phase 2.3 — Credential exposure review

Starting point was the verified Phase 2.2 commit `2a547826d1401b372fb9b4912da97aae89cce73a` on develop. This addresses ALS-006 in the [initial audit](INITIAL_AUDIT.md). The [runtime baseline](RUNTIME_BASELINE.md), [hardware report](WS5000_CAPTURE.md) and [modernization report](PHASE1_MODERNIZATION.md) describe earlier behavior. The historical fixtures have been preserved.

## Operator impact

**Check dashboards before upgrading.** Passkey-only stations now use `macAddress="none"`. Multiple such stations with the same station type and source can overwrite the same series. The previous passkey-derived series can remain in monitoring storage. Review historical telemetry access and retention, rotate exposed credentials where supported and remove credential-based dashboard selectors. A passkey is not an authentication check in ALS.

Cloud enrichment (`AmbientWeather:EnrichFromAmbientWeatherNetwork`), Prometheus and tracing remain opt-in. Explicit example settings may enable them. No new dependency, station authentication mechanism, integration or weather state model was added.

## Exposure paths and changes

| Surface | Finding and correction |
|---|---|
| [Weather gauges](https://github.com/philosowaffle/ambientweather-local-server/blob/main/src/Core/MetricsHandlers/PrometheusMetrics/AmbientWeatherPrometheusMetrics.cs) | The old missing-MAC fallback published the passkey across weather series. The cloud collector now uses the device MAC when the observation lacks one. Blank public labels and MAC or station type containing the supplied passkey become `none`. Other public MAC and station type values remain visible. |
| [Outgoing HTTP metrics and logs](https://github.com/philosowaffle/ambientweather-local-server/blob/main/src/Common/FlurlConfiguration.cs) | Verbose and failure handlers could log URLs, headers, bodies, reason phrases and exceptions. Per-request body replacement did not cover these channels. All calls now use fixed messages and numeric response status. Retry logs contain the attempt count. The histogram retains its name, seconds unit and label keys. Query and message labels are empty. Host and path use fixed GitHub release and Ambient Weather device templates, otherwise `other`. Methods outside GET and POST become `other`. No weather metric definitions changed. |
| [Cloud client](https://github.com/philosowaffle/ambientweather-local-server/blob/main/src/Core/AmbientWeatherNetwork/ApiClient.cs) and [collector](https://github.com/philosowaffle/ambientweather-local-server/blob/main/src/Core/AmbientWeatherNetwork/AWNBackgroundCollector.cs) | Both keys still travel to the existing HTTPS API in its query. The client disables redirects for that call. Global header forwarding on redirects is no longer forced. Failures cross the client boundary as a generic HttpRequestException without Flurl's URL-bearing inner exception. The collector reports fixed failure messages. Detailed exception categories are lost. |
| [API](https://github.com/philosowaffle/ambientweather-local-server/blob/main/src/Api/Program.cs) | Framework request and binding logs could carry raw request targets or attempted values. Verbose completion events now report status only. Validation responses retain field errors and HTTP 400 but replace attempted values with a fixed message. Unexpected failures use an empty 500 response before the response starts, including in Development. Swagger still describes the public contract and does not receive configuration values. Startup binding failures produce a fixed stderr diagnostic and a nonzero exit. Normal lifecycle messages omit addresses and settings. |
| [Serilog](https://github.com/philosowaffle/ambientweather-local-server/blob/main/src/Common/Observe/Logging.cs), file and Loki | Both logger configurations filter attached exceptions and exclude framework source events, including noisy model binding and hosting diagnostics. Unscoped application events and the collector and file wrapper sources remain. Removed automatic log-context enrichment, release metadata from log messages, file contents, paths and exception details from file diagnostics. The runtime metrics error callback no longer logs the exception object. This reduces troubleshooting detail even at Verbose. The excluded WebUI also drops request logging and raw save exceptions and uses its error handler in Development. |
| [OpenTelemetry](https://github.com/philosowaffle/ambientweather-local-server/blob/main/src/Common/Observe/Tracing.cs) | Automatic HTTP spans and custom enrichment could export query strings, payloads, exception events and caller-controlled metadata. The ALS exporter now subscribes only to ALS operations with explicit resource metadata. Fixed request and cloud operations preserve timing and request status without URL or header attributes. The collector endpoint is no longer logged. The first sentinel run detected inherited W3C tracestate in OTLP. Explicitly clearing it with an empty string fixed the leak. Setting it to null inherited the parent value on this runtime. |

This approach avoids collecting sensitive fields at their source, consistent with the [OWASP logging guidance](https://cheatsheetseries.owasp.org/cheatsheets/Logging_Cheat_Sheet.html#data-to-exclude). The source filter is not a general-purpose secret detector. Future application log templates and span attributes still require review.

## Verification

Fresh .NET 10 Debug solution build in Ubuntu 22.04 x64 under WSL succeeded with 0 errors and the existing CS8619 warning in FileBasedSettingsService.cs. Restore used the existing packages with NuGet audit disabled. Both runtime scripts ran with only loopback available. No live credentials or cloud account were used.

| Check | Result |
|---|---|
| NUnit | 32 passed, 0 failed, 0 skipped. All 28 prior cases plus [four mocked cloud tests](https://github.com/philosowaffle/ambientweather-local-server/blob/main/src/UnitTests/CredentialTests.cs) for both outbound keys and successful deserialization, HTTP 401, HTTP 500 and malformed JSON. Checked exception text including stack traces and absence of an inner exception. |
| [Credential probes](https://github.com/philosowaffle/ambientweather-local-server/blob/main/tools/test_credentials.py) | Passed. Generated a fresh synthetic marker for cloud keys, mixed-case passkey, authorization, API header, cookie, user agent, baggage, tracestate, paths, query keys and values, malformed measurement and invalid startup setting. Scanned response headers and bodies including validation errors, 404, Swagger JSON and the scrape. Checked fallback and public labels. |
| Diagnostics and export | Passed. Verbose console and stderr, structured JSON file, local Loki requests and OTLP Protobuf requests were scanned. Positive checks required actual lifecycle and HTTP messages, cloud failures, cloud histogram output, Loki failure events and both request and cloud spans. The offline collector failed to reach the cloud while local ingestion succeeded. The invalid startup case failed safely. |
| [Runtime replay](https://github.com/philosowaffle/ambientweather-local-server/blob/main/tools/test_lightning_distance.py) | All 16 sanitized hardware targets returned HTTP 200 and selected weather samples matched. All 32 online-group statuses, 7 distance probes and 13 soil moisture cases passed offline. Historical HTTP error text and passkey labels intentionally differ. This was not a byte-level comparison of every response or time series. |

Reproduce from the repository root in a separate Linux workspace with .NET 10, Python 3, iproute2 and unprivileged user/network namespaces available. The credential script refuses to run with a non-loopback interface. It starts temporary local collectors and a separate ALS process, then discards captured data.

~~~sh
dotnet build src/AmbientWeatherLocalServer.sln
dotnet test src/AmbientWeatherLocalServer.sln --no-build
unshare -Urn bash -ec '
  ip link set lo up
  python3 tools/test_lightning_distance.py src/Api/bin/Debug/net10.0/Api.dll
  python3 tools/test_credentials.py src/Api/bin/Debug/net10.0/Api.dll
'
~~~

## Remaining limitations

- Local station uploads still use HTTP GET. Network observers, proxies, browser history, request capture tools and upstream access logs can see raw targets. Restrict access to trusted networks and disable raw request logging outside ALS. Avoid entering secrets into Swagger, public labels, command lines or log configuration.
- MAC and station type are public metadata. ALS cannot recognize arbitrary secrets intentionally placed in public fields. Configuration files, environment variables, process memory, crash dumps, custom sinks, external auto-instrumentation and downstream retention require separate controls. This change does not purge previous data.
- Testing covered the built-in paths and selected failure modes. It did not contact a live authenticated cloud account, run a production telemetry backend, force every middleware exception, or verify Windows, ARM64 or Docker execution. The standalone WebUI retains its previously documented build blockers. The earlier synchronous release check remains. No broad security guarantee follows from a passing sentinel test.
