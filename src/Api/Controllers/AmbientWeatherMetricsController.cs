using Common.Contracts;
using Core.MetricsHandlers;
using Microsoft.AspNetCore.Mvc;
using System.Reflection;

namespace Api.Controllers;

[ApiController]
[Route("api/ambientweather/metrics")]
[Produces("application/json")]
[Consumes("application/x-www-form-urlencoded")]
public class AmbientWeatherMetricsController : ControllerBase
{
	private readonly IEnumerable<IMetricsHandler> _metricsHandlers;
	private const string RequestPrefix = "request.";
	private static readonly HashSet<string> RecognizedQueryNames = CreateRecognizedQueryNames();
	public AmbientWeatherMetricsController(IEnumerable<IMetricsHandler> metricsHandlers)
	{
		_metricsHandlers = metricsHandlers;
	}

	/// <summary>
	/// Accepts Metrics from an AmbientWeather station and processes them.
	/// </summary>
	[HttpGet]
	[ProducesResponseType(StatusCodes.Status200OK)]
	public async Task<IActionResult> GetAsync([FromQuery] AmbientWeatherMetricsPostRequest request)
	{
		if (HasDuplicateRecognizedQueryParameter(Request.Query))
			return BadRequest(new ValidationProblemDetails(new Dictionary<string, string[]>
			{
				["query"] = new[] { "Duplicate recognized parameter." }
			}));

		var receiptUtc = DateTimeOffset.UtcNow;
		var localDateUtcRaw = GetRawDateUtc(Request.Query);
		var tasks = new List<Task>(_metricsHandlers.Count());
		foreach (var handler in _metricsHandlers)
			tasks.Add(handler.ProcessAsync(request, receiptUtc, localDateUtcRaw));

		await Task.WhenAll(tasks);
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
