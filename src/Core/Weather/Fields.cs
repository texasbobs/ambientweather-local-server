using System.Collections.Immutable;
using Common.Contracts;
using Common.Validation;
using static Common.Validation.MeasurementKind;

namespace Core.Weather;

public abstract class FieldKey
{
	internal FieldKey(string name, Family family, MeasurementKind? rule, bool legacy, string scope)
		=> (Name, Family, Rule, Legacy, Scope) = (name, family, rule, legacy, scope);

	public string Name { get; }
	public Family Family { get; }
	public MeasurementKind? Rule { get; }
	public bool Legacy { get; }
	public string Scope { get; }
	internal abstract Report? Read(IAmbientWeatherMetrics dto, PacketStamp stamp);
}

public sealed class FieldKey<T> : FieldKey where T : struct
{
	private readonly Func<IAmbientWeatherMetrics, PacketStamp, Attempt<T>?> _read;

	internal FieldKey(string name, Family family, MeasurementKind? rule, bool legacy, string scope,
		Func<IAmbientWeatherMetrics, PacketStamp, Attempt<T>?> read) : base(name, family, rule, legacy, scope)
		=> _read = read;

	internal override Report? Read(IAmbientWeatherMetrics dto, PacketStamp stamp)
		=> _read(dto, stamp) is { } attempt ? new Report<T>(this, attempt) : null;
}

/// <summary>Fixed transport selectors. Scope includes the location, channel or reporting window.</summary>
public static class Fields
{
	private static readonly ImmutableArray<FieldKey>.Builder Local = ImmutableArray.CreateBuilder<FieldKey>();
	private static readonly ImmutableArray<FieldKey>.Builder Cloud = ImmutableArray.CreateBuilder<FieldKey>();

	private static FieldKey<T> Add<T>(FieldKey<T> key, Source? only = null) where T : struct
	{
		if (only != Source.Cloud) Local.Add(key);
		if (only != Source.Local) Cloud.Add(key);
		return key;
	}

	private static FieldKey<T> Number<T>(string name, Family family, string scope, bool legacy,
		Func<IAmbientWeatherMetrics, double?> select, MeasurementKind rule, Func<double, T> convert,
		double factor = 1, double offset = 0, Source? only = null) where T : struct
		=> Add(new FieldKey<T>(name, family, rule, legacy, scope, (dto, stamp) =>
			Normalize(select(dto), stamp, rule, convert, factor, offset)), only);

	internal static Attempt<T>? Normalize<T>(double? raw, PacketStamp stamp, MeasurementKind rule,
		Func<double, T> convert, double factor = 1, double offset = 0) where T : struct
	{
		if (raw is null) return null;
		if (ObservationValidator.Classify(raw, rule).State != MeasurementState.Valid)
			return new(Validity.Invalid, Reason.Range, null, stamp);
		var value = (raw.Value - offset) * factor;
		if (!double.IsFinite(value)) return new(Validity.Invalid, Reason.Overflow, null, stamp);
		return new(Validity.Valid, typeof(T) == typeof(RawInterval) ? Reason.UnresolvedUnit : Reason.None,
			convert(value), stamp);
	}

	private static Attempt<StrikeTime>? Event(IAmbientWeatherMetrics dto, PacketStamp stamp)
	{
		var time = dto.Source == Source.Local
			? ObservationValidator.ClassifyUnixSeconds(dto.Lightning_Time, stamp.ReceivedUtc)
			: ObservationValidator.ClassifyUnixMilliseconds(dto.Lightning_Time, stamp.ReceivedUtc);
		if (time.State == TimestampState.Missing) return null;
		return time.Value is { } utc
			? new(Validity.Valid, Reason.None, new(utc, time.State), stamp)
			: new(Validity.Invalid, Reason.InvalidTime, null, stamp);
	}

	private static Attempt<StrikeDistance>? Distance(IAmbientWeatherMetrics dto, PacketStamp stamp)
	{
		if (dto.Lightning_Distance is not { } value) return null;
		if (value < 0) return new(Validity.Invalid, Reason.Range, null, stamp);
		var unit = dto.Source == Source.Local ? DistanceUnit.Kilometres : DistanceUnit.Miles;
		return new(Validity.Valid, Reason.None, new(value, dto.Source, unit, Evidence.Documented), stamp);
	}

	private static FieldKey<LeakSensorState> Leak(string name, Func<IAmbientWeatherMetrics, LeakSensorState?> select)
		=> Add(new FieldKey<LeakSensorState>(name, Family.Leak, null, false, name, (dto, stamp) =>
		{
			if (select(dto) is not { } value) return null;
			return Enum.IsDefined(value) ? new(Validity.Valid, Reason.None, value, stamp)
				: new(Validity.Invalid, Reason.Range, null, stamp);
		}));

	public static readonly FieldKey<Degrees> WindDir = Number(nameof(IAmbientWeatherMetrics.WindDir),
		Family.Direction, "WindDir", true, p => p.WindDir, WindDirectionDegrees, v => new Degrees(v));
	public static readonly FieldKey<MetresPerSecond> WindSpeedMph = Number(nameof(IAmbientWeatherMetrics.WindSpeedMph),
		Family.WindSpeed, "WindSpeedMph", true, p => p.WindSpeedMph, NonNegative, v => new MetresPerSecond(v), 0.44704);
	public static readonly FieldKey<MetresPerSecond> LocalWindGustMph = Number(nameof(IAmbientWeatherMetrics.WindGustMph),
		Family.WindSpeed, "Reported gust", true, p => p.WindGustMph, NonNegative, v => new MetresPerSecond(v), 0.44704, only: Source.Local);
	public static readonly FieldKey<MetresPerSecond> CloudWindGustMph = Number(nameof(IAmbientWeatherMetrics.WindGustMph),
		Family.WindSpeed, "Ten minute gust", true, p => p.WindGustMph, NonNegative, v => new MetresPerSecond(v), 0.44704, only: Source.Cloud);
	public static readonly FieldKey<Degrees> WindGustDir = Number(nameof(IAmbientWeatherMetrics.WindGustDir),
		Family.Direction, "WindGustDir", true, p => p.WindGustDir, WindDirectionDegrees, v => new Degrees(v));
	public static readonly FieldKey<MetresPerSecond> MaxDailyGust = Number(nameof(IAmbientWeatherMetrics.MaxDailyGust),
		Family.WindSpeed, "MaxDailyGust", true, p => p.MaxDailyGust, NonNegative, v => new MetresPerSecond(v), 0.44704);
	public static readonly FieldKey<MetresPerSecond> WindSpdMph_Avg2m = Number(nameof(IAmbientWeatherMetrics.WindSpdMph_Avg2m),
		Family.WindSpeed, "WindSpdMph_Avg2m", true, p => p.WindSpdMph_Avg2m, NonNegative, v => new MetresPerSecond(v), 0.44704);
	public static readonly FieldKey<Degrees> WindDir_Avg2m = Number(nameof(IAmbientWeatherMetrics.WindDir_Avg2m),
		Family.Direction, "WindDir_Avg2m", true, p => p.WindDir_Avg2m, WindDirectionDegrees, v => new Degrees(v));
	public static readonly FieldKey<MetresPerSecond> WindSpdMph_Avg10m = Number(nameof(IAmbientWeatherMetrics.WindSpdMph_Avg10m),
		Family.WindSpeed, "WindSpdMph_Avg10m", true, p => p.WindSpdMph_Avg10m, NonNegative, v => new MetresPerSecond(v), 0.44704);
	public static readonly FieldKey<Degrees> WindDir_Avg10m = Number(nameof(IAmbientWeatherMetrics.WindDir_Avg10m),
		Family.Direction, "WindDir_Avg10m", true, p => p.WindDir_Avg10m, WindDirectionDegrees, v => new Degrees(v));
	public static readonly FieldKey<RawInterval> WindGustMph_Interval = Number(nameof(IAmbientWeatherMetrics.WindGustMph_Interval),
		Family.WindSpeed, "Interval maximum, unresolved", false, p => p.WindGustMph_Interval, NonNegative, v => new RawInterval(v));
	public static readonly FieldKey<Percent> Humidity = Number(nameof(IAmbientWeatherMetrics.Humidity),
		Family.Humidity, "Humidity", true, p => p.Humidity, RelativeHumidityPercent, v => new Percent(v));
	public static readonly FieldKey<Percent> HumidityIn = Number(nameof(IAmbientWeatherMetrics.HumidityIn),
		Family.Humidity, "HumidityIn", true, p => p.HumidityIn, RelativeHumidityPercent, v => new Percent(v));
	public static readonly FieldKey<Percent> Humidity1 = Number(nameof(IAmbientWeatherMetrics.Humidity1),
		Family.Humidity, "Humidity1", true, p => p.Humidity1, RelativeHumidityPercent, v => new Percent(v));
	public static readonly FieldKey<Percent> Humidity2 = Number(nameof(IAmbientWeatherMetrics.Humidity2),
		Family.Humidity, "Humidity2", true, p => p.Humidity2, RelativeHumidityPercent, v => new Percent(v));
	public static readonly FieldKey<Percent> Humidity3 = Number(nameof(IAmbientWeatherMetrics.Humidity3),
		Family.Humidity, "Humidity3", true, p => p.Humidity3, RelativeHumidityPercent, v => new Percent(v));
	public static readonly FieldKey<Percent> Humidity4 = Number(nameof(IAmbientWeatherMetrics.Humidity4),
		Family.Humidity, "Humidity4", true, p => p.Humidity4, RelativeHumidityPercent, v => new Percent(v));
	public static readonly FieldKey<Percent> Humidity5 = Number(nameof(IAmbientWeatherMetrics.Humidity5),
		Family.Humidity, "Humidity5", true, p => p.Humidity5, RelativeHumidityPercent, v => new Percent(v));
	public static readonly FieldKey<Percent> Humidity6 = Number(nameof(IAmbientWeatherMetrics.Humidity6),
		Family.Humidity, "Humidity6", true, p => p.Humidity6, RelativeHumidityPercent, v => new Percent(v));
	public static readonly FieldKey<Percent> Humidity7 = Number(nameof(IAmbientWeatherMetrics.Humidity7),
		Family.Humidity, "Humidity7", true, p => p.Humidity7, RelativeHumidityPercent, v => new Percent(v));
	public static readonly FieldKey<Percent> Humidity8 = Number(nameof(IAmbientWeatherMetrics.Humidity8),
		Family.Humidity, "Humidity8", true, p => p.Humidity8, RelativeHumidityPercent, v => new Percent(v));
	public static readonly FieldKey<Percent> Humidity9 = Number(nameof(IAmbientWeatherMetrics.Humidity9),
		Family.Humidity, "Humidity9", true, p => p.Humidity9, RelativeHumidityPercent, v => new Percent(v));
	public static readonly FieldKey<Percent> Humidity10 = Number(nameof(IAmbientWeatherMetrics.Humidity10),
		Family.Humidity, "Humidity10", true, p => p.Humidity10, RelativeHumidityPercent, v => new Percent(v));
	public static readonly FieldKey<Celsius> TempF = Number(nameof(IAmbientWeatherMetrics.TempF),
		Family.Temperature, "TempF", true, p => p.TempF, UnboundedFinite, v => new Celsius(v), 5d / 9, 32);
	public static readonly FieldKey<Celsius> TempInF = Number(nameof(IAmbientWeatherMetrics.TempInF),
		Family.Temperature, "TempInF", true, p => p.TempInF, UnboundedFinite, v => new Celsius(v), 5d / 9, 32);
	public static readonly FieldKey<Celsius> Temp1F = Number(nameof(IAmbientWeatherMetrics.Temp1F),
		Family.Temperature, "Temp1F", true, p => p.Temp1F, UnboundedFinite, v => new Celsius(v), 5d / 9, 32);
	public static readonly FieldKey<Celsius> Temp2F = Number(nameof(IAmbientWeatherMetrics.Temp2F),
		Family.Temperature, "Temp2F", true, p => p.Temp2F, UnboundedFinite, v => new Celsius(v), 5d / 9, 32);
	public static readonly FieldKey<Celsius> Temp3F = Number(nameof(IAmbientWeatherMetrics.Temp3F),
		Family.Temperature, "Temp3F", true, p => p.Temp3F, UnboundedFinite, v => new Celsius(v), 5d / 9, 32);
	public static readonly FieldKey<Celsius> Temp4F = Number(nameof(IAmbientWeatherMetrics.Temp4F),
		Family.Temperature, "Temp4F", true, p => p.Temp4F, UnboundedFinite, v => new Celsius(v), 5d / 9, 32);
	public static readonly FieldKey<Celsius> Temp5F = Number(nameof(IAmbientWeatherMetrics.Temp5F),
		Family.Temperature, "Temp5F", true, p => p.Temp5F, UnboundedFinite, v => new Celsius(v), 5d / 9, 32);
	public static readonly FieldKey<Celsius> Temp6F = Number(nameof(IAmbientWeatherMetrics.Temp6F),
		Family.Temperature, "Temp6F", true, p => p.Temp6F, UnboundedFinite, v => new Celsius(v), 5d / 9, 32);
	public static readonly FieldKey<Celsius> Temp7F = Number(nameof(IAmbientWeatherMetrics.Temp7F),
		Family.Temperature, "Temp7F", true, p => p.Temp7F, UnboundedFinite, v => new Celsius(v), 5d / 9, 32);
	public static readonly FieldKey<Celsius> Temp8F = Number(nameof(IAmbientWeatherMetrics.Temp8F),
		Family.Temperature, "Temp8F", true, p => p.Temp8F, UnboundedFinite, v => new Celsius(v), 5d / 9, 32);
	public static readonly FieldKey<Celsius> Temp9F = Number(nameof(IAmbientWeatherMetrics.Temp9F),
		Family.Temperature, "Temp9F", true, p => p.Temp9F, UnboundedFinite, v => new Celsius(v), 5d / 9, 32);
	public static readonly FieldKey<Celsius> Temp10F = Number(nameof(IAmbientWeatherMetrics.Temp10F),
		Family.Temperature, "Temp10F", true, p => p.Temp10F, UnboundedFinite, v => new Celsius(v), 5d / 9, 32);
	public static readonly FieldKey<Millimetres> LocalHourlyRainIn = Number(nameof(IAmbientWeatherMetrics.HourlyRainIn),
		Family.Rain, "Hourly amount, window unverified", true, p => p.HourlyRainIn, NonNegative, v => new Millimetres(v), 25.4, only: Source.Local);
	public static readonly FieldKey<MillimetresPerHour> CloudHourlyRainIn = Number(nameof(IAmbientWeatherMetrics.HourlyRainIn),
		Family.Rain, "Hourly rate", true, p => p.HourlyRainIn, NonNegative, v => new MillimetresPerHour(v), 25.4, only: Source.Cloud);
	public static readonly FieldKey<Millimetres> DailyRainIn = Number(nameof(IAmbientWeatherMetrics.DailyRainIn),
		Family.Rain, "DailyRainIn", true, p => p.DailyRainIn, NonNegative, v => new Millimetres(v), 25.4);
	public static readonly FieldKey<Millimetres> TwentyFourHourRainIn = Number(nameof(IAmbientWeatherMetrics.TwentyFourHourRainIn),
		Family.Rain, "TwentyFourHourRainIn", false, p => p.TwentyFourHourRainIn, NonNegative, v => new Millimetres(v), 25.4);
	public static readonly FieldKey<Millimetres> WeeklyRainIn = Number(nameof(IAmbientWeatherMetrics.WeeklyRainIn),
		Family.Rain, "WeeklyRainIn", true, p => p.WeeklyRainIn, NonNegative, v => new Millimetres(v), 25.4);
	public static readonly FieldKey<Millimetres> MonthlyRainIn = Number(nameof(IAmbientWeatherMetrics.MonthlyRainIn),
		Family.Rain, "MonthlyRainIn", true, p => p.MonthlyRainIn, NonNegative, v => new Millimetres(v), 25.4);
	public static readonly FieldKey<Millimetres> YearlyRainIn = Number(nameof(IAmbientWeatherMetrics.YearlyRainIn),
		Family.Rain, "YearlyRainIn", true, p => p.YearlyRainIn, NonNegative, v => new Millimetres(v), 25.4);
	public static readonly FieldKey<Millimetres> EventRainIn = Number(nameof(IAmbientWeatherMetrics.EventRainIn),
		Family.Rain, "EventRainIn", true, p => p.EventRainIn, NonNegative, v => new Millimetres(v), 25.4);
	public static readonly FieldKey<Millimetres> TotalRain = Number(nameof(IAmbientWeatherMetrics.TotalRain),
		Family.Rain, "TotalRain", false, p => p.TotalRain, NonNegative, v => new Millimetres(v), 25.4);
	public static readonly FieldKey<Hectopascals> BaromRelIn = Number(nameof(IAmbientWeatherMetrics.BaromRelIn),
		Family.Pressure, "BaromRelIn", true, p => p.BaromRelIn, Positive, v => new Hectopascals(v), 33.86389);
	public static readonly FieldKey<Hectopascals> BaromAbsIn = Number(nameof(IAmbientWeatherMetrics.BaromAbsIn),
		Family.Pressure, "BaromAbsIn", true, p => p.BaromAbsIn, Positive, v => new Hectopascals(v), 33.86389);
	public static readonly FieldKey<UvIndex> UV = Number(nameof(IAmbientWeatherMetrics.UV),
		Family.UV, "UV", true, p => p.UV, NonNegative, v => new UvIndex(v));
	public static readonly FieldKey<WattsPerSquareMetre> SolarRadiation = Number(nameof(IAmbientWeatherMetrics.SolarRadiation),
		Family.Solar, "SolarRadiation", true, p => p.SolarRadiation, NonNegative, v => new WattsPerSquareMetre(v));
	public static readonly FieldKey<PartsPerMillion> CO2 = Number(nameof(IAmbientWeatherMetrics.CO2),
		Family.CarbonDioxide, "CO2", false, p => p.CO2, NonNegative, v => new PartsPerMillion(v));
	public static readonly FieldKey<MicrogramsPerCubicMetre> PM25 = Number(nameof(IAmbientWeatherMetrics.PM25),
		Family.Particles, "PM25", false, p => p.PM25, NonNegative, v => new MicrogramsPerCubicMetre(v));
	public static readonly FieldKey<MicrogramsPerCubicMetre> PM25_24h = Number(nameof(IAmbientWeatherMetrics.PM25_24h),
		Family.Particles, "PM25_24h", false, p => p.PM25_24h, NonNegative, v => new MicrogramsPerCubicMetre(v));
	public static readonly FieldKey<MicrogramsPerCubicMetre> PM25_In = Number(nameof(IAmbientWeatherMetrics.PM25_In),
		Family.Particles, "PM25_In", false, p => p.PM25_In, NonNegative, v => new MicrogramsPerCubicMetre(v));
	public static readonly FieldKey<MicrogramsPerCubicMetre> PM25_In_24h = Number(nameof(IAmbientWeatherMetrics.PM25_In_24h),
		Family.Particles, "PM25_In_24h", false, p => p.PM25_In_24h, NonNegative, v => new MicrogramsPerCubicMetre(v));
	public static readonly FieldKey<MicrogramsPerCubicMetre> LocalPM10_In = Number(nameof(IAmbientWeatherMetrics.PM10_In),
		Family.Particles, "PM1.0 indoor", false, p => p.PM10_In, NonNegative, v => new MicrogramsPerCubicMetre(v), only: Source.Local);
	public static readonly FieldKey<MicrogramsPerCubicMetre> CloudPM10_In = Number(nameof(IAmbientWeatherMetrics.PM10_In),
		Family.Particles, "PM10 indoor", false, p => p.PM10_In, NonNegative, v => new MicrogramsPerCubicMetre(v), only: Source.Cloud);
	public static readonly FieldKey<MicrogramsPerCubicMetre> LocalPM10_In_24h = Number(nameof(IAmbientWeatherMetrics.PM10_In_24h),
		Family.Particles, "PM1.0 indoor 24h", false, p => p.PM10_In_24h, NonNegative, v => new MicrogramsPerCubicMetre(v), only: Source.Local);
	public static readonly FieldKey<MicrogramsPerCubicMetre> CloudPM10_In_24h = Number(nameof(IAmbientWeatherMetrics.PM10_In_24h),
		Family.Particles, "PM10 indoor 24h", false, p => p.PM10_In_24h, NonNegative, v => new MicrogramsPerCubicMetre(v), only: Source.Cloud);
	public static readonly FieldKey<PartsPerMillion> CO2_In = Number(nameof(IAmbientWeatherMetrics.CO2_In),
		Family.CarbonDioxide, "CO2_In", false, p => p.CO2_In, NonNegative, v => new PartsPerMillion(v));
	public static readonly FieldKey<PartsPerMillion> CO2_In_24h = Number(nameof(IAmbientWeatherMetrics.CO2_In_24h),
		Family.CarbonDioxide, "CO2_In_24h", false, p => p.CO2_In_24h, NonNegative, v => new PartsPerMillion(v));
	public static readonly FieldKey<Celsius> PM_In_Temp = Number(nameof(IAmbientWeatherMetrics.PM_In_Temp),
		Family.Temperature, "PM_In_Temp", true, p => p.PM_In_Temp, UnboundedFinite, v => new Celsius(v), 5d / 9, 32);
	public static readonly FieldKey<Percent> PM_In_Humidity = Number(nameof(IAmbientWeatherMetrics.PM_In_Humidity),
		Family.Humidity, "PM_In_Humidity", false, p => p.PM_In_Humidity, RelativeHumidityPercent, v => new Percent(v));
	public static readonly FieldKey<BoolEnum> Relay1 = Number(nameof(IAmbientWeatherMetrics.Relay1),
		Family.Relay, "Relay1", false, p => (byte?)p.Relay1, BinaryIndicator, v => (BoolEnum)v);
	public static readonly FieldKey<BoolEnum> Relay2 = Number(nameof(IAmbientWeatherMetrics.Relay2),
		Family.Relay, "Relay2", false, p => (byte?)p.Relay2, BinaryIndicator, v => (BoolEnum)v);
	public static readonly FieldKey<BoolEnum> Relay3 = Number(nameof(IAmbientWeatherMetrics.Relay3),
		Family.Relay, "Relay3", false, p => (byte?)p.Relay3, BinaryIndicator, v => (BoolEnum)v);
	public static readonly FieldKey<BoolEnum> Relay4 = Number(nameof(IAmbientWeatherMetrics.Relay4),
		Family.Relay, "Relay4", false, p => (byte?)p.Relay4, BinaryIndicator, v => (BoolEnum)v);
	public static readonly FieldKey<BoolEnum> Relay5 = Number(nameof(IAmbientWeatherMetrics.Relay5),
		Family.Relay, "Relay5", false, p => (byte?)p.Relay5, BinaryIndicator, v => (BoolEnum)v);
	public static readonly FieldKey<BoolEnum> Relay6 = Number(nameof(IAmbientWeatherMetrics.Relay6),
		Family.Relay, "Relay6", false, p => (byte?)p.Relay6, BinaryIndicator, v => (BoolEnum)v);
	public static readonly FieldKey<BoolEnum> Relay7 = Number(nameof(IAmbientWeatherMetrics.Relay7),
		Family.Relay, "Relay7", false, p => (byte?)p.Relay7, BinaryIndicator, v => (BoolEnum)v);
	public static readonly FieldKey<BoolEnum> Relay8 = Number(nameof(IAmbientWeatherMetrics.Relay8),
		Family.Relay, "Relay8", false, p => (byte?)p.Relay8, BinaryIndicator, v => (BoolEnum)v);
	public static readonly FieldKey<BoolEnum> Relay9 = Number(nameof(IAmbientWeatherMetrics.Relay9),
		Family.Relay, "Relay9", false, p => (byte?)p.Relay9, BinaryIndicator, v => (BoolEnum)v);
	public static readonly FieldKey<BoolEnum> Relay10 = Number(nameof(IAmbientWeatherMetrics.Relay10),
		Family.Relay, "Relay10", false, p => (byte?)p.Relay10, BinaryIndicator, v => (BoolEnum)v);
	public static readonly FieldKey<Celsius> SoilTemp1 = Number(nameof(IAmbientWeatherMetrics.SoilTemp1),
		Family.SoilTemperature, "SoilTemp1", true, p => p.SoilTemp1, UnboundedFinite, v => new Celsius(v), 5d / 9, 32);
	public static readonly FieldKey<Celsius> SoilTemp2 = Number(nameof(IAmbientWeatherMetrics.SoilTemp2),
		Family.SoilTemperature, "SoilTemp2", true, p => p.SoilTemp2, UnboundedFinite, v => new Celsius(v), 5d / 9, 32);
	public static readonly FieldKey<Celsius> SoilTemp3 = Number(nameof(IAmbientWeatherMetrics.SoilTemp3),
		Family.SoilTemperature, "SoilTemp3", true, p => p.SoilTemp3, UnboundedFinite, v => new Celsius(v), 5d / 9, 32);
	public static readonly FieldKey<Celsius> SoilTemp4 = Number(nameof(IAmbientWeatherMetrics.SoilTemp4),
		Family.SoilTemperature, "SoilTemp4", true, p => p.SoilTemp4, UnboundedFinite, v => new Celsius(v), 5d / 9, 32);
	public static readonly FieldKey<Celsius> SoilTemp5 = Number(nameof(IAmbientWeatherMetrics.SoilTemp5),
		Family.SoilTemperature, "SoilTemp5", true, p => p.SoilTemp5, UnboundedFinite, v => new Celsius(v), 5d / 9, 32);
	public static readonly FieldKey<Celsius> SoilTemp6 = Number(nameof(IAmbientWeatherMetrics.SoilTemp6),
		Family.SoilTemperature, "SoilTemp6", true, p => p.SoilTemp6, UnboundedFinite, v => new Celsius(v), 5d / 9, 32);
	public static readonly FieldKey<Celsius> SoilTemp7 = Number(nameof(IAmbientWeatherMetrics.SoilTemp7),
		Family.SoilTemperature, "SoilTemp7", true, p => p.SoilTemp7, UnboundedFinite, v => new Celsius(v), 5d / 9, 32);
	public static readonly FieldKey<Celsius> SoilTemp8 = Number(nameof(IAmbientWeatherMetrics.SoilTemp8),
		Family.SoilTemperature, "SoilTemp8", true, p => p.SoilTemp8, UnboundedFinite, v => new Celsius(v), 5d / 9, 32);
	public static readonly FieldKey<Celsius> SoilTemp9 = Number(nameof(IAmbientWeatherMetrics.SoilTemp9),
		Family.SoilTemperature, "SoilTemp9", true, p => p.SoilTemp9, UnboundedFinite, v => new Celsius(v), 5d / 9, 32);
	public static readonly FieldKey<Celsius> SoilTemp10 = Number(nameof(IAmbientWeatherMetrics.SoilTemp10),
		Family.SoilTemperature, "SoilTemp10", true, p => p.SoilTemp10, UnboundedFinite, v => new Celsius(v), 5d / 9, 32);
	public static readonly FieldKey<Percent> SoilHum1 = Number(nameof(IAmbientWeatherMetrics.SoilHum1),
		Family.SoilMoisture, "SoilHum1", true, p => p.SoilHum1, SoilMoisturePercent, v => new Percent(v));
	public static readonly FieldKey<Percent> SoilHum2 = Number(nameof(IAmbientWeatherMetrics.SoilHum2),
		Family.SoilMoisture, "SoilHum2", true, p => p.SoilHum2, SoilMoisturePercent, v => new Percent(v));
	public static readonly FieldKey<Percent> SoilHum3 = Number(nameof(IAmbientWeatherMetrics.SoilHum3),
		Family.SoilMoisture, "SoilHum3", true, p => p.SoilHum3, SoilMoisturePercent, v => new Percent(v));
	public static readonly FieldKey<Percent> SoilHum4 = Number(nameof(IAmbientWeatherMetrics.SoilHum4),
		Family.SoilMoisture, "SoilHum4", true, p => p.SoilHum4, SoilMoisturePercent, v => new Percent(v));
	public static readonly FieldKey<Percent> SoilHum5 = Number(nameof(IAmbientWeatherMetrics.SoilHum5),
		Family.SoilMoisture, "SoilHum5", true, p => p.SoilHum5, SoilMoisturePercent, v => new Percent(v));
	public static readonly FieldKey<Percent> SoilHum6 = Number(nameof(IAmbientWeatherMetrics.SoilHum6),
		Family.SoilMoisture, "SoilHum6", true, p => p.SoilHum6, SoilMoisturePercent, v => new Percent(v));
	public static readonly FieldKey<Percent> SoilHum7 = Number(nameof(IAmbientWeatherMetrics.SoilHum7),
		Family.SoilMoisture, "SoilHum7", true, p => p.SoilHum7, SoilMoisturePercent, v => new Percent(v));
	public static readonly FieldKey<Percent> SoilHum8 = Number(nameof(IAmbientWeatherMetrics.SoilHum8),
		Family.SoilMoisture, "SoilHum8", true, p => p.SoilHum8, SoilMoisturePercent, v => new Percent(v));
	public static readonly FieldKey<Percent> SoilHum9 = Number(nameof(IAmbientWeatherMetrics.SoilHum9),
		Family.SoilMoisture, "SoilHum9", true, p => p.SoilHum9, SoilMoisturePercent, v => new Percent(v));
	public static readonly FieldKey<Percent> SoilHum10 = Number(nameof(IAmbientWeatherMetrics.SoilHum10),
		Family.SoilMoisture, "SoilHum10", true, p => p.SoilHum10, SoilMoisturePercent, v => new Percent(v));
	public static readonly FieldKey<LeakSensorState> Leak1 = Leak(nameof(IAmbientWeatherMetrics.Leak1), p => p.Leak1);
	public static readonly FieldKey<LeakSensorState> Leak2 = Leak(nameof(IAmbientWeatherMetrics.Leak2), p => p.Leak2);
	public static readonly FieldKey<LeakSensorState> Leak3 = Leak(nameof(IAmbientWeatherMetrics.Leak3), p => p.Leak3);
	public static readonly FieldKey<LeakSensorState> Leak4 = Leak(nameof(IAmbientWeatherMetrics.Leak4), p => p.Leak4);
	public static readonly FieldKey<StrikeTime> Lightning_Time = Add(new FieldKey<StrikeTime>("Lightning_Time", Family.Lightning, null, false, "Last strike", Event));
	public static readonly FieldKey<int> Lightning_Day = Number(nameof(IAmbientWeatherMetrics.Lightning_Day),
		Family.Lightning, "Lightning_Day", false, p => p.Lightning_Day, StrikeCount, v => (int)v);
	public static readonly FieldKey<StrikeDistance> Lightning_Distance = Add(new FieldKey<StrikeDistance>("Lightning_Distance", Family.Lightning, NonNegative, false, "Reported distance", Distance));
	public static readonly FieldKey<BoolEnum> LowBattery = Number(nameof(IAmbientWeatherMetrics.LowBattery),
		Family.Battery, "LowBattery", false, p => (byte?)p.LowBattery, BinaryIndicator, v => (BoolEnum)v);
	public static readonly FieldKey<BoolEnum> NormalBattery = Number(nameof(IAmbientWeatherMetrics.NormalBattery),
		Family.Battery, "NormalBattery", false, p => (byte?)p.NormalBattery, BinaryIndicator, v => (BoolEnum)v);
	public static readonly FieldKey<BoolEnum> BattOut = Number(nameof(IAmbientWeatherMetrics.BattOut),
		Family.Battery, "BattOut", true, p => (byte?)p.BattOut, BinaryIndicator, v => (BoolEnum)v);
	public static readonly FieldKey<BoolEnum> BattIn = Number(nameof(IAmbientWeatherMetrics.BattIn),
		Family.Battery, "BattIn", true, p => (byte?)p.BattIn, BinaryIndicator, v => (BoolEnum)v);
	public static readonly FieldKey<BoolEnum> Batt1 = Number(nameof(IAmbientWeatherMetrics.Batt1),
		Family.Battery, "Batt1", false, p => (byte?)p.Batt1, BinaryIndicator, v => (BoolEnum)v);
	public static readonly FieldKey<BoolEnum> Batt2 = Number(nameof(IAmbientWeatherMetrics.Batt2),
		Family.Battery, "Batt2", false, p => (byte?)p.Batt2, BinaryIndicator, v => (BoolEnum)v);
	public static readonly FieldKey<BoolEnum> Batt3 = Number(nameof(IAmbientWeatherMetrics.Batt3),
		Family.Battery, "Batt3", false, p => (byte?)p.Batt3, BinaryIndicator, v => (BoolEnum)v);
	public static readonly FieldKey<BoolEnum> Batt4 = Number(nameof(IAmbientWeatherMetrics.Batt4),
		Family.Battery, "Batt4", false, p => (byte?)p.Batt4, BinaryIndicator, v => (BoolEnum)v);
	public static readonly FieldKey<BoolEnum> Batt5 = Number(nameof(IAmbientWeatherMetrics.Batt5),
		Family.Battery, "Batt5", false, p => (byte?)p.Batt5, BinaryIndicator, v => (BoolEnum)v);
	public static readonly FieldKey<BoolEnum> Batt6 = Number(nameof(IAmbientWeatherMetrics.Batt6),
		Family.Battery, "Batt6", false, p => (byte?)p.Batt6, BinaryIndicator, v => (BoolEnum)v);
	public static readonly FieldKey<BoolEnum> Batt7 = Number(nameof(IAmbientWeatherMetrics.Batt7),
		Family.Battery, "Batt7", false, p => (byte?)p.Batt7, BinaryIndicator, v => (BoolEnum)v);
	public static readonly FieldKey<BoolEnum> Batt8 = Number(nameof(IAmbientWeatherMetrics.Batt8),
		Family.Battery, "Batt8", false, p => (byte?)p.Batt8, BinaryIndicator, v => (BoolEnum)v);
	public static readonly FieldKey<BoolEnum> Batt9 = Number(nameof(IAmbientWeatherMetrics.Batt9),
		Family.Battery, "Batt9", false, p => (byte?)p.Batt9, BinaryIndicator, v => (BoolEnum)v);
	public static readonly FieldKey<BoolEnum> Batt10 = Number(nameof(IAmbientWeatherMetrics.Batt10),
		Family.Battery, "Batt10", false, p => (byte?)p.Batt10, BinaryIndicator, v => (BoolEnum)v);
	public static readonly FieldKey<BoolEnum> BattR1 = Number(nameof(IAmbientWeatherMetrics.BattR1),
		Family.Battery, "BattR1", false, p => (byte?)p.BattR1, BinaryIndicator, v => (BoolEnum)v);
	public static readonly FieldKey<BoolEnum> BattR2 = Number(nameof(IAmbientWeatherMetrics.BattR2),
		Family.Battery, "BattR2", false, p => (byte?)p.BattR2, BinaryIndicator, v => (BoolEnum)v);
	public static readonly FieldKey<BoolEnum> BattR3 = Number(nameof(IAmbientWeatherMetrics.BattR3),
		Family.Battery, "BattR3", false, p => (byte?)p.BattR3, BinaryIndicator, v => (BoolEnum)v);
	public static readonly FieldKey<BoolEnum> BattR4 = Number(nameof(IAmbientWeatherMetrics.BattR4),
		Family.Battery, "BattR4", false, p => (byte?)p.BattR4, BinaryIndicator, v => (BoolEnum)v);
	public static readonly FieldKey<BoolEnum> BattR5 = Number(nameof(IAmbientWeatherMetrics.BattR5),
		Family.Battery, "BattR5", false, p => (byte?)p.BattR5, BinaryIndicator, v => (BoolEnum)v);
	public static readonly FieldKey<BoolEnum> BattR6 = Number(nameof(IAmbientWeatherMetrics.BattR6),
		Family.Battery, "BattR6", false, p => (byte?)p.BattR6, BinaryIndicator, v => (BoolEnum)v);
	public static readonly FieldKey<BoolEnum> BattR7 = Number(nameof(IAmbientWeatherMetrics.BattR7),
		Family.Battery, "BattR7", false, p => (byte?)p.BattR7, BinaryIndicator, v => (BoolEnum)v);
	public static readonly FieldKey<BoolEnum> BattR8 = Number(nameof(IAmbientWeatherMetrics.BattR8),
		Family.Battery, "BattR8", false, p => (byte?)p.BattR8, BinaryIndicator, v => (BoolEnum)v);
	public static readonly FieldKey<BoolEnum> BattR9 = Number(nameof(IAmbientWeatherMetrics.BattR9),
		Family.Battery, "BattR9", false, p => (byte?)p.BattR9, BinaryIndicator, v => (BoolEnum)v);
	public static readonly FieldKey<BoolEnum> BattR10 = Number(nameof(IAmbientWeatherMetrics.BattR10),
		Family.Battery, "BattR10", false, p => (byte?)p.BattR10, BinaryIndicator, v => (BoolEnum)v);
	public static readonly FieldKey<BoolEnum> Batt_25 = Number(nameof(IAmbientWeatherMetrics.Batt_25),
		Family.Battery, "Batt_25", false, p => (byte?)p.Batt_25, BinaryIndicator, v => (BoolEnum)v);
	public static readonly FieldKey<BoolEnum> Batt_25In = Number(nameof(IAmbientWeatherMetrics.Batt_25In),
		Family.Battery, "Batt_25In", false, p => (byte?)p.Batt_25In, BinaryIndicator, v => (BoolEnum)v);
	public static readonly FieldKey<BoolEnum> BatLeak1 = Number(nameof(IAmbientWeatherMetrics.BatLeak1),
		Family.Battery, "BatLeak1", false, p => (byte?)p.BatLeak1, BinaryIndicator, v => (BoolEnum)v);
	public static readonly FieldKey<BoolEnum> BatLeak2 = Number(nameof(IAmbientWeatherMetrics.BatLeak2),
		Family.Battery, "BatLeak2", false, p => (byte?)p.BatLeak2, BinaryIndicator, v => (BoolEnum)v);
	public static readonly FieldKey<BoolEnum> BatLeak3 = Number(nameof(IAmbientWeatherMetrics.BatLeak3),
		Family.Battery, "BatLeak3", false, p => (byte?)p.BatLeak3, BinaryIndicator, v => (BoolEnum)v);
	public static readonly FieldKey<BoolEnum> BatLeak4 = Number(nameof(IAmbientWeatherMetrics.BatLeak4),
		Family.Battery, "BatLeak4", false, p => (byte?)p.BatLeak4, BinaryIndicator, v => (BoolEnum)v);
	public static readonly FieldKey<BoolEnum> Batt_Lightning = Number(nameof(IAmbientWeatherMetrics.Batt_Lightning),
		Family.Battery, "Batt_Lightning", false, p => (byte?)p.Batt_Lightning, BinaryIndicator, v => (BoolEnum)v);
	public static readonly FieldKey<BoolEnum> BattSM1 = Number(nameof(IAmbientWeatherMetrics.BattSM1),
		Family.Battery, "BattSM1", false, p => (byte?)p.BattSM1, BinaryIndicator, v => (BoolEnum)v);
	public static readonly FieldKey<BoolEnum> BattSM2 = Number(nameof(IAmbientWeatherMetrics.BattSM2),
		Family.Battery, "BattSM2", false, p => (byte?)p.BattSM2, BinaryIndicator, v => (BoolEnum)v);
	public static readonly FieldKey<BoolEnum> BattSM3 = Number(nameof(IAmbientWeatherMetrics.BattSM3),
		Family.Battery, "BattSM3", false, p => (byte?)p.BattSM3, BinaryIndicator, v => (BoolEnum)v);
	public static readonly FieldKey<BoolEnum> BattSM4 = Number(nameof(IAmbientWeatherMetrics.BattSM4),
		Family.Battery, "BattSM4", false, p => (byte?)p.BattSM4, BinaryIndicator, v => (BoolEnum)v);
	public static readonly FieldKey<BoolEnum> BattRain = Number(nameof(IAmbientWeatherMetrics.BattRain),
		Family.Battery, "BattRain", false, p => (byte?)p.BattRain, BinaryIndicator, v => (BoolEnum)v);
	public static readonly FieldKey<BoolEnum> Batt_Co2 = Number(nameof(IAmbientWeatherMetrics.Batt_Co2),
		Family.Battery, "Batt_Co2", true, p => (byte?)p.Batt_Co2, BinaryIndicator, v => (BoolEnum)v);
	public static readonly FieldKey<Celsius> DewPoint = Number(nameof(IAmbientWeatherMetrics.DewPoint),
		Family.DewPoint, "DewPoint", true, p => p.DewPoint, UnboundedFinite, v => new Celsius(v), 5d / 9, 32);
	public static readonly FieldKey<Celsius> DewPoint1 = Number(nameof(IAmbientWeatherMetrics.DewPoint1),
		Family.DewPoint, "DewPoint1", true, p => p.DewPoint1, UnboundedFinite, v => new Celsius(v), 5d / 9, 32);
	public static readonly FieldKey<Celsius> DewPoint2 = Number(nameof(IAmbientWeatherMetrics.DewPoint2),
		Family.DewPoint, "DewPoint2", true, p => p.DewPoint2, UnboundedFinite, v => new Celsius(v), 5d / 9, 32);
	public static readonly FieldKey<Celsius> DewPoint3 = Number(nameof(IAmbientWeatherMetrics.DewPoint3),
		Family.DewPoint, "DewPoint3", true, p => p.DewPoint3, UnboundedFinite, v => new Celsius(v), 5d / 9, 32);
	public static readonly FieldKey<Celsius> DewPoint4 = Number(nameof(IAmbientWeatherMetrics.DewPoint4),
		Family.DewPoint, "DewPoint4", true, p => p.DewPoint4, UnboundedFinite, v => new Celsius(v), 5d / 9, 32);
	public static readonly FieldKey<Celsius> DewPoint5 = Number(nameof(IAmbientWeatherMetrics.DewPoint5),
		Family.DewPoint, "DewPoint5", true, p => p.DewPoint5, UnboundedFinite, v => new Celsius(v), 5d / 9, 32);
	public static readonly FieldKey<Celsius> DewPoint6 = Number(nameof(IAmbientWeatherMetrics.DewPoint6),
		Family.DewPoint, "DewPoint6", true, p => p.DewPoint6, UnboundedFinite, v => new Celsius(v), 5d / 9, 32);
	public static readonly FieldKey<Celsius> DewPoint7 = Number(nameof(IAmbientWeatherMetrics.DewPoint7),
		Family.DewPoint, "DewPoint7", true, p => p.DewPoint7, UnboundedFinite, v => new Celsius(v), 5d / 9, 32);
	public static readonly FieldKey<Celsius> DewPoint8 = Number(nameof(IAmbientWeatherMetrics.DewPoint8),
		Family.DewPoint, "DewPoint8", true, p => p.DewPoint8, UnboundedFinite, v => new Celsius(v), 5d / 9, 32);
	public static readonly FieldKey<Celsius> DewPoint9 = Number(nameof(IAmbientWeatherMetrics.DewPoint9),
		Family.DewPoint, "DewPoint9", true, p => p.DewPoint9, UnboundedFinite, v => new Celsius(v), 5d / 9, 32);
	public static readonly FieldKey<Celsius> DewPoint10 = Number(nameof(IAmbientWeatherMetrics.DewPoint10),
		Family.DewPoint, "DewPoint10", true, p => p.DewPoint10, UnboundedFinite, v => new Celsius(v), 5d / 9, 32);
	public static readonly FieldKey<Celsius> DewPointIn = Number(nameof(IAmbientWeatherMetrics.DewPointIn),
		Family.DewPoint, "DewPointIn", true, p => p.DewPointIn, UnboundedFinite, v => new Celsius(v), 5d / 9, 32);
	public static readonly FieldKey<Celsius> FeelsLike = Number(nameof(IAmbientWeatherMetrics.FeelsLike),
		Family.FeelsLike, "FeelsLike", true, p => p.FeelsLike, UnboundedFinite, v => new Celsius(v), 5d / 9, 32);
	public static readonly FieldKey<Celsius> FeelsLike1 = Number(nameof(IAmbientWeatherMetrics.FeelsLike1),
		Family.FeelsLike, "FeelsLike1", true, p => p.FeelsLike1, UnboundedFinite, v => new Celsius(v), 5d / 9, 32);
	public static readonly FieldKey<Celsius> FeelsLike2 = Number(nameof(IAmbientWeatherMetrics.FeelsLike2),
		Family.FeelsLike, "FeelsLike2", true, p => p.FeelsLike2, UnboundedFinite, v => new Celsius(v), 5d / 9, 32);
	public static readonly FieldKey<Celsius> FeelsLike3 = Number(nameof(IAmbientWeatherMetrics.FeelsLike3),
		Family.FeelsLike, "FeelsLike3", true, p => p.FeelsLike3, UnboundedFinite, v => new Celsius(v), 5d / 9, 32);
	public static readonly FieldKey<Celsius> FeelsLike4 = Number(nameof(IAmbientWeatherMetrics.FeelsLike4),
		Family.FeelsLike, "FeelsLike4", true, p => p.FeelsLike4, UnboundedFinite, v => new Celsius(v), 5d / 9, 32);
	public static readonly FieldKey<Celsius> FeelsLike5 = Number(nameof(IAmbientWeatherMetrics.FeelsLike5),
		Family.FeelsLike, "FeelsLike5", true, p => p.FeelsLike5, UnboundedFinite, v => new Celsius(v), 5d / 9, 32);
	public static readonly FieldKey<Celsius> FeelsLike6 = Number(nameof(IAmbientWeatherMetrics.FeelsLike6),
		Family.FeelsLike, "FeelsLike6", true, p => p.FeelsLike6, UnboundedFinite, v => new Celsius(v), 5d / 9, 32);
	public static readonly FieldKey<Celsius> FeelsLike7 = Number(nameof(IAmbientWeatherMetrics.FeelsLike7),
		Family.FeelsLike, "FeelsLike7", true, p => p.FeelsLike7, UnboundedFinite, v => new Celsius(v), 5d / 9, 32);
	public static readonly FieldKey<Celsius> FeelsLike8 = Number(nameof(IAmbientWeatherMetrics.FeelsLike8),
		Family.FeelsLike, "FeelsLike8", true, p => p.FeelsLike8, UnboundedFinite, v => new Celsius(v), 5d / 9, 32);
	public static readonly FieldKey<Celsius> FeelsLike9 = Number(nameof(IAmbientWeatherMetrics.FeelsLike9),
		Family.FeelsLike, "FeelsLike9", true, p => p.FeelsLike9, UnboundedFinite, v => new Celsius(v), 5d / 9, 32);
	public static readonly FieldKey<Celsius> FeelsLike10 = Number(nameof(IAmbientWeatherMetrics.FeelsLike10),
		Family.FeelsLike, "FeelsLike10", true, p => p.FeelsLike10, UnboundedFinite, v => new Celsius(v), 5d / 9, 32);
	public static readonly FieldKey<Celsius> FeelsLikeIn = Number(nameof(IAmbientWeatherMetrics.FeelsLikeIn),
		Family.FeelsLike, "FeelsLikeIn", true, p => p.FeelsLikeIn, UnboundedFinite, v => new Celsius(v), 5d / 9, 32);

	private static readonly ImmutableArray<FieldKey> LocalKeys = Local.DrainToImmutable();
	private static readonly ImmutableArray<FieldKey> CloudKeys = Cloud.DrainToImmutable();

	public static ImmutableArray<FieldKey> For(Source source) => source switch
	{
		Source.Local => LocalKeys,
		Source.Cloud => CloudKeys,
		_ => throw new ArgumentOutOfRangeException(nameof(source))
	};
}
