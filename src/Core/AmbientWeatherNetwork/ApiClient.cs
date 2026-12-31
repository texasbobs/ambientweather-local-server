using Common.Observe;
using Core.AmbientWeatherNetwork.Dto;
using Newtonsoft.Json;
using System.Net.Http.Headers;

namespace Core.AmbientWeatherNetwork;

public interface IApiClient : IDisposable
{
	Task<ICollection<UserDevice>> GetLatestFromDevicesAsync(string apiKey, string applicationKey, CancellationToken cancellationToken = default);
}

public class ApiClient : IApiClient
{
	private const string Host = "https://rt.ambientweather.net";
	private readonly HttpClient _httpClient;
	private readonly bool _ownsClient;

	public ApiClient() : this(new HttpClient(CreateTransport()) { Timeout = TimeSpan.FromSeconds(10) }, true) { }

	public ApiClient(HttpMessageHandler handler) : this(new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(10) }, true) { }

	private ApiClient(HttpClient httpClient, bool ownsClient)
	{
		_httpClient = httpClient;
		_ownsClient = ownsClient;
	}

	internal static SocketsHttpHandler CreateTransport() => new()
	{
		AllowAutoRedirect = false
	};

	public async Task<ICollection<UserDevice>> GetLatestFromDevicesAsync(string apiKey, string applicationKey, CancellationToken cancellationToken = default)
	{
		using var trace = Tracing.Trace("AmbientWeather.GetDevices");
		var timer = System.Diagnostics.Stopwatch.StartNew();
		HttpResponseMessage? completedResponse = null;
		try
		{
			var builder = new UriBuilder($"{Host}/v1/devices")
			{
				Query = $"applicationKey={Uri.EscapeDataString(applicationKey)}&apiKey={Uri.EscapeDataString(apiKey)}"
			};
			using var request = new HttpRequestMessage(HttpMethod.Get, builder.Uri);
			request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
			using var response = await _httpClient.SendAsync(request, HttpCompletionOption.ResponseContentRead, cancellationToken);
			completedResponse = response;
			response.EnsureSuccessStatusCode();
			var json = await response.Content.ReadAsStringAsync(cancellationToken);
			return JsonConvert.DeserializeObject<ICollection<UserDevice>>(json)
				?? throw new JsonSerializationException("Ambient Weather returned an empty device response.");
		}
		catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
		{
			throw;
		}
		catch (Exception)
		{
			// Flurl includes the credential-bearing URL in its exception and inner exceptions.
			throw new HttpRequestException("Ambient Weather device request failed.");
		}
		finally
		{
			Common.FlurlConfiguration.HttpRequestHistogram.WithLabels(
				"GET", "rt.ambientweather.net", "/{dynamic}/devices", string.Empty,
				((int?)completedResponse?.StatusCode)?.ToString() ?? string.Empty, string.Empty)
				.Observe(timer.Elapsed.TotalSeconds);
		}
	}

	public void Dispose()
	{
		if (_ownsClient) _httpClient.Dispose();
	}
}
