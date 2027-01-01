# Phase 4 completion — integration configuration

**Software implementation accepted by the maintainer.** One hardware prerequisite remains open before adopting a different default upload path. The starting point was clean `develop` at `a9c0d41596cac5ba85fa7b49a55a298007a1ddaf`.

## Configuration and compatibility

- [Typed settings](https://github.com/philosowaffle/ambientweather-local-server/blob/main/src/Common/Configuration.cs) retain the existing `Observability:Metrics:Enabled` and `AmbientWeather:EnrichFromAmbientWeatherNetwork` keys. Both default to false. No migration or second Prometheus switch is required. The cloud keys, polling frequency, timeout, response decoding and device handling are unchanged.
- Independent `Enabled` flags under `Integrations:RestApi`, `Integrations:Alpaca:ObservingConditions`, `Integrations:Alpaca:SafetyMonitor` and `Integrations:InfluxDB` all default to false. A true value records a request. Startup issues a specific standard-error warning for each unavailable integration and continues without registering any of those services. No discovery, device, safety evaluation, REST reader or database writer is present.
- [Startup validation](https://github.com/philosowaffle/ambientweather-local-server/blob/main/src/Api/StartupConfiguration.cs) rejects malformed switches, unknown names in the new Integrations section and invalid literal routes before listening. Diagnostics use fixed setting names and guidance. They omit input values, arbitrary unknown keys and exception details. As before, missing cloud keys or a zero polling interval with enrichment requested prevent collector registration and leave local ingestion available. A value that cannot bind to the polling interval type still fails startup.
- The weather store is registered independently. Prometheus weather output remains opt-in and consumes accepted packets after the core decision. Prometheus initialization exceptions produce a warning and allow host setup to continue. The tests exercised enabled and disabled startup and injected output failure after publication. They did not inject a failure inside the third-party runtime collector.
- Restart to change routes and integration registration. Command-line values override `AmbientWeather_`-prefixed environment variables, which override `configuration.local.json` in the working directory. The [local-only example and option reference](../user-documentation/configuration/json.md#local-ingestion-and-integrations) show the defaults. The [existing advanced example](https://github.com/philosowaffle/ambientweather-local-server/blob/main/api.configuration.example.json) retains its explicit opt-ins, including cloud polling with placeholders, tracing and remote logging.

## WS-5000 path evidence

The vendor's [WS-5000 manual, Customized screens, pages 51–52](https://ambientweather.com/mwdownloads/download/link/id/1081/#page=51) shows `/data/report/` with the AMBWeather protocol. [Ambient Weather's protocol notes](https://ambientweather.com/support/aw-misc) describe an ampersand between fields. The [recorded WS-5000 targets](WS5000_CAPTURE.md) show `?&` on an operator-configured legacy route. These sources establish the displayed path, field separator and observed request shape separately. They do not establish the factory request target on this station's firmware.

The default remains `/api/ambientweather/metrics`. Set `Api:IngestionPath` to `/data/report/` or another supported literal path to add a route. Both routes use the same controller, model binding, validation, weather store and response behavior. No redirect is required. Equivalent case or trailing-slash variants of the legacy path register only once.

Before changing the default, record the target firmware version, untouched Customized path field and a sanitized request path with its first query separator on an isolated receiver. Preserve the live capture listener. No console change or live capture was performed for this assignment.

## Verification

Linux x64 WSL, .NET SDK 10.0.405. Baseline and final full verification used distinct empty directories. Each received tracked and non-ignored new inputs without previously built output. Source and test manifests matched the intended working tree before restore and after testing. The final manifest contained 98 files under `src`. This report was added after the run.

| Check | Result |
|---|---|
| Pre-change unfiltered baseline | 170 of 170 passed |
| Focused configuration, endpoint and weather integration tests | 84 of 84 passed |
| Clean non-incremental Debug build | Four projects restored, zero warnings and zero errors |
| Complete unfiltered NUnit suite | **208 executed, 208 passed, 0 failed, 0 skipped, 0 inconclusive** in 23.27 seconds |
| Baseline comparison | All 170 original test names retained, 38 added |
| Compatibility | All 16 historical WS-5000 targets and 32 approved synthetic statuses passed. Fixtures unchanged. |

Actual API processes used private working directories and ephemeral loopback ports. Tests checked provider overrides, default and explicit Prometheus behavior, the documented path, legacy routing, rejection and recovery, gauge values, sanitized startup failures, both Alpaca device flags, absent services and incomplete cloud credentials. Port 8080 was left untouched. No live cloud, native device, Docker or additional platform qualification was performed.

Reproduce the unfiltered run in a fresh source copy with the existing dependencies available and local test sockets permitted.

~~~bash
s=src/AmbientWeatherLocalServer.sln
dotnet restore "$s" -m:1 -p:NuGetAudit=false
dotnet build "$s" -m:1 --no-restore --no-incremental
dotnet test "$s" -m:1 --no-restore --no-build --logger 'console;verbosity=detailed' --logger trx
~~~

No new dependencies were introduced. This run did not refresh the advisory audit.
