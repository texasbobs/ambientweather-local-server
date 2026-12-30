using Api.Influx;
using Common;
using Common.Contracts;
using Core.Weather;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;
using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using System.Text.RegularExpressions;
using UnitTests.UnitTestHelpers;
using Local = Common.Contracts.AmbientWeatherMetricsPostRequest;

namespace UnitTests;

public sealed class InfluxTests
{
	private readonly WeatherOptions _options = new()
	{
		Stations = [new() { Id = "a b,c=d", SingleSenderLocal = true, CloudMac = "cloud" }],
		Local = new() { Families = { ["Humidity"] = 10 } }
	};
	private readonly WeatherClock _clock = new();
	private WeatherPolicy Policy => new(_options, 60);
	private DirectoryInfo _directory = null!;
	private InfluxSettings _settings = null!;
	private const string Sentinel = "SYNTHETIC_SENTINEL";

	[SetUp]
	public void Setup()
	{
		_directory = Directory.CreateTempSubdirectory();
		_settings = new()
		{
			Enabled = true, Endpoint = "https://example.invalid", Org = "A & B", Bucket = "test/weather",
			TokenFile = Path.Combine(_directory.FullName, "token")
		};
		File.WriteAllText(_settings.TokenFile, Sentinel + "\n");
		if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(_settings.TokenFile, UnixFileMode.UserRead);
	}

	[TearDown]
	public void Cleanup()
	{
		File.SetAttributes(_settings.TokenFile!, FileAttributes.Normal);
		_directory.Delete(true);
	}

	[Test, SetCulture("fr-FR")]
	public void OnlyFreshChangesFromThisReceipt()
	{
		var store = new WeatherStore(_options, _clock);
		string? Line(Local dto, string? date)
		{
			var commit = store.Ingest(store.Prepare(dto, date)).Commit;
			return commit == null ? null : LineProtocol.Encode(commit, Policy);
		}
		const string prefix = @"als_weather_v1,source=local,station=a\ b\,c\=d ";
		var date = _clock.Date(-10);
		var ms = _clock.Now.AddSeconds(-10).ToUnixTimeMilliseconds();
		var first = new Local { TempF = 32, Humidity = 40, DailyRainIn = 1, UV = -1, Lightning_Day = 3, WindGustMph_Interval = 1 };
		Assert.That(Line(first, date), Is.EqualTo(prefix + $"outdoor_temperature_c=0,rain_daily_mm=25.4 {ms}"));
		Assert.That(Line(first, date), Is.Null);
		Assert.That(Line(new() { TempF = 34, WindDir = 1 }, date), Is.EqualTo(prefix + $"wind_direction_deg=1 {ms}"));
		Assert.That(Line(new() { WindDir = 2 }, _clock.Date(-11)), Is.Null);
		Assert.That(Line(new() { WindDir = 2 }, null), Is.Null);
		Assert.That(Line(new() { WindDir = 2 }, _clock.Date(1)), Is.Null);
		Assert.That(Line(new() { Humidity = 101 }, _clock.Date()), Is.Null);
		var cloud = store.Ingest(store.Prepare(_clock.Cloud(-123))).Commit!;
		Assert.That(LineProtocol.Encode(cloud, Policy), Is.EqualTo(
			@"als_weather_v1,source=cloud,station=a\ b\,c\=d humidity_pct=55,rain_hourly_rate_mm_h=25.4 " +
			(_clock.Now.ToUnixTimeMilliseconds() - 123)));
		Assert.That(LineProtocol.Encode(cloud, new(new(), 60)), Is.Null);
		Assert.That(LineProtocol.Encode(cloud with { Stamp = cloud.Stamp with { ReceiptSequence = -1 } }, Policy), Is.Null);
	}

	[Test]
	public void SchemaHasUniqueNumericFields()
	{
		var keys = Fields.For(Source.Local).Union(Fields.For(Source.Cloud)).Where(k =>
			k.Family is not (Family.Lightning or Family.Battery or Family.Leak or Family.Relay) &&
			k != Fields.WindGustMph_Interval);
		Assert.That(LineProtocol.Names.Keys, Is.EquivalentTo(keys));
		Assert.That(LineProtocol.Names.Values, Is.Unique);
		Assert.That(LineProtocol.Names.Count, Is.EqualTo(104));
	}

	[TestCase("http://example.invalid")]
	[TestCase("https://user@example.invalid")]
	[TestCase("https://example.invalid/path")]
	[TestCase("https://example.invalid/path/..")]
	[TestCase("https://example.invalid?token=bad")]
	[TestCase("https://example.invalid#fragment")]
	[TestCase("ftp://example.invalid")]
	public void RejectUnsafeOrigin(string origin)
	{
		_settings.Endpoint = origin;
		Assert.Throws<ArgumentException>(() => new InfluxWriter(_settings, Policy, _clock, () => throw new Exception()));
	}

	[Test]
	public void DisabledOrUnboundHasNoServices()
	{
		var services = new ServiceCollection();
		var config = new AppConfiguration();
		var settings = config.Integrations.InfluxDB;
		settings.Endpoint = _settings.Endpoint;
		settings.Org = _settings.Org;
		settings.Bucket = _settings.Bucket;
		settings.TokenFile = _settings.TokenFile;
		Assert.That(InfluxWriter.Register(services, config, _options), Is.Null);
		settings.Enabled = true;
		Assert.That(InfluxWriter.Register(services, config, new()), Is.Null);
		Assert.That(services, Is.Empty);
	}

	private sealed class Handler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send) : HttpMessageHandler
	{
		protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) => send(request, ct);
	}

	private sealed class FastClock : TimeProvider
	{
		internal readonly System.Collections.Concurrent.ConcurrentQueue<double> Delays = new();
		public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
		{
			Delays.Enqueue(dueTime.TotalSeconds);
			return System.CreateTimer(callback, state, dueTime > TimeSpan.Zero ? TimeSpan.FromMilliseconds(50) : dueTime, period);
		}
	}

	[Test]
	public async Task TimeoutLostAcknowledgmentAndRetryAfterAreBounded()
	{
		var clock = new FastClock();
		var calls = 0;
		using var writer = new InfluxWriter(_settings, Policy, clock, () => new Handler(async (_, ct) =>
		{
			switch (++calls)
			{
				case 1:
					await Task.Delay(Timeout.Infinite, ct);
					throw new Exception();
				case 2:
					var response = new HttpResponseMessage(HttpStatusCode.TooManyRequests);
					response.Headers.RetryAfter = new(TimeSpan.FromHours(1));
					return response;
				case 3: throw new HttpRequestException(HttpRequestError.ConnectionError, Sentinel);
				default: return new(HttpStatusCode.NoContent);
			}
		}));
		Fill(writer, 64);
		await writer.StartAsync(default);
		Assert.That(() => writer.State, Is.EqualTo("active").After(3000, 10));
		await writer.StopAsync(default);
		Assert.That(clock.Delays, Does.Contain(60d).And.Contain(30d).And.Contain(5d));
		Assert.That(writer.Attempts, Is.EqualTo(4));
		Assert.That(writer.Retries, Is.EqualTo(2));
		Assert.That(writer.Uncertain, Is.EqualTo(2));
		Assert.That(writer.Dropped, Is.EqualTo(32));
		Assert.That(writer.Accepted, Is.EqualTo(1));
	}

	private void Fill(InfluxWriter writer, int count)
	{
		var store = new WeatherStore(_options, _clock);
		for (var i = 0; i < count; i++)
		{
			_clock.Advance(1);
			writer.Offer(store.Ingest(store.Prepare(new Local { TempF = 50 }, _clock.Date())).Commit!);
		}
	}

	[TestCase("bad\nheader")]
	[TestCase("")]
	[TestCase("oversized")]
	[TestCase("public")]
	public async Task RefuseUnsafeCredential(string content)
	{
		var path = _settings.TokenFile!;
		File.SetAttributes(path, FileAttributes.Normal);
		File.WriteAllText(path, content == "oversized" ? new string('a', 4097) : content);
		if (!OperatingSystem.IsWindows())
			File.SetUnixFileMode(path, UnixFileMode.UserRead | (content == "public" ? UnixFileMode.OtherRead : 0));
		else if (content == "public") File.WriteAllText(path, "");
		using var writer = new InfluxWriter(_settings, Policy, _clock, () => new Handler((_, _) => throw new Exception()));
		await writer.StartAsync(default);
		await writer.ExecuteTask!.WaitAsync(TimeSpan.FromSeconds(3));
		Assert.That(writer.State, Is.EqualTo("invalidConfiguration"));
		Assert.That(writer.Attempts, Is.Zero);
	}

	[TestCase(401)]
	[TestCase(403)]
	[TestCase(422)]
	[TestCase(307)]
	[TestCase(-1)]
	[TestCase(-2)]
	public async Task PermanentFailuresAndWorkerFaultsAreContained(int code)
	{
		using var writer = new InfluxWriter(_settings, Policy, _clock, () => new Handler((_, _) => code switch
		{
			-1 => throw new HttpRequestException(HttpRequestError.SecureConnectionError, Sentinel),
			-2 => throw new InvalidOperationException(Sentinel),
			_ => Task.FromResult(new HttpResponseMessage((HttpStatusCode)code) { Content = new StringContent(Sentinel) })
		}));
		Fill(writer, 32);
		await writer.StartAsync(default);
		Assert.That(() => writer.State, Is.EqualTo("degraded").After(3000, 10));
		await writer.StopAsync(default);
		Assert.That(writer.Attempts, Is.EqualTo(1));
		Assert.That(writer.Uncertain, Is.EqualTo(code == 422 ? 1 : 0));
		Assert.That(writer.Dropped, Is.EqualTo(32));
	}

	[TestCase(429)]
	[TestCase(408)]
	[TestCase(503)]
	[TestCase(0)]
	public async Task RetriesReusePayloadAndRecover(int code)
	{
		var bodies = new List<string>();
		string? url = null;
		bool authenticated = false;
		using var writer = new InfluxWriter(_settings, Policy, _clock, () => new Handler(async (request, ct) =>
		{
			bodies.Add(await request.Content!.ReadAsStringAsync(ct));
			url = request.RequestUri!.AbsoluteUri;
			authenticated = request.Headers.Authorization?.ToString() == "Token " + Sentinel;
			if (bodies.Count > 1) return new(HttpStatusCode.NoContent);
			if (code == 0) throw new HttpRequestException(Sentinel);
			return new((HttpStatusCode)code);
		}));
		Fill(writer, 32);
		await writer.StartAsync(default);
		Assert.That(() => writer.State, Is.EqualTo("active").After(5000, 10));
		await writer.StopAsync(default);
		Assert.That(url, Is.EqualTo("https://example.invalid/api/v2/write?org=A%20%26%20B&bucket=test%2Fweather&precision=ms"));
		Assert.That(authenticated, Is.True);
		Assert.That(bodies, Has.Count.EqualTo(2));
		Assert.That(bodies[0], Is.EqualTo(bodies[1]).And.Not.Contain(Sentinel));
		Assert.That(bodies[0].Split('\n'), Has.Length.EqualTo(32));
		Assert.That(writer.Retries, Is.EqualTo(1));
	}

	[Test]
	public async Task ShutdownInterruptsBlockedTransportAndCountsEvictions()
	{
		var blocked = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		using var writer = new InfluxWriter(_settings, Policy, _clock, () => new Handler(async (_, ct) =>
		{
			blocked.SetResult();
			await Task.Delay(Timeout.Infinite, ct);
			throw new Exception();
		}));
		await writer.StartAsync(default);
		Fill(writer, 32);
		await blocked.Task.WaitAsync(TimeSpan.FromSeconds(3));
		Fill(writer, 400);
		Assert.That(writer.Depth, Is.EqualTo(256));
		Assert.That(writer.Dropped, Is.EqualTo(144));
		await writer.StopAsync(default).WaitAsync(TimeSpan.FromSeconds(2));
		Assert.That(writer.Dropped, Is.EqualTo(432));
	}

	[Test]
	public async Task RealHostUsesOverridesAndRebasedFixtureWithoutLeakingCredentials()
	{
		using var socket = new TcpListener(IPAddress.Loopback, 0);
		socket.Start();
		var port = ((IPEndPoint)socket.LocalEndpoint).Port;
		await using var host = new EndpointHost("""{"Integrations":{"InfluxDB":{"Enabled":true,"Org":"wrong","Bucket":"wrong"}}}""",
			new() { ["AmbientWeather_Integrations__InfluxDB__Bucket"] = "example-bucket", ["AmbientWeather_Integrations__InfluxDB__Org"] = "override" },
			"--Integrations:InfluxDB:Org=example-org", $"--Integrations:InfluxDB:Endpoint=http://127.0.0.1:{port}",
			"--Integrations:InfluxDB:AllowInsecureHttp=true", $"--Integrations:InfluxDB:TokenFile={_settings.TokenFile}",
			"--Weather:Stations:0:Id=fixture", "--Weather:Stations:0:SingleSenderLocal=true",
			"--Integrations:RestApi:Enabled=true", "--Observability:Metrics:Enabled=true");
		await host.WaitUntilReady();
		var row = File.ReadLines(Path.Combine(AppContext.BaseDirectory, "fixtures", "ws5000.jsonl")).First();
		using var doc = JsonDocument.Parse(row);
		var now = DateTimeOffset.UtcNow.AddSeconds(-2);
		var target = Regex.Replace(doc.RootElement.GetProperty("target").GetString()!, "dateutc=[^&]+",
			now.ToString("'dateutc='yyyy-MM-dd'+'HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture));
		using var upload = await host.Client.GetAsync(target);
		Assert.That(upload.StatusCode, Is.EqualTo(HttpStatusCode.OK));
		using var connection = await socket.AcceptTcpClientAsync().WaitAsync(TimeSpan.FromSeconds(10));
		using var stream = connection.GetStream();
		using var reader = new StreamReader(stream);
		Assert.That(await reader.ReadLineAsync(), Is.EqualTo("POST /api/v2/write?org=example-org&bucket=example-bucket&precision=ms HTTP/1.1"));
		int size = 0;
		while (await reader.ReadLineAsync() is { Length: > 0 } header)
			if (header.StartsWith("Content-Length: ")) size = int.Parse(header[16..]);
		var chars = new char[size];
		await reader.ReadBlockAsync(chars.AsMemory());
		var line = new string(chars);
		Assert.That(line, Does.StartWith("als_weather_v1,source=local,station=fixture ").And.Contain("humidity_pct=38")
			.And.Contain("outdoor_temperature_c=6.388888888888889").And.Not.Contain("FIXTURE").And.Not.Contain("lightning")
			.And.EndWith(" " + now.ToUnixTimeSeconds() * 1000));
		await stream.WriteAsync("HTTP/1.1 401 Unauthorized\r\nContent-Length: 18\r\n\r\nSYNTHETIC_SENTINEL"u8.ToArray());
		string status = "";
		for (int i = 0; i < 50 && !status.Contains("degraded"); i++)
		{
			await Task.Delay(20);
			status = await host.Client.GetStringAsync("/api/v1/status");
		}
		Assert.That(status, Does.Contain("degraded"));
		var scrape = await host.Client.GetStringAsync("/metrics");
		Assert.That(status + scrape + await host.Stop(), Does.Not.Contain(Sentinel).And.Not.Contain(_settings.TokenFile));
	}
}

public sealed partial class SafetyTests
{
	[TestCase("off")]
	[TestCase("saturated")]
	[TestCase("throw")]
	public async Task DeliveryCannotChangeHoldsOrRecovery(string mode)
	{
		Clear();
		using var writer = new InfluxWriter(new()
		{
			Endpoint = "https://example.invalid", Org = "test", Bucket = "test", TokenFile = FileName
		}, new(_weather, 60), _clock, () => throw new Exception());
		var pipeline = new WeatherPipeline(_store, [], mode switch
		{
			"saturated" => writer.Offer,
			"throw" => _ => throw new Exception(),
			_ => null
		});
		async Task<Core.Safety.Decision> Observe(short humidity)
		{
			_clock.Advance(1);
			await pipeline.ProcessAsync(new Local { Humidity = humidity }, _clock.Date(), default);
			_worker.Step(_disk!);
			return _worker.Read();
		}
		for (var i = 0; i < 260; i++) Assert.That((await Observe(50)).IsSafe, Is.True);
		Reason(await Observe(90), "humidity_high");
		Reason(await Observe(60), "minimum_hold");
		Reason(await Observe(60), "minimum_hold");
		Assert.That((await Observe(60)).IsSafe, Is.False);
		Reason(await Observe(60), "recovering");
		Assert.That((await Observe(60)).IsSafe, Is.True);
		if (mode == "saturated") Assert.That(writer.Dropped, Is.EqualTo(10));
	}
}
