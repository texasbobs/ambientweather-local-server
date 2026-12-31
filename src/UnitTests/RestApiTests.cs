using Api.Rest;
using Common;
using Common.Contracts;
using Core.AmbientWeatherNetwork.Dto;
using Core.Weather;
using Microsoft.AspNetCore.Http.HttpResults;
using NUnit.Framework;
using System.Collections.Immutable;
using System.Globalization;
using System.Text.Json;
using UnitTests.UnitTestHelpers;
using Local = Common.Contracts.AmbientWeatherMetricsPostRequest;

namespace UnitTests;

[NonParallelizable]
public class RestApiTests
{
	private const string Enable = "--Integrations:RestApi:Enabled=true";
	private const string Status = "/api/v1/status";
	private const string Stations = "/api/v1/weather/stations";
	private const string Site = Stations + "/garden";
	private const string Upload = "/api/ambientweather/metrics";
	private const string LocalSource = "?source=local";

	private static async Task<JsonElement> Get(HttpClient client, string path, int status = 200)
	{
		using var response = await client.GetAsync(path);
		Assert.That((int)response.StatusCode, Is.EqualTo(status));
		Assert.That(response.Headers.CacheControl?.NoStore, Is.True);
		Assert.That(response.Content.Headers.ContentType?.MediaType, Is.EqualTo("application/json"));
		var text = await response.Content.ReadAsStringAsync();
		Assert.That(text, Does.Not.Contain("SENTINEL").IgnoreCase.And.Not.Contain("passkey").IgnoreCase);
		Assert.That(text, Does.Not.Contain("receivedTicks").And.Not.Contain("receiptSequence"));
		return JsonSerializer.Deserialize<JsonElement>(text);
	}

	[Test]
	public async Task ReportedAndCalculatedDewRemainSeparateWithDisabledMonitor()
	{
		await using var host = new EndpointHost(arguments: [Enable, "--Weather:Stations:0:Id=garden",
			"--Weather:Stations:0:SingleSenderLocal=true"]);
		await host.WaitUntilReady();
		var date = Uri.EscapeDataString(DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
		await host.Client.GetStringAsync($"{Upload}?dateutc={date}&tempf=68&humidity=50&dewpoint=32");
		var current = await Get(host.Client, Site + "/current" + LocalSource);
		Assert.That(current.TryGetProperty("calculatedDewPoint", out _), Is.False);
		var health = await Get(host.Client, Site + "/health" + LocalSource);
		var calculated = health.GetProperty("calculatedDewPoint");
		Assert.That(calculated.GetProperty("celsius").GetDouble(), Is.EqualTo(9.255).Within(.01));
		Assert.That(calculated.GetProperty("method").GetString(), Is.EqualTo("magnusWater"));
		Assert.That(current.GetProperty("measurements").GetProperty("dew_point_c").GetDouble(), Is.Zero);
		var status = await Get(host.Client, Status);
		Assert.That(status.GetProperty("safetyEvaluation").GetString(), Is.EqualTo("unavailable"));
		Assert.That(status.GetProperty("safety").GetProperty("isSafe").ValueKind, Is.EqualTo(JsonValueKind.Null));
	}

	[Test]
	public async Task DisabledDoesNotRegisterRoutesOrSwaggerOperations()
	{
		await using var host = new EndpointHost();
		await host.WaitUntilReady();
		foreach (var path in new[] { Status, Stations, Site, Site + "/current", Site + "/health" })
		{
			using var response = await host.Client.GetAsync(path);
			Assert.That((int)response.StatusCode, Is.EqualTo(404));
		}
		foreach (var path in new[] { "/swagger", "/swagger/index.html", "/swagger/v1/swagger.json" })
		{
			using var response = await host.Client.GetAsync(path);
			Assert.That(response.StatusCode, Is.EqualTo(System.Net.HttpStatusCode.NotFound));
		}
	}

	[Test]
	public async Task OpenApiCanBeEnabledWithoutSwaggerUi()
	{
		await using var host = new EndpointHost(arguments: ["--Documentation:OpenApiEnabled=true"]);
		await host.WaitUntilReady();
		using var document = await host.Client.GetAsync("/swagger/v1/swagger.json");
		Assert.That(document.StatusCode, Is.EqualTo(System.Net.HttpStatusCode.OK));
		Assert.That(await document.Content.ReadAsStringAsync(), Does.Contain(Upload));
		foreach (var path in new[] { "/swagger", "/swagger/index.html" })
		{
			using var response = await host.Client.GetAsync(path);
			Assert.That(response.StatusCode, Is.EqualTo(System.Net.HttpStatusCode.NotFound));
		}
	}

	[Test]
	public async Task StatusDistinguishesRequestedAndAvailableWithoutRevealingSettings()
	{
		await using var host = new EndpointHost(arguments: [Enable, "--Observability:Metrics:Enabled=true",
			"--Integrations:Alpaca:SafetyMonitor:Enabled=true", "--Integrations:InfluxDB:Enabled=true",
			"--AmbientWeather:EnrichFromAmbientWeatherNetwork=true", "--AmbientWeather:UserApiKey=SENTINEL-CLOUD",
			"--Weather:Stations:0:Id=garden", "--Weather:Stations:0:LocalMac=SENTINEL-LOOKUP",
			"--Documentation:OpenApiEnabled=true", "--Documentation:SwaggerUIEnabled=true"]);
		await host.WaitUntilReady();
		var client = host.Client;
		client.DefaultRequestHeaders.Add("Origin", "https://untrusted.invalid");
		using var response = await client.GetAsync(Status);
		Assert.That(response.Headers.Contains("Access-Control-Allow-Origin"), Is.False);
		using var preflight = new HttpRequestMessage(HttpMethod.Options, Status);
		preflight.Headers.Add("Origin", "https://untrusted.invalid");
		preflight.Headers.Add("Access-Control-Request-Method", "GET");
		using var preflightResponse = await client.SendAsync(preflight);
		Assert.That(preflightResponse.Headers.Contains("Access-Control-Allow-Origin"), Is.False);
		var status = await Get(client, Status);
		Assert.That(status.GetProperty("apiVersion").GetString(), Is.EqualTo("v1"));
		Assert.That(status.GetProperty("safetyEvaluation").GetString(), Is.EqualTo("unsafe"));
		Assert.That(status.ToString(), Does.Contain("configuration_invalid").And.Not.Contain("userApiKey").And.Not.Contain("hostUrl"));
		var integrations = status.GetProperty("integrations");
		void Check(string key, bool requested, string state)
		{
			Assert.That(integrations.GetProperty(key).GetProperty("implemented").GetBoolean(), Is.True);
			Assert.That(integrations.GetProperty(key).GetProperty("requested").GetBoolean(), Is.EqualTo(requested));
			Assert.That(integrations.GetProperty(key).GetProperty("state").GetString(), Is.EqualTo(state));
		}
		Check("restApi", true, "active");
		Check("prometheus", true, "active");
		Check("ambientWeather", true, "invalidConfiguration");
		Check("observingConditions", false, "disabled");
		Check("safetyMonitor", true, "invalidConfiguration");
		Check("influxDB", true, "invalidConfiguration");

		var station = await Get(client, Site);
		Assert.That(station.GetProperty("version").ValueKind, Is.EqualTo(JsonValueKind.Null));
		Assert.That(station.GetProperty("availableSources").GetArrayLength(), Is.Zero);
		Assert.That((await Get(client, Site + "/current" + LocalSource, 404)).GetProperty("code").GetString(),
			Is.EqualTo("source_unavailable"));
		using var upload = await client.GetAsync(Upload + "?mac=SENTINEL-LOOKUP&stationtype=SENTINEL-TYPE&passkey=SENTINEL-KEY&humidity=0");
		Assert.That((int)upload.StatusCode, Is.EqualTo(200));
		foreach (var path in new[] { Stations, Site, Site + "/current" + LocalSource, Site + "/health" + LocalSource })
			await Get(client, path);
		Assert.That((await Get(client, Site)).GetProperty("identityQuality").GetString(), Is.EqualTo("administrative"));
		var swagger = await client.GetStringAsync("/swagger/v1/swagger.json");
		using var swaggerDocument = JsonDocument.Parse(swagger);
		Assert.That(swaggerDocument.RootElement.GetProperty("info").GetProperty("version").GetString(), Is.EqualTo("v1"));
		Assert.That(swagger, Does.Contain(Stations + "/{id}/current").And.Not.Contain("SENTINEL"));
		using var ui = await client.GetAsync("/swagger/index.html");
		Assert.That(ui.StatusCode, Is.EqualTo(System.Net.HttpStatusCode.OK));
		Assert.That(ui.Headers.Contains("Access-Control-Allow-Origin"), Is.False);
	}

	[Test]
	public async Task AnonymousUploadsExposeZeroMissingAndUntimedEvidenceWithoutSourceFallback()
	{
		await using var host = new EndpointHost(arguments: [Enable]);
		await host.WaitUntilReady();
		var client = host.Client;
		Assert.That((await Get(client, Stations)).GetProperty("stationIds").GetArrayLength(), Is.Zero);
		using var upload = await client.GetAsync(Upload + "?&tempf=32&humidity=0&lightning_day=0&Batt_Lightning=0" +
			"&lightning_time=1600000000&lightning_distance=2.125&dateutc=" +
			Uri.EscapeDataString(DateTime.UtcNow.AddSeconds(-2).ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)));
		Assert.That((int)upload.StatusCode, Is.EqualTo(200));
		var id = (await Get(client, Stations)).GetProperty("stationIds")[0].GetString();
		var site = Stations + "/" + id;
		var details = await Get(client, site);
		Assert.That(details.GetProperty("identityQuality").GetString(), Is.EqualTo("provisional"));
		Assert.That(details.GetProperty("availableSources")[0].GetString(), Is.EqualTo("local"));
		var current = await Get(client, site + "/current" + LocalSource);
		Assert.That(current.GetProperty("stationId").GetString(), Is.EqualTo(id));
		Assert.That(current.EnumerateObject().Select(p => p.Name), Is.EquivalentTo(["stationId", "source", "observedUtc", "measurements"]));
		Assert.That(current.GetProperty("observedUtc").GetString(), Does.EndWith("Z"));
		var fields = current.GetProperty("measurements");
		Assert.That(fields.GetProperty("outdoor_temperature_c").GetDouble(), Is.Zero);
		Assert.That(fields.GetProperty("humidity_pct").GetDouble(), Is.Zero);
		Assert.That(fields.TryGetProperty("humidity_2_pct", out _), Is.False);
		Assert.That(fields.GetProperty("lightning_daily_count").GetInt32(), Is.Zero);
		Assert.That(fields.GetProperty("lightning_last_strike_utc").GetString(), Is.EqualTo("2020-09-13T12:26:40Z"));
		Assert.That(fields.GetProperty("lightning_distance_reported_km").GetDecimal(), Is.EqualTo(2.125m));

		using var second = await client.GetAsync(Upload + "?tempf=50");
		var temperature = (await Get(client, site + "/current" + LocalSource)).GetProperty("measurements");
		Assert.That(temperature.GetProperty("outdoor_temperature_c").GetDouble(), Is.Zero);
		var health = await Get(client, site + "/health" + LocalSource);
		Assert.That(health.GetProperty("fields").GetProperty("TempF").GetProperty("hasUntimed").GetBoolean(), Is.True);
		Assert.That(health.GetProperty("fields").GetProperty("Humidity").GetProperty("presentInLastPacket").GetBoolean(), Is.False);
		foreach (var endpoint in new[] { "/current", "/health" })
		{
			foreach (var query in new[] { "", "?source=", "?source=SENTINEL", "?source=local&source=local", "?source=local&source=cloud" })
				Assert.That((await Get(client, site + endpoint + query, 400)).GetProperty("code").GetString(), Is.EqualTo("invalid_source"));
			Assert.That((await Get(client, site + endpoint + "?source=cloud", 404)).GetProperty("code").GetString(), Is.EqualTo("source_unavailable"));
		}
		Assert.That((await Get(client, Stations + "/SENTINEL", 404)).GetProperty("code").GetString(), Is.EqualTo("station_not_found"));
		using var scrape = await client.GetAsync("/metrics");
		Assert.That((int)scrape.StatusCode, Is.EqualTo(404));
	}

	[Test]
	public async Task ConfiguredIdsRoundTripAndAutomaticStationsHideTheirLookupKeys()
	{
		await using (var configured = new EndpointHost(arguments: [Enable,
			"--Weather:Stations:0:Id=north/site #1", "--Weather:Stations:0:SingleSenderLocal=true"]))
		{
			await configured.WaitUntilReady();
			var id = (await Get(configured.Client, Stations)).GetProperty("stationIds")[0].GetString();
			Assert.That(id, Does.StartWith("~").And.Not.Contain("/"));
			var details = await Get(configured.Client, Stations + "/" + id);
			Assert.That(details.GetProperty("id").GetString(), Is.EqualTo(id));
		}
		await using var automatic = new EndpointHost(arguments: [Enable]);
		await automatic.WaitUntilReady();
		using var upload = await automatic.Client.GetAsync(Upload + "?mac=SENTINEL-MAC&humidity=25");
		var publicId = (await Get(automatic.Client, Stations)).GetProperty("stationIds")[0].GetString();
		var view = await Get(automatic.Client, Stations + "/" + publicId + "/current" + LocalSource);
		Assert.That(view.GetProperty("stationId").GetString(), Is.EqualTo(publicId));
		using var wrongMethod = await automatic.Client.PostAsync(Status, null);
		Assert.That((int)wrongMethod.StatusCode, Is.EqualTo(405));
	}

	[Test]
	public async Task ExistingUploadWinsRouteConflict()
	{
		await using var host = new EndpointHost(arguments: [Enable, "--Api:IngestionPath=/API/v1/weather/stations/x/current/"]);
		await host.WaitUntilReady();
		using var upload = await host.Client.GetAsync(Stations + "/x/current?tempf=42");
		Assert.That((int)upload.StatusCode, Is.EqualTo(200));
		Assert.That(await upload.Content.ReadAsStringAsync(), Is.Empty);
		using var status = await host.Client.GetAsync(Status);
		Assert.That((int)status.StatusCode, Is.EqualTo(404));
		Assert.That(await host.Stop(), Does.Contain("REST API inactive"));
	}
	[Test]
	public void RuntimeRegistrationStatusDoesNotAssumeAWorkingPollOrCollector()
	{
		var config = new AppConfiguration();
		config.Integrations.RestApi.Enabled = true;
		var defaults = WeatherApi.Status(config, false, false, "disabled");
		Assert.That(defaults.Integrations.Prometheus.State, Is.EqualTo("disabled"));
		Assert.That(defaults.Integrations.AmbientWeather.State, Is.EqualTo("disabled"));
		config.Observability.Metrics.Enabled = true;
		config.AmbientWeatherSettings.EnrichFromAmbientWeatherNetwork = true;
		var status = WeatherApi.Status(config, true, false, "disabled");
		Assert.That(status.Integrations.AmbientWeather.State, Is.EqualTo("registered"));
		Assert.That(status.Integrations.Prometheus.State, Is.EqualTo("initializationFailed"));
	}

	private static WeatherStore Store(WeatherClock clock) => new(new WeatherOptions
	{
		Stations = [new() { Id = "garden", SingleSenderLocal = true, CloudMac = "cloud" }]
	}, clock);

	private static WeatherDto<MeasurementDto> Current(IWeatherReader reader, string source = "local") =>
		((Ok<WeatherDto<MeasurementDto>>)WeatherApi.Read("garden", source, reader, field => field)).Value!;

	private static CurrentSnapshotDto Snapshot(IWeatherReader reader, string source = "local") =>
		((Ok<CurrentSnapshotDto>)WeatherApi.Current("garden", source, reader)).Value!;

	[Test]
	public void LightweightSnapshotUsesNamedFieldsKeepsStaleAndMixedAgeValuesAndPreservesHealthEvidence()
	{
		var clock = new WeatherClock();
		var store = Store(clock);
		store.Ingest(store.Prepare(new Local { TempF = 32, Humidity = 0, SoilTemp1 = 68, Batt1 = 0 }, clock.Date()));
		clock.Advance(181);
		store.Ingest(store.Prepare(new Local { Humidity = 25, SoilTemp1 = 70 }, clock.Date()));
		var snapshot = Snapshot(store);
		Assert.That(snapshot.Measurements["outdoor_temperature_c"], Is.EqualTo(0d));
		Assert.That(snapshot.Measurements["humidity_pct"], Is.EqualTo(25d));
		Assert.That(snapshot.Measurements["soil_temperature_1_c"], Is.EqualTo(21.11111111111111d));
		Assert.That(snapshot.Measurements["battery_batt_1_raw"], Is.EqualTo(0));
		Assert.That(snapshot.Measurements.ContainsKey("humidity_2_pct"), Is.False);
		Assert.That(snapshot.Measurements.ContainsKey("tempF_c"), Is.False);
		Assert.That(snapshot.ObservedUtc, Is.EqualTo(clock.Now.UtcDateTime));
		var health = Current(store);
		Assert.That(health.Fields["TempF"].Status.Freshness, Is.EqualTo("stale"));
		Assert.That(health.Fields["Humidity"].Status.Freshness, Is.EqualTo("fresh"));
		Assert.That(health.Fields["Humidity2"].Status.Availability, Is.EqualTo("neverSeen"));
	}

	[Test]
	public void LightweightSnapshotKeepsSourceIsolationAndOptionalChannelPrecision()
	{
		var clock = new WeatherClock();
		var store = Store(clock);
		store.Ingest(store.Prepare(new Local { TempF = 32, HourlyRainIn = 0.123456789123f }, clock.Date()));
		store.Ingest(store.Prepare(clock.Cloud() with { TempF = 50, HourlyRainIn = 0.123456789123f, Humidity10 = 0 }, clock.Date())!);
		var local = Snapshot(store);
		var cloud = Snapshot(store, "cloud");
		Assert.That(local.Source, Is.EqualTo("local"));
		Assert.That(local.Measurements["rain_hourly_reported_mm"], Is.EqualTo((double)0.123456789123f * 25.4).Within(1e-12));
		Assert.That(local.Measurements.ContainsKey("humidity_10_pct"), Is.False);
		Assert.That(cloud.Measurements["rain_hourly_rate_mm_h"], Is.EqualTo((double)0.123456789123f * 25.4).Within(1e-12));
		Assert.That(cloud.Measurements["humidity_10_pct"], Is.EqualTo(0d));
		Assert.That(cloud.Measurements["outdoor_temperature_c"], Is.EqualTo(10d));
		Assert.That(local.Measurements["outdoor_temperature_c"], Is.EqualTo(0d));
	}

	[Test]
	public void BothCatalogsProjectEverySlotWithSourceSpecificUnits()
	{
		var clock = new WeatherClock();
		var store = Store(clock);
		var values = Fields.For(Source.Local).ToDictionary(k => k.Name, _ => 1L);
		var local = Newtonsoft.Json.JsonConvert.DeserializeObject<Local>(JsonSerializer.Serialize(values))!;
		values.Add("dateutc", clock.Now.ToUnixTimeMilliseconds());
		var cloud = Newtonsoft.Json.JsonConvert.DeserializeObject<Device>(JsonSerializer.Serialize(values))! with { Mac = "cloud" };
		store.Ingest(store.Prepare(local, clock.Date()));
		store.Ingest(store.Prepare(cloud));
		foreach (var source in new[] { "local", "cloud" })
		{
			var response = Current(store, source);
			var fields = response.Fields;
			var snapshot = Snapshot(store, source);
			Assert.That(response.Source, Is.EqualTo(source));
			Assert.That(fields.Count, Is.EqualTo(155));
			Assert.That(snapshot.Measurements.Count, Is.EqualTo(155));
			Assert.That(snapshot.Measurements.Keys, Does.Not.Contain("TempF").And.Not.Contain("tempF_c"));
			Assert.That(fields.Keys, Is.EquivalentTo(values.Keys.Except(["dateutc"])));
			foreach (var (name, field) in fields)
			{
				Assert.That(field.Unit, Is.Not.Empty, name);
				Assert.That(field.Status.Validity, Is.EqualTo("valid"), name);
				Assert.That(field.LastValid!.Value, Is.Not.Null, name);
				Assert.That(field.Status.HasCurrent, Is.EqualTo(name != "WindGustMph_Interval"), name);
			}
			Assert.That(fields["WindGustMph_Interval"].Status.Reason, Is.EqualTo("unresolvedUnit"));
			Assert.That(fields["HourlyRainIn"].Unit, Is.EqualTo(source == "local" ? "mm" : "mm/h"));
			Assert.That(fields["WindGustMph"].Scope, Does.Contain(source == "local" ? "Reported" : "Ten minute"));
			Assert.That(fields["PM10_In"].Scope, Does.StartWith(source == "local" ? "PM1.0" : "PM10"));
			Assert.That(fields["WindSpeedMph"].Current, Is.EqualTo(0.44704));
			Assert.That(fields["BaromAbsIn"].Current, Is.EqualTo(33.86389));
			Assert.That(response.Lightning.LastEvent!.Distance!.Unit, Is.EqualTo(source == "local" ? "km" : "mi"));
			Assert.That(response.Lightning.LastEvent.EventUtc, Is.EqualTo(DateTime.UnixEpoch.AddMilliseconds(source == "local" ? 1000 : 1)));
		}
	}

	[Test]
	public void FreshnessExpiresAtTheLimitWithoutPublicationAndCloudNeverMasksLocalEvidence()
	{
		var clock = new WeatherClock();
		var store = Store(clock);
		void Send(Local packet) => store.Ingest(store.Prepare(packet, clock.Date()));
		Send(new() { Humidity = 0, TempF = 32, Leak2 = LeakSensorState.LossOfCommunication });
		store.Ingest(store.Prepare(clock.Cloud()));
		var first = Current(store);
		Assert.That(first.Fields["Leak2"].Status.Availability, Is.EqualTo("offline"));
		Assert.That(first.Fields["Leak2"].Current, Is.Null);
		Assert.That(first.Fields["Leak2"].LastValid!.Value, Is.EqualTo(2));
		clock.Advance(180);
		var expired = Current(store);
		Assert.That(expired.Version, Is.EqualTo(first.Version));
		Assert.That(expired.EvaluatedUtc, Is.EqualTo(first.EvaluatedUtc.AddSeconds(180)));
		Assert.That(expired.Fields["TempF"].Current, Is.Null);
		Assert.That(expired.Fields["TempF"].LastValid!.Value, Is.EqualTo(0d));
		Assert.That(expired.Fields["TempF"].Status.Freshness, Is.EqualTo("stale"));
		Assert.That(expired.Fields["TempF"].Status.Availability, Is.EqualTo("overdue"));
		Assert.That(expired.Fields["TempF"].Status.AgeSeconds, Is.EqualTo(180));
		Send(new() { Humidity = 101 });
		var invalid = Current(store).Fields["Humidity"];
		Assert.That(invalid.Current, Is.Null);
		Assert.That(invalid.Status.Validity, Is.EqualTo("invalid"));
		Assert.That(invalid.Status.Availability, Is.EqualTo("reporting"));
		Assert.That(invalid.LastValid!.Value, Is.EqualTo(0d));
		Assert.That(invalid.LatestDated!.Stamp.ReceivedUtc, Is.EqualTo(clock.Now.UtcDateTime));
		Assert.That(invalid.LastValid.Stamp.ObservedUtc, Is.EqualTo(first.EvaluatedUtc));
		var cloud = Current(store, "cloud");
		Assert.That(cloud.Fields["Humidity"].Current, Is.EqualTo(55d));
		Assert.That(cloud.Fields["TempF"].Status.Validity, Is.EqualTo("missing"));
		Assert.That(cloud.Contact.AgeSeconds, Is.EqualTo(180));
		Send(new() { Humidity = 43 });
		Assert.That(Current(store).Fields["Humidity"].Status.Validity, Is.EqualTo("conflict"));
		Assert.That(Current(store).Fields["Humidity"].Current, Is.Null);
		clock.Advance(1);
		Send(new() { Humidity = 43 });
		Assert.That(Current(store).Fields["Humidity"].Current, Is.EqualTo(43d));
	}

	[Test]
	public void SkewedObservationRemainsFlaggedAfterReplayAndClockCatchUp()
	{
		var clock = new WeatherClock();
		var store = Store(clock);
		var future = clock.Date(90);
		var sample = new Local { WindDir = 360 };
		store.Ingest(store.Prepare(sample, future));
		clock.Advance(90);
		store.Ingest(store.Prepare(sample, future));
		var view = Current(store);
		var direction = view.Fields["WindDir"];
		Assert.That(direction.Current, Is.EqualTo(360d));
		Assert.That(direction.Status.TrustedTiming, Is.False);
		Assert.That(direction.Status.LastValid!.TimeQuality, Is.EqualTo("clockSkew"));
		Assert.That(direction.Status.AgeSeconds, Is.EqualTo(90));
		Assert.That(view.Contact.AgeSeconds, Is.Zero);
	}

	[Test]
	public void HistoricalStrikeDoesNotRenewAndUnpairedDistancesAreNotInherited()
	{
		var clock = new WeatherClock();
		var store = Store(clock);
		LightningDto Report(Local data)
		{
			clock.Advance(1);
			store.Ingest(store.Prepare(data, clock.Date()));
			return Current(store).Lightning;
		}
		var first = new Local { Lightning_Time = 1600000000, Lightning_Distance = 3.123456789123456789m, Lightning_Day = 1 };
		var original = Report(first);
		Assert.That(Report(first).LastEvent, Is.EqualTo(original.LastEvent));
		var next = Report(new() { Lightning_Time = 1600000111 });
		Assert.That(next.LastEvent!.Distance, Is.Null);
		Assert.That(Report(new() { Lightning_Distance = 9 }).LastEvent, Is.EqualTo(next.LastEvent));
		var filled = Report(new() { Lightning_Time = 1600000111, Lightning_Distance = 0 });
		Assert.That(filled.LastEvent!.Distance!.Raw, Is.Zero);
		var conflict = Report(new() { Lightning_Time = 1600000111, Lightning_Distance = 5 });
		Assert.That(conflict.LastEvent!.DistanceConflict, Is.True);
		var reset = Report(new() { Lightning_Day = 0, Batt_Lightning = 0 });
		Assert.That(reset.DailyCount, Is.Zero);
		Assert.That(reset.DetectorHealth, Is.EqualTo("unknown"));
		Assert.That(reset.BatteryReporting.Availability, Is.EqualTo("reporting"));
		Assert.That(reset.LastEvent!.FirstReport, Is.EqualTo(next.LastEvent.FirstReport));
	}

	private sealed class PausedReader(IWeatherReader store) : IWeatherReader
	{
		public ImmutableArray<StationId> Stations => store.Stations;
		internal TaskCompletionSource Captured { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
		internal TaskCompletionSource Resume { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
		internal int Reads;

		public StationView? Read(StationId station)
		{
			Interlocked.Increment(ref Reads);
			var view = store.Read(station);
			Captured.TrySetResult();
			Resume.Task.WaitAsync(TimeSpan.FromSeconds(10)).GetAwaiter().GetResult();
			return view;
		}
	}

	[Test]
	public async Task PublicationBetweenViewCaptureAndProjectionDoesNotMixVersionsOrEvaluationTimes()
	{
		var clock = new WeatherClock();
		var store = Store(clock);
		var reader = new PausedReader(store);
		store.Ingest(store.Prepare(new Local { TempF = 32, Humidity = 1 }, clock.Date()));
		var start = clock.Now.UtcDateTime;
		var pending = Task.Run(() => Current(reader));
		try
		{
			await reader.Captured.Task.WaitAsync(TimeSpan.FromSeconds(5));
			clock.Advance(300);
			store.Ingest(store.Prepare(new Local { TempF = 50, Humidity = 2 }, clock.Date()));
		}
		finally { reader.Resume.TrySetResult(); }
		var snapshot = await pending;
		Assert.That(reader.Reads, Is.EqualTo(1));
		Assert.That(snapshot.Version, Is.EqualTo(1));
		Assert.That(snapshot.EvaluatedUtc, Is.EqualTo(start));
		Assert.That(snapshot.Fields["TempF"].Current, Is.EqualTo(0d));
		Assert.That(snapshot.Fields["Humidity"].Current, Is.EqualTo(1d));
		Assert.That(snapshot.Fields["Humidity"].Status.AgeSeconds, Is.Zero);
		Assert.That(Current(store).Version, Is.EqualTo(2));
		Assert.That(Current(store).Fields["Humidity"].Current, Is.EqualTo(2d));
	}
}
