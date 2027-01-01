# Phase 2.2 — Independent soil moisture channels

Starting commit `96aea5e94154ddcd6f6d71e4a50b626a6bf9f23f` on `develop`.

In [PrometheusHandler.ProcessSoilMoist](https://github.com/philosowaffle/ambientweather-local-server/blob/main/src/Core/MetricsHandlers/PrometheusMetrics/PrometheusHandler.cs), channel 4 checked `SoilHum1.HasValue` before reading `SoilHum4.Value`. The guard now checks `SoilHum4.HasValue`. Review of channels 1–10 found no other mismatch between the guard, label and value. This was the only production code change.

## Differences from Phase 0

| [Synthetic online case](fixtures/runtime/synthetic/requests-responses.json) | Phase 0 | Phase 2.2 |
|---|---|---|
| soil1, channel 1 alone with temperature | HTTP 500 after partial updates when channel 4 was read | HTTP 200, channel 1 reports 66 without requiring channel 4 |
| soil4, channel 4 alone | HTTP 200, reading 99 ignored | HTTP 200, channel 4 reports its own reading |
| fraction and distance | HTTP 400 | HTTP 200 as established in Phase 2.1 |

The online replay checks statuses. Separate tests verify values using distinct synthetic stations so that existing samples cannot mask missing updates. The existing `ambientweather_api_soilhum` gauge still reports percent with labels `type` (soilhum1 through soilhum10), `macAddress`, `stationType` and `source`. An explicit zero is reported. Omitted readings produce no update and previously published samples may remain visible. No freshness or clearing behavior changed.

## Verification

Fresh Debug build in an isolated Ubuntu 22.04 x64 WSL workspace using .NET 10. NuGet audit was disabled for this build. No dependencies changed.

| Check | Result |
|---|---|
| Solution build | 0 errors, CS8629 resolved. Existing CS8619 remains at FileBasedSettingsService.cs line 31 |
| [NUnit](https://github.com/philosowaffle/ambientweather-local-server/blob/main/src/UnitTests/SoilMoistureTests.cs) | 28 passed, 0 failed, 0 skipped. Includes all 22 prior cases and six cases for channels 1 and 4 alone, together, absent and individually zero |
| [Loopback replay](https://github.com/philosowaffle/ambientweather-local-server/blob/main/tools/test_lightning_distance.py) | 13 soil requests returned HTTP 200 with empty bodies. Exact gauge samples and HELP/TYPE lines matched for each channel individually, neither, both 1 and 4, and all ten zero |
| Existing synthetic checks | All 32 online statuses and seven lightning probes passed with the documented expectations |
| [WS-5000 fixtures](fixtures/runtime/hardware/ws5000/observations.jsonl) | 16 of 16 HTTP 200 and selected weather scrapes matched. Soil coverage comes from synthetic inputs |

To reproduce from the repository root with Python 3 and the .NET 10 SDK, run

```sh
dotnet build src/AmbientWeatherLocalServer.sln
dotnet test src/AmbientWeatherLocalServer.sln --no-build
python3 tools/test_lightning_distance.py src/Api/bin/Debug/net10.0/Api.dll
```
