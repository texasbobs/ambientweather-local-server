# Phase 2.1 — Lightning distance parsing

Started from clean `develop` at `8e489850188740d087007adc8d008bc14c346f8c`, verified against GitHub.

`AmbientWeatherMetricsPostRequest`, `IAmbientWeatherMetrics` and the cloud `Device` property and constructor now use `decimal?` for `Lightning_Distance`. This preserves zero, fractions and absence without a Boolean conversion. Consumers compiled against the former enum must update that member and rebuild. No distance conversion, physical range check, strike interpretation or safety decision is performed. Local units and battery polarity remain unverified.

Configuration and Prometheus definitions are unchanged. Both `EnrichFromAmbientWeatherNetwork` and Prometheus remain disabled by default. Replay explicitly enables metrics and disables cloud enrichment. No lightning series was added.

## Verification

Ubuntu 22.04 x64 under WSL, .NET SDK 10.0.405, isolated Debug build. The solution built with zero errors and the existing CS8619 and CS8629 warnings. NuGet audit was disabled for this test run.

| Check | Observed result |
|---|---|
| NUnit | 22 passed, 0 failed, 0 skipped. The original 16 plus six Newtonsoft.Json cloud tests for missing, null, zero, integer, fraction and invalid text |
| [Hardware fixtures](fixtures/runtime/hardware/ws5000/observations.jsonl) | 16 of 16 changed from HTTP 400 to 200 with empty bodies. All report 27. Each scrape matched the supplied outdoor, indoor and channel 2 temperatures, outdoor humidity, wind speed and direction, UV, solar radiation, relative pressure and six rain fields when present |
| New synthetic HTTP probes | 27, 5.5, 0 and omission returned 200. Invalid text, NaN and Infinity returned 400 with a distance validation error |
| [Phase 0 synthetic online group](fixtures/runtime/synthetic/requests-responses.json) | 32 status checks passed. Only fraction (5.5) and distance (7) changed from 400 to 200. The unrelated soil1 failure remains 500 |

Run from the repository root with the .NET 10 SDK and Python 3 using a clean development environment.

```sh
dotnet build src/AmbientWeatherLocalServer.sln
dotnet test src/AmbientWeatherLocalServer.sln --no-build
python3 tools/test_lightning_distance.py src/Api/bin/Debug/net10.0/Api.dll
```

The script starts a temporary loopback API, replays sanitized hardware targets, then runs synthetic checks in the same process. The existing startup release check may contact GitHub. Synthetic comparisons cover statuses only. Hardware checks cover selected existing series and skip absent fields, so they do not establish freshness or clearing of stale rain values. The original fixtures and historical reports remain unchanged. Live cloud access, new strikes and physical detector behavior were outside this verification.
