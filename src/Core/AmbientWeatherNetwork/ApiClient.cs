using Common.Observe;
using Flurl.Http;
using Core.AmbientWeatherNetwork.Dto;

namespace Core.AmbientWeatherNetwork;

public interface IApiClient
{
	Task<ICollection<UserDevice>> GetLatestFromDevicesAsync(string apiKey, string applicationKey);
}

public class ApiClient : IApiClient
{
	private const string Host = "https://rt.ambientweather.net";

	public async Task<ICollection<UserDevice>> GetLatestFromDevicesAsync(string apiKey, string applicationKey)
	{
		using var trace = Tracing.Trace("AmbientWeather.GetDevices");
		try
		{
			return await $"{Host}/v1/devices"
				.WithHeader("Content-Type", "application/json")
				.WithSettings(settings => settings.Redirects.Enabled = false)
				.SetQueryParams(new { applicationKey, apiKey })
				.GetJsonAsync<ICollection<UserDevice>>();
		}
		catch (Exception)
		{
			// Flurl includes the credential-bearing URL in its exception and inner exceptions.
			throw new HttpRequestException("Ambient Weather device request failed.");
		}
	}
}
