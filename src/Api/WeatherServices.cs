using Core.MetricsHandlers;
using Core.MetricsHandlers.PrometheusMetrics;
using Core.Weather;

namespace Api;

internal static class WeatherServices
{
	internal static WeatherOptions AddWeather(this IServiceCollection services, IConfiguration config,
		ushort pollSeconds, bool metricsEnabled)
	{
		var options = new WeatherOptions();
		config.GetSection("Weather").Bind(options, binder => binder.ErrorOnUnknownConfiguration = true);
		var store = new WeatherStore(options, TimeProvider.System, pollSeconds);
		services.AddSingleton(store);
		services.AddSingleton<IWeatherIngestor>(store);
		services.AddSingleton<IWeatherReader>(store);
		if (metricsEnabled)
			services.AddSingleton<IMetricsHandler>(_ => new PrometheusHandler(options.MetricIdentityLimit));
		services.AddSingleton(provider => new WeatherPipeline(provider.GetRequiredService<IWeatherIngestor>(),
			provider.GetServices<IMetricsHandler>(), provider.GetService<Action<CommittedChangeSet>>()));
		return options;
	}
}
