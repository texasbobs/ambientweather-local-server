# Checkpoint 8A.6 — Live InfluxDB and Grafana verification

**Live writes verified.** The maintainer confirmed all 21 expected fields, consistent observation timestamps, plausible values and legitimate zeros in independent readback. No exhaustive comparison of all 84 values was performed. Grafana verification remains pending. The maintainer accepted [8A.5 live ingestion](PHASE8A5_COMMISSIONING.md) and confirmed NINA GUI discovery, connection and weather display. Automatic NINA reconnection remains an 8A.7 test.

## Activation

Only Integrations:InfluxDB:Enabled changed, from false to true. The previous JSON was preserved privately on the VM. The service uses the approved HTTP endpoint, a deployment-specific organization and bucket and the existing protected token file. HTTP exposes credentials and data to network observers. The administrator accepted this risk for this deployment. File ownership and modes remained root:als 0640 for configuration, als:als 0700 for the secrets directory and als:als 0400 for the credential.

The last pre-restart live observation was at 03:38:03 UTC. ALS restarted at 03:38:44 after a graceful stop. It received the next observation at 03:39:02.637 UTC, about 58.4 seconds after the preceding receipt. No synthetic uploads or backfill. Cloud, SafetyMonitor and automatic startup stayed disabled.

## Delivery evidence

Public timestamps use an illustrative UTC date. Replace the example station, bucket and query range with values from a private test run. The relative timing and numerical measurements are preserved.

The [writer](https://github.com/philosowaffle/ambientweather-local-server/blob/main/src/Api/Influx/InfluxWriter.cs) uses token authentication, millisecond precision and increments accepted only for HTTP 204. The [encoder](https://github.com/philosowaffle/ambientweather-local-server/blob/main/src/Api/Influx/LineProtocol.cs) emits measurement **als_weather_v1**, tags **station=example-station** and **source=local**, and the observed UTC timestamp. The table pairs normalized LAN REST observations with the writer's last-success gauge. The gauge has whole-second precision. Its time is distinct from the point timestamp.

| Version | Observed UTC | Unix ms | HTTP 204 UTC | Outdoor °C | RH % | Wind m/s | Absolute hPa |
|---|---|---:|---|---:|---:|---:|---:|
| 1 | 03:39:02 | 946697942000 | 03:39:07 | 6.777778 | 48 | 0.000000 | 986.488997 |
| 2 | 03:40:00 | 946698000000 | 03:40:06 | 6.777778 | 48 | 0.000000 | 986.285796 |
| 3 | 03:40:59 | 946698059000 | 03:41:04 | 6.777778 | 48 | 0.500685 | 986.387397 |
| 4 | 03:41:57 | 946698117000 | 03:42:02 | 6.777778 | 48 | 0.000000 | 986.285796 |

Across 88 samples about two seconds apart, counters advanced from zero to four attempts and four accepted batches. Retry, failed, dropped, skipped and uncertain stayed zero. Maximum sampled pending depth was zero. The gauge excludes in-flight work. REST transitioned from registered to active.

## Independent comparison

Use an operator account with read access. Never paste the ALS credential into either UI. The expected values below come from the live source and verified [field mapping](INFLUXDB.md#schema). A 204 confirms batch acceptance. It does not independently verify stored fields or Grafana rendering.

1. In [InfluxDB Data Explorer](https://docs.influxdata.com/influxdb/v2/query-data/execute-queries/data-explorer/), select the appropriate organization, open Script Editor, submit this Flux query and inspect the table.
2. In Grafana Explore, select an existing [InfluxDB data source configured for Flux](https://grafana.com/docs/grafana/latest/datasources/influxdb/query-editor/) with read access to the configured organization and bucket. Use UTC, select the same absolute time window and run the query in table view. If the source uses another query language, confirm that configuration before adapting the query.
3. Expect four timestamps, each with 21 numeric measurement fields, or 84 field rows before pivoting. The stop bound is exclusive. Check exact timestamps, units, decimal precision and true zeros. Exclude the Phase 8 acceptance station. Allow dashboard display rounding only.
4. For ongoing plots, replace the range with range(start: v.timeRangeStart, stop: v.timeRangeStop), select a recent interval and filter one field per panel before pivoting. Omit group, pivot and sort for a single raw series. Set units explicitly and show gaps without interpolation. Compare against REST by observation time, allowing for the writer flush window. Verify bucket retention and backups independently with the database administrator.

~~~flux
from(bucket: "example-bucket")
  |> range(start: 2000-01-01T03:39:00Z, stop: 2000-01-01T03:42:30Z)
  |> filter(fn: (r) => r._measurement == "als_weather_v1" and
      r.station == "example-station" and r.source == "local")
  |> group()
  |> pivot(rowKey: ["_time"], columnKey: ["_field"], valueColumn: "_value")
  |> sort(columns: ["_time"])
~~~

### Expected unrounded values

Suffixes identify °C, percent, m/s, degrees, mm, hPa, UV index and W/m². No derived dew point, battery flags or lightning fields are expected.

| InfluxDB field | Version 1 | Version 2 | Version 3 | Version 4 |
|---|---:|---:|---:|---:|
| humidity_pct | 48 | 48 | 48 | 48 |
| indoor_humidity_pct | 27 | 27 | 27 | 27 |
| indoor_temperature_c | 25.222223069932728 | 25.222223069932728 | 25.222223069932728 | 25.222223069932728 |
| outdoor_temperature_c | 6.77777820163303 | 6.77777820163303 | 6.77777820163303 | 6.77777820163303 |
| pressure_absolute_hpa | 986.4889971585463 | 986.28579625 | 986.3873967042732 | 986.28579625 |
| pressure_relative_hpa | 1022.8926401543998 | 1022.6895038360976 | 1022.7910397001266 | 1022.6895038360976 |
| rain_daily_mm | 0 | 0 | 0 | 0 |
| rain_event_mm | 0 | 0 | 0 | 0 |
| rain_hourly_reported_mm | 0 | 0 | 0 | 0 |
| rain_monthly_mm | 17.39900006055832 | 17.39900006055832 | 17.39900006055832 | 17.39900006055832 |
| rain_weekly_mm | 0 | 0 | 0 | 0 |
| rain_yearly_mm | 54.0003981590271 | 54.0003981590271 | 54.0003981590271 | 54.0003981590271 |
| solar_radiation_w_m2 | 0 | 0 | 0 | 0 |
| temperature_2_c | 6.500000423855252 | 6.500000423855252 | 6.500000423855252 | 6.500000423855252 |
| uv_index | 0 | 0 | 0 | 0 |
| wind_direction_avg_10m_deg | 252 | 261 | 261 | 261 |
| wind_direction_deg | 273 | 301 | 254 | 283 |
| wind_gust_daily_max_m_s | 5.798108919372559 | 5.798108919372559 | 5.798108919372559 | 5.798108919372559 |
| wind_gust_reported_m_s | 1.0997184170532226 | 1.0013696042633056 | 0.7018528234481811 | 0.7018528234481811 |
| wind_speed_avg_10m_m_s | 0.5006848021316528 | 0.5006848021316528 | 0.5006848021316528 | 0.5006848021316528 |
| wind_speed_m_s | 0 | 0 | 0.5006848021316528 | 0 |
