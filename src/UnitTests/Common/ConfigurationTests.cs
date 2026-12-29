using Common;
using Core.Settings;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using NUnit.Framework;

namespace UnitTests.Common;
public class ConfigurationTests
{
	[Test]
	public async Task FileSettingsReturnTheCachedConfigurationUntilEvicted()
	{
		using var cache = new MemoryCache(new MemoryCacheOptions());
		var config = new ConfigurationBuilder().AddInMemoryCollection().Build();
		config["AmbientWeather:PollingFrequencySeconds"] = "45";
		var service = new FileBasedSettingsService(config, cache);

		var first = await service.GetSettingsAsync();
		Assert.That(first.AmbientWeatherSettings.PollingFrequencySeconds, Is.EqualTo(45));
		config["AmbientWeather:PollingFrequencySeconds"] = "90";
		Assert.That(await service.GetSettingsAsync(), Is.SameAs(first));

		cache.Clear();
		var refreshed = await service.GetSettingsAsync();
		Assert.That(refreshed.AmbientWeatherSettings.PollingFrequencySeconds, Is.EqualTo(90));
	}

	[Test]
	public void DefaultConfigInit_App_ShouldHaveDefaulValues()
	{
		var config = new AppConfiguration();

		Assert.That(config.AmbientWeatherSettings, Is.Not.Null);
		Assert.That(config.Api, Is.Not.Null);
		Assert.That(config.Developer, Is.Not.Null);
		Assert.That(config.Observability, Is.Not.Null);
	}

	[Test]
	public void DefaultConfigInit_ApiSettings_ShouldHaveDefaulValues()
	{
		var config = new ApiSettings();

		Assert.That(config.HostUrl, Is.EqualTo("http://*:8080"));
	}

	[Test]
	public void DefaultConfigInit_AmbientWeatherSettings_ShouldHaveDefaulValues()
	{
		var config = new AmbientWeatherSettings();

		Assert.That(config.EnrichFromAmbientWeatherNetwork, Is.False);
		Assert.That(config.UserApiKey, Is.Null);
		Assert.That(config.ApplicationKey, Is.Null);
		Assert.That(config.PollingFrequencySeconds, Is.EqualTo(60));
	}

	[Test]
	public void DefaultConfigInit_Observability_Metrics_ShouldHaveDefaulValues()
	{
		var config = new AppConfiguration();

		Assert.That(config.Observability, Is.Not.Null);
		Assert.That(config.Observability.Metrics, Is.Not.Null);
		Assert.That(config.Observability.Metrics.Enabled, Is.False);
	}

	[Test]
	public void DefaultConfigInit_Observability_Traces_ShouldHaveDefaulValues()
	{
		var config = new AppConfiguration();

		Assert.That(config.Observability, Is.Not.Null);
		Assert.That(config.Observability.Traces, Is.Not.Null);
		Assert.That(config.Observability.Traces.AgentHost, Is.EqualTo("http://localhost"));
		Assert.That(config.Observability.Traces.AgentPort, Is.Null);
	}

	[Test]
	public void DefaultConfigInit_Developer_ShouldHaveDefaulValues()
	{
		var config = new AppConfiguration();

		Assert.That(config.Developer, Is.Not.Null);
	}

	[TestCase(false, (ushort)0, null, null, ExpectedResult = true)]
	[TestCase(true, (ushort)0, null, null, ExpectedResult = false)]
	[TestCase(true, (ushort)10, "key", "key", ExpectedResult = true)]

	[TestCase(true, (ushort)10, null, "key", ExpectedResult = false)]
	[TestCase(true, (ushort)10, "", "key", ExpectedResult = false)]
	[TestCase(true, (ushort)10, " ", "key", ExpectedResult = false)]

	[TestCase(true, (ushort)10, "key", null, ExpectedResult = false)]
	[TestCase(true, (ushort)10, "key", "", ExpectedResult = false)]
	[TestCase(true, (ushort)10, "key", " ", ExpectedResult = false)]

	[TestCase(true, (ushort)0, "key", "key", ExpectedResult = false)]
	public bool AmbientWeatherSettings_IsValid(bool isEnabled, ushort seconds, string apiKey, string applicationKey)
	{
		var settings = new AmbientWeatherSettings()
		{
			EnrichFromAmbientWeatherNetwork = isEnabled,
			UserApiKey = apiKey,
			ApplicationKey = applicationKey,
			PollingFrequencySeconds = seconds
		};

		return settings.IsValid();
	}
}
