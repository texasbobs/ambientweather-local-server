using Common.Contracts;
using Common.Validation;

namespace Core.Weather;

public readonly record struct Celsius(double Value);
public readonly record struct Percent(double Value);
public readonly record struct Degrees(double Value);
public readonly record struct MetresPerSecond(double Value);
public readonly record struct Millimetres(double Value);
public readonly record struct MillimetresPerHour(double Value);
public readonly record struct Hectopascals(double Value);
public readonly record struct WattsPerSquareMetre(double Value);
public readonly record struct UvIndex(double Value);
public readonly record struct PartsPerMillion(double Value);
public readonly record struct MicrogramsPerCubicMetre(double Value);
public readonly record struct RawInterval(double Value);
public readonly record struct StrikeTime(DateTimeOffset Utc, TimestampState Quality);
public enum DistanceUnit { Kilometres, Miles }
public enum Evidence { Documented, Verified }
public readonly record struct StrikeDistance(decimal Raw, Source Source, DistanceUnit Unit, Evidence Evidence)
{
	public decimal? Kilometres => Evidence != Evidence.Verified ? null :
		Unit == DistanceUnit.Kilometres ? Raw :
		Raw <= decimal.MaxValue / 1.609344m ? Raw * 1.609344m : null;
}

public enum Family
{
	Temperature, DewPoint, FeelsLike, Humidity, WindSpeed, Direction, Rain, Pressure,
	Solar, UV, SoilTemperature, SoilMoisture, CarbonDioxide, Particles, Relay, Leak, Lightning, Battery
}

public enum Validity { Missing, Valid, Invalid, Conflict }
public enum Reason { None, Range, Overflow, UnresolvedUnit, InvalidTime, Conflict }
public enum TimeIssue { None, Missing, UnsupportedOrMalformed, ExcessiveFuture }

public sealed record PacketStamp(DateTimeOffset? ObservedUtc, TimestampState Quality, TimeIssue TimeIssue,
	DateTimeOffset ReceivedUtc, long ReceivedTicks, long ReceiptSequence);

public sealed record Attempt<T>(Validity State, Reason Reason, T? Value, PacketStamp Stamp) where T : struct;
