using Common.Contracts;
using Core.MetricsHandlers;
using Core.Weather;
using Microsoft.AspNetCore.Mvc;
using System.Reflection;

namespace Api.Controllers;

[ApiController]
[Route(Common.ApiSettings.LegacyIngestionPath)]
[Produces("application/json")]
[Consumes("application/x-www-form-urlencoded")]
public class AmbientWeatherMetricsController : ControllerBase
{
	private readonly WeatherPipeline _pipeline;
	private const string RequestPrefix = "request.";
	private static readonly HashSet<string> RecognizedQueryNames = CreateRecognizedQueryNames();
	public AmbientWeatherMetricsController(IEnumerable<IMetricsHandler> metricsHandlers)
	{
		_pipeline = WeatherPipeline.Standalone(metricsHandlers);
	}

	[ActivatorUtilitiesConstructor]
	public AmbientWeatherMetricsController(WeatherPipeline pipeline)
	{
		_pipeline = pipeline;
	}

	/// <summary>
	/// Accepts Metrics from an AmbientWeather station and processes them.
	/// </summary>
	[HttpGet]
	[ProducesResponseType(StatusCodes.Status200OK)]
	public async Task<IActionResult> GetAsync([FromQuery] AmbientWeatherMetricsPostRequest request)
	{
		if (HasDuplicateRecognizedQueryParameter(Request.Query))
		{
			_pipeline.ReportLoss(Source.Local, Request.Query["mac"].Count + Request.Query["request.mac"].Count == 1 ? request.Mac : null);
			return BadRequest(new ValidationProblemDetails(new Dictionary<string, string[]>
			{
				["query"] = new[] { "Duplicate recognized parameter." }
			}));
		}

		try
		{
			await _pipeline.ProcessAsync(request, GetRawDateUtc(Request.Query), HttpContext.RequestAborted);
		}
		catch (OperationCanceledException) when (HttpContext.RequestAborted.IsCancellationRequested)
		{
			throw;
		}
		catch (Exception)
		{
			Serilog.Log.Error("Weather ingestion failed.");
			return StatusCode(StatusCodes.Status500InternalServerError);
		}
		return new EmptyResult();
	}

	internal static bool HasDuplicateRecognizedQueryParameter(IEnumerable<KeyValuePair<string, Microsoft.Extensions.Primitives.StringValues>> query)
	{
		var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
		foreach (var pair in query)
		{
			if (!RecognizedQueryNames.Contains(pair.Key))
				continue;
			var propertyName = pair.Key.StartsWith(RequestPrefix, StringComparison.OrdinalIgnoreCase)
				? pair.Key[RequestPrefix.Length..]
				: pair.Key;
			counts[propertyName] = counts.GetValueOrDefault(propertyName) + pair.Value.Count;
			if (counts[propertyName] > 1)
				return true;
		}
		return false;
	}

	internal static string? GetRawDateUtc(IEnumerable<KeyValuePair<string, Microsoft.Extensions.Primitives.StringValues>> query)
	{
		foreach (var pair in query)
		{
			if (!pair.Key.Equals(nameof(AmbientWeatherMetricsPostRequest.DateUtc), StringComparison.OrdinalIgnoreCase)
				&& !pair.Key.Equals(RequestPrefix + nameof(AmbientWeatherMetricsPostRequest.DateUtc), StringComparison.OrdinalIgnoreCase))
				continue;
			return pair.Value.Count > 0 ? pair.Value[0] : null;
		}
		return null;
	}

	private static HashSet<string> CreateRecognizedQueryNames()
	{
		var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		foreach (var property in typeof(AmbientWeatherMetricsPostRequest).GetProperties(BindingFlags.Instance | BindingFlags.Public)
			.Where(property => property.SetMethod is not null))
		{
			names.Add(property.Name);
			names.Add(RequestPrefix + property.Name);
		}
		return names;
	}
}
