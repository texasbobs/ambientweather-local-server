using System.Globalization;

namespace Common.Validation;

public enum MeasurementState { Missing, Valid, Invalid }
public enum MeasurementKind
{
	UnboundedFinite,
	NonNegative,
	Positive,
	RelativeHumidityPercent,
	WindDirectionDegrees,
	SoilMoisturePercent,
	StrikeCount,
	BinaryIndicator
}

public readonly record struct MeasurementResult(MeasurementState State, double? Value);
public enum TimestampState { Missing, Valid, ClockSkew, Invalid }
public readonly record struct TimestampResult(TimestampState State, DateTimeOffset? Value);

/// <summary>Provides an observation timestamp parsed using its source's wire representation.</summary>
public interface IObservationTimestampSource
{
	TimestampResult ClassifyObservationTimestamp(DateTimeOffset receiptUtc);
}

/// <summary>Culture-independent measurement and source timestamp classification used by ingestion.</summary>
public static class ObservationValidator
{
	public static readonly TimeSpan FutureClockSkewTolerance = TimeSpan.FromMinutes(5);

	public static MeasurementResult Classify(string? raw, MeasurementKind kind)
	{
		if (raw is null || string.IsNullOrWhiteSpace(raw))
			return new(MeasurementState.Missing, null);
		if (!double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
			|| !double.IsFinite(value))
			return new(MeasurementState.Invalid, null);

		return Classify(value, kind);
	}

	public static MeasurementResult Classify(double? raw, MeasurementKind kind)
	{
		if (raw is null)
			return new(MeasurementState.Missing, null);
		var value = raw.Value;
		if (!double.IsFinite(value))
			return new(MeasurementState.Invalid, null);
		var valid = kind switch
		{
			MeasurementKind.UnboundedFinite => true,
			MeasurementKind.NonNegative => value >= 0,
			MeasurementKind.StrikeCount => value >= 0 && Math.Truncate(value) == value,
			MeasurementKind.BinaryIndicator => value is 0 or 1,
			MeasurementKind.Positive => value > 0,
			MeasurementKind.RelativeHumidityPercent or MeasurementKind.SoilMoisturePercent => value is >= 0 and <= 100,
			MeasurementKind.WindDirectionDegrees => value is >= 0 and <= 360,
			_ => false
		};
		return valid ? new(MeasurementState.Valid, value) : new(MeasurementState.Invalid, null);
	}

	public static TimestampResult ClassifyTimestamp(string? raw, DateTimeOffset receiptUtc)
	{
		if (string.IsNullOrWhiteSpace(raw))
			return new(TimestampState.Missing, null);
		if (!DateTimeOffset.TryParse(raw, CultureInfo.InvariantCulture,
			DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var value))
			return new(TimestampState.Invalid, null);

		var utc = value.ToUniversalTime();
		if (utc - receiptUtc.ToUniversalTime() > FutureClockSkewTolerance)
			return new(TimestampState.Invalid, null);
		if (utc > receiptUtc.ToUniversalTime())
			return new(TimestampState.ClockSkew, utc);
		return new(TimestampState.Valid, utc);
	}

	/// <summary>Classifies an MVC-bound local date value using the documented UTC source semantics.</summary>
	public static TimestampResult ClassifyLocalTimestamp(DateTime? rawUtc, DateTimeOffset receiptUtc)
	{
		if (rawUtc is null)
			return new(TimestampState.Missing, null);

		var value = rawUtc.Value.Kind switch
		{
			DateTimeKind.Utc => new DateTimeOffset(rawUtc.Value),
			DateTimeKind.Local => new DateTimeOffset(rawUtc.Value).ToUniversalTime(),
			_ => new DateTimeOffset(DateTime.SpecifyKind(rawUtc.Value, DateTimeKind.Utc))
		};
		return ClassifyTimestamp(value.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture), receiptUtc);
	}

	/// <summary>Parses the documented local custom-server dateutc wire format as UTC.</summary>
	public static TimestampResult ParseLocalCustomServerTimestamp(string? rawUtc, DateTimeOffset receiptUtc)
	{
		if (string.IsNullOrWhiteSpace(rawUtc))
			return new(TimestampState.Missing, null);
		if (!DateTimeOffset.TryParseExact(rawUtc, "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture,
			DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var value))
			return new(TimestampState.Invalid, null);
		return ClassifyTimestamp(value.ToString("O", CultureInfo.InvariantCulture), receiptUtc);
	}

	/// <summary>Classifies Ambient Weather cloud dateutc, documented as Unix milliseconds in UTC.</summary>
	public static TimestampResult ClassifyUnixMilliseconds(long? rawMilliseconds, DateTimeOffset receiptUtc)
	{
		if (rawMilliseconds is null)
			return new(TimestampState.Missing, null);
		try
		{
			var value = DateTimeOffset.FromUnixTimeMilliseconds(rawMilliseconds.Value);
			return ClassifyTimestamp(value.ToString("O", CultureInfo.InvariantCulture), receiptUtc);
		}
		catch (ArgumentOutOfRangeException)
		{
			return new(TimestampState.Invalid, null);
		}
	}

	public static TimestampResult ClassifyUnixMilliseconds(ulong? rawMilliseconds, DateTimeOffset receiptUtc)
	{
		if (rawMilliseconds is null)
			return new(TimestampState.Missing, null);
		if (rawMilliseconds.Value > long.MaxValue)
			return new(TimestampState.Invalid, null);
		return ClassifyUnixMilliseconds((long)rawMilliseconds.Value, receiptUtc);
	}

	/// <summary>Classifies the Ambient Weather cloud date field, documented as ISO 8601 UTC.</summary>
	public static TimestampResult ClassifyCloudIsoDate(string? raw, DateTimeOffset receiptUtc)
	{
		if (string.IsNullOrWhiteSpace(raw))
			return new(TimestampState.Missing, null);
		string[] formats =
		{
			"yyyy-MM-dd'T'HH:mm:ss'Z'", "yyyy-MM-dd'T'HH:mm:ss.FFFFFFF'Z'",
			"yyyy-MM-dd'T'HH:mm:sszzz", "yyyy-MM-dd'T'HH:mm:ss.FFFFFFFzzz",
			"yyyy-MM-dd'T'HH:mm:ss", "yyyy-MM-dd'T'HH:mm:ss.FFFFFFF"
		};
		if (!DateTimeOffset.TryParseExact(raw, formats, CultureInfo.InvariantCulture,
			DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var value))
			return new(TimestampState.Invalid, null);
		return ClassifyTimestamp(value.ToString("O", CultureInfo.InvariantCulture), receiptUtc);
	}

	/// <summary>Parses the cloud dateutc Unix-millisecond token without substituting a receipt timestamp.</summary>
	public static TimestampResult ParseCloudUnixMilliseconds(string? rawMilliseconds)
	{
		if (string.IsNullOrWhiteSpace(rawMilliseconds))
			return new(TimestampState.Missing, null);
		if (!long.TryParse(rawMilliseconds, NumberStyles.Integer, CultureInfo.InvariantCulture, out var milliseconds))
			return new(TimestampState.Invalid, null);
		try
		{
			return new(TimestampState.Valid, DateTimeOffset.FromUnixTimeMilliseconds(milliseconds));
		}
		catch (ArgumentOutOfRangeException)
		{
			return new(TimestampState.Invalid, null);
		}
	}

	public static TimestampResult ParseCloudUnixMilliseconds(ulong? rawMilliseconds)
	{
		if (rawMilliseconds is null)
			return new(TimestampState.Missing, null);
		if (rawMilliseconds.Value > long.MaxValue)
			return new(TimestampState.Invalid, null);
		try
		{
			return new(TimestampState.Valid, DateTimeOffset.FromUnixTimeMilliseconds((long)rawMilliseconds.Value));
		}
		catch (ArgumentOutOfRangeException)
		{
			return new(TimestampState.Invalid, null);
		}
	}

	public static TimestampResult ClassifyUnixSeconds(ulong? rawSeconds, DateTimeOffset receiptUtc)
	{
		if (rawSeconds is null)
			return new(TimestampState.Missing, null);
		try
		{
			var value = DateTimeOffset.FromUnixTimeSeconds(checked((long)rawSeconds.Value));
			return ClassifyTimestamp(value.ToString("O", CultureInfo.InvariantCulture), receiptUtc);
		}
		catch (ArgumentOutOfRangeException)
		{
			return new(TimestampState.Invalid, null);
		}
		catch (OverflowException)
		{
			return new(TimestampState.Invalid, null);
		}
	}
}
