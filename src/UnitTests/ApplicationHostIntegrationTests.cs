using Api;
using Microsoft.AspNetCore.Builder;
using Core.AmbientWeatherNetwork;
using Core.AmbientWeatherNetwork.Dto;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NUnit.Framework;
using System.Net;
using System.Net.Sockets;
using Newtonsoft.Json;
using Core.Weather;
using Common.Contracts;
using Core.MetricsHandlers;

namespace UnitTests;

[NonParallelizable]
public sealed class ApplicationHostIntegrationTests
{
	[Test]
	public async Task DelayedReleaseFailureDoesNotInterruptLocalIngestion()
	{
		var delayEntered = NewSignal();
		var release = NewSignal();
		var handler = new CountingHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)));
		var service = new ReleaseCheckService(new HttpClient(handler), async (_, token) =>
		{
			delayEntered.TrySetResult();
			await release.Task.WaitAsync(token);
		});
		await using var host = await TestHost.Start(
			services => services.Replace(ServiceDescriptor.Singleton(service)));
		try
		{
			await delayEntered.Task.WaitAsync(TimeSpan.FromSeconds(3));
			Assert.That(await host.Upload(41), Is.EqualTo(HttpStatusCode.OK));
			release.TrySetResult();
			await handler.Completed.Task.WaitAsync(TimeSpan.FromSeconds(3));
			Assert.That(await host.Upload(42), Is.EqualTo(HttpStatusCode.OK));
			Assert.That(handler.Requests, Is.EqualTo(1));
			Assert.That(host.App.Services.GetRequiredService<IWeatherReader>()
				.Read(new("qualification"))!.Local!.Get(Fields.Humidity).LastValid!.Value, Is.EqualTo(new Percent(42)));
		}
		finally
		{
			release.TrySetResult();
		}
	}

	[Test]
	public async Task CloudFailureRecoversWhileLocalIngestionContinuesAndPollingIsSerialized()
	{
		var firstEntered = NewSignal();
		var failFirst = NewSignal();
		var recovered = NewSignal();
		var releaseCloudHandler = NewSignal();
		var active = 0;
		var maxActive = 0;
		var clientCallCount = 0;
		TimeSpan? observedInterval = null;
		var client = new SyntheticCloudClient(async (_, token) =>
		{
			var nowActive = Interlocked.Increment(ref active);
			InterlockedExtensions.Max(ref maxActive, nowActive);
			try
			{
				var call = Interlocked.Increment(ref clientCallCount);
				if (call == 1)
				{
					firstEntered.TrySetResult();
					await failFirst.Task.WaitAsync(token);
					throw new HttpRequestException("synthetic cloud interruption");
				}
				recovered.TrySetResult();
				return [CloudDevice()];
			}
			finally { Interlocked.Decrement(ref active); }
		});
		var metricsHandler = new CompletionMetricsHandler(releaseCloudHandler);
		var delayCount = 0;
		var host = await TestHost.Start(services =>
		{
			services.Replace(ServiceDescriptor.Singleton<IApiClient>(client));
			services.AddSingleton<IMetricsHandler>(metricsHandler);
		},
			cloudDelay: (duration, token) =>
			{
				observedInterval = duration;
				return Interlocked.Increment(ref delayCount) == 1
					? Task.CompletedTask : Task.Delay(Timeout.InfiniteTimeSpan, token);
			},
			cloud: true, rest: true, safety: true);
		await using var runningHost = host;
		try
		{
			await firstEntered.Task.WaitAsync(TimeSpan.FromSeconds(3));
			Assert.That(await host.Upload(51), Is.EqualTo(HttpStatusCode.OK));
			failFirst.TrySetResult();
			await recovered.Task.WaitAsync(TimeSpan.FromSeconds(3));
			await WaitUntil(() => client.Calls == 2);
			Assert.That(observedInterval, Is.EqualTo(TimeSpan.FromSeconds(7)));
			Assert.That(maxActive, Is.EqualTo(1));
			await metricsHandler.CloudEntered.Task.WaitAsync(TimeSpan.FromSeconds(3));
			Assert.That(await host.Upload(52), Is.EqualTo(HttpStatusCode.OK));
			releaseCloudHandler.TrySetResult();
			await WaitUntil(() => metricsHandler.CloudCompleted == 1);
			var read = host.App.Services.GetRequiredService<IWeatherReader>();
			Assert.That(read.Read(new("qualification"))!.Local!.Get(Fields.Humidity).LastValid!.Value, Is.EqualTo(new Percent(52)));
			await WaitUntil(() => read.Stations.Select(read.Read).Any(view =>
				view?.Cloud?.Get(Fields.Humidity).LastValid?.Value == new Percent(63)));
			var cloudView = read.Stations.Select(read.Read).First(view => view?.Cloud != null);
			Assert.That(cloudView?.Cloud?.Get(Fields.Humidity).LastValid?.Value, Is.EqualTo(new Percent(63)));
			var status = await host.Client.GetStringAsync("/api/v1/status");
			Assert.That(status, Does.Contain("unsafe").And.Contain("configuration_invalid"));
		}
		finally { releaseCloudHandler.TrySetResult(); }
	}

	[Test]
	public async Task InfluxDeliveryRecoversThroughHostAndHostStopCancelsPendingCloudRequest()
	{
		var tokenDir = Directory.CreateTempSubdirectory("als-phase93-token-");
		var tokenPath = Path.Combine(tokenDir.FullName, "token");
		File.WriteAllText(tokenPath, "synthetic-token");
		if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(tokenPath, UnixFileMode.UserRead | UnixFileMode.UserWrite);
		try
		{
			var attempts = 0;
			var firstFailed = NewSignal();
			var delivered = NewSignal();
			var queuedAfterInterruptionDelivered = NewSignal();
			var payloads = new System.Collections.Concurrent.ConcurrentQueue<string>();
			var influx = new CountingHandler(async (request, _) =>
			{
				if (Interlocked.Increment(ref attempts) == 1)
				{
					firstFailed.TrySetResult();
					return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
				}
				var payload = await request.Content!.ReadAsStringAsync();
				payloads.Enqueue(payload);
				delivered.TrySetResult();
				if (payload.Contains("humidity_pct=72", StringComparison.Ordinal))
					queuedAfterInterruptionDelivered.TrySetResult();
				return new HttpResponseMessage(HttpStatusCode.NoContent);
			});
			var host = await TestHost.Start(cloudDelay: Task.Delay, influxTransport: () => influx,
				influxArgs: [$"--Integrations:InfluxDB:Enabled=true", "--Integrations:InfluxDB:Endpoint=http://127.0.0.1:9",
					"--Integrations:InfluxDB:AllowInsecureHttp=true", "--Integrations:InfluxDB:Org=synthetic",
					"--Integrations:InfluxDB:Bucket=synthetic", $"--Integrations:InfluxDB:TokenFile={tokenPath}"]);
			await using (host)
			{
				Assert.That(await host.Upload(71), Is.EqualTo(HttpStatusCode.OK));
				await firstFailed.Task.WaitAsync(TimeSpan.FromSeconds(8));
				Assert.That(await host.Upload(72), Is.EqualTo(HttpStatusCode.OK));
				await delivered.Task.WaitAsync(TimeSpan.FromSeconds(8));
				await queuedAfterInterruptionDelivered.Task.WaitAsync(TimeSpan.FromSeconds(8));
				Assert.That(attempts, Is.GreaterThanOrEqualTo(3));
				Assert.That(influx.Requests, Is.EqualTo(attempts));
				Assert.That(payloads, Has.Some.Contains("humidity_pct=71"));
			}

			var entered = NewSignal();
			var cloud = new SyntheticCloudClient(async (_, token) =>
			{
				entered.TrySetResult();
				await Task.Delay(Timeout.InfiniteTimeSpan, token);
				return [];
			});
			var releaseEntered = NewSignal();
			var releaseCanceled = NewSignal();
			var releaseService = new ReleaseCheckService(new HttpClient(new BlockingCancellationHandler(releaseEntered, releaseCanceled)),
				(_, _) => Task.CompletedTask);
			var pendingHost = await TestHost.Start(services =>
			{
				services.Replace(ServiceDescriptor.Singleton<IApiClient>(cloud));
				services.Replace(ServiceDescriptor.Singleton(releaseService));
			},
				cloudDelay: Task.Delay, cloud: true);
			await using (pendingHost)
			{
				await entered.Task.WaitAsync(TimeSpan.FromSeconds(3));
				await releaseEntered.Task.WaitAsync(TimeSpan.FromSeconds(3));
				using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(3));
				await pendingHost.App.StopAsync(deadline.Token);
				Assert.That(deadline.IsCancellationRequested, Is.False);
				Assert.That(cloud.CancellationObserved, Is.True);
				await releaseCanceled.Task.WaitAsync(TimeSpan.FromSeconds(1));
			}
		}
		finally { tokenDir.Delete(true); }
	}

	private static UserDevice CloudDevice() => new()
	{
		MacAddress = "cloud-qualification",
		LastData = JsonConvert.DeserializeObject<Device>(
			$"{{\"mac\":\"cloud-qualification\",\"dateutc\":{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()},\"humidity\":63}}")
	};

	private static TaskCompletionSource NewSignal() => new(TaskCreationOptions.RunContinuationsAsynchronously);

	private static async Task WaitUntil(Func<bool> condition)
	{
		for (var i = 0; i < 100 && !condition(); i++) await Task.Delay(20);
		Assert.That(condition(), Is.True);
	}

	private sealed class TestHost(WebApplication app, HttpClient client) : IAsyncDisposable
	{
		private int _uploadSequence;
		internal WebApplication App => app;
		internal HttpClient Client => client;
		internal static async Task<TestHost> Start(Action<IServiceCollection>? overrides = null,
			Func<TimeSpan, CancellationToken, Task>? cloudDelay = null, Func<HttpMessageHandler>? influxTransport = null,
			bool cloud = false, bool rest = false, bool safety = false, string[]? influxArgs = null)
		{
			using var socket = new TcpListener(IPAddress.Loopback, 0);
			socket.Start();
			var port = ((IPEndPoint)socket.LocalEndpoint).Port;
			var args = new List<string>
			{
				$"--Api:HostUrl=http://127.0.0.1:{port}", "--Weather:Stations:0:Id=qualification",
				"--Weather:Stations:0:SingleSenderLocal=true", "--Api:IngestionPath=/data/report/"
			};
			if (cloud) args.AddRange(["--AmbientWeather:EnrichFromAmbientWeatherNetwork=true",
				"--AmbientWeather:ApplicationKey=synthetic-app", "--AmbientWeather:UserApiKey=synthetic-user",
				"--AmbientWeather:PollingFrequencySeconds=7"]);
			if (rest) args.Add("--Integrations:RestApi:Enabled=true");
			if (safety) args.Add("--Integrations:Alpaca:SafetyMonitor:Enabled=true");
			if (cloud) args.Add("--Weather:Stations:0:CloudMac=cloud-qualification");
			if (influxArgs != null) args.AddRange(influxArgs);
			Action<IServiceCollection> isolatedOverrides = services =>
			{
				services.RemoveAll<ReleaseCheckService>();
				services.AddSingleton(new ReleaseCheckService(
					new HttpClient(new CountingHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)))),
					(_, _) => Task.CompletedTask));
				overrides?.Invoke(services);
			};
			var app = await ApplicationHost.BuildAsync([.. args], isolatedOverrides, influxTransport, cloudDelay)
				?? throw new InvalidOperationException("Test host was not created.");
			socket.Stop();
			await app.StartAsync().WaitAsync(TimeSpan.FromSeconds(5));
			return new(app, new HttpClient { BaseAddress = new Uri($"http://127.0.0.1:{port}"), Timeout = TimeSpan.FromSeconds(3) });
		}
		internal async Task<HttpStatusCode> Upload(int humidity)
		{
			var offset = Interlocked.Increment(ref _uploadSequence) - 10;
			var date = DateTimeOffset.UtcNow.AddSeconds(offset).ToString("yyyy-MM-dd+HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture);
			using var response = await client.GetAsync($"/data/report/?dateutc={date}&humidity={humidity}");
			return response.StatusCode;
		}
		public async ValueTask DisposeAsync()
		{
			client.Dispose();
			await app.StopAsync().WaitAsync(TimeSpan.FromSeconds(5));
			await app.DisposeAsync();
		}
	}

	private sealed class SyntheticCloudClient(Func<string, CancellationToken, Task<ICollection<UserDevice>>> get) : IApiClient
	{
		internal int Calls;
		internal bool CancellationObserved;
		public async Task<ICollection<UserDevice>> GetLatestFromDevicesAsync(string apiKey, string applicationKey, CancellationToken cancellationToken = default)
		{
			Interlocked.Increment(ref Calls);
			try { return await get(apiKey, cancellationToken); }
			catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
			{
				CancellationObserved = true;
				throw;
			}
		}
		public void Dispose() { }
	}

	private sealed class CompletionMetricsHandler(TaskCompletionSource releaseCloud) : IMetricsHandler
	{
		internal TaskCompletionSource CloudEntered { get; } = NewSignal();
		internal int CloudCompleted;
		public async Task ProcessAsync(IAmbientWeatherMetrics metrics)
		{
			if (metrics.Source != Source.Cloud) return;
			CloudEntered.TrySetResult();
			await releaseCloud.Task;
			Interlocked.Increment(ref CloudCompleted);
		}
	}

	private sealed class CountingHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send) : HttpMessageHandler
	{
		internal int Requests;
		internal TaskCompletionSource Completed { get; } = NewSignal();
		protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
		{
			Interlocked.Increment(ref Requests);
			try { return await send(request, cancellationToken); }
			finally { Completed.TrySetResult(); }
		}
	}

	private sealed class BlockingCancellationHandler(TaskCompletionSource entered, TaskCompletionSource canceled) : HttpMessageHandler
	{
		protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
		{
			entered.TrySetResult();
			try
			{
				await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
				return new HttpResponseMessage(HttpStatusCode.OK);
			}
			catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
			{
				canceled.TrySetResult();
				throw;
			}
		}
	}

	private static class InterlockedExtensions
	{
		internal static void Max(ref int location, int value)
		{
			var observed = Volatile.Read(ref location);
			while (value > observed)
			{
				var prior = Interlocked.CompareExchange(ref location, value, observed);
				if (prior == observed) return;
				observed = prior;
			}
		}
	}
}
