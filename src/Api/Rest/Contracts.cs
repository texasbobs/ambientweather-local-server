namespace Api.Rest;

// Only these response shapes and scalar JSON values cross the public boundary.
public sealed record ErrorDto(string Code, string Message);
public sealed record IntegrationDto(bool Implemented, bool Requested, string State);
public sealed record IntegrationsDto(IntegrationDto RestApi, IntegrationDto Prometheus,
	IntegrationDto AmbientWeather, IntegrationDto ObservingConditions, IntegrationDto SafetyMonitor,
	IntegrationDto InfluxDB);
public sealed record StatusDto(string ApiVersion, IntegrationsDto Integrations, string SafetyEvaluation, Core.Safety.Decision Safety);

public sealed record StationsDto(string[] StationIds);
public sealed record StationDto(string Id, string IdentityQuality, long? Version, DateTime? EvaluatedUtc,
	string[] AvailableSources);

public sealed record StampDto(DateTime? ObservedUtc, DateTime ReceivedUtc, string TimeQuality, string TimeIssue);
public sealed record ContactDto(StampDto LastPacket, double? AgeSeconds, StampDto? LastObservation);
public sealed record WeatherDto<T>(string StationId, string IdentityQuality, long Version, DateTime EvaluatedUtc,
	string Source, ContactDto Contact, LightningDto Lightning, IReadOnlyDictionary<string, T> Fields,
	Core.Weather.OutdoorDewPoint? CalculatedDewPoint = null);

public sealed record CurrentSnapshotDto(string StationId, string Source, DateTime? ObservedUtc,
	IReadOnlyDictionary<string, object> Measurements);

public sealed record SensorDto(string Validity, string Reason, string Freshness, double? AgeSeconds,
	string Availability, string Health, bool PresentInLastPacket, bool HasCurrent, bool TrustedTiming,
	StampDto? LastSupplied, StampDto? LastValid, bool HasUntimed);

// Value and Current contain a number, an ISO UTC string, a DistanceDto or null.
public sealed record ReadingDto(object? Value, string Validity, string Reason, StampDto Stamp, string? EventTimeQuality);
public sealed record MeasurementDto(string Family, string Scope, string Unit, object? Current,
	SensorDto Status, ReadingDto? LatestDated, ReadingDto? LastValid, ReadingDto? Untimed);

public sealed record DistanceDto(decimal Raw, string Unit, string Evidence, decimal? VerifiedKm);
public sealed record StrikeDto(DateTime EventUtc, string TimeQuality, StampDto FirstReport,
	DistanceDto? Distance, StampDto? DistanceReport, bool DistanceConflict);
public sealed record LightningDto(StrikeDto? LastEvent, int? DailyCount, SensorDto CountReporting,
	SensorDto BatteryReporting, string DetectorHealth, string BatteryHealth);
