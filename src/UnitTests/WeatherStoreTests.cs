using Common.Contracts;
using Common.Validation;
using Core.AmbientWeatherNetwork.Dto;
using Core.Weather;
using Newtonsoft.Json;
using NUnit.Framework;
using System.Globalization;
using Local = Common.Contracts.AmbientWeatherMetricsPostRequest;

namespace UnitTests;

internal sealed class WeatherClock : TimeProvider
{
	internal DateTimeOffset Now = new(2026, 12, 28, 12, 0, 0, TimeSpan.Zero);
	internal long Ticks;
	public override DateTimeOffset GetUtcNow() => Now;
	public override long GetTimestamp() => Ticks;
	public override long TimestampFrequency => TimeSpan.TicksPerSecond;
	public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.FindSystemTimeZoneById("Pacific/Auckland");
	internal void Advance(double seconds)
	{
		Now = Now.AddSeconds(seconds);
		Ticks += TimeSpan.FromSeconds(seconds).Ticks;
	}
	internal string Date(int offset = 0) => Now.AddSeconds(offset).ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
	internal Device Cloud(int milliseconds = 0) => JsonConvert.DeserializeObject<Device>(
		$$"""{"mac":"cloud","dateutc":{{Now.ToUnixTimeMilliseconds() + milliseconds}},"humidity":55,"hourlyrainin":1}""")!;
}

public class WeatherStoreTests
{
	private WeatherClock _clock = null!;
	private WeatherStore _store = null!;
	private static readonly StationId Site = new("test");
	private StationView View => _store.Read(Site)!;
	private IngestResult Send(Local data, int delay = 0) => _store.Ingest(_store.Prepare(data, _clock.Date(-delay)));

	[SetUp]
	public void Start()
	{
		_clock = new();
		_store = new(new() { Stations = [new() { Id = Site.Value, SingleSenderLocal = true, CloudMac = "cloud" }] }, _clock);
	}

	[Test, SetCulture("fr-FR")]
	public void QuantitiesAndUnverifiedReports()
	{
		var commit = Send(new()
		{
			TempF = 32, WindSpeedMph = 10, WindDir = 360, DailyRainIn = 1, BaromAbsIn = 1, HourlyRainIn = 1,
			SoilHum1 = 0, WindGustMph_Interval = 4, Relay2 = (BoolEnum)2, Leak1 = LeakSensorState.LossOfCommunication,
			Lightning_Distance = 27.123456789123456789m, CO2 = -1, PM25_24h = float.NaN, BattRain = 0
		}).Commit!;
		var local = View.Local!;
		Assert.That(commit.Stamp.ObservedUtc, Is.EqualTo(_clock.Now));
		Assert.That(local.Get(Fields.TempF).Current, Is.EqualTo(new Celsius(0)));
		Assert.That(local.Get(Fields.WindSpeedMph).Current!.Value.Value, Is.EqualTo(4.4704).Within(1e-12));
		Assert.That(local.Get(Fields.WindDir).Current, Is.EqualTo(new Degrees(360)));
		Assert.That(local.Get(Fields.DailyRainIn).Current, Is.EqualTo(new Millimetres(25.4)));
		Assert.That(local.Get(Fields.LocalHourlyRainIn).Current, Is.EqualTo(new Millimetres(25.4)));
		Assert.That(local.Get(Fields.BaromAbsIn).Current, Is.EqualTo(new Hectopascals(33.86389)));
		Assert.That(local.Get(Fields.SoilHum1).Current, Is.EqualTo(new Percent(0)));
		Assert.That(local.Get(Fields.WindGustMph_Interval).Current, Is.Null);
		Assert.That(local.Get(Fields.WindGustMph_Interval).LastValid!.Reason, Is.EqualTo(Reason.UnresolvedUnit));
		Assert.That(local.Get(Fields.Relay2).State, Is.EqualTo(Validity.Invalid));
		Assert.That(local.Get(Fields.Leak1).Health, Is.EqualTo(Health.LossOfCommunication));
		Assert.That(local.Get(Fields.Leak1).Availability, Is.EqualTo(Availability.Offline));
		Assert.That(local.Get(Fields.Lightning_Distance).Current!.Value.Raw, Is.EqualTo(27.123456789123456789m));
		Assert.That(local.LastStrike, Is.Null);
		Assert.That(local.Get(Fields.CO2).State, Is.EqualTo(Validity.Invalid));
		Assert.That(local.Get(Fields.PM25_24h).State, Is.EqualTo(Validity.Invalid));
		Assert.That(local.BatteryHealth, Is.EqualTo(Health.Unknown));
		Assert.Throws<ArgumentException>(() => local.Get(Fields.CloudHourlyRainIn));
		Assert.Throws<ArgumentNullException>(() => local.Get<Celsius>(null!));
		var uv = Fields.Normalize(3.75, commit.Stamp, MeasurementKind.NonNegative, v => new UvIndex(v));
		Assert.That(uv!.Value, Is.EqualTo(new UvIndex(3.75)));
		Assert.That(Fields.Normalize(double.MaxValue, commit.Stamp, MeasurementKind.Positive,
			v => new Hectopascals(v), 33.86389)!.Reason, Is.EqualTo(Reason.Overflow));
	}

	[Test]
	public void WorkedExampleRetainsHistoricalEvidenceAndPublishesOnlyChanges()
	{
		Assert.That(View, Is.Null);
		var packet = new Local { Humidity = 42, DailyRainIn = 0, Lightning_Time = 1797998187 };
		var first = Send(packet).Commit!;
		var before = View;
		Assert.That(before.Identity, Is.EqualTo(IdentityQuality.Administrative));
		Assert.That(before.Cloud, Is.Null);
		Assert.That(first, Is.SameAs(before.Commit));
		Assert.That(first.Station, Is.EqualTo(Site));
		Assert.That(first.Source, Is.EqualTo(Source.Local));
		Assert.That(first.Version, Is.EqualTo(1));
		Assert.That(first.Changes.OfType<FieldChange<Percent>>().Single().LatestDated!.Value, Is.EqualTo(new Percent(42)));
		_clock.Advance(60);
		var second = Send(new() { TempF = 50, Humidity = 101 }).Commit!;
		Assert.That(second.Changes.Select(c => c.Key), Is.EquivalentTo(new FieldKey[] { Fields.TempF, Fields.Humidity }));
		var humidity = View.Local!.Get(Fields.Humidity);
		Assert.That(humidity.State, Is.EqualTo(Validity.Invalid));
		Assert.That(humidity.Current, Is.Null);
		Assert.That(humidity.LastValid!.Stamp, Is.SameAs(first.Stamp));
		Assert.That(View.Local!.Presence.Contains(Fields.DailyRainIn), Is.False);
		Assert.That(View.Local.Get(Fields.DailyRainIn).Current, Is.EqualTo(new Millimetres(0)));
		_clock.Advance(120);
		Assert.That(View.Local!.Get(Fields.DailyRainIn).Freshness, Is.EqualTo(Freshness.Stale));
		Assert.That(View.Local.Get(Fields.TempF).Current, Is.EqualTo(new Celsius(10)));
		_clock.Advance(60);
		var replay = Send(packet, 240);
		Assert.That(replay.Older, Is.EqualTo(1));
		Assert.That(replay.Duplicate, Is.EqualTo(2));
		Assert.That(replay.Commit!.ContactChanged, Is.True);
		Assert.That(replay.Commit.Changes, Is.Empty);
		Assert.That(replay.Commit.EventChange, Is.Null);
		Assert.That(View.Local!.LastObservation, Is.SameAs(second.Stamp));
		Assert.That(View.Local.ContactAge, Is.EqualTo(TimeSpan.Zero));
		Assert.That(View.Local.Get(Fields.Humidity).Age, Is.EqualTo(TimeSpan.FromSeconds(240)));
		_store.Ingest(_store.Prepare(_clock.Cloud()));
		Assert.That(View.Cloud!.Get(Fields.Humidity).Current, Is.EqualTo(new Percent(55)));
		Assert.That(View.Cloud.Get(Fields.CloudHourlyRainIn).Current, Is.EqualTo(new MillimetresPerHour(25.4)));
		Assert.That(View.Local!.Get(Fields.Humidity).Current, Is.Null);
		_clock.Advance(60);
		Send(new() { Humidity = 49 });
		Assert.That(View.Local!.Get(Fields.Humidity).Current, Is.EqualTo(new Percent(49)));
		Assert.That(View.Local.LastStrike, Is.SameAs(first.EventChange));
		Assert.That(View.Local.DetectorHealth, Is.EqualTo(Health.Unknown));
		Assert.That(before.Local!.Get(Fields.Humidity).Current, Is.EqualTo(new Percent(42)));
		Assert.That(before.Version, Is.EqualTo(1));
	}

	[Test]
	public void SupplementsConflictAndUntimedUncertaintyRequireAdvancingRecovery()
	{
		var p = new Local { TempF = 40 };
		Send(p);
		Assert.That(Send(p with { Humidity = 12 }, 60).Advanced, Is.EqualTo(1));
		Assert.That(Send(p with { SoilHum10 = 88 }).Advanced, Is.EqualTo(1));
		Assert.That(Send(p with { TempF = 41 }).Conflicted, Is.EqualTo(1));
		Send(p);
		Assert.That(View.Local!.Get(Fields.TempF).State, Is.EqualTo(Validity.Conflict));
		Assert.That(View.Local.Get(Fields.TempF).Current, Is.Null);
		_clock.Advance(10);
		Send(p);
		var untimed = _store.Prepare(p, "2026-12-28T12:00:10Z");
		Assert.That(_store.Ingest(untimed).Untimed, Is.EqualTo(1));
		Assert.That(_store.Ingest(untimed).Commit, Is.Null);
		Send(p);
		var field = View.Local!.Get(Fields.TempF);
		Assert.That(field.Untimed!.Stamp.TimeIssue, Is.EqualTo(TimeIssue.UnsupportedOrMalformed));
		Assert.That(field.Current, Is.Null);
		_clock.Advance(1);
		Send(p);
		Assert.That(View.Local!.Get(Fields.TempF).TrustedTiming, Is.True);
		Assert.That(View.Local.Get(Fields.TempF).Untimed, Is.Null);
	}

	[Test]
	public void SkewReplayDelayAndClockChangesNeverRenewWeather()
	{
		var skew = _clock.Cloud(300000);
		var first = _store.Ingest(_store.Prepare(skew)).Commit!;
		Assert.That(first.Stamp.Quality, Is.EqualTo(TimestampState.ClockSkew));
		Assert.That(_store.Prepare(_clock.Cloud(300001)).Stamp.TimeIssue, Is.EqualTo(TimeIssue.ExcessiveFuture));
		Assert.That(_store.Prepare(new Local(), _clock.Date(301)).Stamp.TimeIssue, Is.EqualTo(TimeIssue.ExcessiveFuture));
		Assert.That(View.Cloud!.Get(Fields.Humidity).TrustedTiming, Is.False);
		_clock.Advance(240);
		Assert.That(View.Cloud!.Get(Fields.Humidity).Freshness, Is.EqualTo(Freshness.Stale));
		_clock.Advance(60);
		_store.Ingest(_store.Prepare(skew));
		Assert.That(View.Cloud!.Get(Fields.Humidity).LastValid!.Stamp, Is.SameAs(first.Stamp));
		_clock.Now = _clock.Now.AddHours(-1);
		Assert.That(View.Cloud.Get(Fields.Humidity).Current, Is.Null);
		Send(new() { TempF = 5 }, 181);
		Assert.That(View.Local!.Get(Fields.TempF).Freshness, Is.EqualTo(Freshness.Stale));
		_clock.Ticks = -1;
		Assert.That(View.Local!.Get(Fields.TempF).Age, Is.Null);
		Assert.That(View.Local.Get(Fields.TempF).Freshness, Is.EqualTo(Freshness.Unknown));
		_clock.Advance(301);
		Assert.That(View.Local!.Get(Fields.TempF).Age, Is.Null);
		Send(new() { TempF = 50 });
		Assert.That(View.Local!.Get(Fields.TempF).Current, Is.EqualTo(new Celsius(10)));
	}

	[Test]
	public void ConfiguredAgesApplyPerFamilyAndSource()
	{
		var store = new WeatherStore(new()
		{
			Local = new() { Seconds = 60, Families = new() { ["Humidity"] = 10 } },
			Cloud = new() { Families = new() { ["Rain"] = 20 } }
		}, _clock, 10);
		var local = store.Ingest(store.Prepare(new Local { TempF = 32, Humidity = 0 }, _clock.Date())).Commit!;
		var cloud = store.Ingest(store.Prepare(_clock.Cloud())).Commit!;
		_clock.Advance(20);
		Assert.That(store.Read(local.Station)!.Local!.Get(Fields.Humidity).Freshness, Is.EqualTo(Freshness.Stale));
		Assert.That(store.Read(local.Station)!.Local!.Get(Fields.TempF).Freshness, Is.EqualTo(Freshness.Fresh));
		Assert.That(store.Read(cloud.Station)!.Cloud!.Get(Fields.CloudHourlyRainIn).Freshness, Is.EqualTo(Freshness.Stale));
		_clock.Advance(40);
		Assert.That(store.Read(local.Station)!.Local!.Get(Fields.TempF).Freshness, Is.EqualTo(Freshness.Stale));
		Assert.That(store.Read(cloud.Station)!.Cloud!.Get(Fields.Humidity).Freshness, Is.EqualTo(Freshness.Fresh));
		_clock.Advance(30);
		Assert.That(store.Read(cloud.Station)!.Cloud!.Get(Fields.Humidity).Freshness, Is.EqualTo(Freshness.Stale));
	}

	[Test]
	public void OutOfOrderCompletionCannotRegressContactOrClearLaterUncertainty()
	{
		var earlier = _store.Prepare(new Local { TempF = 50 }, _clock.Date());
		var later = _store.Prepare(new Local { TempF = 60, Humidity = 0 });
		_store.Ingest(later);
		var result = _store.Ingest(earlier);
		Assert.That(result.Commit!.ContactChanged, Is.False);
		Assert.That(View.Local!.Contact, Is.SameAs(later.Stamp));
		Assert.That(View.Local.Get(Fields.TempF).Current, Is.Null);
		Assert.That(View.Local.Get(Fields.TempF).Untimed!.Stamp, Is.SameAs(later.Stamp));
		Assert.That(View.Local.Get(Fields.TempF).LastValid!.Stamp, Is.SameAs(earlier.Stamp));
		Assert.That(View.Local.Get(Fields.Humidity).Age, Is.Null);
		Assert.That(View.Local.Get(Fields.Humidity).Freshness, Is.EqualTo(Freshness.Unknown));
	}

	[Test]
	public void FutureEventHasIndependentSkewAndDoesNotRenewItsFirstReport()
	{
		var time = (ulong)_clock.Now.ToUnixTimeSeconds();
		Send(new() { Lightning_Time = time + 301 });
		Assert.That(View.Local!.LastStrike, Is.Null);
		_clock.Advance(1);
		Send(new() { Lightning_Time = time + 301 });
		var strike = View.Local!.LastStrike!;
		Assert.That(strike.Time.Quality, Is.EqualTo(TimestampState.ClockSkew));
		_clock.Advance(301);
		Send(new() { Lightning_Time = time + 301 });
		Assert.That(View.Local!.LastStrike, Is.SameAs(strike));
	}

	[Test]
	public void IndependentStrikeHistoryAndDetectorReturn()
	{
		var p = new Local { Lightning_Time = 1797998187, Lightning_Distance = 27, Lightning_Day = 3, Batt_Lightning = 0 };
		var strike = Send(p).Commit!.EventChange!;
		Assert.That(strike.Distance!.Value.Unit, Is.EqualTo(DistanceUnit.Kilometres));
		Assert.That(strike.Distance.Value.Kilometres, Is.Null);
		_clock.Advance(60);
		Assert.That(Send(p).Commit!.EventChange, Is.Null);
		_clock.Advance(60);
		Send(new() { TempF = 42 });
		Assert.That(View.Local!.Presence.Contains(Fields.Batt_Lightning), Is.False);
		_clock.Advance(60);
		Send(new() { Lightning_Day = 0, Batt_Lightning = 0 });
		Assert.That(View.Local!.LastStrike, Is.SameAs(strike));
		Assert.That(View.Local.Get(Fields.Lightning_Day).Current, Is.Zero);
		var later = p with { Lightning_Time = p.Lightning_Time + 1, Lightning_Distance = null };
		var delayed = Send(later, 150).Commit!;
		Assert.That(delayed.Changes, Is.Empty);
		Assert.That(delayed.EventChange!.Distance, Is.Null);
		Send(new() { Lightning_Distance = 3 });
		Assert.That(View.Local!.LastStrike!.Distance, Is.Null);
		Send(later with { Lightning_Distance = 2 });
		Assert.That(View.Local!.LastStrike!.Distance!.Value.Raw, Is.EqualTo(2));
		Send(later with { Lightning_Distance = 4 });
		Assert.That(View.Local!.LastStrike!.DistanceConflict, Is.True);
		Send(p);
		Send(p with { Lightning_Time = ulong.MaxValue });
		Assert.That(View.Local!.LastStrike!.FirstReport, Is.SameAs(delayed.Stamp));
		var cloud = _clock.Cloud() with { Lightning_Time = 1797998187123, Lightning_Distance = 1 };
		_store.Ingest(_store.Prepare(cloud));
		Assert.That(View.Cloud!.LastStrike!.Time.Utc.ToUnixTimeMilliseconds(), Is.EqualTo(1797998187123));
		Assert.That(View.Cloud.LastStrike.Distance!.Value.Unit, Is.EqualTo(DistanceUnit.Miles));
	}

	[Test]
	public void FailedMergeCannotPublishPreparedFieldsOrAdmitStation()
	{
		var packet = _store.Prepare(new Local { TempF = 10, UV = 1, DailyRainIn = 5, Lightning_Time = 123 }, _clock.Date());
		// An inconsistent presence set fails validation after all fields have been staged.
		var invalid = packet with { Presence = packet.Presence.Remove(Fields.TempF) };
		Assert.Throws<InvalidOperationException>(() => _store.Ingest(invalid));
		Assert.That(View, Is.Null);
		Send(new() { TempF = 1 }, 2);
		var before = View;
		Assert.Throws<InvalidOperationException>(() => _store.Ingest(invalid));
		Assert.That(View.Snapshot, Is.SameAs(before.Snapshot));
		Assert.That(View.Commit, Is.SameAs(before.Commit));
		Assert.That(View.Local!.LastStrike, Is.Null);
	}

	[Test]
	public async Task BarrierRacesReadOnlyWholeVersions()
	{
		using var barrier = new Barrier(3);
		var local = _store.Prepare(new Local { TempF = 32, Humidity = 77 }, _clock.Date());
		var cloud = _store.Prepare(_clock.Cloud());
		Task<CommittedChangeSet> Writer(WeatherObservation packet) => Task.Run(() =>
		{
			Assert.That(barrier.SignalAndWait(TimeSpan.FromSeconds(10)), Is.True);
			return _store.Ingest(packet).Commit!;
		});
		var a = Writer(local);
		var b = Writer(cloud);
		Assert.That(barrier.SignalAndWait(TimeSpan.FromSeconds(10)), Is.True);
		var racing = View;
		var commits = await Task.WhenAll(a, b);
		Assert.That(commits.Select(c => c.Version), Is.EquivalentTo(new long[] { 1, 2 }));
		if (racing != null)
		{
			Assert.That(racing.Commit, Is.SameAs(commits.Single(c => c.Version == racing.Version)));
			Assert.That(new[] { racing.Local, racing.Cloud }.Count(s => s != null), Is.EqualTo(racing.Version));
			foreach (var stream in new[] { racing.Local, racing.Cloud }.OfType<StreamView>())
				Assert.That(stream.Presence.Count, Is.EqualTo(2));
		}
		Assert.That(View.Version, Is.EqualTo(2));
		Assert.That(View.Local!.Get(Fields.Humidity).Current, Is.EqualTo(new Percent(77)));
		Assert.That(View.Cloud!.Get(Fields.Humidity).Current, Is.EqualTo(new Percent(55)));
		Assert.That(a.Result.Stamp, Is.SameAs(local.Stamp));
		Assert.That(b.Result.Stamp, Is.SameAs(cloud.Stamp));
	}
}
