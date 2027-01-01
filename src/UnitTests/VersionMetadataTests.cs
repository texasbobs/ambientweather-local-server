using Common;
using NUnit.Framework;
using System.Reflection;
using UnitTests.UnitTestHelpers;

namespace UnitTests;

public class VersionMetadataTests
{
	[Test]
	public void AllApplicationProjectsUseTheConfiguredInformationalVersion()
	{
		var assemblies = new[]
		{
			typeof(Constants).Assembly,
			Assembly.Load("Core"),
			Assembly.Load("als"),
			typeof(VersionMetadataTests).Assembly
		};
		var versions = assemblies.Select(assembly => assembly
			.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion).ToArray();

		Assert.That(Constants.AppVersion, Is.Not.Empty);
		Assert.That(versions, Is.All.EqualTo(Constants.AppVersion));

		var expected = Environment.GetEnvironmentVariable("ALS_EXPECTED_VERSION")
			?? Environment.GetEnvironmentVariable("ALS_VERSION");
		if (expected != null)
			Assert.That(Constants.AppVersion, Is.EqualTo(expected));
	}

	[Test]
	public async Task PrometheusBuildInfoUsesTheApplicationInformationalVersion()
	{
		await using var host = new EndpointHost(arguments: ["--Observability:Metrics:Enabled=true"]);
		await host.WaitUntilReady();
		var scrape = await host.Client.GetStringAsync("/metrics");
		Assert.That(scrape, Does.Contain($"ambientweather_api_build_info{{version=\"{Constants.AppVersion}\""));
	}
}
