using Api.Influx;
using Common;
using Common.Contracts;
using Core.Weather;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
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
		Assert.That(Line(first, date), Is.EqualTo(prefix + $"outdoor_temperature_c=0,rain_daily_mm=25.4,lightning_daily_count=3 {ms}"));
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
		Assert.That(keys.Count(), Is.EqualTo(104));
		Assert.That(LineProtocol.Names.Keys, Is.EquivalentTo(keys.Concat(
			[Fields.Lightning_Time, Fields.Lightning_Day, Fields.Batt_Lightning])));
		var names = LineProtocol.Names.Values.Concat([
			LineProtocol.DistanceName(Source.Local, new(0, Source.Local, DistanceUnit.Kilometres, Evidence.Documented)),
			LineProtocol.DistanceName(Source.Cloud, new(0, Source.Cloud, DistanceUnit.Miles, Evidence.Documented))
		]).ToArray();
		Assert.That(names, Has.Length.EqualTo(109).And.Unique.And.None.Null);
	}

	[Test, SetCulture("fr-FR")]
	public void EachFreshReportKeepsItsOwnPointTimeAndOriginalStrike()
	{
		var store = new WeatherStore(_options, _clock);
		var dto = new Local { Lightning_Day = 0, Lightning_Distance = 2.75m, Lightning_Time = 1040615787,
			Batt_Lightning = BoolEnum.False, BattIn = BoolEnum.True };
		for (var i = 0; i < 2; i++)
		{
			var commit = store.Ingest(store.Prepare(dto, _clock.Date())).Commit!;
			if (i == 1) Assert.That(commit.EventChange, Is.Null);
			Assert.That(LineProtocol.Encode(commit, Policy), Is.EqualTo(
				@"als_weather_v1,source=local,station=a\ b\,c\=d lightning_last_strike_unix_ms=1040615787000," +
				"lightning_daily_count=0,lightning_distance_reported_km=2.75,lightning_battery_raw=0 " +
				_clock.Now.ToUnixTimeMilliseconds()));
			_clock.Advance(60);
		}
		var cloud = _clock.Cloud(-123) with { Lightning_Time = 1040615787123, Lightning_Distance = 3.125m,
			Lightning_Day = 5, Batt_Lightning = BoolEnum.True };
		var point = LineProtocol.Encode(store.Ingest(store.Prepare(cloud)).Commit!, Policy);
		Assert.That(point, Does.Contain("source=cloud,").And.Contain("lightning_last_strike_unix_ms=1040615787123,")
			.And.Contain("lightning_distance_reported_mi=3.125,").And.Not.Contain("_km=")
			.And.Contain("lightning_daily_count=5,").And.Contain("lightning_battery_raw=1 ")
			.And.EndWith(" " + (_clock.Now.ToUnixTimeMilliseconds() - 123)));
	}

	[Test]
	public void SparseReportsDoNotImplyEventsResetsOrCarryForward()
	{
		var store = new WeatherStore(_options, _clock);
		string? Line(Local dto, int seconds)
		{
			var commit = store.Ingest(store.Prepare(dto, _clock.Date(seconds))).Commit;
			return commit == null ? null : LineProtocol.Encode(commit, Policy);
		}
		var report = new Local { Lightning_Day = 7, Lightning_Distance = 0, Lightning_Time = 0, Batt_Lightning = 0 };
		Assert.That(Line(report, -60), Does.Contain("lightning_daily_count=7,lightning_distance_reported_km=0,lightning_battery_raw=0 ")
			.And.Not.Contain("last_strike"));
		Assert.That(Line(report, -60), Is.Null);
		Assert.That(Line(new() { Lightning_Day = 3 }, -60), Is.Null);
		Assert.That(Line(report, -61), Is.Null);
		Assert.That(Line(new() { Lightning_Day = 2 }, -50), Does.Contain(" lightning_daily_count=2 "));
		Assert.That(Line(new() { Lightning_Time = 1040615787 }, -40), Does.Contain(" lightning_last_strike_unix_ms=1040615787000 "));
		Assert.That(Line(new() { Lightning_Distance = 1 }, -30), Does.Contain(" lightning_distance_reported_km=1 "));
		Assert.That(Line(new() { Lightning_Day = -1, Lightning_Distance = -1, Batt_Lightning = (BoolEnum)2,
			Lightning_Time = (ulong)_clock.Now.ToUnixTimeSeconds() + 1, Humidity = 36 }, -1),
			Does.Contain(" humidity_pct=36 "));
		Assert.That(Line(new() { Lightning_Time = ulong.MaxValue }, 0), Is.Null);
		var cloud = _clock.Cloud() with { Lightning_Time = 0, Lightning_Day = 0, Batt_Lightning = 0 };
		Assert.That(LineProtocol.Encode(store.Ingest(store.Prepare(cloud)).Commit!, Policy),
			Does.Not.Contain("last_strike").And.Contain("lightning_daily_count=0").And.Contain("lightning_battery_raw=0"));
	}

	[Test]
	public void LightningAndBatteryUseSeparateReportAgeLimits()
	{
		var store = new WeatherStore(_options, _clock);
		var packet = new Local { Lightning_Time = 1040615787, Lightning_Day = 0, Batt_Lightning = 0 };
		var commit = store.Ingest(store.Prepare(packet, _clock.Date(-10))).Commit!;
		var limits = new WeatherOptions { Stations = _options.Stations };
		limits.Local.Families["Lightning"] = 10;
		Assert.That(LineProtocol.Encode(commit, new(limits, 60)), Does.Contain(" lightning_battery_raw=0 "));
		limits.Local.Families["Battery"] = 10;
		Assert.That(LineProtocol.Encode(commit, new(limits, 60)), Is.Null);
		limits.Local.Families["Lightning"] = 11;
		Assert.That(LineProtocol.Encode(commit, new(limits, 60)), Does.Contain("last_strike").And.Not.Contain("battery"));
		Assert.That(LineProtocol.Encode(commit with { Stamp = commit.Stamp with { ReceiptSequence = -1 } }, Policy), Is.Null);
	}

	[Test]
	public void DistanceRequiresConsistentSourceUnitAndEvidence()
	{
		var local = new StrikeDistance(0, Source.Local, DistanceUnit.Kilometres, Evidence.Verified);
		Assert.That(LineProtocol.DistanceName(Source.Local, local), Is.EqualTo("lightning_distance_reported_km"));
		Assert.That(LineProtocol.DistanceName(Source.Cloud, local), Is.Null);
		Assert.That(LineProtocol.DistanceName(Source.Local, local with { Unit = DistanceUnit.Miles }), Is.Null);
		Assert.That(LineProtocol.DistanceName(Source.Local, local with { Evidence = (Evidence)99 }), Is.Null);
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
			writer.Offer(store.Ingest(store.Prepare(new Local { TempF = 50, Lightning_Time = 1040615787,
				Lightning_Distance = 27, Lightning_Day = 0, Batt_Lightning = 0 }, _clock.Date())).Commit!);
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

	// Only record categories and numeric codes. Messages can contain request data.
	private static string TransportFailure(Exception error)
	{
		var causes = new List<string>();
		for (Exception? cause = error; cause != null; cause = cause.InnerException)
			causes.Add(cause switch
			{
				HttpRequestException http => $"HttpRequestException({http.HttpRequestError})",
				System.ComponentModel.Win32Exception native => $"{native.GetType().Name}(0x{native.NativeErrorCode:X8})",
				_ => cause.GetType().Name
			});
		return string.Join(" -> ", causes);
	}

	private sealed class DiagnosticTransport(HttpMessageHandler inner, Action<string> trace) : DelegatingHandler(inner)
	{
		protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
		{
			trace("client send started");
			try
			{
				var response = await base.SendAsync(request, ct);
				trace($"client received HTTP {(int)response.StatusCode}");
				return response;
			}
			catch (Exception error)
			{
				trace($"client failure {TransportFailure(error)}");
				throw;
			}
		}
	}

	[Test]
	public async Task InfluxWriterAcceptsTrustedHttpsAndRejectsUntrustedHttps()
	{
		using var rootKey = RSA.Create(2048);
		var rootRequest = new CertificateRequest("CN=ALS Regression Root", rootKey,
			HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
		rootRequest.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
		rootRequest.CertificateExtensions.Add(new X509KeyUsageExtension(
			X509KeyUsageFlags.KeyCertSign | X509KeyUsageFlags.CrlSign, true));
		using var root = rootRequest.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow.AddHours(1));
		using var serverKey = RSA.Create(2048);
		var serverRequest = new CertificateRequest("CN=127.0.0.1", serverKey,
			HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
		var names = new SubjectAlternativeNameBuilder();
		names.AddIpAddress(IPAddress.Loopback);
		serverRequest.CertificateExtensions.Add(names.Build());
		serverRequest.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, true));
		serverRequest.CertificateExtensions.Add(new X509KeyUsageExtension(
			X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.KeyEncipherment, true));
		var usages = new OidCollection { new("1.3.6.1.5.5.7.3.1") };
		serverRequest.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension(usages, true));
		var certificateNonce = RandomNumberGenerator.GetBytes(16);
		certificateNonce[0] &= 0x7f;
		using var issued = serverRequest.Create(root.SubjectName,
			X509SignatureGenerator.CreateForRSA(rootKey, RSASignaturePadding.Pkcs1),
			DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow.AddHours(1), certificateNonce);
		using var keyedLeaf = issued.CopyWithPrivateKey(serverKey);

		static X509Certificate2 ImportServerCredential(X509Certificate2 leaf)
		{
			// Schannel needs a key container. UserKeySet without PersistKeySet
			// lets certificate disposal remove the temporary user key.
			var pfx = leaf.Export(X509ContentType.Pkcs12);
			try
			{
				return X509CertificateLoader.LoadPkcs12(pfx, null, X509KeyStorageFlags.UserKeySet);
			}
			finally
			{
				CryptographicOperations.ZeroMemory(pfx);
			}
		}

		using var windowsCredential = OperatingSystem.IsWindows() ? ImportServerCredential(keyedLeaf) : null;
		var certificate = windowsCredential ?? keyedLeaf;
		using (var signingKey = certificate.GetRSAPrivateKey())
			Assert.That(signingKey, Is.Not.Null, "TLS server private key must be accessible.");

		static string ChainStatus(X509Chain? chain) => chain == null ? "unavailable" :
			chain.ChainStatus.Length == 0 ? "NoError" : string.Join(",", chain.ChainStatus.Select(s => s.Status));

		static SocketsHttpHandler TrustedTransport(X509Certificate2 trustRoot, Action<string> trace)
		{
			var handler = InfluxWriter.CreateTransport();
			handler.SslOptions.RemoteCertificateValidationCallback = (_, remote, platformChain, errors) =>
			{
				trace($"policy={errors} platformChain={ChainStatus(platformChain)}");
				if (remote == null || errors.HasFlag(SslPolicyErrors.RemoteCertificateNameMismatch)) return false;
				using var leaf = remote as X509Certificate2 ?? new X509Certificate2(remote);
				using var chain = new X509Chain();
				chain.ChainPolicy.TrustMode = X509ChainTrustMode.CustomRootTrust;
				chain.ChainPolicy.CustomTrustStore.Add(trustRoot);
				chain.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck;
				var valid = chain.Build(leaf);
				trace($"customRootValid={valid} customChain={ChainStatus(chain)}");
				return valid;
			};
			return handler;
		}

		async Task<bool> Send(bool trusted)
		{
			var events = new System.Collections.Concurrent.ConcurrentQueue<string>();
			void Trace(string message) => events.Enqueue(message);
			using var listener = new TcpListener(IPAddress.Loopback, 0);
			listener.Start();
			var port = ((IPEndPoint)listener.LocalEndpoint).Port;
			using var shutdown = new CancellationTokenSource();
			_settings.Endpoint = $"https://127.0.0.1:{port}";
			HttpMessageHandler transport() => new DiagnosticTransport(
				trusted ? TrustedTransport(root, Trace) : InfluxWriter.CreateTransport(), Trace);
			using var writer = new InfluxWriter(_settings, Policy, _clock, transport);
			Fill(writer, InfluxWriter.BatchSize);
			var server = Task.Run(async () =>
			{
				try
				{
					using var connection = await listener.AcceptTcpClientAsync(shutdown.Token).AsTask().WaitAsync(TimeSpan.FromSeconds(5));
					Trace("server TCP accepted");
					using var tls = new SslStream(connection.GetStream());
					Trace("server TLS authentication started");
					await tls.AuthenticateAsServerAsync(new SslServerAuthenticationOptions
					{
						ServerCertificate = certificate,
						EnabledSslProtocols = SslProtocols.Tls12 | SslProtocols.Tls13
					}, shutdown.Token);
					Trace($"server authenticated {tls.SslProtocol}");
					var window = new Queue<byte>(4);
					var headers = new List<byte>();
					while (true)
					{
						var next = new byte[1];
						if (await tls.ReadAsync(next, shutdown.Token) == 0) { Trace("EOF reading headers"); return false; }
						headers.Add(next[0]);
						if (window.Count == 4) window.Dequeue();
						window.Enqueue(next[0]);
						if (window.SequenceEqual(new byte[] { 13, 10, 13, 10 })) break;
					}
					Trace("server headers received");
					var headerText = System.Text.Encoding.ASCII.GetString(headers.ToArray());
					var contentLength = headerText.Split("\r\n", StringSplitOptions.RemoveEmptyEntries)
						.Where(line => line.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase))
						.Select(line => int.Parse(line[(line.IndexOf(':') + 1)..].Trim(), System.Globalization.CultureInfo.InvariantCulture))
						.DefaultIfEmpty(0).Single();
					var body = new byte[contentLength];
					var bodyOffset = 0;
					while (bodyOffset < body.Length)
					{
						var read = await tls.ReadAsync(body.AsMemory(bodyOffset), shutdown.Token);
						if (read == 0) { Trace("EOF reading body"); return false; }
						bodyOffset += read;
					}
					Trace("server body received");
					await tls.WriteAsync(System.Text.Encoding.ASCII.GetBytes(
						"HTTP/1.1 204 No Content\r\nContent-Length: 0\r\nConnection: close\r\n\r\n"), shutdown.Token);
					Trace("server sent HTTP 204");
					return true;
				}
				catch (Exception error)
				{
					Trace($"server failure {TransportFailure(error)}");
					if (error is AuthenticationException or IOException) return false;
					throw;
				}
			});

			try
			{
				await writer.StartAsync(default);
				Assert.That(() => writer.State, Is.EqualTo(trusted ? "active" : "degraded").After(5000, 10));
				await writer.StopAsync(default);
				var requestReachedServer = await server.WaitAsync(TimeSpan.FromSeconds(5));
				Assert.That(requestReachedServer, Is.EqualTo(trusted));
				return requestReachedServer;
			}
			finally
			{
				// Release the server's key handle even when a client assertion fails.
				shutdown.Cancel();
				await ((Task)server).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
				TestContext.Error.WriteLine($"TLS trusted={trusted} state={writer.State} server={server.Status} | {string.Join(" | ", events)}");
			}
		}

		Assert.That(await Send(trusted: true), Is.True, "ALS InfluxWriter should deliver over explicitly trusted TLS.");
		Assert.That(await Send(trusted: false), Is.False, "ALS InfluxWriter should reject a certificate outside its trust store.");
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
		var lines = bodies[0].Split('\n');
		Assert.That(lines, Has.Length.EqualTo(32));
		Assert.That(lines.All(l => l.Contains("lightning_last_strike_unix_ms=1040615787000,lightning_daily_count=0," +
			"lightning_distance_reported_km=27,lightning_battery_raw=0 ")), Is.True);
		Assert.That(lines.Select(l => l.Split(' ')[^1]), Is.Unique);
		Assert.That(writer.Retries, Is.EqualTo(1));
	}

	[Test]
	public async Task LightningPayloadsRespectByteLimitAndRecoverAfterOversize()
	{
		var store = new WeatherStore(_options, _clock);
		var sizes = new List<int>();
		using var writer = new InfluxWriter(_settings, Policy, _clock, () => new Handler(async (request, ct) =>
		{
			sizes.Add((await request.Content!.ReadAsByteArrayAsync(ct)).Length);
			return new(HttpStatusCode.NoContent);
		}));
		// Exaggerate the field inventory only inside this mock to reach the byte cap before 32 points.
		foreach (var copies in new[] { 5000, 2000, 2000 })
		{
			_clock.Advance(1);
			var commit = store.Ingest(store.Prepare(new Local { Lightning_Distance = 27 }, _clock.Date())).Commit!;
			writer.Offer(commit with { Changes = [.. Enumerable.Repeat(commit.Changes.Single(), copies)] });
		}
		// The byte cap flushes the first batch. Fill the second to its point cap without waiting for a timer.
		Fill(writer, InfluxWriter.BatchSize - 1);
		await writer.StartAsync(default);
		Assert.That(() => writer.Accepted, Is.EqualTo(2).After(3000, 10));
		await writer.StopAsync(default);
		Assert.That(writer.Dropped, Is.EqualTo(1));
		Assert.That(sizes, Has.Count.EqualTo(2).And.All.LessThanOrEqualTo(InfluxWriter.ByteLimit));
		Assert.That(sizes.Sum(), Is.GreaterThan(InfluxWriter.ByteLimit));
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
			.And.Contain("outdoor_temperature_c=6.388888888888889").And.Not.Contain("FIXTURE")
			.And.Contain("lightning_last_strike_unix_ms=1040615787000,lightning_daily_count=0,")
			.And.Contain("lightning_distance_reported_km=27,lightning_battery_raw=0")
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
			await pipeline.ProcessAsync(new Local { Humidity = humidity, Lightning_Day = 1,
				Lightning_Time = (ulong)_clock.GetUtcNow().ToUnixTimeSeconds(), Lightning_Distance = 0, Batt_Lightning = 0 }, _clock.Date(), default);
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
