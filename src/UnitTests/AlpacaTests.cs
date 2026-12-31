using Api.Alpaca;
using Common;
using Common.Contracts;
using Core.Weather;
using NUnit.Framework;
using Microsoft.AspNetCore.Http;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using UnitTests.UnitTestHelpers;

namespace UnitTests;

[NonParallelizable]
public class AlpacaTests
{
	private const string Device = "/api/v1/observingconditions/3/";
	private const string Key = "--Integrations:Alpaca:ObservingConditions:";
	private const string Id = "718bfe75-3583-4a06-978e-938cfc8bb50d";
	private const string Upload = "/api/ambientweather/metrics";
	private static string[] Settings(int port) =>
	[
		"--Weather:Stations:0:Id=garden", "--Weather:Stations:0:SingleSenderLocal=true",
		"--Weather:Stations:0:CloudMac=PRIVATE_LOOKUP", "--Integrations:Alpaca:DiscoveryPort=" + port,
		Key + "Enabled=true", Key + "UniqueId=" + Id, Key + "Source=Local",
		Key + "StationId=garden", Key + "DeviceNumber=3", Key + "Name=Roof & garden"
	];

	private const string Monitor = "/api/v1/safetymonitor/3/";
	private const string MonitorKey = "--Integrations:Alpaca:SafetyMonitor:";

	[Test]
	public async Task ConcurrentClientsShareOneConnectionPerDeviceAndOneTransactionCounter()
	{
		await using var host = new EndpointHost(arguments: [.. Settings(FreePort()), "--Integrations:RestApi:Enabled=true",
			MonitorKey + "Enabled=true", MonitorKey + "DeviceNumber=3", MonitorKey + "UniqueId=" + Guid.NewGuid()]);
		await host.WaitUntilReady();
		var client = host.Client;
		using var second = new HttpClient { BaseAddress = client.BaseAddress };
		var devices = (await Request(client, "/management/v1/configureddevices")).GetProperty("Value");
		Assert.That(devices.GetArrayLength(), Is.EqualTo(2));
		Assert.That(devices[1].GetProperty("DeviceType").GetString(), Is.EqualTo("SafetyMonitor"));
		Assert.That(await client.GetStringAsync("/setup/v1/safetymonitor/3/setup"), Does.Contain("No lightning"));
		await Request(client, Monitor + "issafe", error: 0x407);
		Assert.That((await Request(client, Monitor + "devicestate")).GetProperty("Value").GetArrayLength(), Is.Zero);
		await Request(client, Monitor + "connect", "ClientID=1");
		var replies = await Task.WhenAll(Enumerable.Range(0, 48).Select(i => (i % 3) switch
		{
			0 => Request(second, Device + "disconnect", "ClientID=2"),
			1 => Request(client, Device + "connect", "ClientID=1"),
			_ => Request(second, Monitor + "issafe?ClientID=2")
		}));
		Assert.That(replies.Select(r => r.GetProperty("ServerTransactionID").GetUInt32()), Is.Unique);
		Assert.That(replies.Where((_, i) => i % 3 == 2).All(r => !r.GetProperty("Value").GetBoolean()), Is.True);
		await Request(client, Device + "connect", "ClientID=1");
		await Request(second, Monitor + "disconnect", "ClientID=2");
		await Request(client, Monitor + "issafe?ClientID=1", error: 0x407);
		Assert.That((await Request(client, Device + "connected")).GetProperty("Value").GetBoolean(), Is.True);
		Assert.That(await client.GetStringAsync("/api/v1/status"), Does.Contain("configuration_invalid"));
	}

	[TestCase(true)]
	[TestCase(false)]
	public async Task MonitorCannotDisplaceWeatherOrReceiver(bool duplicateGuid)
	{
		var path = duplicateGuid ? Upload : Monitor + "issafe";
		await using var host = new EndpointHost(arguments: [.. Settings(FreePort()), "--Api:IngestionPath=" + path,
			MonitorKey + "Enabled=true", MonitorKey + "DeviceNumber=3", MonitorKey + "UniqueId=" + (duplicateGuid ? Id : Guid.NewGuid().ToString())]);
		await host.WaitUntilReady();
		var registrations = await Request(host.Client, "/management/v1/configureddevices");
		Assert.That(registrations.GetProperty("Value").GetArrayLength(), Is.EqualTo(1));
		Assert.That(registrations.GetProperty("Value")[0].GetProperty("DeviceType").GetString(), Is.EqualTo("ObservingConditions"));
		Assert.That(await host.Client.GetStringAsync(path + "?humidity=50"), Is.Empty);
		Assert.That((await host.Client.GetAsync(Monitor + "name")).StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
	}

	[TestCase(false, true)]
	[TestCase(true, false)]
	public async Task LightningRequestCannotAuthorizeEvenWithAValidDevice(bool rest, bool observing)
	{
		var json = """
			{
			  "Safety": {
			    "StationId": "garden", "Source": "Local",
			    "State": {"Directory": "/PRIVATE", "InstallationId": "758452ba-9d8c-4afd-94c6-8057edb0e971", "Revision": 1},
			    "Timing": {"SilenceSeconds":60,"EvaluationGapSeconds":5,"DeliverySeconds":5,"ClockToleranceSeconds":2,
			      "RecoverySeconds":1,"ClearObservations":2,"StorageCheckSeconds":5,"StorageTimeoutSeconds":2},
			    "RequiredSensors": {"Humidity":{"MaxAgeSeconds":20}},
			    "Rules": {
			      "Humidity":{"Enabled":true,"Trip":80,"Clear":70,"MinUnsafeSeconds":2,"RecoverySeconds":1,"ClearObservations":2},
			      "Wind":{"Enabled":false},"Gust":{"Enabled":false},"Rain":{"Enabled":false},
			      "DewSpread":{"Enabled":false},"Lightning":{"Enabled":false}
			    }
			  }
			}
			""";
		await using var host = new EndpointHost(json, arguments: [.. Settings(FreePort()), Key + "Enabled=" + observing,
			MonitorKey + "Enabled=true", MonitorKey + "DeviceNumber=3", MonitorKey + "UniqueId=" + Guid.NewGuid(),
			"--Integrations:RestApi:Enabled=" + rest, "--Safety:State:Directory=" + Path.GetTempPath(),
			"--Safety:Rules:Lightning:Enabled=true"]);
		await host.WaitUntilReady();
		var client = host.Client;
		await Request(client, Monitor + "connect", "");
		Assert.That((await Request(client, Monitor + "issafe")).GetProperty("Value").GetBoolean(), Is.False);
		var registrations = (await Request(client, "/management/v1/configureddevices")).GetProperty("Value");
		Assert.That(registrations.GetArrayLength(), Is.EqualTo(observing ? 2 : 1));
		if (rest)
		{
			var status = JsonSerializer.Deserialize<JsonElement>(await client.GetStringAsync("/api/v1/status")).GetProperty("safety");
			Assert.That(status.GetProperty("isSafe").GetBoolean(), Is.False);
			Assert.That(status.GetProperty("lightningAvailable").GetBoolean(), Is.False);
			Assert.That(status.ToString(), Does.Contain("configuration_invalid").And.Not.Contain("PRIVATE"));
		}
		else Assert.That((await client.GetAsync("/api/v1/status")).StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
		Assert.That(await host.Stop(), Does.Contain("SafetyMonitor is unsafe").And.Not.Contain("PRIVATE"));
	}

	[Test]
	public async Task MonitorAlonePublishesVetoWithoutRestOrWeatherDevice()
	{
		await using var host = new EndpointHost(arguments: [MonitorKey + "Enabled=true", MonitorKey + "DeviceNumber=3",
			MonitorKey + "UniqueId=" + Id, "--Integrations:Alpaca:DiscoveryPort=" + FreePort()]);
		await host.WaitUntilReady();
		var client = host.Client;
		await Request(client, Monitor + "connected", "Connected=true");
		Assert.That((await Request(client, Monitor + "interfaceversion")).GetProperty("Value").GetInt32(), Is.EqualTo(3));
		Assert.That((await Request(client, Monitor + "driverversion")).GetProperty("Value").GetString(), Is.EqualTo(Constants.AppVersion));
		var state = (await Request(client, Monitor + "devicestate")).GetProperty("Value");
		Assert.That(state[0].GetProperty("Name").GetString(), Is.EqualTo("IsSafe"));
		Assert.That(state[0].GetProperty("Value").GetBoolean(), Is.False);
		Assert.That((await client.GetAsync(Device + "name")).StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
		Assert.That((await client.GetAsync("/api/v1/status")).StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
	}

	private static UdpClient Socket() => new(new IPEndPoint(IPAddress.Loopback, 0));
	private static int Port(UdpClient socket) => ((IPEndPoint)socket.Client.LocalEndPoint!).Port;
	private static int FreePort()
	{
		using var socket = Socket();
		return Port(socket);
	}

	private static async Task<JsonElement> Request(HttpClient client, string path, string? form = null, int error = 0)
	{
		using var response = form == null ? await client.GetAsync(path) :
			await client.PutAsync(path, new StringContent(form, Encoding.UTF8, "application/x-www-form-urlencoded"));
		Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), path);
		Assert.That(response.Headers.CacheControl?.NoStore, Is.True);
		var body = await response.Content.ReadAsStringAsync();
		Assert.That(body, Does.Not.Contain("PRIVATE"));
		var json = JsonSerializer.Deserialize<JsonElement>(body);
		Assert.That(json.GetProperty("ServerTransactionID").GetUInt32(), Is.Positive);
		Assert.That(json.GetProperty("ErrorNumber").GetInt32(), Is.EqualTo(error), path);
		Assert.That(json.GetProperty("ErrorMessage").GetString()!.Length == 0, Is.EqualTo(error == 0));
		if (error != 0) Assert.That(json.TryGetProperty("Value", out _), Is.False);
		return json;
	}

	[TestCase("http://[::]:8091", true)]
	[TestCase("http://*:8091", true)]
	[TestCase("http://localhost:8091", true)]
	[TestCase("http://[::1]:8091", false)]
	[TestCase("https://localhost:8091", false)]
	public void DiscoveryAdvertisesOnlyIpv4Http(string url, bool supported) =>
		Assert.That(Discovery.SupportsDiscovery(BindingAddress.Parse(url)), Is.EqualTo(supported));

	[TestCase("--Api:IngestionPath=/Management/apiversions")]
	[TestCase("--Integrations:Alpaca:DiscoveryPort=65536")]
	public async Task ConflictsAndInvalidPortDisableOnlyAlpaca(string argument)
	{
		await using var host = new EndpointHost(arguments: [.. Settings(FreePort()), argument]);
		await host.WaitUntilReady();
		if (argument.StartsWith("--Api"))
			Assert.That(await host.Client.GetStringAsync("/management/apiversions"), Is.Empty);
		Assert.That((await host.Client.GetAsync(Device + "name")).StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
		Assert.That(await host.Stop(), Does.Contain("ObservingConditions is inactive"));
	}

	[Test]
	public async Task DisabledHasNoHttpOrDiscovery()
	{
		var port = FreePort();
		await using var host = new EndpointHost(arguments: [.. Settings(port), Key + "Enabled=false"]);
		await host.WaitUntilReady();
		using var available = new UdpClient(new IPEndPoint(IPAddress.Loopback, port));
		foreach (var path in new[] { Device + "name", "/management/apiversions", "/setup" })
			Assert.That((await host.Client.GetAsync(path)).StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
	}

	[TestCase("Source=PRIVATE_UNKNOWN")]
	[TestCase("StationId=PRIVATE_LOOKUP")]
	[TestCase("UniqueId=PRIVATE_ID")]
	[TestCase("DeviceNumber=PRIVATE_NUMBER")]
	[TestCase("Name=")]
	public async Task InvalidBindingLeavesIngestionRunning(string invalid)
	{
		await using var host = new EndpointHost(arguments: [.. Settings(FreePort()), Key + invalid, "--Integrations:RestApi:Enabled=true"]);
		await host.WaitUntilReady();
		Assert.That((await host.Client.GetAsync(Device + "name")).StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
		Assert.That(await host.Client.GetStringAsync("/api/v1/status"), Does.Contain("invalidConfiguration").And.Not.Contain("PRIVATE"));
		Assert.That(await host.Stop(), Does.Contain("ObservingConditions is inactive").And.Not.Contain("PRIVATE"));
	}

	[Test]
	public async Task DiscoveryAndManagementUsePublishedPortAndStableIdentity()
	{
		var port = FreePort();
		await using var host = new EndpointHost(arguments: [.. Settings(port), "--Integrations:RestApi:Enabled=true"]);
		await host.WaitUntilReady();
		using var udp = Socket();
		var destination = new IPEndPoint(IPAddress.Loopback, port);
		await udp.SendAsync("alpacadiscovery2"u8.ToArray(), destination);
		await udp.SendAsync("alpacadiscovery1extra"u8.ToArray(), destination);
		using (var timeout = new CancellationTokenSource(150))
			Assert.CatchAsync<OperationCanceledException>(async () => await udp.ReceiveAsync(timeout.Token));
		await udp.SendAsync("alpacadiscovery1"u8.ToArray(), destination);
		using var limit = new CancellationTokenSource(3000);
		var packet = await udp.ReceiveAsync(limit.Token);
		var client = host.Client;
		Assert.That(JsonSerializer.Deserialize<JsonElement>(packet.Buffer).GetProperty("AlpacaPort").GetInt32(), Is.EqualTo(client.BaseAddress!.Port));
		var status = JsonSerializer.Deserialize<JsonElement>(await client.GetStringAsync("/api/v1/status"));
		Assert.That(status.GetProperty("integrations").GetProperty("observingConditions").GetProperty("state").GetString(), Is.EqualTo("active"));
		Assert.That((await Request(client, "/management/apiversions")).GetProperty("Value")[0].GetInt32(), Is.EqualTo(1));
		var description = (await Request(client, "/management/v1/description")).GetProperty("Value");
		Assert.That(description.GetProperty("Location").GetString(), Is.Not.Empty);
		Assert.That(description.GetProperty("ManufacturerVersion").GetString(), Is.EqualTo(Constants.AppVersion));
		var devices = await Request(client, "/management/v1/configureddevices?clienttransactionID=4294967295");
		Assert.That(devices.GetProperty("ClientTransactionID").GetUInt32(), Is.EqualTo(uint.MaxValue));
		var list = devices.GetProperty("Value");
		Assert.That(list.GetArrayLength(), Is.EqualTo(1));
		Assert.That(list[0].GetProperty("DeviceNumber").GetInt32(), Is.EqualTo(3));
		Assert.That(list[0].GetProperty("DeviceType").GetString(), Is.EqualTo("ObservingConditions"));
		Assert.That(list[0].GetProperty("UniqueID").GetString(), Is.EqualTo(Id));
		foreach (var path in new[] { "/setup", "/setup/v1/observingconditions/3/setup" })
			Assert.That(await client.GetStringAsync(path), Does.Contain("Roof &amp; garden").And.Not.Contain("PRIVATE"));
	}

	[Test]
	public async Task DiscoveryReopensAfterReceiveFaultAndRespondsToNewClients()
	{
		var port = (ushort)FreePort();
		var rebound = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		Socket? failed = null;
		using var service = new Discovery(port, (socket, buffer, token) =>
		{
			if (failed == null)
			{
				failed = socket;
				throw new SocketException((int)SocketError.TimedOut);
			}
			if (!ReferenceEquals(failed, socket)) rebound.TrySetResult();
			return socket.ReceiveMessageFromAsync(buffer, SocketFlags.None, new IPEndPoint(IPAddress.Any, 0), token);
		});
		using var timeout = new CancellationTokenSource(6000);
		await service.StartAsync(timeout.Token);
		service.StartListening(["http://127.0.0.1:9123"]);
		await rebound.Task.WaitAsync(timeout.Token);
		Assert.That(service.State, Is.EqualTo("active"));
		using var client = Socket();
		await client.SendAsync("alpacadiscovery1"u8.ToArray(), new IPEndPoint(IPAddress.Loopback, port));
		var packet = await client.ReceiveAsync(timeout.Token);
		Assert.That(JsonSerializer.Deserialize<JsonElement>(packet.Buffer).GetProperty("AlpacaPort").GetInt32(), Is.EqualTo(9123));
		await service.StopAsync(timeout.Token);
	}

	[Test]
	public async Task CancellationDuringActiveFormReadDoesNotDispatchOrWrite()
	{
		using var abort = new CancellationTokenSource();
		var pipe = new System.IO.Pipelines.Pipe(new(pauseWriterThreshold: 1, resumeWriterThreshold: 1));
		await using var body = pipe.Reader.AsStream();
		var consumed = pipe.Writer.WriteAsync("Connected=t"u8.ToArray()).AsTask();
		Assert.That(consumed.IsCompleted, Is.False);
		var http = new DefaultHttpContext { RequestAborted = abort.Token };
		http.Request.Method = "PUT";
		http.Request.Path = "/api/v1/safetymonitor/0/connected";
		http.Request.ContentType = "application/x-www-form-urlencoded";
		http.Request.ContentLength = "Connected=true".Length;
		http.Request.Body = body;
		var invoked = false;
		var protocol = new AlpacaProtocol([new(new("Device", "SafetyMonitor", 0, Guid.NewGuid()),
			(_, _, _) => { invoked = true; return new(); })]);
		var request = protocol.Handle(http);
		// A partial form is already buffered. ReadFormAsync must consume it
		// and wait for the remainder without running the device command.
		await consumed.WaitAsync(TimeSpan.FromSeconds(3));
		Assert.That(request.IsCompleted, Is.False);
		abort.Cancel();
		Assert.CatchAsync<OperationCanceledException>(async () => await request.WaitAsync(TimeSpan.FromSeconds(3)));
		await pipe.Writer.CompleteAsync();
		Assert.That(invoked, Is.False);
		Assert.That(http.Response.HasStarted, Is.False);
	}

	[Test]
	public async Task CancelledRequestsDoNotMutateOrReturnDriverErrors()
	{
		var http = new DefaultHttpContext();
		http.Request.Path = "/api/v1/safetymonitor/0/connect";
		http.Request.Method = "PUT";
		http.Request.ContentLength = 0;
		http.RequestAborted = new CancellationToken(true);
		var protocol = new AlpacaProtocol([new(new("Device", "SafetyMonitor", 0, Guid.NewGuid()),
			(_, _, _) => throw new InvalidOperationException())]);
		try
		{
			await protocol.Handle(http);
			Assert.Fail("An aborted request cannot return a response.");
		}
		catch (OperationCanceledException) { }
		Assert.That(http.Response.HasStarted, Is.False);
	}

	[Test]
	public async Task DiscoveryBindFailureIsIsolated()
	{
		using var busy = new UdpClient();
		busy.ExclusiveAddressUse = true;
		busy.Client.Bind(new IPEndPoint(IPAddress.Loopback, 0));
		await using var host = new EndpointHost(arguments: [.. Settings(Port(busy)), "--Integrations:RestApi:Enabled=true"]);
		await host.WaitUntilReady();
		await Request(host.Client, Device + "name");
		Assert.That(await host.Client.GetStringAsync("/api/v1/status"), Does.Contain("discoveryFailed"));
		var destination = new IPEndPoint(IPAddress.Loopback, Port(busy));
		busy.Dispose();
		using var client = Socket();
		using var limit = new CancellationTokenSource(5000);
		while ((await host.Client.GetStringAsync("/api/v1/status", limit.Token)).Contains("discoveryFailed"))
			await Task.Delay(50, limit.Token);
		await client.SendAsync("alpacadiscovery1"u8.ToArray(), destination);
		var reply = await client.ReceiveAsync(limit.Token);
		Assert.That(JsonSerializer.Deserialize<JsonElement>(reply.Buffer).GetProperty("AlpacaPort").GetInt32(),
			Is.EqualTo(host.Client.BaseAddress!.Port));
		Assert.That(await host.Stop(), Does.Contain("DiscoveryPort"));
	}

	[Test]
	public async Task ExplicitCloudBindingDoesNotFallBackToLocalOrEnablePolling()
	{
		await using var host = new EndpointHost(arguments: [.. Settings(FreePort()), Key + "Source=Cloud",
			"--Integrations:RestApi:Enabled=true"]);
		await host.WaitUntilReady();
		var client = host.Client;
		var date = Uri.EscapeDataString(DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture));
		await client.GetStringAsync($"{Upload}?dateutc={date}&tempf=32");
		await Request(client, Device + "connect", "");
		await Request(client, Device + "temperature", error: 0x500);
		await Request(client, Device + "rainrate", error: 0x500);
		var status = JsonSerializer.Deserialize<JsonElement>(await client.GetStringAsync("/api/v1/status"));
		Assert.That(status.GetProperty("integrations").GetProperty("ambientWeather").GetProperty("state").GetString(), Is.EqualTo("disabled"));
	}

	[Test]
	public async Task WrongSourceBindingIsRejected()
	{
		await using var host = new EndpointHost(arguments: [.. Settings(FreePort()), "--Weather:Stations:0:SingleSenderLocal=false"]);
		await host.WaitUntilReady();
		Assert.That((await host.Client.GetAsync(Device + "name")).StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
		Assert.That(await host.Stop(), Does.Contain("StationId and Source").And.Not.Contain("PRIVATE"));
	}

	[Test]
	public async Task CommonInterfaceAndTransactionsWithoutRest()
	{
		await using var host = new EndpointHost(arguments: Settings(FreePort()));
		await host.WaitUntilReady();
		var client = host.Client;
		Assert.That((await client.GetAsync("/api/v1/status")).StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
		await Request(client, Device + "temperature", error: 0x407);
		await Request(client, Device + "sensordescription?sensorname=TeMpeRaTuRe");
		var connect = await Request(client, Device + "connected", "Connected=TrUe&ClientID=1&ClientTransactionID=12");
		Assert.That(connect.GetProperty("ClientTransactionID").GetInt32(), Is.EqualTo(12));
		Assert.That(connect.TryGetProperty("Value", out _), Is.False);
		Assert.That((await Request(client, Device + "connected")).GetProperty("Value").GetBoolean(), Is.True);
		Assert.That((await Request(client, Device + "connecting")).GetProperty("Value").GetBoolean(), Is.False);
		Assert.That((await Request(client, Device + "interfaceversion")).GetProperty("Value").GetInt32(), Is.EqualTo(2));
		Assert.That((await Request(client, Device + "driverversion")).GetProperty("Value").GetString(), Is.EqualTo(Constants.AppVersion));
		Assert.That((await Request(client, Device + "supportedactions")).GetProperty("Value").GetArrayLength(), Is.Zero);
		foreach (var member in new[] { "name", "description", "driverinfo", "driverversion" })
			Assert.That((await Request(client, Device + member)).GetProperty("Value").GetString(), Is.Not.Empty);
		await Request(client, Device + "action", "Action=PRIVATE&Parameters=", 0x400);
		foreach (var command in new[] { "commandblind", "commandbool", "commandstring" })
			await Request(client, Device + command, "Command=PRIVATE&Raw=false", 0x400);
		await Request(client, Device + "refresh", "", 0x400);
		await Request(client, Device + "averageperiod", "AveragePeriod=0.0");
		foreach (var period in new[] { "-1", "0.1", "3" })
			await Request(client, Device + "averageperiod", "AveragePeriod=" + period, 0x401);
		Assert.That((await Request(client, Device + "averageperiod")).GetProperty("Value").GetDouble(), Is.Zero);
		await Request(client, Device + "disconnect", "");
		Assert.That((await Request(client, Device + "connected")).GetProperty("Value").GetBoolean(), Is.False);
		await Request(client, Device + "connect", "");
		await Request(client, Device + "temperature", error: 0x500);
		var date = Uri.EscapeDataString(DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture));
		await client.GetStringAsync($"{Upload}?dateutc={date}&tempf=32&PASSKEY=PRIVATE");
		var replies = await Task.WhenAll(Enumerable.Range(0, 24).Select(i => Request(client, Device + $"temperature?CLIENTTRANSACTIONID={i+1}")));
		Assert.That(replies.Select(r => r.GetProperty("Value").GetDouble()), Is.All.Zero);
		Assert.That(replies.Select(r => r.GetProperty("ServerTransactionID").GetUInt32()), Is.Unique);
		Assert.That(replies.Select(r => r.GetProperty("ClientTransactionID").GetInt32()), Is.EqualTo(Enumerable.Range(1, 24)));
		foreach (var path in new[] { "Temperature", "temperature?ClientID=-1", "name?ClientTransactionID=4294967296",
			"name?ClientID=1&clientid=2", "unknown", "sensordescription", "../4/name" })
			Assert.That((await client.GetAsync(Device + path)).StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), path);
		foreach (var form in new[] { "averageperiod=0", "AveragePeriod=PRIVATE", "AveragePeriod=1,5" })
		{
			using var bad = await client.PutAsync(Device + "averageperiod", new StringContent(form, Encoding.UTF8, "application/x-www-form-urlencoded"));
			Assert.That(bad.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
			Assert.That(await bad.Content.ReadAsStringAsync(), Does.Not.Contain("PRIVATE"));
		}
		Assert.That(await host.Stop(), Does.Not.Contain("PRIVATE"));
	}
}
