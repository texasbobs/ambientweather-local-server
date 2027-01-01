# Phase 5 completion — optional REST API v1

**Accepted by the maintainer.** Development began on clean `develop` at `6f2c7775066bf55ed11ad85f43a281bee0e5e1d4`. The [API reference](REST_API.md) documents the five GET routes, schema, units, deployment assumptions, errors and curl and Python examples.

## Delivery and compatibility

- `Integrations:RestApi:Enabled` still defaults to false. When disabled the API registers no routes or Swagger operations. It uses the existing listener and needs neither cloud access nor Prometheus. If an existing custom upload path collides with one of the five routes, ingestion takes precedence. Startup warns and leaves REST inactive.
- [Routing and status](https://github.com/philosowaffle/ambientweather-local-server/blob/main/src/Api/Rest/WeatherApi.cs) expose public IDs, source discovery and actual startup registration outcomes. Both current and health require exactly one explicit local or cloud source. A missing stream returns 404. No source substitution, cross-source merge or inferred device health occurs.
- [Response projection](https://github.com/philosowaffle/ambientweather-local-server/blob/main/src/Api/Rest/WeatherResponses.cs) reads one immutable station view and uses its evaluation instant for the selected source. [Public DTOs](https://github.com/philosowaffle/ambientweather-local-server/blob/main/src/Api/Rest/Contracts.cs) cover all 155 catalog slots, including the 64 without legacy gauges. They separate usable readings, historical samples, invalid and untimed attempts, reporting status and last strike evidence. Canonical units are explicit even where slot names retain wire suffixes.
- The API returns UTC timestamps, nullable ages and values and no-store cache directives. Handler diagnostics and errors omit supplied values and exceptions. REST disables the existing permissive browser cross-origin policy on its own endpoints. Station IDs are public. Private MAC lookup keys, credentials, raw packets and host settings are outside the response contract.
- No changes to Core, packet binding, the weather store, Prometheus write semantics, cloud polling or the WS-5000 capture listener. The Phase 4 factory path and delimiter verification remains open.

## Verification

Linux x64 WSL, SDK 10.0.405, Debug, four-project solution. Baseline and final runs used separate empty directories populated from tracked and non-ignored new files. Restore preceded the non-incremental build. The final manifest matched all 102 source-tree inputs before and after the run, and the working source and tests matched the isolated copy. This report was written after verification.

| Check | Result |
|---|---|
| Clean pre-change baseline | 208 of 208 passed |
| Focused REST, configuration and ingestion endpoint tests | 69 of 69 passed |
| Clean build | Zero warnings, zero errors |
| Complete unfiltered NUnit suite | **219 executed, 219 passed, 0 failed, 0 skipped, 0 inconclusive** in 27.83 seconds |
| Regression continuity | 11 new REST cases. All previous cases retained, accounting for the renamed four-case configuration test and updated Phase 4 expectations for REST availability |
| Historical compatibility | All four fixtures unchanged. The suite includes 16 WS-5000 uploads, 32 synthetic statuses and Prometheus compatibility checks |
| Independent consumer | The documented Python example ran against the clean API build with the example port replaced by an ephemeral loopback port. A synthetic 32 °F upload produced `0 degC` |

Hosted tests covered disabled and enabled route discovery, Swagger, status, source errors, no-store responses, zero and null handling, sanitized errors, private binding and credential sentinels, public ID round trips, cross-origin headers and upload precedence. In-process tests used synthetic local and cloud data and an injected clock. They exercised both 155-slot catalogs, exact stale expiry, invalid and conflicted reports, skewed replay, lightning association and independent source behavior. A deterministic race paused the reader after capturing a view, advanced time and published another version before response projection. The response retained the first version and evaluation time with exactly one station read.

Reproduce the full run in a clean source copy with local sockets permitted.

~~~bash
s=src/AmbientWeatherLocalServer.sln
dotnet restore "$s" -m:1 -p:NuGetAudit=false
dotnet build "$s" -m:1 --no-restore --no-incremental
dotnet test "$s" -m:1 --no-restore --no-build --logger 'console;verbosity=detailed' --logger trx
~~~

## Limitations

Use a trusted network. The shared HTTP listener has no built-in authentication or access control. Status reports initialization and registration, without asserting successful cloud polls, fresh data or continuous exporter operation. Safety evaluation is unavailable. Detector health remains unknown and distance units retain documented evidence status. No live cloud, physical sensor, Windows, ARM64, Docker, external documentation deployment or platform qualification was performed. No new packages or advisory audit were introduced.
