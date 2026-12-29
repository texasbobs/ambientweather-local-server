using Common.Contracts;
using Core.Weather;
using System.Text.Json;

namespace Api.Rest;

internal static class WeatherResponses
{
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
