# Phase 6 completion — Alpaca ObservingConditions

**Accepted by the maintainer.** Work began on clean `develop` at `16ba6b0a980a3fa21658967e325b86694c46c8bc`. The [device reference](ALPACA.md) covers configuration, source mappings, units, errors, deployment, NINA and [official specification versions](ALPACA.md#specification-baseline).

## Implementation

- [Registration](https://github.com/philosowaffle/ambientweather-local-server/blob/main/src/Api/Alpaca/AlpacaServer.cs) requires explicit enablement, a station bound to the selected source and a stable public GUID. Disabled or invalid devices expose no Alpaca routes or UDP listener. Custom upload paths take precedence. The existing REST status reports implementation, request and discovery state. All optional integrations remain disabled by default.
- [Discovery](https://github.com/philosowaffle/ambientweather-local-server/blob/main/src/Api/Alpaca/Discovery.cs) uses IPv4 UDP v1 and the actual HTTP port. Failure leaves HTTP and ingestion running. [Protocol handling](https://github.com/philosowaffle/ambientweather-local-server/blob/main/src/Api/Alpaca/AlpacaProtocol.cs) covers management, HTML setup guidance, transactions, forms and sanitized responses. No public endpoint edits configuration.
- [ObservingConditions V2](https://github.com/philosowaffle/ambientweather-local-server/blob/main/src/Api/Alpaca/ObservingConditions.cs) reads the authoritative store directly. Each weather read uses one immutable station view, one freshness evaluation and the selected outdoor source. Local and cloud support temperature, dew point, humidity, absolute pressure, wind speed and direction. Only cloud supplies a verified rain rate. A device connection is independent of sensor availability.
- ALS rejects unsupported averaging periods and cannot trigger hardware refresh. Sensor ages use dated observations. An unavailable measurement returns a driver error. Unsupported capabilities return NotImplemented. DeviceState omits unavailable values and includes a timestamp only for a common observation instant.
- The implementation adds no dependencies, polling loops for weather, per-client history or persistent state. Discovery uses one receive loop with a fixed buffer. There are no changes to Core, ingestion contracts, cloud polling, Prometheus, historical fixtures or the live WS-5000 listener on port 8080. SafetyMonitor, safety evaluation and InfluxDB remain unimplemented.

## Automated verification

Linux x64 WSL, .NET SDK 10.0.405, four-project Debug solution. Baseline and final runs used separate empty directories populated from tracked and non-ignored new files. Each run restored packages before a non-incremental build. The final manifest matched the isolated files before and after testing. All 108 source-tree inputs matched the working tree. This report was added afterward.

| Check | Result |
|---|---|
| Clean pre-change baseline | 219/219 passed |
| Focused Alpaca, REST and integration configuration tests | 71/71 passed |
| Clean build | 0 warnings, 0 errors |
| Complete unfiltered NUnit run | **241 executed, 241 passed, 0 failed, 0 skipped, 0 inconclusive** in 37.32 seconds |
| Regression continuity | 22 added cases, all prior cases retained with updated availability expectations |

[Hosted tests](https://github.com/philosowaffle/ambientweather-local-server/blob/main/src/UnitTests/AlpacaTests.cs) exercised real HTTP and loopback UDP sockets, malformed datagrams, discovery bind failure, management registration, disabled behavior, invalid settings, upload conflicts, source independence, sanitized errors, transaction casing and concurrency, common methods and connection state. [Store-backed tests](https://github.com/philosowaffle/ambientweather-local-server/blob/main/src/UnitTests/AlpacaWeatherTests.cs) covered synthetic local and cloud observations, conversions, missing fields, stale and invalid readings, zeroes, untrusted timing, unsupported properties, age, sparse updates and concurrent publication.

Reproduce in a clean source copy with local sockets available. The verification restore disabled NuGet auditing. This run did not assess dependency vulnerabilities.

```sh
s=src/AmbientWeatherLocalServer.sln
dotnet restore "$s" -m:1 -p:NuGetAudit=false
dotnet build "$s" -m:1 --no-incremental --no-restore
dotnet test "$s" -m:1 --no-restore --no-build --logger trx
```

## Official ASCOM checks

[ASCOM Conform Universal 4.5.3](https://github.com/ASCOMInitiative/ConformU/releases/tag/v4.5.3) build 56334 ran against ObservingConditions device 0 on a temporary loopback HTTP port with a fresh dated synthetic local upload. These were separate official CLI runs against the clean build.

| Command with the device URI | Final result |
|---|---|
| `conformu alpacaprotocol` | Exit 0, no errors, issues or information alerts |
| `conformu conformance` | Exit 0, no errors, warnings or issues. All tested members met response-time targets |

The initial protocol run flagged acceptance of incorrect PUT key casing. ALS now follows [Alpaca API Reference v12](https://ascom-standards.org/AlpacaDeveloper/ASCOMAlpacaAPIReference.html) §§2.2.2–2.2.3. GET accepts arbitrary key casing and PUT expects the defined names. ConformU accepted the instantaneous-only AveragePeriod implementation. These results cover the tested device configuration. Discovery and management coverage comes from the automated tests.

## NINA interoperability and remaining limits

The installed Windows `NINA.Equipment` assembly version 3.2.0.9001 ran its real `MyWeatherData.AscomObservingConditions` adapter in an isolated headless .NET process. A direct Alpaca device descriptor pointed to the clean ALS build on loopback. The adapter connected, read 15 °C, 65% humidity, 7.2222 °C dew point, 998.984755 hPa, 4.4704 m/s and 180° direction, then disconnected. NINA returned NaN for unsupported local RainRate, WindGust and SkyQuality. ALS sent ASCOM errors for those properties.

The test did not launch the NINA GUI, use an existing profile or exercise NINA discovery. Physical LAN broadcast, firewall and container traversal, real station hardware, live cloud and Raspberry Pi deployment were not tested. IPv6 multicast is outside this IPv4 implementation. Phase 4 WS-5000 factory path and delimiter verification remains open. Deployment and endurance work remains in Phase 9. The device requires a trusted network and provides no safety verdict.
