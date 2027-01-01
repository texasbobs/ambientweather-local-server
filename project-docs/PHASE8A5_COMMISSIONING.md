# Checkpoint 8A.5 — Direct station cutover

**Accepted for live ingestion.** [8A.4 accepted](PHASE8_COMPLETION.md#phase-8a-handoff-and-current-commissioning-status). No synthetic observations, archival writes, cloud polling, automatic startup or SafetyMonitor during 8A.5. Keep actuators disconnected.

Public station labels are illustrative. The observation date and installation details are withheld.

## Diagnostic baseline and rollback

The existing station observations.jsonl contains 7,718 observations in the diagnostic baseline. Median interval across 7,717 pairs was 58.385 seconds. The last 60 intervals ranged from 57.116 to 58.853 seconds with a median of 58.392 seconds. The last GET used the legacy metrics path with a leading ampersand in the query and no MAC.

The previous forwarding route remained configured but the diagnostic receiver was inactive. Preserve rollback settings privately and check the receiver before switching back. Keep the original files intact and use a fresh directory for any later diagnostic session.

## Readiness and live evidence

ALS started manually around 03:13 UTC with synchronized time. LAN status, station metadata, metrics and Alpaca management returned HTTP 200. UDP discovery advertised port 8080. The sole configured device was ObservingConditions device 0. SafetyMonitor returned 404. The administrative station example-station had no version or sources before cutover.

The operator confirmed saving the direct station configuration. Use the configured receiver host on TCP 8080 with the console path `/api/ambientweather/metrics?`. Verify console settings locally before cutover. The diagnostic archive remained at 7,718 records.

Sampled the administrative station example-station over the LAN approximately every two seconds. Each new version was checked across metadata, current and health responses and rechecked after scraping metrics and querying ObservingConditions. All 14 snapshots had only the local source, valid advancing UTC observation and receipt times, and 155 REST field slots. This measures accepted observations, without a separate packet trace or independent calibration reference.

Times below are UTC on an unspecified day. Receipt times are truncated to milliseconds. Direction follows Alpaca calm-wind semantics. Pressure is absolute.

| Restart | Version | Observed | Received | °C | RH % | m/s | Direction ° | hPa |
|---|---:|---|---|---:|---:|---:|---:|---:|
| before | 1 | 03:15:39 | 03:15:40.002 | 7.61 | 46 | 1.198 | 146 | 986.12 |
| before | 2 | 03:16:37 | 03:16:38.414 | 7.61 | 46 | 0.000 | 0 | 986.18 |
| before | 3 | 03:17:36 | 03:17:36.838 | 7.61 | 46 | 0.000 | 0 | 986.18 |
| before | 4 | 03:18:34 | 03:18:35.213 | 7.61 | 46 | 0.000 | 0 | 986.29 |
| before | 5 | 03:19:34 | 03:19:34.870 | 7.50 | 46 | 0.000 | 0 | 986.12 |
| before | 6 | 03:20:33 | 03:20:33.247 | 7.50 | 46 | 0.000 | 0 | 986.18 |
| before | 7 | 03:21:31 | 03:21:31.620 | 7.50 | 46 | 0.599 | 115 | 986.18 |
| before | 8 | 03:22:29 | 03:22:30.015 | 7.50 | 46 | 0.000 | 0 | 986.12 |
| before | 9 | 03:23:28 | 03:23:28.380 | 7.50 | 46 | 0.000 | 0 | 986.12 |
| before | 10 | 03:24:26 | 03:24:26.762 | 7.50 | 46 | 0.000 | 0 | 986.29 |
| before | 11 | 03:25:25 | 03:25:25.158 | 7.39 | 46 | 0.000 | 0 | 986.12 |
| before | 12 | 03:26:23 | 03:26:23.566 | 7.39 | 47 | 0.000 | 0 | 986.18 |
| after | 1 | 03:27:21 | 03:27:21.985 | 7.28 | 47 | 0.000 | 0 | 986.18 |
| after | 2 | 03:28:20 | 03:28:20.406 | 7.28 | 47 | 0.000 | 0 | 986.12 |

Before restart the 11 receipt intervals ranged from 58.365 to 59.657 seconds, median 58.395 seconds. Apparent receipt minus observation offsets ranged from 0.159 to 1.414 seconds, including whole-second timestamp precision and clock differences.

All 21 compared measurements per update were valid, present, fresh and time-trusted. Prometheus dateutc matched each observation in Unix milliseconds. Compared three temperatures, two humidities, four wind speeds, two directions, six rain totals, two pressures, UV and solar radiation against REST after converting Fahrenheit to Celsius, mph to m/s, inches to mm and inHg to hPa. All 294 comparisons passed within 0.00001 in normalized units. All 84 Alpaca reads returned success and agreed with temperature, humidity, speed, direction, absolute pressure and calculated dew point. The comparisons do not establish detector health or lightning protection.

## Recovery and NINA verification

The controlled restart began at 03:26:37.198 UTC. The original service exited cleanly and HTTP status succeeded by 03:26:38.364. Station version was initially absent. The first new receipt followed the final pre-restart receipt by 58.419 seconds. The next interval was 58.422 seconds. No reporting interval was missed. The service remained active with zero automatic restarts and boot enablement off. Both runs produced 19 journal lines with no flagged errors, warnings or sensitive request markers.

The operator confirmed NINA GUI discovery, connection and displayed weather measurements. The shared ObservingConditions connection reported false after restart, including at the first new observation. The verification client waited at least 75 seconds from its recovery probe startup before explicitly connecting. Later success cannot establish automatic NINA reconnection. Carry that test to 8A.7 with NINA as the only connecting client.
