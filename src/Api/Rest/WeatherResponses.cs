using Common.Contracts;
using Core.Weather;
using System.Text.Json;

namespace Api.Rest;

internal static class WeatherResponses
{
	internal static CurrentSnapshotDto Current(string id, Source source, StreamView stream)
	{
		var values = new Dictionary<string, object>(StringComparer.Ordinal);
		foreach (var key in Fields.For(source))
		{
			var value = SnapshotValue(stream, key, source);
			if (value is not null) values.Add(SnapshotName(key, source), value);
		}
		return new(id, Name(source), stream.LastObservation?.ObservedUtc?.UtcDateTime, values);
	}

	private static string SnapshotName(FieldKey key, Source source)
	{
		if (key == Fields.Lightning_Time) return "lightning_last_strike_utc";
		if (Api.Influx.LineProtocol.Names.TryGetValue(key, out var influxName)) return influxName;
		if (key == Fields.Lightning_Distance)
			return source == Source.Local ? "lightning_distance_reported_km" : "lightning_distance_reported_mi";
		return key.Name switch
		{
			"WindGustMph_Interval" => "wind_gust_interval_raw",
			"Relay1" => "relay_1_state", "Relay2" => "relay_2_state", "Relay3" => "relay_3_state",
			"Relay4" => "relay_4_state", "Relay5" => "relay_5_state", "Relay6" => "relay_6_state",
			"Relay7" => "relay_7_state", "Relay8" => "relay_8_state", "Relay9" => "relay_9_state", "Relay10" => "relay_10_state",
			"Leak1" => "leak_1_state", "Leak2" => "leak_2_state", "Leak3" => "leak_3_state", "Leak4" => "leak_4_state",
			"LowBattery" => "battery_low_raw", "NormalBattery" => "battery_normal_raw",
			"BattOut" => "battery_batt_out_raw", "BattIn" => "battery_batt_in_raw",
			"Batt1" => "battery_batt_1_raw", "Batt2" => "battery_batt_2_raw", "Batt3" => "battery_batt_3_raw", "Batt4" => "battery_batt_4_raw",
			"Batt5" => "battery_batt_5_raw", "Batt6" => "battery_batt_6_raw", "Batt7" => "battery_batt_7_raw", "Batt8" => "battery_batt_8_raw",
			"Batt9" => "battery_batt_9_raw", "Batt10" => "battery_batt_10_raw",
			"BattR1" => "battery_batt_r1_raw", "BattR2" => "battery_batt_r2_raw", "BattR3" => "battery_batt_r3_raw", "BattR4" => "battery_batt_r4_raw",
			"BattR5" => "battery_batt_r5_raw", "BattR6" => "battery_batt_r6_raw", "BattR7" => "battery_batt_r7_raw", "BattR8" => "battery_batt_r8_raw",
			"BattR9" => "battery_batt_r9_raw", "BattR10" => "battery_batt_r10_raw", "Batt_25" => "battery_batt_25_raw", "Batt_25In" => "battery_batt_25in_raw",
			"BatLeak1" => "battery_bat_leak_1_raw", "BatLeak2" => "battery_bat_leak_2_raw", "BatLeak3" => "battery_bat_leak_3_raw", "BatLeak4" => "battery_bat_leak_4_raw",
			"BattSM1" => "battery_batt_sm1_raw", "BattSM2" => "battery_batt_sm2_raw", "BattSM3" => "battery_batt_sm3_raw", "BattSM4" => "battery_batt_sm4_raw",
			"BattRain" => "battery_batt_rain_raw", "Batt_Co2" => "battery_batt_co2_raw",
			_ => throw new InvalidOperationException($"Missing REST snapshot name for {key.Name}.")
		};
	}

	private static T? Latest<T>(StreamView stream, FieldKey<T> key) where T : struct => stream.Get(key).LastValid?.Value;

	private static object? SnapshotValue(StreamView stream, FieldKey key, Source source) => key switch
	{
		FieldKey<Celsius> k => Latest(stream, k) is { } value ? value.Value : null,
		FieldKey<Percent> k => Latest(stream, k) is { } value ? value.Value : null,
		FieldKey<Degrees> k => Latest(stream, k) is { } value ? value.Value : null,
		FieldKey<MetresPerSecond> k => Latest(stream, k) is { } value ? value.Value : null,
		FieldKey<Millimetres> k => Latest(stream, k) is { } value ? value.Value : null,
		FieldKey<MillimetresPerHour> k => Latest(stream, k) is { } value ? value.Value : null,
		FieldKey<Hectopascals> k => Latest(stream, k) is { } value ? value.Value : null,
		FieldKey<WattsPerSquareMetre> k => Latest(stream, k) is { } value ? value.Value : null,
		FieldKey<UvIndex> k => Latest(stream, k) is { } value ? value.Value : null,
		FieldKey<PartsPerMillion> k => Latest(stream, k) is { } value ? value.Value : null,
		FieldKey<MicrogramsPerCubicMetre> k => Latest(stream, k) is { } value ? value.Value : null,
		FieldKey<RawInterval> k => Latest(stream, k) is { } raw ? raw.Value : null,
		FieldKey<BoolEnum> k => Latest(stream, k) is { } value ? (int)value : null,
		FieldKey<LeakSensorState> k => Latest(stream, k) is { } value ? (int)value : null,
		FieldKey<int> k => Latest(stream, k),
		FieldKey<StrikeTime> k => Latest(stream, k) is { } strike ? strike.Utc.UtcDateTime : null,
		FieldKey<StrikeDistance> k => Latest(stream, k) is { } distance ? distance.Raw : null,
		_ => throw new InvalidOperationException("Missing REST quantity mapping.")
	};
	internal static string Name<T>(T value) where T : struct, Enum =>
		JsonNamingPolicy.CamelCase.ConvertName(value.ToString());

	private static StampDto Stamp(PacketStamp stamp) => new(stamp.ObservedUtc?.UtcDateTime,
		stamp.ReceivedUtc.UtcDateTime, Name(stamp.Quality), Name(stamp.TimeIssue));

	private static StampDto? OptionalStamp(PacketStamp? stamp) => stamp == null ? null : Stamp(stamp);

	private static string DistanceUnitName(DistanceUnit unit) => unit switch
	{
		DistanceUnit.Kilometres => "km",
		DistanceUnit.Miles => "mi",
		_ => throw new InvalidOperationException()
	};

	private static DistanceDto Distance(StrikeDistance value) =>
		new(value.Raw, DistanceUnitName(value.Unit), Name(value.Evidence), value.Kilometres);

	private static LightningDto Lightning(StreamView stream)
	{
		var count = stream.Get(Fields.Lightning_Day);
		var battery = stream.Get(Fields.Batt_Lightning);
		var last = stream.LastStrike;
		var strike = last == null ? null : new StrikeDto(last.Time.Utc.UtcDateTime, Name(last.Time.Quality),
			Stamp(last.FirstReport), last.Distance is { } distance ? Distance(distance) : null,
			OptionalStamp(last.DistanceReport), last.DistanceConflict);
		return new(strike, count.Current, Sensor(count, stream.Presence.Contains(Fields.Lightning_Day)),
			Sensor(battery, stream.Presence.Contains(Fields.Batt_Lightning)),
			Name(stream.DetectorHealth), Name(stream.BatteryHealth));
	}

	private static SensorDto Sensor<T>(FieldView<T> field, bool present) where T : struct
	{
		var latest = field.Untimed ?? field.LatestDated;
		return new(Name(field.State), Name(latest?.Reason ?? Reason.None), Name(field.Freshness),
			field.Age?.TotalSeconds, Name(field.Availability), Name(field.Health), present,
			field.Current.HasValue, field.TrustedTiming, OptionalStamp(field.LastSupplied),
			OptionalStamp(field.LastValid?.Stamp), field.Untimed != null);
	}

	private static MeasurementDto Project<T>(StreamView stream, FieldKey<T> key, string unit,
		Func<T, object> scalar) where T : struct
	{
		var field = stream.Get(key);
		object? Value(T? value) => value.HasValue ? scalar(value.Value) : null;
		ReadingDto? Reading(Attempt<T>? attempt) => attempt == null ? null : new(
			Value(attempt.Value), Name(attempt.State), Name(attempt.Reason), Stamp(attempt.Stamp),
			attempt.Value is StrikeTime time ? Name(time.Quality) : null);
		var dated = Reading(field.LatestDated);
		return new(Name(key.Family), key.Scope, unit, Value(field.Current),
			Sensor(field, stream.Presence.Contains(key)), dated,
			ReferenceEquals(field.LastValid, field.LatestDated) ? dated : Reading(field.LastValid), Reading(field.Untimed));
	}

	// Match the catalog's quantity types. Never infer units from a transport property name.
	private static MeasurementDto Field(StreamView stream, FieldKey key, Source source) => key switch
	{
		FieldKey<Celsius> k => Project(stream, k, "degC", v => v.Value),
		FieldKey<Percent> k => Project(stream, k, "%", v => v.Value),
		FieldKey<Degrees> k => Project(stream, k, "deg", v => v.Value),
		FieldKey<MetresPerSecond> k => Project(stream, k, "m/s", v => v.Value),
		FieldKey<Millimetres> k => Project(stream, k, "mm", v => v.Value),
		FieldKey<MillimetresPerHour> k => Project(stream, k, "mm/h", v => v.Value),
		FieldKey<Hectopascals> k => Project(stream, k, "hPa", v => v.Value),
		FieldKey<WattsPerSquareMetre> k => Project(stream, k, "W/m²", v => v.Value),
		FieldKey<UvIndex> k => Project(stream, k, "index", v => v.Value),
		FieldKey<PartsPerMillion> k => Project(stream, k, "ppm", v => v.Value),
		FieldKey<MicrogramsPerCubicMetre> k => Project(stream, k, "µg/m³", v => v.Value),
		FieldKey<RawInterval> k => Project(stream, k, "unresolved", v => v.Value),
		FieldKey<BoolEnum> k => Project(stream, k, "binary", v => (int)v),
		FieldKey<LeakSensorState> k => Project(stream, k, "code", v => (int)v),
		FieldKey<int> k => Project(stream, k, "count", v => v),
		FieldKey<StrikeTime> k => Project(stream, k, "UTC", v => v.Utc.UtcDateTime),
		FieldKey<StrikeDistance> k => Project(stream, k, source == Source.Local ? "km" : "mi", v => Distance(v)),
		_ => throw new InvalidOperationException("Missing REST quantity mapping.")
	};

	internal static WeatherDto<T> Create<T>(string id, StationView view, Source source, StreamView stream,
		Func<MeasurementDto, T> select)
	{
		var fields = Fields.For(source).ToDictionary(key => key.Name,
			key => select(Field(stream, key, source)), StringComparer.Ordinal);
		return new(id, Name(view.Identity), view.Version, view.EvaluatedUtc.UtcDateTime, Name(source),
			new(Stamp(stream.Contact), stream.ContactAge?.TotalSeconds, OptionalStamp(stream.LastObservation)),
			Lightning(stream), fields, OutdoorDewPoint.Calculate(stream));
	}
}
