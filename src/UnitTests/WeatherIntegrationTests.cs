using Api;
using Api.Controllers;
using Common.Contracts;
using Core.AmbientWeatherNetwork;
using Core.AmbientWeatherNetwork.Dto;
using Core.MetricsHandlers;
using Core.MetricsHandlers.PrometheusMetrics;
using Core.Weather;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;
using System.Diagnostics;
using Local = Common.Contracts.AmbientWeatherMetricsPostRequest;

namespace UnitTests;

[NonParallelizable]
public class WeatherIntegrationTests
{
	private static AmbientWeatherMetricsController Controller(WeatherPipeline pipeline, string query) =>
		new(pipeline)
		{
			ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext
			{
				Request = { QueryString = new QueryString(query) }
			} }
		};

	[Test]
	public async Task DefaultDisabledStillPublishesAndHonorsConfiguration()
	{
		var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
		{
			["Weather:Stations:0:Id"] = "configured",
			["Weather:Stations:0:SingleSenderLocal"] = "true",
			["Weather:Local:Families:Humidity"] = "30"
		}).Build();
		var services = new ServiceCollection();
		services.AddWeather(config, 60, new global::Common.AppConfiguration().Observability.Metrics.Enabled);
		using var provider = services.BuildServiceProvider();
		Assert.That(provider.GetServices<IMetricsHandler>(), Is.Empty);
		var reader = provider.GetRequiredService<IWeatherReader>();
		Assert.That(reader, Is.SameAs(provider.GetRequiredService<IWeatherIngestor>()));
		var pipeline = provider.GetRequiredService<WeatherPipeline>();
		var controller = Controller(pipeline, "?dateutc=2026-01-02+03:04:05&humidity=44");
		Assert.That(await controller.GetAsync(new() { Humidity = 44 }), Is.TypeOf<EmptyResult>());
		var view = reader.Read(new("configured"))!;
		Assert.That(view.Local!.Get(Fields.Humidity).LastValid!.Value, Is.EqualTo(new Percent(44)));
		controller.Request.QueryString = new("?humidity=44&request.Humidity=99");
		Assert.That(await controller.GetAsync(new() { Humidity = 99 }), Is.TypeOf<BadRequestObjectResult>());
		Assert.That(reader.Read(new("configured"))!.Snapshot, Is.SameAs(view.Snapshot));
	}

	[Test]
	public void ConfigurationRejectsOverlapsAndInvalidLimits()
	{
		static void Reject(WeatherOptions options) =>
			Assert.Throws<ArgumentException>(() => new WeatherStore(options, TimeProvider.System));
		Reject(new() { Stations = [new() { Id = "a", LocalMac = "01:23:45:67:89:ab" },
			new() { Id = "b", LocalMac = "01-23-45-67-89-AB" }] });
		Reject(new() { Stations = [new() { Id = "a", SingleSenderLocal = true }, new() { Id = "a", CloudMac = "b" }] });
		Reject(new() { Stations = [new() { Id = "a", SingleSenderLocal = true }, new() { Id = "b", SingleSenderLocal = true }] });
		Reject(new() { Stations = [new() { Id = "a", SingleSenderLocal = true, LocalMac = "b" }] });
		Reject(new() { Stations = [new() { Id = new string('a', 65), SingleSenderLocal = true }] });
		Reject(new() { StationLimit = 65 });
		Reject(new() { StationLimit = 0 });
		Reject(new() { MetricIdentityLimit = 257 });
		Reject(new() { MetricIdentityLimit = 0 });
		Reject(new() { Local = new() { Seconds = double.NaN } });
		Reject(new() { Cloud = new() { Families = new() { ["UV"] = -1 } } });
		Reject(new() { Cloud = new() { Families = new() { ["Humidity11"] = 20 } } });
	}

	[Test]
	public void IdentitiesAreBoundedIndependentAndStartEmptyAfterRemapping()
	{
		var clock = new WeatherClock();
		var store = new WeatherStore(new(), clock);
		IngestResult Push(IAmbientWeatherMetrics packet) => store.Ingest(store.Prepare(packet, clock.Date()));
		Assert.That(Push(new Local { Mac = "unseen" }).Disposition, Is.EqualTo(Disposition.Empty));
		Assert.That(Push(clock.Cloud() with { Mac = null }).Disposition, Is.EqualTo(Disposition.Unassigned));
		Assert.That(Push(new Local { Mac = "xxSECRET", PassKey = "secret", UV = 1 }).Commit, Is.Null);
		Assert.That(Push(new Local { Mac = new string('a', 65), UV = 1 }).Commit, Is.Null);
		Assert.That(store.Stations, Is.Empty);
		var anon = Push(new Local { UV = 0, PassKey = "synthetic" }).Commit!;
		Assert.That(store.Read(anon.Station)!.Identity, Is.EqualTo(IdentityQuality.Provisional));
		var local = Push(new Local { UV = 1, Mac = "01:23:45:67:89:ab" }).Commit!;
		Assert.That(Push(new Local { UV = 1, Mac = "0123456789AB" }).Commit!.Station, Is.EqualTo(local.Station));
		var cloud = Push(clock.Cloud() with { Mac = "0123456789AB" }).Commit!;
		Assert.That(cloud.Station, Is.Not.EqualTo(local.Station));
		Assert.That(store.Stations.Length, Is.EqualTo(3));
		Assert.That(local.Station.Value, Does.Not.Contain("0123456789"));
		store = new(new() { Stations = [new() { Id = "one", LocalMac = "x" }] }, clock);
		Assert.That(store.Stations.Length, Is.EqualTo(1));
		Assert.That(Push(new Local { UV = 1 }).Disposition, Is.EqualTo(Disposition.Unassigned));
		Assert.That(Push(new Local { UV = 1, Mac = "x" }).Commit!.Version, Is.EqualTo(1));
		store = new(new() { Stations = [new() { Id = "one", LocalMac = "y" }] }, clock);
		Assert.That(store.Read(new("one")), Is.Null);
		Assert.That(Push(new Local { UV = 1, Mac = "x" }).Commit, Is.Null);
	}

	private sealed class FailFirst(WeatherStore store) : IWeatherIngestor
	{
		private int _calls;
		public WeatherObservation Prepare(IAmbientWeatherMetrics dto, string? rawDate) => store.Prepare(dto, rawDate);
		public IngestResult Ingest(WeatherObservation packet) =>
			++_calls == 1 ? throw new InvalidOperationException("SYNTHETIC") : store.Ingest(packet);
	}

	private sealed class Output : IMetricsHandler
	{
		public int Calls;
		public Task ProcessAsync(IAmbientWeatherMetrics metrics)
		{
			Calls++;
			throw new InvalidOperationException("SYNTHETIC");
		}
	}

	[Test]
	public async Task CoreFailureStopsOutputsButOutputFailureDoesNotAffectCoreOrOtherDevices()
	{
		var clock = new WeatherClock();
		var store = new WeatherStore(new(), clock);
		var output = new Output();
		var pipeline = new WeatherPipeline(new FailFirst(store), [output]);
		var controller = Controller(pipeline, "?tempf=50");
		var failure = await controller.GetAsync(new() { TempF = 50 });
		Assert.That(((StatusCodeResult)failure).StatusCode, Is.EqualTo(500));
		Assert.That(store.Stations, Is.Empty);
		Assert.That(output.Calls, Is.Zero);
		Assert.That(await controller.GetAsync(new() { TempF = 50 }), Is.TypeOf<EmptyResult>());
		Assert.That(store.Read(store.Stations.Single())!.Local!.Get(Fields.TempF).Untimed!.Value, Is.EqualTo(new Celsius(10)));
		var missing = clock.Cloud() with { Mac = null };
		using var collector = new AWNBackgroundCollector(null!, null!, new WeatherPipeline(new FailFirst(store), [output]), Task.Delay);
		await collector.ProcessDevicesAsync([new() { LastData = clock.Cloud() },
			new() { LastData = missing, MacAddress = "fallback" }, new() { LastData = clock.Cloud() }], default);
		Assert.That(missing.Mac, Is.Null);
		Assert.That(output.Calls, Is.EqualTo(3));
		Assert.That(store.Stations.Length, Is.EqualTo(3));
		foreach (var view in store.Stations.Select(store.Read).Where(s => s!.Cloud != null))
			Assert.That(view!.Cloud!.Get(Fields.Humidity).Current, Is.EqualTo(new Percent(55)));
		Assert.ThrowsAsync<OperationCanceledException>(() => collector.ProcessDevicesAsync(
			[new() { LastData = clock.Cloud() }], new CancellationToken(true)));
	}

	private sealed class DelayedOutput : IMetricsHandler
	{
		internal readonly TaskCompletionSource Release = new(TaskCreationOptions.RunContinuationsAsynchronously);
		public Task ProcessAsync(IAmbientWeatherMetrics metrics) => Release.Task;
	}

	private sealed class CancellingOutput(CancellationTokenSource disconnected, Action<IAmbientWeatherMetrics> completed) : IMetricsHandler
	{
		public Task ProcessAsync(IAmbientWeatherMetrics metrics)
		{
			disconnected.Cancel();
			completed(metrics);
			return Task.CompletedTask;
		}
	}

	private sealed class CancelDuringPreparation(WeatherStore store, CancellationTokenSource disconnected) : IWeatherIngestor
	{
		public WeatherObservation Prepare(IAmbientWeatherMetrics dto, string? rawDate)
		{
			var packet = store.Prepare(dto, rawDate);
			disconnected.Cancel();
			return packet;
		}
		public IngestResult Ingest(WeatherObservation packet) => store.Ingest(packet);
	}

	[Test]
	public void CancellationBeforePreparationDoesNotPublishOrTriggerLossHandoff()
	{
		var clock = new WeatherClock();
		var store = new WeatherStore(new(), clock);
		using var disconnected = new CancellationTokenSource();
		disconnected.Cancel();
		var handoffs = 0;
		var output = new Output();
		var pipeline = new WeatherPipeline(store, [output], _ => handoffs++);

		Assert.ThrowsAsync<OperationCanceledException>(() =>
			pipeline.ProcessAsync(new Local { TempF = 50 }, clock.Date(), disconnected.Token));

		Assert.That(store.Stations, Is.Empty);
		Assert.That(handoffs, Is.Zero);
		Assert.That(output.Calls, Is.Zero);
	}

	[Test]
	public void CancellationAfterPreparationButBeforePublicationLeavesStateAndHandoffsUntouched()
	{
		var clock = new WeatherClock();
		var store = new WeatherStore(new(), clock);
		using var disconnected = new CancellationTokenSource();
		var handoffs = 0;
		var output = new Output();
		var pipeline = new WeatherPipeline(new CancelDuringPreparation(store, disconnected), [output], _ => handoffs++);

		Assert.ThrowsAsync<OperationCanceledException>(() =>
			pipeline.ProcessAsync(new Local { TempF = 50 }, clock.Date(), disconnected.Token));

		Assert.That(store.Stations, Is.Empty);
		Assert.That(handoffs, Is.Zero);
		Assert.That(output.Calls, Is.Zero);
	}

	[Test]
	public async Task CancellationAfterPublicationCompletesSafetyHandoffAndEveryIntegrationOutput()
	{
		var clock = new WeatherClock();
		var store = new WeatherStore(new(), clock);
		using var disconnected = new CancellationTokenSource();
		var handedOff = new List<CommittedChangeSet>();
		var outputs = new List<IAmbientWeatherMetrics>();
		var first = new CancellingOutput(disconnected, outputs.Add);
		var second = new CancellingOutput(disconnected, outputs.Add);
		var pipeline = new WeatherPipeline(store, [first, second], handedOff.Add);

		var result = await pipeline.ProcessAsync(new Local { TempF = 50 }, clock.Date(), disconnected.Token);

		Assert.That(result.Disposition, Is.EqualTo(Disposition.Published));
		Assert.That(result.Commit, Is.Not.Null);
		Assert.That(store.Read(result.Commit!.Station)!.Local!.Get(Fields.TempF).Current, Is.EqualTo(new Celsius(10)));
		Assert.That(handedOff, Has.Count.EqualTo(1));
		Assert.That(handedOff[0], Is.SameAs(result.Commit));
		Assert.That(outputs, Has.Count.EqualTo(2));
		Assert.That(outputs, Is.All.SameAs(outputs[0]));
	}

	[Test]
	public async Task WaitingForOutputDoesNotBlockOtherWritersOrReaders()
	{
		var clock = new WeatherClock();
		var store = new WeatherStore(new(), clock);
		var delay = new DelayedOutput();
		var pipeline = new WeatherPipeline(store, [delay]);
		var pending = pipeline.ProcessAsync(new Local { TempF = 32 }, clock.Date(), default);
		try
		{
			Assert.That(pending.IsCompleted, Is.False);
			await Task.Run(() =>
			{
				var id = store.Stations.Single();
				Assert.That(store.Read(id)!.Version, Is.EqualTo(1));
				var next = store.Ingest(store.Prepare(new Local { Humidity = 33 }, clock.Date()));
				Assert.That(next.Commit!.Version, Is.EqualTo(2));
			}).WaitAsync(TimeSpan.FromSeconds(5));
		}
		finally
		{
			delay.Release.TrySetResult();
		}
		var first = (await pending).Commit!;
		Assert.That(first.Version, Is.EqualTo(1));
		Assert.That(first.Changes.Single().Key, Is.SameAs(Fields.TempF));
	}

	[Test]
	public async Task LegacyGaugesRetainPacketOrderWithIndependentBudgets()
	{
		var clock = new WeatherClock();
		var store = new WeatherStore(new() { StationLimit = 1 }, clock);
		var metrics = new PrometheusHandler(2);
		var pipeline = new WeatherPipeline(store, [metrics]);
		var local = new Local { Mac = "phase3-order", TempF = 32, StationType = "xxSynthetic", PassKey = "synthetic" };
		var first = await pipeline.ProcessAsync(local, clock.Date(), default);
		await pipeline.ProcessAsync(local with { TempF = 68 }, clock.Date(-1), default);
		Assert.That(store.Read(first.Commit!.Station)!.Local!.Get(Fields.TempF).Current, Is.EqualTo(new Celsius(0)));
		double Gauge(string mac) => AmbientWeatherPrometheusMetrics.Temperature.WithLabels("outdoor", mac, "none", "local").Value;
		Assert.That(Gauge(local.Mac), Is.EqualTo(68));
		var full = await pipeline.ProcessAsync(local with { Mac = "phase3-other" }, clock.Date(), default);
		Assert.That(full.Disposition, Is.EqualTo(Disposition.CapacityExceeded));
		Assert.That(Gauge("phase3-other"), Is.EqualTo(32));
		await pipeline.ProcessAsync(local with { StationType = "other", TempF = 50 }, clock.Date(1), default);
		Assert.That(metrics.IdentityCount, Is.EqualTo(2));
		Assert.That(store.Read(first.Commit.Station)!.Local!.Get(Fields.TempF).Current, Is.EqualTo(new Celsius(10)));
		await pipeline.ProcessAsync(local with { TempF = 41 }, clock.Date(2), default);
		Assert.That(Gauge(local.Mac), Is.EqualTo(41));
	}

	[Test]
	public async Task HardLimitsAllowBothStreamsAndProtectConfiguredSlots()
	{
		var clock = new WeatherClock();
		var options = new WeatherOptions
		{
			StationLimit = 64, MetricIdentityLimit = 256,
			Stations = Enumerable.Range(0, 64).Select(i => new StationBinding
			{
				Id = $"site-{i}", LocalMac = $"bound-{i}", CloudMac = $"bound-{i}"
			}).ToArray()
		};
		var store = new WeatherStore(options, clock);
		var metrics = new PrometheusHandler(options.MetricIdentityLimit);
		var pipeline = new WeatherPipeline(store, [metrics]);
		foreach (var site in options.Stations)
		{
			await pipeline.ProcessAsync(new Local { Mac = site.LocalMac, TempF = 32 }, clock.Date(), default);
			await pipeline.ProcessAsync(clock.Cloud() with { Mac = site.CloudMac }, null, default);
		}
		for (var i = 0; i < 140; i++)
		{
			var result = await pipeline.ProcessAsync(new Local { Mac = $"overflow-{i}", UV = 0 }, clock.Date(), default);
			Assert.That(result.Disposition, Is.EqualTo(Disposition.Unassigned));
		}
		Assert.That(metrics.IdentityCount, Is.EqualTo(256));
		Assert.That(store.Stations.Length, Is.EqualTo(64));
		foreach (var id in store.Stations)
		{
			var view = store.Read(id)!;
			Assert.That(view.Version, Is.EqualTo(2));
			Assert.That(view.Local!.Get(Fields.TempF).Current, Is.EqualTo(new Celsius(0)));
			Assert.That(view.Cloud!.Get(Fields.Humidity).Current, Is.EqualTo(new Percent(55)));
		}
	}

	[TestCase(false)]
	[TestCase(true)]
	public async Task SaturatedWorkload(bool enabled)
	{
		var clock = new WeatherClock();
		var store = new WeatherStore(new(), clock);
		var metrics = new PrometheusHandler();
		var pipeline = new WeatherPipeline(store, enabled ? [metrics] : []);
		var local = new Local { Mac = "workload", TempF = 32, Humidity = 0 };
		const int burst = 1000;
		var first = await pipeline.ProcessAsync(local, clock.Date(-burst), default);
		var id = first.Commit!.Station;
		var heap = GC.GetTotalMemory(true);
		var rss = Environment.WorkingSet;
		var timer = Stopwatch.StartNew();
		var drops = 0;
		using var barrier = new Barrier(4);
		var workers = Enumerable.Range(0, 4).Select(worker => Task.Run(async () =>
		{
			Assert.That(barrier.SignalAndWait(TimeSpan.FromSeconds(10)), Is.True);
			for (var i = 1; i <= burst; i++)
			{
				if (worker == 0)
				{
					var view = store.Read(id)!;
					Assert.That(view.Commit.Version, Is.EqualTo(view.Version));
					Assert.That(view.Local!.Get(Fields.TempF).LastValid!.Stamp, Is.SameAs(view.Local.Get(Fields.Humidity).LastValid!.Stamp));
				}
				else if (worker == 1)
				{
					var update = await pipeline.ProcessAsync(local with { TempF = i, Humidity = (short)(i % 100) },
						clock.Date(-burst + i), default);
					Assert.That(update.Commit!.Version, Is.EqualTo(i + 1));
					Assert.That(update.Commit.Changes.Length, Is.EqualTo(2));
				}
				else
				{
					var churn = await pipeline.ProcessAsync(new Local { Mac = $"churn-{worker}-{i}", UV = 2 }, clock.Date(), default);
					if (churn.Disposition == Disposition.CapacityExceeded) Interlocked.Increment(ref drops);
					else Assert.That(churn.Commit!.Changes.Length, Is.EqualTo(1));
				}
			}
		})).ToArray();
		await Task.WhenAll(workers);
		clock.Advance(1);
		var priorHumidity = store.Read(id)!.Local!.Get(Fields.Humidity).LastValid;
		var last = await pipeline.ProcessAsync(local with { TempF = 50, Humidity = null }, clock.Date(), default);
		timer.Stop();
		Assert.That(last.Commit!.Version, Is.EqualTo(burst + 2));
		Assert.That(last.Commit.Changes.Length, Is.EqualTo(1));
		Assert.That(store.Read(id)!.Local!.Get(Fields.Humidity).LastValid, Is.SameAs(priorHumidity));
		Assert.That(store.Read(id)!.Local!.Get(Fields.TempF).Current, Is.EqualTo(new Celsius(10)));
		Assert.That(store.Stations.Length, Is.EqualTo(16));
		Assert.That(store.Stations.Select(store.Read).All(v => v!.Local != null && v.Cloud == null && v.Commit.Changes.Length <= 155), Is.True);
		Assert.That(drops, Is.EqualTo(2 * burst - 15));
		Assert.That(metrics.IdentityCount, Is.EqualTo(enabled ? 64 : 0));
		TestContext.Progress.WriteLine($"Workload enabled={enabled} writes={3 * burst + 2} reads={burst} drops={drops} " +
			$"tuples={metrics.IdentityCount} elapsed={timer.ElapsedMilliseconds}ms heap={heap}->{GC.GetTotalMemory(true)} RSS={rss}->{Environment.WorkingSet}");
	}
}
