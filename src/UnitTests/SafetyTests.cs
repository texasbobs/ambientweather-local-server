using Common.Contracts;
using Core.Safety;
using Core.Weather;
using NUnit.Framework;

namespace UnitTests;

public sealed partial class SafetyTests
{
	private WeatherClock _clock = null!;
	private WeatherOptions _weather = null!;
	private WeatherStore _store = null!;
	private SafetySettings _settings = null!;
	private SafetyWorker _worker = null!;
	private Reservation? _disk;
	private DirectoryInfo _directory = null!;
	private Policy Policy => Policy.Create(_settings, _weather, true, 60);
	private string FileName => Path.Combine(_directory.FullName, "als-safety.bin");

	[SetUp]
	public void Setup()
	{
		_directory = Directory.CreateTempSubdirectory();
		_clock = new();
		_weather = new() { Stations = [new() { Id = "garden", SingleSenderLocal = true, CloudMac = "cloud" }] };
		_settings = new()
		{
			StationId = "garden", Source = "Local", Timing = new(20, 5, 5, 2, 1, 2, 10, 2),
			State = new(_directory.FullName, Guid.NewGuid(), 1),
			RequiredSensors = new() { ["Humidity"] = new(10) },
			Rules = new()
			{
				["humidity"] = new(true, 3, 1, 2, 80, 70), ["wind"] = new(false), ["rain"] = new(false),
				["gust"] = new(false), ["lightning"] = new(false), ["dewSpread"] = new(false)
			}
		};
	}

	[TearDown]
	public void Cleanup()
	{
		_disk?.Dispose();
		_worker?.Dispose();
		_directory.Delete(true);
	}

	private void Start(bool commission = true, StateIo? io = null)
	{
		var policy = Policy;
		if (commission) Reservation.Commission(policy, 0);
		_disk = Reservation.Open(policy, io);
		_store = new(_weather, _clock);
		_worker = new(policy, _store);
		Assert.That(_worker.Read().IsSafe, Is.False);
		_worker.Step(_disk);
		for (var second = 0; second < _disk.Guard; second++)
		{
			_clock.Advance(1);
			_worker.Step(_disk);
		}
	}

	private void Send(int humidity = 50, double gust = 0, double rain = 0, double daily = 0, int delay = 0, double wind = 0)
	{
		_store.Ingest(_store.Prepare(new AmbientWeatherMetricsPostRequest
		{
			Humidity = (short)humidity, TempF = 68, WindGustMph = (float)gust, WindSpeedMph = (float)wind, HourlyRainIn = (float)rain, DailyRainIn = (float)daily
		}, _clock.Date(-delay)));
	}

	private Decision Next(int humidity = 50, double gust = 0, double rain = 0, double daily = 0, double wind = 0)
	{
		_clock.Advance(1);
		Send(humidity, gust, rain, daily, wind: wind);
		_worker.Step(_disk!);
		return _worker.Read();
	}

	private void Clear()
	{
		Start();
		Assert.That(Next().IsSafe, Is.False);
		Assert.That(Next().IsSafe, Is.True);
	}

	private static void Reason(Decision decision, string code)
	{
		Assert.That(decision.IsSafe, Is.False);
		Assert.That(decision.Reasons.Select(v => v.Code), Does.Contain(code));
	}

	[Test]
	public void SelectedCloudRequiresItsOwnEvidenceAndSuccessfulResponse()
	{
		_settings.Source = "Cloud";
		_settings.RequiredSensors["HourlyRainIn"] = new(10);
		_settings.Rules["rain"] = new(true, 3, 1, 2, 30, 26);
		Start();
		for (var i = 0; i < 2; i++)
		{
			_clock.Advance(1);
			_store.Ingest(_store.Prepare(_clock.Cloud()));
			_worker.Step(_disk!);
		}
		Assert.That(_worker.Read().IsSafe, Is.True);
		Send(99);
		_worker.Step(_disk!);
		Assert.That(_worker.Read().IsSafe, Is.True);
		var pipeline = new WeatherPipeline(_store, []);
		pipeline.CheckCloudResponse(["cloud"]);
		Assert.That(_worker.Read().IsSafe, Is.True);
		pipeline.CheckCloudResponse(["another"]);
		Reason(_worker.Read(), "delivery_gap");
	}

	[Test]
	public void StalledWorkerAndDelayedObservationBothBlock()
	{
		Clear();
		_clock.Advance(1);
		Send();
		_clock.Advance(5);
		_worker.Step(_disk!);
		Reason(_worker.Read(), "evaluation_gap");
		_clock.Advance(5);
		Reason(_worker.Read(), "evaluation_gap");
	}

	[Test]
	public void InterveningNormalObservationCannotHideATrip()
	{
		Gust();
		Clear();
		for (int i = 0; i < 3; i++)
		{
			_clock.Advance(1);
			Send(gust: i < 2 ? 25 : 0);
		}
		for (int i = 0; i < 3; i++)
		{
			_worker.Step(_disk!);
			Assert.That(_worker.Read().IsSafe, Is.False);
		}
		Reason(_worker.Read(), "minimum_hold");
	}

	[Test]
	public void AdditionalRequiredSensorExpiresDespiteUnrelatedUpdates()
	{
		_settings.RequiredSensors["TempF"] = new(3);
		Clear();
		_clock.Advance(2);
		_store.Ingest(_store.Prepare(new AmbientWeatherMetricsPostRequest { Humidity = 50 }, _clock.Date()));
		_worker.Step(_disk!);
		Assert.That(_worker.Read().IsSafe, Is.True);
		_clock.Advance(1);
		Reason(_worker.Read(), "stale");
	}

	[Test]
	public void MissingStateDoesNotStartOrRepairItself()
	{
		_store = new(_weather, _clock);
		_worker = new(Policy, _store);
		Assert.That(Directory.GetFiles(_directory.FullName), Is.Empty);
		Assert.Throws<StateFault>(() => Reservation.Open(Policy));
		Assert.That(Directory.GetFiles(_directory.FullName), Is.Empty);
	}

	[Test]
	public void ControlledBurstHasBoundedRetentionAndRequiresNewRecovery()
	{
		var process = System.Diagnostics.Process.GetCurrentProcess();
		foreach (var enabled in new[] { false, true })
		{
			_clock = new();
			if (enabled) Start();
			else
			{
				_store = new(_weather, _clock);
				_clock.Advance(Policy.Guard);
			}
			var cpu = process.TotalProcessorTime;
			var allocated = GC.GetAllocatedBytesForCurrentThread();
			var times = new double[256];
			double flush = 0;
			double drainMs = 0;
			for (var i = 0; i < times.Length; i++)
			{
				var begin = System.Diagnostics.Stopwatch.GetTimestamp();
				Send(i == 32 || i >= 192 ? 90 : 50);
				times[i] = System.Diagnostics.Stopwatch.GetElapsedTime(begin).TotalMicroseconds;
			}
			Assert.That(_store.Read(new("garden"))!.Version, Is.EqualTo(256));
			if (enabled)
			{
				Reason(_worker.Read(), "delivery_gap");
				Assert.That(_worker.Retention, Is.EqualTo((64, 3L)));
				var drainStart = System.Diagnostics.Stopwatch.GetTimestamp();
				var write = System.Diagnostics.Stopwatch.GetTimestamp();
				_worker.Step(_disk!);
				flush = System.Diagnostics.Stopwatch.GetElapsedTime(write).TotalMilliseconds;
				Assert.That(_disk!.Generation, Is.EqualTo(3));
				for (var i = 1; i < 64; i++) _worker.Step(_disk!);
				var drain = System.Diagnostics.Stopwatch.GetElapsedTime(drainStart);
				Assert.That(drain, Is.LessThanOrEqualTo(TimeSpan.FromMilliseconds(5000)));
				drainMs = drain.TotalMilliseconds;
				Assert.That(_worker.Read().ProcessedVersion, Is.EqualTo(256));
				Assert.That(_worker.Read().IsSafe, Is.False);
				_clock.Advance(Policy.Guard);
				Assert.That(Next().IsSafe, Is.False);
				Assert.That(Next().IsSafe, Is.True);
			}
			Array.Sort(times);
			TestContext.Out.WriteLine($"Burst enabled={enabled} backlogDrain={drainMs:F1}ms flushStep={flush:F2}ms writes={_disk?.Generation - 2 ?? 0}, p50={times[128]:F1}us p99={times[253]:F1}us " +
				$"cpu={(process.TotalProcessorTime - cpu).TotalMilliseconds:F1}ms allocated={GC.GetAllocatedBytesForCurrentThread()-allocated}");
		}
	}

	[TestCase("lightning")]
	[TestCase("automatic")]
	[TestCase("source")]
	[TestCase("age")]
	[TestCase("missing")]
	[TestCase("count")]
	[TestCase("nan")]
	[TestCase("hysteresis")]
	[TestCase("empty")]
	[TestCase("disabledCloud")]
	[TestCase("progressTimeout")]
	[TestCase("deliveryAge")]
	public void InvalidPolicyCannotArm(string defect)
	{
		var rule = _settings.Rules["humidity"];
		switch (defect)
		{
			case "lightning": _settings.Rules["lightning"] = new(true); break;
			case "automatic": _weather.Stations = []; break;
			case "source": _settings.Source = "1"; break;
			case "age": _settings.RequiredSensors["Humidity"] = new(0); break;
			case "missing": _settings.RequiredSensors.Clear(); break;
			case "count": _settings.Timing = _settings.Timing with { ClearObservations = 1 }; break;
			case "nan": _settings.Rules["humidity"] = rule with { Trip = double.NaN }; break;
			case "hysteresis": _settings.Rules["humidity"] = rule with { Clear = 80 }; break;
			case "empty": _settings.Rules["humidity"] = new(false); break;
			case "disabledCloud": _settings.Source = "Cloud"; break;
			case "progressTimeout": _settings.Timing = _settings.Timing with { EvaluationGapSeconds = 6 }; break;
			case "deliveryAge": _settings.Timing = _settings.Timing with { DeliverySeconds = 6 }; break;
		}
		Assert.Catch(() => Policy.Create(_settings, _weather, false, 60));
	}

	[Test]
	public void HysteresisAndRecoveryRequireAdvancingEvidenceBeyondHold()
	{
		Clear();
		Assert.That(Next(79).IsSafe, Is.True);
		Reason(Next(80), "humidity_high");
		Reason(Next(70), "minimum_hold");
		Reason(Next(70), "minimum_hold");
		Assert.That(Next(70).IsSafe, Is.False);
		Reason(Next(70), "recovering");
		Reason(Next(71), "hysteresis");
		Reason(Next(70), "recovering");
		Send(70);
		_worker.Step(_disk!);
		Assert.That(_worker.Read().IsSafe, Is.False);
		Assert.That(Next(70).IsSafe, Is.True);
	}

	private void Gust(double? immediate = 15)
	{
		_settings.RequiredSensors["WindGustMph"] = new(10);
		_settings.Rules["gust"] = new(true, 3, 1, 2, 10, 6, 2, 4, immediate);
	}

	[Test]
	public void DurableSafetyStatePreservesUnionOfOutstandingHazards()
	{
		Gust();
		Clear();
		var decision = Next(95, 40);
		Reason(decision, "humidity_high");
		Reason(decision, "gust_high");
		Assert.That(_disk!.OutstandingHolds, Is.EquivalentTo(new[] { "humidity/humidity_high", "gust/gust_high" }));
	}

	[Test]
	public void NativeGustUsesOpenLeftWindowAndDistinctInstants()
	{
		Gust(null);
		Clear();
		Assert.That(Next(gust: 60).IsSafe, Is.True);
		Send(gust: 60);
		_worker.Step(_disk!);
		Assert.That(_worker.Read().IsSafe, Is.True);
		_clock.Advance(3);
		Assert.That(Next(gust: 25).IsSafe, Is.True);
		Assert.That(Next(gust: 1).IsSafe, Is.True);
		Reason(Next(gust: 25), "gust_high");
		Reason(Next(), "minimum_hold");
	}

	[Test]
	public void SimultaneousSevereGustAndHumidityBothTrip()
	{
		Gust();
		Clear();
		var decision = Next(80, 40);
		Reason(decision, "gust_high");
		Reason(decision, "humidity_high");
	}

	[Test]
	public void WindAndDewUseIndependentCanonicalInputs()
	{
		_settings.RequiredSensors["TempF"] = new(10);
		_settings.RequiredSensors["WindSpeedMph"] = new(10);
		_settings.Rules["wind"] = new(true, 3, 1, 2, 4, 2);
		_settings.Rules["dewSpread"] = new(true, 3, 1, 2, 1, 3);
		Clear();
		Assert.That(_worker.Read().CalculatedDewPoint!.Celsius, Is.EqualTo(9.255).Within(.01));
		var decision = Next(100, wind: 10);
		Reason(decision, "wind_high");
		Reason(decision, "dew_spread_low");
		Assert.That(decision.CalculatedDewPoint!.Celsius, Is.EqualTo(20).Within(.001));
	}

	[Test]
	public void DailyBaselineIncreaseResetAndHourlyRain()
	{
		_settings.RequiredSensors["DailyRainIn"] = new(10);
		_settings.RequiredSensors["HourlyRainIn"] = new(10);
		_settings.Rules["rain"] = new(true, 3, 1, 2, .1, 0, DailyIncreaseMm: .1);
		Start();
		Reason(Next(), "counter_uncertain");
		Assert.That(Next().IsSafe, Is.False);
		Assert.That(Next().IsSafe, Is.True);
		Reason(Next(daily: .01), "rain_detected");
		Reason(Next(), "counter_uncertain");
		Reason(Next(rain: .01), "rain_detected");
	}

	[Test]
	public void RetainsTransientHazardAcrossOtherSourceAndClear()
	{
		Clear();
		_clock.Advance(1);
		Send(98);
		_store.Ingest(_store.Prepare(_clock.Cloud()));
		_clock.Advance(1);
		Send();
		Reason(_worker.Read(), "delivery_pending");
		for (var i = 0; i < 3; i++) _worker.Step(_disk!);
		Reason(_worker.Read(), "minimum_hold");
		Assert.That(_worker.Read().ProcessedVersion, Is.EqualTo(5));
	}

	[Test]
	public void OlderDiscardAndLostUploadRevokeWithoutNeedingNewVersion()
	{
		Clear();
		Send(100, delay: 1);
		Reason(_worker.Read(), "delivery_gap");
		_worker.Step(_disk!);
		Reason(_worker.Read(), "delivery_gap");
		_store.ReportLoss(Source.Local);
		Reason(_worker.Read(), "delivery_gap");
	}

	[Test]
	public void OverrunDoesNotBlockIngestionOrAllowStalePermission()
	{
		Clear();
		for (int i = 0; i < 65; i++) Send();
		Reason(_worker.Read(), "delivery_gap");
		_worker.Step(_disk!);
		Reason(_worker.Read(), "delivery_gap");
		Assert.That(_store.Read(new("garden"))!.Version, Is.EqualTo(67));
	}

	[Test]
	public void ExpiryIsStrictEvenBetweenWakes()
	{
		_settings.RequiredSensors["Humidity"] = new(3);
		Clear();
		_clock.Advance(3);
		Reason(_worker.Read(), "stale");
		Send();
		_worker.Step(_disk!);
		Reason(_worker.Read(), "stale");
	}

	[TestCase(10)]
	[TestCase(-10)]
	public void ClockFaultLatches(int delta)
	{
		Clear();
		_clock.Now = _clock.Now.AddSeconds(delta);
		Reason(_worker.Read(), "clock_fault");
		_clock.Now = _clock.Now.AddSeconds(-delta);
		Reason(_worker.Read(), "delivery_gap");
	}

	[Test]
	public void InvalidAndConflictingReportsCannotInheritClearance()
	{
		Clear();
		Send(51);
		_worker.Step(_disk!);
		Reason(_worker.Read(), "conflict");
		Reason(Next(101), "invalid");
		_worker.Revoke();
		Reason(_worker.Read(), "stopping");
	}

	[Test]
	public void CrashBeforeDequeueStillRequiresFullGuardAndRecovery()
	{
		Clear();
		_clock.Advance(1);
		Send(90);
		_disk!.Dispose();
		_worker.Dispose();
		_clock.Advance(3600);
		Start(false);
		Reason(_worker.Read(), "initializing");
		Assert.That(Next().IsSafe, Is.False);
		Assert.That(Next().IsSafe, Is.True);
	}

	[Test]
	public void MissingExclusiveMismatchedAndCorruptStateFailClosed()
	{
		var policy = Policy;
		Assert.That(Assert.Throws<StateFault>(() => Reservation.Open(policy))!.Code, Is.EqualTo("state_missing"));
		Reservation.Commission(policy, 40);
		Assert.Throws<IOException>(() => Reservation.Commission(policy, 0));
		using (var disk = Reservation.Open(policy))
		{
			Assert.That(disk.Guard, Is.EqualTo(40));
			Assert.Throws<IOException>(() => Reservation.Open(policy));
		}
		_settings.State = _settings.State with { Revision = 2 };
		Assert.That(Assert.Throws<StateFault>(() => Reservation.Open(Policy))!.Code, Is.EqualTo("state_mismatch"));
		var bytes = File.ReadAllBytes(FileName);
		bytes[500] ^= 1;
		File.WriteAllBytes(FileName, bytes);
		Assert.That(Assert.Throws<StateFault>(() => Reservation.Open(policy))!.Code, Is.EqualTo("state_corrupt"));
	}
}
