using Prometheus;
using PromMetrics = Prometheus.Metrics;
using Common.Observe;
using Flurl.Http;
using Flurl.Http.Newtonsoft;
using Serilog;

namespace Common;

public static class FlurlConfiguration
{
	public static readonly Histogram HttpRequestHistogram = PromMetrics.CreateHistogram($"{Statics.MetricPrefix}_http_duration_seconds", "The histogram of http requests.", new HistogramConfiguration
	{
		LabelNames = new[]
		{
			Label.HttpMethod,
			Label.HttpHost,
			Label.HttpRequestPath,
			Label.HttpRequestQuery,
			Label.HttpStatusCode,
			Label.HttpMessage
		}
	});

	private static bool MetricsEnabled;

	public static void Configure(Observability config, int defaultTimeoutSeconds = 10)
	{
		MetricsEnabled = config.Metrics.Enabled;
		FlurlHttp.Clients.WithDefaults(client => client
			.UseNewtonsoft()
			.WithSettings(settings => settings.Timeout = TimeSpan.FromSeconds(defaultTimeoutSeconds))
			.BeforeCall(call => LogRequest(call, string.Empty))
			.AfterCall(call =>
			{
				LogResponse(call, string.Empty);
				TrackMetrics(call);
			})
			.OnError(call => LogError(call, string.Empty, string.Empty)));
	}

	// Keep the existing entry points, but never inspect payloads, headers or exception text.
	public static void LogError(FlurlCall call, string requestPayload, string responsePayload) =>
		Log.Error("Outbound HTTP failure. Status {StatusCode}", (int?)call.HttpResponseMessage?.StatusCode);

	public static void LogRequest(FlurlCall call, string payload) =>
		Log.Verbose("Sending outbound HTTP request");

	public static void LogResponse(FlurlCall call, string payload) =>
		Log.Verbose("Outbound HTTP response {StatusCode}", (int?)call.HttpResponseMessage?.StatusCode);

	public static void TrackMetrics(FlurlCall call)
	{
		if (!MetricsEnabled) return;

		// Use fixed route templates. Even a query name or HTTP reason phrase can contain secrets.
		var (host, path) = (call.HttpRequestMessage?.RequestUri?.Host, call.HttpRequestMessage?.RequestUri?.AbsolutePath) switch
		{
			("rt.ambientweather.net", "/v1/devices") => ("rt.ambientweather.net", "/{dynamic}/devices"),
			("api.github.com", "/repos/philosowaffle/ambientweather-local-server/releases/latest") =>
				("api.github.com", "/repos/philosowaffle/ambientweather-local-server/releases/latest"),
			_ => ("other", "other")
		};
		var method = call.HttpRequestMessage?.Method.Method switch
		{
			"GET" => "GET",
			"POST" => "POST",
			_ => "other"
		};
		HttpRequestHistogram.WithLabels(method, host, path, string.Empty,
			((int?)call.HttpResponseMessage?.StatusCode)?.ToString() ?? string.Empty, string.Empty)
			.Observe(call.Duration.GetValueOrDefault().TotalSeconds);
	}

	// All calls now receive the same protection without capturing credentials in callbacks.
	public static IFlurlRequest StripSensitiveDataFromLogging(this IFlurlRequest request, string sensitiveField, string? sensitiveField2 = null) =>
		request;
}
