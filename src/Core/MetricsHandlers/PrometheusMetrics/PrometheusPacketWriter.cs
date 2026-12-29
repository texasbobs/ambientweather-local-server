using Common.Contracts;
using Common.Validation;
using System.Globalization;
using System.Reflection;
using Serilog;

namespace Core.MetricsHandlers.PrometheusMetrics;

internal readonly record struct PreparedMetricWrite(Prometheus.Gauge Metric, string[] Labels, double Value);

/// <summary>Prepares complete packet write plans and serializes only their short gauge-apply phase.</summary>
internal static class PrometheusPacketWriter
{
	internal sealed record Field(Prometheus.Gauge Metric, string Label, MeasurementKind Kind);
	private static readonly object ApplyGate = new();
	private static readonly IReadOnlyDictionary<string, Field> Fields = CreateFields();

	internal static IReadOnlyList<PreparedMetricWrite> Prepare(
		IAmbientWeatherMetrics packet,
		DateTimeOffset receiptUtc,
		string? localDateUtcRaw = null,
		Func<PropertyInfo, object?>? readProperty = null,
		Action<int>? invalidMeasurements = null)
	{
		readProperty ??= property => property.GetValue(packet);
		var writes = new List<PreparedMetricWrite>(Fields.Count + 1);
		var invalidCount = 0;

		foreach (var entry in Fields)
		{
			var property = typeof(IAmbientWeatherMetrics).GetProperty(entry.Key)
				?? throw new InvalidOperationException("Metric field mapping is invalid.");
			var raw = readProperty(property);
			if (raw is null)
				continue;

			double numeric;
			try
			{
				numeric = raw.GetType().IsEnum
					? Convert.ToDouble(raw, CultureInfo.InvariantCulture)
					: Convert.ToDouble(raw, CultureInfo.InvariantCulture);
			}
			catch (Exception exception) when (exception is FormatException or InvalidCastException or OverflowException)
			{
				invalidCount++;
				continue;
			}

			var result = ObservationValidator.Classify(numeric, entry.Value.Kind);
			if (result.State == MeasurementState.Invalid)
			{
				invalidCount++;
				continue;
			}
			if (result.State == MeasurementState.Missing)
				continue;

			writes.Add(new(entry.Value.Metric, AmbientWeatherPrometheusMetrics.GetLabels(entry.Value.Label, packet), numeric));
		}

		var timestamp = packet is IObservationTimestampSource source
			? source.ClassifyObservationTimestamp(receiptUtc)
			: localDateUtcRaw is not null
				? ObservationValidator.ParseLocalCustomServerTimestamp(localDateUtcRaw, receiptUtc)
				: ObservationValidator.ClassifyLocalTimestamp(packet.DateUtc, receiptUtc);
		if (timestamp.State == TimestampState.Invalid)
			invalidCount++;
		if (timestamp.Value is { } observationUtc
			&& timestamp.State is TimestampState.Valid or TimestampState.ClockSkew)
		{
			writes.Add(new(
				AmbientWeatherPrometheusMetrics.DateUtc,
				AmbientWeatherPrometheusMetrics.GetLabels("dateutc", packet),
				observationUtc.ToUnixTimeMilliseconds()));
		}

		invalidMeasurements?.Invoke(invalidCount);
		return writes;
	}

	internal static void Apply(IReadOnlyList<PreparedMetricWrite> writes, Action<PreparedMetricWrite>? applyOverride = null)
	{
		lock (ApplyGate)
		{
			foreach (var write in writes)
			{
				if (applyOverride is not null)
					applyOverride(write);
				else
					write.Metric.WithLabels(write.Labels).Set(write.Value);
			}
		}
	}

	internal static IReadOnlyDictionary<string, Field> CreateFields()
	{
		var fields = new Dictionary<string, Field>(StringComparer.Ordinal);
		void Map(Prometheus.Gauge metric, MeasurementKind kind, params (string Property, string Label)[] entries)
		{
			foreach (var (property, label) in entries)
				fields.Add(property, new(metric, label, kind));
		}

		Map(AmbientWeatherPrometheusMetrics.Humidity, MeasurementKind.RelativeHumidityPercent,
			("Humidity", "outdoor"), ("HumidityIn", "indoor"),
			("Humidity1", "hum01"), ("Humidity2", "hum02"), ("Humidity3", "hum03"), ("Humidity4", "hum04"),
			("Humidity5", "hum05"), ("Humidity6", "hum06"), ("Humidity7", "hum07"), ("Humidity8", "hum08"),
			("Humidity9", "hum09"), ("Humidity10", "hum10"));
		Map(AmbientWeatherPrometheusMetrics.LowBattery, MeasurementKind.BinaryIndicator,
			("BattIn", "indoor"), ("BattOut", "outdoor"), ("Batt_Co2", "co2"));
		Map(AmbientWeatherPrometheusMetrics.Rain, MeasurementKind.NonNegative,
			("EventRainIn", "event"), ("HourlyRainIn", "hourly"), ("DailyRainIn", "daily"),
			("WeeklyRainIn", "weekly"), ("MonthlyRainIn", "monthly"), ("YearlyRainIn", "yearly"));
		Map(AmbientWeatherPrometheusMetrics.SolarRadiation, MeasurementKind.NonNegative, ("SolarRadiation", "solarradiation"));
		Map(AmbientWeatherPrometheusMetrics.Temperature, MeasurementKind.UnboundedFinite,
			("TempF", "outdoor"), ("TempInF", "indoor"), ("PM_In_Temp", "pmIndoor"));
		Map(AmbientWeatherPrometheusMetrics.UVIndex, MeasurementKind.NonNegative, ("UV", "uv"));
		Map(AmbientWeatherPrometheusMetrics.WindDirection, MeasurementKind.WindDirectionDegrees,
			("WindDir", "wind"), ("WindGustDir", "gust"), ("WindDir_Avg2m", "2mAvg"), ("WindDir_Avg10m", "10mAvg"));
		Map(AmbientWeatherPrometheusMetrics.WindSpeed, MeasurementKind.NonNegative,
			("WindSpeedMph", "wind"), ("WindGustMph", "gust"), ("WindSpdMph_Avg2m", "2mAvg"),
			("WindSpdMph_Avg10m", "10mAvg"), ("MaxDailyGust", "maxDailyGust"));
		Map(AmbientWeatherPrometheusMetrics.FeelsLike, MeasurementKind.UnboundedFinite,
			("FeelsLike", "outdoor"), ("FeelsLikeIn", "indoor"),
			("FeelsLike1", "sensor_01"), ("FeelsLike2", "sensor_02"), ("FeelsLike3", "sensor_03"),
			("FeelsLike4", "sensor_04"), ("FeelsLike5", "sensor_05"), ("FeelsLike6", "sensor_06"),
			("FeelsLike7", "sensor_07"), ("FeelsLike8", "sensor_08"), ("FeelsLike9", "sensor_09"), ("FeelsLike10", "sensor_10"));
		Map(AmbientWeatherPrometheusMetrics.DewPoint, MeasurementKind.UnboundedFinite,
			("DewPoint", "outdoor"), ("DewPointIn", "indoor"),
			("DewPoint1", "sensor_01"), ("DewPoint2", "sensor_02"), ("DewPoint3", "sensor_03"),
			("DewPoint4", "sensor_04"), ("DewPoint5", "sensor_05"), ("DewPoint6", "sensor_06"),
			("DewPoint7", "sensor_07"), ("DewPoint8", "sensor_08"), ("DewPoint9", "sensor_09"), ("DewPoint10", "sensor_10"));
		Map(AmbientWeatherPrometheusMetrics.BaromRelIn, MeasurementKind.Positive, ("BaromRelIn", "baromrelin"));
		Map(AmbientWeatherPrometheusMetrics.BaromAbsIn, MeasurementKind.Positive, ("BaromAbsIn", "baromabsin"));
		Map(AmbientWeatherPrometheusMetrics.SoilHum, MeasurementKind.SoilMoisturePercent,
			("SoilHum1", "soilhum1"), ("SoilHum2", "soilhum2"), ("SoilHum3", "soilhum3"),
			("SoilHum4", "soilhum4"), ("SoilHum5", "soilhum5"), ("SoilHum6", "soilhum6"),
			("SoilHum7", "soilhum7"), ("SoilHum8", "soilhum8"), ("SoilHum9", "soilhum9"), ("SoilHum10", "soilhum10"));

		for (var i = 1; i <= 10; i++)
		{
			var label = $"temp{i}";
			Map(AmbientWeatherPrometheusMetrics.Temperature, MeasurementKind.UnboundedFinite, ($"Temp{i}F", label));
			Map(AmbientWeatherPrometheusMetrics.Temperature, MeasurementKind.UnboundedFinite, ($"SoilTemp{i}", $"soilTemp{i}"));
		}
		return fields;
	}
}
