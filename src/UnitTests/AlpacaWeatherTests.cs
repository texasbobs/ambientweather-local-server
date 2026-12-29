using Api.Alpaca;
using Common.Contracts;
using Core.Weather;
using NUnit.Framework;
using static Api.Alpaca.ObservingConditions;

namespace UnitTests;

public class AlpacaWeatherTests
{
	private WeatherClock _clock = null!;
	private WeatherStore _store = null!;
	private ObservingConditions _local = null!;
	private ObservingConditions _cloud = null!;

	[SetUp]
	public void SetUp()
	{
		_clock = new();
		_store = new(new() { Stations = [new() { Id = "station", SingleSenderLocal = true, CloudMac = "cloud" }] }, _clock);
		_local = Connect(Source.Local);
		_cloud = Connect(Source.Cloud);
	}

	private ObservingConditions Connect(Source source)
	{
		var device = new ObservingConditions(new(new("ALS", "ObservingConditions", 0, Guid.NewGuid()), new("station"), source), _store);
		device.Invoke("PUT", "connect", new([]));
		return device;
	}

	private static Reply Get(ObservingConditions device, string member, string sensor = "") =>
		device.Invoke("GET", member, new(new() { ["SensorName"] = sensor }));

	private void Publish(AmbientWeatherMetricsPostRequest report, int delay = 0) =>
		_store.Ingest(_store.Prepare(report, _clock.Date(-delay)));

	private Dictionary<string, object> State() =>
		((List<StateValue>)Get(_local, "devicestate").Value!).ToDictionary(v => v.Name, v => v.Value);

	[Test]
	public void MagnusRequiresOneFreshTrustedOutdoorPair()
	{
		Publish(new() { TempF = 68, Humidity = 50 });
		Assert.That(Get(_local, "dewpoint").Value, Is.EqualTo(9.255).Within(.01));
		Assert.That(Get(_local, "sensordescription", "dewpoint").Value, Does.Contain("Magnus"));
		_clock.Advance(1);
		Publish(new() { Humidity = 60 });
		Assert.That(Get(_local, "dewpoint").ErrorNumber, Is.EqualTo(0x500));
		Publish(new() { TempF = 68 });
		Assert.That(Get(_local, "dewpoint").ErrorNumber, Is.Zero);
		_clock.Advance(180);
		Assert.That(Get(_local, "dewpoint").ErrorNumber, Is.EqualTo(0x500));
		Publish(new() { TempF = 68, Humidity = 0 });
		Assert.That(Get(_local, "dewpoint").ErrorNumber, Is.EqualTo(0x500));
	}

	[Test]
	public void UnitsChannelsAndSources()
	{
		Publish(new()
		{
			TempF = 68, DewPoint = 32, Humidity = 70, WindSpeedMph = 10, WindDir = 270, BaromAbsIn = 30,
			BaromRelIn = 31, HourlyRainIn = 2, WindGustMph = 20, TempInF = 100
		});
		Assert.That(Get(_cloud, "humidity").ErrorNumber, Is.EqualTo(0x500));
		_store.Ingest(_store.Prepare(_clock.Cloud()));
		Assert.That(Get(_cloud, "humidity").Value, Is.EqualTo(55));
		Assert.That(Get(_cloud, "temperature").ErrorNumber, Is.EqualTo(0x500));
		Assert.That(Get(_cloud, "rainrate").Value, Is.EqualTo(25.4));
		var state = State();
		Assert.That(state, Has.Count.EqualTo(7));
		Assert.That(state["TimeStamp"], Is.EqualTo(_clock.Now.UtcDateTime));
		Assert.That(state["Temperature"], Is.EqualTo(20));
		Assert.That(state["DewPoint"], Is.EqualTo(0));
		Assert.That(state["Humidity"], Is.EqualTo(70));
		Assert.That(state["Pressure"], Is.EqualTo(1015.9167).Within(1e-8));
		Assert.That(state["WindSpeed"], Is.EqualTo(4.4704).Within(1e-8));
		Assert.That(state["WindDirection"], Is.EqualTo(270));
		foreach (var name in new[] { "rainrate", "windgust", "cloudcover", "skybrightness", "skyquality", "skytemperature", "starfwhm" })
		{
			Assert.That(Get(_local, name).ErrorNumber, Is.EqualTo(0x400));
			Assert.That(Get(_local, "sensordescription", name).ErrorNumber, Is.EqualTo(0x400));
			Assert.That(Get(_local, "timesincelastupdate", name).ErrorNumber, Is.EqualTo(0x400));
		}
	}

	[Test]
	public void CurrentRequiresTrustedDatedEvidenceAndAgeUsesLastValidObservation()
	{
		Reply Age(string name = "") => Get(_local, "timesincelastupdate", name);
		Assert.That(State(), Is.Empty);
		Assert.That(Age().Value, Is.EqualTo(-1));
		Assert.That(Age("Temperature").Value, Is.EqualTo(-1));
		Assert.That(Age("PRIVATE").ErrorNumber, Is.EqualTo(0x401));
		Assert.That(Get(_local, "sensordescription", "").ErrorNumber, Is.EqualTo(0x401));
		Assert.That(Get(_local, "sensordescription", "Pressure").ErrorNumber, Is.Zero);
		Publish(new() { Humidity = 0, TempF = 32, BaromRelIn = 29 }, 20);
		Assert.That(Get(_local, "humidity").Value, Is.EqualTo(0));
		Assert.That(State()["TimeStamp"], Is.EqualTo(_clock.Now.AddSeconds(-20).UtcDateTime));
		Assert.That(Get(_local, "pressure").ErrorNumber, Is.EqualTo(0x500));
		Publish(new() { Humidity = 101, WindSpeedMph = 5 }, 5);
		Assert.That(Age("hUmIdItY").Value, Is.EqualTo(20));
		Assert.That(Age().Value, Is.EqualTo(5));
		Assert.That(Get(_local, "humidity").ErrorNumber, Is.EqualTo(0x500));
		Assert.That(State().ContainsKey("Humidity"), Is.False);
		Assert.That(State().ContainsKey("TimeStamp"), Is.False);
		_clock.Advance(160);
		Assert.That(Age("temperature").Value, Is.EqualTo(180));
		Assert.That(Get(_local, "temperature").ErrorNumber, Is.EqualTo(0x500));
		_store.Ingest(_store.Prepare(new AmbientWeatherMetricsPostRequest { DewPoint = 55, TempF = 60 }));
		Assert.That(Age("dewpoint").Value, Is.EqualTo(-1));
		Assert.That(Get(_local, "dewpoint").ErrorNumber, Is.EqualTo(0x500));
		Assert.That(Get(_local, "temperature").ErrorNumber, Is.EqualTo(0x500));
		_clock.Advance(15);
		Assert.That(State(), Is.Empty);
	}

	[Test]
	public void WindRequiresMatchingSpeedForCalmConvention()
	{
		Publish(new() { WindDir = 360, WindSpeedMph = 1 });
		Assert.That(Get(_local, "winddirection").Value, Is.EqualTo(0));
		_clock.Advance(1);
		Publish(new() { WindDir = 90 });
		Assert.That(Get(_local, "winddirection").ErrorNumber, Is.EqualTo(0x500));
		_clock.Advance(1);
		Publish(new() { WindDir = 90, WindSpeedMph = 0 });
		Assert.That(Get(_local, "winddirection").Value, Is.EqualTo(0));
	}

	[Test]
	public async Task DeviceStateReadsOneVersionDuringPublication()
	{
		Publish(new() { TempF = 50, Humidity = 10 }, 100);
		var writes = Task.Run(() =>
		{
			for (var i = 99; i >= 0; --i)
				Publish(i % 2 == 0 ? new() { TempF = 50, Humidity = 10 } : new() { TempF = 68, Humidity = 20 }, i);
		});
		for (var i = 0; i < 500; ++i)
		{
			var values = State();
			Assert.That(values["Temperature"], Is.EqualTo(values["Humidity"]));
		}
		await writes;
	}
}
