using Common;

namespace Api;

// Only fixed diagnostics may cross the startup exception boundary.
internal sealed class ConfigurationProblem(string diagnostic) : Exception(diagnostic);

internal static class StartupConfiguration
{
	internal static AppConfiguration Load(IConfiguration provider, TextWriter diagnostics)
	{
		var config = new AppConfiguration();
		RequireObject("Integrations:InfluxDB");
		CheckBoolean("Integrations:InfluxDB:Enabled");
		CheckBoolean("Integrations:InfluxDB:AllowInsecureHttp");
		RequireObject("Integrations");
		RequireObject("Integrations:RestApi");
		CheckBoolean("Integrations:RestApi:Enabled");
		RequireObject("Integrations:Alpaca");
		RequireObject("Integrations:Alpaca:SafetyMonitor");
		CheckBoolean("Integrations:Alpaca:SafetyMonitor:Enabled");
		RequireObject("Integrations:Alpaca:ObservingConditions");
		CheckBoolean("Integrations:Alpaca:ObservingConditions:Enabled");
		CheckBoolean("Observability:Metrics:Enabled");
		CheckBoolean("Observability:Metrics:EnableDotNetRuntimeDebugMetrics");
		CheckBoolean("Documentation:SwaggerUIEnabled");
		CheckBoolean("Documentation:OpenApiEnabled");
		foreach (var child in provider.GetSection("Documentation").GetChildren())
			if (child.Key is not ("SwaggerUIEnabled" or "OpenApiEnabled"))
				throw new ConfigurationProblem("Use only Documentation:SwaggerUIEnabled and Documentation:OpenApiEnabled.");
		CheckBoolean("Documentation:SwaggerUIEnabled");
		CheckBoolean("Documentation:OpenApiEnabled");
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
		config.Documentation = new DocumentationSettings
		{
			SwaggerUIEnabled = provider.GetValue<bool>("Documentation:SwaggerUIEnabled"),
			OpenApiEnabled = provider.GetValue<bool>("Documentation:OpenApiEnabled")
		};
		if (config.Documentation.SwaggerUIEnabled && !config.Documentation.OpenApiEnabled)
			throw new ConfigurationProblem("Documentation:SwaggerUIEnabled requires Documentation:OpenApiEnabled.");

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
