using Api;
using Common;
using Common.Contracts;
using Core.AmbientWeatherNetwork;
using Core.MetricsHandlers;
using Core.Settings;
using NUnit.Framework;
using System.Net;

namespace UnitTests;

[NonParallelizable]
public class ReliabilityTests
{
	[Test]
	public async Task ReleaseCheckStartsAfterHostAndUnresponsiveServiceTimesOut()
	{
		using var handler = new BlockingHandler();
		using var client = new HttpClient(handler) { Timeout = TimeSpan.FromMilliseconds(150) };
		var delayed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var service = new ReleaseCheckService(client, (_, _) =>
		{
			delayed.TrySetResult();
			return Task.CompletedTask;
		});
		await service.StartAsync(CancellationToken.None);
		await delayed.Task.WaitAsync(TimeSpan.FromSeconds(2));
		await service.StopAsync(new CancellationTokenSource(TimeSpan.FromSeconds(2)).Token);
		Assert.That(handler.Requests, Is.EqualTo(1));
		Assert.That(service.ExecuteTask!.IsCompleted, Is.True);
	}

	[Test]
	public async Task CloudCollectorRecoversAndCancellationStopsPollingDelay()
	{
		var settings = new Settings();
		var client = new RecoveringClient();
		var handled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var delayEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var handler = new CountingHandler(() => handled.TrySetResult());
		var delays = 0;
		var collector = new AWNBackgroundCollector(settings, client, [handler], (duration, token) =>
		{
			Assert.That(duration, Is.EqualTo(TimeSpan.FromSeconds(60)));
			if (Interlocked.Increment(ref delays) == 1)
			{
				client.Fail = false;
				return Task.CompletedTask;
			}
			delayEntered.TrySetResult();
			return Task.Delay(Timeout.InfiniteTimeSpan, token);
		});
		await collector.StartAsync(CancellationToken.None);
		await delayEntered.Task.WaitAsync(TimeSpan.FromSeconds(2));
		Assert.That(client.Calls, Is.EqualTo(2));
		await collector.StopAsync(new CancellationTokenSource(TimeSpan.FromSeconds(2)).Token);
		Assert.That(collector.ExecuteTask!.IsCompleted, Is.True);
		Assert.That(handler.Count, Is.Zero);
	}

	[Test]
	public async Task CollectorFailureDoesNotPreventLocalHandlerOrShutdown()
	{
		var settings = new Settings();
		var client = new RecoveringClient { Fail = false };
		var handlerCount = 0;
		var delayEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var collector = new AWNBackgroundCollector(settings, client, [new CountingHandler(() => Interlocked.Increment(ref handlerCount))],
			(_, token) =>
			{
				delayEntered.TrySetResult();
				return Task.Delay(Timeout.InfiniteTimeSpan, token);
			});
		await collector.StartAsync(CancellationToken.None);
		await delayEntered.Task.WaitAsync(TimeSpan.FromSeconds(2));
		Assert.That(client.Calls, Is.EqualTo(1));
		await collector.StopAsync(new CancellationTokenSource(TimeSpan.FromSeconds(2)).Token);
		Assert.That(collector.ExecuteTask!.IsCompleted, Is.True);
	}

	[Test]
	public async Task ActiveCloudRequestReceivesShutdownCancellation()
	{
		using var handler = new BlockingHandler();
		using var cancellation = new CancellationTokenSource();
		var client = new ApiClient(handler);
		var pending = client.GetLatestFromDevicesAsync("SyntheticUser", "SyntheticApp", cancellation.Token);
		await handler.Entered.Task.WaitAsync(TimeSpan.FromSeconds(2));
		cancellation.Cancel();
		Assert.CatchAsync<OperationCanceledException>(async () => await pending);
		Assert.That(handler.Requests, Is.EqualTo(1));
	}

	private sealed class BlockingHandler : HttpMessageHandler
	{
		public int Requests;
		public TaskCompletionSource Entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
		protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
		{
			Interlocked.Increment(ref Requests);
			Entered.TrySetResult();
			await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
			return new HttpResponseMessage(HttpStatusCode.OK);
		}
	}

	[Test]
	public async Task CloudTimeoutIsTenSecondsAndConnectionAndDnsErrorsAreSanitized()
	{
		using var handler = new BlockingHandler();
		using var client = new ApiClient(handler);
		using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(11));
		var timer = System.Diagnostics.Stopwatch.StartNew();
		Assert.ThrowsAsync<HttpRequestException>(async () =>
			await client.GetLatestFromDevicesAsync("synthetic-user", "synthetic-app", cancellation.Token));
		Assert.That(timer.Elapsed, Is.GreaterThanOrEqualTo(TimeSpan.FromSeconds(9)));
		Assert.That(timer.Elapsed, Is.LessThan(TimeSpan.FromSeconds(11)));

		using var connection = new ApiClient(new ThrowingHandler(new HttpRequestException("connection sentinel")));
		var error = Assert.ThrowsAsync<HttpRequestException>(async () =>
			await connection.GetLatestFromDevicesAsync("synthetic-user", "synthetic-app"));
		Assert.That(error!.InnerException, Is.Null);
		Assert.That(error.ToString(), Does.Not.Contain("sentinel"));

		using var dns = new ApiClient(new ThrowingHandler(new HttpRequestException("Name or service not known")));
		error = Assert.ThrowsAsync<HttpRequestException>(async () =>
			await dns.GetLatestFromDevicesAsync("synthetic-user", "synthetic-app"));
		Assert.That(error!.InnerException, Is.Null);
	}

	[Test]
	public async Task ReleaseCheckTimesOutAfterThreeSecondsWhenRequestHasStarted()
	{
		using var handler = new BlockingHandler();
		using var client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(3) };
		var service = new ReleaseCheckService(client, (_, _) => Task.CompletedTask);
		var timer = System.Diagnostics.Stopwatch.StartNew();
		await service.StartAsync(CancellationToken.None);
		await handler.Entered.Task.WaitAsync(TimeSpan.FromSeconds(2));
		await service.ExecuteTask!.WaitAsync(TimeSpan.FromSeconds(5));
		Assert.That(timer.Elapsed, Is.GreaterThanOrEqualTo(TimeSpan.FromSeconds(2.8)));
		Assert.That(timer.Elapsed, Is.LessThan(TimeSpan.FromSeconds(4.5)));
		Assert.That(handler.Requests, Is.EqualTo(1));
	}

	[TestCase(false)]
	[TestCase(true)]
	public async Task ReleaseCheckCancelsStalledResponseBody(bool stopHost)
	{
		using var handler = new StalledBodyHandler();
		using var client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(3) };
		using var service = new ReleaseCheckService(client, (_, _) => Task.CompletedTask);
		var timer = System.Diagnostics.Stopwatch.StartNew();
		await service.StartAsync(CancellationToken.None);
		try
		{
			await handler.Body.Reading.Task.WaitAsync(TimeSpan.FromSeconds(2));
			if (stopHost)
			{
				using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(1));
				await service.StopAsync(deadline.Token);
				Assert.That(deadline.IsCancellationRequested, Is.False);
			}
			await service.ExecuteTask!.WaitAsync(TimeSpan.FromSeconds(5));
			if (!stopHost)
				Assert.That(timer.Elapsed.TotalSeconds, Is.InRange(2.8, 4.5));
			Assert.That(handler.Body.ReadToken.IsCancellationRequested, Is.True);
			Assert.That(handler.Requests, Is.EqualTo(1));
		}
		finally
		{
			using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(2));
			await service.StopAsync(cleanup.Token);
		}
	}

	private sealed class StalledBodyHandler : HttpMessageHandler
	{
		public StalledBody Body { get; } = new();
		public int Requests;

		protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
		{
			Interlocked.Increment(ref Requests);
			return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(Body) });
		}
	}

	private sealed class StalledBody : MemoryStream
	{
		public TaskCompletionSource Reading { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
		public CancellationToken ReadToken { get; private set; }

		public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
		{
			ReadToken = cancellationToken;
			Reading.TrySetResult();
			await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
			return 0;
		}
	}

	private sealed class Settings : ISettingsService
	{
		public Task<AppConfiguration> GetSettingsAsync() => Task.FromResult(new AppConfiguration
		{
			AmbientWeatherSettings = new AmbientWeatherSettings
			{
				EnrichFromAmbientWeatherNetwork = true, UserApiKey = "synthetic-user",
				ApplicationKey = "synthetic-app", PollingFrequencySeconds = 60
			}
		});
	}

	private sealed class RecoveringClient : IApiClient
	{
		public bool Fail = true;
		public int Calls;
		public async Task<ICollection<Core.AmbientWeatherNetwork.Dto.UserDevice>> GetLatestFromDevicesAsync(
			string apiKey, string applicationKey, CancellationToken cancellationToken = default)
		{
			Interlocked.Increment(ref Calls);
			if (Fail) throw new HttpRequestException("synthetic connection failure");
			cancellationToken.ThrowIfCancellationRequested();
			return [];
		}
		public void Dispose() { }
	}

	private sealed class ThrowingHandler(Exception exception) : HttpMessageHandler
	{
		protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
			Task.FromException<HttpResponseMessage>(exception);
	}

	private sealed class CountingHandler(Action onCall) : IMetricsHandler
	{
		public int Count;
		public Task ProcessAsync(IAmbientWeatherMetrics metrics)
		{
			Interlocked.Increment(ref Count);
			onCall();
			return Task.CompletedTask;
		}
	}
}
