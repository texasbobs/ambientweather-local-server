using Microsoft.Extensions.Configuration;
using Serilog;

namespace Common;

public static class ConfigurationSetup
{
	public static void LoadConfigValues(IConfiguration provider, AppConfiguration config)
	{
		provider.GetSection("Api").Bind(config.Api);
		provider.GetSection("AmbientWeather").Bind(config.AmbientWeatherSettings);
		provider.GetSection(nameof(Observability)).Bind(config.Observability);
		provider.GetSection(nameof(AppConfiguration.Integrations)).Bind(config.Integrations,
			options => options.ErrorOnUnknownConfiguration = true);
		provider.GetSection(nameof(Developer)).Bind(config.Developer);
	}

	public static bool IsValid(this AmbientWeatherSettings settings)
	{
		if (!settings.EnrichFromAmbientWeatherNetwork) return true;

		if (string.IsNullOrWhiteSpace(settings.ApplicationKey))
		{
			Log.Error("ApplicationKey is required for enriching from the AmbientWeather Network");
			return false;
		}

		if (string.IsNullOrWhiteSpace(settings.UserApiKey))
		{
			Log.Error("UserApiKey is required for enriching from the AmbientWeather Network");
			return false;
		}

		if (settings.PollingFrequencySeconds <= 0)
		{
			Log.Error("PollingFrequencySeconds must be greater than 0 seconds for enriching from the AmbientWeather Network");
			return false;
		}

		return true;
	}
}

/// <summary>
/// Configuration that must be provided prior to runtime. Typically via config file, command line args, or env variables.
/// </summary>
public class AppConfiguration
{
	public AppConfiguration()
	{
		Api = new ApiSettings();
		AmbientWeatherSettings = new AmbientWeatherSettings();
		Observability = new Observability();
		Developer = new Developer();
	}

	public ApiSettings Api { get; set; }
	public AmbientWeatherSettings AmbientWeatherSettings { get; set; }
	public Observability Observability { get; set; }
	public DocumentationSettings Documentation { get; set; } = new();
	public Developer Developer { get; set; }
	public IntegrationSettings Integrations { get; set; } = new();

	public static string DataDirectory = Path.Join(Environment.CurrentDirectory, "data");
}

public class ApiSettings
{
	public ApiSettings()
	{
		HostUrl = "http://*:8080";
	}

	public const string LegacyIngestionPath = "/api/ambientweather/metrics";
	public string IngestionPath { get; set; } = LegacyIngestionPath;
	public string HostUrl { get; set; }
}

public class AmbientWeatherSettings
{
	public bool EnrichFromAmbientWeatherNetwork { get; set; }
	public string? UserApiKey { get; set; }
	public string? ApplicationKey { get; set; }
	public ushort PollingFrequencySeconds { get; set; } = 60;
}

public class Observability
{
	public Observability()
	{
		Metrics = new Metrics();
		Traces = new Traces();
	}

	public Metrics Metrics { get; set; }
	public Traces Traces { get; set; }
}

public class Traces
{
	public Traces()
	{
		AgentHost = "http://localhost";
	}

	public bool Enabled { get; set; }
	public string AgentHost { get; set; }
	public ushort? AgentPort { get; set; }
}

public class IntegrationSwitch
{
	public bool Enabled { get; set; }
}

public sealed class IntegrationSettings
{
	public IntegrationSwitch RestApi { get; } = new();
	public AlpacaSettings Alpaca { get; } = new();
	public InfluxSettings InfluxDB { get; } = new();
}

public sealed class InfluxSettings : IntegrationSwitch
{
	public string? Endpoint { get; set; }
	public string? Org { get; set; }
	public string? Bucket { get; set; }
	public string? TokenFile { get; set; }
	public bool AllowInsecureHttp { get; set; }
}

public sealed class AlpacaSettings
{
	public string DiscoveryPort { get; set; } = "32227";
	public ObservingConditionsSettings ObservingConditions { get; } = new();
	public SafetyMonitorSettings SafetyMonitor { get; } = new();
}

public sealed class SafetyMonitorSettings : IntegrationSwitch
{
	public string? UniqueId { get; set; }
	public string DeviceNumber { get; set; } = "0";
	public string Name { get; set; } = "ALS Safety Monitor";
}

public sealed class ObservingConditionsSettings : IntegrationSwitch
{
	public string? StationId { get; set; }
	public string? Source { get; set; }
	public string? UniqueId { get; set; }
	public string DeviceNumber { get; set; } = "0";
	public string Name { get; set; } = "ALS Observing Conditions";
}

public class Metrics : IntegrationSwitch
{
	public bool EnableDotNetRuntimeDebugMetrics { get; set; }
}

public sealed class DocumentationSettings
{
	public bool SwaggerUIEnabled { get; set; }
	public bool OpenApiEnabled { get; set; }
}

public class Developer
{
}
