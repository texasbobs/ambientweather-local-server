using Api;
using Common;
using Microsoft.Extensions.Configuration;
using NUnit.Framework;
using System.Net;
using UnitTests.UnitTestHelpers;

namespace UnitTests;

[NonParallelizable]
public class IntegrationConfigurationTests
{
	private const string Legacy = "/api/ambientweather/metrics";
	private const string FileSettings = """
		{
		  "Api": { "IngestionPath": "/data/report/" },
		  "Observability": { "Metrics": { "Enabled": true } }
		}
		""";

	[Test]
	public void DefaultsAreLocalOnly()
	{
		var diagnostics = new StringWriter();
		var config = StartupConfiguration.Load(new ConfigurationBuilder().Build(), diagnostics);
		Assert.That(config.Api.IngestionPath, Is.EqualTo(Legacy));
		Assert.That(config.AmbientWeatherSettings.EnrichFromAmbientWeatherNetwork, Is.False);
		Assert.That(config.Observability.Metrics.Enabled, Is.False);
		Assert.That(config.Integrations.RestApi.Enabled, Is.False);
		Assert.That(config.Integrations.Alpaca.ObservingConditions.Enabled, Is.False);
		Assert.That(config.Integrations.Alpaca.SafetyMonitor.Enabled, Is.False);
		Assert.That(config.Integrations.InfluxDB.Enabled, Is.False);
		Assert.That(diagnostics.ToString(), Is.Empty);
	}

	[TestCase("RestApi")]
	[TestCase("Alpaca:ObservingConditions")]
	[TestCase("Alpaca:SafetyMonitor")]
	[TestCase("InfluxDB")]
	public void IntegrationSwitchesAreIndependentAndOnlyFutureServicesWarn(string name)
	{
		var diagnostics = new StringWriter();
		var provider = new ConfigurationBuilder().AddInMemoryCollection().Build();
		provider[$"Integrations:{name}:Enabled"] = "true";
		var config = StartupConfiguration.Load(provider, diagnostics);
		var switches = new Dictionary<string, IntegrationSwitch>
		{
			["RestApi"] = config.Integrations.RestApi,
			["Alpaca:ObservingConditions"] = config.Integrations.Alpaca.ObservingConditions,
			["Alpaca:SafetyMonitor"] = config.Integrations.Alpaca.SafetyMonitor,
			["InfluxDB"] = config.Integrations.InfluxDB,
			["Prometheus"] = config.Observability.Metrics
		};
		Assert.That(switches.Where(p => p.Value.Enabled).Select(p => p.Key), Is.EqualTo(new[] { name }));
		if (name is "RestApi" or "Alpaca:ObservingConditions")
			Assert.That(diagnostics.ToString(), Is.Empty);
		else
			Assert.That(diagnostics.ToString(), Does.Contain($"Integrations:{name} is not implemented"));
	}

	[TestCase("")]
	[TestCase("/")]
	[TestCase("relative")]
	[TestCase("//server")]
	[TestCase("https://example.invalid/ingest")]
	[TestCase("/a//b")]
	[TestCase("/a/../b")]
	[TestCase("/a/./b")]
	[TestCase("/path?")]
	[TestCase("/path&key")]
	[TestCase("/path#fragment")]
	[TestCase("/path%2Fhidden")]
	[TestCase("/path\\x")]
	[TestCase("/path with spaces")]
	[TestCase("/{*all}")]
	[TestCase("/[controller]")]
	[TestCase("/METRICS/")]
	[TestCase("/Swagger")]
	[TestCase("/swagger/v1/swagger.json")]
	public void InvalidOrReservedRoutesFailValidationEvenWithoutMetrics(string path)
	{
		var provider = new ConfigurationBuilder().AddInMemoryCollection().Build();
		provider["Api:IngestionPath"] = path;
		var error = Assert.Throws<ConfigurationProblem>(() => StartupConfiguration.Load(provider, TextWriter.Null));
		Assert.That(error!.Message, Does.Contain("Api:IngestionPath"));
	}

	[TestCase("Api:IngestionPath", "/upload?key=PRIVATE_SENTINEL")]
	[TestCase("Integrations:RestApi:Enabled", "PRIVATE_SENTINEL")]
	[TestCase("Integrations:Alpaca:SafetyMonitor:Enabled", "PRIVATE_SENTINEL")]
	[TestCase("Observability:Metrics:Enabled", "PRIVATE_SENTINEL")]
	[TestCase("AmbientWeather:PollingFrequencySeconds", "PRIVATE_SENTINEL")]
	[TestCase("Integrations:PRIVATE_SENTINEL:Enabled", "true")]
	[TestCase("Integrations:InfluxDB", "PRIVATE_SENTINEL")]
	[TestCase("Weather:MetricIdentityLimit", "0")]
	public async Task InvalidStartupSettingsDoNotEchoValuesOrUnknownNames(string setting, string value)
	{
		await using var host = new EndpointHost(arguments: [$"--{setting}={value}"]);
		var stderr = await host.WaitForExit();
		Assert.That(host.ExitCode, Is.EqualTo(1));
		Assert.That(stderr, Does.Contain("ALS host failed").And.Contain(setting.Split(':')[0]));
		Assert.That(stderr, Does.Not.Contain("PRIVATE_SENTINEL"));
	}

	[Test]
	public async Task NoSettingsServeOnlyTheLegacyUploadWithoutScrapeOrWarnings()
	{
		await using var host = new EndpointHost();
		await host.WaitUntilReady();
		using var response = await host.Client.GetAsync(Legacy + "?tempf=64");
		Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
		foreach (var path in new[] { "/metrics", "/data/report/" })
		{
			using var absent = await host.Client.GetAsync(path);
			Assert.That(absent.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
		}
		Assert.That(await host.Stop(), Does.Not.Contain("ALS warning"));
	}

	[Test]
	public async Task ActivePrometheusAndUnavailableDevicesDoNotGateEachOther()
	{
		await using var host = new EndpointHost(FileSettings, arguments: [
			"--Integrations:Alpaca:SafetyMonitor:Enabled=true", "--Integrations:RestApi:Enabled=true"]);
		await host.WaitUntilReady();
		using var response = await host.Client.GetAsync("/data/report/?tempf=71");
		Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
		Assert.That(await host.Client.GetStringAsync("/metrics"), Does.Contain("""source="local"} 71"""));
		var errors = await host.Stop();
		Assert.That(errors, Does.Contain("SafetyMonitor").And.Not.Contain("RestApi").And.Not.Contain("ObservingConditions"));
	}

	[Test]
	public async Task DocumentedPathAndLegacyUseOneControllerAndOriginalGaugeSemantics()
	{
		await using var host = new EndpointHost(FileSettings);
		await host.WaitUntilReady();
		foreach (var path in new[] { "/data/report/", Legacy })
		{
			using var accepted = await host.Client.GetAsync(path + "?&PASSKEY=PRIVATE_SENTINEL&tempf=67&humidity=46");
			Assert.That(accepted.StatusCode, Is.EqualTo(HttpStatusCode.OK));
			Assert.That(await accepted.Content.ReadAsStringAsync(), Is.Empty);
			using var duplicate = await host.Client.GetAsync(path + "?tempf=71&request.TEMPF=72");
			Assert.That(duplicate.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
			using var invalid = await host.Client.GetAsync(path + "?tempf=PRIVATE_SENTINEL");
			Assert.That(invalid.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
			Assert.That(await invalid.Content.ReadAsStringAsync(), Does.Not.Contain("PRIVATE_SENTINEL"));
			using var post = await host.Client.PostAsync(path, null);
			Assert.That(post.StatusCode, Is.EqualTo(HttpStatusCode.MethodNotAllowed));
		}
		var scrape = await host.Client.GetStringAsync("/metrics");
		Assert.That(scrape, Does.Contain("""ambientweather_api_temperature_f{type="outdoor",macAddress="none",stationType="none",source="local"} 67"""));
		Assert.That(scrape, Does.Not.Contain("PRIVATE_SENTINEL"));
		using var recovery = await host.Client.GetAsync("/data/report/?request.tempf=68");
		Assert.That(recovery.StatusCode, Is.EqualTo(HttpStatusCode.OK));
		Assert.That(await host.Client.GetStringAsync("/metrics"), Does.Contain("""source="local"} 68"""));
	}

	[TestCase(false)]
	[TestCase(true)]
	public async Task EnvironmentOverridesFileAndCommandLineWins(bool cli)
	{
		var environment = new Dictionary<string, string>
		{
			["AmbientWeather_Api__IngestionPath"] = "/station/env",
			["AmbientWeather_Observability__Metrics__Enabled"] = "false"
		};
		await using var host = new EndpointHost(FileSettings, environment, cli ?
			["--Api:IngestionPath=/station/cmd", "--Observability:Metrics:Enabled=true"] : []);
		await host.WaitUntilReady();
		foreach (var path in new[] { "/data/report/", "/station/env", "/station/cmd", Legacy })
		{
			using var response = await host.Client.GetAsync(path + "?tempf=65");
			var enabled = path == Legacy || path == (cli ? "/station/cmd" : "/station/env");
			Assert.That(response.StatusCode, Is.EqualTo(enabled ? HttpStatusCode.OK : HttpStatusCode.NotFound), path);
		}
		using var scrape = await host.Client.GetAsync("/metrics");
		Assert.That(scrape.StatusCode, Is.EqualTo(cli ? HttpStatusCode.OK : HttpStatusCode.NotFound));
	}

	[Test]
	public async Task InactiveRequestsAndIncompleteCloudConfigurationLeaveLegacyReceiverOperational()
	{
		await using var host = new EndpointHost(arguments: [
			"--Api:IngestionPath=/API/AmbientWeather/Metrics/",
			"--AmbientWeather:EnrichFromAmbientWeatherNetwork=true",
			"--AmbientWeather:UserApiKey=PRIVATE_SENTINEL",
			"--Integrations:RestApi:Enabled=true",
			"--Integrations:Alpaca:ObservingConditions:Enabled=true",
			"--Integrations:Alpaca:SafetyMonitor:Enabled=true",
			"--Integrations:InfluxDB:Enabled=true"]);
		await host.WaitUntilReady();
		using var response = await host.Client.GetAsync(Legacy + "?&humidity=48");
		Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
		foreach (var path in new[] { "/metrics", "/api/weather", "/management/apiversions" })
		{
			using var absent = await host.Client.GetAsync(path);
			Assert.That(absent.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
		}
		var errors = await host.Stop();
		Assert.That(errors, Does.Contain("ObservingConditions is inactive"));
		foreach (var name in new[] { "Alpaca:SafetyMonitor", "InfluxDB" })
			Assert.That(errors, Does.Contain($"Integrations:{name} is not implemented"));
		Assert.That(errors, Does.Contain("AmbientWeather polling is inactive").And.Not.Contain("PRIVATE_SENTINEL"));
	}
}
