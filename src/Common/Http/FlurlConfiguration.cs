using Flurl.Http;
using Polly;
using Prometheus;

namespace Common.Http;

// Keep the optional retry configuration separate from the API's default client.
public static class FlurlConfiguration
{
	public static readonly Histogram HttpRequestHistogram = Common.FlurlConfiguration.HttpRequestHistogram;

	public static void Configure(Observability config, int defaultTimeoutSeconds = 10)
	{
		Common.FlurlConfiguration.Configure(config, defaultTimeoutSeconds);
		var policies = Policy.WrapAsync(PollyPolicy.Retry, PollyPolicy.NoOp);
		FlurlHttp.ConfigureClientForUrl("https://rt.ambientweather.net")
			.AddMiddleware(() => new PolicyHandler(policies));
	}

	public static void LogError(FlurlCall call, string requestPayload, string responsePayload) =>
		Common.FlurlConfiguration.LogError(call, requestPayload, responsePayload);

	public static void LogRequest(FlurlCall call, string payload) => Common.FlurlConfiguration.LogRequest(call, payload);
	public static void LogResponse(FlurlCall call, string payload) => Common.FlurlConfiguration.LogResponse(call, payload);
	public static void TrackMetrics(FlurlCall call) => Common.FlurlConfiguration.TrackMetrics(call);

	public static IFlurlRequest StripSensitiveDataFromLogging(this IFlurlRequest request, string sensitiveField, string? sensitiveField2 = null) =>
		Common.FlurlConfiguration.StripSensitiveDataFromLogging(request, sensitiveField, sensitiveField2);
}
