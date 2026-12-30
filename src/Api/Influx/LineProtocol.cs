using Common.Contracts;
using Common.Validation;
using Core.Weather;
using System.Globalization;
using System.Text;

namespace Api.Influx;

internal static class LineProtocol
{
	internal static string? Encode(CommittedChangeSet commit, WeatherPolicy policy)
	{
		var stamp = commit.Stamp;
		if (stamp.Quality != TimestampState.Valid || stamp.ObservedUtc is not { } time ||
			!policy.Reserved.Contains(commit.Station)) return null;

		var limits = commit.Source == Source.Local ? policy.Local : policy.Cloud;
		var fields = new StringBuilder();
		foreach (var change in commit.Changes)
		{
			if (stamp.ReceivedUtc - time >= limits[change.Key.Family]) continue;

			// Archive each report, independent of whether it advanced the merged last strike.
			if (change is FieldChange<StrikeDistance> distance && change.Key == Fields.Lightning_Distance)
			{
				if (Current(distance) is { } reported && DistanceName(commit.Source, reported) is { } key)
					Append(key, reported.Raw.ToString(CultureInfo.InvariantCulture));
				continue;
			}
			if (!Names.TryGetValue(change.Key, out var name)) continue;
			double? number = change switch
			{
				FieldChange<int> c when c.Key == Fields.Lightning_Day => Current(c),
				FieldChange<BoolEnum> c when c.Key == Fields.Batt_Lightning => (byte?)Current(c),
				// Neither source documents zero as a real strike. Never substitute the point time.
				FieldChange<StrikeTime> c when Current(c) is { Quality: TimestampState.Valid } strike &&
					strike.Utc > DateTimeOffset.UnixEpoch => strike.Utc.ToUnixTimeMilliseconds(),
				FieldChange<Celsius> c => Current(c)?.Value,
				FieldChange<Percent> c => Current(c)?.Value,
				FieldChange<Degrees> c => Current(c)?.Value,
				FieldChange<MetresPerSecond> c => Current(c)?.Value,
				FieldChange<Millimetres> c => Current(c)?.Value,
				FieldChange<MillimetresPerHour> c => Current(c)?.Value,
				FieldChange<Hectopascals> c => Current(c)?.Value,
				FieldChange<WattsPerSquareMetre> c => Current(c)?.Value,
				FieldChange<UvIndex> c => Current(c)?.Value,
				FieldChange<PartsPerMillion> c => Current(c)?.Value,
				FieldChange<MicrogramsPerCubicMetre> c => Current(c)?.Value,
				_ => null
			};
			if (number is not { } value || !double.IsFinite(value)) continue;
			Append(name, value.ToString("R", CultureInfo.InvariantCulture));
		}
		if (fields.Length == 0) return null;
		var station = commit.Station.Value.Replace("\\", "\\\\").Replace(" ", "\\ ").Replace(",", "\\,").Replace("=", "\\=");
		var source = commit.Source == Source.Local ? "local" : "cloud";
		return FormattableString.Invariant($"als_weather_v1,source={source},station={station} {fields} {time.ToUnixTimeMilliseconds()}");

		void Append(string key, string value)
		{
			if (fields.Length > 0) fields.Append(',');
			fields.Append(key).Append('=').Append(value);
		}

		T? Current<T>(FieldChange<T> field) where T : struct =>
			field.LatestDated is { State: Validity.Valid, Reason: Reason.None } latest &&
			latest.Stamp == stamp ? latest.Value : null;
	}

	internal static string? DistanceName(Source source, StrikeDistance distance)
	{
		if (distance.Source != source || distance.Raw < 0 ||
			distance.Evidence is not (Evidence.Documented or Evidence.Verified)) return null;
		return (source, distance.Unit) switch
		{
			(Source.Local, DistanceUnit.Kilometres) => "lightning_distance_reported_km",
			(Source.Cloud, DistanceUnit.Miles) => "lightning_distance_reported_mi",
			_ => null
		};
	}

	internal static readonly IReadOnlyDictionary<FieldKey, string> Names = new Dictionary<FieldKey, string>
	{
		[Fields.Lightning_Day] = "lightning_daily_count",
		[Fields.Lightning_Time] = "lightning_last_strike_unix_ms",
		[Fields.Batt_Lightning] = "lightning_battery_raw",
		[Fields.WindDir] = "wind_direction_deg",
		[Fields.WindSpeedMph] = "wind_speed_m_s",
		[Fields.LocalWindGustMph] = "wind_gust_reported_m_s",
		[Fields.CloudWindGustMph] = "wind_gust_10m_m_s",
		[Fields.WindGustDir] = "wind_gust_direction_deg",
		[Fields.MaxDailyGust] = "wind_gust_daily_max_m_s",
		[Fields.WindSpdMph_Avg2m] = "wind_speed_avg_2m_m_s",
		[Fields.WindDir_Avg2m] = "wind_direction_avg_2m_deg",
		[Fields.WindSpdMph_Avg10m] = "wind_speed_avg_10m_m_s",
		[Fields.WindDir_Avg10m] = "wind_direction_avg_10m_deg",
		[Fields.Humidity] = "humidity_pct",
		[Fields.HumidityIn] = "indoor_humidity_pct",
		[Fields.Humidity1] = "humidity_1_pct",
		[Fields.Humidity2] = "humidity_2_pct",
		[Fields.Humidity3] = "humidity_3_pct",
		[Fields.Humidity4] = "humidity_4_pct",
		[Fields.Humidity5] = "humidity_5_pct",
		[Fields.Humidity6] = "humidity_6_pct",
		[Fields.Humidity7] = "humidity_7_pct",
		[Fields.Humidity8] = "humidity_8_pct",
		[Fields.Humidity9] = "humidity_9_pct",
		[Fields.Humidity10] = "humidity_10_pct",
		[Fields.TempF] = "outdoor_temperature_c",
		[Fields.TempInF] = "indoor_temperature_c",
		[Fields.Temp1F] = "temperature_1_c",
		[Fields.Temp2F] = "temperature_2_c",
		[Fields.Temp3F] = "temperature_3_c",
		[Fields.Temp4F] = "temperature_4_c",
		[Fields.Temp5F] = "temperature_5_c",
		[Fields.Temp6F] = "temperature_6_c",
		[Fields.Temp7F] = "temperature_7_c",
		[Fields.Temp8F] = "temperature_8_c",
		[Fields.Temp9F] = "temperature_9_c",
		[Fields.Temp10F] = "temperature_10_c",
		[Fields.LocalHourlyRainIn] = "rain_hourly_reported_mm",
		[Fields.CloudHourlyRainIn] = "rain_hourly_rate_mm_h",
		[Fields.DailyRainIn] = "rain_daily_mm",
		[Fields.TwentyFourHourRainIn] = "rain_24h_mm",
		[Fields.WeeklyRainIn] = "rain_weekly_mm",
		[Fields.MonthlyRainIn] = "rain_monthly_mm",
		[Fields.YearlyRainIn] = "rain_yearly_mm",
		[Fields.EventRainIn] = "rain_event_mm",
		[Fields.TotalRain] = "rain_total_mm",
		[Fields.BaromRelIn] = "pressure_relative_hpa",
		[Fields.BaromAbsIn] = "pressure_absolute_hpa",
		[Fields.UV] = "uv_index",
		[Fields.SolarRadiation] = "solar_radiation_w_m2",
		[Fields.CO2] = "co2_ppm",
		[Fields.PM25] = "pm2_5_ug_m3",
		[Fields.PM25_24h] = "pm2_5_24h_ug_m3",
		[Fields.PM25_In] = "indoor_pm2_5_ug_m3",
		[Fields.PM25_In_24h] = "indoor_pm2_5_24h_ug_m3",
		[Fields.LocalPM10_In] = "indoor_pm1_ug_m3",
		[Fields.CloudPM10_In] = "indoor_pm10_ug_m3",
		[Fields.LocalPM10_In_24h] = "indoor_pm1_24h_ug_m3",
		[Fields.CloudPM10_In_24h] = "indoor_pm10_24h_ug_m3",
		[Fields.CO2_In] = "indoor_co2_ppm",
		[Fields.CO2_In_24h] = "indoor_co2_24h_ppm",
		[Fields.PM_In_Temp] = "indoor_pm_temperature_c",
		[Fields.PM_In_Humidity] = "indoor_pm_humidity_pct",
		[Fields.SoilTemp1] = "soil_temperature_1_c",
		[Fields.SoilTemp2] = "soil_temperature_2_c",
		[Fields.SoilTemp3] = "soil_temperature_3_c",
		[Fields.SoilTemp4] = "soil_temperature_4_c",
		[Fields.SoilTemp5] = "soil_temperature_5_c",
		[Fields.SoilTemp6] = "soil_temperature_6_c",
		[Fields.SoilTemp7] = "soil_temperature_7_c",
		[Fields.SoilTemp8] = "soil_temperature_8_c",
		[Fields.SoilTemp9] = "soil_temperature_9_c",
		[Fields.SoilTemp10] = "soil_temperature_10_c",
		[Fields.SoilHum1] = "soil_moisture_1_pct",
		[Fields.SoilHum2] = "soil_moisture_2_pct",
		[Fields.SoilHum3] = "soil_moisture_3_pct",
		[Fields.SoilHum4] = "soil_moisture_4_pct",
		[Fields.SoilHum5] = "soil_moisture_5_pct",
		[Fields.SoilHum6] = "soil_moisture_6_pct",
		[Fields.SoilHum7] = "soil_moisture_7_pct",
		[Fields.SoilHum8] = "soil_moisture_8_pct",
		[Fields.SoilHum9] = "soil_moisture_9_pct",
		[Fields.SoilHum10] = "soil_moisture_10_pct",
		[Fields.DewPoint] = "dew_point_c",
		[Fields.DewPoint1] = "dew_point_1_c",
		[Fields.DewPoint2] = "dew_point_2_c",
		[Fields.DewPoint3] = "dew_point_3_c",
		[Fields.DewPoint4] = "dew_point_4_c",
		[Fields.DewPoint5] = "dew_point_5_c",
		[Fields.DewPoint6] = "dew_point_6_c",
		[Fields.DewPoint7] = "dew_point_7_c",
		[Fields.DewPoint8] = "dew_point_8_c",
		[Fields.DewPoint9] = "dew_point_9_c",
		[Fields.DewPoint10] = "dew_point_10_c",
		[Fields.DewPointIn] = "indoor_dew_point_c",
		[Fields.FeelsLike] = "feels_like_c",
		[Fields.FeelsLike1] = "feels_like_1_c",
		[Fields.FeelsLike2] = "feels_like_2_c",
		[Fields.FeelsLike3] = "feels_like_3_c",
		[Fields.FeelsLike4] = "feels_like_4_c",
		[Fields.FeelsLike5] = "feels_like_5_c",
		[Fields.FeelsLike6] = "feels_like_6_c",
		[Fields.FeelsLike7] = "feels_like_7_c",
		[Fields.FeelsLike8] = "feels_like_8_c",
		[Fields.FeelsLike9] = "feels_like_9_c",
		[Fields.FeelsLike10] = "feels_like_10_c",
		[Fields.FeelsLikeIn] = "indoor_feels_like_c",
	};
}
