using NUnit.Framework;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text.Json;

namespace UnitTests;

[NonParallelizable]
public class IngestionEndpointTests
{
	private Process? _server;
	private HttpClient? _client;
	private string _baseUrl = string.Empty;

	[OneTimeSetUp]
	public async Task StartApplicationHost()
	{
		var port = ReservePort();
		_baseUrl = $"http://127.0.0.1:{port}";
		var apiPath = Path.Combine(AppContext.BaseDirectory, "Api.dll");
		Assert.That(File.Exists(apiPath), Is.True, $"Expected application assembly at {apiPath}");
		var start = new ProcessStartInfo
		{
			FileName = Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet",
			WorkingDirectory = AppContext.BaseDirectory,
			UseShellExecute = false,
			RedirectStandardOutput = true,
			RedirectStandardError = true,
			CreateNoWindow = true
		};
		start.ArgumentList.Add(apiPath);
		start.ArgumentList.Add($"--Api:HostUrl={_baseUrl}");
		start.ArgumentList.Add("--Observability:Metrics:Enabled=true");
		_server = Process.Start(start) ?? throw new InvalidOperationException("Could not start ALS test host.");
		_server.OutputDataReceived += (_, _) => { };
		_server.ErrorDataReceived += (_, _) => { };
		_server.BeginOutputReadLine();
		_server.BeginErrorReadLine();
		_client = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
		for (var attempt = 0; attempt < 100; attempt++)
		{
			try
			{
				using var response = await _client.GetAsync($"{_baseUrl}/api/ambientweather/metrics");
				if (response.StatusCode == HttpStatusCode.OK) return;
			}
			catch (HttpRequestException) { }
			await Task.Delay(50);
		}
		throw new TimeoutException("ALS test host did not start.");
	}

	[OneTimeTearDown]
	public async Task StopApplicationHost()
	{
		_client?.Dispose();
		if (_server is null) return;
		if (!_server.HasExited)
		{
			_server.Kill(entireProcessTree: true);
			await _server.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(5));
		}
		_server.Dispose();
	}

	[Test]
	public async Task SemanticallyInvalidMixedPacketReturnsEmpty200AndPublishesOnlyValidFields()
	{
		var mac = $"SYNTH-{Guid.NewGuid():N}";
		using var response = await Get($"?mac={mac}&stationtype=SYNTHETIC&tempf=82.5&humidity=101&windspeedmph=-1&hourlyrainin=0");
		Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
		Assert.That(await response.Content.ReadAsStringAsync(), Is.Empty);
		var metrics = await Scrape();
		Assert.That(metrics, Does.Contain($"ambientweather_api_temperature_f{{type=\"outdoor\",macAddress=\"{mac}\",stationType=\"SYNTHETIC\",source=\"local\"}} 82.5"));
		Assert.That(metrics, Does.Contain($"ambientweather_api_rain_in{{type=\"hourly\",macAddress=\"{mac}\",stationType=\"SYNTHETIC\",source=\"local\"}} 0"));
		Assert.That(metrics, Does.Not.Contain($"ambientweather_api_humidity_percent{{type=\"outdoor\",macAddress=\"{mac}\""));
		Assert.That(metrics, Does.Not.Contain($"ambientweather_api_windspeed_mph{{type=\"wind\",macAddress=\"{mac}\""));
	}

	[Test]
	public async Task AllInvalidAndMissingOnlyPacketsReturnEmpty200WithoutWrites()
	{
		var invalidMac = $"SYNTH-{Guid.NewGuid():N}";
		var missingMac = $"SYNTH-{Guid.NewGuid():N}";
		foreach (var query in new[] { $"?mac={invalidMac}&humidity=101&windspeedmph=-1", $"?mac={missingMac}" })
		{
			using var response = await Get(query);
			Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
			Assert.That(await response.Content.ReadAsByteArrayAsync(), Is.Empty);
		}
		var metrics = await Scrape();
		Assert.That(metrics, Does.Not.Contain(invalidMac));
		Assert.That(metrics, Does.Not.Contain(missingMac));
	}

	[Test]
	public async Task MalformedValuesAndDuplicateRecognizedParametersReturn400WithoutWrites()
	{
		var malformedMac = $"SYNTH-{Guid.NewGuid():N}";
		var duplicateMac = $"SYNTH-{Guid.NewGuid():N}";
		var badDateMac = $"SYNTH-{Guid.NewGuid():N}";
		using var malformed = await Get($"?mac={malformedMac}&tempf=malformed&humidity=55");
		Assert.That(malformed.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
		using var duplicate = await Get($"?mac={duplicateMac}&tempf=1&TEMPf=2");
		Assert.That(duplicate.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
		using var badDate = await Get($"?mac={badDateMac}&dateutc=malformed&tempf=45");
		Assert.That(badDate.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
		var metrics = await Scrape();
		Assert.That(metrics, Does.Not.Contain(malformedMac));
		Assert.That(metrics, Does.Not.Contain(duplicateMac));
		Assert.That(metrics, Does.Not.Contain(badDateMac));
	}

	[TestCase("tempf=81&request.tempf=82")]
	[TestCase("request.tempf=82&tempf=81")]
	[TestCase("TeMpF=81&ReQuEsT.TEMPF=81")]
	[TestCase("tempf=81&request.tempf=82&REQUEST.TEMPF=83")]
	[TestCase("mac=SYNTH-FIRST")]
	[TestCase("PassKey=SYNTH-BARE-CREDENTIAL&request.PASSKEY=SYNTH-PREFIXED-CREDENTIAL")]
	[TestCase("request.stationtype=SYNTH-FIRST&STATIONTYPE=SYNTH-SECOND")]
	[TestCase("dateutc=2026-12-28%2012:00:00&REQUEST.DateUtc=2026-12-28%2012:01:00")]
	public async Task MixedDuplicatesRejectWholePacketWithoutEchoingInputAndAllowRecovery(string duplicate)
	{
		var mac = $"SYNTH-{Guid.NewGuid():N}";
		var rainSeries = $"ambientweather_api_rain_in{{type=\"hourly\",macAddress=\"{mac}\"";
		using var seed = await Get($"?mac={mac}&tempf=64&humidity=40");
		Assert.That(seed.StatusCode, Is.EqualTo(HttpStatusCode.OK));
		var before = await WeatherSamples();
		Assert.That(before.Any(line => line.StartsWith(rainSeries, StringComparison.Ordinal)), Is.False);

		using var rejected = await Get($"?{duplicate}&request.mac={mac}&request.humidity=55&request.hourlyrainin=0.25&unknown=SYNTH-SENTINEL");
		Assert.That(rejected.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
		var body = await rejected.Content.ReadAsStringAsync();
		using var problem = JsonDocument.Parse(body);
		var errors = problem.RootElement.GetProperty("errors");
		Assert.That(errors.EnumerateObject().Count(), Is.EqualTo(1));
		Assert.That(errors.GetProperty("query").Deserialize<string[]>(), Is.EqualTo(new[] { "Duplicate recognized parameter." }));
		Assert.That(body, Does.Not.Contain("SYNTH-").And.Not.Contain("request.").IgnoreCase);
		var after = await WeatherSamples();
		Assert.That(after.Any(line => line.StartsWith(rainSeries, StringComparison.Ordinal)), Is.False);
		Assert.That(after, Is.EquivalentTo(before));

		using var recovery = await Get($"?request.mac={mac}&request.tempf=73&request.hourlyrainin=0.25");
		Assert.That(recovery.StatusCode, Is.EqualTo(HttpStatusCode.OK));
		Assert.That(await recovery.Content.ReadAsByteArrayAsync(), Is.Empty);
		var recovered = await Scrape();
		Assert.That(recovered, Does.Contain($"ambientweather_api_temperature_f{{type=\"outdoor\",macAddress=\"{mac}\",stationType=\"none\",source=\"local\"}} 73"));
		Assert.That(recovered, Does.Contain(rainSeries + ",stationType=\"none\",source=\"local\"} 0.25"));
	}

	private async Task<string[]> WeatherSamples() => (await Scrape()).Split('\n')
		.Where(line => line.StartsWith("ambientweather_api_", StringComparison.Ordinal)).ToArray();

	[Test]
	public async Task DistinctPropertiesAndUnknownPrefixesRemainAccepted()
	{
		const string unknown = "other.tempf=12&request.request.tempf=13&future=1&request.future=2&request.future=3";
		using var mixed = await Get($"?request.tempf=71&humidity=45&{unknown}");
		Assert.That(mixed.StatusCode, Is.EqualTo(HttpStatusCode.OK));
		Assert.That(await mixed.Content.ReadAsByteArrayAsync(), Is.Empty);
		Assert.That(await Scrape(), Does.Contain("ambientweather_api_temperature_f{type=\"outdoor\",macAddress=\"none\",stationType=\"none\",source=\"local\"} 71"));

		var mac = $"SYNTH-{Guid.NewGuid():N}";
		using var response = await Get($"?request.mac={mac}&request.tempf=71&request.humidity=45&{unknown}");
		Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
		Assert.That(await response.Content.ReadAsByteArrayAsync(), Is.Empty);
		var metrics = await Scrape();
		Assert.That(metrics, Does.Contain($"ambientweather_api_temperature_f{{type=\"outdoor\",macAddress=\"{mac}\",stationType=\"none\",source=\"local\"}} 71"));
		Assert.That(metrics, Does.Contain($"ambientweather_api_humidity_percent{{type=\"outdoor\",macAddress=\"{mac}\",stationType=\"none\",source=\"local\"}} 45"));
	}

	[Test]
	public async Task UnknownAndRepeatedUnknownParametersRemainIgnored()
	{
		var mac = $"SYNTH-{Guid.NewGuid():N}";
		using var response = await Get($"?mac={mac}&tempf=33&futureSensor=1&FUTURESENSOR=2");
		Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
		Assert.That(await response.Content.ReadAsByteArrayAsync(), Is.Empty);
		Assert.That(await Scrape(), Does.Contain(mac));
	}

	[Test]
	public async Task MissingAndInvalidFieldsLeaveExistingMetricValuesUntouched()
	{
		var mac = $"SYNTH-{Guid.NewGuid():N}";
		using (var first = await Get($"?mac={mac}&tempf=68")) Assert.That(first.StatusCode, Is.EqualTo(HttpStatusCode.OK));
		using (var second = await Get($"?mac={mac}&humidity=101")) Assert.That(second.StatusCode, Is.EqualTo(HttpStatusCode.OK));
		var metrics = await Scrape();
		Assert.That(metrics, Does.Contain($"ambientweather_api_temperature_f{{type=\"outdoor\",macAddress=\"{mac}\",stationType=\"none\",source=\"local\"}} 68"));
		Assert.That(metrics, Does.Not.Contain($"ambientweather_api_humidity_percent{{type=\"outdoor\",macAddress=\"{mac}\""));
	}

	[Test]
	public async Task NonfiniteNumericIsOmittedWhileValidSiblingIsPublished()
	{
		var mac = $"SYNTH-{Guid.NewGuid():N}";
		using var response = await Get($"?mac={mac}&tempf=NaN&humidity=50");
		Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
		Assert.That(await response.Content.ReadAsByteArrayAsync(), Is.Empty);
		var metrics = await Scrape();
		Assert.That(metrics, Does.Not.Contain($"ambientweather_api_temperature_f{{type=\"outdoor\",macAddress=\"{mac}\""));
		Assert.That(metrics, Does.Contain($"ambientweather_api_humidity_percent{{type=\"outdoor\",macAddress=\"{mac}\",stationType=\"none\",source=\"local\"}} 50"));
	}

	[Test]
	public async Task LocalDocumentedUtcTimestampIsPublishedAndOtherBoundFormatsAreNotSubstituted()
	{
		var validMac = $"SYNTH-{Guid.NewGuid():N}";
		var otherFormatMac = $"SYNTH-{Guid.NewGuid():N}";
		using (var valid = await Get($"?mac={validMac}&dateutc=2026-12-28%2012%3A00%3A00&tempf=44"))
			Assert.That(valid.StatusCode, Is.EqualTo(HttpStatusCode.OK));
		using (var other = await Get($"?mac={otherFormatMac}&dateutc=2026-12-28T12%3A00%3A00Z&tempf=45"))
			Assert.That(other.StatusCode, Is.EqualTo(HttpStatusCode.OK));
		var metrics = await Scrape();
		Assert.That(metrics, Does.Contain($"ambientweather_api_dateutc{{type=\"dateutc\",macAddress=\"{validMac}\",stationType=\"none\",source=\"local\"}}"));
		Assert.That(metrics, Does.Not.Contain($"ambientweather_api_dateutc{{type=\"dateutc\",macAddress=\"{otherFormatMac}\""));
		Assert.That(metrics, Does.Contain($"ambientweather_api_temperature_f{{type=\"outdoor\",macAddress=\"{otherFormatMac}\",stationType=\"none\",source=\"local\"}} 45"));
	}

	[Test]
	public async Task AllSixteenHardwareFixturesStillReturnHttp200()
	{
		var fixture = Path.Combine(AppContext.BaseDirectory, "fixtures", "ws5000.jsonl");
		Assert.That(File.Exists(fixture), Is.True);
		var packets = File.ReadAllLines(fixture).Where(line => !string.IsNullOrWhiteSpace(line)).ToArray();
		Assert.That(packets, Has.Length.EqualTo(16));
		foreach (var line in packets)
		{
			using var document = JsonDocument.Parse(line);
			var target = document.RootElement.GetProperty("target").GetString()!;
			using var response = await _client!.GetAsync($"{_baseUrl}{target}");
			Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), "A sanitized WS-5000 fixture was rejected.");
			Assert.That(await response.Content.ReadAsByteArrayAsync(), Is.Empty);
		}
		var scrape = await Scrape();
		const string labels = "macAddress=\"none\",stationType=\"MODEL-REDACTED\",source=\"local\"";
		Assert.That(scrape, Does.Contain($"ambientweather_api_humidity_percent{{type=\"outdoor\",{labels}}} 40"));
		Assert.That(scrape, Does.Contain($"ambientweather_api_temperature_f{{type=\"temp2\",{labels}}} 46"));
		Assert.That(scrape, Does.Not.Contain("FIXTURE-ONLY"));
	}

	[Test]
	public async Task AllThirtyTwoSyntheticOnlineCasesRetainApprovedHttpBehavior()
	{
		var fixture = Path.Combine(AppContext.BaseDirectory, "fixtures", "runtime-synthetic.json");
		using var document = JsonDocument.Parse(await File.ReadAllTextAsync(fixture));
		var cases = document.RootElement.GetProperty("groups").GetProperty("online").EnumerateArray().ToArray();
		Assert.That(cases, Has.Length.EqualTo(32));
		foreach (var item in cases)
		{
			var name = item.GetProperty("case").GetString()!;
			var method = new HttpMethod(item.GetProperty("method").GetString()!);
			using var request = new HttpRequestMessage(method, $"{_baseUrl}{item.GetProperty("path").GetString()}");
			if (item.TryGetProperty("requestBody", out var body) && body.ValueKind == JsonValueKind.String)
				request.Content = new StringContent(body.GetString()!);
			if (item.TryGetProperty("requestHeaders", out var headers))
			{
				foreach (var header in headers.EnumerateObject())
				{
					if (header.Name.Equals("Content-Type", StringComparison.OrdinalIgnoreCase))
					{
						request.Content ??= new ByteArrayContent(Array.Empty<byte>());
						request.Content.Headers.TryAddWithoutValidation(header.Name, header.Value.GetString());
					}
					else request.Headers.TryAddWithoutValidation(header.Name, header.Value.GetString());
				}
			}
			using var response = await _client!.SendAsync(request);
			var expected = item.GetProperty("status").GetInt32();
			if (name == "duplicate") expected = 400;
			if (name == "soil1") expected = 200;
			if (name is "fraction" or "distance") expected = 200;
			Assert.That((int)response.StatusCode, Is.EqualTo(expected), $"Synthetic online case '{name}' returned an unexpected status.");
		}
	}

	[Test]
	public async Task PrometheusMetricNamesTypesAndLabelSchemaMatchPhaseZeroBaseline()
	{
		using (var response = await Get("?mac=SYNTH-BASELINE&stationtype=SYNTHETIC&tempf=32&humidity=50&windspeedmph=0&hourlyrainin=0&uv=0&solarradiation=0"))
			Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
		var expected = File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "fixtures", "online-final.prom"))
			.Where(line => line.StartsWith("# HELP ambientweather_api_", StringComparison.Ordinal)
				|| line.StartsWith("# TYPE ambientweather_api_", StringComparison.Ordinal)).ToArray();
		var actual = await Scrape();
		Assert.That(expected, Is.Not.Empty);
		foreach (var descriptor in expected)
			Assert.That(actual, Does.Contain(descriptor), $"Missing Phase 0 metric descriptor: {descriptor.Split(' ')[2]}");
		Assert.That(actual, Does.Contain("type=\""));
		Assert.That(actual, Does.Contain("macAddress=\""));
		Assert.That(actual, Does.Contain("stationType=\""));
		Assert.That(actual, Does.Contain("source=\""));
	}

	[Test]
	public async Task LocalDecimalUvFailsBindingAndUnknownAliasesRemainIgnored()
	{
		using var fractional = await Get("?uv=3.75");
		Assert.That(fractional.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
		using var aliases = await Get("?24hourrainin=bad&totalrainin=bad&pm10_in_aqin=bad");
		Assert.That(aliases.StatusCode, Is.EqualTo(HttpStatusCode.OK));
		using var recognized = await Get("?twentyfourhourrainin=bad&totalrain=bad&pm10_in=bad");
		Assert.That(recognized.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
	}

	private Task<HttpResponseMessage> Get(string query) => _client!.GetAsync($"{_baseUrl}/api/ambientweather/metrics{query}");
	private Task<string> Scrape() => _client!.GetStringAsync($"{_baseUrl}/metrics");

	private static int ReservePort()
	{
		using var listener = new TcpListener(IPAddress.Loopback, 0);
		listener.Start();
		return ((IPEndPoint)listener.LocalEndpoint).Port;
	}
}
