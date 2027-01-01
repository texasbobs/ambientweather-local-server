# InfluxDB v2 output

ALS can archive normalized measurements on an InfluxDB v2 server. The writer is disabled by default. It needs no cloud, REST, Alpaca or Prometheus service. For the tested build, replay and Flux query see the [Phase 8 report](PHASE8_COMPLETION.md).

## Configuration

Merge these sections into configuration.local.json for a single isolated, MAC-less local sender. **Inventory senders first.** Setting Weather.Stations changes core admission for every integration. Automatic station names are ineligible. For senders with addresses use LocalMac instead of SingleSenderLocal and configure CloudMac for cloud. Both bindings can share an Id. Choose a stable public alias without credentials or device identifiers. Use one writer per station and source.

~~~json
{
  "Weather": {
    "Stations": [{ "Id": "garden", "SingleSenderLocal": true }]
  },
  "Integrations": {
    "InfluxDB": {
      "Enabled": true,
      "Endpoint": "https://influx.example.invalid",
      "Org": "example-org",
      "Bucket": "example-bucket",
      "TokenFile": "/etc/als/secrets/influxdb-token",
      "AllowInsecureHttp": false
    }
  }
}
~~~

All six properties are under `Integrations:InfluxDB`. Command line wins over prefixed environment variables, then the file. Examples include `--Integrations:InfluxDB:Bucket=example-bucket` and `AmbientWeather_Integrations__InfluxDB__Org=example-org`. Restart after changing settings or rotating the file.

| Property | Default | Requirement |
|---|---|---|
| Enabled | false | Boolean. Off creates no writer and reads no credential. |
| Endpoint | unset | HTTPS origin including optional port. No user info, path prefix, query or fragment. Redirects, cookies and proxies disabled. |
| AllowInsecureHttp | false | Boolean. Setting true also permits HTTP. **HTTP exposes the token and data to network observers.** Prefer HTTPS with a trusted certificate. |
| Org | unset | Exact organization name, 1–256 characters. |
| Bucket | unset | Existing bucket name, 1–256 characters. ALS leaves retention and permissions unchanged. |
| TokenFile | unset | Absolute local file path outside the repository. Use a bucket-write-only token, visible ASCII without spaces, optional trailing newline, at most 4096 bytes including line endings. |

Provision a private directory (0700) and an owner-only file (0400 or 0600 on Unix). ALS checks Unix file permissions and rejects a symlink at the file itself. On Windows restrict the ACL to the service account and administrators. Windows ACLs and parent-directory ownership are operator checks. For containers mount a private read-only file accessible to the service identity. Protect configuration and startup arguments too, since they select the token destination. Never put token contents in settings, arguments, environment variables, URLs or diagnostics.

Unknown integration keys and malformed booleans remain startup errors. Missing bindings, unusable writer settings or a bad token file leave the writer inactive with a fixed warning. The background worker reads the file once at startup. There is no startup connection test. A revoked token or unreachable endpoint is discovered on delivery.

## Delivery and diagnostics

The writer offers no durable replay. It holds up to 256 pending commits and evicts the oldest pending commit on overflow. One worker flushes up to 32 points or 128 KiB after at most five seconds of batch collection. A five-second attempt deadline covers sending and response headers. HTTP 204 acknowledges a batch. Timeouts, transport errors, 408, 429 and 5xx receive up to two retries with identical bytes, jitter and Retry-After capped at 60 seconds. Exhaustion discards the batch and delays the next one by at least 30 seconds. Authentication, TLS, redirects and missing destinations incur a minute pause. Permanent rejections including possible partial writes (422) are discarded. Shutdown cancels pending work.

Look for fixed warnings on standard error and check optional [REST status](REST_API.md). Active reflects the last successful response and cannot rule out gaps. With Prometheus enabled, inspect:

- `als_influxdb_queue_depth` counts pending commits, excluding the active batch.
- `als_influxdb_last_success_seconds` gives Unix seconds of the last 204, initially zero.
- `als_influxdb_events_total{event="..."}` counts attempt, retry, accepted (batches), failed (failed attempts or worker faults), uncertain (possibly applied attempts), dropped (abandoned or evicted commits) and skipped (commits without an eligible point). Counts can overlap. A lost response can count as uncertain before a successful retry.

## Schema

One sparse `als_weather_v1` point per eligible commit. Tags are `station` (configured Id) and `source` (local or cloud). Time is observed UTC Unix milliseconds. Local seconds remain whole seconds. All fields are floats. Zero is retained. Only valid dated fields supplied in this commit qualify. The source and family age limit applies at receipt, with equality stale. No carry-forward, derived ALS values, clock skew, invalid, conflicting, duplicate, older or untimed updates, raw intervals or flags other than the reported lightning battery code are exported. Configured cloud polling remains independent.

Equal timestamps can add fields. A later conflict cannot retract a write. A restart clears in-memory deduplication and replay can overwrite matching fields. Query one source explicitly and show gaps. Historical rows must never determine safety or current sensor health.

### Reported lightning telemetry

Phase 8B adds five possible field names to the 104 existing mappings. Each observation can include up to four of them. The measurement, tags, point timestamp, float storage and configuration remain unchanged. A lightning-only observation can produce a point. No historical data is backfilled.

| Core key | InfluxDB field | Meaning |
|---|---|---|
| `Lightning_Day` | `lightning_daily_count` | Reported daily count, including zero and decreases. |
| `Lightning_Distance` (local) | `lightning_distance_reported_km` | Raw magnitude in documented local kilometres. |
| `Lightning_Distance` (cloud) | `lightning_distance_reported_mi` | Raw magnitude in documented cloud miles. |
| `Lightning_Time` | `lightning_last_strike_unix_ms` | Last reported strike instant, UTC Unix milliseconds. |
| `Batt_Lightning` | `lightning_battery_raw` | Reported 0 or 1 without a health interpretation. |

For a graph, select one station and source. Plot each report at its observation time. A console may repeat the same historical strike for hours. Repeated values at distinct eligible times are retained. Never count rows as strikes, sum repeated daily counts or assume a decrease proves a daily reset. A zero count can coexist with an old strike. Missing fields stay absent.

Local strike seconds and cloud milliseconds are decoded once. The archive preserves exact integer milliseconds. A zero strike timestamp has no established event meaning and is omitted for both sources, as are invalid and clock-skewed strike times. Zero distance remains valid. A distance without a simultaneous valid event time is an unassociated reading. ALS performs no distance conversion for archival. Source units are [documented](PHASE3_ARCHITECTURE.md) and still await physical qualification.

The age check applies to the report at receipt, independently for the lightning and battery families. An old strike can appear in a fresh observation. No detector health, battery health or safe interval can be inferred. Lightning protection remains unavailable pending Phase 7B.

### Existing weather fields

Suffixes are `_c` °C, `_pct` percent, `_deg` degrees, `_m_s` m/s, `_mm` mm, `_mm_h` mm/h, `_hpa` hPa, `_w_m2` W/m², `_index` UV index, `_ppm` ppm and `_ug_m3` µg/m³. A channel number precedes the unit. Local and Cloud prefixes on core keys indicate source-specific definitions. The local hourly amount and reported gust retain unverified windows. Local indoor PM1.0 and cloud indoor PM10 are distinct.

| Core field key | InfluxDB field |
|---|---|
| `WindDir` | `wind_direction_deg` |
| `WindSpeedMph` | `wind_speed_m_s` |
| `LocalWindGustMph` | `wind_gust_reported_m_s` |
| `CloudWindGustMph` | `wind_gust_10m_m_s` |
| `WindGustDir` | `wind_gust_direction_deg` |
| `MaxDailyGust` | `wind_gust_daily_max_m_s` |
| `WindSpdMph_Avg2m` | `wind_speed_avg_2m_m_s` |
| `WindDir_Avg2m` | `wind_direction_avg_2m_deg` |
| `WindSpdMph_Avg10m` | `wind_speed_avg_10m_m_s` |
| `WindDir_Avg10m` | `wind_direction_avg_10m_deg` |
| `Humidity` | `humidity_pct` |
| `HumidityIn` | `indoor_humidity_pct` |
| `Humidity1` | `humidity_1_pct` |
| `Humidity2` | `humidity_2_pct` |
| `Humidity3` | `humidity_3_pct` |
| `Humidity4` | `humidity_4_pct` |
| `Humidity5` | `humidity_5_pct` |
| `Humidity6` | `humidity_6_pct` |
| `Humidity7` | `humidity_7_pct` |
| `Humidity8` | `humidity_8_pct` |
| `Humidity9` | `humidity_9_pct` |
| `Humidity10` | `humidity_10_pct` |
| `TempF` | `outdoor_temperature_c` |
| `TempInF` | `indoor_temperature_c` |
| `Temp1F` | `temperature_1_c` |
| `Temp2F` | `temperature_2_c` |
| `Temp3F` | `temperature_3_c` |
| `Temp4F` | `temperature_4_c` |
| `Temp5F` | `temperature_5_c` |
| `Temp6F` | `temperature_6_c` |
| `Temp7F` | `temperature_7_c` |
| `Temp8F` | `temperature_8_c` |
| `Temp9F` | `temperature_9_c` |
| `Temp10F` | `temperature_10_c` |
| `LocalHourlyRainIn` | `rain_hourly_reported_mm` |
| `CloudHourlyRainIn` | `rain_hourly_rate_mm_h` |
| `DailyRainIn` | `rain_daily_mm` |
| `TwentyFourHourRainIn` | `rain_24h_mm` |
| `WeeklyRainIn` | `rain_weekly_mm` |
| `MonthlyRainIn` | `rain_monthly_mm` |
| `YearlyRainIn` | `rain_yearly_mm` |
| `EventRainIn` | `rain_event_mm` |
| `TotalRain` | `rain_total_mm` |
| `BaromRelIn` | `pressure_relative_hpa` |
| `BaromAbsIn` | `pressure_absolute_hpa` |
| `UV` | `uv_index` |
| `SolarRadiation` | `solar_radiation_w_m2` |
| `CO2` | `co2_ppm` |
| `PM25` | `pm2_5_ug_m3` |
| `PM25_24h` | `pm2_5_24h_ug_m3` |
| `PM25_In` | `indoor_pm2_5_ug_m3` |
| `PM25_In_24h` | `indoor_pm2_5_24h_ug_m3` |
| `LocalPM10_In` | `indoor_pm1_ug_m3` |
| `CloudPM10_In` | `indoor_pm10_ug_m3` |
| `LocalPM10_In_24h` | `indoor_pm1_24h_ug_m3` |
| `CloudPM10_In_24h` | `indoor_pm10_24h_ug_m3` |
| `CO2_In` | `indoor_co2_ppm` |
| `CO2_In_24h` | `indoor_co2_24h_ppm` |
| `PM_In_Temp` | `indoor_pm_temperature_c` |
| `PM_In_Humidity` | `indoor_pm_humidity_pct` |
| `SoilTemp1` | `soil_temperature_1_c` |
| `SoilTemp2` | `soil_temperature_2_c` |
| `SoilTemp3` | `soil_temperature_3_c` |
| `SoilTemp4` | `soil_temperature_4_c` |
| `SoilTemp5` | `soil_temperature_5_c` |
| `SoilTemp6` | `soil_temperature_6_c` |
| `SoilTemp7` | `soil_temperature_7_c` |
| `SoilTemp8` | `soil_temperature_8_c` |
| `SoilTemp9` | `soil_temperature_9_c` |
| `SoilTemp10` | `soil_temperature_10_c` |
| `SoilHum1` | `soil_moisture_1_pct` |
| `SoilHum2` | `soil_moisture_2_pct` |
| `SoilHum3` | `soil_moisture_3_pct` |
| `SoilHum4` | `soil_moisture_4_pct` |
| `SoilHum5` | `soil_moisture_5_pct` |
| `SoilHum6` | `soil_moisture_6_pct` |
| `SoilHum7` | `soil_moisture_7_pct` |
| `SoilHum8` | `soil_moisture_8_pct` |
| `SoilHum9` | `soil_moisture_9_pct` |
| `SoilHum10` | `soil_moisture_10_pct` |
| `DewPoint` | `dew_point_c` |
| `DewPoint1` | `dew_point_1_c` |
| `DewPoint2` | `dew_point_2_c` |
| `DewPoint3` | `dew_point_3_c` |
| `DewPoint4` | `dew_point_4_c` |
| `DewPoint5` | `dew_point_5_c` |
| `DewPoint6` | `dew_point_6_c` |
| `DewPoint7` | `dew_point_7_c` |
| `DewPoint8` | `dew_point_8_c` |
| `DewPoint9` | `dew_point_9_c` |
| `DewPoint10` | `dew_point_10_c` |
| `DewPointIn` | `indoor_dew_point_c` |
| `FeelsLike` | `feels_like_c` |
| `FeelsLike1` | `feels_like_1_c` |
| `FeelsLike2` | `feels_like_2_c` |
| `FeelsLike3` | `feels_like_3_c` |
| `FeelsLike4` | `feels_like_4_c` |
| `FeelsLike5` | `feels_like_5_c` |
| `FeelsLike6` | `feels_like_6_c` |
| `FeelsLike7` | `feels_like_7_c` |
| `FeelsLike8` | `feels_like_8_c` |
| `FeelsLike9` | `feels_like_9_c` |
| `FeelsLike10` | `feels_like_10_c` |
| `FeelsLikeIn` | `indoor_feels_like_c` |
