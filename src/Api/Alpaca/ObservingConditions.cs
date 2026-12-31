using Common;
using Common.Contracts;
using Core.Weather;
using System.Globalization;

namespace Api.Alpaca;

internal sealed class ObservingConditions(DeviceBinding binding, IWeatherReader reader)
{
	private static readonly Reply Unsupported = new(null, 0x400, "Member is not implemented for this source.");
	private static readonly Reply Disconnected = new(null, 0x407, "Connect to the device first.");
	private static readonly Reply Unavailable = new(null, 0x500, "No usable current observation. Check reporting, validity and freshness.");
	// A shared logical connection to an in-process reader completes immediately.
	private readonly Lock _gate = new();
	private bool _connected;

	private readonly record struct Reading(double? Value, double? Age, DateTimeOffset? Observation);
	private sealed record Sensor(string Name, string Description, Func<StreamView, Reading> Read);

	// All conversion and validation happens in the authoritative weather catalog.
	private static Sensor Map<T>(string name, string description, FieldKey<T> key, Func<T, double> scalar) where T : struct =>
		new(name, description, stream =>
		{
			var field = stream.Get(key);
			return new(field.Current is T value && field.TrustedTiming ? scalar(value) : null, field.Age?.TotalSeconds, field.LatestDated?.Stamp.ObservedUtc);
		});

	private static Reading Direction(StreamView stream)
	{
		var direction = stream.Get(Fields.WindDir);
		var speed = stream.Get(Fields.WindSpeedMph);
		var coherent = direction.TrustedTiming && speed.TrustedTiming &&
			direction.LatestDated!.Stamp.ObservedUtc == speed.LatestDated!.Stamp.ObservedUtc;
		var degrees = speed.Current?.Value == 0 ? 0 : direction.Current?.Value % 360;
		return new(coherent ? degrees : null,
			direction.Age?.TotalSeconds, direction.LatestDated?.Stamp.ObservedUtc);
	}

	private static readonly Sensor[] Sensors =
	[
		Map("Temperature", "outdoor temperature", Fields.TempF, x => x.Value),
		new("DewPoint", "outdoor dew point (reported when available, otherwise calculated by Magnus from temperature and humidity)", stream =>
		{
			var reported = stream.Get(Fields.DewPoint);
			if (!reported.TrustedTiming && OutdoorDewPoint.Calculate(stream) is { } dew)
				return new(dew.Celsius, dew.AgeSeconds, dew.ObservedUtc);
			return new(reported.TrustedTiming ? reported.Current?.Value : null, reported.Age?.TotalSeconds,
				reported.LatestDated?.Stamp.ObservedUtc);
		}),
		Map("Humidity", "outdoor relative humidity", Fields.Humidity, x => x.Value),
		Map("Pressure", "absolute station pressure", Fields.BaromAbsIn, x => x.Value),
		Map("WindSpeed", "wind speed", Fields.WindSpeedMph, x => x.Value),
		new("WindDirection", "wind direction with matching speed", Direction),
		Map("RainRate", "cloud rain rate", Fields.CloudHourlyRainIn, x => x.Value)
	];

	internal Reply Invoke(string method, string member, Arguments args)
	{
		lock (_gate) return Dispatch(method, member, args);
	}

	private Reply Dispatch(string method, string member, Arguments args)
	{
		if (method == "PUT") return Write(member, args);
		if (method != "GET") throw new InvalidDataException();
		return member switch
		{
			"name" => new(binding.Registration.DeviceName),
			"description" => new("Ambient Weather Local Server observing conditions"),
			"driverinfo" => new($"ALS ObservingConditions {Constants.AppVersion}, authoritative weather store"),
			"driverversion" => new(Constants.AppVersion),
			"interfaceversion" => new(2),
			"supportedactions" => new(Array.Empty<string>()),
			"connected" => new(_connected),
			"connecting" => new(false),
			"averageperiod" => _connected ? new(0d) : Disconnected,
			"devicestate" => _connected ? State(reader.Read(binding.Station)) : Disconnected,
			"sensordescription" or "timesincelastupdate" => Measure(member, args.Required("SensorName")),
			_ => Measure(member, member)
		};
	}

	private Reply Write(string member, Arguments args)
	{
		switch (member)
		{
			case "connect":
			case "disconnect":
			case "connected":
				_connected = member == "connected" ? args.Boolean("Connected") : member == "connect";
				return new();
			case "action":
				args.Required("Action");
				args.Required("Parameters");
				return Unsupported;
			case "commandblind":
			case "commandbool":
			case "commandstring":
				args.Required("Command");
				args.Boolean("Raw");
				return Unsupported;
			case "refresh":
				return _connected ? Unsupported : Disconnected;
			case "averageperiod":
				if (!double.TryParse(args.Required("AveragePeriod"), NumberStyles.Float, CultureInfo.InvariantCulture, out var period)
					|| !double.IsFinite(period)) throw new InvalidDataException();
				if (!_connected) return Disconnected;
				return period == 0 ? new() : new(null, 0x401, "Only instantaneous observations (0 hours) are available.");
			default:
				throw new InvalidDataException();
		}
	}

	private StreamView? Select(StationView? view) => binding.Source == Source.Cloud ? view?.Cloud : view?.Local;
	private bool Supported(Sensor sensor) => sensor.Name != "RainRate" || binding.Source == Source.Cloud;

	private Reply Measure(string member, string name)
	{
		if (member == "timesincelastupdate" && name.Length == 0)
		{
			if (!_connected) return Disconnected;
			var source = Select(reader.Read(binding.Station));
			return new(source == null ? -1d : Sensors.Where(Supported).Min(s => s.Read(source).Age) ?? -1d);
		}

		var sensor = Array.Find(Sensors, s => s.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
		if (sensor == null)
		{
			if (name.ToLowerInvariant() is "cloudcover" or "skybrightness" or "skyquality" or "skytemperature" or "starfwhm" or "windgust")
				return Unsupported;
			if (member is "sensordescription" or "timesincelastupdate") return new(null, 0x401, "Unknown sensor name.");
			throw new InvalidDataException();
		}
		if (!Supported(sensor)) return Unsupported;
		if (member == "sensordescription")
		{
			if (sensor.Name == "DewPoint" && Select(reader.Read(binding.Station)) is { } current)
			{
				if (current.Get(Fields.DewPoint).TrustedTiming) return new($"Ambient Weather {binding.Source} reported outdoor dew point");
				if (OutdoorDewPoint.Calculate(current) != null)
					return new($"Ambient Weather {binding.Source} outdoor dew point calculated by Magnus from temperature and humidity");
			}
			return new($"Ambient Weather {binding.Source} {sensor.Description}");
		}
		if (!_connected) return Disconnected;
		var reading = Select(reader.Read(binding.Station)) is { } stream ? sensor.Read(stream) : default;
		if (member == "timesincelastupdate") return new(reading.Age ?? -1d);
		return reading.Value.HasValue ? new(reading.Value) : Unavailable;
	}

	internal sealed record StateValue(string Name, object Value);

	private Reply State(StationView? view)
	{
		var values = new List<StateValue>();
		if (Select(view) is not { } stream) return new(values);
		DateTimeOffset? commonTime = null;
		foreach (var sensor in Sensors)
		{
			if (!Supported(sensor)) continue;
			var reading = sensor.Read(stream);
			if (reading.Value is not double value) continue;
			// Sparse packets can leave fresh fields from different observation times.
			if (values.Count == 0) commonTime = reading.Observation;
			else if (commonTime != reading.Observation) commonTime = null;
			values.Add(new(sensor.Name, value));
		}
		if (commonTime.HasValue) values.Add(new("TimeStamp", commonTime.Value.UtcDateTime));
		return new(values);
	}
}
