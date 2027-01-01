using Api.Alpaca;
using Common.Contracts;
using Core.MetricsHandlers;
using Core.Safety;
using Core.Weather;
using NUnit.Framework;

namespace UnitTests;

public sealed partial class SafetyTests
{
	[Test]
	public void PrePublicationRequestCancellationDoesNotAdvanceSafetyFaultGeneration()
	{
		Start();
		var before = _store.Capture(false).Fault;
		using var disconnected = new CancellationTokenSource();
		disconnected.Cancel();
		var pipeline = new WeatherPipeline(_store, []);

		Assert.ThrowsAsync<OperationCanceledException>(() => pipeline.ProcessAsync(
			new AmbientWeatherMetricsPostRequest { Humidity = 50 }, null, disconnected.Token));

		Assert.That(_store.Capture(false).Fault, Is.EqualTo(before));
	}

	private sealed class ControlledSource(WeatherStore store) : IStationFeedSource
	{
		internal StationFeed Feed = null!;
		internal readonly Queue<Publication> Pending = new();
		internal Action? OnProject;
		public void Attach(StationFeed feed) => store.Attach(Feed = feed);
		public Cursor Capture(bool dequeue)
		{
			if (!dequeue || Pending.Count == 0) return store.Capture(dequeue);
			return store.Capture(false) with { Next = Pending.Dequeue() };
		}
		public StationView Project(Entry entry, Instant now)
		{
			OnProject?.Invoke();
			return store.Project(entry, now);
		}
	}

	private ControlledSource StartControlledClear()
	{
		var policy = Policy;
		Reservation.Commission(policy, 0);
		_disk = Reservation.Open(policy);
		_store = new(_weather, _clock);
		var source = new ControlledSource(_store);
		_worker = new(policy, source);
		_worker.Step(_disk);
		for (var second = 0; second < policy.Guard; second++)
		{
			_clock.Advance(1);
			_worker.Step(_disk);
		}
		Assert.That(Next().IsSafe, Is.False);
		Assert.That(Next().IsSafe, Is.True);
		return source;
	}

	[TestCase(4.999, true)]
	[TestCase(5.0, false)]
	[TestCase(5.001, false)]
	public void ProgressDeadlineIsStrictAtFiveSeconds(double elapsed, bool expectedSafe)
	{
		StartControlledClear();
		_clock.Advance(elapsed);
		var decision = _worker.Read();
		Assert.That(decision.IsSafe, Is.EqualTo(expectedSafe));
		if (!expectedSafe) Reason(decision, "evaluation_gap");
	}

	[Test]
	public async Task StalledEvaluationAndLateCompletionCannotRenewExpiredProgress()
	{
		_settings.Timing = _settings.Timing with { StorageTimeoutSeconds = 10 };
		var source = StartControlledClear();
		using var entered = new ManualResetEventSlim();
		using var release = new ManualResetEventSlim();
		source.OnProject = () =>
		{
			entered.Set();
			if (!release.Wait(TimeSpan.FromSeconds(5))) throw new TimeoutException();
		};
		var step = Task.Run(() => _worker.Step(_disk!));
		try
		{
			Assert.That(entered.Wait(TimeSpan.FromSeconds(3)), Is.True);
			_clock.Advance(5);
			Reason(_worker.Read(), "evaluation_gap");
		}
		finally { release.Set(); }
		await step;
		source.OnProject = null;
		_worker.Step(_disk!);
		Assert.That(_worker.Read().IsSafe, Is.False);
		Reason(_worker.Read(), "evaluation_gap");
	}

	[Test]
	public void DelayedScheduledWakeCannotClearAnExpiredProgressDeadline()
	{
		StartControlledClear();
		Assert.That(_worker.Step(_disk!), Is.LessThanOrEqualTo(TimeSpan.FromSeconds(1)));
		_clock.Advance(5.001);
		_worker.Step(_disk!);
		Reason(_worker.Read(), "evaluation_gap");
		Assert.That(_worker.Read().IsSafe, Is.False);
	}

	[Test]
	public void UnevaluatedObservationsVetoSafeThroughOrderedBacklogRecovery()
	{
		StartControlledClear();
		_clock.Advance(1);
		Send(95);
		_clock.Advance(1);
		Send();
		Assert.That(_worker.Read().IsSafe, Is.False);
		_worker.Step(_disk!);
		Assert.That(_worker.Read().IsSafe, Is.False);
		_worker.Step(_disk!);
		Reason(_worker.Read(), "minimum_hold");
		Assert.That(_worker.Read().IsSafe, Is.False);
	}

	[Test]
	public void ReorderedVersionsAndLostWakeCannotAuthorize()
	{
		var policy = Policy;
		Reservation.Commission(policy, 0);
		_disk = Reservation.Open(policy);
		_store = new(_weather, _clock);
		var source = new ControlledSource(_store);
		_worker = new(policy, source);
		_worker.Step(_disk);
		_clock.Advance(3);
		Next();
		Assert.That(Next().IsSafe, Is.True);
		_clock.Advance(1);
		Send(97);
		var trip = _store.Capture(true).Next!.Value;
		_clock.Advance(1);
		Send();
		source.Pending.Enqueue(_store.Capture(true).Next!.Value);
		source.Pending.Enqueue(trip);
		Assert.That(source.Feed.Wake.Wait(0), Is.True);
		Assert.That(source.Feed.Wake.CurrentCount, Is.Zero);
		Reason(_worker.Read(), "delivery_pending");
		_worker.Step(_disk);
		Reason(_worker.Read(), "delivery_gap");
		Assert.Throws<StateFault>(() => _worker.Step(_disk));
		Reason(_worker.Read(), "delivery_gap");
	}

	[Test]
	public void RuleExceptionDuringConcurrentTripLatchesGlobalFault()
	{
		Gust();
		var policy = Policy;
		Reservation.Commission(policy, 0);
		_disk = Reservation.Open(policy);
		_store = new(_weather, _clock);
		_worker = new(policy, _store);
		_worker.Step(_disk);
		for (var second = 0; second < policy.Guard; second++)
		{
			_clock.Advance(1);
			_worker.Step(_disk);
		}
		Next();
		Assert.That(Next().IsSafe, Is.True);
		// Corrupt only this isolated fixture after policy admission. Force
		// a failed lookup in the first rule while humidity also crosses trip.
		var gust = Array.FindIndex(policy.Checks, c => c.Name == "gust");
		policy.Checks[gust] = policy.Checks[gust] with { Name = "unavailable" };
		Assert.Throws<KeyNotFoundException>(() => Next(95, 40));
		Reason(_worker.Read(), "internal_fault");
		_clock.Advance(1);
		Send();
		Reason(_worker.Read(), "internal_fault");
	}

	[Test]
	public void SelectedSourceSilenceCannotBeRenewedByAnotherSource()
	{
		_settings.Timing = _settings.Timing with { SilenceSeconds = 2 };
		Clear();
		_clock.Advance(2);
		_store.Ingest(_store.Prepare(_clock.Cloud()));
		_worker.Step(_disk!);
		Reason(_worker.Read(), "source_unavailable");
		Assert.That(Next().IsSafe, Is.False);
	}

	private sealed class FaultClock : WeatherClock
	{
		internal bool Throw;
		internal TimeZoneInfo Zone = TimeZoneInfo.Utc;
		public override TimeZoneInfo LocalTimeZone => Zone;
		public override DateTimeOffset GetUtcNow() => Throw ? throw new InvalidOperationException() : Now;
	}

	[TestCase("drift")]
	[TestCase("suspend")]
	[TestCase("regress")]
	[TestCase("oversleep")]
	public void DiscontinuousClockCannotRestoreAnEarlierTrue(string mode)
	{
		Clear();
		switch (mode)
		{
			case "drift":
				for (var i = 0; i < 3; i++)
				{
					_clock.Advance(1);
					_clock.Now = _clock.Now.AddMilliseconds(500);
					_worker.Step(_disk!);
					Assert.That(_worker.Read().IsSafe, Is.True);
				}
				_clock.Now = _clock.Now.AddMilliseconds(500);
				break;
			case "suspend": _clock.Now = _clock.Now.AddHours(2); break;
			case "regress": _clock.Ticks--; break;
			case "oversleep": _clock.Advance(15); break;
		}
		Reason(_worker.Read(), mode == "oversleep" ? "evaluation_gap" : "clock_fault");
		_worker.Step(_disk!);
		Assert.That(_worker.Read().IsSafe, Is.False);
		Assert.That(Next().IsSafe, Is.False);
	}

	[Test]
	public void ZoneDoesNotAffectUtcAndMissedProgressCannotHide()
	{
		var clock = new FaultClock();
		_clock = clock;
		Clear();
		clock.Zone = TimeZoneInfo.FindSystemTimeZoneById("Pacific/Auckland");
		Assert.That(_worker.Read().IsSafe, Is.True);
		clock.Advance(10);
		Reason(_worker.Read(), "evaluation_gap");
		Send();
		_worker.Step(_disk!);
		Assert.That(_worker.Read().IsSafe, Is.False);
		Assert.That(Next().IsSafe, Is.False);
	}

	[TestCase("read")]
	[TestCase("prepare")]
	[TestCase("handoff")]
	[TestCase("schedule")]
	public void InternalFaultVetoesButLeavesStoreUsable(string stage)
	{
		var clock = new FaultClock();
		_clock = clock;
		Clear();
		clock.Advance(1);
		var prepared = _store.Prepare(new AmbientWeatherMetricsPostRequest { Humidity = 95 }, clock.Date());
		clock.Throw = true;
		switch (stage)
		{
			case "read": Reason(_worker.Read(), "internal_fault"); break;
			case "prepare":
				var pipeline = new WeatherPipeline(_store, []);
				Assert.ThrowsAsync<InvalidOperationException>(() => pipeline.ProcessAsync(
					new AmbientWeatherMetricsPostRequest { Humidity = 95 }, clock.Date(), default));
				break;
			case "handoff":
				Assert.That(_store.Ingest(prepared).Disposition, Is.EqualTo(Disposition.Published));
				break;
			case "schedule": Assert.Throws<InvalidOperationException>(() => _worker.Step(_disk!)); break;
		}
		clock.Throw = false;
		Assert.That(_worker.Read().IsSafe, Is.False);
		clock.Advance(1);
		Send();
		Assert.That(_store.Read(new("garden"))!.Version, Is.GreaterThan(2));
		Assert.That(_worker.Read().IsSafe, Is.False);
	}

	[TestCase(true)]
	[TestCase(false)]
	public void MissingPublicationCannotBeAcknowledged(bool last)
	{
		Clear();
		_clock.Advance(1);
		Send(95);
		// Deliberately consume the hazard without delivering it to the evaluator.
		Assert.That(_store.Capture(true).Next, Is.Not.Null);
		Reason(_worker.Read(), "delivery_pending");
		if (last)
		{
			Assert.Throws<StateFault>(() => _worker.Step(_disk!));
			Reason(_worker.Read(), "delivery_gap");
		}
		else Reason(Next(), "delivery_gap");
	}

	private sealed class DelayedTelemetry : IMetricsHandler
	{
		internal readonly TaskCompletionSource Release = new(TaskCreationOptions.RunContinuationsAsynchronously);
		public Task ProcessAsync(IAmbientWeatherMetrics dto) =>
			dto.Humidity == 93 ? Release.Task : Task.FromException(new IOException());
	}

	[Test]
	public async Task ReversedAndFailedOutputsCannotConcealTransientTrip()
	{
		Clear();
		var output = new DelayedTelemetry();
		var pipeline = new WeatherPipeline(_store, [output]);
		Task<IngestResult> Upload(short humidity)
		{
			_clock.Advance(1);
			return pipeline.ProcessAsync(new AmbientWeatherMetricsPostRequest { Humidity = humidity }, _clock.Date(), default);
		}
		var first = Upload(93);
		Assert.That(first.IsCompleted, Is.False);
		try
		{
			Assert.That((await Upload(60)).Disposition, Is.EqualTo(Disposition.Published));
			_worker.Step(_disk!);
			Assert.That(_worker.Read().IsSafe, Is.False);
			_worker.Step(_disk!);
			Reason(_worker.Read(), "minimum_hold");
		}
		finally { output.Release.TrySetResult(); }
		await first;
		Reason(_worker.Read(), "minimum_hold");
	}

	[Test]
	public void LatePreparedHazardDoesNotOverwriteButRequiresFullGuard()
	{
		Clear();
		_clock.Advance(1);
		var older = _store.Prepare(new AmbientWeatherMetricsPostRequest { Humidity = 98 }, _clock.Date());
		Assert.That(Next().IsSafe, Is.True);
		var late = _store.Ingest(older);
		Assert.That(late.Older, Is.EqualTo(1));
		Reason(_worker.Read(), "delivery_gap");
		_worker.Step(_disk!);
		Reason(_worker.Read(), "delivery_gap");
	}

	[Test]
	public void ReconnectCannotChangeHoldsAndFinalReadSerializesDisconnect()
	{
		Clear();
		using var entered = new ManualResetEventSlim();
		using var release = new ManualResetEventSlim();
		var monitor = new SafetyMonitor(new("Test", "SafetyMonitor", 0, Guid.NewGuid()), () =>
		{
			entered.Set();
			if (!release.Wait(TimeSpan.FromSeconds(4))) throw new TimeoutException();
			return _worker.Read();
		});
		Reply Invoke(string method, string member, string id = "1") =>
			monitor.Invoke(method, member, new(new() { ["ClientID"] = id }));
		Invoke("PUT", "connect");
		var capture = Task.Run(() => Invoke("GET", "issafe"));
		Assert.That(entered.Wait(TimeSpan.FromSeconds(3)), Is.True);
		var disconnect = Task.Run(() => Invoke("PUT", "disconnect", "2"));
		_clock.Advance(1);
		Send(99);
		release.Set();
		Assert.That(capture.GetAwaiter().GetResult().Value, Is.False);
		Assert.That(disconnect.GetAwaiter().GetResult().ErrorNumber, Is.Zero);
		Assert.That(Invoke("GET", "issafe").ErrorNumber, Is.EqualTo(0x407));
		_worker.Step(_disk!);
		Reason(Next(), "minimum_hold");
		Invoke("PUT", "connect");
		Assert.That(Invoke("GET", "issafe").Value, Is.False);
		var state = (List<ObservingConditions.StateValue>)Invoke("GET", "devicestate").Value!;
		Assert.That(state.Single(s => s.Name == "IsSafe").Value, Is.False);
		_worker.Revoke();
		Invoke("PUT", "connect", "2");
		Assert.That(Invoke("GET", "issafe").Value, Is.False);
	}

	[TestCase(0)]
	[TestCase(1)]
	[TestCase(2)]
	public void UntimedSkewAndClockResetNeverRenewClearance(int mode)
	{
		Clear();
		_clock.Advance(1);
		var date = mode switch { 0 => null, 1 => _clock.Date(2), _ => _clock.Date(-100) };
		_store.Ingest(_store.Prepare(new AmbientWeatherMetricsPostRequest { Humidity = 50 }, date));
		_worker.Step(_disk!);
		Assert.That(_worker.Read().IsSafe, Is.False);
		_clock.Advance(2);
		_worker.Step(_disk!);
		Assert.That(_worker.Read().IsSafe, Is.False);
	}
}
