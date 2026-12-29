using Common;

namespace Api;

// Only fixed diagnostics may cross the startup exception boundary.
internal sealed class ConfigurationProblem(string diagnostic) : Exception(diagnostic);

internal static class StartupConfiguration
{
	internal static AppConfiguration Load(IConfiguration provider, TextWriter diagnostics)
	{
		var config = new AppConfiguration();
		var integrations = config.Integrations;
		// The binder fills these existing, get-only objects. Enabled is the operator's request.
		(string Key, IntegrationSwitch Setting)[] future =
		[
			("Integrations:InfluxDB", integrations.InfluxDB)
		];

		RequireObject("Integrations");
		RequireObject("Integrations:RestApi");
		CheckBoolean("Integrations:RestApi:Enabled");
		RequireObject("Integrations:Alpaca");
		RequireObject("Integrations:Alpaca:SafetyMonitor");
		CheckBoolean("Integrations:Alpaca:SafetyMonitor:Enabled");
		RequireObject("Integrations:Alpaca:ObservingConditions");
		CheckBoolean("Integrations:Alpaca:ObservingConditions:Enabled");
		foreach (var (key, _) in future)
		{
			RequireObject(key);
			CheckBoolean($"{key}:Enabled");
		}
		CheckBoolean("Observability:Metrics:Enabled");
		CheckBoolean("Observability:Metrics:EnableDotNetRuntimeDebugMetrics");
		CheckBoolean("AmbientWeather:EnrichFromAmbientWeatherNetwork");

		try
		{
			ConfigurationSetup.LoadConfigValues(provider, config);
		}
		catch (InvalidOperationException)
		{
			// Binding exceptions may contain an unknown key, a supplied value or both.
			throw new ConfigurationProblem("Check AmbientWeather:PollingFrequencySeconds and Observability:Traces:AgentPort for unsigned 16-bit integers. " +
				"Use only documented settings under Integrations. Prometheus uses Observability:Metrics:Enabled.");
		}

		if (!IngestionRoute.IsValid(config.Api.IngestionPath) || provider.GetSection("Api:IngestionPath").GetChildren().Any())
			throw new ConfigurationProblem("Set Api:IngestionPath to a literal absolute path without query, fragment, empty or dot segments. Avoid /metrics and /swagger.");

		foreach (var (key, setting) in future)
			if (setting.Enabled)
				diagnostics.WriteLine($"ALS warning. {key} is not implemented and remains inactive. Set {key}:Enabled=false.");
		return config;

		void RequireObject(string key)
		{
			if (provider[key] != null)
				throw new ConfigurationProblem($"Use an object for {key} and set Enabled on each integration or device.");
		}

		void CheckBoolean(string key)
		{
			var section = provider.GetSection(key);
			if (section.Exists() && (!bool.TryParse(section.Value, out _) || section.GetChildren().Any()))
				throw new ConfigurationProblem($"Set {key} to true or false.");
		}
	}
}
