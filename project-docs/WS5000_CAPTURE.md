# WS-5000 overnight capture and original ALS replay

**Hardware observations, rebased to synthetic dates.** The operator identified the console as a WS-5000. This is an analysis of accepted HTTP requests, not a wire trace or an authenticated device identity. The collector ran independently of ALS. Its HTTP acknowledgements must not be confused with the ALS replay results.

**Result:** Original ALS returned HTTP 400 on every one of the 1,160 sanitized queries. The station reported a historical lightning distance of 27 throughout the window. ALS treats that measurement as a two-value enum and rejects the entire packet. The leading ampersand was harmless in the replay controls.

Receipt, observation and strike timestamps share a fixed date shift. Durations and sensor values are unchanged. Keep original timestamps and capture hashes private.

## Fixed analysis window

The live file continued growing. Read the first **2,035,330 bytes** (about 1.94 MiB, ending on a newline) of `$HOME/als-capture/station/observations.jsonl`. Retain the SHA-256 of the exact prefix with private evidence. No full capture is included in this repository.

| Measure | Result |
|---|---|
| Complete JSON Lines records | 1,160, observation stream only, consecutive sequence numbers 1–1160 |
| First receipt | 2002-12-23 23:24:23.022416 UTC |
| Last receipt | 2002-12-24 18:13:11.786230 UTC |
| Elapsed receipt time | 18 h 48 min 48.763814 s |
| Station dateutc span | 2002-12-23 23:24:21 through 2002-12-24 18:13:11, interpreted as UTC |
| HTTP | 1,160 GETs to `/api/ambientweather/metrics`, empty bodies, headers Host, Connection (close), User-Agent |
| Record integrity | 0 unreadable lines, 0 missing sequence numbers, 0 duplicate field names, 0 duplicate sanitized queries, 0 duplicate or retrograde station times |
| Duplicate measurements | Only #81 and #82 had identical non-time fields. Distinct station times 00:42:15 and 00:43:13 UTC and receipts 58.413001 s apart indicate separate uploads |
| Malformation | 0 structurally malformed stored requests identified. All query pairs matched decoded parameters after the initial empty segment. Numeric measurements and dates parsed. The collector cannot establish counts of rejected, dropped or never-sent traffic |

### Timing

Intervals use 1,159 adjacent pairs without substituting zero for the first null interval. Receipt time is measured when the complete request enters the recorder. The console's dateutc carries whole seconds without a zone suffix. The comparison assumes UTC from the field name and near alignment to receipt. These offsets include relative clock error, quantization and transport time.

| Seconds | Minimum | Maximum | Median | Arithmetic mean |
|---|---:|---:|---:|---:|
| Adjacent receipt UTC | 56.419835 | 99.117347 | 58.397701 | 58.437242 |
| Recorder interval_seconds | 56.419835 | 99.117347 | 58.398943 | 58.474336 |
| Adjacent station dateutc | 57 | 100 | 58 | 58.438309 |
| Receipt minus station (1,160 samples) | -0.009239 | 3.210752 | 0.852842 | 0.862790 |

**Possible loss:** only #851 → #852 exceeded 90 seconds, a screening threshold of 1.5 times the proposed 60-second setting. Station time advanced from 13:11:57 to 13:13:37 UTC, 100 s. Both receiver clocks measured 99.117347 s. All other station gaps were 57–61 s. One missed or delayed upload is plausible. There is no station sequence counter or evidence distinguishing loss from scheduling. No exact missing-packet count is defensible. #853 was the only slightly negative receipt offset. #60 had the largest positive offset.

**Two clocks:** `tools/packet-capture/capture.py` uses time.monotonic() for intervals and datetime.now(timezone.utc) for UTC. Subtracting the monotonic interval from the wall-clock difference gave -3.494646 to +0.000050 s. All 19 discrepancies larger than 1 ms occurred at #2–20, ending 23:42:52 UTC. These averaged 58.374714 s by receipt, 58.421053 s by station and 60.637424 s by monotonic clock. They account for 42.991499 s of the 42.991505 s cumulative excess of monotonic time. All 1,140 subsequent pairs agreed within 52 microseconds.

This is consistent with early WSL clock adjustment or divergence. The available systemd time-sync journal in the window showed a restart and sync at 12:21:22–23 UTC on December 24, outside the discrepancy period. It does not prove the cause. The 99-second gap is independent of that early discrepancy. Preserve both clocks and avoid estimating packet loss from one timer alone.

## Field inventory

32 named parameters plus one empty segment in the full shape. The smaller shape has 25 named parameters plus the same segment. Types below describe observed strings. D1/D2/D3 indicate decimal digits retained after the decimal point. Missing means absent, never an inferred zero. No named parameter had a blank value.

The [Ambient Weather data dictionary](https://github.com/ambient-weather/api-docs/blob/master/docs/device-data.md) and [ALS field documentation](../user-documentation/integrations/metrics.md) provide unit conventions. Cloud definitions do not guarantee local firmware semantics. Values and precision are observed, while unit mappings and battery interpretations are documentation-based.

| Field | Representation | Range or value | Unit or interpretation | Absent |
|---|---|---|---|---:|
| empty name | empty string | empty | leading separator, not a sensor | 0 |
| PASSKEY | masked text | one alias | sensitive, replaced again for fixtures | 0 |
| stationtype | masked text | one alias | original model string unavailable | 0 |
| dateutc | YYYY-MM-DD HH:mm:ss | see window above | assumed UTC | 0 |
| tempf | D1 | 22.5–43.7 | °F outdoors | 0 |
| humidity | integer | 36–82 | % RH | 0 |
| windspeedmph | D2 | 0.00–15.21 | mph | 0 |
| windspdmph_avg10m | D2 | 0.00–9.39 | mph, 10 min | 0 |
| windgustmph | D2 | 0.00–18.12 | mph | 0 |
| maxdailygust | D2 | 5.59–34.67 | mph | 0 |
| winddir | integer | 0–359 | degrees | 0 |
| winddir_avg10m | integer | 0–359 | degrees, 10 min | 0 |
| uv | integer | 0–6 | index | 0 |
| solarradiation | D2 | 0.00–680.11 | W/m² | 0 |
| hourlyrainin | D3 | 0.000 | inches | 58 |
| eventrainin | D3 | 0.000 or 0.047 | inches | 58 |
| dailyrainin | D3 | 0.000 | inches | 58 |
| weeklyrainin | D3 | 0.047 | inches | 58 |
| monthlyrainin | D3 | 0.685 | inches | 58 |
| yearlyrainin | D3 | 2.126 | inches | 58 |
| battout | integer | 1 | outdoor battery flag | 0 |
| battrain | integer | 1 | rain battery flag, polarity unverified | 58 |
| tempinf | D1 | 68.5–79.0 | °F indoors | 0 |
| humidityin | integer | 25–29 | % RH | 0 |
| baromrelin | D3 | 30.059–30.398 | inHg relative | 0 |
| baromabsin | D3 | 28.987–29.300 | inHg absolute | 0 |
| battin | integer | 1 | indoor battery flag | 0 |
| temp2f | D1 | 27.0–48.7 | °F, channel 2 | 0 |
| batt2 | integer | 1 | channel 2 battery flag | 0 |
| lightning_day | integer | 0 | daily count | 0 |
| lightning_time | 10-digit integer | 1040615787 | apparent Unix seconds | 0 |
| lightning_distance | integer | 27 | numeric, cloud convention miles, local unit unconfirmed | 0 |
| batt_lightning | integer | 0 | lightning battery flag | 0 |

### Availability, midnight and lightning

- **Rain gap.** All fields were present in 1,102 packets. At #1031–1088 inclusive (16:07:39–17:03:04 UTC station time) all six rain amounts and battrain disappeared together. #1030 and #1089 bracket the gap, 57 min 22.129898 s apart by receipt. Other fields continued. The record cannot establish whether the cause was sensor communication, console behavior or another condition.
- **Rain counters.** eventrainin was 0.047 in #1–180 and first became 0.000 at #181 (02:19:36 UTC), with 922 zero readings overall. This was separate from either midnight. No nonzero hourly or daily rain or change to weekly, monthly or yearly totals was observed when present.
- **Day boundaries.** #37/38 bracket UTC midnight and #407/408 bracket midnight in a comparison clock six hours behind UTC. At 05:59:39 → 06:00:37 UTC maxdailygust dropped from 34.67 to 5.59 mph, consistent with local rollover. Daily rain and lightning_day stayed zero across both boundaries. A reset from zero to zero cannot establish either reset schedule or the console's configured time zone.
- **Historical strike.** Interpreted as seconds, 1040615787 gives 2002-12-23 03:56:27 UTC, already about 19 h 28 min old at capture start. The cloud dictionary describes milliseconds. Do not use a single time unit across both sources. No event transition, new strike, lightning_hour or distance change occurred. Neither a fresh packet nor a repeated strike timestamp proves detector health. Retain historical event time separately from observation, receipt and last sensor update.
- **Battery.** The documented convention for lightning is 0 OK, 1 low, reversed from the usual outdoor, indoor and channel flags. The readings are consistent with normal batteries under those conventions. No transitions or direct battery checks established local polarity. Do not infer detector liveness from a constant zero.
- **Leading separator.** Every stored query starts with an ampersand after the question mark. The collector splits on ampersands, so the first segment becomes an empty name and empty value. No actual empty-name assignment was on the wire in the recorded target. Console concatenation is a plausible cause. Keep the delimiter in regression targets and ignore the empty segment during interpretation.
- **stationtype.** The capture tool accepts only a narrow WS model pattern or numeric values in clear text. Other model or firmware descriptors can be unnecessarily masked. A single consistent alias proves redaction, not what the descriptor contained. The original is unrecoverable from this file. A later review should allow only verified model and firmware components while protecting embedded identifiers. Do not assume the literal value WS-5000.

## Replay of original ALS

Verified all 101 Linux source files against Git archive `49a4b48d7b3c8dd3ad03351ae761a6c1c5efc4a1`. Used its .NET 6 Debug Api.dll in a temporary Linux network namespace with only loopback, port 18899, isolated working directory, no credentials and Prometheus explicitly enabled for comparison. The production listener remained separate. Replayed all targets in order without original delays. Host and HTTP client headers were generated locally. Both sensitive query values were replaced with fixed non-secret placeholders, leaving measurement strings and separators intact.

| Probe | Observed response | Weather gauge evidence |
|---|---|---|
| All 1,160 sanitized original GET targets | 1,160 HTTP 400, each with Lightning_Distance error “The value '27' is invalid.” | Zero weather series initially, at all 16 selected checkpoints and at end |
| Diagnostic copies of #1000, 1030, 1031, 1088 and 1089 with only lightning_distance removed | Five HTTP 200, empty body | 24 weather series after #1000. At #1031 and #1088 other readings changed but previous six rain series remained visible |
| Same controls with initial ampersand also removed | Five HTTP 200 | Identical to corresponding control snapshots |
| Original #250 repeated after each successful control | Five HTTP 400 | Previously populated weather values remained unchanged, no partial update detected |
| Candidate native route GET /data/report/?tempf=66 | HTTP 404 | Not served by the original controller |

The full packet fails model binding before the handler. See `src/Common/Contracts/AmbientWeatherMetricsContracts.cs:105–107`, `IAmbientWeatherMetrics.cs` and the cloud `Device.cs` for the Boolean distance type. The local unsigned integer lightning timestamp and daily count bound in controls. No lightning series, battrain, batt2 or batt_lightning were exported. Date text bound correctly in the controls. #1000 emitted dateutc 1798126650000 ms. The handler copied battout and battin values of 1 directly into lowbattery_bool, potentially reversing the documented meaning. No dew point, feels-like, gust direction or explicit rain-rate input was observed. Missing rain data left a mixed-age scrape. That differs from the partial write on a synthetic soil error documented in the [runtime baseline](RUNTIME_BASELINE.md).

## Fixtures and planned compatibility

[16 hardware-derived JSONL records](fixtures/runtime/hardware/ws5000/observations.jsonl) preserve the recorded method, path and query, encoded spaces, spelling, ordering, precision, relative arrival time and original interval from the preceding capture packet. The intervals are not differences between selected rows. Header values identifying the host and client and both masked query aliases were replaced. Bodies are empty. The query names remain for binding tests. These records are distinct from [synthetic probes](fixtures/runtime/synthetic/requests-responses.json). No modified diagnostic controls are presented as hardware traffic.

| Sequences | Selection |
|---|---|
| 5 | Largest monotonic versus UTC discrepancy |
| 37, 38 | UTC midnight |
| 180, 181 | Event rain transition |
| 250, 1000 | Night and day with zero and 313.89 W/m² solar radiation |
| 407, 408 | Local midnight and daily gust change |
| 851, 852, 853 | Longest gap and small negative receipt offset |
| 1030, 1031, 1088, 1089 | Rain disappearance and recovery |

The [WS-5000 manual, Customized screens](https://ambientweather.com/mwdownloads/download/link/id/1081/#page=51) shows `/data/report/` for Same As AMBWeather. It is a candidate native path. The operator configured the legacy ALS route for this capture. Neither these packets nor a screenshot alone verifies the factory path and delimiter for this firmware. Verify them on a clean configuration before implementing a default. Retain the legacy endpoint and provide command-line, file and environment overrides. Keep existing configuration defaults, including Prometheus disabled. No application changes were made.
