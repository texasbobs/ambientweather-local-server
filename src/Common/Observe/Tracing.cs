using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using Serilog;
using System.Diagnostics;

namespace Common.Observe;

public static class Tracing
{
	public static ActivitySource? Source;

	public static void EnableApiTracing(IServiceCollection services, Traces config)
	{
		if (!config.Enabled)
			return;

		// Only export ALS operations. Automatic HTTP instrumentation can include arbitrary
		// query keys, request paths, user agents and exception events.
		services.AddOpenTelemetry().WithTracing(builder => builder.ConfigureDefaultBuilder(config));
		Log.Information("OTLP tracing enabled");
	}

	private static Uri CollectorEndpoint(Traces config)
	{
		var uri = new UriBuilder(config.AgentHost) { Path = "/v1/traces" };
		uri.Port = config.AgentPort ?? 4318;
		return uri.Uri;
	}

	private static TracerProviderBuilder ConfigureDefaultBuilder(this TracerProviderBuilder builder, Traces config)
	{
		return builder
				.AddSource(Statics.TracingService)
				.SetResourceBuilder(
					ResourceBuilder
					.CreateEmpty()
					.AddService(serviceName: Statics.TracingService, serviceVersion: Constants.AppVersion)
					.AddAttributes(new List<KeyValuePair<string, object>>()
					{
							new KeyValuePair<string, object>("host.machineName", Environment.MachineName),
							new KeyValuePair<string, object>("host.os", Environment.OSVersion.VersionString),
							new KeyValuePair<string, object>("dotnet.version", Environment.Version.ToString()),
					})
				)
				.SetSampler(new AlwaysOnSampler())
				.AddOtlpExporter(o =>
				{
					o.Protocol = OpenTelemetry.Exporter.OtlpExportProtocol.HttpProtobuf;
					o.Endpoint = CollectorEndpoint(config);
				});
	}

	public static Activity? Trace(string name, string category = "app", ActivityKind kind = ActivityKind.Server)
	{
		var activity = Source?.StartActivity(name, kind);

		// Null falls back to the parent's untrusted tracestate on .NET 10.
		if (activity == null) return null;
		activity.TraceStateString = string.Empty;
		activity.SetTag("category", category)
			.SetTag("SpanId", activity.SpanId)
			.SetTag("TraceId", activity.TraceId);

		return activity;
	}

	public static Activity? WithTag(this Activity? activity, string key, string value)
	{
		return activity?.SetTag(key, value);
	}

	public static void ValidateConfig(Observability config)
	{
		if (!config.Traces.Enabled)
			return;

		if (string.IsNullOrEmpty(config.Traces.AgentHost))
		{
			Log.Error("Agent Host must be set: {@ConfigSection}.{@ConfigProperty}.", nameof(config), nameof(config.Traces.AgentHost));
			throw new ArgumentException("Agent Host must be set.", nameof(config.Traces.AgentHost));
		}

		if (config.Traces.AgentPort is null || config.Traces.AgentPort <= 0)
		{
			Log.Error("Agent Port must be set: {@ConfigSection}.{@ConfigProperty}.", nameof(config), nameof(config.Traces.AgentPort));
			throw new ArgumentException("Agent Port must be a valid port.", nameof(config.Traces.AgentPort));
		}
	}

	// Retained for callers of the former HTTP enrichment API. Raw events are untrusted.
	public static void HttpEnricher(Activity activity, string name, object rawEventObject) { }
	public static void AspNetCoreEnricher(Activity activity, string name, object rawEventObject) { }

	public static void StartNewActiviy(string activityName)
	{
		EndCurrentActivity();
		Activity.Current = Source?.CreateActivity(activityName, ActivityKind.Server);
	}

	public static void EndCurrentActivity()
	{
		Activity.Current?.Dispose();
		Activity.Current = null;
	}
}
