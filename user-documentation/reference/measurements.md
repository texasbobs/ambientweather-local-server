---
layout: default
title: Weather measurements and units
parent: Reference
nav_order: 1
---

# Weather measurements and units

Local and cloud measurements stay independent. Core units are normalized; legacy names such as TempF describe transport properties and do not imply REST °F. Normalization uses °F→°C, mph×0.44704→m/s, inches×25.4→mm and inHg×33.86389→hPa. REST keeps normalized numerical precision without additional rounding. Integer counts/states remain integers. InfluxDB stores eligible fields as floating-point line-protocol values; strike timestamps use Unix milliseconds there and ISO UTC strings in REST.

Source observation time and receipt time are separate. Missing/invalid/duplicate/out-of-order reports do not fabricate fresh data. Local age defaults to 180 seconds, cloud to 3×poll seconds+60, with family overrides. Exact expiry is stale for consumers requiring usable current evidence. REST current retains latest available mixed-age values; InfluxDB writes eligible supplied changes only; Alpaca requires usable trusted timing. Prometheus retains compatibility transport gauges and does not have the same sparse normalized schema.

## Normalized catalog and output patterns

N expands only over the range in its row; examples are patterns, not literal field names. Entries identify supported catalog/report mappings, not a guarantee that any particular physical console emits them. Local/cloud-prefixed entries have different semantics. Unlisted InfluxDB fields are not exported. Lightning distance has source-specific field names in both outputs; hardware units remain unverified.

| Catalog key / pattern | REST measurement | Normalized unit | InfluxDB field | Channel range |
|---|---|---|---|---|
| WindDir | wind_direction_deg | degrees | wind_direction_deg | — |
| WindSpeedMph | wind_speed_m_s | m/s | wind_speed_m_s | — |
| LocalWindGustMph | wind_gust_reported_m_s | m/s | wind_gust_reported_m_s | — |
| CloudWindGustMph | wind_gust_10m_m_s | m/s | wind_gust_10m_m_s | — |
| WindGustDir | wind_gust_direction_deg | degrees | wind_gust_direction_deg | — |
| MaxDailyGust | wind_gust_daily_max_m_s | m/s | wind_gust_daily_max_m_s | — |
| WindSpdMph_Avg2m | wind_speed_avg_2m_m_s | m/s | wind_speed_avg_2m_m_s | — |
| WindDir_Avg2m | wind_direction_avg_2m_deg | degrees | wind_direction_avg_2m_deg | — |
| WindSpdMph_Avg10m | wind_speed_avg_10m_m_s | m/s | wind_speed_avg_10m_m_s | — |
| WindDir_Avg10m | wind_direction_avg_10m_deg | degrees | wind_direction_avg_10m_deg | — |
| WindGustMph_Interval | wind_gust_interval_raw | unresolved raw | — | — |
| Humidity | humidity_pct | % | humidity_pct | — |
| HumidityIn | indoor_humidity_pct | % | indoor_humidity_pct | — |
| HumidityN | humidity_N_pct | % | humidity_N_pct | 1–10 |
| TempF | outdoor_temperature_c | °C | outdoor_temperature_c | — |
| TempInF | indoor_temperature_c | °C | indoor_temperature_c | — |
| TempNF | temperature_N_c | °C | temperature_N_c | 1–10 |
| LocalHourlyRainIn | rain_hourly_reported_mm | mm | rain_hourly_reported_mm | — |
| CloudHourlyRainIn | rain_hourly_rate_mm_h | mm/h | rain_hourly_rate_mm_h | — |
| DailyRainIn | rain_daily_mm | mm | rain_daily_mm | — |
| TwentyFourHourRainIn | rain_24h_mm | mm | rain_24h_mm | — |
| WeeklyRainIn | rain_weekly_mm | mm | rain_weekly_mm | — |
| MonthlyRainIn | rain_monthly_mm | mm | rain_monthly_mm | — |
| YearlyRainIn | rain_yearly_mm | mm | rain_yearly_mm | — |
| EventRainIn | rain_event_mm | mm | rain_event_mm | — |
| TotalRain | rain_total_mm | mm | rain_total_mm | — |
| BaromRelIn | pressure_relative_hpa | hPa | pressure_relative_hpa | — |
| BaromAbsIn | pressure_absolute_hpa | hPa | pressure_absolute_hpa | — |
| UV | uv_index | index | uv_index | — |
| SolarRadiation | solar_radiation_w_m2 | W/m² | solar_radiation_w_m2 | — |
| CO2 | co2_ppm | ppm | co2_ppm | — |
| PM25 | pm2_5_ug_m3 | µg/m³ | pm2_5_ug_m3 | — |
| PM25_24h | pm2_5_24h_ug_m3 | µg/m³ | pm2_5_24h_ug_m3 | — |
| PM25_In | indoor_pm2_5_ug_m3 | µg/m³ | indoor_pm2_5_ug_m3 | — |
| PM25_In_24h | indoor_pm2_5_24h_ug_m3 | µg/m³ | indoor_pm2_5_24h_ug_m3 | — |
| LocalPM10_In | indoor_pm1_ug_m3 | µg/m³ | indoor_pm1_ug_m3 | — |
| CloudPM10_In | indoor_pm10_ug_m3 | µg/m³ | indoor_pm10_ug_m3 | — |
| LocalPM10_In_24h | indoor_pm1_24h_ug_m3 | µg/m³ | indoor_pm1_24h_ug_m3 | — |
| CloudPM10_In_24h | indoor_pm10_24h_ug_m3 | µg/m³ | indoor_pm10_24h_ug_m3 | — |
| CO2_In | indoor_co2_ppm | ppm | indoor_co2_ppm | — |
| CO2_In_24h | indoor_co2_24h_ppm | ppm | indoor_co2_24h_ppm | — |
| PM_In_Temp | indoor_pm_temperature_c | °C | indoor_pm_temperature_c | — |
| PM_In_Humidity | indoor_pm_humidity_pct | % | indoor_pm_humidity_pct | — |
| RelayN | relay_N_state | raw 0/1 | — | 1–10 |
| SoilTempN | soil_temperature_N_c | °C | soil_temperature_N_c | 1–10 |
| SoilHumN | soil_moisture_N_pct | % | soil_moisture_N_pct | 1–10 |
| LeakN | leak_N_state | state code | — | 1–4 |
| Lightning_Time | lightning_last_strike_utc | UTC | lightning_last_strike_unix_ms | — |
| Lightning_Day | lightning_daily_count | count | lightning_daily_count | — |
| Lightning_Distance | lightning_distance_reported_km (local), lightning_distance_reported_mi (cloud) | local km / cloud mi (unverified) | lightning_distance_reported_km (local), lightning_distance_reported_mi (cloud) | — |
| LowBattery | battery_low_raw | raw 0/1 | — | — |
| NormalBattery | battery_normal_raw | raw 0/1 | — | — |
| BattOut | battery_batt_out_raw | raw 0/1 | — | — |
| BattIn | battery_batt_in_raw | raw 0/1 | — | — |
| BattN | battery_batt_N_raw | raw 0/1 | — | 1–10 |
| BattRN | battery_batt_rN_raw | raw 0/1 | — | 1–10 |
| Batt_25 | battery_batt_25_raw | raw 0/1 | — | — |
| Batt_25In | battery_batt_25in_raw | raw 0/1 | — | — |
| BatLeakN | battery_bat_leak_N_raw | raw 0/1 | — | 1–4 |
| Batt_Lightning | lightning_battery_raw | raw 0/1 | lightning_battery_raw | — |
| BattSMN | battery_batt_smN_raw | raw 0/1 | — | 1–4 |
| BattRain | battery_batt_rain_raw | raw 0/1 | — | — |
| Batt_Co2 | battery_batt_co2_raw | raw 0/1 | — | — |
| DewPoint | dew_point_c | °C | dew_point_c | — |
| DewPointN | dew_point_N_c | °C | dew_point_N_c | 1–10 |
| DewPointIn | indoor_dew_point_c | °C | indoor_dew_point_c | — |
| FeelsLike | feels_like_c | °C | feels_like_c | — |
| FeelsLikeN | feels_like_N_c | °C | feels_like_N_c | 1–10 |
| FeelsLikeIn | indoor_feels_like_c | °C | indoor_feels_like_c | — |

The interval gust remains raw without invented units. Local HourlyRainIn is a reported amount with unverified window; cloud is a rate. Local PM10_In contract names correspond to documented PM1.0, while cloud maps PM10; these must not be combined. Raw battery channel names do not imply hardware association or a universal health polarity. Leak codes are 0 dry, 1 leak, 2 communication loss; diagnostic/current eligibility differs for communication loss.

A fresh lightning report can contain an old strike. Zero daily counts and repeated battery reports do not prove detector health. Never sum repeated daily reports as strikes or infer that a decrease confirms a daily reset. Distances are not converted for REST/InfluxDB and cannot establish a safety radius. No lightning protection is available.

## Prometheus compatibility mappings

Prefix every metric name below with ambientweather_api_. Numeric channel labels preserve their documented zero padding. These gauges use original transport units, not the normalized units above.

| Metric suffix | Transport/catalog fields | type labels and units |
|---|---|---|
| humidity_percent | Humidity, HumidityIn, HumidityN (1–10) | outdoor, indoor, hum01–hum10; percent |
| lowbattery_bool | BattIn, BattOut, Batt_Co2 | indoor, outdoor, co2; raw 0/1 |
| rain_in | EventRainIn, HourlyRainIn, DailyRainIn, WeeklyRainIn, MonthlyRainIn, YearlyRainIn | event, hourly, daily, weekly, monthly, yearly; inches (cloud hourly rate is inches/hour) |
| temperature_f | TempF, TempInF, PM_In_Temp, TempNF, SoilTempN (1–10) | outdoor, indoor, pmIndoor, temp1–temp10, soilTemp1–soilTemp10; °F |
| solarradiation_wm2 | SolarRadiation | solarradiation; W/m² |
| uv_index | UV | uv; index |
| winddirection_deg | WindDir, WindGustDir, WindDir_Avg2m, WindDir_Avg10m | wind, gust, 2mAvg, 10mAvg; degrees |
| windspeed_mph | WindSpeedMph, WindGustMph, WindSpdMph_Avg2m, WindSpdMph_Avg10m, MaxDailyGust | wind, gust, 2mAvg, 10mAvg, maxDailyGust; mph |
| feelslike_f | FeelsLike, FeelsLikeIn, FeelsLikeN (1–10) | outdoor, indoor, sensor_01–sensor_10; °F |
| dewpoint_f | DewPoint, DewPointIn, DewPointN (1–10) | outdoor, indoor, sensor_01–sensor_10; °F |
| baromrelin | BaromRelIn | baromrelin; inHg |
| baromabsin | BaromAbsIn | baromabsin; inHg |
| soilhum | SoilHumN (1–10) | soilhum1–soilhum10; percent |
| dateutc | Source observation timestamp | dateutc; UTC Unix milliseconds |

Prometheus does not currently export every catalog field, including the normalized lightning/archive fields and several particle/CO2 fields. Absence from this compatibility table is intentional. Documented cloud transport capabilities do not establish verified local optional-sensor support. Local query binding uses the implemented property names case-insensitively; firmware field spelling may differ. For soil-temperature channels 1–10, the implemented local query keys are soiltemp1 through soiltemp10 (case-insensitive), with Fahrenheit transport values; normalized REST/InfluxDB values are °C. The generic upstream soiltempNf spelling is not an implemented local alias. Catalog support is not physical verification of those optional console sensors. Verify actual received fields using health before relying on them.
