using Common;
using Common.Contracts;
using Core.Weather;
using System.Buffers.Text;
using System.Text;

namespace Api.Rest;

internal static class WeatherApi
{
	private const string StationsPath = "/weather/stations";
	private const string StationPath = StationsPath + "/{id}";

	internal static bool ConflictsWithUpload(string path)
	{
		var parts = path.Trim('/').ToLowerInvariant().Split('/');
		return parts is ["api", "v1", "status"] or ["api", "v1", "weather", "stations"]
			or ["api", "v1", "weather", "stations", _]
			or ["api", "v1", "weather", "stations", _, "current" or "health"];
	}

	internal static StatusDto Status(AppConfiguration config, bool cloudRegistered, bool metricsReady, string observingState,
		string monitorState = "disabled", Core.Safety.Decision? safety = null, string influxState = "invalidConfiguration")
	{
		static IntegrationDto State(bool requested, string enabled) => new(true, requested, requested ? enabled : "disabled");
		var integrations = config.Integrations;
		safety ??= integrations.Alpaca.SafetyMonitor.Enabled ? Core.Safety.Decision.Fault("configuration_invalid") : new(null, [new("disabled")]);
		if (safety.StationId is { } station) safety = safety with { StationId = PublicId(new(station)) };
		return new("v1", new(new(true, true, "active"),
			State(config.Observability.Metrics.Enabled, metricsReady ? "active" : "initializationFailed"),
			State(config.AmbientWeatherSettings.EnrichFromAmbientWeatherNetwork,
				cloudRegistered ? "registered" : "invalidConfiguration"),
			State(integrations.Alpaca.ObservingConditions.Enabled, observingState),
			State(integrations.Alpaca.SafetyMonitor.Enabled, monitorState),
			State(integrations.InfluxDB.Enabled, influxState)), safety.IsSafe switch { true => "safe", false => "unsafe", null => "unavailable" }, safety);
	}

	internal static void MapWeatherApi(this WebApplication app, Func<StatusDto> status)
	{
		var api = app.MapGroup("/api/v1");
		api.AddEndpointFilter(async (context, next) =>
		{
			var http = context.HttpContext;
			http.Response.Headers.CacheControl = "no-store";
			try
			{
				return await next(context);
			}
			catch (OperationCanceledException) when (http.RequestAborted.IsCancellationRequested)
			{
				throw;
			}
			catch (Exception)
			{
				Serilog.Log.Error("Weather API read failed.");
				return Error(500, "read_failed", "Weather data could not be read.");
			}
		});

		api.MapGet("/status", status);
		api.MapGet(StationsPath, (IWeatherReader reader) =>
			new StationsDto(reader.Stations.Select(PublicId).Order(StringComparer.Ordinal).ToArray()));
		api.MapGet(StationPath, Station).Produces<StationDto>().Produces<ErrorDto>(404);
		api.MapGet(StationPath + "/current", (string id, string? source, IWeatherReader reader) =>
			Current(id, source, reader))
			.Produces<CurrentSnapshotDto>().Produces<ErrorDto>(400).Produces<ErrorDto>(404);
		api.MapGet(StationPath + "/health", (string id, string? source, IWeatherReader reader) =>
			Read(id, source, reader, field => field.Status))
			.Produces<WeatherDto<SensorDto>>().Produces<ErrorDto>(400).Produces<ErrorDto>(404);
	}

	// Operator IDs may include slashes or dot segments. Keep each public ID in one URL segment.
	private static string PublicId(StationId station)
	{
		var id = station.Value;
		return id is not ("." or "..") && id.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.')
			? id : "~" + Base64Url.EncodeToString(Encoding.UTF8.GetBytes(id));
	}

	private static StationId? Find(IWeatherReader reader, string id)
	{
		foreach (var station in reader.Stations)
			if (PublicId(station) == id) return station;
		return null;
	}

	private static IResult Station(string id, IWeatherReader reader)
	{
		if (Find(reader, id) is not { } station) return UnknownStation();
		var view = reader.Read(station);
		var available = new List<string>(2);
		if (view?.Local != null) available.Add("local");
		if (view?.Cloud != null) available.Add("cloud");
		// Only configured IDs are reserved before the first publication.
		return TypedResults.Ok(new StationDto(id, WeatherResponses.Name(view?.Identity ?? IdentityQuality.Administrative),
			view?.Version, view?.EvaluatedUtc.UtcDateTime, [.. available]));
	}

	internal static IResult Read<T>(string id, string? source, IWeatherReader reader, Func<MeasurementDto, T> select)
	{
		if (source is not ("local" or "cloud"))
			return Error(400, "invalid_source", "Specify exactly one source, local or cloud.");
		if (Find(reader, id) is not { } station) return UnknownStation();
		var view = reader.Read(station);
		var selected = source == "local" ? Source.Local : Source.Cloud;
		var stream = selected == Source.Local ? view?.Local : view?.Cloud;
		if (view == null || stream == null)
			return Error(404, "source_unavailable", "This source has not reported for this station.");
		return TypedResults.Ok(WeatherResponses.Create(id, view, selected, stream, select));
	}

	internal static IResult Current(string id, string? source, IWeatherReader reader)
	{
		if (source is not ("local" or "cloud")) return Error(400, "invalid_source", "Specify exactly one source, local or cloud.");
		if (Find(reader, id) is not { } station) return UnknownStation();
		var view = reader.Read(station);
		var selected = source == "local" ? Source.Local : Source.Cloud;
		var stream = selected == Source.Local ? view?.Local : view?.Cloud;
		return view == null || stream == null ? Error(404, "source_unavailable", "This source has not reported for this station.")
			: TypedResults.Ok(WeatherResponses.Current(id, selected, stream));
	}

	private static IResult UnknownStation() => Error(404, "station_not_found", "Unknown station.");
	private static IResult Error(int status, string code, string message) =>
		TypedResults.Json(new ErrorDto(code, message), statusCode: status);
}
