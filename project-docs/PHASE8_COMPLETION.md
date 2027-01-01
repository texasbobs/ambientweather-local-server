# Phase 8 verification and handoff

The optional [InfluxDB v2 writer](INFLUXDB.md) was implemented against 14d8b7e. No new package, persistent queue, cloud requirement or change to safety policy. The [architecture and preview plan](PHASE8_ARCHITECTURE.md) describes the integration boundary. **Phase 8 accepted.** Following HTTP 204, the maintainer independently verified all 42 expected field rows in InfluxDB Data Explorer and approved the existing schema unchanged.

Grafana can derive historical dew point and dew point spread. ALS continues to calculate dew point for Alpaca ObservingConditions, SafetyMonitor and REST. No calculated fields were added to the archive.

## Live acceptance

The public example uses synthetic dates and identifiers. Substitute the organization, bucket, station and observation interval of your own authorized test. Measurement values and the one-minute interval are preserved.

The remote health endpoint reported v2.10.1. A private, temporary ALS process used an ephemeral loopback TCP port, REST and Prometheus diagnostics, explicit SingleSenderLocal binding and the operator-supplied restricted token file. HTTP was explicitly enabled for this LAN exercise. Prefer HTTPS in service. No credential appeared in captured process output. The test left the existing collector, station destination, remote container and historical fixture file alone.

Two sanitized WS-5000 GETs from [observations.jsonl](fixtures/runtime/hardware/ws5000/observations.jsonl) were rebased in memory. Both returned 200. The writer recorded one attempt and one HTTP 204 batch, zero retries, failures, skips or drops, zero pending and active REST status. The test host shut down with exit code 0. No database cleanup was performed.

| Fixture sequence | Observed UTC | Unix ms | Outdoor °C | Humidity % |
|---|---|---:|---:|---:|
| 5 | 2000-01-01T01:17:34Z | 946689454000 | 6.388888888888889 | 38 |
| 37 | 2000-01-01T01:18:34Z | 946689514000 | 5.611110263400608 | 39 |

Example organization `example-org`, bucket `example-bucket`, measurement `als_weather_v1`, tags `station=example-replay` and `source=local`. The following 21 fields per timestamp were verified by replaying the same packets against a separate loopback receiver. The maintainer confirmed all 21 fields at both timestamps.

| Unit | Fields |
|---|---|
| °C | `outdoor_temperature_c`, `indoor_temperature_c`, `temperature_2_c` |
| % | `humidity_pct`, `indoor_humidity_pct` |
| degrees | `wind_direction_deg`, `wind_direction_avg_10m_deg` |
| m/s | `wind_speed_m_s`, `wind_speed_avg_10m_m_s`, `wind_gust_reported_m_s`, `wind_gust_daily_max_m_s` |
| mm | `rain_hourly_reported_mm`, `rain_daily_mm`, `rain_weekly_mm`, `rain_monthly_mm`, `rain_yearly_mm`, `rain_event_mm` |
| hPa | `pressure_relative_hpa`, `pressure_absolute_hpa` |
| UV index | `uv_index` |
| W/m² | `solar_radiation_w_m2` |

Scoped Flux attempts by bucket name and ID both returned HTTP 404 with the supplied credential. The response does not establish whether read permission is absent. No privileges changed. In Data Explorer select the configured organization and run the following with read access. Expect 42 field rows across the two timestamps.

~~~flux
from(bucket: "example-bucket")
  |> range(start: 2000-01-01T01:17:34Z, stop: 2000-01-01T01:18:35Z)
  |> filter(fn: (r) => r._measurement == "als_weather_v1" and
      r.station == "example-replay" and r.source == "local")
~~~

## Regression procedure

Linux x64 WSL, .NET SDK 10.0.405, runtime 10.0.16. The baseline passed 336 of 336. For each formal run, copy the sorted tracked and nonignored untracked inventory from the lowercase WSL repository into a new empty directory. Compare the inventory and SHA-256 manifest before restore. From the isolated src directory run these commands with loopback access.

~~~sh
dotnet restore -m:1 -p:NuGetAudit=false
dotnet build -m:1 --no-restore
dotnet test --no-build --no-restore -m:1
~~~

The suite uses no live secret or database. Tests cover actual HTTP fixture replay to a private listener, startup precedence, redaction, file restrictions, numeric schema, source precision, stale boundaries, conflicts, duplicates, cancellation, retries, saturation and injected transport and worker failures. Controlled-time safety tests compare disabled output, a full queue and a throwing handoff through clear, trip, hold and recovery. The existing safety feed remains independent.

Final clean solution build succeeded with zero warnings and zero errors. **368 NUnit tests passed, zero failed, zero skipped in 57 seconds.** All 122 source-tree files matched the intended SHA-256 manifest in both locations after execution. Documentation was updated afterward. The hardware fixture and independent audit report matched their baseline hashes. NuGet vulnerability auditing was disabled for these restores. No dependency changed.

The live acknowledgment was obtained on the initial implementation. Subsequent changes hardened endpoint validation, isolated diagnostics, classified 408 as uncertain and added tests. The encoder was unchanged. The final tests used isolated receivers to avoid additional permanent test data.

## Outage and recovery exercise

A self-contained linux-x64 Release build ran three isolated loopback instances concurrently with private commissioned safety state, REST, Prometheus and ephemeral discovery ports. A synthetic HTTP receiver used a dummy credential. In the outage case it delayed each of the first three responses by two seconds and returned 503, then returned 204. No remote services were involved.

Each instance received 1,600 sequential uploads with advancing observation seconds and then a fresh 40 mph wind hazard. The synthetic weather age limit was 3,600 seconds to load the queue. Safety used the shorter limits in the [illustrative policy](SAFETY_MONITOR.md), so early samples were stale for safety. Startup inhibition remained in effect. All three instances reached weather and safety version 1,601 and reported wind_high. During the outage the writer exposed degraded status while the safety decision sequence continued advancing.

| Writer | Upload p95 / p99 ms | RSS at 1,600 KiB | CPU seconds | GC heap bytes | HTTP body bytes sent |
|---|---:|---:|---:|---:|---:|
| Disabled | 2.33 / 2.96 | 133,408 | 7.10 | 4,602,880 | 0 |
| Healthy | 2.27 / 3.29 | 134,832 | 7.29 | 4,634,968 | 339,150 |
| Outage | 2.43 / 4.26 | 134,988 | 7.88 | 4,802,152 | 74,613 |

Latency covers the first 1,600 GETs including loopback connection setup. CPU is cumulative process time. The outage run included 45 additional seconds of observation. Heap sums reported generations 0, 1, 2 and LOH at the last scrape. Each process reported 13, 2 and 1 collections in generations 0, 1 and 2. Payload bytes include retries and exclude framing. The healthy receiver acknowledged 50 full batches before shutdown. The final single hazard was still inside its flush window on that run.

The failed writer reached 256 pending commits with one 32-point batch in flight. It counted 1,313 queue evictions and 32 abandoned points after two retries, for 1,345 total drops. It issued one fixed warning, waited through backoff, acknowledged eight batches (256 points), returned to active and drained to zero. The three failed attempts were counted as uncertain. All hosts exited cleanly. The short run demonstrates bounded backlog and recovery. It cannot establish long-term memory behavior or a platform capacity guarantee.

## Phase 8A handoff and current commissioning status

A temporary self-contained release was built with `dotnet publish Api/Api.csproj -c Release -r linux-x64 --self-contained true` from a separate source copy. The application sources matched the regression manifest. Included .NET and ASP.NET Core runtimes were 10.0.16. The verified sorted file checksum manifest had SHA-256 `46cce225d17b1f033001309cd173fc0daf7a70a7d2f7ac3069a014d3506ad87b`. This build predates the acceptance commit.

- Keep the test points unless deletion is separately authorized.
- The earlier temporary deployment proposal is superseded. The dedicated Ubuntu Linux x64 VM now hosts the accepted release at `ef76ac2b940244954e543ea244a093d6acea9e3e` for supervised live testing. Its verified 388-file manifest SHA-256 is `2eab944a53290757f3ecbde8353a00c839df5208ef53b1e6d1f3b7b133e88bfb`. Checkpoints 8A.1 through 8A.5 are accepted.
- [Checkpoint 8A.5](PHASE8A5_COMMISSIONING.md) verified 12 consecutive live station updates and two more after a controlled restart. NINA GUI discovery, connection and measurement display were confirmed. Automatic reconnection remains an 8A.7 recovery test. Capture tooling is optional diagnostics only.
- [Checkpoint 8A.6](PHASE8A6_COMMISSIONING.md) enabled authenticated live writes with the protected VM credential. The maintainer verified all 21 fields, consistent timestamps, plausible values and legitimate zeros without comparing every value. Grafana verification is accepted for currently available measurements, including lightning count and raw battery status. Natural strike time and distance remain pending. ALS runs under supervision with cloud enrichment and SafetyMonitor disabled.
- Follow the [supervised preview procedure](PHASE8_ARCHITECTURE.md#phase-8a-supervised-development-preview). Automatic startup is enabled and verified. One supervised VM reboot confirmed automatic ALS startup and natural ingestion recovery. Exact reboot-to-first-observation timing was not captured. The persistent 60-second endurance sampler is installed, verified and running outside the repository. Checkpoint 8A.7 remains in progress. Sampler reboot persistence and seven-day endurance acceptance remain pending. External-client reconnection and unattended commissioning are deferred until after public preview. The former ambiguous Phase 8 failure-injection checkpoint was removed; application-level fault verification remains tracked under ALS-SAF-007, ALS-SAF-024 and ALS-SAF-027. Docker image verification and historical privacy release gates remain open.
- Use of the permanent VM does not establish production qualification or authorize unattended observatory operation. Lightning protection remains unavailable.

## Phase 8B production acceptance

[Phase 8B](PHASE8B_PLAN.md) is accepted at commit `66d99574e58d9f70922cf5a96fbc83b4fd8f0a1f`. Independent maintainer readback confirmed 10 observation rows, both new lightning fields, legitimate zeros and continued archival of existing weather measurements. An exhaustive independent comparison of all 230 values was not performed. The production instance remains supervised, with SafetyMonitor, cloud enrichment and automatic startup disabled. No production backfill was performed.

Outstanding qualification includes natural strike timestamp and distance verification, detector availability and battery status, Phase 7B lightning safety, NINA automatic reconnection and Checkpoint 8A.7. Public release gates remain the Docker image and layer inspection and disposition of historical privacy findings. See [Phase 8B acceptance and verification](PHASE8B_PLAN.md).

## Checkpoint 8A.7 status

Grafana verification is accepted for all currently available measurements, including lightning count and raw battery status. Natural strike time and distance remain pending. Automatic ALS startup is enabled and verified. Supervised VM reboot recovery is accepted. The lightweight endurance sampler is installed, verified and running with a persistent systemd timer. Checkpoint 8A.7 remains in progress. Actual sampler persistence through a later reboot, seven-day endurance acceptance remains open. External-client reconnection and unattended commissioning are deferred until after public preview. Application-level fault-injection verification remains tracked against applicable safety requirements and is not accepted by removing the ambiguous checkpoint. Public release gates remain unchanged.
