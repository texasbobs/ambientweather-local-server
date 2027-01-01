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
| [Cloud client](https://github.com/philosowaffle/ambientweather-local-server/blob/main/src/Core/AmbientWeatherNetwork/ApiClient.cs) and [collector](https://github.com/philosowaffle/ambientweather-local-server/blob/main/src/Core/AmbientWeatherNetwork/AWNBackgroundCollector.cs) | Both keys still travel to the existing HTTPS API in its query. The production client disables automatic redirects. A redirect response is an unsuccessful request and follows the existing generic, sanitized failure path; ALS does not contact the redirect target. Successful responses and cancellation retain their existing behavior. The collector reports fixed failure messages. Detailed exception categories are lost. |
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

## Deployment responsibilities

Station firmware can send PASSKEY in the GET query. Cloud polling sends the application and user keys in the upstream HTTPS query. TLS protects a request in transit up to its termination point. A terminating proxy and the destination can read the full target. Configure access and error logs to omit query strings, authorization headers, cookies and request bodies, including on rejected requests. Verify the resulting logs with synthetic values before connecting a station. Restrict the InfluxDB token file to the service identity and restart the writer after rotation. Its authorization header is visible to the write endpoint and any terminating proxy.

Opt-in OTLP exports the machine name, OS version, .NET runtime version, service name and version along with operation timing and correlation IDs. Administrators select trusted collectors, transport protection, readers and retention periods for traces, Loki, local files, Prometheus history and backups. ALS filtering applies before its configured sinks. Independently configured proxies, host agents and downstream enrichment need their own redaction and retention policies.

The loopback credential probe exercises a healthy OTLP collector, a collector returning HTTP 503 after inspecting a trace batch, and a reserved port refusing connections. It commissions a synthetic SafetyMonitor, exercises local InfluxDB writes and scans the resulting ALS output. The mock InfluxDB endpoint is the intended recipient of the token. The probe checks its authorization header separately from the payload. The cloud success case uses an injected HTTP message handler in NUnit.

A loopback NUnit test uses the same transport factory as the production cloud client and tests both same-origin and cross-origin 302 responses. In both cases the original 302 is returned and no second request is made, including when the Location repeats the synthetic credential query. Cloud requests that depend on an upstream redirect will now fail through the existing sanitized handling until ALS is configured to reach the final endpoint directly. This intentionally prevents credential forwarding; it does not change successful direct responses, cancellation or collector recovery. The test uses synthetic URLs over loopback HTTP and makes no claim about current upstream redirect behavior.

Local qualification now includes the full NUnit suite, the credential probes, detector controls, privacy sentinels, repository privacy scan and whitespace validation. The hosted PR workflow runs detector controls and loopback-only credential/telemetry probes on Linux x64. The runner's `sudo` creates the network namespace and brings up loopback; `setpriv` restores the original runner UID/GID and the probe's required `HOME`, `PATH` and `DOTNET_ROOT` before starting ALS. The probe's existing interface guard requires that only `lo` is present. Local sandbox policy blocks sudo elevation with `no new privileges`, so the privileged namespace-creation and root-to-runner drop sequence can only receive end-to-end confirmation on the hosted runner. Hosted qualification is pending; the remediation remains open until that evidence is reviewed.

Run `python3 -B tools/test_credential_detectors.py` for encoded sentinel and OTLP field controls. The probe accepts identity and gzip HTTP entity encoding and inspects the ALS exporter's OTLP trace protobuf fields. An unknown field, wire type or encoding requires review. Weather-series snapshots exercise two configured identity limits. The failure scenarios require continued ingestion, a wind safety veto and clean SIGTERM exit within 15 seconds.
