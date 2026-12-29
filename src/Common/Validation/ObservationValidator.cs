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
	StrikeCount
}

public readonly record struct MeasurementResult(MeasurementState State, double? Value);
public enum TimestampState { Missing, Valid, ClockSkew, Invalid }
public readonly record struct TimestampResult(TimestampState State, DateTimeOffset? Value);

/// <summary>Pure classification helpers. These are not wired into packet acceptance or metric updates.</summary>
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
