using Common.Contracts;
using Core.Safety;
using Core.Weather;
using NUnit.Framework;

namespace UnitTests;

public sealed partial class SafetyTests
{
	[Test]
	public void EveryCommittedVersionMatchesIndependentHistoryReplay()
	{
		// The oracle rescans raw one-second samples. It never calls the
		// evaluator or shares its queue, hold deadlines or recovery state.
		Gust();
		_settings.Rules["gust"] = new(true, 5, 1, 2, 25 * .44704, 10 * .44704, 2, 4, 40 * .44704);
		Start();
		var history = new List<(int Rh, int Mph)>();
		bool Expected(bool gust)
		{
			var lastTrip = -1;
			for (int j = 0; j < history.Count; j++)
			{
				var (rh, speed) = history[j];
				bool trigger = gust
					? speed >= 40 || speed >= 25 && history.Skip(Math.Max(0, j - 3)).Take(Math.Min(3, j)).Any(h => h.Mph >= 25)
					: rh >= 80;
				if (trigger) lastTrip = j;
			}
			var eligible = lastTrip == -1 ? 0 : lastTrip + (gust ? 5 : 3) + 1;
			bool Low(int j) => gust ? history[j].Mph <= 10 : history[j].Rh <= 70;
			for (int j = eligible + 1; j < history.Count; j++)
				if (Low(j - 1) && Low(j)) return true;
			return false;
		}

		var random = new Random(701);
		for (int i = 0; i < 240; i++)
		{
			int rh = i % 24 < 9 ? 70 : random.Next(66, 84);
			int mph = i % 24 < 9 ? 10 : random.Next(7, 42);
			history.Add((rh, mph));
			_clock.Advance(1);
			Send(rh, mph);
			Assert.That(_worker.Read().IsSafe, Is.False);
			_worker.Step(_disk!);
			var actual = _worker.Read();
			Assert.That(actual.ProcessedVersion, Is.EqualTo(i + 1));
			Assert.That(actual.StationVersion, Is.EqualTo(i + 1));
			Assert.That(actual.IsSafe, Is.EqualTo(Expected(false) && Expected(true)), $"version {i + 1}");
			Assert.That(actual.Reasons.Length == 0, Is.EqualTo(actual.IsSafe));
			Assert.That(_disk!.Generation, Is.AtLeast(2));
		}
	}

	[TestCase("wind")]
	[TestCase("humidity")]
	[TestCase("rain")]
	[TestCase("dewSpread")]
	[TestCase("gust")]
	public void InclusiveBoundariesAndHysteresis(string rule)
	{
		// In each row larger raw numbers indicate increasing hazard. For
		// spread, use RH at fixed 20 C and compare in the opposite direction.
		double Limit(int raw) => rule switch
		{
			"dewSpread" => 20 - Dew(raw),
			"rain" => raw * 25.4,
			"wind" or "gust" => raw * .44704,
			_ => raw
		};
		static double Dew(int raw)
		{
			var g = Math.Log(raw / 100d) + 17.62 * 20 / (243.12 + 20);
			return 243.12 * g / (17.62 - g);
		}
		string field = rule switch
		{
			"wind" => "WindSpeedMph", "gust" => "WindGustMph", "rain" => "HourlyRainIn",
			"dewSpread" => "TempF", _ => "Humidity"
		};
		_settings.RequiredSensors[field] = new(10);
		if (rule == "rain") _settings.RequiredSensors["DailyRainIn"] = new(10);
		if (rule != "humidity") _settings.Rules["humidity"] = new(false);
		_settings.Rules[rule] = new(true, 2, 1, 2, Limit(80), Limit(70), rule == "gust" ? 2 : 0,
			rule == "gust" ? 3 : 0, rule == "gust" ? Limit(90) : null, rule == "rain" ? 1 : null);
		Decision Sample(int x) => Next(humidity: x, gust: x, rain: x, wind: x);
		Start();
		Assert.That(Sample(71).IsSafe, Is.False);
		Assert.That(Sample(70).IsSafe, Is.False);
		Assert.That(Sample(69).IsSafe, Is.True);
		Assert.That(Sample(79).IsSafe, Is.True);
		if (rule == "gust") Assert.That(Sample(80).IsSafe, Is.True);
		Assert.That(Sample(80).IsSafe, Is.False);
		Assert.That(Sample(81).IsSafe, Is.False);
		Reason(Sample(69), "minimum_hold");
		Assert.That(Sample(69).IsSafe, Is.False);
		Assert.That(Sample(70).IsSafe, Is.False);
		Assert.That(Sample(71).IsSafe, Is.False);
		Assert.That(Sample(69).IsSafe, Is.False);
		Assert.That(Sample(70).IsSafe, Is.True);
		if (rule == "gust") Reason(Sample(90), "gust_high");
	}

	[Test]
	public void MismatchedOrUncomputablePairVetoesEvenWithSuppliedDew()
	{
		_settings.RequiredSensors["TempF"] = new(10);
		_settings.Rules["dewSpread"] = new(true, 2, 1, 2, 1, 3);
		Clear();
		_clock.Advance(1);
		_store.Ingest(_store.Prepare(new AmbientWeatherMetricsPostRequest { TempF = 68, DewPoint = 33 }, _clock.Date()));
		_worker.Step(_disk!);
		Reason(_worker.Read(), "pair_mismatch");
		Reason(Next(0), "pair_mismatch");
		Assert.That(_worker.Read().CalculatedDewPoint, Is.Null);
	}

	[Test]
	public void SelectedCloudRateZeroWetAndFailedPoll()
	{
		_settings.Source = "Cloud";
		_settings.RequiredSensors["HourlyRainIn"] = new(10);
		_settings.Rules["rain"] = new(true, 3, 1, 2, 25.4, 0);
		Start();
		Decision Rate(int inches)
		{
			_clock.Advance(1);
			var json = $$"""{"mac":"cloud","dateutc":{{_clock.Now.ToUnixTimeMilliseconds()}},"humidity":60,"hourlyrainin":{{inches}}}""";
			var dto = Newtonsoft.Json.JsonConvert.DeserializeObject<Core.AmbientWeatherNetwork.Dto.Device>(json)!;
			_store.Ingest(_store.Prepare(dto));
			_worker.Step(_disk!);
			return _worker.Read();
		}
		Assert.That(Rate(0).IsSafe, Is.False);
		Assert.That(Rate(0).IsSafe, Is.True);
		Reason(Rate(1), "rain_detected");
		_store.ReportLoss(Source.Cloud);
		Reason(_worker.Read(), "delivery_gap");
	}

	[Test]
	public void LocalRainCannotStartDryFromOnePositiveDailyBaselineOrOmittedHourly()
	{
		_settings.RequiredSensors["DailyRainIn"] = new(10);
		_settings.RequiredSensors["HourlyRainIn"] = new(10);
		_settings.Rules["rain"] = new(true, 4, 1, 2, 1, 0, DailyIncreaseMm: 25.4);
		Start();
		_clock.Advance(1);
		_store.Ingest(_store.Prepare(new AmbientWeatherMetricsPostRequest { DailyRainIn = 1, Humidity = 50 }, _clock.Date()));
		_worker.Step(_disk!);
		Reason(_worker.Read(), "missing");
		Reason(Next(daily: 1), "rain_detected");
		Reason(Next(daily: 2), "rain_detected");
		Reason(Next(daily: 2), "minimum_hold");
	}
}
