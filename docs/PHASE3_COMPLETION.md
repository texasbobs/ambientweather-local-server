# Phase 3 completion — weather data architecture

The [approved architecture](PHASE3_ARCHITECTURE.md) is the decision record and full property inventory. This report describes the implementation submitted for maintainer review on develop after `68a89b9`.

## Reading the store

The local receiver and each decoded cloud device use the same in-process store even with every weather output disabled. Read one `IWeatherReader.Read(StationId)` per operation. A null result means no evidence yet. Use the returned station version, evaluation instant, identity and explicit Local or Cloud stream together. An absent stream has no data. A new read reevaluates age even if the version is unchanged.

For example, `view.Local?.Get(Fields.TempF)` gives a Celsius field view. `Current` withholds stale, invalid, conflicted, unresolved, offline and untimed readings. `LastValid`, its age and freshness describe dated history. `LatestDated`, `BeforeConflict`, `Untimed`, `LastSupplied`, packet presence, source contact and last observation distinguish failure, omission and replay. A reporting sensor can have stale measurements. Displayable ClockSkew stays flagged even after clock catch-up. A monotonic clock regression makes earlier ages unknown. Restart clears all history.

Every publication retains one immutable snapshot and its matching committed change set. The result identifies field transitions, source, event changes and contact. Replays can change contact alone. An older packet can supply a missing channel or a later strike. No queue, persistence, subscription or delivery guarantee exists. Readers can miss intermediate hazards. There is no safety evaluation.

## Configuration and compatibility

The optional `Weather` section is validated at startup. Restart after editing. The following example assumes a dedicated MAC-less local receiver and a separately identified cloud device for the same station. Omit the cloud binding if unused. A binding does not enable cloud polling.

~~~json
{
  "Weather": {
    "StationLimit": 16,
    "MetricIdentityLimit": 64,
    "Stations": [
      { "Id": "garden", "SingleSenderLocal": true, "CloudMac": "00:00:5e:00:53:01" }
    ],
    "Local": { "Seconds": 180, "Families": { "Rain": 300 } },
    "Cloud": { "Families": { "Humidity": 240 } }
  }
}
~~~

- With no bindings, each source gets separate automatic identities for bounded public MACs. Colon, hyphen and compact six-byte hex forms normalize together. Other identifiers are opaque. Automatic station names are process-local. One provisional slot combines MAC-less local senders. Cloud requires a public identity from the reading or device envelope.
- With bindings, only matched sources enter the store. Use `LocalMac` instead of `SingleSenderLocal` for a named local sender. Never bind a shared anonymous receiver as a single sender. This is administrative association only. IDs and source bindings must be unique within their scopes. Station IDs and public identifiers are limited to 64 characters. Keep credentials out of these settings.
- The default local age limit is 180 seconds. Cloud uses three configured polling intervals plus 60 seconds, normally 240 seconds. Override `Seconds` per source or `Families` per source using positive finite seconds representable by TimeSpan. Family names are defined in [Quantities.cs](https://github.com/philosowaffle/ambientweather-local-server/blob/main/src/Core/Weather/Quantities.cs). Existing providers also accept e.g. `--Weather:StationLimit=24` or `AmbientWeather_Weather__Local__Seconds=210`.
- Station limits are 1–64 including reservations and provisional identities. Each station permits one stream per source. The separate Prometheus tuple limit is 1–256, default 64. Once full, existing entries continue updating and additional identities are skipped without eviction. Overlength label identities are skipped. Accepted local packets retain empty HTTP 200 on capacity drops. A core exception returns sanitized 500 before weather output. Cloud processing failures are isolated per decoded device. A response that fails JSON decoding still fails as a whole.
- Prometheus remains opt-in via `Observability:Metrics:Enabled`. Its original-unit gauges follow accepted packets, including delayed or unassigned packets within budget. A late packet can move a gauge back while the authoritative field stays newer. Scrapes lack snapshot atomicity. Output failure cannot roll back a publication.

## Inventory and evidence

[Fields.cs](https://github.com/philosowaffle/ambientweather-local-server/blob/main/src/Core/Weather/Fields.cs) implements the [inventory and conversions](PHASE3_ARCHITECTURE.md#complete-inventory-and-conversions). On each source 159 nullable properties comprise four envelope inputs and 155 fixed slots. The 91 mapped slots plus DateUtc retain their legacy plan. The other 64 slots add no gauges. The catalog tests compare contract names and types, mappings and individual selectors on both sources.

Use existing case-insensitive property names and underscores with the existing local MVC prefix rules. Cloud decoding uses the existing Device names. `TwentyFourHourRainIn`, `TotalRain` and `PM10_In` do not add aliases for `24hourrainin`, `totalrainin` or `pm10_in_aqin`. Unrecognized channels create no fields. Local hourly rain is a reported amount, cloud hourly rain a rate. Interval gust remains raw. The local and cloud PM10_In keys retain distinct documented particle interpretations. Both UV contracts remain nullable short. A local decimal string returns 400 and a fractional cloud JSON token fails integer decoding. Core normalization preserves 3.75.

The 16 historical WS-5000 targets include indoor and outdoor readings, channel 2, intermittent rain and rain battery, and repeated historical lightning data. Replays cannot establish sensor polarity, detector liveness or distance scale. Synthetic tests cover event disappearance, detector reports returning independently, late strikes, distance association and conflict, counter decrease, leak communication loss and source separation. Distance stays decimal with documented local km or cloud miles. No verified hardware profile enables physical conversion.

## Verification on Linux x64 WSL

SDK 10.0.405, four-project solution, Debug. The clean pre-change baseline passed 147/147. For final verification a new empty directory received only tracked and non-ignored new inputs. SHA-256 checks matched before restore and after testing, including all 94 source-tree inputs and the unchanged historical fixtures. The completion report and roadmap bookkeeping were finalized after testing.

~~~bash
s=src/AmbientWeatherLocalServer.sln
dotnet restore "$s" -m:1 -p:NuGetAudit=false
dotnet build "$s" -m:1 --no-incremental --no-restore
dotnet test "$s" -m:1 --no-restore --no-build --logger 'console;verbosity=detailed' --logger trx
~~~

- Restore succeeded. Clean build had zero warnings and zero errors. The complete unfiltered NUnit run executed **170 tests, 170 passed, zero failed or skipped**, in 18.60 seconds. This includes the 147 baseline cases and 23 additions. No dependency changes or fresh advisory audit. Local test sockets were enabled. Hosted tests used an ephemeral loopback port.
- The suite replayed all 16 hardware targets with empty 200 responses and checked selected temperature, humidity and sanitized labels. All 32 approved synthetic statuses passed with the existing Phase 2 expectations. Coverage includes duplicate rejection and recovery, mapped values, credential controls, disabled metrics, synthetic cloud fallback, failed output and the delayed packet divergence.
- Tests raced two source writers and a reader, held an output pending during another publication, and injected a field-set inconsistency after staging multiple updates. The failed merge left the earlier snapshot and change set intact. Another test filled 64 configured stations with both streams and saturated the 256-tuple override.

### Short controlled workload

Each mode used four concurrent tasks, 3,002 packet submissions including setup and final partial recovery, 1,000 concurrent reads and 2,000 changing sender identities. The timed section starts after setup. Both runs retained 16 stations with one local stream each, declined exactly 1,985 new identities, reached version 1,002 for the original station and had zero unexpected errors. Each retained only its latest publication pair. The final temperature-only update preserved humidity history.

| Prometheus | Elapsed | Admitted tuples | Managed heap before → after, bytes | Process RSS before → after, bytes |
|---|---:|---:|---:|---:|
| Off | 45 ms | 0 | 5,048,688 → 5,070,656 | 155,488,256 → 153,841,664 |
| On | 94 ms | 64 | 5,075,856 → 5,126,632 | 153,579,520 → 153,837,568 |

Heap samples use forced collection. RSS uses the shared test process working set. These short runs check retained counts and consistency. They establish no whole-process memory ceiling, long-term growth rate or Raspberry Pi performance threshold. HTTP allocations, cloud response buffering, other metrics and reader-held references remain outside these bounds.

## Deferred verification

Phase 7 requires physical lightning and detector checks before any lightning safety evaluation. Phase 9 retains live cloud and transport compatibility, host lifecycle tests, deployment and platform verification, Docker and the [24-hour native Pi 4 qualification](PHASE3_ARCHITECTURE.md#phase-9-deployment-qualification). No live cloud, Windows, ARM64, Docker or physical sensor transition claims are made here. The separate WebUI remains outside the solution. No new endpoint, optional integration or background worker was added.
