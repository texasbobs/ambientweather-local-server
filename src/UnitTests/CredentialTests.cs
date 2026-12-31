using Core.AmbientWeatherNetwork;
using NUnit.Framework;
using System.Net;

namespace UnitTests;

[NonParallelizable]
public class CredentialTests
{
	[TestCase(401)]
	[TestCase(500)]
	[TestCase(302)] // Redirect is an unsuccessful cloud response.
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

	[Test]
	public void SinkFiltersFrameworkRequestPropertiesAndAttachedExceptions()
	{
		var sentinel = "SyntheticCredential" + Guid.NewGuid().ToString("N");
		using var output = new StringWriter();
		using var logger = new Serilog.LoggerConfiguration()
			.MinimumLevel.Verbose()
			.Filter.ByIncludingOnly(global::Common.Observe.Logging.IsSafeEvent)
			.WriteTo.Sink(new JsonSink(output))
			.CreateLogger();
		logger.Information("Credential probe control");
		var framework = logger.ForContext("SourceContext", "Microsoft.AspNetCore.Hosting.Diagnostics");
		framework.ForContext("RequestPath", sentinel).Information("Request starting {Query}", sentinel);
		logger.Error(new HttpRequestException(sentinel), "Request failed");
		Assert.That(output.ToString(), Does.Contain("Credential probe control").And.Not.Contain(sentinel));
	}

	[TestCase(false)]
	[TestCase(true)]
	public async Task CloudTransportRejectsSameOriginAndCrossOriginRedirects(bool sameOrigin)
	{
		// Exercise ApiClient's production transport factory against loopback listeners only.
		using var origin = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0);
		using var destination = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0);
		origin.Start();
		destination.Start();
		using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
		var query = "?apiKey=synthetic%2Fuser&applicationKey=synthetic%2Bapp";
		using var client = new HttpClient(ApiClient.CreateTransport()) { Timeout = TimeSpan.FromSeconds(5) };
		var pending = client.GetAsync($"http://{origin.LocalEndpoint}/devices{query}", timeout.Token);
		using var first = await origin.AcceptTcpClientAsync(timeout.Token);
		async Task<string> ReadTarget(System.Net.Sockets.TcpClient peer)
		{
			using var reader = new StreamReader(peer.GetStream(), leaveOpen: true);
			var line = await reader.ReadLineAsync(timeout.Token);
			while (await reader.ReadLineAsync(timeout.Token) is { Length: > 0 }) { }
			return line!;
		}
		Assert.That(await ReadTarget(first), Is.EqualTo($"GET /devices{query} HTTP/1.1"));
		var target = "/redirected" + query;
		var redirectTarget = sameOrigin ? origin.LocalEndpoint : destination.LocalEndpoint;
		var secondaryListener = sameOrigin ? origin : destination;
		var secondary = ObserveSecondaryRequest(secondaryListener);
		await first.GetStream().WriteAsync(System.Text.Encoding.ASCII.GetBytes(
			$"HTTP/1.1 302 Found\r\nLocation: http://{redirectTarget}{target}\r\nConnection: close\r\nContent-Length: 0\r\n\r\n"), timeout.Token);
		using var result = await pending;
		Assert.That(result.StatusCode, Is.EqualTo(HttpStatusCode.Found));
		Assert.That(await secondary, Is.Null, "A redirect must not issue a second request or forward its credential query.");

		async Task<string?> ObserveSecondaryRequest(System.Net.Sockets.TcpListener listener)
		{
			using var noRequest = new CancellationTokenSource(TimeSpan.FromMilliseconds(300));
			try
			{
				using var second = await listener.AcceptTcpClientAsync(noRequest.Token);
				return await ReadTarget(second);
			}
			catch (OperationCanceledException)
			{
				return null;
			}
		}
	}

	private sealed class JsonSink(TextWriter output) : Serilog.Core.ILogEventSink
	{
		private readonly Serilog.Formatting.Json.JsonFormatter _formatter = new(renderMessage: true);
		public void Emit(Serilog.Events.LogEvent entry) => _formatter.Format(entry, output);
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
