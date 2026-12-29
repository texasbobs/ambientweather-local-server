namespace Core.Weather;

// Magnus over water, WMO No. 8, chapter 4. Never extend beyond the fit's domain.
public sealed record OutdoorDewPoint(double Celsius, DateTime ObservedUtc, double AgeSeconds)
{
	public string Method => "magnusWater";
	public string[] Inputs => ["TempF", "Humidity"];

	internal static OutdoorDewPoint? Calculate(StreamView stream)
	{
		var temperature = stream.Get(Fields.TempF);
		var humidity = stream.Get(Fields.Humidity);
		if (!temperature.TrustedTiming || !humidity.TrustedTiming ||
			temperature.LatestDated?.Stamp.ObservedUtc is not { } time ||
			time != humidity.LatestDated?.Stamp.ObservedUtc ||
			temperature.Current is not { Value: var t } || humidity.Current is not { Value: var rh } ||
			t is < -45 or > 60 || rh is <= 0 or > 100) return null;

		double g = Math.Log(rh / 100) + 17.62 * t / (243.12 + t);
		double dew = rh == 100 ? t : 243.12 * g / (17.62 - g);
		return double.IsFinite(dew) && dew >= -45 && dew <= t
			? new(dew, time.UtcDateTime, Math.Max(temperature.Age!.Value.TotalSeconds, humidity.Age!.Value.TotalSeconds))
			: null;
	}
}
