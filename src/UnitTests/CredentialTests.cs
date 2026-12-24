using Core.AmbientWeatherNetwork;
using Flurl.Http.Testing;
using NUnit.Framework;

namespace UnitTests;

[NonParallelizable]
public class CredentialTests
{
	[TestCase(401)]
	[TestCase(500)]
	[TestCase(200)] // Invalid JSON in a successful response.
	public void FailedCloudCallsDoNotExposeSecretsInExceptions(int status)
	{
		using var http = new HttpTest();
		var sentinel = "SyntheticSecret" + Guid.NewGuid().ToString("N");
		http.RespondWith(sentinel, status);
		var error = Assert.ThrowsAsync<HttpRequestException>(async () =>
			await new ApiClient().GetLatestFromDevicesAsync(sentinel + "User", sentinel + "App"));
		Assert.That(error!.InnerException, Is.Null);
		Assert.That(error.ToString().Contains(sentinel), Is.False);
	}

	[Test]
	public async Task CloudStillSendsBothKeysAndReadsDevices()
	{
		using var http = new HttpTest();
		http.RespondWith("[{\"macAddress\":\"SYNTHETIC\"}]");
		var devices = await new ApiClient().GetLatestFromDevicesAsync("SyntheticUser", "SyntheticApp");
		var url = http.CallLog.Single().Request.Url;
		Assert.That(url.QueryParams.FirstOrDefault("apiKey")?.ToString() == "SyntheticUser", Is.True);
		Assert.That(url.QueryParams.FirstOrDefault("applicationKey")?.ToString() == "SyntheticApp", Is.True);
		Assert.That(devices.Single().MacAddress, Is.EqualTo("SYNTHETIC"));
	}
}
