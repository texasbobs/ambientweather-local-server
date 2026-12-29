using Core.AmbientWeatherNetwork;
using NUnit.Framework;
using System.Net;

namespace UnitTests;

[NonParallelizable]
public class CredentialTests
{
	[TestCase(401)]
	[TestCase(500)]
	[TestCase(200)] // Invalid JSON in a successful response.
	public void FailedCloudCallsDoNotExposeSecretsInExceptions(int status)
	{
		var sentinel = "SyntheticSecret" + Guid.NewGuid().ToString("N");
		using var handler = new ResponseHandler(new HttpResponseMessage((HttpStatusCode)status)
		{
			Content = new StringContent(status == 200 ? sentinel : "failure")
		});
		var error = Assert.ThrowsAsync<HttpRequestException>(async () =>
		{
			using var client = new ApiClient(handler);
			await client.GetLatestFromDevicesAsync(sentinel + "User", sentinel + "App");
		});
		Assert.That(error!.InnerException, Is.Null);
		Assert.That(error.ToString().Contains(sentinel), Is.False);
	}

	[Test]
	public async Task CloudStillSendsBothKeysAndReadsDevices()
	{
		using var handler = new ResponseHandler(new HttpResponseMessage(HttpStatusCode.OK)
			{ Content = new StringContent("[{\"macAddress\":\"SYNTHETIC\"}]") });
		using var client = new ApiClient(handler);
		var devices = await client.GetLatestFromDevicesAsync("SyntheticUser", "SyntheticApp");
		Assert.That(handler.Uri!.Query, Does.Contain("apiKey=SyntheticUser"));
		Assert.That(handler.Uri.Query, Does.Contain("applicationKey=SyntheticApp"));
		Assert.That(devices.Single().MacAddress, Is.EqualTo("SYNTHETIC"));
	}

	private sealed class ResponseHandler(HttpResponseMessage response) : HttpMessageHandler
	{
		public Uri? Uri;
		protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
		{
			Uri = request.RequestUri;
			return Task.FromResult(response);
		}
	}
}
